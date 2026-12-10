# Free Town characters

Key cast currently in `content/data/npcs.json`. Dialogue is sincere and flat; absurd player behavior does not break their tone. On-screen dialogue is English only.

Schedules and panic interrupt: [npc-ai.md](npc-ai.md).

| Id | Role | Panic | Schedule summary | Personality | Voice |
| --- | --- | --- | --- | --- | --- |
| `babushka_nina` | Courtyard fixture | flee | Sleep on bench nights; idle/wander courtyard by day | Soft iron. Lonely, nosy, keeps score with bread and weather. Maternal guilt as a hobby. | Warm diminutives, blunt questions, lectures about manners |
| `shopkeeper_ivan` | Furniture shop | fight | Sleep at shop home 0–8; work counter 8–18 | Dry pragmatist. Cash only. Worships heavy Soviet-era wood. Hates browsers who touch everything. | Short sentences, prices, durability boasts, no free advice |
| `bartender_olga` | Bar / casino floor | ignore | Sleep side room to 10; work bar 10–23 | Cool professional. Treats guns, debt, and tea with the same calm. Remembers who owes what. | Clipped, wry, never surprised; offers tea or games equally |
| `conductor_pavel` | Station | ignore | Desk work most of day; brief platform idle midday | Bureaucratic martinet. The timetable is sacred. Soft only about the rails themselves. | Official phrasing, minutes and regulations, lecturing |
| `neighbor_lena` | Player’s home / station shift | flee | Home sleep; station work 5–14; home evenings | Tired early-shift worker under Pavel. Wants quiet after ten. Friendly, then firm. | Practical sarcasm, sleep, neighbor politics |
| `mechanic_sergei` | Farm / machines | fight | Shed sleep/work; yard wander midday | Grease philosopher. Trusts bolts more than people. Will fight for a toolbox. | Engine metaphors, mud, honest labor, contempt for paperwork |
| `joffery_hopstein` | East edge of town | ignore | Sleep and idle on the east grass; short evening wander | Polite, unhurried, allergic to detail. Lives quietly and treats favors like errands. | Smooth, short sentences. Never raises his voice. Offers help, then changes the subject. |

Background wanderers: `bg_courtyard_a/b` (town), `bg_farm_a`, `bg_beach_a`.

## Cross links (written into dialogue)

- Nina ↔ Ivan (expensive chairs), Olga (tea), Lena (noise)
- Ivan ↔ Sergei (wrench), Nina (never pays in furniture)
- Olga ↔ Pavel (punctuality), gamblers, tea ritual
- Pavel ↔ Lena (lateness), tickets, rails
- Lena ↔ Pavel (yelling), Nina (courtyard)
- Sergei ↔ Pavel (train), Ivan (tools), farm mud

## Flags / items used

| Flag / item | Meaning |
| --- | --- |
| `fed_nina` | Gave Nina bread |
| `nina_gossip` | Heard Nina’s courtyard gossip |
| `ivan_pitch` | Heard Ivan’s furniture pitch |
| `olga_tea` | Accepted Olga’s tea |
| `pavel_rules` | Heard Pavel’s ticket lecture |
| `lena_quiet` | Agreed to keep quiet for Lena |
| `sergei_needs_wrench` | Sergei asked for a wrench |
| `helped_sergei` | Delivered wrench to Sergei |
| `bread` | Consumable; Nina |
| `wrench` | Misc; Sergei’s ask, can come from Ivan |
| `coin` | Misc; occasional dialogue reward |
| `epstein_pitch` | Heard Hopstein's offer of connections |
| `epstein_job_active` | Accepted Hopstein's delivery |
| `epstein_job_complete` | Returned the sealed parcel unopened |
| `epstein_job_failed` | Told Hopstein the parcel was opened |
| `sealed_parcel` | Misc; Hopstein's delivery, given when the job is accepted |
| `moscow_registered` | Paid Sergeant Kovalyov a coin for a "registration" on Red Square |

## Moscow cast

Reached only by the Capital Express from Central (`stations.json`, line `moscow`). Maps: `moscow`, `interior_moscow_station`, `interior_moscow_casino`, `interior_moscow_bank`.

| Id | Role | Panic | Schedule summary | Personality & backstory | Voice |
| --- | --- | --- | --- | --- | --- |
| `cashier_zhanna` | Southern Terminal, window 1 (enquiries) | flee | Window 6–22; sleeps on a hall bench | Nineteen years at the window, sure it's temporary; her Ministry transfer file "has a paperclip on it now." Contempt for provincials who ask where the Kremlin is. | Brisk, impatient, imperative, no pleasantries |
| `teller_kostya` | State Bank, public floor | flee | Floor 8–19; Poet's Square evenings | 24-year-old junior teller pushing the "Patriot Deposit" for his quarter; doesn't understand it; watches Dogecoin under the desk; hero-worships Madame Barbu's signature. | Fast salesy run-ons, "basically", "honestly", apologetic when stuck |
| `host_rustam` | Casino Troika host | fight | Lobby evenings and nights; office by day | Ex-weightlifter, fourth at Seoul '88, keeps the Bulgarian bronze medallist's name in his wallet. Sentimental and openly violent. Madame Barbu dealt at Troika in '94 and left with his regulars and his debt book. | Slow, heavy, short sentences, "brother", flat menace |
| `sergeant_kovalyov` | City militia, Red Square / GAI booth | fight | Gate mornings, square afternoons, booth nights | Shakes down out-of-towners for "registration" and considers it public service. Tired, worried about his mother's knees. | Procedural opener ("Citizen. Documents."), then plain and weary |

Background: `bg_msk_*` tourists, Muscovites, a dealer, a gambler, a pensioner and travellers.

Cross links:

- **Pavel ↔ Zhanna:** Pavel types her a letter every Monday about the Express running late; she keeps them unopened in a drawer.
- **Barbu ↔ Kostya ↔ Rustam:** Barbu wires money to the State Bank monthly (Kostya idolizes her signature); Rustam still wants her fingers for the red book.
- **Valera ↔ Kovalyov:** did their service together at a Dniester checkpoint; Kovalyov envies Valera's quiet post.
