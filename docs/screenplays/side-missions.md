# Side Missions — Rîbniţa (Moldova) & Moscow Screenplays (v4 — Playable Mechanics & Ambiguous Morrie/Vika)

*Rewritten to stay grounded and unforced, keep Morrie & Vika strictly ambiguous (never dating—only occasional passing mentions), remove Artem/Kirill/driving completely, and pack the **Moldova (Rîbniţa)** side of the game with lightweight, character-introducing **playable mechanics** so you learn who the town is by doing stuff with them.*

### Moldova Cast-Intro Mechanics at a Glance

| Side Mission | Introduces | New Playable Mechanic |
| --- | --- | --- |
| **Olga's Happy Hour** *(NEW)* | Olga, Barbu, Boris, Morrie | **Bar Pour & Hide-the-Bottle:** serve orders fast while stashing Olga's hidden bottle whenever Barbu's shadow appears in the office doorway |
| **Midnight PR** *(NEW)* | Morrie, Peter, Sergei, Nina | **Bench-Press Spotter Rhythm + Quiet Freeze:** tap rhythm timing to spot Morrie's barbell, freeze silently whenever Nina opens her third-floor window |
| **Pickup at Block 4** | Peter, Morrie, Katya, Tamara | **Half-Court Shootaround:** 2D arc-power timing shots at the Block 4 hoop |
| **The Low Taper** | Arkady, Sergei, Pavel, Dusya | **Barber Clipper Fade:** trace clippers along a dotted fade line on Sergei's head without nicking a bald spot |
| **The Ticket Window Shift** | Lena, Pavel, Ivan, Olga | **Ticket & Exact-Change Rush:** stamp the right stop and hand back exact change under Pavel's clock while locals interrupt |
| **Aunt Raisa's Inspection** | Vika, Arkady, Tamara, Ivan | **90-Second Shop Reset:** frantic timed scramble scrubbing the counter, hauling cardigan boxes, and clearing Tamara before Aunt Raisa arrives |
| **The Third-Floor Lightbulb** | Nina, Lena, Ivan, Boris | **Soviet Fuse-Box Puzzle:** flip crumbly hallway breakers to light the 3rd floor without killing Nina's TV or Lena's alarm clocks |
| **The Pigeon Mail** | Nina, Sergei, Mitya, Gleb, Valera | **Crumb-Trail Luring:** drop bread crumbs and walk slowly to coax skittish pigeons into a cage without spooking them |
| **Mitya's Regulation Whistle** | Mitya, Dusya, Sergei | **Pier Seagull Dodge & Bait:** dodge swoops on wet planks, toss hard rye crust to pin the bird, snatch the whistle |
| **The Sealed Envelope** | Hopstein, Valera, Nina | **Vision-Cone Stealth Drop:** use existing NPC vision cones to plant the parcel unseen |
| **Instagram Notes** *(NEW)* | Morrie, Peter, Carl | **Bar Darts:** drifting crosshair, hold to steady, release to throw, against Peter at Como Tap |

---

## Proposed New Characters & Locations (Side Missions)

### New Characters

| ID | Name & Role | Daily Reality | Core Flaw / Blind Spot | Speech Mechanics | Web Cross-Links |
| --- | --- | --- | --- | --- | --- |
| `whale_borislav` | **Borislav**, Casino Roulette Regular | 48. Plumbing-parts distributor from Tiraspol who drops 400 lei a week at Madame Barbu's roulette table. | Mildly red-green colorblind in dim bar light and too stubborn to admit it; convinced a chipped spot on the wheel rim is a blue pocket. | Loud, indignant, repeats himself when ignored; calls people "friend" right before arguing. | Barbu's best weekly loser; annoys `bartender_olga`. |
| `hoops_katya` | **Katya**, Rec-League Forward *(already mentioned by Peter in Ch. 3!)* | 22. Plays guard/forward for the local women's rec team, works part-time sorting stock at the market, shoots around on the cracked concrete court behind Block 4. | Quietly competitive; doesn't bother arguing with guys who talk big, just beats them and goes back to drinking water. | Short, plain, unbothered sentences; almost never raises her voice. | One of the four girls Peter liked before finding out she's lesbian; friendly with `foreman_tamara`. |
| `rival_slava` | **Slava**, Moscow Wholesale Meat & Produce Boss | 45. Runs three warehouse stalls near the Moscow rail yard; drives an old dented black Mercedes and still holds grudges from 2004. | Stubborn, loud, convinced Dolgov's late uncle cheated him on a cold-storage deal twenty years ago and parks across Bay 15 strictly to piss Dolgov off. | Gruff, blunt, interrupts people; plain swearing. | Feuds directly with `boss_dolgov`; brings two warehouse loaders with iron pipes. |
| `moscow_baker_roza` | **Auntie Roza**, Backstreet Moscow Baker | 71. Runs a cramped, steamy corner bakery off the Moscow Boulevard since 1986; feeds half the local precinct. | Cannot take adult men seriously when she remembers them at eleven years old borrowing flour for their mothers. | Practical, bossy, blunt; zero fear. | Knows `boss_dolgov` from his old block; feeds `sergeant_kovalyov` cheese bread. |

### New Locations

| Map ID | Name | Description | Used In |
| --- | --- | --- | --- |
| `court_block4` *(ext. pocket)* | **Block 4 Asphalt Court** | Cracked concrete half-court behind Block 4 with a rusted chainless hoop and a tilted wooden bench. | Moldova Side 16 (*Pickup at Block 4*). |
| `interior_block9_kitchen` | **Block 9 Communal Kitchen** | Narrow tiled kitchen shared by Olga, Dusya, and Clerk Boris—one greasy stove, three labelled shelves, a torn wall rota chart, and one missing frying pan. | Moldova Side 11 (*The Block 9 Kitchen Rota*). |
| `interior_moscow_bakery` | **Auntie Roza's Corner Bakery** | Small brick-oven storefront off the Moscow Boulevard with trays of dark rye and cheese khachapuri. | Moscow Side 3 (*A Friendly Reminder*). |
| `moscow_rail_lockers` *(ext. / int.)* | **Moscow Rail-Yard Storage Bays** | Row of numbered corrugated steel storage units behind the freight sidings, guarded by two hired night watchmen. | Moscow Side 4 (*Bay Nine*). |

---

# PART I: MOLDOVA (RÎBNIŢA) SIDE MISSIONS

---

## Side 1: `the_ledger` & `pay_the_debt` — The Ledger & Clearing the Lien

**Trigger:** First time the player enters Barbu's office (`interior_bar_office`) after Chapter 1's will reading (`will_read`).  
**Location:** `INT. BARBU'S BACK OFFICE — DAY`  
**Cast:** `casino_barbu`, `bartender_olga`, Player.

---

**[VISUAL]**  
Panelled room behind the casino floor. Ebony desk, 1997 wall safe, leather ledger open on a lectern. `casino_barbu` counts cash behind the desk. **`bartender_olga`** leans in through the half-open doorway holding a bar towel.

**OLGA** *(worried)*  
> Hey, baby, read the back of whatever she puts in front of you. She ran my slot tab up to eleven grand while I wasn't paying attention.

**BARBU** *(neutral)*  
> Shut the door, Olga, and get back to the bar. *(to player)* Pull it all the way shut. I'm not paying to heat the hallway.

**[ACTION]**  
Barbu stands, turns the thick leather ledger toward the player, and taps a yellowing page. Stapled across the ink is a faded **6:40 Railway Timetable**.

**BARBU** *(neutral)*  
> October 14, 1999. Witnessed by Gruzin after four glasses of cognac. *"Valkov, G. Wager: the 6:40 arrives at the Terminus on time once in his lifetime. Collateral: Apartment 14, Block 7."*

**BARBU** *(neutral)*  
> Your uncle signed it sober enough to hold a pen, then died before the train ever made it to the end of the line. So I hold the lien on your flat.

**BARBU** *(neutral)*  
> I'm not throwing your bed in the courtyard tonight, it's bad for business. You want the flat free and clear, you've got three choices: bring me the cash in clean bills, win it off my tables out there, or somehow make Pavel's rusted engine actually hit the Terminus on time. Until then, don't scratch my floorboards.

**[GAMEPLAY HANDOFF]**  
*Mission **The Ledger** completes (`heard_bet` set). **Pay the Debt** opens with 3 paths:*
1. **Pay cash:** Barbu counts it, draws one straight black line across Grisha's page. *"Good. Flat's yours. Shut the door behind you."*
2. **Win at the tables:** Barbu stares at the chip stack on her desk. *"Either you're counting cards or Grisha passed down his stupid luck. Take your deed."*
3. **Complete `on_time`** *(Side 2 below).*

---

## Side 2: `on_time` — On Time *(Beating Barbu's Wager)*

**Trigger:** After `train_finalized` (end of Chapter 2) and `heard_bet`. Player tells `conductor_pavel` they want the 6:40 to reach the Terminus at **07:21:00 exact**.  
**Location:** `CENTRAL STATION → FARM HALT → RIVER HALT → TERMINUS`  
**Cast:** `conductor_pavel`, `mechanic_sergei`, `lifeguard_mitya`, `guard_valera`, `casino_barbu`, `bartender_olga`, `neighbor_lena`, Player.

---

### Beat 1: The Three Delays (`INT. CENTRAL STATION`)

**PAVEL** *(neutral)*  
> You want the 6:40 to reach the Terminus at 07:21:00. Zero seconds late.

**PAVEL** *(worried)*  
> That has not happened since September 1988. The locomotive can make 07:21:00. The people on this line prevent it.

**PAVEL** *(neutral)*  
> Three things cost me between fifty and ninety seconds every morning. At Farm Halt, Sergei parks his tractor hitch twelve centimeters inside my clearance zone and won't move it until he finishes his coffee. At River Halt, Mitya walks onto the ties waving a flag to yell the water temperature at me. At the Terminus, Valera stops the locomotive for a full minute because he wants someone to talk to.

**PAVEL** *(neutral)*  
> Clear all three before tomorrow's 06:40 departure. Stand on the Terminus platform with Madame Barbu as witness.

**[GAMEPLAY BEAT — CLEARING THE THREE DELAYS]**
- **Farm Halt (`mechanic_sergei`):** Sergei shrugs (*"My Belarus fits right there, Pavel's just tight about lines"*), agrees to pull it behind the shed if you bring him motor oil or a coin (*"Alright, fine. Tell Pavel I'm doing him a favor."*).
- **River Halt (`lifeguard_mitya`):** Mitya frets (*"How else do passengers know it's fourteen degrees with a sandbar pull?"*), agrees to hang a cardboard temperature sign on the shelter instead of stepping onto the gravel.
- **Terminus (`guard_valera`):** Valera refuses to skip his morning stop (*"I got rules to check, man"*), until you bring him a fresh bottle from Olga's bar or a pre-stamped blank slip from Boris (*"Alright, one morning I'll wave him straight in—mostly because it's gonna piss off Barbu."*).

---

### Beat 2: `on_time_climax` — 07:21:00 (`EXT. TERMINUS PLATFORM — 07:20:45`)

**[VISUAL]**  
Damp morning grass. **`casino_barbu`** stands on the concrete holding her ledger and a pocket watch. **`bartender_olga`** stands nearby with a thermos; **`neighbor_lena`** leans against the shelter yawning.

**BARBU** *(neutral)*  
> Seven twenty and forty-five seconds. Not even smoke past the cemetery trees. I hope you brought cash, because my shoes are getting wet.

**OLGA** *(worried)*  
> Come on, Pavel, push the damn throttle.

**[ACTION]**  
*SFX: Loud steam whistle, brakes shrieking.*  
The 6:40 comes around the bend noticeably faster than usual and skids smoothly to a stop right on the painted white Terminus mark.

Barbu checks her watch. **07:21:00.** Quiet settles except for steam hissing off the boiler.

The cab door opens. **`conductor_pavel`** climbs down slowly. He checks his wristwatch. Looks up at the station clock. Checks his watch again. He takes his stiff cap off and holds it in both hands.

**PAVEL** *(worried)*  
> Zero-seven twenty-one. Zero seconds late. My father ran this depot for thirty-two years and never got zero-seven twenty-one.

**PAVEL** *(neutral)*  
> ...I have nothing scheduled until 07:25.

**LENA** *(happy)*  
> Holy shit. He actually made it.

**[ACTION]**  
Barbu stares at her watch, then at Grisha's stapled timetable. Her jaw tightens once. She shuts the ledger with a dull thud.

**BARBU** *(worried)*  
> Unbelievable. That old man actually collected from a grave.

**BARBU** *(neutral)*  
> Lien's cancelled. Flat's yours. *(glances at Olga)* Wipe that grin off your face, Olga, you still owe me eleven thousand.

**OLGA** *(happy)*  
> Screw it, first round's on me back at the bar. Come on, Pavel, I'll pour you a tea. No vodka, I swear.

**PAVEL** *(neutral)*  
> Black tea. One sugar. Standing up.

**[GAMEPLAY HANDOFF]**  
*Flags `on_time_done` and `debt_cleared` set. Apartment 14 is permanently free of Barbu's lien.*

---

## Side 3: `the_wrench_loop` — The Wrench Loop

**Trigger:** After `helped_sergei` (gave Ivan's wrench to Sergei) and Farm Halt is open. Talk to `shopkeeper_ivan`.  
**Location:** `IVAN'S SHOP → FARM → DEPOT LOST PROPERTY → IVAN'S SHOP`  
**Cast:** `shopkeeper_ivan`, `mechanic_sergei`, `conductor_pavel`, Player.

---

### Beat 1: Ivan Wants It Back (`INT. FURNITURE SHOP`)

**IVAN** *(worried)*  
> Hey, um—that seventeen-mil wrench you took out to Sergei. The one with my initials scratched on the handle. Did he say when he's giving it back? Because I lent it to him. I didn't say he could just keep it in his shed forever.

### Beat 2: Sergei Keeps It (`EXT. FARM`)

**SERGEI** *(happy)*  
> Ivan wants it back? Nah, man, you brought it out here, that's basically a gift. What's he even using a heavy wrench for inside a furniture shop? He doesn't have the forearms to break a rusted bolt anyway.

**SERGEI** *(neutral)*  
> Tell him I'm keeping it. If he's crying about tools, ask Pavel about my old wrench from '19—train rolled over it and Pavel locked it in Lost Property like evidence.

### Beat 3: Shelf Four (`INT. CENTRAL STATION / DEPOT LOST PROPERTY`)

**PAVEL** *(neutral)*  
> October 11, 2019. Sergei set a thirty-centimeter wrench on kilometer two while walking over to talk to a woman at the bus stop. The 6:40 ran over it at twenty-eight kilometers per hour.

**PAVEL** *(neutral)*  
> Lost Property had no category for flattened tools, and Lena refused to make one, so I logged it under **"Small Iron Umbrella, Shelf Four."** It is now forty-two centimeters long. It has passed the five-year claim period. You may take it.

### Beat 4: Ivan Changes His Mind (`INT. FURNITURE SHOP`)

Player sets the long, paper-thin flattened steel wrench on Ivan's counter. Ivan picks it up, squinting under his lamp.

**IVAN** *(worried)*  
> What is this? This isn't my wrench. Why is it like half a meter long and completely flat?

**[ACTION]**  
Ivan grips the end and tests its weight once against his palm. He pauses.

**IVAN** *(happy)*  
> ...Wait. Hold on. You actually get crazy leverage off this thing. You could crack a stuck bed bolt—or honestly bust a lock—from way back without scraping your knuckles.

**IVAN** *(neutral)*  
> Whatever, tell Sergei he can keep my old stubby one. This steel's heavier anyway. Here, take some coins for walking it back. And, um, yeah—thanks.

**[GAMEPLAY HANDOFF]**  
*Flag `wrench_loop_done` set. Coins awarded; Ivan softens his attitude toward the player.*

---

## Side 4: `cannery_rush` — Cannery Rush

**Trigger:** After first sorting shift (`factory_shift_done`) and Beach / River Halt open (`train_finalized`). Talk to `foreman_tamara`.  
**Location:** `PRESSWORKS CANNERY → THE 6:40 → DNIESTER BEACH → CANNERY`  
**Cast:** `foreman_tamara`, `lifeguard_mitya`, `conductor_pavel`, Player.

---

### Beat 1: Four Hundred Whistles (`EXT. PRESSWORKS CANNERY`)

`foreman_tamara` taps a strapped wooden crate marked **`RIVER HALT`**, glancing up from her phone.

**TAMARA** *(neutral)*  
> Hey. You know that super stressed lifeguard down at the beach whose whistle got taken by a seagull? Administration sent over an actual order asking us to stamp four hundred tin whistles out of leftover can strips so it doesn't happen again.

**TAMARA** *(neutral)*  
> Crate needs to make the 6:40 down to River Halt. It's heavy, so don't stop to chat. Oh—and the pay sheet docks you five lei for every minute past 6:40 the train pulls out. Don't look at me, I locked the Excel formula already and I'm not redoing it.

**[GAMEPLAY BEAT]**  
*Player carries heavy `whistle_crate` (reduced movement speed) onto the 6:40. The train departs at **06:41**.*

### Beat 2: Delivery (`EXT. DNIESTER BEACH`)

Player drops the crate by **`lifeguard_mitya`**'s tower. Mitya scrambles down, pries the slats open, and pulls out a handful of sharp stamped tin whistles.

**MITYA** *(happy)*  
> Four hundred. Look at all of them. I can keep ten on my lanyard, a box in the tower, a stack under the pier bench—

**[ACTION]**  
Mitya blows a shrill tin blast and waves one toward the pier railing where a fat seagull sits watching.

**MITYA** *(worried)*  
> Ow—shit, the edge is kinda sharp, I cut my lip. Doesn't matter, totally worth it. Here, I signed Tamara's receipt. Don't run on the wet sand walking back!

### Beat 3: Docked Five Lei (`EXT. PRESSWORKS CANNERY`)

**TAMARA** *(neutral)*  
> Cool, Mitya signed it. Let me check Pavel's stub... yeah, 6:41. One minute late, minus five lei. Sorry, spreadsheet's locked, I'm not redoing the formula. Still faster than half my morning crew though, so **Cannery Overtime** is open whenever you want extra shifts.

**[GAMEPLAY HANDOFF]**  
*Flag `cannery_rush_done` set. Cash paid (minus 5 lei) + repeatable **Cannery Overtime** shifts unlocked.*

---

## Side 5: `the_pigeon_mail` — The Pigeon Mail

**Trigger:** After Terminus opens (`train_finalized`). Talk to `babushka_nina` in Block 7 courtyard.  
**Location:** `COURTYARD → FARM → BEACH → CEMETERY → TERMINUS → COURTYARD`  
**Cast:** `babushka_nina`, `mechanic_sergei`, `lifeguard_mitya`, `caretaker_gleb`, `guard_valera`, Player.

---

### Beat 1: Missing Birds (`EXT. BLOCK 7 COURTYARD`)

**NINA** *(worried)*  
> Three of my pigeons never came back from my sister Galya's village. I don't use the post office—those crooks steam envelopes open looking for cash. You've got legs and a train ticket. Go down the line and find my birds before some drunk eats them. Take this fresh note for Galya too.

### Beat 2: Along the Line — Crumb-Trail Luring *(NEW MECHANIC)*

*Mechanic:* Each pigeon perches high and bolts back up if you sprint or fire a gun nearby. Drop **bread crumbs** (bought/borrowed from Dusya) on the ground, step back two tiles, and wait for the bird to flutter down and peck before scooping it gently into Nina's wicker cage.

- **Farm (`mechanic_sergei`):** Tosses seeds to a fat pigeon on his shed roof. *"Yeah, that bird's been hanging around all week. Never drops a note here though—takes off west toward the Terminus whenever the train horn goes off."*
- **Beach (`lifeguard_mitya`):** Pigeon sits on his lifebuoy hook. *"Oh, that's Lieutenant! He sits on the railing with me and keeps the big seagull off the tower. Wait—he's Babushka Nina's? Please don't tell her I fed him crusts, she's scary. He flies toward the Terminus around noon."*
- **Cemetery (`caretaker_gleb`):** Pigeon sits on Grisha's headstone. *"Been sitting on Valkov's slab three days. Quiet, doesn't bother me. Flies over to the guard post every afternoon."*

### Beat 3: The Terminus (`EXT. TERMINUS GUARD HUT`)

All three pigeons sit lined up on **`guard_valera`**'s wooden barrier eating crumbs. Valera stands beneath them holding a tiny unfolded piece of blue paper, reading out loud.

**VALERA** *(happy)*  
> *"...and Galya, men around this courtyard wear earrings now and nobody fixes a lightbulb since Brezhnev died."* — Hell yeah, she's not wrong!

**[ACTION]**  
Valera sees the player watching and folds the paper quickly.

**VALERA** *(neutral)*  
> What? They land right on my hut and I sit out here staring at weeds for nine hours, yeah I read them. Half of what this old lady writes makes more sense than the news.

**VALERA** *(neutral)*  
> Relax, I'm feeding them fine. Her sister tied a reply onto the grey one's leg yesterday anyway. Take it back to her, and tell her Valera agrees about the town council.

### Beat 4: Galya's Letter (`EXT. BLOCK 7 COURTYARD`)

Nina unfolds Galya's reply while her three pigeons flap back onto the courtyard roof. She squints through her glasses, reading half-aloud—and her face darkens instantly.

**NINA** *(worried)*  
> *"Tell Grisha's heir I still remember him hiding in my barn in '89 with two suitcases of East German cassette players telling the militia he was a deaf piano tuner..."*

**[ACTION]**  
Nina crumples the note and jams it in her apron pocket.

**NINA** *(worried)*  
> Galya's been making things up since she hit fifty, ignore every word of that. "Deaf piano tuner." Grisha came down at seven and ate soup like a normal person. Here, take your coins for finding the birds. And who is this Valera? At least somebody around here has his head on straight.

**[GAMEPLAY HANDOFF]**  
*Flag `pigeon_mail_done` set. Reward: coins + new Nina gossip tier.*

---

## Side 6: `the_house_rules` — The House Rules

**Trigger:** After *The Ledger* and gambling once (`house_rules_active` from `casino_barbu`).  
**Location:** `CASINO FLOOR → FARM → ADMINISTRATION → CASINO FLOOR`  
**Cast:** `casino_barbu`, `whale_borislav` *(NEW)*, `bartender_olga`, `mechanic_sergei`, `clerk_boris`, Player.

---

### Beat 1: The Roulette Dispute (`INT. CASINO FLOOR`)

**`whale_borislav`** leans heavily over the roulette rail jabbing his finger at the wheel.

**BORISLAV** *(worried)*  
> Look right there, friend! On the rim! Blue! Ball bounced off seventeen and sat straight on blue! I called it before the drop, pay me thirty-five to one!

**OLGA** *(neutral)*  
> *(behind the bar)* Borislav, baby, there's no blue pocket on a roulette wheel. You're six drinks in looking at chipped paint.

**BORISLAV** *(worried)*  
> Don't try to pull one over on a regular, Olga! Four hundred lei every single week I drop on this table! Get somebody neutral to check the rules!

**[INVESTIGATION BEATS]**
- **Olga:** *"Honestly, sweetheart, I was pouring drinks when it landed, I didn't see shit. Just don't make him walk out or Barbu takes it out on me."*
- **Sergei (Farm):** *"I looked at her wheel last summer. Bearings are worn, leans two degrees left. Also Borislav's definitely colorblind—tried to buy green antifreeze off me once that was dark motor oil."*
- **Clerk Boris (Administration):** Pulls a stained 1997 Rîbniţa Gaming Ordinance book from a bottom drawer, sweating hard. *"Oh god, Barbu sent you? Look—Section Four says disputed wheel marks can be ruled by the proprietor or a neutral third party, including adding a promotional pocket if notarized. Please don't make me stamp a new color, she'll yell at me."*

### Beat 2: The Ruling (`INT. CASINO FLOOR`)

Barbu stands beside the table arms crossed.

**BARBU** *(neutral)*  
> You talked to everyone and dug up Boris's old book. Settle this before he clears out the room.

**[PLAYER CHOICE — `house_rules_ruling`]**
1. **Rule for the House ("It's chipped paint, Borislav. House wins.")**
   - **BORISLAV** *(worried)*: *"Unbelievable. Rigged room. ...Deal me twenty on red, fine."*
   - **BARBU** *(happy)*: *"Good. Here's your chips."* *(Highest Barbu trust bonus.)*
2. **Rule for Borislav ("Call it a mis-spin and refund his stake.")**
   - **BORISLAV** *(happy)*: *"Finally! Put fifty on seventeen, I'm warming up!"*
   - **BARBU** *(neutral)*: *"Soft ruling, though he'll lose those fifty right back to me in ten minutes. Take your chips."*
3. **Add the Blue Pocket ("Section Four lets you register one promotional Blue pocket.")**
   - **BORISLAV** *(happy)*: *"Yes! Put three hundred on blue right now!"*
   - **OLGA** *(happy)*: *"Hold on, I've got blue nail polish in my purse."*
   - **BARBU** *(worried)*: *"You used Boris's 1997 clause to paint my wheel. ...Wait, he just put three hundred on a one-in-thirty-eight pocket? Fine. Leave the paint on. Take your chips."* *(Adds decorative Blue pocket to roulette!)*

---

## Side 7: `the_sealed_envelope` — The Sealed Envelope (Expanded)

**Trigger:** After `epstein_pitch` with `joffery_hopstein` and Terminus open.  
**Location:** `BLOCK 3 STOOP → TERMINUS GUARD HUT → BLOCK 3 STOOP`  
**Cast:** `joffery_hopstein`, `guard_valera`, `bartender_olga`, Player.

---

### Beat 1: Instructions (`EXT. BLOCK 3 STOOP`)

**HOPSTEIN** *(neutral)*  
> Glad you came back. Simple run—pays way better than factory shifts. Take this wax-sealed envelope out to the **Terminus guard hut** and slide it under the loose board behind the barrier box. Don't chat with the guard and don't break the seal. Clean drop, clean payout.

### Beat 2: The Stealth Drop (`EXT. TERMINUS GUARD HUT`) *(NEW MECHANIC)*

*Mechanic (Vision-Cone Stealth):* Hopstein insists nobody can see you make the drop. Wait for **`guard_valera`**'s patrol/vision cone (or Babushka Nina's bench sightline for the early courtyard drop) to turn away before tucking the envelope under the loose board behind the barrier box. If Valera catches you holding it:

**VALERA** *(worried)*  
> Hold up—is that from that rich American guy sitting over on Block 3? Man, don't put his weird shit near my booth. Drop it by the outside fence post when I'm not looking and walk away. I don't even want to know what's inside that thing.

**[PLAYER CHOICE]**
- **Leave it sealed.** *(Unopened path)*
- **Break the wax seal and read it.** *(Single blank card inside reading: **`Thank you for looking.`**)*

### Beat 3A: Return — Unopened (`EXT. BLOCK 3 STOOP`)

**HOPSTEIN** *(happy)*  
> Wax untouched. Good. Here's your coin. People who follow simple instructions do well around me.

### Beat 3B: Return — Opened (`EXT. BLOCK 3 STOOP`)

Hopstein smiles thinly, leaning back on his porch chair.

**HOPSTEIN** *(neutral)*  
> You opened it. "Thank you for looking." Simple test, right? I always check if someone can keep their hands off things before I trust them with anything real.

**HOPSTEIN** *(worried)*  
> We're done. Don't walk past my porch, don't talk about me at the bar—I still have attorneys on retainer in four countries. Stay on your side of town.

*(Later at the bar, `bartender_olga` mentions casually:)*  
**OLGA** *(worried)*: *"Hey, baby, what'd you do to that guy from Block 3? He walked in last night, dropped two hundred lei for a glass of water, asked which floor your flat's on, and smiled so nicely it freaked me out. Watch yourself."*

---

## Side 8: `who_was_grisha` — Who Was Grisha?

**Trigger:** After `first_departure_done`. Ask five different locals about Grisha.  
**Cast:** `conductor_pavel`, `bartender_olga`, `mechanic_sergei`, `baker_dusya`, `caretaker_gleb`.

1. **PAVEL *(Station)*:** *"Grisha Valkov was a retired magician. In 2011 he pulled three boiled eggs out of my coat pocket without stopping. Twice he showed up at 06:40 sharp at the wrong station. Poor navigation, reliable timing. Here, he dropped this brass timetable clip on platform two."*
2. **OLGA *(Bar)*:** *"Magician? Pavel doesn't know shit, baby. Grisha was a chess grandmaster. Played blindfolded against three guys at once, then let me win every Thursday so I'd pour him another splash. Kept this wooden pawn behind my register for ten years. Take it."*
3. **SERGEI *(Farm)*:** *"Grisha was obviously old Soviet intelligence. Look at how he stood—never sat with his back to a door. Bad spy though, told Valera he was KGB every Sunday like an idiot. Left this little compass in my shed, you can have it."*
4. **DUSYA *(Bread Kiosk)*:** *"Don't listen to Sergei, hon. Your uncle was just my best bread customer. Two loaves every morning at seven, never argued over change, never once ate a slice in front of me. Take a warm rye on his memory."*
5. **GLEB *(Cemetery)*:** *"Everybody down in town makes up their own story. Magician, chess player, spy—he was all of them. Easier than arguing about three granite slabs. Found this old silver coin under the hedge stone, keep it."*

**[GAMEPLAY HANDOFF]**  
*Flag `who_was_grisha_done` set. Awards small keepsakes/coins and unlocks extra dialogue options at the Chapter 6 Housewarming.*

---

## Side 9: `the_balcony_laptop` — The Balcony Laptop *(Morrie & Vika kept strictly ambiguous)*

**Trigger:** After meeting `roommate_morrie`, `clerk_vika`, and `receptionist_peter`.  
**Location:** `BLOCK 11 → BLOCK 4 (VIKA & ARKADY) → IVAN'S SHOP → BLOCK 11`  
**Cast:** `receptionist_peter`, `roommate_morrie`, `clerk_vika`, `barber_arkady`, `shopkeeper_ivan`, Player.

---

### Beat 1: The Missing Acer (`EXT. BLOCK 11`)

`receptionist_peter` walks fast beside **`roommate_morrie`** (hotdog suit, holding an energy drink). Peter is genuinely stressed; Morrie is completely relaxed.

**PETER** *(worried)*  
> Dude, I'm going to fail Russian Economic History. My fifteen-page paper was saved on your desktop because my Wi-Fi cut out. Why didn't you go pick your laptop up off the grass Tuesday?

**MORRIE** *(happy)*  
> Bro, I wasn't even mad. Look, I met that girl from the clothes shop at the bus stop, we hung out on her balcony, she chucked my Acer off the railing because I took four minutes to text back. Whatever, it's not like we're dating, I didn't want to make it weird crying about hardware. ...Wait. Actually, my Chişinău Telegram vendor login for BPC-157 is auto-logged on Chrome. Shit. Okay, yeah, we need that back.

**PETER** *(worried)*  
> *(seeing the player)* Yo, can you help me out? Morrie left his smashed laptop in the grass under Block 11 entrance one and now it's gone. Go ask the girl at the Block 4 clothes shop if she picked it up—I don't even know what's going on between them and I'm not walking in there with Morrie.

### Beat 2: Block 4 (`INT. VIKA'S CLOTHES SHOP & ARKADY'S DOORWAY`)

**VIKA** *(neutral)*  
> Oh, hi. You looking for jackets or—wait, did that guy from the bus stop send you? Tell him it's not a thing. I barely even know him. Wait, why, did he say something about me?

**[ACTION]**  
Player explains Peter's midterm is on the laptop and asks if she grabbed it off the lawn. Vika shrugs, immediately cool.

**VIKA** *(neutral)*  
> No. Why would I touch it. I saw that pale guy from the furniture shop poking through the bushes under my balcony at seven in the morning with a tote bag. Creeped me out so I shut the curtains. Go ask him.

**[ACTION]**  
Outside, **`barber_arkady`** leans from his shop doorway comb in hand.

**ARKADY** *(neutral)*  
> Darling, the walls here are paper. Yes, Ivan definitely hauled a bent grey computer back to his shop at dawn—I saw him from my window while setting my hair.

### Beat 3: Ivan's Workbench (`INT. FURNITURE SHOP`)

**`shopkeeper_ivan`** has Morrie's cracked laptop plugged into a spare monitor in back, squinting at a weird open Telegram window.

**IVAN** *(worried)*  
> Um, knock? It was lying in wet grass, okay, salvage rights. Screen hinge is snapped anyway, I was just checking if the hard drive still worked—

**[ACTION]**  
Ivan glances back at the short text log on screen (*"four minutes really?? whatever" / "my bad u up?"*) and looks genuinely bewildered.

**IVAN** *(worried)*  
> Wait, you know the hotdog guy? Dude, what is BPC-157? Is that some steroid guys take now? Because I read two messages—this girl threw his computer off a balcony, he texted back *"my bad"*, and neither of them even sounds mad. None of this makes any sense, man.

**[ACTION]**  
Player demands the laptop back for Peter's midterm (stand firm for free, or toss Ivan 15 lei to skip arguing).

**IVAN** *(neutral)*  
> Fine, take it. Tell your friend to use a thumb drive like a normal person.

### Beat 4: Handover (`EXT. BLOCK 11`)

**PETER** *(happy)*  
> USB port still works. Dude, thank you so much, you saved my semester.

**MORRIE** *(happy)*  
> Sick, got my Telegram back too. Wait—did she say anything? No? Cool, whatever, not a thing anyway. Here, take some cash for wrestling Ivan—first beer tonight's on me.

**[GAMEPLAY HANDOFF]**  
*Flag `balcony_laptop_done` set. Cash + goodwill with Peter, Morrie, and Arkady.*

---

## Side 10: `mitya_whistle` — Mitya's Regulation Whistle *(NEW MECHANIC: Pier Seagull Dodge & Bait)*

**Trigger:** Accepting Mitya's whistle ask in `lifeguard_mitya.json` (`mitya_whistle_lost`).  
**Location:** `EXT. DNIESTER BEACH — LIFEGUARD TOWER & PIER`  
**Cast:** `lifeguard_mitya`, `baker_dusya` *(optional)*, `mechanic_sergei` *(optional)*, Giant Pier Seagull, Player.

---

**[VISUAL]**  
At the far end of the wet wooden pier sits a huge, scarred seagull with Mitya's brass whistle lanyard tangled around its neck.

**MITYA** *(worried)*  
> *(yelling from the tower, voice cracking)* Watch the wet planks! He goes straight for your hair! God, my voice cracked again.

**[NEW PLAYABLE MECHANIC — PIER SEAGULL ENCOUNTER]**  
- Step onto the pier and the seagull enters a playful micro-encounter: it telegraphs low dive-bombs straight down the narrow wet planks (puddle tiles make you slide slightly if you sprint).
- **Bait route (`baker_dusya`):** Grab yesterday's rock-hard rye heel crust from Dusya (*"Keeps greedy birds busy ten minutes, sweetheart"*). Dodge one swoop, toss the crust onto the pier bench to pin the bird pecking for 3 seconds, and dash in to snatch `mitya_whistle`.
- **Sergei's terrible advice (`mechanic_sergei`):** Sergei tells you *"Don't let a river bird push you around—chest out, direct eye contact, don't blink."* Trying it gets your hat knocked off until you fire a warning shot to scare the bird into dropping the whistle in the reeds.

**[RETURN TO MITYA]**

**MITYA** *(happy)*  
> My whistle! Barely even scratched. *(blows one crisp blast)* Okay, we're back in business. Here's your pay from the beach box—and please wait thirty minutes after eating before you walk near the water.

---

## Side 11: `block9_kitchen` — The Block 9 Kitchen Rota *(NEW Moldova Side Mission)*

**Trigger:** Talk to `clerk_boris` at Administration (or outside Block 9 communal flat) after Chapter 1.  
**Location:** `INT. ADMINISTRATION → INT. BLOCK 9 COMMUNAL KITCHEN (NEW!) → BAR & BREAD KIOSK`  
**Cast:** `clerk_boris`, `bartender_olga`, `baker_dusya`, `mechanic_sergei`, Player.

---

### Beat 1: Boris Can't Boil an Egg (`INT. ADMINISTRATION`)

`clerk_boris` sits behind his desk looking even paler and sweatier than usual, chewing dry crackers out of a wrapper.

**BORIS** *(worried)*  
> Look, I know you don't live in Block 9, please don't laugh. I share Entrance One's communal kitchen with **Olga** and **Dusya**. One stove, one fridge, one wall rota.

**BORIS** *(worried)*  
> Ever since Sergei left Olga for Dusya, I haven't been able to cook a single meal. Tuesday Olga threw Dusya's bread yeast out the window. Wednesday Dusya hid Olga's frying pan behind the radiator. And Sergei keeps walking into *my* communal kitchen shirtless at seven in the morning drinking my milk straight out of the carton!

**BORIS** *(worried)*  
> If I step in between them, Olga threatens to tell Barbu about my bar tab and Dusya gives me the cold shoulder at the kiosk. Please—you talk to all three of them anyway. Go straighten out the kitchen rota before I starve on dry crackers!

### Beat 2: The Communal Standoff (`INT. BLOCK 9 COMMUNAL KITCHEN`)

Narrow kitchen. **`bartender_olga`** stands by the sink holding a mug of vodka-tea; **`baker_dusya`** stands by the stove tapping her wooden spoon; **`mechanic_sergei`** leans on the open fridge door in a grease-stained tank top sipping straight from Boris's milk carton.

**OLGA** *(worried)*  
> Tell your little boyfriend to put a shirt on in a shared flat, Dusya! And give me back my cast-iron skillet before I dump your starter dough down the toilet!

**DUSYA** *(happy)*  
> Oh, calm down, sweetheart, you're going to raise your blood pressure again. Maybe if you washed your pan instead of leaving grease in the sink all week, nobody would have to put it away for you, hon.

**SERGEI** *(neutral)*  
> *(wiping milk off his mouth)* Honestly, Boris should be thanking me. Whole milk's inflammatory anyway, kills your skin clarity. You guys need to settle down, cortisol ages your face.

**[PLAYER RESOLUTION OPTIONS]**
1. **Enforce Boris's Strict Timed Rota** *(find Olga's hidden skillet behind the radiator, return Dusya's spare yeast packet from the kiosk, and kick Sergei out of the communal fridge — Boris gets 7–8 a.m. guaranteed solo stove time!)*
   - **OLGA** *(neutral)*: *"Fine. As long as she stays off my burner after nine and he stops flexing near my dish rack."*
   - **DUSYA** *(neutral)*: *"Whatever keeps poor Boris from sweating on the linoleum, sweetheart."*
   - **SERGEI** *(neutral)*: *"Alright, alright, low-energy kitchen anyway. Let's go to my place, Dusya."*
2. **Side with Olga** *(force Dusya to hand back the skillet first; Olga slips you free bar credits, Dusya raises bread prices slightly for a day).*
3. **Side with Dusya & Sergei** *(tell Olga to wash her dishes; Dusya gives you free loaves, Olga yells at you for five minutes).*

**[RETURN TO BORIS]**

**BORIS** *(happy)*  
> Wait—I actually get the stove from seven to eight? Alone? Nobody yelling, nobody shirtless drinking my milk? Oh, thank God. Here—take forty lei out of my pocket, worth every kopek.

---

## Side 12: `the_low_taper` — The Low Taper *(NEW MECHANIC: Barber Clipper Fade)*

**Trigger:** After talking to both `barber_arkady` and `mechanic_sergei` (once Farm Halt is open).  
**Location:** `EXT. FARM → INT. ARKADY'S BARBER SHOP (BLOCK 4) → BREAD KIOSK`  
**Cast:** `mechanic_sergei`, `barber_arkady`, `conductor_pavel`, `baker_dusya`, Player.

---

### Beat 1: Sergei Finds Out (`EXT. FARM`)

`mechanic_sergei` stands beside his tractor staring furiously at his phone, holding a pocket mirror up to the side of his head.

**SERGEI** *(worried)*  
> Hey. Come look at my sideburns. Do these look blended to you? No, don't lie—I watched a breakdown video last night. For *two years* I've been walking into Arkady's shop showing him a low taper fade, and the guy's just been giving me a regular Soviet short back-and-sides!

**SERGEI** *(worried)*  
> Do you know how much facial harmony I lost walking around with flat sides? Come down to Block 4 with me—if I walk in there alone he starts touching my hair and talking about Tiraspol opera until I forget what I came for.

### Beat 2: The Barber Shop (`INT. ARKADY'S BARBER SHOP`)

Sergei pushes open the shop door right as **`conductor_pavel`** sits stiffly in the barber chair holding his laminated 2019 haircut photograph in both hands. **`barber_arkady`** pauses with scissors raised.

**ARKADY** *(happy)*  
> Sergei, darling! Not Thursday already, is it? Oh, you smell of diesel—sit by the window until I finish Pavel's ears.

**SERGEI** *(worried)*  
> Stop calling me darling and look at my head, Arkady! Two years I ask you for a low taper and you've been giving me my dad's 1984 haircut!

**ARKADY** *(neutral)*  
> My dear, you have thick cowlicks behind both ears. If I shave the sides down to skin like that American boy on your telephone, your head will look like a walnut. I gave you what suits your bone structure.

**PAVEL** *(neutral)*  
> *(still wearing the barber cape, turning stiffly)* Sergei has strong posture and high masculine symmetry. If he requests a low taper, you should measure the millimeters accurately. What is a taper?

**SERGEI** *(worried)*  
> Stay out of it, Pavel, you don't know what it is. Look, Arkady, fade these sides right now or I'm going to Chişinău!

**ARKADY** *(worried)*  
> I do not work with clippers when men shout in my mirror. *(hands the humming electric clippers straight to the player)* You think a fade is so easy, darling? Sit him in the spare chair and trim him yourself!

**[NEW PLAYABLE MECHANIC — BARBER CLIPPER FADE MINIGAME]**  
- Pixel UI view of the side of Sergei's head with a dotted fade line. Guide the humming clippers smoothly along the line without straying too high and buzzing a bald patch into his crown!
- **Clean fade:** Sergei leans into the mirror beaming (*"Finally! Look at that blend!"*). Arkady mutters (*"Beginner's luck."*).
- **Botched chunk / bald spot:** Sergei panics (*"What did you do to my temple?!"*), Arkady sighs and rescues it into a regular short back-and-sides, and sends you over to ask **Dusya** at the Bread Kiosk to calm him down (*"Tell him it brings out his cheekbones, hon, he'll calm right down"*).

### Beat 3: Resolution (`INT. ARKADY'S BARBER SHOP`)

**ARKADY** *(happy)*  
> Eleven seasons at the theatre, darling, you learn how to handle leading men. Here—free haircut voucher next time you sit in my chair, and twenty lei for saving my afternoon.

---

## Side 13: `aunt_raisa_visit` — Aunt Raisa's Inspection *(NEW MECHANIC: 90-Second Shop Reset — No Morrie)*

**Trigger:** After meeting `clerk_vika`, `barber_arkady`, `foreman_tamara`, and `shopkeeper_ivan`. Talk to `clerk_vika` in the Block 4 clothes shop.  
**Location:** `INT. VIKA'S CLOTHES SHOP → IVAN'S SHOP → VIKA'S SHOP`  
**Cast:** `clerk_vika`, `barber_arkady`, `foreman_tamara`, `shopkeeper_ivan`, Player.

---

### Beat 1: Full Spiral (`INT. VIKA'S CLOTHES SHOP`)

`clerk_vika` paces fast behind the black-painted wooden counter. Cardboard boxes of beige wool cardigans are shoved clumsily behind the curtain.

**VIKA** *(worried)*  
> Oh my god, thank god it's you. My aunt Raisa just called—her knees feel better so she's getting off the bus in like two minutes to check the shop. I painted her counter black! I hid every single beige cardigan in the storage closet! And I texted her I quit four times and she just replied *"bring milk"*!

**VIKA** *(worried)*  
> Grab wood stain from Ivan next door and help me fix this before she gets to the window! Will you help? Please don't say maybe.

### Beat 2: The 90-Second Scramble *(NEW PLAYABLE MECHANIC)*

*Mechanic:* First pick up wood polish from **Ivan** (*"Black paint over Soviet oak? Twenty lei."*) and optionally tell **Arkady** next door to stall Raisa with theatre gossip (**+20 seconds** on the timer!). Then enter Vika's shop to start a frantic **90-second top-down shop reset**:
1. Scrub the black counter with Ivan's polish (hold interact in 3 spots).
2. Carry 4 heavy cardboard boxes of beige cardigans out of the back closet to the front racks (slow walk while carrying).
3. Deal with **`foreman_tamara`**, who wanders in mid-countdown filming the vintage leather rack on her phone:  
   **VIKA** *(worried)*: *"I literally blocked you! Why are you filming my rack right now?!"*  
   **TAMARA** *(neutral)*: *"Chill, I'm not posting the mannequin this time, I just wanted to check the tag—wait, did you paint this counter with house paint?"*  
   *(Shoo Tamara out—or convince her to buy one beige cardigan for 15 lei: `"Fine, honestly it's kinda vintage anyway."`)*

### Beat 3: Just in Time (`INT. VIKA'S CLOTHES SHOP`)

Timer hits zero just as Aunt Raisa's shadow passes Arkady's doorway next door. Vika drops a lace doily over the last black corner of the counter and lets out a long breath.

**VIKA** *(happy)*  
> Okay... yeah, she won't notice. Seriously, thank you. Sorry I freaked out. Take a free outfit credit from the rack, or cash if you hate Raisa's cardigans. Come back later, okay?

---

## Side 14: `courtyard_lightbulb` — The Third-Floor Lightbulb *(NEW MECHANIC: Soviet Fuse-Box Puzzle)*

**Trigger:** After talking to `babushka_nina` about the courtyard (`courtyard` topic in `babushka_nina.json`).  
**Location:** `BLOCK 7 COURTYARD → LENA'S FLAT → IVAN'S SHOP → ADMINISTRATION → BLOCK 7 HALLWAY`  
**Cast:** `babushka_nina`, `neighbor_lena`, `shopkeeper_ivan`, `clerk_boris`, Player.

---

### Beat 1: Nina Starts a Collection (`EXT. BLOCK 7 COURTYARD`)

**NINA** *(worried)*  
> Third-floor stairwell bulb's been dead since Easter. I nearly broke my hip carrying groceries up last night while everybody in this block acts blind. Housing office won't send an electrician unless we file a petition and buy the bulb ourselves.

**NINA** *(neutral)*  
> Collect ten lei from Lena next door, get something out of Ivan since he drags heavy tables up our stairs, and make Boris at Administration stamp a maintenance form. And do *not* buy a bulb from Dusya's cousin's stall—I'd rather break my hip in the dark.

### Beat 2: The Rounds & The Fuse Box *(NEW PLAYABLE MECHANIC)*

- **Lena:** Hands over 10 lei instantly. *"Take twenty if it keeps Nina from banging on my door at seven in the morning."*
- **Ivan:** Defensive (*"I don't even live in Block 7!"*), then hands over a dusty **1987 Soviet 40-watt bulb** from his back closet just to stop her yelling.
- **Boris:** Sweats checking the 2024 ledger (*"Block 7's staircase isn't even on the electrical map! Somebody deleted it in '09! Here's an Emergency Stamp, please don't ask where the wire runs!"*).
- **NEW MECHANIC — Block 7 Soviet Fuse-Box Puzzle:** You screw Ivan's 1987 bulb into the third-floor socket—nothing happens. Open the rusty hallway breaker box: five cracked toggle switches share overloaded wiring across Apartments 12, 14, and 15. Flip the right combo so the **3rd-Floor Landing** lights up *without* tripping **Nina's TV** (she bangs on Apartment 12's door yelling *"Hey! My evening news!"* if you kill her circuit) or **Lena's alarm clocks**!

### Beat 3: Warm Light (`EXT. BLOCK 7 COURTYARD`)

Warm yellow light steadies over the stairwell.

**NINA** *(happy)*  
> Look at that—a real 1987 bulb. Warm light, not that sick blue glare. Ivan actually did one useful thing? Tell him he still needs a haircut. Keep Lena's change and take a jar of pickled peppers from my kitchen.

---

## Side 15: `lena_ticket_shift` — The Ticket Window Shift *(NEW MECHANIC: Ticket & Exact-Change Rush)*

**Trigger:** After `first_departure_done` and `lena_quiet`. Talk to `neighbor_lena` at Apartment 15 in the morning.  
**Location:** `APARTMENT 15 → CENTRAL STATION TICKET WINDOW → APARTMENT 15`  
**Cast:** `neighbor_lena`, `conductor_pavel`, `shopkeeper_ivan`, `bartender_olga`, `babushka_nina`, Commuters, Player.

---

### Beat 1: Bad Fever (`INT. LENA'S FLAT — APARTMENT 15`)

`neighbor_lena` sits wrapped in a blanket next to three alarm clocks, hoarse and miserable.

**LENA** *(worried)*  
> Hey... sorry, I've got a nasty fever, I can barely stand up straight. If I call out sick, Pavel docks my monthly attendance bonus—and that's half my Lyon ticket jar.

**LENA** *(worried)*  
> Could you please sit behind my ticket glass for one quick morning rush so the drawer balances? Sell fifteen-lei stubs, give exact change, and don't let Pavel catch on until the box matches. I'll split the shift pay with you.

### Beat 2: Behind the Plexiglass *(NEW PLAYABLE MECHANIC — TICKET WINDOW RUSH)*

*Mechanic (Papers-Please-Lite 2-minute shift):* Commuters step up to the glass naming destinations (Beach, Farm, Cannery, Cemetery, Terminus) and handing over 20/50/100 lei notes—select the matching destination stamp, click exact change coins back through the tray, and handle **three live cast interruptions mid-shift**:
1. **`shopkeeper_ivan`** walks up holding a paper cup of tea, stops cold seeing you instead of Lena.  
   **IVAN** *(worried)*: *"Oh. Um. Where's Lena? Not that I was looking for her, I just had a question about freight rates. ...Is she sick? Actually don't tell her I stopped by."* *(leaves fast)*
2. **`bartender_olga`** slides a half-empty vodka bottle under the slot.  
   **OLGA** *(happy)*: *"Hey, cutie, trade me three platform stubs for this—no? Worth a try. Tell Lena to drink hot tea with honey."*
3. **`babushka_nina`** argues for ten seconds while the queue backs up (*"Fifteen lei?! Under Brezhnev this was five kopeks!"*) before slapping exact coins down anyway.

At the end of the rush, **`conductor_pavel`** walks straight up to the glass with a clipboard and counts your drawer.

**PAVEL** *(neutral)*  
> You are not Lena Moraru. ...Cash balances to zero variance. Receipts match. Technically this is an unauthorized substitution. However, fever is a biological failure, not laziness. Tell Lena her attendance bonus is intact. Do not repeat this arrangement.

### Beat 3: Good News (`INT. LENA'S FLAT`)

**LENA** *(happy)*  
> He let me keep the bonus? Pavel? Wait—and Ivan came by with tea and bolted when he saw you? Thank you so much for sitting there instead of me. Here's your half of the shift pay.

---

## Side 16: `pickup_block4` — Pickup at Block 4 *(NEW MECHANIC: Half-Court Shootaround)*

**Trigger:** After Chapter 3 (`aquarium_defense_done` / `fishing_done`). Talk to `receptionist_peter` outside the clinic or behind Block 4.  
**Location:** `EXT. BLOCK 4 ASPHALT COURT (NEW!)`  
**Cast:** `receptionist_peter`, `roommate_morrie`, `hoops_katya` *(NEW)*, `foreman_tamara`, Player.

---

### Beat 1: Peter's Hill to Die On (`EXT. BLOCK 4 ASPHALT COURT`)

`receptionist_peter` stands on the cracked concrete half-court bouncing an old leather basketball in his Turkey jersey and fez. **`roommate_morrie`** sits on the tilted wooden bench in his hotdog suit. **`foreman_tamara`** leans on the chain-link fence next to **`hoops_katya`** (tall, calm, worn sneakers and sweatpants).

**PETER** *(happy)*  
> No, seriously, I'm not even hating! All I'm saying is I'm six-foot-one, I played varsity junior year, I still lift with Morrie—purely physically, I could definitely beat the twelfth woman off a pro bench one-on-one. Just based on size!

**TAMARA** *(neutral)*  
> Okay, cool theory. Katya didn't even go pro—she played two years in the Tiraspol university league and works stock at the market. Twenty lei says she beats you to eleven before you score three points.

**PETER** *(happy)*  
> Wait—Katya from rec league? Oh hey, Katya! Look, nothing personal at all, you've got a super smooth jumper, I just don't think you can guard me in the post—

**KATYA** *(neutral)*  
> Check ball.

**MORRIE** *(happy)*  
> *(calling to the player)* Yo, come watch this! I got fifty lei on Peter! Peter, back her down, use your elbows!

### Beat 2: Peter Gets Cooked & Your Shootaround *(NEW PLAYABLE MECHANIC)*

Quick visual beat: Katya strips Peter's first crossover, hits two clean jumpers, and blows right past his flat feet to win **11–1**.

**KATYA** *(neutral)*  
> Good game. Your jumper's flat when you get tired, bend your knees more. *(tosses the basketball to the player)* You play? Beat five shots from the spots, I'll split Tamara's twenty with you.

**[NEW PLAYABLE MECHANIC — HALF-COURT SHOOTAROUND]**  
- Take 5 shots around the Block 4 half-court using a snappy **2D arc-timing bar** (hold to charge power, release inside the green sweet-spot window—wind/distance tightens the bar on corner threes!). Morrie hypes every make from the bench and groans loudly on bricks.
- Unlocks the **Block 4 Hoop** permanently as a free repeatable town minigame!

**TAMARA** *(happy)*  
> Pay up, Peter, twenty lei. Good hustle though.

**PETER** *(worried)*  
> *(hands on knees, then grins sheepishly)* Okay, yeah, she completely cooked me. Look, in my defense, I'm wearing jeans and the court slopes left. Thanks for playing, bro—at least one of us hit a jumper.

---

## Side 17: `olga_happy_hour` — Olga's Happy Hour *(BRAND NEW Moldova Cast Mission + MECHANIC)*

**Trigger:** Available from Chapter 1 once you've had tea at Olga's bar (`olga_tea`). Talk to `bartender_olga` during evening rush.  
**Location:** `INT. OLGA'S BAR`  
**Cast:** `bartender_olga`, `casino_barbu`, `clerk_boris`, `roommate_morrie`, `conductor_pavel`, Player.

---

### Beat 1: Too Drunk to Stand (`INT. OLGA'S BAR`)

`bartender_olga` grips the edge of the wooden counter, eyes half-shut, looking green. The bar stools are filling up fast.

**OLGA** *(worried)*  
> Hey, baby... thank god. I drank three of the dark bottles after Sergei walked past the window with Dusya and the whole floor is tilting. If Barbu comes out of her office and catches me slumped over the sink she's adding another five hundred to my debt.

**OLGA** *(worried)*  
> Jump behind the counter for two minutes while I lie down behind the ice machine? Pour whatever they ask for, and if you see Barbu's office door crack open, *hide my personal vodka bottle under the sink*! I'll slip you thirty lei out of the tip jar.

### Beat 2: Behind the Bar *(NEW PLAYABLE MECHANIC — POUR & HIDE)*

*Mechanic (90-second bar rush):*
- Regulars step up ordering specific pours (tap the matching bottle/kettle and slide the glass down the counter):
  - **`clerk_boris`** whispers frantically: *"Tea. Extra strong. Please don't look at me."*
  - **`roommate_morrie`** (hotdog suit) grins wide: *"Double beer, bro, Olga knows my tab!"*
  - **`conductor_pavel`** stands stiffly at the end: *"Black tea. Zero alcohol. Do not spill on the counter."*
  - Plus thirsty factory workers ordering straight vodka/beer.
- **Stealth interrupt:** Every 15–20 seconds, **`casino_barbu`**'s back-office door creaks open and she steps out scanning the counter! Hit the hide button in time to duck Olga's open personal bottle behind the ice bucket while looking busy wiping a glass—otherwise Barbu docks your payout and yells at Olga!

### Beat 3: Survived (`INT. OLGA'S BAR`)

Olga crawls back up from behind the ice machine rubbing her forehead as the crowd thins.

**OLGA** *(happy)*  
> She didn't even notice? Oh, sweetheart, you're an angel. Here's thirty lei—and next spiked tea's always on the house.

---

## Side 18: `morrie_midnight_pr` — Midnight PR *(BRAND NEW Moldova Cast Mission + MECHANIC)*

**Trigger:** Available after Chapter 1 once you've met `roommate_morrie` and `babushka_nina`. Find `roommate_morrie` and `receptionist_peter` in the Block 11 courtyard after **21:00**.  
**Location:** `EXT. BLOCK 11 / BLOCK 7 COURTYARD — NIGHT`  
**Cast:** `roommate_morrie`, `receptionist_peter`, `mechanic_sergei`, `babushka_nina`, Player.

---

### Beat 1: Streetlight Barbell (`EXT. COURTYARD — NIGHT`)

Under a flickering yellow streetlight, **`roommate_morrie`** (wearing the hotdog suit) has dragged a rusty Soviet weight bench and a barbell loaded with mismatched iron plates onto the concrete. **`receptionist_peter`** stands nearby holding a cheap flashlight looking deeply nervous.

**MORRIE** *(happy)*  
> Yooo, perfect timing! Peter's holding the flashlight so I need a real spotter. Elbow finally stopped clicking from those Chişinău vials—going for a clean one-twenty PR tonight! Tried texting that girl from the bus stop to come watch, she left me on read, whatever, let's lift!

**PETER** *(worried)*  
> Dude, if you drop a hundred and twenty kilos on your neck at eleven at night, Nina's going to call the priest and the police. Spot him, bro, I'm holding the light.

### Beat 2: The Spotter Minigame *(NEW PLAYABLE MECHANIC — RHYTHM + FREEZE)*

*Mechanic:*
- Morrie lies back on the bench and starts pressing. Hit the **rhythm-bar sweet spot** on each rep to keep the bar level and help him lock out 5 heavy reps.
- **Mid-set complications:**
  1. **`babushka_nina`** yanks open her third-floor window shutter whenever the plates clank loud (*"Who the hell is banging iron at midnight?!"*) — you have to **freeze completely silent** for 2 seconds until she slams the shutter shut!
  2. **`mechanic_sergei`** wanders past from the farm squinting under the streetlight: *"Elbows are flaring, man, gonna blow your rotator cuff. Narrow your grip."* (Morrie yells back mid-rep: *"Shut up, Sergei, spotter's got me!"*)

### Beat 3: New PR (`EXT. COURTYARD — NIGHT`)

*SFX: Iron clanks softly onto the rack.* Morrie hops up beaming, sweating inside the hotdog foam.

**MORRIE** *(happy)*  
> BOOM! One-twenty, clean lockout! Told you those vials work! Here—take twenty-five lei for spotting me, bro. Come grab a beer tomorrow!

**PETER** *(worried)*  
> Let's drag this bench inside before Nina throws a flowerpot at us.

---

## Side 19: Shelved "The Line" Side Quests *(Optional Compact Pack)*

*Former Chapter 3 gate missions shelved as optional sandbox side quests:*

- **19A. `three_headstones` (`caretaker_gleb`, `notary_gruzin`):** Tiraspol sends an audit notice ordering Gruzin to register *one* headstone for Grisha instead of three (*Magician*, *Chess Master*, plain concrete). Gleb refuses to move two-hundred-kilo granite slabs off his grass (*"Gruzin can haul them down himself"*). Player can register all three under one "family plot" slip, pick one official title, or bring Gleb plum brandy so he props burlap over two slabs until the auditor drives off.
- **19B. `scrap_run` (`mechanic_sergei`, `foreman_tamara`):** Sergei needs stamped steel plate from the Cannery to weld a farm trailer but hates dealing with Tamara. Tamara sells the plate for 50 lei—or 40 if Sergei promises to stop giving her crew posture tips near the loading bay.
- **19C. `water_for_the_boiler` (`conductor_pavel`, `lifeguard_mitya`):** Station water tank freezes; Pavel needs the river intake pump opened at Beach Halt. Mitya insists on running a drowning-safety checklist before letting anyone touch the lakeside valve while Pavel checks his watch on the bank.
- **19D. `customs_formalities` (`guard_valera`, `clerk_boris`):** Chişinău sends Valera a blank "border asset inventory" form for his nonexistent border. Boris sweats trying to pad a valid list (*one wooden gate, one hut, two chairs*) without triggering an audit; handing Valera the stamped sheet earns his cash and rare praise for Boris.

---

## Side 20: `instagram_notes` — Instagram Notes *(NEW MECHANIC: Bar Darts)*

**Trigger:** Ask Morrie *"What are you doing tonight?"* (new hub choice in `roommate_morrie.json`, shown once you've met Peter and Carl). Saying yes sets `como_night_invited`.  
**Location:** `OLGA'S BAR → INT. PETER & MORRIE'S FLAT (BLOCK 11, ENTRANCE 2) → EXT. TOWN CENTER → INT. COMO TAP → EXT. PLANNED PARENTHOOD → INT. CLINIC BACK ROOM`  
**Cast:** `roommate_morrie`, `receptionist_peter`, `friend_carl`, **Vivian** (no NPC record, no portrait), **Vivian's friends** (encounter fighters), **the protestors** (encounter fighters), Player.  
**Mission file:** `content/story/missions/7x_instagram_notes.json`. `side` group, `"freePlay": true`, `"noPolice": true` while active (the second fight is on Town Center's main street).

---

### Beat 0: The Invite (`INT. OLGA'S BAR`, dialogue)

**[PLAYER CHOICE]** *"What are you doing tonight?"*

**MORRIE** *(happy)*  
> Tonight? Como Tap with the guys bro. Karaoke night it will be a movie. You're coming. No, you're coming. Pregame at our place at nine, Block 11 entrance two.

| Choice | Effect | Next |
| --- | --- | --- |
| I'm in. | setFlag `como_night_invited` | `como_yes` |
| Another night. | — | `hub` |

**MORRIE** *(happy)* · `como_yes`  
> LET'S GO DUDE. Don't bring anything, Carl's got a handle. Door's open, we never lock it. Just don't drink anything out of the fridge door, that's not juice.

**[OBJECTIVE]** *Pregame at Morrie and Peter's flat (Block 11, entrance 2) after 21:00.* While the mission is active, all three are home from 20:00 to 02:00 instead of following their schedules.

---

### Beat 1: Pregame (`INT. PETER & MORRIE'S FLAT — NIGHT`, cutscene `como_pregame`)

**[ACTION]**  
Entering the flat in the window fires the beat. **Morrie** (hotdog suit) stands at the table with a shaker bottle. **Carl** is on the kitchen sofa with a handle of vodka between his feet. **Peter** (fez, Turkey jersey) is checking his hair in the dark window.

**MORRIE** *(happy)*  
> THERE he is. Okay okay okay. Carl, pour him one.

**CARL** *(neutral)*  
> Bet. It's vodka bro, it's clear so it's basically water. Beer bloats you out, we are vodkamaxing.

**PETER** *(happy)*  
> Dude I'm so glad you came. Morrie's been talking about Como all week. He thinks he's gonna meet his wife there.

**MORRIE** *(neutral)*  
> I am gonna meet my wife there. It's karaoke night. A girl who sings karaoke on a Tuesday is down for anything.

**PETER** *(worried)*  
> That is sooo funny. Okay we're late, we're walking.

**[ACTION]**  
The three of them file out the door. Cutscene ends on the stairwell; control returns outside Block 11 with the group already moving.

---

### Beat 2: The Walk (`EXT. TOWN CENTER — NIGHT`, gameplay)

**[GAMEPLAY]** *Follow the group to Como Tap.*  
Morrie, Peter and Carl walk the route from Block 11 to the Como Tap door at a slow stroll. If the player falls more than ~8 tiles behind, they stop and turn around until the player catches up. At the door they stop and wait; the player walks in with them (map change to `interior_como_tap`).

**Barks** (one each, over their heads, the first time they stop to wait):

- **CARL:** *"Bro come on."*
- **PETER:** *"Dude we're gonna lose the booth."*
- **MORRIE:** *"Keep up man, my buzz is dying."*

**Barks on the walk** (timed, in order):

- **CARL:** *"You tryna lift tomorrow? Hungover leg day hits different bro."*
- **MORRIE:** *"I took a little something before we left. Telegram guy says it's for tendons. My tendons feel incredible."*
- **PETER:** *"If I don't match with anyone tonight I'm getting Hinge Premium. For the year this time."*

---

### Beat 3: Darts (`INT. COMO TAP`, cutscene `como_darts` → minigame)

**[ACTION]**  
Inside: string lights, the karaoke screen scrolling lyrics nobody is singing, a guy in the back losing at pool. Peter is already at the dartboard pulling darts out of the cork.

**PETER** *(happy)*  
> Darts. You and me. Loser buys the next round.

**CARL** *(neutral)*  
> Bro he's been practising on the back of Morrie's door. There's holes everywhere.

**PETER** *(happy)*  
> Lowkey I think I could go pro. Like the worst woman on the women's pro tour? I'd beat her.

**[GAMEPLAY — NEW MINIGAME `como_darts`, kind `darts`]**  
Three rounds, three darts a round, highest total wins. The crosshair drifts over the board in a slow loop; holding the button steadies it for about a second, then the hand starts to shake worse than before. Release to throw. The drift gets wider each round. Peter throws between your rounds (scripted: two decent rounds, then one dart in the wall).

Win or lose, the mission moves on. Sets `como_darts_played`; a win also sets `como_darts_won`.

**PETER** *(worried)* · *if the player won*  
> No, the lights in here are crazy. There's a glare right on the twenty. Rematch later.

**PETER** *(happy)* · *if the player lost*  
> Pro tour baby. You're buying.

---

### Beat 4: Vivian (`INT. COMO TAP`, cutscene `como_vivian`)

**[ACTION]**  
The camera drifts to the far end of the bar. **Vivian** sits between her friends: dark red hair, very pale, black everything. Her **three friends** around her: dyed hair, piercings, platform boots. None of them are talking. Morrie stops with his drink halfway up.

**MORRIE** *(happy)*  
> Bro. Bro. That's Vivian. She's lowkey kind of crazy but I'm gonna marry her.

**CARL** *(worried)*  
> Dude don't.

**MORRIE** *(happy)*  
> She posted a note last week that just said "everyone here is so boring." She's talking about this town. I'm not boring. I'm the one guy here who's not boring.

**[ACTION]**  
Morrie puts his beer down on the dartboard ledge and walks toward the bar. Slowly. The camera follows him the whole way. The karaoke track ducks down to almost nothing. One by one, her friends turn to look at him.

**MORRIE** *(neutral)*  
> Hey uh. I like your Instagram notes?

**[ACTION]**  
**Pause: 3 seconds.** Nobody moves. One of the friends sets her drink down.

**VIVIAN** *(no portrait)*  
> ...

**[ACTION]**  
**Pause: 2 seconds.** Vivian reaches into her bag, comes out with a **sawed-off shotgun** (`sawed_off`), and fires once, point blank. Morrie's head gets blown off. The hotdog suit is intact. His head is not. The music cuts out completely.

**[ACTION]**  
**Pause: 2 seconds.**

**CARL** *(worried)*  
> Holy shit.

**[ACTION]**  
Vivian finishes her drink, puts money on the bar. Her friends stand up and draw. Cutscene ends.

---

### Beat 5: Karaoke Night (`INT. COMO TAP`, encounter `como_tap`)

**[GAMEPLAY]** *Survive.*

- **Group `vivian_friends`:** the three friends from the bar, awake immediately. **High health** (well above the RecWell regulars), pistols and a shotgun.
- **Group `vivian_friends_late`:** four more girls in the same style come in through the front door **about 6 seconds** after the fight starts, so they come in behind the player. Same health.
- **Allies:** **Peter** (his grandpa's `revolver`) and **Carl** (`smg`). Both have big health pools and fight from cover behind the booths.
- Bar staff and the pool guy flee on the first shot.
- **Morrie's body** stays on the floor by the bar for the rest of the mission (headless corpse sprite, still in the hotdog suit).

**Barks during the fight:**

- **PETER** *(when the late group comes in)*: *"There's MORE of them??"*
- **CARL:** *"They all have the same bangs."*

**Fail rules:** If the player dies, they respawn at the Como Tap door and the fight continues. If **Peter or Carl** dies, the mission restarts from morrie walk up to vivian (encounter reset).

---

### Beat 6: What the Fuck (`INT. COMO TAP`, cutscene `como_aftermath`)

**[ACTION]**  
Quiet. Broken glass. The karaoke screen is still scrolling lyrics. Peter stands over Morrie.

**PETER** *(worried)*  
> What the fuck. What the FUCK. Okay. Okay. Nobody freak out. I can fix this.

**PETER** *(neutral)*  
> There's a cloning machine at the clinic. In the back room. I'm not supposed to talk about it, I signed like four NDAs. If we get his DNA, we can clone him.

**PETER** *(neutral)*  
> I've seen them use it. Twice. It works. *(holds out a vial)* Here. Swab him. I can't do it dude, he's my roommate.

**[ACTION]**  
Top-level `give_item` **`dna_vial_empty`** and `set_flag` `como_fight_done` (outside any `dialogue` step, so skipping the cutscene still applies them).

---

### Beat 7: The Swab (`INT. COMO TAP`, gameplay)

**[GAMEPLAY]** *Collect Morrie's DNA.*  
Spot `morrie_dna_swab` on Morrie's body (requires `dna_vial_empty`). Interacting shows:

> *You swab the inside of the hotdog suit's collar. The vial goes cloudy.*

Swaps `dna_vial_empty` → **`dna_vial_morrie`**. **[OBJECTIVE]** *Take Morrie's DNA to Planned Parenthood.* Peter and Carl lead the way with the same stop-and-wait walk as Beat 2.

**Barks on the walk:**

- **PETER:** *"He owes me half of November's rent. Does the clone owe me rent?"*
- **CARL:** *"Bro is the clone gonna be natty?"*
- **PETER:** *"...No."*

---

### Beat 8: The Picket (`EXT. PLANNED PARENTHOOD — NIGHT`, cutscene `clinic_picket`)

**[ACTION]**  
The clinic steps are blocked. **Eight protestors** in winter coats around a folding table with a thermos and a stack of pamphlets. Their signs are the old hand-painted ones, but several have been crossed out and rewritten. There are rifles leaning against the table. Their **leader**, a heavy man in a windbreaker holding a dog-eared paperback, steps out to meet them.

**PETER** *(worried)*  
> Oh no. These guys are out here every morning. I always say hi to them.

**PROTEST LEADER** *(no portrait)*  
> We're sick of this shit. We've been out here peacefully protesting for years. Praying. Handing out pamphlets. Saying good morning to you. Nothing has changed.

**PROTEST LEADER**  
> So we recently picked up some revolutionary philosophy. Turns out peaceful was the problem. We're gonna get a lot more militant in our approach.

**PROTEST LEADER**  
> None of you fucking demons will ever get an abortion again.

**[ACTION]**  
The protestors pick up the rifles. Cutscene ends.

---

### Beat 9: The Picket Line (`EXT. PLANNED PARENTHOOD`, encounter `clinic_picket`)

**[GAMEPLAY]** *Clear the clinic steps.*

- **Group `protestors`:** eight fighters, high health (below Vivian's friends). The leader has a `rifle`, a couple carry `shotgun`, the rest `pistol`. The folding table and the parked cars on the street are cover.
- **Allies:** Peter and Carl again, same fail rules as Beat 5 (player respawns at the clinic corner; an ally death restarts the fight).
- Signs dropped on death are decals that stay on the street until the mission ends.

When the last protestor is down, the clinic door unlocks (it is locked while `clinic_picket` is active).

---

### Beat 10: The Back Room (`INT. CLINIC`, cutscene `clinic_back_room` → spot → cutscene `morrie_reborn`)

**[ACTION]**  
Peter goes behind reception and unlocks a door marked **STAFF ONLY** that has always been there and never opened. Inside: a tall steel **cloning pod**, a monitor, a coffee mug with a cartoon sperm on it.

**PETER** *(neutral)*  
> Okay. Vial goes in the slot. The machine does everything else. Don't touch the dial, it's set to adult.

**[GAMEPLAY]**  
Spot `clinic_clone_pod` (requires and takes `dna_vial_morrie`) starts `morrie_reborn`.

**[ACTION]**  
The pod hums. The room lights dip. Steam. The lid unseals and **Morrie** steps out, in a full, clean hotdog suit.

**CARL** *(worried)*  
> Bro. It cloned the costume.

**PETER** *(neutral)*  
> We swabbed the suit. Honestly that tracks.

**MORRIE** *(happy)*  
> Yooo. What's good. Why is my neck cold? Did we go to Como?

**PETER** *(worried)*  
> Dude. Vivian shot you. In the head. With a shotgun. You were dead on the floor for like an hour.

**MORRIE** *(neutral)*  
> Wait. Did she say anything?

**CARL** *(neutral)*  
> She said dot dot dot bro.

**MORRIE** *(happy)*  
> Bro. She's so into me.

**[ACTION]**  
Fade out.

**[GAMEPLAY HANDOFF]**  
*Flags `instagram_notes_done`, `morrie_cloned` set. Morrie's corpse is removed from Como Tap and `roommate_morrie` goes back on his normal schedule. Cash reward from Morrie ("next round's on me"), amount to match Leg Day. Optional follow-up: a new Morrie hub line about Vivian once `morrie_cloned` is set.*

---

### Fallbacks & Edge Cases

- **Mission start** needs Morrie, Peter and Carl alive. `onStart` resets `interior_flat_peter_morrie` NPCs so a replay works even if the player killed them earlier.
- **Before the bar:** if the player kills Morrie, Peter or Carl during Beats 1–3, the mission fails and goes back to *"Pregame at Morrie's."*
- **After Beat 4:** Morrie is scripted-dead and Peter/Carl deaths restart the current fight, so cutscenes from Beat 6 on never play with a missing speaker. Per the writing guide, every `say` for Peter and Carl still carries a `fallback*` line in case of edge cases (Peter's fallback: Carl; Carl's: Peter).
- **Skipping cutscenes:** `give_item` and every flag that gates the next objective are top-level steps, never inside a `dialogue` step.
- **Replay (`freePlay`):** `clear` covers `como_*`, `beat_como_*`, `spot_morrie_dna_swab`, `spot_clinic_clone_pod`, `encounter_como_tap_*`, `encounter_clinic_picket_*`, `clinic_picket_*`, `morrie_cloned`.

### New Content This Needs

| Kind | What |
| --- | --- |
| Dialogue | Morrie hub choice + `como_yes` node in `roommate_morrie.json` |
| Cutscenes | `como_pregame`, `como_darts`, `como_vivian`, `como_aftermath`, `clinic_picket`, `clinic_back_room`, `morrie_reborn` |
| Behaviour | Group lead-and-wait walk (stop when the player is >8 tiles behind, wait at a door) |
| Minigame | `como_darts`, new kind `darts` (drift, hold-to-steady, release) |
| Encounters | `como_tap` (two groups, the second delayed ~6 s, allies Peter + Carl), `clinic_picket` (allies Peter + Carl) |
| Sprites | Vivian; 7 alt-girl variants; 8 protestors (one leader); headless Morrie corpse in the hotdog suit; crossed-out sign decals |
| Props / map | `clone_pod` prop; STAFF ONLY back room behind reception in `interior_clinic` |
| Items | `dna_vial_empty`, `dna_vial_morrie` |

---

# PART II: MOSCOW SIDE MISSIONS (POST-DACHA — ALL ON FOOT)

*Unlocked once Chapter 6 completes (`dacha_owned` + `dolgov_paid`). Dolgov's Favors are given by `boss_dolgov` at Space 14; **The Red Book** is given by `host_rustam` at Casino Troika. **Zero playable driving** in any mission.*

---

## Moscow Side 1: `dolgov_the_space` — Dolgov's Favor 1: The Space

**Trigger:** Talk to `boss_dolgov` at Space 14 after `dacha_owned`.  
**Location:** `EXT. STATION SQUARE — DOLGOV'S LOT (BAY 15) — DAY`  
**Cast:** `boss_dolgov`, `dolgov_sanya`, `rival_slava` *(NEW)*, Slava's Two Warehouse Loaders, Player.

---

### Beat 1: Bay 15 (`EXT. DOLGOV'S LOT`)

`boss_dolgov` stands beside his Chaika staring across the asphalt at an old dented black Mercedes parked squarely across Bay 15, clipping the white paint of Bay 14.

**DOLGOV** *(worried)*  
> See that old Mercedes? Slava from the wholesale meat yard parked it there at seven this morning and walked off to drink coffee across the street.

**SANYA** *(neutral)*  
> He's still claiming your uncle Kolya shorted him on a cold-storage lease back in '04, Oleg Petrovich. Brought two loaders from his warehouse holding pipe wrenches.

**DOLGOV** *(neutral)*  
> My uncle's been dead twelve years, and I've held this row since 1989. If I send Vitya over there, Vitya breaks somebody's skull in front of the station cameras and my ex-wife's lawyer drags it into our settlement. Go over there, clear Slava and his two guys out of my bay, and make sure he moves his car. Good cash plus an armchair my cousin's getting rid of for your dacha.

### Beat 2: Confronting Slava (`EXT. BAY 15`)

Player walks up to the Mercedes. **`rival_slava`** leans against the trunk in a leather vest with two thick-necked warehouse loaders beside him.

**SLAVA** *(neutral)*  
> Don't touch the car. Oleg send you? Tell him I move when he pays what his uncle owed me in '04.

**SLAVA** *(worried)*  
> Look, I don't know who you are, kid, you're not even from Moscow. Walk away before my guys mess up your coat.

**[GAMEPLAY HANDOFF]**  
*On-foot fight (or intimidation after dropping his two loaders). Once his loaders go down, Slava backs off swearing:*

**SLAVA** *(worried)*  
> Alright, alright, stop! Christ, where did Oleg find you? Fine—I'm moving the car. Tell him we're still not even.

**[ACTION]**  
Slava gets in, backs out fast, and drives off down the avenue. Dolgov walks up holding his coat closed against the breeze.

**DOLGOV** *(happy)*  
> Twenty years that stubborn bastard's been whining about cold storage. Clean job, kid. Sanya, pay him and drop that armchair on his dacha porch.

---

## Moscow Side 2: `dolgov_quiet_delivery` — Dolgov's Favor 2: The Quiet Delivery

**Trigger:** Talk to `boss_dolgov` at Space 14.  
**Location:** `DOLGOV'S LOT → EXPRESS → TERMINUS (VALERA) → CENTRAL TERMINAL (ZHANNA & KOVALYOV)`  
**Cast:** `boss_dolgov`, `guard_valera`, `sergeant_kovalyov`, `cashier_zhanna`, Player.

---

### Beat 1: The Crate (`EXT. DOLGOV'S LOT`)

**DOLGOV** *(neutral)*  
> Need a heavy wooden crate brought up on the Express from a drop point behind the Rîbniţa Terminus fence straight to Sanya behind Central Terminal. My regular guy quit because your border guard down there started prying trunks open with a crowbar.

**DOLGOV** *(neutral)*  
> Don't ask what's inside—call it imported liquor. Just get it past Valera down south and Kovalyov up here without starting a scene.

### Beat 2: Past Valera (`EXT. TERMINUS`)

Player hauls the heavy crate toward the Express platform. **`guard_valera`** steps right in front of you tapping a crowbar against his leg.

**VALERA** *(worried)*  
> Hold on, man. What's in the box? You hauling sealed Moscow mob crates past my post now? Here's the thing, bro, border moved or not, nobody brings sealed crates past this gate without me checking inside.

**[RESOLUTION OPTIONS]**
1. **Distract / Smooth-talk (mention Nina's latest courtyard note or hand over a bottle of Gleb's plum brandy):**  
   **VALERA** *(happy)*: *"Wait, that old lady wrote another one about the town council? Hand that over... Alright, haul your damn crate on the train before I change my mind. And tell Kovalyov his mother called my booth by mistake yesterday asking why he won't wear a knee brace."*
2. **Bribe or fight past.**

### Beat 3: Arrival (`INT. CENTRAL TERMINAL`)

Player lugs the crate through the terminal hall. **`cashier_zhanna`** leans straight out of Window 1.

**ZHANNA** *(worried)*  
> Hey! No freight through the passenger hall! You're scratching the floor! Sergeant!

**`sergeant_kovalyov`** walks over slowly rubbing his bad knee.

**KOVALYOV** *(neutral)*  
> Citizen. That's an undeclared crate. Give me one good reason not to hold it and waste my afternoon on forms.

*(If you pass on Valera's message about his mother calling the Moldova booth — or hand over a coin / Auntie Roza's bread:)*

**KOVALYOV** *(worried)*  
> Wait... my mother called Valera's border booth in Moldova about my knees? How did she even get that number? Just drag the box out the side door before Zhanna gives me a headache. Tell Dolgov he owes me a bottle at New Year.

**[GAMEPLAY HANDOFF]**  
*Deliver crate to Sanya behind Central Terminal. Flag `dolgov_favor_delivery_done` set; high cash payout.*

---

## Moscow Side 3: `dolgov_friendly_reminder` — Dolgov's Favor 3: A Friendly Reminder

**Trigger:** Talk to `boss_dolgov` at Space 14.  
**Location:** `DOLGOV'S LOT → INT. AUNTIE ROZA'S BAKERY (NEW!) → DOLGOV'S LOT`  
**Cast:** `boss_dolgov`, `dolgov_sanya`, `moscow_baker_roza` *(NEW)*, Player.

---

### Beat 1: Three Months Behind (`EXT. DOLGOV'S LOT`)

**DOLGOV** *(neutral)*  
> Small collection job off the Boulevard. Roza's corner bakery. She's three months behind on street fees—two thousand total. I'm stuck dealing with wedding calls all afternoon, so go collect it and don't let her talk you out of the room.

**SANYA** *(neutral)*  
> *(quietly as Dolgov walks away)* Just take whatever she gives you and don't argue. Vitya went last month and stayed forty minutes eating soup.

### Beat 2: The Bakery (`INT. AUNTIE ROZA'S CORNER BAKERY`)

Warm smell of rye and melted cheese. **`moscow_baker_roza`**—small, flour up to her elbows—wipes her hands as the player brings up Dolgov's two thousand.

**ROZA** *(neutral)*  
> Oleg sent you in here for two thousand? Stand up straight when you talk, you're slouching.

**ROZA** *(neutral)*  
> I knew Oleg when he was eleven years old knocking on my door in a hand-me-down jacket because his mother ran out of flour. Protection from what? I feed Sergeant Kovalyov fresh cheese bread every Tuesday, nobody breaks my windows.

**[ACTION]**  
Player pushes for cash anyway. Roza ignores it completely, pulls a heavy brown paper bundle straight off the cooling rack, and shoves **six steaming loaves and cheese khachapuri** into the player's arms.

**ROZA** *(neutral)*  
> Tell Oleg I'm paying in bread. Dark rye and cheese pies. Tell him to eat before his stomach acts up again, and tell him to call his mother back instead of yelling on his phone in a parking lot. Take a warm roll for yourself, go on.

### Beat 3: Back at the Lot (`EXT. DOLGOV'S LOT`)

Player sets the steaming brown bundle of bread down on the hood of the black Chaika.

Sanya looks down at his clipboard hiding a grin. Dolgov stares at the warm paper package for three quiet seconds, then lets out a slow breath.

**DOLGOV** *(worried)*  
> She sent the cheese ones, didn't she. Did she mention my mother?

**[ACTION]**  
Player nods. Dolgov pulls a hot corner off a cheese pie, eats it quietly, and looks at Sanya.

**DOLGOV** *(neutral)*  
> Fine. Mark her paid through October. Pay the kid out of petty cash—and don't say anything about this to Vitya.

---

## Moscow Side 4: `dolgov_storage_unit` — Dolgov's Favor 4: Bay Nine *(Replaces Kirill / Zero Driving)*

**Trigger:** Talk to `boss_dolgov` at Space 14.  
**Location:** `EXT. DOLGOV'S LOT → MOSCOW RAIL-YARD STORAGE BAYS (NEW! — ON FOOT) → DOLGOV'S LOT`  
**Cast:** `boss_dolgov`, `dolgov_vitya`, `dolgov_sanya`, Two Rival Warehouse Watchmen, Player.

---

### Beat 1: Vitya's Wrist (`EXT. DOLGOV'S LOT`)

**DOLGOV** *(neutral)*  
> A guy who owes me money skipped town last night and left a locked cash box in a rented storage unit down behind the Moscow freight sidings. Vitya scouted the row this morning and wrote the bay number down. Walk down there on foot, cut the padlock, grab the metal ledger box before his partners clear the unit out, and bring it back here.

**VITYA** *(happy)*  
> Easy walk, bro. **Bay Six**. Big rusted padlock, two lazy night watchmen sitting by the oil drum. Wait—let me check my wrist. *(glances at smudged ink upside down)* Yeah. Definitely Six.

### Beat 2: Wrong Locker (`EXT. MOSCOW RAIL-YARD STORAGE BAYS`)

Player sneaks or fights past the outer watchman, cuts the padlock on **Bay Six**, rolls the metal shutter up—and finds **forty cardboard boxes of knockoff puffy winter coats and cheap tennis shoes**, zero cash box.

Before the player can shut it, two angry freight-yard guards rush around the corner shouting: *"Hey! That's the Armenian textile guy's unit! Who let you cut that lock?!"*

**[ACTION]**  
Player checks the row numbers painted above the shutters—spotting **Bay Nine** three doors down with a fresh bright brass padlock (`9` vs upside-down `6`!).

**[GAMEPLAY BEAT]**  
*Pure on-foot combat/stealth dash across the rail-yard storage aisle: fight or slip past the alerted yard guards, cut the real padlock on **Bay Nine**, grab `dolgov_metal_box` off the back shelf, and exit back onto Station Square.*

### Beat 3: Turning In the Box (`EXT. DOLGOV'S LOT`)

Player drops the heavy dented metal box by Dolgov's boots and mentions Vitya sent them into Bay Six first.

Dolgov glances slowly over at Vitya. Vitya looks down at his wrist, rotates his forearm 180 degrees, and winces.

**VITYA** *(worried)*  
> ...Oh. If I turn my arm this way, that's a Nine. My bad, boss.

**DOLGOV** *(neutral)*  
> Every time I give you one simple job, Vitya. Sanya—dock Vitya's week and add it to the kid's payout. Good work getting out of there in one piece.

---

## Moscow Side 5: `dolgov_the_courier` — Dolgov's Favor 5: The Courier

**Trigger:** Talk to `boss_dolgov` at Space 14 after completing at least two other Favors.  
**Location:** `POET'S SQUARE → RED SQUARE → DOLGOV'S LOT` *(On-foot sprint/combat gauntlet)*  
**Cast:** `boss_dolgov`, `dolgov_sanya`, Rival Crew Ambushers, Player.

---

### Beat 1: The Locked Case (`EXT. DOLGOV'S LOT`)

**DOLGOV** *(worried)*  
> Listen close. A crew from the north district heard I'm moving a locked aluminum case through Poet's Square tonight. They think it's bearer bonds or cash, so they've got guys watching the crossing toward Red Square.

**DOLGOV** *(neutral)*  
> Pick the case up from my contact at Poet's Square and get it straight back to Space 14 on foot. Don't let them get hands on it. Five thousand if it arrives intact.

**[GAMEPLAY BEAT]**  
*Action gauntlet on foot: pick up `dolgov_silver_case` at Poet's Square → fight through two rival ambushes across the Terrace and Red Square (Kovalyov ducks behind his GAI booth muttering *"I'm off shift in ten minutes"*) → deliver the battered case to Dolgov at Space 14.*

### Beat 2: Opening the Case (`EXT. DOLGOV'S LOT — NIGHT`)

Dolgov takes the scuffed case, dials the lock fast, and lifts the lid. Inside, set in red velvet, are **two platinum wedding rings and a small box of heirloom earrings**.

Dolgov checks the clasps carefully and exhales hard.

**DOLGOV** *(happy)*  
> Not even dented. Good.

**[ACTION]**  
Dolgov notices the player staring at the wedding rings after fighting through half of Red Square. He snaps the case shut defensively.

**DOLGOV** *(worried)*  
> What? You think I'm starting a shootout on Red Square over cash? My daughter's marrying a guy from Milan on Saturday, my ex-wife flew these rings in three days ago, and if I lost them Anya wouldn't let me walk her down the aisle.

**DOLGOV** *(neutral)*  
> Here, five grand, plus an extra thousand since you got it here in one piece. Come back anytime you want work, kid.

---

## Moscow Side 6: `the_red_book` — The Red Book *(Cross-City: Rustam ↔ Barbu)*

**Trigger:** Talk to `host_rustam` at Casino Troika (`interior_moscow_casino`) after `dacha_owned`.  
**Location:** `CASINO TROIKA (MOSCOW) → STATE BANK (KOSTYA) → BARBU'S OFFICE (RÎBNIŢA) → CASINO TROIKA`  
**Cast:** `host_rustam`, `casino_barbu`, `teller_kostya`, Player.

---

### Beat 1: 1994 (`INT. CASINO TROIKA`)

`host_rustam` sits by an empty blackjack table near his framed photo of the 1988 Seoul podium (thick black X drawn over the Bulgarian bronze medallist's face).

**RUSTAM** *(neutral)*  
> Sit, brother. Heard the blockade's lifted, so you're riding back to Rîbniţa again. I have a job for you. Pays real cash.

**RUSTAM** *(worried)*  
> Nineteen ninety-four. Zoya Barbu dealt cards right at this table. Best hands in Moscow. Then one night she's gone with eleven of my regulars and my **red leather debt book**.

**RUSTAM** *(neutral)*  
> I'm fifty-nine, my shoulders ache in the rain, I'm not riding a train to Moldova over thirty-year-old debts. Still, it's my book. Go tell Zoya I want my red book back—or take it off her desk if she acts cute. Bring it back so I can put it in my drawer and stop thinking about it.

### Beat 2: Optional Tip (`INT. STATE BANK — COUNTER 4`)

If the player asks **`teller_kostya`** before catching the Express south:

**KOSTYA** *(worried)*  
> Wait, you're going to press Madame Barbu? Please don't say my name. ...Actually, if you need leverage on her, she still routes half her monthly Moscow wires through an old 1994 Troika holding account number instead of her own casino license. Forget I told you that.

### Beat 3: The Office (`INT. BARBU'S OFFICE — RÎBNIŢA`)

`casino_barbu` listens, then points calmly down at the corner of her filing cabinet.

**BARBU** *(neutral)*  
> Rustam's still crying about a 1994 notebook? Look under the left leg of my cabinet.

**[ACTION]**  
A worn red leather book is wedged neatly under the short mahogany leg to stop it wobbling.

**BARBU** *(neutral)*  
> Half those names are dead or living in Cyprus. I didn't steal his regulars, I ran cleaner tables and didn't bore them all night about a Bulgarian weightlifter in Seoul. If Rustam wants his souvenir back, he can pay two thousand storage—or you can try reaching under my cabinet while I keep a pistol in this drawer.

*(If player drops Kostya's tip about her 1994 Troika wire routing number, Barbu stops cold:)*

**BARBU** *(worried)*  
> ...Who gave you that account number? That sweating junior clerk at State Bank? Fine. What are you doing here—working for Rustam, or cutting a deal for yourself?

### Beat 4: Three Endings (`INT. CASINO TROIKA — MOSCOW`)

1. **Bring Rustam the Red Book (via Kostya's leverage or safe-steal):**  
   Rustam runs his thick thumb over the faded cover, nods once, and locks it inside his desk.  
   **RUSTAM** *(happy)*: *"Thirty years. Good hands, brother. Tell Zoya she can keep her fingers. We're square. Here's your cash—and my tables here pay you full odds from now on."*
2. **Broker a Buyout (Barbu pays Rustam a flat settlement to close the old 1994 account):**  
   Rustam counts the crisp envelope and shakes his head.  
   **RUSTAM** *(happy)*: *"Still turns everything into a transaction. Alright, brother, take your broker cut. Fair deal."*
3. **Side with Barbu & Tell Rustam to Drop 1994:**  
   Barbu pays you to leave the book under her cabinet leg and tell Rustam the nineties are over. Rustam stares at his Seoul photo for a heavy beat, sighs, and pours two shots.  
   **RUSTAM** *(neutral)*: *"Cold woman. Always was. She paid you fair, no hard feelings, brother. Go play the tables."*
