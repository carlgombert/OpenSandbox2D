# LAN co-op (free play)

Listen-server co-op for 2–4 players on one local network (concept.md §7.8). Free play only.

## Playing

- **Host:** start or load a free-play game, press Esc, then **Open to LAN**. A toast shows the address. **Close LAN Game** in the same menu ends the session.
- **Guest:** on the title screen choose **Join LAN** and click a game in the list. If broadcasts are blocked, open the console (`~`) and type `lan join <address>`.
- **Console:** `lan host`, `lan join <address> [port]`, `lan leave` and `lan status` all work from anywhere.
- **Same machine:** two copies of the game on one machine work too. The host also sends its beacon to loopback.

Guests start a fresh free-play character at the town-center spawn, with the starter kit and 250 cash. A guest's progress is not saved: the world is the host's.

## Who owns what

| Thing | Owner | How others learn about it |
| --- | --- | --- |
| Your movement, facing, gun pose, health | Your machine | `PlayerState`, 20 Hz, relayed by the host |
| Your gunshots | Your machine | `Shot`; every machine on that map replays the bullets |
| Damage to **you** | Your machine | A replayed bullet that hits your avatar damages you there (PvP) |
| NPC AI, positions, health, deaths | Host | `NpcSnapshot`, 10 Hz; guests do not run NPC AI |
| NPC gunfire | Host | `NpcShot`; guests replay it, so it can hit them |
| Damage to NPCs from a guest | Host | Guest sends `NpcHit`; the host applies it (same "named NPCs can't be killed" rule) |
| World time | Host | `Clock`, 1 Hz; only the host can sleep through the night |
| Wanted levels, militia | Host | See below |
| Inventory, wallet, decor, shops, casino, dialogue, wardrobe | Each machine | Not shared |

Every machine simulates its own player as id 0. Other players get simulation id `100 + netId` (`NetProtocol.SimIdFor`). Bullets, NPC perception and stimuli all use that id.

While a LAN session is open, the pause menu does not stop the world, because that would freeze everyone else's town too.

## Wanted levels

The host's police system keeps every player's warrant, keyed by simulation id. Its officers chase, shoot at and arrest guests the same way they do the host.

- **Toggling police:** the host can turn police on or off before or during a LAN session (from New Game, Pause, or Settings). The setting rides in `Welcome` and `SessionRules`; disabling police immediately clears every player's warrant and despawns active officers.
- **Crimes:** the host reports a guest's crimes from what the guest already sends. A `Shot` counts as a public gunshot, or as resisting arrest while wanted. An applied `NpcHit` counts as assault, or murder if the NPC died. Brandishing and witnesses work from the guest's position in the NPC perception frame.
- **Officers:** officers are NPCs the host spawns at runtime. Snapshots carry an `NpcSpawn` for each dynamic NPC, so guests create the officer and remove it when it drops out of the snapshot. A `Siren` flag per NPC turns on the red and blue lights, which the guest animates at the host's rate.
- **Warrant mirror:** each guest gets `Wanted` (5 Hz) with their own warrant. The guest copies it into its player-0 slot, so stars, the surrender prompt, the radar search zone and the sleep and train locks all work unchanged.
- **Events:** police events about a guest (stars raised, sirens, escaped, arrested) go to that guest as `PoliceEvent` and play only there. An arrest detains the guest: they pay the fine from their own wallet and are released at the usual spot. The world clock doesn't move.
- **Guest requests:** surrender, death (the hospital clears the warrant), outfit changes (the disguise rule) and door use (officers follow through doors) go to the host as `PoliceRequest` or `DoorUsed`.
- **Leaving:** when a guest leaves, the host clears their warrant and sends their officers away.
- **Host resets:** the host sleeping or being detained clears only the host's warrant in a LAN game. Solo play still resets everything.
- **Each player's own chase:** in solo play, cutscenes, hit-stop and detention freeze the town and the militia. In a LAN game the host keeps both running for the guests. While the host is away (a train ride, detention), the host is left out of NPC and police perception, so only the host's own chase waits.

## Wire format

- **Game channel:** TCP on port 47611, length-prefixed frames, binary messages (`Net/NetCodec.cs`). Bump `NetProtocol.Version` whenever a layout changes. Hosts refuse other versions.
- **Discovery:** a UDP broadcast beacon on port 47612 every second, as plain text: `KAFKA-LAN|version|port|players|max|day|hour|police`.

## Not in this slice

- Kills by a guest don't drop coins for that guest.
- The "busy" state for an NPC another player is talking to isn't shown to guests.
- Remote players have no name tags.
- A look changed mid-session isn't re-sent.
- There is no in-game field for typing an address (use the console).
