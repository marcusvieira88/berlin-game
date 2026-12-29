"""Pedestrian crossings, traffic lights, give-way and stop points from OpenStreetMap.

Reads   Tools/osm/crossings.json   (Overpass extract: highway=crossing|traffic_signals|give_way|stop nodes and
                                    kerb nodes; © OpenStreetMap contributors, ODbL)
Writes  Assets/Resources/World/crossings.json   in the game's local metres (x east, z north, origin Alt-Stralau 13)

Run:    python3 Tools/osm_crossings.py
"""
import json, math, os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "Tools", "osm", "crossings.json")
OUT = os.path.join(ROOT, "Assets", "Resources", "World", "crossings.json")
WORLD = os.path.join(ROOT, "Assets", "Resources", "World", "world.json")

world = json.load(open(WORLD))
lat0, lon0 = world["origin"]["lat"], world["origin"]["lon"]
M_LAT = 111132.0
M_LON = M_LAT * math.cos(math.radians(lat0))


def loc(lat, lon):
    return round((lon - lon0) * M_LON, 2), round((lat - lat0) * M_LAT, 2)


crossings, signals, giveways, kerbs = [], [], [], []
for e in json.load(open(SRC))["elements"]:
    if e["type"] != "node":
        continue
    t = e.get("tags", {})
    x, z = loc(e["lat"], e["lon"])
    hw = t.get("highway", "")
    if hw == "crossing" or "crossing" in t:
        if t.get("crossing") == "informal":
            continue
        ref = t.get("crossing_ref", "")
        mk = t.get("crossing:markings", "")
        sig = t.get("crossing") == "traffic_signals" or t.get("crossing:signals") == "yes" or ref in ("pelican", "toucan")
        if ref == "zebra" or mk == "zebra" or t.get("crossing") == "zebra":
            m = "zebra"
        elif mk in ("dashes", "lines", "dots") or sig or t.get("crossing") == "marked":
            m = "dashes"
        else:
            m = "none"
        crossings.append({"x": x, "z": z, "m": m, "sig": 1 if sig else 0})
    elif hw == "traffic_signals":
        signals.append({"x": x, "z": z})
    elif hw in ("give_way", "stop"):
        giveways.append({"x": x, "z": z, "kind": hw, "dir": t.get("direction", "")})
    elif "kerb" in t:
        kerbs.append({"x": x, "z": z, "k": t["kerb"]})

json.dump({"crossings": crossings, "signals": signals, "giveways": giveways, "kerbs": kerbs},
          open(OUT, "w"), separators=(",", ":"), ensure_ascii=True)
print(f"crossings {len(crossings)} ({sum(c['m'] == 'zebra' for c in crossings)} zebra, "
      f"{sum(c['m'] == 'dashes' for c in crossings)} marked), signals {len(signals)}, give-way/stop {len(giveways)}, kerbs {len(kerbs)}")
