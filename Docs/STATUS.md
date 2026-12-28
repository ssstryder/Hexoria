# Status

Phase 4, last checked 28 December 2026.

## Works

- A complete match for 2 to 6 people: setup, dice, production, building, trading, cards, raiders, titles and victory
- Local: the computer shows the island and a QR code, and every player plays in the browser of their phone
- Multiplayer over a local network: a waiting room, seats, a turn limit, and every player on their own screen
- The host decides everything. Each player receives only what they may know; other hands, cards and the deck stay on the host
- Coming back after a lost connection, a stand-in for absent players, and resuming a match after the host's computer stopped
- Trades with the bank and harbours, and between players with accept, decline and counteroffer
- Boards for every player count in one style: an island on sand in a moving sea that never ends on screen. New maps
  build themselves
- Life on the terrains: sheep graze and walk, windmills turn, wheat and trees bend in the wind, carts roll, birds circle, clouds hang
  on the peaks, a tumbleweed crosses the desert, boats rock and sail
- A hand of illustrated cards in a fan. Trades, discards and development cards are all played with the same cards
- Main menu, pause, settings and a help page; settings are kept between sessions
- Music, sea and wind, and sounds for the board, the dice, the pieces and the buttons, each with its own volume
- Dust, sparks, chimney smoke, fireworks and confetti; a day and an evening light
- One switch for less motion, which also stops the scenery
- 53 models generated in Blender; player pieces in six team colours

## Written, never run

- Rooms over the internet by code and quick match. They need a Unity Cloud project, and none is linked. The game hides them until then

## Checked

- 248 automated tests pass: 147 without a scene, 101 in the running game
- Whole matches with three and four simulated phones, also over the computer's own Wi-Fi address. The first version of the phone page was
  opened and used on a real phone; the redesigned one was checked in the Safari engine on a Mac and in a Chromium browser, for 2, 3 and 6 players
- Six separate copies on one Mac finished a match over the network while one guest and then the host were killed and came back. All
  six ended with the same result
- The camera never sees the end of the sea: every zoom, turn and corner of the board, in tall, normal and very wide windows
- Frame time at 1920 x 1080 on an M1 Pro: 3.8 to 4.3 ms for boards of 2 to 6 players, 4.2 to 4.6 ms late in a match of six
- Screenshots of every board size, the building of the board, each terrain from near, the match, the waiting room and the victory
- Menus, the hand of cards and the trade dialog in 16:9 and 4:3

## Not checked

- A match between two real computers. All network play so far was between copies on one Mac
- A match played by real people: clarity, pace and balance are untested
- Windows, other GPUs, and aspect ratios other than 16:9 and 4:3.
- How the music and sounds are heard. They were measured (loudness, peaks, loops), but no person has reviewed them yet
- The redesigned phone page on a real phone, above all zooming the map with two fingers
- Touch and gamepad in the game itself
- The load of a changed client that sends trade offers as fast as the limit of 15 messages a second allows

## Not in Phase 4

Computer opponents, translation of the game texts (they are in English), player profiles and friends, chat, spectators and undo. Manual map presets are not implemented; only generated maps are.

## Known issues

- Leaving a local match discards it. Only the host of a network room saves.
- Internet rooms cannot be resumed when the host stops, and a player who leaves one on purpose cannot return.
- Printed card texts are Portuguese, the rest of the game is English.
- Local network traffic is not encrypted. The host's program holds every secret, so a changed host can cheat.
- On one screen, players answer a trade offer one after another, which is slow with six people.
- There are no LODs. The largest match does not need them on the tested hardware.
- `Tools/unity.sh` supports macOS only.
- `Assets/Settings/DefaultVolumeProfile.asset` holds four references to scripts that no longer exist. They come from Unity's own
  URP template, cause no errors and were left alone.
