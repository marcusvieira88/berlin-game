#!/usr/bin/env python3
"""
Converts the raw OpenStreetMap extracts in Tools/osm/ into game data for Unity.

Outputs (all in Assets/Resources/World/):
  heightmap.bytes  - little-endian uint16 heightmap (HM_RES x HM_RES), row-major, row 0 = south
  colormap.png     - ground colour texture (grass, paved, sand, water bed)
  world.json       - buildings, roads, piers and metadata in local metres

Local coordinate system: origin = centroid of Alt-Stralau 13 (OSM way 534907941),
x = east, z = north, metres. Unity uses the same x/z, y = up.

Run:  python3 Tools/osm_to_unity.py      (needs numpy + Pillow)
"""
import json
import math
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OSM = os.path.join(ROOT, "Tools", "osm")
OUT = os.path.join(ROOT, "Assets", "Resources", "World")

MAIN_BUILDING_WAY = 534907941          # Alt-Stralau 13, 10245 Berlin
BBOX = (52.4825, 13.4590, 52.5005, 13.5000)  # S, W, N, E
HM_RES = 1025                          # Unity heightmap resolution (2^n + 1)
CM_RES = 2048                          # colour map resolution
TERRAIN_MIN_Y = -6.0                   # height that maps to 0
TERRAIN_HEIGHT = 20.0                  # vertical range of the terrain
LAND_Y = 2.2                           # typical street level above the river surface
RIVERBED_Y = -4.5

M_PER_DEG_LAT = 111132.0


def load(name):
    with open(os.path.join(OSM, name)) as f:
        return json.load(f)["elements"]


region = load("region.json")
water_rel = load("water.json")

main = next(e for e in region if e["id"] == MAIN_BUILDING_WAY)
lat0 = sum(p["lat"] for p in main["geometry"][:-1]) / (len(main["geometry"]) - 1)
lon0 = sum(p["lon"] for p in main["geometry"][:-1]) / (len(main["geometry"]) - 1)
M_PER_DEG_LON = M_PER_DEG_LAT * math.cos(math.radians(lat0))


def to_local(p):
    return ((p["lon"] - lon0) * M_PER_DEG_LON, (p["lat"] - lat0) * M_PER_DEG_LAT)


X_MIN = (BBOX[1] - lon0) * M_PER_DEG_LON
X_MAX = (BBOX[3] - lon0) * M_PER_DEG_LON
Z_MIN = (BBOX[0] - lat0) * M_PER_DEG_LAT
Z_MAX = (BBOX[2] - lat0) * M_PER_DEG_LAT
SIZE_X = X_MAX - X_MIN
SIZE_Z = Z_MAX - Z_MIN


def px(pt, res):
    """local metres -> raster pixel (row 0 = north, PIL convention)"""
    x, z = pt
    return ((x - X_MIN) / SIZE_X * (res - 1), (Z_MAX - z) / SIZE_Z * (res - 1))


# --------------------------------------------------------------------------- water
def join_rings(ways):
    """Join open member ways of a multipolygon into closed rings."""
    segs = [list(w) for w in ways if len(w) > 1]
    rings = []
    while segs:
        ring = segs.pop(0)
        changed = True
        while ring[0] != ring[-1] and changed:
            changed = False
            for i, s in enumerate(segs):
                if s[0] == ring[-1]:
                    ring += s[1:]
                elif s[-1] == ring[-1]:
                    ring += list(reversed(s))[1:]
                elif s[-1] == ring[0]:
                    ring = s[:-1] + ring
                elif s[0] == ring[0]:
                    ring = list(reversed(s))[:-1] + ring
                else:
                    continue
                segs.pop(i)
                changed = True
                break
        rings.append(ring)
    return rings


water_polys = []  # (outer rings, inner rings) in local metres
for rel in water_rel:
    outer, inner = [], []
    for m in rel.get("members", []):
        if m["type"] != "way" or "geometry" not in m:
            continue
        pts = [(round(p["lat"], 7), round(p["lon"], 7)) for p in m["geometry"] if p]
        (inner if m["role"] == "inner" else outer).append(pts)
    conv = lambda rings: [[to_local({"lat": a, "lon": b}) for a, b in r] for r in join_rings(rings)]
    water_polys.append((conv(outer), conv(inner)))
for e in region:
    if e["type"] == "way" and e.get("tags", {}).get("natural") == "water" and "geometry" in e:
        water_polys.append(([[to_local(p) for p in e["geometry"]]], []))


def raster_mask(res, polys_with_holes):
    img = Image.new("L", (res, res), 0)
    d = ImageDraw.Draw(img)
    for outer, inner in polys_with_holes:
        for r in outer:
            if len(r) > 2:
                d.polygon([px(p, res) for p in r], fill=255)
        for r in inner:
            if len(r) > 2:
                d.polygon([px(p, res) for p in r], fill=0)
    return img


water_img = raster_mask(HM_RES, water_polys)
water = np.asarray(water_img, dtype=np.float32) / 255.0

# --------------------------------------------------------------------------- heights
# Land slightly higher inland, quay walls steep. Blur gives a short bank.
h = np.where(water > 0.5, RIVERBED_Y, LAND_Y).astype(np.float32)
h_img = Image.fromarray(((h - TERRAIN_MIN_Y) / TERRAIN_HEIGHT * 255).astype(np.uint8))
h_img = h_img.filter(ImageFilter.GaussianBlur(1.2))
h = np.asarray(h_img, dtype=np.float32) / 255.0 * TERRAIN_HEIGHT + TERRAIN_MIN_Y
# keep land flat where it is clearly land
h = np.where(water < 0.5, np.maximum(h, LAND_Y - 0.6), h)
h = np.where(water < 0.5, np.where(h > LAND_Y - 0.6, np.maximum(h, LAND_Y - 0.05), h), h)

# The neck of the Stralau peninsula (around Markgrafendamm / Stralauer Allee) has been
# washed away by the first flood: it is the only land link and it sits under water.
# A breach channel runs along Markgrafendamm from the Spree to the tip of the
# Rummelsburger See and cuts the peninsula off from the mainland.
NECK_A = (-250.0, 95.0)    # Spree bank
NECK_B = (30.0, 650.0)     # past the Rummelsburger See tip
NECK_HALF_WIDTH = 32.0
ys, xs = np.mgrid[0:HM_RES, 0:HM_RES]
lx = X_MIN + xs / (HM_RES - 1) * SIZE_X
lz = Z_MAX - ys / (HM_RES - 1) * SIZE_Z
ax, az = NECK_A; bx, bz = NECK_B
t = np.clip(((lx - ax) * (bx - ax) + (lz - az) * (bz - az)) / ((bx - ax) ** 2 + (bz - az) ** 2), 0, 1)
dn = np.hypot(lx - (ax + t * (bx - ax)), lz - (az + t * (bz - az)))
neck = np.clip((NECK_HALF_WIDTH - dn) / 12.0, 0, 1)
# The land is no longer carved here: the strip stays walkable for the first quarter of an hour and the
# game opens the breach itself (FloodController), so the EDEKA and Markgrafendamm can still be reached.

h = np.flipud(h)  # row 0 = south for Unity (heights[z, x])
h16 = np.clip((h - TERRAIN_MIN_Y) / TERRAIN_HEIGHT, 0, 1)
os.makedirs(OUT, exist_ok=True)
(h16 * 65535).astype("<u2").tofile(os.path.join(OUT, "heightmap.bytes"))

# --------------------------------------------------------------------------- features
ROAD_WIDTH = {
    "motorway": 14, "trunk": 12, "primary": 11, "secondary": 9, "tertiary": 8,
    "residential": 6.5, "unclassified": 6, "living_street": 5, "service": 4,
    "pedestrian": 5, "footway": 2.2, "path": 2.0, "cycleway": 2.2, "track": 3,
    "primary_link": 6, "secondary_link": 6, "tertiary_link": 5,
}
GREEN = {"park", "grass", "garden", "meadow", "recreation_ground", "village_green",
         "allotments", "forest", "wood", "cemetery", "playground"}



def street_sides(t):
    """Pavement and bike path per side of a street (OSM left/right = left/right of the way's direction)."""
    out = {}
    sw = {"left": "", "right": ""}
    v = t.get("sidewalk", "")
    if v in ("both", "yes"): sw = {"left": "yes", "right": "yes"}
    elif v in ("left", "right"): sw = {"left": "yes" if v == "left" else "no", "right": "yes" if v == "right" else "no"}
    elif v in ("no", "none", "separate"): sw = {"left": v.replace("none", "no"), "right": v.replace("none", "no")}
    for side in ("left", "right"):
        for k in ("sidewalk:both", "sidewalk:" + side):
            if t.get(k): sw[side] = t[k]
    cw = {"left": "", "right": ""}; cww = {"left": 0.0, "right": 0.0}
    v = t.get("cycleway", "")
    if v in ("track", "lane", "separate", "no", "opposite_track"):
        cw = {"left": v, "right": v}
    for side in ("left", "right"):
        for k in ("cycleway:both", "cycleway:" + side):
            if t.get(k): cw[side] = t[k]
        for k in ("cycleway:width", "cycleway:both:width", "cycleway:" + side + ":width"):
            if t.get(k): cww[side] = num(t[k], 0.0) or 0.0
    if sw["left"]: out["swl"] = sw["left"]
    if sw["right"]: out["swr"] = sw["right"]
    if cw["left"] in ("track", "lane", "separate", "no"): out["cwl"] = cw["left"]
    if cw["right"] in ("track", "lane", "separate", "no"): out["cwr"] = cw["right"]
    if cww["left"]: out["cwlw"] = round(cww["left"], 2)
    if cww["right"]: out["cwrw"] = round(cww["right"], 2)
    if t.get("footway"): out["fw"] = t["footway"]
    return out

def poly_area(pts):
    a = 0.0
    for i in range(len(pts) - 1):
        a += pts[i][0] * pts[i + 1][1] - pts[i + 1][0] * pts[i][1]
    return a / 2.0


def num(v, default=None):
    try:
        return float(str(v).split(";")[0].replace("m", "").strip())
    except (TypeError, ValueError):
        return default


# mapped but not there in the game's afternoon: the event ship moored in the bay behind the peninsula
NOT_THERE = {1243196838}   # Kulturschiff Paula

buildings, roads, piers, greens, paved = [], [], [], [], []
for e in region:
    if e["type"] != "way" or "geometry" not in e:
        continue
    t = e.get("tags", {})
    pts = [to_local(p) for p in e["geometry"] if p]
    if "building" in t and e["id"] != MAIN_BUILDING_WAY and e["id"] not in NOT_THERE:
        if len(pts) < 4 or pts[0] != pts[-1]:
            continue
        if t.get("building") in ("roof", "carport") or t.get("location") == "underground":
            continue
        area = abs(poly_area(pts))
        if area < 6:
            continue
        levels = num(t.get("building:levels"))
        height = num(t.get("height"))
        btype = t["building"]
        if height is None:
            if levels is None:
                if btype in ("garage", "garages", "shed", "hut", "kiosk"):
                    levels = 1
                elif btype in ("church", "chapel"):
                    levels = 4
                elif area < 60:
                    levels = 1
                elif area < 200:
                    levels = 2
                else:
                    levels = 5
            height = levels * 3.2 + 0.6
        if poly_area(pts) < 0:  # make counter-clockwise
            pts = pts[::-1]
        buildings.append({
            "id": e["id"],
            "type": btype,
            "h": round(height, 2),
            "lv": int(levels) if levels else max(1, int(height // 3.2)),
            "name": t.get("name", ""),
            "addr": (t.get("addr:street", "") + " " + t.get("addr:housenumber", "")).strip(),
            "roof": t.get("roof:shape", ""),
            "col": t.get("building:colour", ""),
            "rcol": t.get("roof:colour", ""),
            "rlv": int(num(t.get("roof:levels"), 0) or 0),
            "p": [round(c, 2) for xy in pts[:-1] for c in xy],
        })
    elif "highway" in t:
        hw = t["highway"]
        if hw in ("steps", "proposed", "construction", "elevator", "platform", "corridor") \
                or t.get("tunnel") in ("yes", "building_passage") or t.get("indoor") == "yes":
            continue
        w = num(t.get("width"), ROAD_WIDTH.get(hw, 3.0))
        w = min(max(w, 1.5), 22)
        if hw in ROAD_WIDTH and ROAD_WIDTH[hw] >= 4:
            w = max(w, ROAD_WIDTH[hw])
        roads.append({
            "id": e["id"], "hw": hw, "w": round(w, 1), "name": t.get("name", ""),
            "bridge": 1 if t.get("bridge") in ("yes", "viaduct") else 0,
            "layer": int(num(t.get("layer"), 0) or 0),
            "area": 1 if t.get("area") == "yes" else 0,
            "surf": t.get("surface", ""),
            **street_sides(t),
            "p": [round(c, 2) for xy in pts for c in xy],
        })
    elif t.get("man_made") == "pier":
        piers.append({"id": e["id"], "closed": 1 if pts[0] == pts[-1] else 0,
                      "w": num(t.get("width"), 2.5),
                      "p": [round(c, 2) for xy in pts for c in xy]})
    elif t.get("leisure") in GREEN or t.get("landuse") in GREEN or t.get("natural") in ("wood", "grassland", "scrub"):
        if pts[0] == pts[-1]:
            greens.append(pts)
    elif t.get("landuse") in ("residential", "commercial", "industrial", "railway", "retail"):
        if pts[0] == pts[-1]:
            paved.append((t.get("landuse"), pts))

# --------------------------------------------------------------------------- colour map
cm = Image.new("RGB", (CM_RES, CM_RES), (118, 124, 96))  # dry Berlin grass/earth
d = ImageDraw.Draw(cm)
for lu, pts in paved:
    col = {"residential": (128, 126, 110), "industrial": (120, 118, 112), "railway": (104, 96, 88)}.get(lu, (124, 122, 112))
    d.polygon([px(p, CM_RES) for p in pts], fill=col)
for pts in greens:
    d.polygon([px(p, CM_RES) for p in pts], fill=(74, 108, 52))
for b in buildings:
    p = b["p"]
    d.polygon([px((p[i], p[i + 1]), CM_RES) for i in range(0, len(p), 2)], fill=(90, 90, 90))
wmask = raster_mask(CM_RES, water_polys).filter(ImageFilter.GaussianBlur(2))
bed = Image.new("RGB", (CM_RES, CM_RES), (62, 64, 46))
cm = Image.composite(bed, cm, wmask)
# sandy bank between water and land
edge = raster_mask(CM_RES, water_polys).filter(ImageFilter.MaxFilter(7))
edge = Image.fromarray(np.where((np.asarray(edge) > 0) & (np.asarray(wmask) < 120), 130, 0).astype(np.uint8))
cm = Image.composite(Image.new("RGB", (CM_RES, CM_RES), (150, 140, 110)), cm, edge)
# subtle noise so it does not look flat
noise = (np.random.default_rng(7).normal(0, 6, (CM_RES, CM_RES, 1))).astype(np.int16)
arr = np.clip(np.asarray(cm).astype(np.int16) + noise, 0, 255).astype(np.uint8)
# the terrain shader (Nature/Terrain/Standard) reads smoothness from the alpha channel: keep it matte
cm_img = Image.fromarray(np.flipud(arr)).transpose(Image.FLIP_TOP_BOTTOM).convert("RGBA")
cm_img.putalpha(18)
cm_img.save(os.path.join(OUT, "colormap.png"))

# --------------------------------------------------------------------------- trees
# Parks get scattered trees, streets get Berlin-style street trees.
TR = 1400  # ~2 m per pixel
def mask_of(polys):
    im = Image.new("L", (TR, TR), 0)
    dd = ImageDraw.Draw(im)
    for pts in polys:
        dd.polygon([px(p, TR) for p in pts], fill=255)
    return np.asarray(im) > 0
green_m = mask_of(greens)
block_m = mask_of([[(b["p"][i], b["p"][i + 1]) for i in range(0, len(b["p"]), 2)] for b in buildings])
water_m = np.asarray(raster_mask(TR, water_polys)) > 0
road_im = Image.new("L", (TR, TR), 0)
rd = ImageDraw.Draw(road_im)
mpp = SIZE_X / TR
for r in roads:
    p = r["p"]
    rd.line([px((p[i], p[i + 1]), TR) for i in range(0, len(p), 2)], fill=255, width=max(1, int(r["w"] / mpp) + 2))
road_m = np.asarray(road_im) > 0
blocked = block_m | water_m | road_m
blocked = np.asarray(Image.fromarray(blocked.astype(np.uint8) * 255).filter(ImageFilter.MaxFilter(3))) > 0
rng = np.random.default_rng(42)
trees = []
# real trees from OpenStreetMap (Berlin's street tree cadastre is mapped tree by tree): kind 0 = broadleaf,
# 1 = birch, 2 = conifer, 3 = young street tree
extra = load("extra.json") if os.path.exists(os.path.join(OSM, "extra.json")) else []
osm_tree_m = np.zeros((TR, TR), bool)
def tree_kind(t):
    g = (t.get("genus", "") + " " + t.get("species", "") + " " + t.get("taxon", "")).lower()
    if "betula" in g or "birke" in g: return 1
    if t.get("leaf_type") == "needleleaved" or any(k in g for k in ("pinus", "picea", "abies", "taxus", "larix")): return 2
    return 0
def tree_scale(t):
    h = num(t.get("height"))
    if h: return max(0.45, min(1.6, h / 13.0))
    c = num(t.get("circumference"))
    if c: return max(0.45, min(1.6, 0.5 + c * 0.45))
    return None
def add_tree(x, z, s, kind):
    u, v = px((x, z), TR)
    u, v = int(u), int(v)
    if not (0 <= u < TR and 0 <= v < TR) or block_m[v, u] or water_m[v, u]:
        return
    trees.extend([round(x, 1), round(z, 1), round(s, 2), kind])
    osm_tree_m[max(0, v - 5):v + 6, max(0, u - 5):u + 6] = True
for e in extra:
    t = e.get("tags", {})
    if t.get("natural") == "tree" and e["type"] == "node":
        x, z = to_local(e)
        if X_MIN < x < X_MAX and Z_MIN < z < Z_MAX:
            sc = tree_scale(t)
            k = tree_kind(t)
            if sc is None: sc = float(rng.uniform(0.8, 1.2))
            if sc < 0.6 and k == 0: k = 3
            add_tree(x, z, sc, k)
    elif t.get("natural") == "tree_row" and "geometry" in e:
        pts = [to_local(q) for q in e["geometry"] if q]
        for a, b in zip(pts, pts[1:]):
            L = math.hypot(b[0] - a[0], b[1] - a[1])
            for kk in range(int(L // 9) + 1):
                f = kk * 9 / L if L > 0 else 0
                add_tree(a[0] + (b[0] - a[0]) * f, a[1] + (b[1] - a[1]) * f, float(rng.uniform(0.8, 1.15)), 0)
n_osm_trees = len(trees) // 4
def try_tree(x, z, s):
    u, v = px((x, z), TR)
    u, v = int(u), int(v)
    if 0 <= u < TR and 0 <= v < TR and not blocked[v, u] and not osm_tree_m[v, u]:
        if abs(x) < 30 and abs(z) < 30:
            return
        trees.extend([round(x, 1), round(z, 1), round(s, 2), 0])
# parks where OSM has no single trees get scattered ones (fewer than before: the mapped trees come first)
for _ in range(16000):
    x = rng.uniform(X_MIN, X_MAX); z = rng.uniform(Z_MIN, Z_MAX)
    u, v = px((x, z), TR)
    if green_m[int(v), int(u)]:
        try_tree(x, z, rng.uniform(0.8, 1.35))
for r in [] if n_osm_trees > 500 else roads:
    if r["hw"] not in ("residential", "tertiary", "secondary", "living_street", "primary") or r["bridge"]:
        continue
    p = r["p"]
    for i in range(0, len(p) - 2, 2):
        ax_, az_, bx_, bz_ = p[i], p[i + 1], p[i + 2], p[i + 3]
        L = math.hypot(bx_ - ax_, bz_ - az_)
        if L < 1:
            continue
        nx_, nz_ = -(bz_ - az_) / L, (bx_ - ax_) / L
        off = r["w"] / 2 + 2.2
        for k in range(int(L // 13)):
            t_ = (k + 0.5) * 13 / L
            cx, cz = ax_ + (bx_ - ax_) * t_, az_ + (bz_ - az_) * t_
            for sgn in (1, -1):
                try_tree(cx + nx_ * off * sgn, cz + nz_ * off * sgn, rng.uniform(0.75, 1.1))

# --------------------------------------------------------------------------- places
# Cafés, kitas, playgrounds and other places on the peninsula (Tools/osm/pois.json, an Overpass extract with
# centres). Playgrounds, pitches and kitas also get their outline from region.json when it is there.
POI_KINDS = {
    ("amenity", "cafe"): "cafe", ("shop", "bakery"): "cafe", ("amenity", "ice_cream"): "cafe",
    ("amenity", "restaurant"): "restaurant", ("amenity", "pub"): "restaurant", ("amenity", "biergarten"): "restaurant",
    ("amenity", "kindergarten"): "kita", ("leisure", "playground"): "playground",
    ("historic", "memorial"): "memorial", ("leisure", "pitch"): "pitch",
    ("amenity", "sailing_school"): "boats", ("amenity", "boat_rental"): "boats", ("leisure", "marina"): "boats",
    ("tourism", "viewpoint"): "viewpoint", ("tourism", "artwork"): "artwork",
}
geo = {e["id"]: e for e in region if e["type"] == "way" and "geometry" in e}
if os.path.exists(os.path.join(OSM, "pois_geom.json")):
    geo.update({e["id"]: e for e in load("pois_geom.json") if "geometry" in e})
pois = []
pois_path = os.path.join(OSM, "pois.json")
if os.path.exists(pois_path):
    for e in load("pois.json"):
        t = e.get("tags", {})
        kind = next((v for (k, val), v in POI_KINDS.items() if t.get(k) == val), None)
        if not kind:
            continue
        c = e.get("center", e)
        if "lat" not in c:
            continue
        x, z = to_local(c)
        if not (X_MIN < x < X_MAX and Z_MIN < z < Z_MAX):
            continue
        poly = []
        g = geo.get(e["id"]) if e["type"] == "way" else None
        if g:
            pts = [to_local(p) for p in g["geometry"] if p]
            if len(pts) > 3 and pts[0] == pts[-1]:
                poly = [round(v, 2) for xy in pts[:-1] for v in xy]
        pois.append({"id": e["id"], "kind": kind, "name": t.get("name", ""), "x": round(x, 2), "z": round(z, 2),
                     "sport": t.get("sport", ""), "p": poly})

# Places on the peninsula that OSM does not name (or does not have). Positions in local metres, read off
# the map screenshots by fitting them to OSM places that appear on both (Humanistische Kita, Karl-Marx-
# Erinnerungsstätte, FluxAhoi, Fröbel-Kindergarten, the cemetery): accurate to about 10-30 m.
# An existing OSM place of the same kind within `snap` metres gets the name instead of a new one.
EXTRA_PLACES = [
    ("kita", "Kita Seemöwe", -122.0, 308.3, 25),
    ("kita", "KITA Kinderhafen Spreeräuber", 380.8, 194.7, 25),
    ("playground", "Linden-Spielplatz", -55.1, 21.6, 30),
    ("playground", "Spielplatz Stralau", 111.3, 7.0, 30),
    ("pitch", "Sportplatz Alt-Stralau · BSV Victoria 90", 410.2, -46.9, 40),
    ("cemetery", "Friedhof Alt-Stralau", 650.0, -355.0, 0),
    ("sign", "Caroline-Tübbecke-Ufer", 129.9, -115.7, 0),
]
for kind, name, ex, ez, snap in EXTRA_PLACES:
    near = [q for q in pois if q["kind"] == kind and not q["name"] and math.hypot(q["x"] - ex, q["z"] - ez) < snap]
    if kind == "pitch":
        near = [q for q in pois if q["kind"] == kind and "soccer" in q["sport"] and math.hypot(q["x"] - ex, q["z"] - ez) < snap]
    if near:
        min(near, key=lambda q: math.hypot(q["x"] - ex, q["z"] - ez))["name"] = name
    else:
        pois.append({"id": 0, "kind": kind, "name": name, "x": ex, "z": ez, "sport": "", "p": []})

# the churchyard of the Dorfkirche: the real OSM outline (landuse=cemetery)
for q in pois:
    if q["name"] == "Friedhof Alt-Stralau" and 141809383 in geo:
        pts = [to_local(pt) for pt in geo[141809383]["geometry"] if pt]
        if len(pts) > 3 and pts[0] == pts[-1]:
            q["p"] = [round(v, 2) for xy in pts[:-1] for v in xy]
            q["x"] = round(sum(x for x, _ in pts[:-1]) / (len(pts) - 1), 2)
            q["z"] = round(sum(z for _, z in pts[:-1]) / (len(pts) - 1), 2)

# --------------------------------------------------------------------------- bus stops and the S-Bahn
stops = []
for e in extra:
    t = e.get("tags", {})
    if t.get("highway") == "bus_stop" and e["type"] == "node":
        x, z = to_local(e)
        if X_MIN + 50 < x < X_MAX - 50 and Z_MIN + 50 < z < Z_MAX - 50:
            stops.append({"name": t.get("name", ""), "x": round(x, 2), "z": round(z, 2), "shelter": t.get("shelter", "")})

# the Ringbahn: light-rail tracks joined into continuous lines; the S-Bahn runs on the two lines that pass
# over Alt-Stralau next to the Markgrafendamm
rails = []
segs = []
for e in extra:
    t = e.get("tags", {})
    if e["type"] == "way" and t.get("railway") in ("light_rail", "rail") and "geometry" in e and t.get("service") is None:
        pts = [to_local(q) for q in e["geometry"] if q]
        rails.append({"kind": t["railway"], "bridge": t.get("bridge", "no") != "no", "p": [round(v, 2) for xy in pts for v in xy]})
        if t["railway"] == "light_rail":
            segs.append(pts)
def chain_from(seed, segs):
    line = list(seed); used = {id(seed)}
    for _ in range(200):
        grown = False
        for sg in segs:
            if id(sg) in used: continue
            end, start = line[-1], line[0]
            if math.dist(sg[0], end) < 0.5: line += sg[1:]
            elif math.dist(sg[-1], end) < 0.5: line += sg[::-1][1:]
            elif math.dist(sg[-1], start) < 0.5: line = sg[:-1] + line
            elif math.dist(sg[0], start) < 0.5: line = sg[::-1][:-1] + line
            else: continue
            used.add(id(sg)); grown = True
        if not grown: break
    return line
def seg_dist(p, line):
    best = 1e9
    for a, b in zip(line, line[1:]):
        vx, vz = b[0] - a[0], b[1] - a[1]; L = vx * vx + vz * vz or 1
        tt = max(0, min(1, ((p[0] - a[0]) * vx + (p[1] - a[1]) * vz) / L))
        best = min(best, math.hypot(p[0] - a[0] - tt * vx, p[1] - a[1] - tt * vz))
    return best
CROSSING = (-255.0, 305.0)   # where the Ringbahn crosses Alt-Stralau
sbahn = []
cands = sorted(segs, key=lambda sg: seg_dist(CROSSING, sg))[:6]
for sg in cands:
    line = chain_from(sg, segs)
    if sum(math.dist(a, b) for a, b in zip(line, line[1:])) < 400: continue
    if any(seg_dist(line[len(line) // 2], [(o[i], o[i + 1]) for i in range(0, len(o), 2)]) < 1.0 for o in sbahn): continue
    sbahn.append([round(v, 2) for xy in line for v in xy])
    if len(sbahn) == 2: break
print("trees", len(trees) // 4, "(osm", n_osm_trees, ") stops", len(stops), "rails", len(rails), "sbahn", [len(l) // 2 for l in sbahn])

# --------------------------------------------------------------------------- world.json
mainpts = [to_local(p) for p in main["geometry"][:-1]]
if poly_area(mainpts + [mainpts[0]]) < 0:
    mainpts = mainpts[::-1]
# the Kleingartenanlage "Alfred Kowalke": its outline, so the game can fence it and lay out the gardens
for el in region:
    t = el.get("tags", {})
    if t.get("landuse") == "allotments" and "Kowalke" in t.get("name", "") and "geometry" in el:
        pts = [to_local(g) for g in el["geometry"]]
        if pts[0] == pts[-1]:
            pts = pts[:-1]
        cx = sum(q[0] for q in pts) / len(pts); cz = sum(q[1] for q in pts) / len(pts)
        pois.append({"id": el["id"], "kind": "allotments", "name": "Kleingartenanlage \u00bbAlfred Kowalke\u00ab",
                     "x": round(cx, 2), "z": round(cz, 2), "sport": "", "p": [round(c, 2) for q in pts for c in q]})

world = {
    "origin": {"lat": lat0, "lon": lon0},
    "bounds": {"xMin": X_MIN, "xMax": X_MAX, "zMin": Z_MIN, "zMax": Z_MAX},
    "terrain": {"res": HM_RES, "minY": TERRAIN_MIN_Y, "height": TERRAIN_HEIGHT, "landY": LAND_Y},
    "neck": {"ax": NECK_A[0], "az": NECK_A[1], "bx": NECK_B[0], "bz": NECK_B[1], "w": NECK_HALF_WIDTH},
    "main": {"addr": "Alt-Stralau 13, 10245 Berlin", "levels": 6,
             "p": [round(c, 2) for xy in mainpts for c in xy]},
    "buildings": buildings,
    "roads": roads,
    "piers": piers,
    "trees": trees,
    "pois": pois,
    "stops": stops,
    "rails": rails,
    "sbahn": [{"p": l} for l in sbahn],
}
with open(os.path.join(OUT, "world.json"), "w") as f:
    json.dump(world, f, separators=(",", ":"))

# preview for humans
prev = Image.open(os.path.join(OUT, "colormap.png")).resize((1024, 1024))
pd = ImageDraw.Draw(prev)
for r in roads:
    p = r["p"]
    pd.line([px((p[i], p[i + 1]), 1024) for i in range(0, len(p), 2)], fill=(200, 200, 190), width=1)
for pr in piers:
    p = pr["p"]
    pd.line([px((p[i], p[i + 1]), 1024) for i in range(0, len(p), 2)], fill=(160, 90, 40), width=2)
mx, mz = px((0, 0), 1024)
pd.ellipse([mx - 5, mz - 5, mx + 5, mz + 5], outline=(255, 0, 0), width=2)
pd.line([px(NECK_A, 1024), px(NECK_B, 1024)], fill=(0, 120, 255), width=int(NECK_HALF_WIDTH * 2 / SIZE_X * 1024))
prev.save(os.path.join(ROOT, "Tools", "preview_map.png"))

print(f"terrain {SIZE_X:.0f} x {SIZE_Z:.0f} m, buildings {len(buildings)}, roads {len(roads)}, piers {len(piers)}, trees {len(trees)//3}, places {len(pois)}")
