# Development plan

| Phase | Result | Main work | Done when |
| --- | --- | --- | --- |
| 1 Foundation | Interactive 3D board | Hex core, generator, view, camera, first models | Tests pass and the board runs in a player build |
| 2 Core gameplay | Complete local match | See below | A scripted match reaches victory and every rule has tests |
| 3 Multiplayer | Online match, 2 to 6 players | Netcode, sessions, relay, lobby, reconnection | Six clients finish a match, including a drop and a rejoin |
| 4 Polish | Finished look and sound | Remaining models and effects, audio, menus, settings | Art and audio review on all board sizes |
| 5 AI and expansions | Bots, custom rules, expansion manager | Three difficulty levels using only legal information | Bots finish matches; a sample expansion loads and unloads |
| 6 Release | Release candidate | Profiling, stress tests, build pipeline | 60 FPS on target hardware, no known critical bugs |

## Phase 2 order (done)

1. `MatchState`, commands, events and the command processor (Core)
2. Setup placement, roads, settlements, cities, distance rule, longest road
3. Dice, production, blocker piece and stealing
4. Bank, harbour and player trading as atomic transactions
5. Development cards, victory, turn flow
6. Building models, placement preview, dice, match HUD

**First playable milestone:** two to six people finish a match on one computer, with every action validated by the command processor.

## Phase 3 order

1. Filtered copies and events per player, message formats (Core)
2. Room host and client, turn clock, stand-in, save and resume (Core)
3. Network link, direct connection by address
4. Waiting room, match interface for one seat
5. Internet rooms by code, host migration and quick match tested via Relay on one Windows PC.
6. Brought forward from Phase 4 at the owner's request: the map builds itself, a moving sea without an end, life on the terrains

## Phase 4 order (done; the sound still needs your ears)

1. Settings that are kept, and what they change
2. Sounds, music and ambience, written by a script
3. Main menu, pause, settings and help
4. Effects for building, production, raiders and victory; evening light; less motion
5. At the owner's request: a hand of real cards, trades with cards, illustrated development cards

## After Phase 4

English is the default. Players can choose European Portuguese on each computer and phone.
Check both languages in the same match on real devices, including a trade, a card purchase and a reconnection.

Local phone matches now use the existing match snapshot format for autosave and resume.
Before moving on, verify a full restart with real phones, including a pending trade and players rejoining in a different order.
See [IDEIAS.md](IDEIAS.md) for the remaining priorities.

## Multiplayer dependencies

- `com.unity.netcode.gameobjects` 3.2.1, the version this editor recommends.
- `com.unity.services.multiplayer` 2.5.1, for sessions, lobby, relay and matchmaking.
- Shorten the cloud election timeout and repeat the three-player Relay disconnect test on separate computers.

## Risks

| Risk | Plan |
| --- | --- |
| Rules and presentation become mixed | Assembly boundaries; every rule tested in Core |
| A changed host program can see or change hidden data | Accepted for the prototype. Dedicated server later, using the same `RoomHost` |
| Host leaves the match | LAN hosts can resume from disk. Relay elects a successor who restores the latest snapshot |
| Six-player matches drag | Online, trades are answered at the same time and turns can have a limit. Measure turn length with bots |
| Balance on the new 13, 16, 24 and 29 hex boards | Fairness limits now; bot-against-bot statistics in Phase 5 |
| Service costs and quotas | Check current Unity pricing before public matchmaking |
| Similarity to existing games | Original names, art and text. Get a legal and trademark check of the rules text and the name before release |
| Repository size | The project is in Git, in a private GitHub repository, without Git LFS: about 130 MB, of which the sounds are 68 MB. Builds and the 1080p film stay out. Move large files to LFS before the art or sound library grows |
