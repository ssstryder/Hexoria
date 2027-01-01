# Status

## Web version · 1 January 2027

Hexoria runs in the browser with the same rules, rooms and art as the apps. It is built and tested, and **not published yet**.
How it works, how to build, test and publish: [WEB_DEPLOYMENT.md](WEB_DEPLOYMENT.md) (Portuguese).

**How it was tested.** The pages came from this Mac. Rooms used the real Unity Relay, Lobby and Authentication services, with
every player on the same network. Browsers ran without a window through Playwright: its Chromium, and its WebKit, which is the
engine of Safari but not Safari itself. Nothing has been tested yet on the public address, between different networks, or on a
physical phone.

| Check | Chromium | WebKit |
|---|---|---|
| Opens, menus, camera, building by hand, whole solo match | passed | passed |
| Three players: link, code, same board, private hands, cut connection, victory | passed | passed |
| Reload in the waiting room: guest, host, and a goodbye the service missed | passed | passed |
| Reload in a match, stranger refused, host closes the page or leaves, old host returns | passed | passed |
| Save, everybody leaves, resume with personal invitations | passed | passed |
| Two tabs as two players, host's tab hidden for over a minute, each tab reloaded or closed | passed | not possible here |
| Emulated phone and tablet: touch building, one and two fingers | passed | not run |
| Mac app and browsers in one match, either one hosting, browser takes over from the app | passed | not run |

All 272 Unity tests passed (160 in edit mode, 112 in play mode). A mixed table with Windows has not been tried.

Measured on an M1 Pro: 28 MB to download, 60 frames a second, 137 MB of memory inside Unity. A reloaded guest was back in
about 4 seconds. After the host closed the page another player had the match in about 3 seconds.

**A review found faults that the first tests had missed.** All are fixed and now have a test: reloading in the waiting room locked
the player out, tabs of one browser deleted each other's stored seats, and a reloaded second tab could become the first player.
A new host now also seals the match with a new key, which the host before does not know.

**Changed for every platform.** A host whose connection is lost now has 30 seconds to return like everybody else. Leaving on
purpose still hands the turns over at once. An internet match no longer replaces a stored seat on the local network. Fourteen Portuguese texts had damaged accents and are whole again, and a test now looks for
that. Two fingers zoom and turn the map. Leaning cards no longer touch the build buttons.

**Build safety.** Unity sometimes imports the maps, cards and sounds without their scripts right after the Data assembly
changes, and still reports a good build. Every build now checks the content first and stops. `Tools/unity.sh verify` imports
once and copies the result.

## Windows 0.4.12

Single player now shows five choices for opponent count and three difficulty buttons. Multiplayer separates hosting, joining by code and LAN. The player name and typed code survive navigation between setup pages. Private rooms use Relay when available. Direct hosting is still available with an IP disclosure.

The initial PlayMode suite passed 109 of 110 tests. The wider panel interfered with a tile selection check. After restoring the previous panel width, all 71 board, menu and online scene tests passed, including every tile selection. Web multiplayer remains a proposal and has not been built or deployed.

## Windows 0.4.11

The Windows release built successfully. Isolated English installation and Portuguese reinstall passed file, licence and shortcut checks. The installer remains unsigned. Unity reported four persistent allocations on editor shutdown as in earlier builds. Capture allocation stacks to identify the source before attributing this to the player.

150 EditMode and 109 PlayMode tests passed. Coverage includes a solo match through victory and restart, a six-seat pause, privacy checks and switching back to multiplayer setup.

Single player runs offline with one human and one to five computer opponents. All opponents use the selected difficulty. Both the human interface and computer decisions use seat-filtered snapshots. Pause stops computer decisions. Leaving ends the game. Online takeover and solo saves remain open.

[Balance simulation](../Tools/Simulation/README.md) with seeds 1–400 across 2–6 seats ended in 2,000 victories, 146,331 turns, 664,570 commands and 12,574 completed trades from 75,295 proposals including counters. Five and six seats averaged 18.9 and 24.6 actions between turns respectively. These counts exclude animation and human decision time. The longest game took 152 turns with two seats and seed 90.

## Windows 0.4.10

149 EditMode and 107 PlayMode tests passed. Direct loopback matches reached victory with 2, 3, 5 and 6 players. Every process agreed on the outcome. A three-process direct loopback match saved at turn 5, restored seats 0, 2 and 1 in that connection order, checked the private snapshots and finished with scores 9, 8 and 10. A separate room test covers pending trades, clock preservation and consumed invitations. Physical phones and independent networks remain outstanding.

The host approves a replacement phone by comparing the player's name and the six characters on both devices. A pending request expires in one minute. Current local network traffic uses HTTP and requires a trusted network.

Manual online saves store two checksummed copies of the same snapshot inside a single atomic replacement. Keep an external backup for disk loss. Old saves can be opened in 0.4.10. New saves require the updated reader.

## Windows 0.4.9 · 31 December 2026

The provisional castle mark appears on the Windows player, setup executable and shortcuts. The installer includes the bilingual quick start and four font notices. The isolated English installation and Portuguese reinstall passed. This build is unsigned. See [commercial readiness](COMERCIALIZACAO.md) for the test boundaries and remaining checks.

Phase 4 baseline, last checked 28 December 2026.

## Languages after Phase 4

English is the default. Settings and each phone's browser remember their own language.
European Portuguese covers the menus, help, board, matches, cards and phone interface.
The phone page was checked in Chrome with simulated seats at 320 and 375 pixels wide.
Mixed-language play on physical phones still needs a check.

## Local saves after Phase 4

One local phone match is saved on the computer after each accepted move. The previous save serves as a backup.
The .NET check on Windows restored a pending trade, recovered from a truncated file and continued to victory.
The new Unity scene tests and a restart with real phones still need to run. The test counts below refer to the baseline.

## Works

- A complete match for 2 to 6 people: setup, dice, production, building, trading, cards, raiders, titles and victory
- Local: the computer shows the island and a QR code, and every player plays in the browser of their phone
- Multiplayer over a local network: a waiting room, seats, a turn limit, and every player on their own screen
- The host validates moves. Each client receives its own view and an encrypted recovery copy. The session key is a private host property.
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

- Quick match

## Checked

- Unity Relay private room on Windows. Two processes with separate anonymous profiles joined by code and finished
  98 turns with the same state version (455) and scores (8 and 10). Six profiles also finished a Relay match
  with identical results on all clients (version 830, scores 4, 8, 5, 10, 6, 8).

- 248 automated tests pass: 147 without a scene, 101 in the running game
- Whole matches with three and four simulated phones, also over the computer's own Wi-Fi address. The first version of the phone page was
  opened and used on a real phone; the redesigned one was checked in the Safari engine on a Mac and in a Chromium browser, for 2, 3 and 6 players
- Windows loopback matches with two and six processes finished with identical scores, winner and state version on every peer.
- Six separate copies on one Mac finished a match over the network while one guest and then the host were killed and came back. All
  six ended with the same result
- The camera never sees the end of the sea: every zoom, turn and corner of the board, in tall, normal and very wide windows
- Frame time at 1920 x 1080 on an M1 Pro: 3.8 to 4.3 ms for boards of 2 to 6 players, 4.2 to 4.6 ms late in a match of six
- Screenshots of every board size, the building of the board, each terrain from near, the match, the waiting room and the victory
- Menus, the hand of cards and the trade dialog in 16:9 and 4:3

## Connection handling in 0.4.1

Initial connections time out after 45 seconds. Reconnecting players see the remaining retry time in
the waiting room or match. This timer describes local retry attempts, not a guarantee of seat retention.
Relay errors distinguish missing rooms, rate limits and connection problems when the service provides
that detail. A LAN save no longer triggers a resume suggestion when a Relay host disconnects.

## Online saves in 0.4.8

The host can save and close a match for everyone. One local save per host profile stores the board,
hands, turn and elapsed clocks separately from LAN crash recovery. Reopening creates a new private
Relay or direct room with one single-use invitation per guest. The clock stays paused until all seats
are connected and the host continues. See the multiplayer instructions in the README.

Run `Tools/resume.ps1` for Unity Relay or `Tools/resume.ps1 -Direct` for loopback with a Windows
development build. The test stops all three processes at turn 5, restarts the same profiles, joins
guests in reverse order, compares each seat's full filtered snapshot byte for byte and checks
agreement on the winner, scores and final version.

Both runs passed on one Windows PC with three separate profiles. All three views matched at version 33.
Relay finished at version 459 (6, 10, 3) and loopback at version 580 (6, 10, 6).
Resuming across separate physical networks remains untested.

## Quick match and router checks in 0.4.7

On 30 December 2026 three automated Windows players on one PC used live Relay quick match
in a separate, initially empty pool. The first player created the public room after searching.
The other two found it without a code. All three finished at version 514, seat 2 winning 8/8/10.
The search filters by game version, content fingerprint, available seats and lock status.

The game's gateway code ran against a real UPnP router. It obtained a public IPv4 address and
reserved UDP 7777 for 300 seconds. With 150 seconds remaining the router renewed the lease
to 300 seconds. After cancellation the router confirmed that the mapping was absent.
The check used a test socket and did not verify connectivity from a second network.

## Automatic direct hosting in 0.4.6

The host can request a temporary UDP lease from the default IPv4 gateway via UPnP IGD.
No external IP lookup service is required. Manual hosting, LAN and Relay remain available.
The six simulated checks in `Tools/check-gateway.ps1` passed, including renewal and cleanup,
replacement by a different client, occupied ports, shared addresses, off-gateway URLs and
permanent mappings. See 0.4.7 for the subsequent live router check.

## Direct session codes in 0.4.5

The host can create a case-sensitive HX- invitation using a supplied IPv4 address or the detected
LAN address. The code encodes the endpoint and a random room credential. A checksum catches
typing errors. Once invited, each player gets a separate seat token for reconnection.
The host must stay online. The code neither hides the IP address nor opens ports on the router.

Three Windows development players completed a loopback match on 30 December 2026.
Both guests rejected a truncated code locally, were refused when joining by address alone,
then joined with the valid invitation. All three finished at version 431 with scores 10/5/5.
Joining through a public router from another network still needs testing.

## Relay reconnection in 0.4.4

The client keeps the existing session and event subscription when the transport disconnects.
It refreshes the session and requests a new Relay allocation for the same host when available.
If the join code has expired, it waits for a new route. Recheck the member property
`_session_network` when upgrading Multiplayer Services from 2.5.1.

On 30 December 2026 three separate tests used three Windows development players on one PC
and live Relay. The guest test interrupted the transport without shutting down the game.
Every surviving player recovered the original seat, hand, cards and turn. The three tests logged
zero lobby event connection errors. The Unity Cloud election timeout remains unchanged.

| Trigger | Recovery | Restored version | Final version | Matching final scores |
|---|---:|---:|---:|---|
| Guest transport interruption | 3.55 s | 32 | 765 | 7/10/6 |
| Host leaves via the game | 3.98 s | 31 | 430 | 2/6/10 |
| Host process killed | 130.07 s | 32 | 434 | 2/10/6 |

## Relay host migration in 0.4.3

The host includes an authenticated encrypted checkpoint with each view and waits for receipts
on voluntary departure. The successor checks the restored version against its last visible state.
The SDK still handles election and replacing the allocation. Its blob downloads are ignored.

Two live Relay runs with three Windows processes on one PC passed on 29 December 2026.
Both guests retained their seats, resources, cards and turn. Seat 2 became host and won both
games with matching scores of 2/9/10 on both clients.

| Trigger | Recovery | Restored version | Final version |
|---|---:|---:|---:|
| In-game leave | 4.1 s | 32 (turn 5) | 561 |
| Host process killed | 137 s | 39 (turn 6) | 495 |

During the abrupt loss, lobby event reconnect attempts still reported errors while waiting for election.
Check [Unity session settings](https://docs.unity.com/en-us/mps-sdk/config-options) and test
Disconnect Host Migration Time at 15 seconds, keeping Disconnect Removal Time higher (e.g. 120 seconds).
This dashboard setting has not been changed. Different computers and drops during a move remain untested.

## Relay host migration in 0.4.2

**Unreliable in live testing on 29 December 2026. Keep the original host connected.**
Three Windows development players with separate profiles used the live Unity Relay service on one PC.
The control match finished with identical results on all three clients (version 425, scores 7/10/9).

- Normal exit via the same `OnlineSession.Leave()` call as the menu failed three times.
  One final upload failed and left the host in the match. The test process then closed, triggering
  an unplanned disconnect. In both other runs the successor failed to download the snapshot.
- Killing only the host process simulated an abrupt disconnect. In one run both remaining clients
  rolled back from version 35 at turn 5 to version 2 during setup. In another they recovered
  version 34 at turn 5 with the original seats, resources and cards. Both elected a single successor.
- The first test runner stopped long matches after four minutes. The migration scenarios now allow
  ten minutes for host election, reconnection and play through to victory.
- The third abrupt disconnect passed end to end. Both survivors restored version 39 at turn 6,
  kept their seats and hands, and elected seat 1. Both finished at version 771 with seat 2 winning
  and scores of 2/7/10. The other two abrupt runs reached the runner timeout before victory.

## Not checked

- The new timeout, translated error messages and reconnect countdown under real network interruptions.

- A match between two real computers. The Windows and macOS network tests used separate processes on a single computer.
- A match played by real people: clarity, pace and balance are untested
- Other GPUs and aspect ratios other than 16:9 and 4:3.
- How the music and sounds are heard. They were measured (loudness, peaks, loops), but no person has reviewed them yet
- The redesigned phone page on a real phone, above all zooming the map with two fingers
- Touch and gamepad in the game itself
- The load of a changed client that sends trade offers as fast as the limit of 15 messages a second allows

## Not in Phase 4

Computer opponents, player profiles and friends, chat, spectators and undo. Manual map presets are not implemented; only generated maps are.

## Known issues

- Resuming after everyone exits requires a manual save on the host's PC. A guest who leaves an ongoing Relay match cannot rejoin it with an old invitation.
- Local network traffic is not encrypted. The host's program holds every secret, so a changed host can cheat.
- On one screen, players answer a trade offer one after another, which is slow with six people.
- There are no LODs. The largest match does not need them on the tested hardware.
- `Tools/unity.sh` supports macOS only.
- `Assets/Settings/DefaultVolumeProfile.asset` holds four references to scripts that no longer exist. They come from Unity's own
  URP template, cause no errors and were left alone.
