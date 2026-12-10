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
| Inventory, wallet, decor, shops, casino, dialogue, wardrobe | Each machine | Not shared |

Every machine simulates its own player as id 0. Other players get simulation id `100 + netId` (`NetProtocol.SimIdFor`). Bullets, NPC perception and stimuli all use that id.

While a LAN session is open, the pause menu does not stop the world, because that would freeze everyone else's town too.

## Wire format

- **Game channel:** TCP on port 47611, length-prefixed frames, binary messages (`Net/NetCodec.cs`). Bump `NetProtocol.Version` whenever a layout changes. Hosts refuse other versions.
- **Discovery:** a UDP broadcast beacon on port 47612 every second, as plain text: `KAFKA-LAN|version|port|players|max|day|hour`.

## Not in this slice

- Kills by a guest don't drop coins for that guest.
- Police and wanted levels run on the host only, so a guest's crimes aren't reported and guests can't become wanted.
- The "busy" state for an NPC another player is talking to isn't shown to guests.
- Remote players have no name tags.
- A look changed mid-session isn't re-sent.
- There is no in-game field for typing an address (use the console).
