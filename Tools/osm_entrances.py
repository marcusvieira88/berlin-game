"""Building entrances, garage ramps, fences, walls, hedges, gates and bollards from OpenStreetMap.

Reads   Tools/osm/entrances.json   (Overpass extract: entrance nodes, parking entrances, barrier nodes and ways,
                                    service roads, garage buildings; © OpenStreetMap contributors, ODbL)
Writes  Assets/Resources/World/entrances.json   in the game's local metres (x east, z north, origin Alt-Stralau 13)

Run:    python3 Tools/osm_entrances.py
"""
import json, math, os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "Tools", "osm", "entrances.json")
OUT = os.path.join(ROOT, "Assets", "Resources", "World", "entrances.json")
WORLD = os.path.join(ROOT, "Assets", "Resources", "World", "world.json")

world = json.load(open(WORLD))
lat0, lon0 = world["origin"]["lat"], world["origin"]["lon"]
M_LAT = 111132.0
M_LON = M_LAT * math.cos(math.radians(lat0))


def loc(lat, lon):
    return [round((lon - lon0) * M_LON, 2), round((lat - lat0) * M_LAT, 2)]


def num(v, d=0.0):
    try:
        return float(str(v).replace("m", "").replace(",", ".").strip())
    except (TypeError, ValueError):
        return d


els = json.load(open(SRC))["elements"]
nodes = {e["id"]: e for e in els if e["type"] == "node"}
doors, garages, bollards, gates, barriers, ramps, garage_blocks = [], [], [], [], [], [], []
for e in els:
    t = e.get("tags", {})
    if e["type"] == "node":
        p = loc(e["lat"], e["lon"])
        if t.get("amenity") == "parking_entrance":
            garages.append({"x": p[0], "z": p[1], "mh": num(t.get("maxheight"), 2.0) or 2.0,
                            "kind": t.get("parking", "underground")})
        elif "entrance" in t:
            doors.append({"x": p[0], "z": p[1], "kind": t["entrance"], "no": t.get("addr:housenumber", "")})
        elif t.get("barrier") in ("bollard", "collision_protection"):
            bollards += p
        elif t.get("barrier") in ("gate", "swing_gate", "lift_gate", "sliding_gate", "kissing_gate", "entrance"):
            gates.append({"x": p[0], "z": p[1], "kind": t["barrier"], "w": num(t.get("width"), 0.0)})
    elif e["type"] == "way" and "geometry" in e:
        pts = [c for g in e["geometry"] for c in loc(g["lat"], g["lon"])]
        b = t.get("barrier", "")
        if b in ("fence", "wall", "hedge", "retaining_wall", "guard_rail", "fence;hedge", "city_wall"):
            barriers.append({"kind": b.split(";")[0], "ft": t.get("fence_type", ""), "h": num(t.get("height"), 0.0),
                             "mat": t.get("material", ""), "p": pts})
        elif t.get("highway") == "service" and (t.get("tunnel") in ("yes", "building_passage") or t.get("layer", "0").startswith("-")
                                                or t.get("service") == "driveway" or t.get("incline")):
            ramps.append({"tun": t.get("tunnel", ""), "layer": int(num(t.get("layer"), 0)), "svc": t.get("service", ""), "p": pts})
        elif t.get("building") in ("garage", "garages", "carport"):
            garage_blocks.append({"id": e["id"], "kind": t["building"], "p": pts[:-2] if pts[:2] == pts[-2:] else pts})

out = {"doors": doors, "garages": garages, "bollards": bollards, "gates": gates, "barriers": barriers,
       "ramps": ramps, "garageBlocks": garage_blocks}
json.dump(out, open(OUT, "w"), separators=(",", ":"))
print({k: len(v) if k != "bollards" else len(v) // 2 for k, v in out.items()})
