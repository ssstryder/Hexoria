# Hexoria

A 3D multiplayer strategy board game for 2 to 6 players: settle a hexagonal island, gather resources, trade and expand.

**Status: Phase 4 (menus, sound and effects).** Two to six people can play a whole match with their phones
around one screen (**Local**), or each at their own computer with a direct connection or Unity Relay (**Multiplayer**).
One person can play against one to five computer opponents (**Single player**). The same game runs in a browser, and
browsers and the Windows and Mac apps can share a table. See [Docs/STATUS.md](Docs/STATUS.md) for exactly what works.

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

## In a browser

Build with **Hexoria → Build Web**, then run `node Tools/WebShell/pack.mjs` and `node Tools/WebTest/serve.mjs`, and open
`http://127.0.0.1:8080/`. In **Multiplayer**, **Create a room** opens a private room and **Copy invite link** gives the address
to send to friends. They open it, choose a name and press **Join room**. Direct and LAN rooms and the phone mode need
the app. [Docs/WEB_DEPLOYMENT.md](Docs/WEB_DEPLOYMENT.md) (Portuguese) covers building, testing and publishing.

## Language

Hexoria starts in English. Choose **Settings → Language → Português (PT)** for European Portuguese.
To return to English, choose **Definições → Idioma → English**. You can also change this in the pause menu.
Each phone has its own language button. Choose **Português (Portugal)** before joining or tap **PT** during play.
The browser remembers the choice for that table address.

## Local, with phones

Choose **Local, with phones** in the main menu. The computer shows the island and a QR code. Every player opens it with the camera of
their phone, types a name and plays from there; only they see their hand. Nothing is installed. Phones and computer must be on the same
Wi-Fi network, and not a guest network, because those keep devices apart. A phone that sleeps or loses the network returns to its seat.

The computer automatically saves one local match. To continue, choose **Local, with phones** and then **Resume local match**.
Scan the new QR code and enter the name shown for your seat. Players can return in any order. Keep the code within your group,
as anyone with it can claim an open seat by name. Starting another match asks before replacing the save. Victory clears it.

## Multiplayer

Choose **Multiplayer** in the main menu.

- **Direct invitation** — Choose **Host direct game** and **Create automatically**.
  The game asks a compatible UPnP router for its public IPv4 address and a temporary UDP mapping.
  For manual setup enter a reachable IPv4 address (default UDP 7777) or leave it blank for LAN,
  then choose **Create manually or on LAN**. Select **Copy code**. Friends paste the exact case-sensitive
  `HX-` invitation into **Room code** and select **Join with code**. A new room generates a new code.
  Share it privately. It contains the host address and a random room key. Direct traffic is unencrypted.
  Direct mode needs no directory or Relay service. It cannot bypass CGNAT and has no automatic host migration.
  The game leaves firewall settings alone. It asks for a five-minute lease, renews it while hosting
  and requests removal when leaving. A confirmed mapping does not guarantee internet reachability.
  If the host is unreachable, use a Relay room instead.
- **Same network:** one player presses **Open LAN room** and tells the others the address shown. They type it and press **Join**. macOS
  asks once whether the game may use the local network; allow it. The host's firewall must let the game accept connections.
- **Private VPN:** use the host's VPN IPv4 address in **Address of the room**. Keep the port shown by the host
  (default UDP 7777). Everyone presses **I am ready**, then the host presses **Start match**.
- **Relay:** everyone needs the same build linked to the Hexoria Unity Cloud project. Choose **Create online room (Relay)**, then **Copy code**.
  Friends enter the room code under **Multiplayer** and press **Join with code**.
  Use the same build on all computers. Use the in-game leave button to transfer hosting.
  Stay in the match during reconnection. An abrupt host disconnect took over two minutes to recover in testing.
- **Quick match** — Search for an unlocked public Relay room with an open seat, the same game version and matching rules.
  If none is found in about eight seconds, the game creates a public room. Wait for others to join, then ready up.
  For a group of friends who want a private room, use **Create online room (Relay)** instead.
- **LAN recovery** — If the host's computer stops, the original host presses **Resume the match I hosted**.

### Save an online match and play later

1. The current host opens the leave dialog and chooses **Save and close for everyone**.
   Wait for the confirmation before closing the game. This replaces the one online save on the host's PC.
2. On the same PC and profile, choose **Multiplayer → Resume saved match**.
   Select a private Relay room or a direct connection. Everyone should use the same game version.
3. Use **Copy invite** beside each guest's name and send that code privately to that player.
   Each invitation grants access to one seat and its hand. Direct invitations also include the host address.
4. Guests paste their own code into **Room code** and select **Join with code**.
   If a guest leaves the waiting room, copy a fresh invitation for them.
5. Once everyone is connected the host selects **Continue match**. The turn clock stays paused until then.

Closing the program without saving does not create this checkpoint. The host can save again to update it.

### Windows

Use **Hexoria > Build Windows** in Unity. Distribute the contents of `Build/Windows` together,
excluding the backup folder ending in `DontShipItWithYourGame`. Extract the ZIP before opening `Hexoria.exe`.

To package the Windows build, set `GameVersion` in `Tools/Hexoria.iss` to the game's version and compile it
with Inno Setup 7 (`ISCC.exe Tools/Hexoria.iss`). Share `Build/Hexoria-Setup.exe` on its own.

For a local network test, use **Hexoria > Build Windows (Development)** and run
`./Tools/online.ps1 -Players 2` in PowerShell. It runs separate processes on the same PC and compares
their final results and seats. Add `-Relay` to use the live Unity service with distinct anonymous profiles and
a private room code. Logs and the temporary invitation are under `Build/Reports/online-*`.
Use `./Tools/online.ps1 -Players 3 -Quick` to test an empty matchmaking pool followed by two joins
without invitation codes. Each run uses a distinct pool so the test clients only search for one another.
Use `./Tools/online.ps1 -Players 3 -Direct` to test direct invitations on loopback, including
rejection of a truncated code and a bare address before a successful join.

Run `./Tools/online.ps1 -Migration leave` or `./Tools/online.ps1 -Migration drop` to test three players
over Relay. On a guest's turn from turn five onwards, the host requests a normal exit or the script terminates the host process.
The two remaining players must retain their seats, hands and state version, agree on a single new host
and finish with matching results.
Use `./Tools/online.ps1 -Migration guest` to interrupt one guest's Relay connection while keeping the
original host. The script checks all three seats and reports recovery time and lobby event errors.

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
