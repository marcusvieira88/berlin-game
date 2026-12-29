"""House numbers from OpenStreetMap, for the number plates on the buildings.

Reads   Tools/osm/addresses.json   (Overpass extract: every node/way/relation with addr:housenumber, plus the
                                    Werftkran; © OpenStreetMap contributors, ODbL)
Writes  Assets/Resources/World/addresses.json   in the game's local metres (x east, z north, origin Alt-Stralau 13):
        {"a": [{"x", "z", "no", "street", "bid"}]}   bid = the building way itself (0 for an address point)

Run:    python3 Tools/osm_addresses.py
"""
import json, math, os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "Tools", "osm", "addresses.json")
OUT = os.path.join(ROOT, "Assets", "Resources", "World", "addresses.json")
WORLD = os.path.join(ROOT, "Assets", "Resources", "World", "world.json")

world = json.load(open(WORLD))
lat0, lon0 = world["origin"]["lat"], world["origin"]["lon"]
M_LAT = 111132.0
M_LON = M_LAT * math.cos(math.radians(lat0))
building_ids = {b["id"] for b in world["buildings"]}

out, seen = [], set()
for e in json.load(open(SRC))["elements"]:
    t = e.get("tags", {})
    no = t.get("addr:housenumber")
    if not no:
        continue
    lat = e.get("lat", e.get("center", {}).get("lat"))
    lon = e.get("lon", e.get("center", {}).get("lon"))
    if lat is None:
        continue
    x, z = round((lon - lon0) * M_LON, 2), round((lat - lat0) * M_LAT, 2)
    street = t.get("addr:street", t.get("addr:place", ""))
    key = (street, no, round(x), round(z))
    if key in seen:
        continue
    seen.add(key)
    bid = e["id"] if e["type"] == "way" and e["id"] in building_ids else 0
    out.append({"x": x, "z": z, "no": no, "street": street, "bid": bid})

json.dump({"a": out}, open(OUT, "w"), separators=(",", ":"), ensure_ascii=True)
print(f"{len(out)} house numbers ({sum(1 for a in out if a['bid'])} on building outlines)")
