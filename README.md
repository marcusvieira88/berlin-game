# Stralau · 30 Minutes

A 3D survival game for Unity, set on the Stralau peninsula in Berlin-Friedrichshain.

It is the afternoon of 26 December. A storm surge is rolling up the Spree, and the strip of land at
Markgrafendamm, the only link between Stralau and the rest of Berlin, has already been washed away.
In **30 real-time minutes** a giant wave reaches **Alt-Stralau 13** and then floods the whole city.

**Marcus** (38, from Brazil) and **Avgu** (34, from Israel) are at home in **flat 303 on the 4th floor
of Alt-Stralau 13**. You pick one of them; the other stays at your side, gives hints and can be told to
wait or follow. Jonas Krüger from the top floor has a motorboat, the SPREEPERLE. Find its key, talk
your neighbours into coming along (families with kids, old people who speak half German, a caretaker
who would rather finish his cake) and get as many of them as possible onto the boat before the water
arrives.

![Choose Marcus or Avgu](Docs/screenshots/00_intro_character_select.jpg)

| Third person in flat 303 | Alt-Stralau 13, 14 and 15 from the street |
|---|---|
| ![](Docs/screenshots/01_third_person_flat_303.jpg) | ![](Docs/screenshots/03_houses_street_side.jpg) |
| **Spree side** | **From above: three houses, shared garage, two ramps** |
| ![](Docs/screenshots/04_houses_spree_side.jpg) | ![](Docs/screenshots/05_houses_aerial.jpg) |
| **Frau Schulz (82) and Bruno, flat 301** | **The Okafors, flat 306** |
| ![](Docs/screenshots/06_frau_schulz_301.jpg) | ![](Docs/screenshots/09_okafor_family_306.jpg) |
| **Café Spreeblick: Gordon, Yusuf, Sofia** | **Krüger's flat 128 (DG)** |
| ![](Docs/screenshots/10_cafe_spreeblick.jpg) | ![](Docs/screenshots/11_flat_128.jpg) |
| **Stair tower** | **Keller (-1): cages 087–129** |
| ![](Docs/screenshots/07_stairwell.jpg) | ![](Docs/screenshots/12_keller_cages.jpg) |
| **Tiefgarage (-2) with Doppelparker lifts** | **Ramp in (next to no. 13)** |
| ![](Docs/screenshots/13_tiefgarage_doppelparker.jpg) | ![](Docs/screenshots/14_ramp_einfahrt.jpg) |
| **Günter and Ilse feeding the swans** | **Kim, Mila and Luna outside no. 15** |
| ![](Docs/screenshots/15_shore_swans.jpg) | ![](Docs/screenshots/16_kim_mila_luna.jpg) |
| **The SPREEPERLE at the jetty** | **The wave** |
| ![](Docs/screenshots/17_jetty_boat.jpg) | ![](Docs/screenshots/20_wave_over_the_roofs.jpg) |

![Stralau peninsula from above](Docs/screenshots/02_aerial_peninsula.jpg)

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
| 1 / 2 (intro) | play as Marcus / Avgu |
| WASD / mouse | move / look (third person) |
| V | switch first / third person |
| Shift | sprint (uses stamina) |
| Space | jump; swim up |
| Ctrl or C | dive |
| E | use / open / read / talk |
| 1–9 | choose an answer in a conversation |
| F | phone flashlight |
| Esc | pause: resume or **restart** (R) |
| F9 | debug: fast-forward time ×15 |
| W/S, A/D (in the boat) | throttle, steer |

## The story (spoilers)

1. You start in **flat 303** (Alt-Stralau 13, 4.OG). The radio is running. Your partner says
   Jonas Krüger from the DG has a boat, the **SPREEPERLE**, and that **Frau Schulz in 301** knows him.
   A voicemail from Jonas on the phone says the same: Gordon the caretaker has his spare key.
2. **Frau Schulz** (82, flat 301, with her dachshund Bruno) sends you to **Gordon**, the caretaker,
   who is in the **Café Spreeblick** on the ground floor of Alt-Stralau 14. She also tells you
   who else is still in the house.
3. **Gordon** (50) gives you the spare key to **flat 128**.
4. In flat 128 (DG, end of the corridor) Jonas' note says the boat key is in his **cellar cage 128**
   behind a padlock. The code is the last two digits of his **parking space** plus the last two
   digits of the **year the boat was built**.
   * Parking space: the sign on the upper platform of a **Doppelparker** in the flooding Tiefgarage,
     or ask **Emma Okafor** (7): *"171, like my birthday!"*
   * Build year: the framed photo in flat 128, or ask **Mila** (9) outside no. 15: *"1987!"*
5. **Keller (-1)** of no. 13: open cage 128 with **7187** and take the boat key.
6. Get everyone to the SPREEPERLE at the jetty east of no. 15. Everyone following you who is within
   25 m boards with you. Then race the wave down the Spree to the THW rescue ship east of Insel der Jugend.
   The ending tells you how many neighbours (and dogs) you saved.

**Neighbours you can save (13):** Frau Schulz (and Bruno), stubborn Herr Becker in 302 (he only comes
if Frau Schulz is with you), the Okafor family in 306 (Chidi, Lena, Emma, Noah), Gordon, Yusuf the
barista and Sofia the student in the café, Kim and Mila (and Luna the golden retriever) outside no. 15,
and Opa Günter and Oma Ilse at the shore, who need some convincing. The old people speak English mixed
with German.

**Animals:** dogs, foxes in the green areas (they run away), beavers near the bank (they dive),
ducks and swans on the water, gulls overhead.

You can die by drowning: in the flooded garage or cellar, trying to swim the breach at Markgrafendamm,
or running out of stamina in the river. Or the wave catches you.

### How the water works

* **River** (`FloodController.OuterKeys`): rises from normal level to 1.6 m by minute 25. The streets
  flood in the last 3 minutes.
* **Underground** (`FloodController.UndergroundKeys`): the ramps let water into the shared car park
  from minute 3. It is knee-deep by minute 13 and waist-deep by minute 21. The cellar floods from
  minute 21 and is full by minute 28.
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
* **Alt-Stralau 13, 14 and 15** (`House.cs`) use the real OSM footprint (the three houses share the
  same shape) and follow the architect's floor plans and section:
  * levels from the section: Tiefgarage -3.85, Keller -2.50, EG ±0, 1.–4.OG every 2.75 m,
    DG +14.05, roof +16.80
  * a stair tower with switchback stairs and the lift on the street side, and a central corridor
    towards the Spree with four flats on each side. East side x01–x04 from the stairs to the Spree,
    west side x05–x08 back again (x = 3 for no. 13, 2 for no. 14, 1 for no. 15)
  * DG with flats 127, 129 and the big Spree-end flat 128; a roof exit
  * the Café Spreeblick in the west half of no. 14's ground floor, with a terrace towards no. 13
* **Underground** (`Underground.cs`): the Keller of no. 13 with tenant cages numbered 087–129; a cellar
  lobby under the stair towers of no. 14 and 15. Each house has a **Schleuse** (fire door) from its
  Keller into the **shared Tiefgarage** under the forecourt. The garage has Doppelparker car lifts, the
  **way in down the ramp next to no. 13** and the **way out up the ramp next to no. 15**.
* **Lifts** (`Gameplay/Elevator.cs`): every house has a working lift from the Keller (K) to the DG.
  Press **E** on the call button, then on a floor button in the cabin. Neighbours and dogs standing in
  the cabin ride along. When the water reaches the Keller, the lift refuses to go down there.
* **People and animals** (`Characters/`) are built from primitives with a procedural walk cycle.
  Followers walk along the trail you leave, so they take the same stairs and doors you took.
* **Voices** (`Gameplay/Voice.cs`, `Tools/voices.py`): the radio plays an emergency broadcast over the intro,
  and every neighbour speaks their lines. The old Stralau neighbours use German voices, so their broken
  English has a German accent. The game lists every line itself
  (`"Stralau 30" -batchmode -voicelines lines.tsv`). `Tools/voices.py` speaks each line with macOS speech
  synthesis and encodes it as Ogg with ffmpeg into `Assets/Resources/Voices`. Rerun both after changing any dialogue.
* **Marcus** wears the yellow shirt of the Brazilian national team (MARCUS 10). **Avgu** is just as tall and
  dresses hip-hop: an oversized black Kanye West tee, baggy olive cargos, chunky sneakers and a gold chain.
* Everything else is generated in code: meshes, textures, materials and sound effects. The repo contains
  no third-party art.

> **About Street View:** Google Street View imagery can't be downloaded or used as game data
> (licensing and API terms). The footprints come from OpenStreetMap, the layout from the floor plans,
> and the facade style is an approximation. The floor plans and photos used as reference are not part
> of this repository.

## Code map

```
Assets/Scripts/
  Core/GameBootstrap.cs      entry point, boat placement, -capture screenshot/story test mode
  World/WorldBuilder.cs      terrain, OSM buildings, streets, bridges, piers, trees, skyline
  World/House.cs             Alt-Stralau 13/14/15 after the floor plans: facade, tower, flats, DG, roof
  World/Underground.cs       Keller with cages, Schleusen, shared Tiefgarage with Doppelparkers, 2 ramps
  World/BuildKit.cs          shared building helpers (walls with openings, doors, signs, props)
  World/Site.cs              levels, house frames, underground rectangles
  Characters/Humanoid.cs     procedural people (Marcus, Avgu, neighbours) + walk animation
  Characters/Npc.cs          neighbours: dialogue options, follow/wait, boarding, breadcrumb trail
  Characters/Animal.cs       dogs, foxes, beavers, ducks, swans, gulls
  Gameplay/Cast.cs           who lives where, their dialogue, story props, open/locked doors
  World/MeshBuilder.cs       combined procedural meshes
  World/Mats.cs              procedural materials/textures
  Gameplay/GameManager.cs    clock, objectives, items, notes, keypad, dialogue, followers, win/lose
  Gameplay/FloodController.cs river + underground water levels
  Gameplay/Wave.cs           the wave
  Gameplay/Boat.cs           boats, driving, rescue ship
  Gameplay/Atmosphere.cs     afternoon storm, rain, lightning, underwater fog
  Gameplay/Story.cs          all narrative text
  Player/PlayerController.cs third/first person, wading, swimming, breath, stamina, flashlight
  UI/Hud.cs                  HUD and screens (IMGUI)
Tools/osm_to_unity.py        OSM → Unity data pipeline
```

### Automated check

A player build started with `-capture <dir>` renders the views above. It then plays through the whole
clue chain, including the conversations, using the real interactables and writes `story_test.txt`
(see [Docs/story_test_output.txt](Docs/story_test_output.txt)):

```bash
"Builds/macOS/Stralau30.app/Contents/MacOS/Stralau 30" -capture "$PWD/Captures"
```

Apart from Marcus and Avgu, all characters and events are fictional.
