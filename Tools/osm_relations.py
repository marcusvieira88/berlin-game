#!/usr/bin/env python3
"""
Adds OSM building *relations* (multipolygons: courtyard blocks with an inner yard, buildings made of several
outlines) to Assets/Resources/World/world.json. osm_to_unity.py only reads simple building ways, so blocks
like Glasbläserallee 21 (a ring round a courtyard) were missing.

The game's footprints are simple polygons without holes, so a ring is cut through its courtyard into
simple pieces (vertical and horizontal cuts through each hole's centre). The pieces share the relation's
tags; their ids are 9_000_000_000 + relation id * 10 + piece, so facades.json can address them.

Input:  Tools/osm/building_relations.json  (Overpass: rel["building"](bbox); out geom;)
Run:    python3 Tools/osm_relations.py      (needs shapely)   - safe to run again, it replaces its own pieces
"""
import json
import math
import os

from shapely.geometry import LineString, Polygon
from shapely.ops import split, unary_union

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
WORLD = os.path.join(ROOT, "Assets", "Resources", "World", "world.json")
REL = os.path.join(ROOT, "Tools", "osm", "building_relations.json")
BASE = 9_000_000_000
M_PER_DEG_LAT = 111132.0

world = json.load(open(WORLD))
lat0, lon0 = world["origin"]["lat"], world["origin"]["lon"]
M_PER_DEG_LON = M_PER_DEG_LAT * math.cos(math.radians(lat0))
b = world["bounds"]


def local(p):
    return ((p["lon"] - lon0) * M_PER_DEG_LON, (p["lat"] - lat0) * M_PER_DEG_LAT)


def join_rings(ways):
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
        if len(ring) >= 4 and ring[0] == ring[-1]:
            rings.append(ring)
    return rings


def num(v, default=None):
    try:
        return float(str(v).split(";")[0].replace(",", ".").replace("m", "").strip())
    except (TypeError, ValueError):
        return default


def pieces(poly):
    """Cut a polygon with holes into simple polygons."""
    todo, done = [poly], []
    while todo:
        p = todo.pop()
        if not p.interiors:
            done.append(p)
            continue
        hole = Polygon(p.interiors[0])
        cx, cz = hole.centroid.x, hole.centroid.y
        x0, z0, x1, z1 = p.bounds
        cut = LineString([(cx, z0 - 1), (cx, z1 + 1)]) if (x1 - x0) >= (z1 - z0) else LineString([(x0 - 1, cz), (x1 + 1, cz)])
        parts = list(split(p, cut).geoms)
        if len(parts) < 2:  # cut missed: try the other direction
            cut = LineString([(x0 - 1, cz), (x1 + 1, cz)]) if (x1 - x0) >= (z1 - z0) else LineString([(cx, z0 - 1), (cx, z1 + 1)])
            parts = list(split(p, cut).geoms)
        if len(parts) < 2:
            done.append(Polygon(p.exterior))
            continue
        todo.extend(q for q in parts if q.area > 1)
    return done


rels = json.load(open(REL))["elements"]
world["buildings"] = [x for x in world["buildings"] if x["id"] < BASE]
existing = [Polygon([(x["p"][i], x["p"][i + 1]) for i in range(0, len(x["p"]), 2)]).buffer(0) for x in world["buildings"]]
existing_union = unary_union(existing)
added = 0
for r in rels:
    t = r.get("tags", {})
    btype = t.get("building") or t.get("building:part") or "yes"
    levels = num(t.get("building:levels"))
    if btype in ("roof", "carport", "parking") or t.get("location") == "underground" or (levels is not None and levels < 1):
        continue
    outers = join_rings([[local(p) for p in m["geometry"]] for m in r["members"] if m["type"] == "way" and m["role"] == "outer" and "geometry" in m])
    inners = join_rings([[local(p) for p in m["geometry"]] for m in r["members"] if m["type"] == "way" and m["role"] == "inner" and "geometry" in m])
    k = 0
    for o in outers:
        op = Polygon(o)
        holes = [h for h in inners if op.contains(Polygon(h).representative_point())]
        poly = Polygon(o, holes).buffer(0)
        if poly.is_empty or poly.area < 6:
            continue
        cx, cz = poly.centroid.x, poly.centroid.y
        if not (b["xMin"] < cx < b["xMax"] and b["zMin"] < cz < b["zMax"]):
            continue
        # already in the world as ways (outline tagged building as well)?
        if poly.intersection(existing_union).area > 0.5 * poly.area:
            continue
        height = num(t.get("height"))
        if height is None:
            levels = levels if levels is not None else 5
            height = levels * 3.2 + 0.6
        for q in pieces(poly):
            q = q.simplify(0.05)
            pts = list(q.exterior.coords)[:-1]
            if Polygon(pts).exterior.is_ccw is False:
                pts = pts[::-1]
            world["buildings"].append({
                "id": BASE + r["id"] * 10 + k,
                "type": btype,
                "h": round(height, 2),
                "lv": int(levels) if levels else max(1, int(height // 3.2)),
                "name": t.get("name", ""),
                "addr": (t.get("addr:street", "") + " " + t.get("addr:housenumber", "")).strip(),
                "roof": t.get("roof:shape", ""),
                "col": t.get("building:colour", ""),
                "rcol": t.get("roof:colour", ""),
                "rlv": int(num(t.get("roof:levels"), 0) or 0),
                "p": [round(c, 2) for xy in pts for c in xy],
            })
            print(f"rel {r['id']} piece {k}: {t.get('addr:street', '')} {t.get('addr:housenumber', '')} {btype} {height:.1f} m at ({q.centroid.x:.0f}, {q.centroid.y:.0f}), {q.area:.0f} m²")
            k += 1
            added += 1

json.dump(world, open(WORLD, "w"), separators=(",", ":"))
print(f"{added} relation pieces added, {len(world['buildings'])} buildings")
