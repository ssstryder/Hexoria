# Architecture

## Assemblies

Dependencies point one way and are enforced by assembly definitions.

```
Hexoria.Core          rules and maths; no Unity references at all
   ^
Hexoria.Data          ScriptableObjects that describe content and balance
   ^
Hexoria.Presentation  board and match views, camera, input, picking, dice
   ^
Hexoria.Online        network link, online session, saved seats, internet rooms
   ^
Hexoria.UI            HUD (UI Toolkit)

Hexoria.Editor        import rules, content and scene builders, builds (Editor only)
Hexoria.DevTools      capture tools and a scripted player for tests (development builds only)
```

Planned: `Hexoria.AI` (Phase 5), which will depend on Core and Data only.

Core has no engine references, so the same rules can run in a client, a host or a dedicated server, and most tests need no scene.

## Hex grid

- Pointy-top, axial `HexCoord(Q, R)`. Directions run counter-clockwise from east: E, NE, NW, W, SW, SE.
- `VertexCoord(hex, North|South)`: every corner is the north or south corner of exactly one hex, so its identity is unique.
- `EdgeCoord(hex, 0..2)`: every side is owned by the hex that sees it to its E, NE or NW.
- `HexLayout` converts to plane positions and back. World X is plane X; world Z is plane Y.
- `BoardTopology` lists the hexes, corners and edges of a board, with adjacency and coastlines.

Settlements are keyed by `VertexCoord` and roads by `EdgeCoord`. Both are small values that are cheap to send.

## Map generation

`MapGenerator.Generate(settings, seed)`:

1. Place harbours evenly along the outer coast, starting from a random edge. They never share a corner.
2. Split terrain and numbers by weight (largest remainder), then shuffle them.
3. Swap tiles while the penalty score does not get worse; restart if the result is not fair.
4. Measure the finished board with `FairnessReport`, independently of the generator's own score.

A fair map has no neighbouring 6s and 8s, no equal neighbours, and stays within the limits set in `RULES_Standard.asset`
for the best building site, terrain clusters and resource balance. It uses integers and sorted lists only, so a seed gives
the same map everywhere.

## Runtime flow

`BoardSession` owns the current map and raises `BoardChanged`. `BoardView`, `TileSelector` and `BoardHud` listen to it, and none
of them changes the board. Picking casts a ray at the tile models, then the grid names the hex at the hit point. `BoardView` pools its pieces between maps.

The sea and the sand bed depend on the outline of the land, so `SeaMeshBuilder` makes them in code. The sea is a set of rings of
triangles around the island, fine near the coast and larger farther out, 400 m in every direction. The camera always looks down,
so it can never show an end or a horizon; a test checks this for every zoom, corner and several window shapes. `Hexoria/Ocean` moves
the waves and draws the surf from the distance to the coast (`SeaShape`), which is stored in the mesh. `BoardAssembly` then shows the board being put together. The map is
playable from the first moment: a click or the first event of the match ends the show, and a match already under way skips it.

**Life on the board** (`Presentation/Life`) is decoration: it never touches the match, is not sent over the network and has no
colliders. `BoardLife` runs all of it with one clock. A `LifePart` computes its pose from the time alone. `Wanderer` walks a round
(sheep, cart, tumbleweed), `Flyer` circles (birds), `Spinner` turns (windmill), `Drifter` hovers (clouds), `Floater` rocks and sails
(boats). Trees, wheat and grass bend in the `Hexoria/Terrain` shader; Blender stores how far each point bends in a second UV map.
`BoardLife` sets the wind for all shaders.

## Match

```
MatchHud, PlacementController --command--> MatchSession --> MatchEngine.Execute
                                                              |  refused: a Refusal, nothing changed
                                                              |  accepted: MatchState changed, list of events
views, HUD <--Presented (one step at a time)-- MatchPresenter <--Applied--
```

- `MatchEngine` (Core) is the only code that changes a `MatchState`. Each handler checks everything before its first change, so a
  refused command has no effect. Setters are internal to Core.
- `MatchRules` holds every number and is built from `MATCH_Standard.asset` for the number of players.
- `Placement` and `TradeRules` answer "is this allowed?" for both the engine and the interface, so previews cannot disagree with
  the rules.
- `MatchState.SeatToAct` is who everyone is waiting for: a player who must discard, then one with an open offer, then the current one.
- `MatchSession.Submit` returns nothing. Results arrive as events, from the engine or from a host.
- `MatchPresenter` queues events and holds later ones back until the dice have landed. While it is busy the interface is locked.
- `SeatGuard` decides whose hand is on screen when several people share it.
- `HandFan` shows that hand as cards, or as backs while it is covered. A dialog that asks for resources connects to it, so a card pressed
  in the hand and one pressed in the dialog do the same. `CardFace` is the only place that draws a card. `CardStage` holds up a card that
  was bought or played; a bought card is only shown to its owner.
- `MatchSnapshot` saves and restores a complete match, including the deck order. `MatchStateCheck` refuses any restored state that a
  real match could not reach. It is for the authority only and must never be
  sent to a client.

## Online play

```
OnlineHud, MatchHud --> OnlineSession --> RoomClient ==bytes==> RoomHost --> MatchEngine
      ^                      |                ^                    |
      '---- MatchSession <---'                '==filtered copy=====' one per player
```

- **The room is plain C# in `Core/Online`.** `RoomHost` is the authority: members, seats, the match, its clock and the save.
  `RoomClient` asks and remembers the latest answer. Both only see bytes and numbered connections, so they are tested without a
  network, and the host can move to a dedicated server without changes. The host's own player uses the same messages as everyone.
- **What a player may know.** `MatchView` makes a copy of the match for one seat: the order of the deck, other hands and other cards
  are replaced by "unknown". Every accepted command sends each player their own copy and their own events, a few kilobytes. Nobody
  computes results locally, so copies cannot drift apart, and coming back uses the same message as playing on.
- **What a player may do.** The seat of a command comes from the connection, never from the message. Messages are read to the end
  before anything happens; damaged ones close the connection. Length, rate and unintroduced connections are limited.
- **Coming back.** The host gives each member a random token. After a lost connection the client keeps trying with it. After 30
  seconds, or at once when a player leaves on purpose, `StandIn` does only what the others need: roll, discard, decline, end the turn.
  `TurnClock` uses the same stand-in when a turn limit runs out. With nobody connected the match waits.
- **When the host's computer stops.** The host writes the room to disk after every command. "Resume the match I hosted" opens it
  again and the others return by themselves. Internet rooms do not have this yet, because their address dies with the host.
- **Transport.** `NetcodeLink` sends named messages with Netcode for GameObjects. `OnlineSession` ties the room to the scene.
  `InternetRooms` finds rooms by code or quick match through Unity Multiplayer Services and a relay; it is only offered when a Unity
  Cloud project is linked.
- **Versions.** The first message carries a fingerprint of all rules and one generated board per table size. Different content is
  refused before it can cause a different match.
- `MatchSession` hides the difference: it runs an engine for a match on one computer or follows a host. `LocalSeat` tells the
  interface which. While dice are in the air it holds back later updates.

## Phones

`PhoneTable` owns a table: it opens `PhoneServer` (HTTP on the local network, one port from 8080), seats the phones and starts the match on
`MatchSession`. `PhoneView` writes what one player may see as JSON, `PhoneCommands` turns a request into a match command, and `PhoneNews`
tells a player what happened to them. The page is in `StreamingAssets/Phone` and has no dependencies.

- The address in the QR code holds the key of the table; joining returns a secret token for the seat, and every request carries it.
- Views are pushed over one open connection. While dice roll or pieces land on the computer, phones wait, so they never spoil a result.
- The match does not wait forever for a phone that is gone: the table can let a stand-in act for it.

## Menus, settings, sound and effects

None of this is part of a match, and none of it is sent over the network.

- `MenuHud` is one column with four pages: main menu, menu of a match, settings, how to play. It opens and closes other parts and holds
  no game logic. A match does not pause for it, and in a waiting room it leaves the room alone. The main menu shows the living board behind it, through `BoardCamera.Showcase`. While a
  page is open the board hears neither pointer nor keyboard, and the panels behind it are disabled. Escape goes back one step.
- `HelpPage` takes every number, cost and card from the rules asset, so the text cannot disagree with the game.
- `SettingsKeeper` holds `GameSettings`, raises `Changed` and writes `settings.json` in the player's data folder once a change has
  settled. Values from a damaged file are brought back inside their limits. `SettingsApplier` passes picture and comfort settings on. It
  uses a copy of the render pipeline asset, never the asset itself, and restores what it changed when it stops.
- `SoundBank` (`SOUND_Default.asset`) lists every sound with its variants, volume, pitch change and shortest gap. `SoundPlayer` plays them
  on 16 voices. `BoardSounds` decides which moment of the board and the match makes which sound; `UiSounds`
  does the same for buttons, and `MatchHud` for the last seconds of a turn. Views raise small events when something
  touches the board (`DiceView.Bounced`, `PieceView.Landed`, `BoardAssembly.Landed`, `ProductionEffects.Gained`), so sound and picture
  agree. `MusicPlayer` follows the state of the match. `Ambience` mixes sea and birds by where the camera looks.
- `BoardEffects` owns one particle system per kind of effect and tells it where to emit. Nothing is created during a match.
- Old events are never shown or heard again: a player who comes back receives the state of the match, not its history. Tests and tools
  set `MatchPresenter.Instant`, which leaves out effects and match sounds.

## Expansions (Phase 5)

Terrain and resources use string ids and are looked up in a `ContentCatalog`, so new content does not change core enums. An
expansion manager will merge catalogues and check compatibility.
