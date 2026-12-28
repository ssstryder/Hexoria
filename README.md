# Hexoria

A 3D multiplayer strategy board game for 2 to 6 players: settle a hexagonal island, gather resources, trade and expand.

**Status: Phase 4 (menus, sound and effects).** Two to six people can play a whole match with their phones
around one screen (**Local**), or each at their own computer over a local network (**Multiplayer**). Rooms over the
internet are written but have never been run: they need a Unity Cloud project. There are no computer opponents yet. See [Docs/STATUS.md](Docs/STATUS.md) for exactly what works.

![A six-player match](Docs/images/match_6p.jpg)

## Requirements

- Unity 6000.7.1f1 (Unity 6.7 LTS)
- Blender 5.3 or later, only to change 3D models

## Run it

Open the `Hexoria/` folder in Unity Hub, open `Assets/Scenes/Game/Board.unity` and press Play. In the main menu choose
**Local, with phones** or **Multiplayer**; both are described below. In a multiplayer match your hand lies at the bottom as cards, one for
each resource, and you press a card to trade it. The line above it always says who acts and what they can do.

| Input | Action |
| --- | --- |
| Left click | Place a piece or the raiders; otherwise select a tile (click it again to clear) |
| Left drag, W A S D | Move |
| Right drag, Q / E | Turn |
| Scroll | Zoom |
| F / R | Focus the selected tile / show the whole board |
| Esc | Menu with settings and the rules; goes back one step |

## Local, with phones

Choose **Local, with phones** in the main menu. The computer shows the island and a QR code. Every player opens it with the camera of
their phone, types a name and plays from there; only they see their hand. Nothing is installed. Phones and computer must be on the same
Wi-Fi network, and not a guest network, because those keep devices apart. A phone that sleeps or loses the network returns to its seat.

## Multiplayer

Choose **Multiplayer** in the main menu.

- **Same network:** one player presses **Open room** and tells the others the address shown. They type it and press **Join**. macOS
  asks once whether the game may use the local network; allow it. The host's firewall must let the game accept connections.
- **Internet:** link the project to Unity Cloud (Edit > Project Settings > Services) and turn on Authentication, Lobby, Relay and
  Matchmaker. Joining by code and quick match then appear in the same tab. Until then the game does not offer them.
- A player whose connection drops returns to the same seat. If the host's computer stops, the host presses **Resume the match I
  hosted**. This works for rooms on the local network only.

## Rules in short

Reach 10 points on your own turn. A settlement is worth 1, a city 2, a Landmark card 1, and the Great Road and Night Watch titles 2 each.

1. **Setup:** everyone places a settlement and a road, then again in reverse order. The second settlement gives its first resources.
2. **Roll:** every region with the rolled number pays its settlements 1 and its cities 2. On a 7, hands over 7 lose half, then the
   player who rolled moves the raiders, which block a region, and robs a neighbour of it.
3. **Trade and build:** trade with the bank (4:1, or better at a harbour) or with players, who can accept, decline or counter.

The game has a longer version under **How to play**. All numbers are in `Assets/ScriptableObjects/GameModes/MATCH_Standard.asset`.

## A page about the game

`Apresentacao/Hexoria.html` explains the game in Portuguese, with the cards, a small island to roll dice on and the gameplay video. It is
one file with everything inside. Text and style are in `Tools/page/page.html`; `python3 Tools/page/build.py` makes the file again.

## Commands

Close the project in Unity first, except for `verify`.

```bash
Tools/unity.sh verify                                             # all tests, in parallel
Tools/online.sh                                                   # six copies of the development build play one match
node Tools/phones.mjs <address> <count>                           # simulated phones join a table and play
Tools/unity.sh run Hexoria.Editor.HexoriaSceneBuilder.BuildAll    # create missing content, rebuild the board scene
Tools/unity.sh run Hexoria.Editor.HexoriaBuild.MacDevelopment     # development build in Build/Dev
blender --background --factory-startup --python-exit-code 1 --python Blender/scripts/build_library.py    # rebuild and export all models
python3 Tools/audio/build_audio.py                                # rebuild all sounds and music (needs numpy and scipy)
```

A development build started with `-hexoriaCapture <folder>` photographs every board size, logs frame times and quits.
Copies on one computer need their own `-hexoriaProfile <name>`, or they share one saved seat.
With `-hexoriaMatch <folder>` it plays scripted matches and photographs each kind of moment, and with `-hexoriaMenus <folder>` the menus
and effects. Use absolute paths.

**Gameplay video:** build with `Tools/unity.sh run Hexoria.Editor.HexoriaBuild.MacFilming`, then start `Build/Film/Hexoria.app` with
`-hexoriaTrailer <absolute folder>`. Scripted players play and every frame is saved as a picture. Join them with
`swift Tools/video/encode.swift <folder> <silent.mp4> 60 9000000` and add music with
`swift Tools/video/music.swift <silent.mp4> <music.wav> <out.mp4>`.

The game is silent in batch mode and with any `-hexoria…` argument except `-hexoriaProfile`, so tests disturb nobody.

## Documentation

- [Status, known issues and unfinished work](Docs/STATUS.md)
- [Development plan, milestones and risks](Docs/DEVELOPMENT_PLAN.md)
- [Architecture](Docs/ARCHITECTURE.md)
- [Decisions](Docs/DECISIONS.md)
- [Asset pipeline](Docs/ASSET_PIPELINE.md)
