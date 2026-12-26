# Stralau · 30 Minutes

A first-person 3D survival game for Unity, set on the Stralau peninsula in Berlin-Friedrichshain.

It is the afternoon of 26 December. A storm surge is rolling up the Spree, and the strip of land at
Markgrafendamm, the only link between Stralau and the rest of Berlin, has already been washed away.
In **30 real-time minutes** a giant wave reaches **Alt-Stralau 13** and then floods the whole city.
Your neighbour's motorboat is moored at the jetty behind the building. Find its key and get off the
peninsula before the water does.

![Stralau peninsula from above](Docs/screenshots/01_aerial_peninsula.jpg)

| Street side (Alt-Stralau) | Spree side with balconies |
|---|---|
| ![](Docs/screenshots/02_building_street_side.jpg) | ![](Docs/screenshots/03_building_spree_side.jpg) |
| **Cellar storage compartments (-1)** | **Underground car park (-2)** |
| ![](Docs/screenshots/08_cellar.jpg) | ![](Docs/screenshots/09_garage.jpg) |
| **Garage ramp** | **The jetty and the SPREEPERLE** |
| ![](Docs/screenshots/10_ramp.jpg) | ![](Docs/screenshots/11_jetty_boat.jpg) |

## Running it

* Unity **6000.3.31f1** (Unity 6.3), built-in render pipeline, no extra packages.
* Open the folder in Unity Hub, open `Assets/Scenes/Stralau.unity` and press **Play**.
  (The world is built procedurally at startup, so pressing Play in an empty scene works too.)
* To rebuild settings, materials and the scene from the menu: **Stralau → Setup Project**.
  To make a macOS build: **Stralau → Build macOS**. Both also work from the command line:

```bash
Unity -batchmode -quit -projectPath . -executeMethod Stralau.EditorTools.ProjectSetup.Setup
Unity -batchmode -quit -projectPath . -executeMethod Stralau.EditorTools.ProjectSetup.BuildMac
```

### Controls

| Key | Action |
|---|---|
| WASD / mouse | move / look |
| Shift | sprint (uses stamina) |
| Space | jump; swim up |
| Ctrl or C | dive |
| E | use / open / read |
| F | phone flashlight |
| Esc | pause |
| F9 | debug: fast-forward time ×15 |
| W/S, A/D (in the boat) | throttle, steer |

## The story (spoilers)

1. You start in **flat 3.2**. The radio is running. A voicemail on your phone is from Jonas Krüger
   (flat 5.1): take my boat, the **SPREEPERLE**. The spare key to my flat is in the caretaker's key box.
2. Ground floor: the **caretaker's room** (west) has the key box. Take the key for 5.1.
3. 5th floor: Krüger's flat. A note on his desk says the boat key is in **cellar compartment 9**,
   behind a padlock. The code is his **parking space number** followed by the **boat's build year**.
   A framed photo in the flat gives the year.
4. Level **-2, the car park**. Water is pouring down the ramp and the car park floods first.
   Find his parking space sign.
5. Level **-1, the cellar**. Open compartment 9 with the code and take the boat key.
6. Run to the jetty behind the building, start the SPREEPERLE, and race the wave down the Spree to
   the rescue ship east of Insel der Jugend.

You can die by drowning: in the flooded basement, trying to swim the breach at Markgrafendamm, or
running out of stamina in the river. Or the wave catches you.

### How the water works

* **River** (`FloodController.OuterKeys`): rises from normal level to 1.6 m by minute 25. The streets
  flood in the last 3 minutes.
* **Underground** (`FloodController.UndergroundKeys`): the ramp lets water in from minute 3. The car
  park is waist-deep by minute 17 and full by minute 24. The cellar floods from minute 26.
* **Wave** (`Wave.cs`): you can see it from 90 s before impact. It moves west to east at 24 m/s and
  reaches Alt-Stralau 13 at exactly 30:00.

## How the world was made

* **Map data: © OpenStreetMap contributors (ODbL).** Raw extracts are in `Tools/osm/`:
  buildings, streets, water, parks and piers for the area marked on the map.
  `Tools/osm_to_unity.py` converts them into `Assets/Resources/World/`:
  * a 1025² heightmap with the river bed, the banks and the **breach channel along Markgrafendamm**
    that cuts the peninsula off,
  * a ground colour map,
  * `world.json` with 1522 building footprints (heights from `building:levels` / `height`),
    2890 streets and paths, 82 piers and about 4300 trees.
  `Tools/preview_map.png` shows the result. Local coordinates are metres with the origin at
  Alt-Stralau 13.
* **Alt-Stralau 13** (`Assets/Scripts/World/MainBuilding.cs`) is built from its real OSM footprint
  (way 534907941). It is a 6-level block (ground floor plus 5 floors) with stepped saw-tooth
  corners, light render, anthracite window frames and glass balconies on the Spree side. Inside it
  has a central stair core, six flats per floor, a lobby, a caretaker's room and a bike room, plus
  the **cellar (-1)** with 20 storage compartments and the **underground car park (-2)** with
  24 spaces and a ramp up to the street.
* Everything else is generated in code: meshes, textures, materials and sounds. The repo contains
  no third-party art.

> **About Street View:** Google Street View imagery can't be downloaded or used as game data
> (licensing and API terms), so the buildings come from OpenStreetMap and the facade style of
> Alt-Stralau 13 is an approximation. If you take your own photos of the building (entrance,
> courtyard, garage ramp, stairwell, cellar), the facade and interior can be matched to them.

## Code map

```
Assets/Scripts/
  Core/GameBootstrap.cs      entry point, boat placement, -capture screenshot/story test mode
  World/WorldBuilder.cs      terrain, OSM buildings, streets, bridges, piers, trees, skyline
  World/MainBuilding.cs      Alt-Stralau 13: facade, flats, stairs, cellar, garage, ramp, clues
  World/Site.cs              building frame + underground rectangles
  World/MeshBuilder.cs       combined procedural meshes
  World/Mats.cs              procedural materials/textures
  Gameplay/GameManager.cs    clock, objectives, items, notes, keypad, win/lose
  Gameplay/FloodController.cs river + underground water levels
  Gameplay/Wave.cs           the wave
  Gameplay/Boat.cs           boats, driving, rescue ship
  Gameplay/Atmosphere.cs     afternoon storm, rain, lightning, underwater fog
  Gameplay/Story.cs          all narrative text
  Player/PlayerController.cs walking, wading, swimming, breath, stamina, flashlight
  UI/Hud.cs                  HUD and screens (IMGUI)
Tools/osm_to_unity.py        OSM → Unity data pipeline
```

### Automated check

A player build started with `-capture <dir>` renders the views above. It then plays through the whole
clue chain using the real interactables and writes `story_test.txt`
(see [Docs/story_test_output.txt](Docs/story_test_output.txt)):

```bash
"Builds/macOS/Stralau30.app/Contents/MacOS/Stralau 30" -capture "$PWD/Captures"
```

All characters and events are fictional.
