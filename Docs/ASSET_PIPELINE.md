# Asset pipeline

```bash
blender --background --factory-startup --python-exit-code 1 --python Blender/scripts/build_library.py
```

This writes the palette texture, one FBX per asset in `Hexoria/Assets/Art/Models`, `Blender/HexoriaLibrary.blend`,
`Blender/asset_manifest.json` (triangle counts) and a contact sheet in `Blender/previews/library.png`. It stops before exporting
anything if a model is over its triangle budget or leaves the hex footprint.

Unity applies import settings by itself (`HexoriaImportRules`). Existing prefabs pick up new geometry. For a **new** model, run
**Hexoria > Create Missing Content** to get its prefab, then reference it from a ScriptableObject.

## Portuguese buildings

To refresh these four FBX files, the library and the corresponding icons, run from the project root:

```bash
blender --background --factory-startup --python-exit-code 1 --python Blender/scripts/build_library.py -- --only PCE_Settlement_01,PCE_City_01,BLD_Harbor_01,ENV_Boat_01
blender --background --factory-startup --python-exit-code 1 --python Blender/scripts/phone_art.py -- --buildings-only
blender --background --factory-startup --python-exit-code 1 --python Blender/scripts/card_art.py -- --only Settlement,City
```

The FBX filter still rebuilds and checks the full library, palette, manifest and animation placements.
Phone WebP images go straight into StreamingAssets. Copy only the updated ICO_Settlement, ICO_City and ICO_Team_0 through ICO_Team_5 PNG files from Blender/card_renders to Hexoria/Assets/Art/Cards.

## Portuguese landscapes

The terrain layouts in `terrain.py` use local details from `landscape.py`. Run the following from the repository root to regenerate the eleven terrain models and six phone images.

```bash
blender --background --factory-startup --python-exit-code 1 --python Blender/scripts/build_library.py -- --only HEX_Forest_01,HEX_Forest_02,HEX_Farmland_01,HEX_Farmland_02,HEX_Pasture_01,HEX_Pasture_02,HEX_Mountain_01,HEX_Mountain_02,HEX_Quarry_01,HEX_Quarry_02,HEX_Desert_01
blender --background --factory-startup --python-exit-code 1 --python Blender/scripts/phone_art.py -- --terrain-only
```

Check `life.json` against the existing animation paths whenever seeded placement changes. Keep the centre clear for number tokens and the outer rim clear for roads and buildings.

## Roads and raider

Run these commands from the repository root. The first updates two FBX files and the library. The second publishes the selected cards and icon to Unity and the phone client. The third renders the six team roads and the neutral raider for phones.

```bash
blender --background --factory-startup --python-exit-code 1 --python Blender/scripts/build_library.py -- --only PCE_Road_01,OBJ_Raider_01
blender --background --factory-startup --python-exit-code 1 --python Blender/scripts/card_art.py -- --only Patrol,RoadCrew,Road --publish
blender --background --factory-startup --python-exit-code 1 --python Blender/scripts/phone_art.py -- --routes-only
```

## Conventions

| Topic | Rule |
| --- | --- |
| Names | `HEX_` terrain, `BLD_` buildings, `PCE_` player pieces, `ENV_` environment, `OBJ_` game objects, `RES_` resource symbols, then `Name_01` |
| Scale | 1 unit = 1 hex corner radius = 1 m |
| Pivot | Bottom centre. Harbour: middle of its coastal edge, sea towards +Z in Unity |
| Heights | Tile top 0.20, sea 0.09, sand 0.115. `THEME_Default.asset` must match `terrain.py` |
| Clear zones | Radius 0.33 around the centre (number token) and the sandstone rim (roads, settlements) |
| Colour | Palette UVs only. Append new colours at the end of `palette.py` |
| Team colour | `PCE_` models have a second material slot for the parts painted in the player's colour. Slot order matters |

## Asset list

| Group | Done (first version) | Still needed |
| --- | --- | --- |
| Terrain | Forest, farmland, pasture, mountain, quarry (2 each), desert. The sea is built in Unity to fit each map | Expansion terrain |
| Buildings | Harbour | Bridges, trading and special buildings |
| Player pieces | Road, settlement, city, in 6 team colours | A distinct shape per player style |
| Environment | Pines, broadleaf trees, rock, bush, sheep, fence, hay, cactus, barrel, crate, boat; and the moving ones: birds, cloud, windmill sails, cart, tumbleweed | More variants |
| Objects | Number token, harbour sign, selection frame, raider, die, dice tray, site and road markers | Cards, player and victory markers, trade indicators |
| Resources | Timber, clay, grain, wool, ore | 2D icons |

Fonts (Young Serif, Instrument Sans, IBM Plex Serif) use the SIL Open Font License. The licence files are beside them.

## Things that move

- A plant bends in the wind when it is made with `Kit.rooted(bend, height, phase)`. This fills the UV map `Sway`; no more is needed.
- `terrain.live(tile, model, at, route, ...)` places a moving model on a tile. The build writes all places to
  `Art/Models/life.json`, and **Create Missing Content** puts them in the tile prefabs again on every run.
- The prefabs in `Prefabs/Life` hold speeds, pauses and sizes. They are created once, so changes made in the Inspector stay.

## Card pictures

`Blender/scripts/card_art.py` renders the pictures on the cards and the small symbols from the same models as the board:

    blender --background --factory-startup --python-exit-code 1 --python Blender/scripts/card_art.py

It writes to `Blender/card_renders`, never into the game: `CARD_*.png` (384 x 512, no text, no frame) and `ICO_*.png` (128 x 128,
transparent). The game reads `Hexoria/Assets/Art/Cards`. There only the symbols are these renders. The ten resource and
development cards were made by the owner with ChatGPT and are shown whole, with their own frame and text. The interface draws nothing over
them except the amount chosen in a trade. `Tools/cards/import_cards.py <folder>` puts such cards into the game: it sets the size
(resources 768 x 1024, development cards 492 x 800, backs 560 x 800) and makes the background outside the rounded corners transparent. With `--backs <picture>` it cuts the two backs out of one picture:
`CARD_Back` for resources and `CARD_BackDevelopment` for development cards.

The rules painted on Levy and Patrol were wrong. Importing takes those letters off the parchment and prints the right rule (`TEXTS` in the same
script, set in PT Serif, which macOS has). `--texts` does only that, on the cards already in the game. The other cards keep their painted text.

## Pictures for the phones

`python3 Tools/cards/import_cards.py --phone` makes small copies of the cards and symbols, and `Blender/scripts/phone_art.py` (run by Blender
like `build_library.py`) renders regions, settlements, cities and the raiders from above. Both write to `StreamingAssets/Phone`.
`phone_art.py` also renders `ICO_Team_0` to `5`, the houses beside the players' names, into `Blender/card_renders`; copy them to `Art/Cards`.

## Sound and music

`Tools/audio/build_audio.py` writes every WAV file in `Hexoria/Assets/Audio` from code: `Music/MUS_`, `Ambience/AMB_` and `SFX/SFX_`.
With `--check` it only tests the files that exist (length, level, clipping, loops). Import settings are applied by `HexoriaImportRules`:
effects are mono and stay in memory, music and ambience are streamed.

**A new sound:** add a name at the end of `SoundId`, add the file as `SFX_<name>.wav` (or `_1`, `_2` for variants) and run **Hexoria >
Create Missing Content**. It adds the sound to `SOUND_Default.asset`; volumes set there by hand stay. Then call it from `BoardSounds`.

## Effects

`HexoriaEffectsBuilder` creates the particle prefabs in `Prefabs/Effects` once. Changes made in the Inspector stay. Delete a prefab and
run **Create Missing Content** to get the original back.
