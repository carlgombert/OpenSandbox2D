# Chapters 4–6 — Main Story Screenplays (v3 — Authentic Rewrite)

*Continues directly from the end of Chapter 3 (`the_cutoff_will` in [ch2-ch3.md](ch2-ch3.md)): Gruzin discovered Page 1 of Great-Uncle Grisha's will cuts off mid-sentence, Page 2 is archived in Moscow, Boris stamped your claim slip, and the Moscow Express is open at the Terminus.*

*Rewritten from the ground up to strip sitcom punchlines, rule-of-three comedy lists, and quippy banter. Humor comes from real, stubborn, slightly delusional people talking past each other. **Zero playable driving** (the heist ends with a long on-foot running gunfight from the State Bank across Moscow to a far-away getaway car, which then drives off in a cutscene).*

---

## Proposed New Characters & Locations (Chapters 4–6)

### New Characters

| ID | Name & Role | Daily Reality | Core Flaw / Blind Spot | Speech Mechanics | Web Cross-Links |
| --- | --- | --- | --- | --- | --- |
| `registry_clerk_inna` | **Inna Viktorovna**, Window 7 Estates Clerk | 58. Behind thick glass at the Moscow Registry all day; annoyed by provincial paperwork, bored out of her skull unless a file has actual gossip attached. | Treats small procedural errors like personal insults, then instantly gets nosy the second she recognizes a local name. | Flat, impatient sentences; mild scolding; plain periods. | Regularly shoos `rep_fyodor` away from Window 7; knows `boss_dolgov` from Station Square. |
| `boss_dolgov` | **Oleg Dolgov**, Station Square lot & kiosk boss | 54. Came up in the 90s; owns half the kiosks and parking bays around Station Square. Drives an old restored black Chaika, juggles contractor calls for his daughter Anya's wedding. | Petty about respect in front of his guys; wants to feel like a legitimate businessman, but still reacts like a street boss when someone tests him. | Blunt, unhurried, plain speech; short questions; switches straight from casual talk to hard threats without raising his voice much. | Remembers Grisha winning Space 14 off his uncle in '96; intimidates station platform guards; knows Auntie Roza from his childhood block. |
| `dolgov_vitya` | **Vitya**, Dolgov's younger guy | 29. Hangs around the lot and station eating sunflower seeds; eager to look tough in front of Dolgov and constantly talks out of turn. | Bad at reading the room; asks dumb questions right in front of people he's supposed to intimidate. | Casual, blunt, slightly loud; short fragments. | Gets shut down by `dolgov_sanya`; annoys `cashier_zhanna`. |
| `dolgov_sanya` | **Sanya**, Dolgov's practical guy | 33. Handles the lot schedules, calls, and payoffs while keeping Vitya from doing something stupid. | Treats crime like an annoying desk job nobody else takes seriously. | Quiet, tired, straight to the point. | Wrangles `dolgov_vitya`; deals with station guards. |
| `hotel_clerk_lyuda` | **Lyudmila ("Lyuda")**, Moscow Hotel desk clerk | 47. Runs the desk of a worn-out Soviet hotel; tired of the broken elevator, missing key tags, and people loitering in her lobby without paying. | Assumes every out-of-town guest is going to cause a headache. | Short, flat, procedural. | Constantly tells `heist_zhenya` to buy something or leave the lobby. |
| `heist_zhenya` | **Zhenya Kolesnikov**, Ex-armored-car dispatcher | 36. Fired from the State Bank's security contractor two years ago for skimming diesel money and getting into a shouting match with a manager. Hangs out in the hotel lounge trying to pull together one score to pay off debts and move to Sochi. | Talks himself up like he has everything figured out, then gets visibly stressed and irritable the second someone pushes back or a detail slips. | Conversational, slightly pushy, loses composure quickly when criticized; plain swearing when flustered. | Fired by `bank_manager_galina`'s branch; owes money to `surplus_petya`; knows `mechanic_tolik`. |
| `bank_manager_galina` | **Galina Petrovna**, State Bank Branch Manager *(already named in `teller_kostya.json`)* | 55. Runs the branch floor strictly; obsessed with Kostya's Patriot Deposit quota, lunch rules, and unreadable purple-ink memos. | Fixates on small rule infractions and grudges, misses big real problems right in front of her. | Sharp, schoolteacher tone; short rhetorical questions; zero swearing. | Terrorizes `teller_kostya`; remembers firing `heist_zhenya`; oversees `casino_barbu`'s monthly wires. |
| `surplus_petya` | **Pyotr Ilyich ("Petya")**, Basement surplus dealer | 61. Ex-quartermaster running a quiet "Fishing & Tackle" cellar off the Boulevard that actually moves surplus gear, drills, and weapons out back. Bad left ear. | Hates smooth talkers and anyone who owes him money; respects practical work and old army connections. | Blunt, loud, plain sentences; occasionally mishears a word and doesn't back down. | Holds a grudge against `heist_zhenya` over an unpaid generator; respects `guard_valera`. |
| `mechanic_tolik` | **Tolik**, Rail-siding lockup mechanic | 31. Works out of a dusty corrugated garage behind the Moscow rail sidings, fixing up cheap beaters and flipping plates while vaping constantly. | Genuinely thinks he's a car genius even when his cars barely start; defensive if you criticize his work. | Fast, casual, defensive when questioned, brushes off glaring mechanical flaws like they're minor quirks. | Cuts corners on `heist_zhenya`'s getaway car; owes money to a local liquor distributor. |
| `realtor_edik` | **Edik**, Outskirts real-estate broker | 42. Sells neglected Soviet dachas on the Moscow outskirts to cash buyers without asking questions. | Desperate to close before buyers notice the damp wood or before anyone asks where the cash came from. | Polite, fast, glosses right over structural defects, visibly relieved when someone pays cash. | Sells the player the Moscow Dacha. |

### New Locations

| Map ID | Name | Description | Used In |
| --- | --- | --- | --- |
| `interior_moscow_surplus` | **Petya's "Fishing & Tackle" Cellar** | Small concrete basement off the Boulevard. Dusty fishing rods out front; steel shelves with drills, vests, and ammo behind a curtain in back. | Ch. 5 Planning 3 (*The Gear*), optional Moscow gear shop. |
| `interior_moscow_garage` | **Tolik's Lockup** | Single-bay metal garage behind the Moscow rail sidings. Oil drums, loose license plates, and a faded grey 1991 Zhiguli with one blue door. | Ch. 5 Planning 4 (*The Getaway*). |
| `dacha` & `interior_dacha` | **The Dacha (Moscow Outskirts)** | Overgrown birch yard, wraparound porch, two-story timber house with a big decorating grid. Reached via the outskirts stop / boulevard exit. | Ch. 6 (*Buy the Dacha*, *The Housewarming*) + permanent second home. |

---

# CHAPTER 4: MOSCOW

## Scene 4.1: `terminus_departure` — Boarding the Express

**Trigger:** Player approaches the Moscow Express platform at `terminus` holding `moscow_registry_slip`.  
**Location:** `EXT. TERMINUS — OLD CUSTOMS POST & EXPRESS PLATFORM — DAY`  
**Cast:** `guard_valera`, `conductor_pavel`, `receptionist_peter`, `roommate_morrie`, Player.

---

**[VISUAL]**  
The green Moscow Express idles on the westbound siding. `guard_valera` leans outside his customs booth; `conductor_pavel` stands near the platform sign holding a neatly typed envelope.

The player walks toward the coach steps. Valera holds up a hand.

**VALERA** *(neutral)*  
> Hold on, man. You actually getting on the Express? To Moscow?

**[ACTION]**  
Player shows Boris's stamped `moscow_registry_slip`.

**VALERA** *(neutral)*  
> Look, I'm not stopping you, border moved twice anyway. Just telling you straight: Moscow ain't Rîbniţa. Everything costs five times as much, cops stop you just for having a Moldovan passport, and a ticket back home isn't fifteen lei. If you go up broke, you're stuck up there till you earn fare. You sure you're ready?

**[ACTION]**  
*(If player picks **"Not yet."**, scene exits cleanly. If player picks **"Board the Moscow Express."**, scene continues.)*

Pavel steps forward and holds out the typed envelope.

**PAVEL** *(neutral)*  
> Take this to Central Terminal, Window One. Give it directly to Cashier Zhanna. It is my Monday Express delay log. The postal service has lost the previous two hundred and twelve copies.

**VALERA** *(happy)*  
> She's throwing them away, Pavel. Hey—if you run into a militia guy named Kovalyov around Red Square, tell him Valera's still alive and he still owes me push-ups.

**[ACTION]**  
*SFX: Footsteps jogging over gravel.*  
**Peter** walks fast onto the platform in his red fez and Turkey jersey, slightly out of breath.

**PETER** *(happy)*  
> Yo, caught you. Lena told me at the ticket booth you're taking the Express to get the rest of Grisha's will.

**PETER** *(neutral)*  
> Look, no pressure, if it turns out to be like a broken watch or some old plates, whatever. But if he actually left you money in Moscow, remember who made Gruzin check the folder. Fifty bucks for yearly Hinge Premium, man. I'm dying on the free version.

**[ACTION]**  
A few seconds behind Peter, **`roommate_morrie`** strolls onto the platform in the **full hotdog costume**, carrying a lukewarm can of beer.

**MORRIE** *(happy)*  
> What's good, bro. Peter bolted out the flat yelling about Moscow so I walked down. Damn, this train is huge.

**[ACTION]**  
Valera stares dead at Morrie for two full seconds.

**VALERA** *(worried)*  
> ...Why the fuck are you dressed like a hotdog?

**MORRIE** *(happy)*  
> Oh, what's up man, I'm Morrie. Found it behind the market for twenty lei, super warm. Way better than a coat. Cool booth, by the way.

**PAVEL** *(neutral)*  
> That is not a hotdog. That is synthetic foam over cotton. It is flammable near locomotive steam. Stand back two meters.

**MORRIE** *(neutral)*  
> Fair enough, my bad dude. *(backs up a step, looks at the player)* Hey, if you're in Moscow anyway, check if any pharmacies up there sell BPC-157 over the counter, alright? My Telegram guy out of Chişinău's been ghosting me all week and my shoulder's clicking again. I'll pay you back when you get home.

**PETER** *(worried)*  
> Do not buy him Moscow peptides. Seriously, ignore him. Just check the will and don't get mugged, bro.

**VALERA** *(neutral)*  
> Look, I don't care what you're buying up there, just clear the steps before the conductor blows the horn. Train's leaving.

**[ACTION]**  
*SFX: Express horn.* The player boards the coach. Peter waves, Morrie raises his beer can, Pavel checks his watch. The Express pulls west.

**[GAMEPLAY HANDOFF]**  
*Item `pavel_complaint_letter` added (optional delivery). Express ride plays; player arrives at `moscow` (`platformX 78`). Mission **Page Two** begins: Find the Central Administrative Registry.*

---

## Scene 4.2: `moscow_arrival` — Central Terminal & Station Square

**Trigger:** Player walks into `interior_moscow_station` and talks to `cashier_zhanna` at Window 1, then exits onto Station Square (`moscow`).  
**Location:** `INT. CENTRAL TERMINAL → EXT. STATION SQUARE — DAY`  
**Cast:** `cashier_zhanna`, `sergeant_kovalyov`, Player.

---

**[VISUAL — INT. CENTRAL TERMINAL]**  
High echoing station hall, people walking fast past each other without making eye contact. `cashier_zhanna` sits behind Window 1 sorting pink slips.

The player steps up to Window 1. Zhanna keeps sorting for a second before looking up.

**ZHANNA** *(neutral)*  
> Tickets are window two. This is enquiries. Yes?

**[ACTION]**  
Player asks where the Central Administrative Registry is and slides Pavel's typed envelope under the slot.

Zhanna stares at the return address. Her mouth tightens. She pulls open her desk drawer—packed tight with identical typed envelopes—drops it straight on top, and shuts the drawer.

**ZHANNA** *(worried)*  
> Now he's sending people in person. Two hundred and thirteen letters about four-minute delays. I sell tickets. I am waiting on a transfer to the Ministry, I do not fix trains.

**ZHANNA** *(neutral)*  
> The Registry is out the front doors, east side of the square, big grey building. Don't give your bag to the guys standing by the taxis. Next.

**[CUT TO: EXT. STATION SQUARE — FOUNTAIN]**  
The player walks out the brass doors into loud traffic and wide concrete plazas. Five paces past the fountain, **`sergeant_kovalyov`** steps smoothly into their path.

**KOVALYOV** *(neutral)*  
> Citizen. Sergeant Kovalyov, city militia. Documents.

**[ACTION]**  
He flips through the Rîbniţa passport and rubs the bridge of his nose.

**KOVALYOV** *(neutral)*  
> Rîbniţa. Off the Express. Visitors staying over three days have to register at the district office. You don't have a stamp. I can write you a citation and you can spend tomorrow in a queue, or you give me a coin and we're done.

**[PLAYER CHOICE]**
- **"Valera at the Terminus said he's still alive and you owe him push-ups."** *(Valera branch)*
- **"I got off the train five minutes ago."** *(Standard Kovalyov response)*
- **"Here's a coin."** *(requires `coin`; sets `moscow_registered`)*

*(If Valera branch chosen:)*

**KOVALYOV** *(happy)*  
> Valera? Big moustache, always shouting? He's still out there at that border post? Jesus. Back in the army he used to wake us up at three in the morning for push-ups in the rain. Nobody even told him to do it.

**KOVALYOV** *(neutral)*  
> Lucky guy. Nobody checks on him out there. Alright, go on, I'll skip the fine today for Valera's sake. Stay away from the east parking lot by the way. Oleg Dolgov's guys hang around there and I don't want paperwork before lunch.

**[GAMEPLAY HANDOFF]**  
*Player explores Station Square and enters `interior_moscow_registry` east of the station to find Fyodor Tkach.*

---

## Scene 4.3: `the_rest_of_the_will` — Page Two

**Trigger:** Player speaks to `rep_fyodor` in the east corridor of `interior_moscow_registry` holding `moscow_registry_slip`.  
**Location:** `INT. CENTRAL ADMINISTRATIVE REGISTRY — EAST CORRIDOR → WINDOW 7`  
**Cast:** `rep_fyodor`, `registry_clerk_inna` *(NEW)*, Player.

---

**[VISUAL]**  
Quiet side corridor with a small wooden desk covered in neatly tied paper bundles. `rep_fyodor` looks up from his teacup, spots the Rîbniţa Administration header on the player's slip, and stands right up.

**FYODOR** *(happy)*  
> Someone from home. Wait—let me look at that header. That's Borya's stamp, isn't it? Look how dark the blue came out. My little brother wrote me at New Year saying they gave him his own counter. Is he doing alright? Don't tell me if anything's wrong, I worry too much.

**FYODOR** *(neutral)*  
> Page two of a will? Good thing you found me first. Window 7 handles wills, but if you go up cold they send you to Window 40, and 40 closes at noon. Come on. I helped Inna move a cabinet back in '09, she'll at least pull the folder.

**[ACTION]**  
Fyodor walks the player around the hall to the edge of **Window 7**, stepping past the line. Behind the glass, **`registry_clerk_inna`** doesn't look pleased.

**INNA** *(neutral)*  
> Fyodor, if this is about your mother's pension papers again, I told you Window 31 has the box. Stop standing by my glass.

**FYODOR** *(worried)*  
> Not mine, Inna Viktorovna. Estate claim from Rîbniţa. Valkov, 1996. Already stamped on our end.

**INNA** *(neutral)*  
> The stamp's crooked. Margin's way off. Wait—*Grigory Valkov?* Hold on.

**[ACTION]**  
Inna sets her pen down, stands up, and pulls a thin grey folder off the back rack. She opens it flat under the glass.

**INNA** *(neutral)*  
> Page two of two, June 1996. Here it is: *"...and the remainder of my Moscow property to my named heir, free and clear: **Parking Space Number 14, Station Square Municipal Lot, North Row.**"*

**[ACTION]**  
Fyodor leans closer to the plexiglass, squinting down at the sheet.

**FYODOR** *(worried)*  
> Wait. That's the whole page? Inna, turn it over. Is there a flat listed on the back? A car?

**INNA** *(neutral)*  
> Nothing on the back. Just the lot diagram and parcel number. Twelve square meters of asphalt next to the train station.

**[ACTION]**  
*SFX: Heavy Registry stamp.*  
Inna slides the deed under the glass, then leans a little closer to the speaking grate, suddenly interested.

**INNA** *(happy)*  
> Look, a deeded parking bay right by Central Terminal is worth real money. Way more than a concrete flat out where you're from. Only catch is getting the guy parked on it to move.

**FYODOR** *(worried)*  
> North Row, fourteen? Wait—Inna, isn't that Oleg Dolgov's spot?

**INNA** *(neutral)*  
> Parks his black Chaika right over the fourteen every day. Good luck. Next.

**[ACTION]**  
Fyodor walks back a few steps with the player, rubbing the back of his neck anxiously.

**FYODOR** *(worried)*  
> Oh, boy. Look, Dolgov owns half the kiosks around the square. Last winter his guys dumped a cab driver in the fountain just for bumping his mirror. Still... you came all the way up here, and the deed has the federal seal on it. Maybe his car isn't even there today? Go take a look, just don't get mouthy with him. And please don't tell Borya I sent you over there.

**[GAMEPLAY HANDOFF]**  
*Item `deed_space_14` added. Flag `page_two_claimed` set. Mission **Space 14** begins: Go to Dolgov's lot on the east side of Station Square (`moscow`, x 154–173).*

---

## Scene 4.4: `parking_space_14` — Upsetting Oleg Dolgov

**Trigger:** Player walks up to the black Chaika in Bay 14 (`moscow`, x 154–173) with `deed_space_14`.  
**Location:** `EXT. STATION SQUARE — DOLGOV'S LOT, BAY 14 — DAY`  
**Cast:** `boss_dolgov` *(NEW)*, `dolgov_vitya` *(NEW)*, `dolgov_sanya` *(NEW)*, Player.

---

**[VISUAL]**  
A clean black 1982 GAZ-14 Chaika sits centered over painted white numbers: **`14`**.

`boss_dolgov` stands by the front fender talking on a phone, wearing a dark zip jacket over a turtleneck. `dolgov_sanya` stands nearby holding a folder; `dolgov_vitya` leans against the fence eating sunflower seeds.

**DOLGOV** *(worried)*  
> *(into phone)* Anya, sixty thousand for flowers is stupid, I don't care what your mother's friend charges. Hold on, somebody's in the lot. I'll call you back.

**[ACTION]**  
Dolgov hangs up and looks over as the player walks straight up to the Chaika's hood.

**DOLGOV** *(neutral)*  
> Lot's private, kid. Bus stop's back past the fountain.

**[ACTION]**  
The player holds out the stamped Registry deed (`deed_space_14`) and points down at the painted `14`.

**VITYA** *(happy)*  
> Boss, what's he got, a train ticket? Hey, you lost or something?

**SANYA** *(neutral)*  
> Hold on, Vitya. That's a Central Registry stamp. Let me see it.

**[ACTION]**  
Sanya reads two lines, sighs quietly, and hands the paper to Dolgov.

Dolgov reads the name. His expression flattens immediately.

**DOLGOV** *(worried)*  
> *Valkov?* Grigory Valkov? You're kidding me.

**DOLGOV** *(neutral)*  
> Sanya, you remember my uncle Kolya's card game back in '96? The old guy from Moldova who took this bay off him on a pair of jacks and didn't even own a car? This is his nephew.

**[ACTION]**  
Dolgov steps closer, tapping the paper once with the back of his knuckles. Vitya shifts off the fence behind him.

**DOLGOV** *(worried)*  
> Wait a minute. Let me get this straight. Nobody touches this spot for twenty-eight years. I pay the city guy, I repave the lot, I keep drunks off the fence. Then you walk off the train from Moldova, shove a 1996 deed in front of my guys, and tell me to move my car?

**VITYA** *(happy)*  
> Want me to take the paper off him, boss?

**DOLGOV** *(neutral)*  
> Stay put, Vitya. Look, kid, I'm not going to beat you up in broad daylight over twelve meters of asphalt. But you walked in here wasting my time and trying to make me look stupid in my own lot. Plus you owe me twenty-eight years of paving and security on your little square of concrete.

**DOLGOV** *(neutral)*  
> Five thousand. Cash. Put five thousand on this hood, we're square, and you can go home. Until you pay it, you're not getting back on that Express train. Understand me?

**[ACTION]**  
Dolgov hands the deed back and nods at Sanya.

**DOLGOV** *(neutral)*  
> Sanya, take Vitya over to Central Terminal. Tell the platform lead our friend here stays in Moscow until he settles up.

**SANYA** *(neutral)*  
> On it, Oleg Petrovich. Let's go, Vitya.

**[ACTION]**  
Dolgov turns back to his car and redials his phone without looking at the player again.

**DOLGOV** *(worried)*  
> *(into phone)* Yeah, I'm back. Tell the caterer if there's no fish on the main table I'm not paying the rest...

**[GAMEPLAY HANDOFF]**  
*Flags `moscow_blockade` and `dolgov_debt_active` set (Express line closes). Mission **Stuck in Moscow** begins: Check Central Terminal to see if Dolgov actually locked down the platform.*

---

## Scene 4.5: `the_blockade` — Platform Closed

**Trigger:** Player enters `interior_moscow_station` while `moscow_blockade` is active and approaches the Express turnstile.  
**Location:** `INT. CENTRAL TERMINAL — EXPRESS PLATFORM GATE — DAY`  
**Cast:** `dolgov_vitya`, `dolgov_sanya`, `cashier_zhanna`, Player.

---

**[VISUAL]**  
`dolgov_vitya` and `dolgov_sanya` stand right across the iron turnstile to the Express platform. Vitya is spitting sunflower shells onto the floor. `cashier_zhanna` leans out of Window 1 glaring at them.

**ZHANNA** *(worried)*  
> Hey. Stop spitting shells on the marble. The floor guy already quit once this month.

**VITYA** *(happy)*  
> Relax, lady, somebody'll sweep it. Oh—hey, parking lot guy. Going somewhere?

**[ACTION]**  
Vitya steps squarely in front of the gate. Sanya pockets his phone.

**SANYA** *(neutral)*  
> No train for you. Oleg Petrovich already talked to the platform chief. Until five thousand hits his hand, the Express is closed.

**VITYA** *(neutral)*  
> Don't try climbing the back fence by the sidings either. I'm bored standing here anyway.

**ZHANNA** *(worried)*  
> Great, now you brought gangsters into my station. Get out of the hall before I call the militia—not that Kovalyov ever answers.

**SANYA** *(neutral)*  
> Don't just stand here staring at me. If you need money, go look at the **Job Board** outside by the fountain. And get a room at the **Hotel** across the street so militia doesn't lock you up for sleeping on a bench. Come find us when you have five grand.

**[GAMEPLAY HANDOFF]**  
*Objective updates: Earn enough cash for a hotel room on the **Station Square Job Board** (70, 19), then check into the **Moscow Hotel** (`interior_moscow_hotel`).*

---

# CHAPTER 5: THE HEIST

## Scene 5.1: `hotel_lobby_zhenya` — Room 304 & Zhenya's Offer

**Trigger:** Player pays for a room at the front desk of `interior_moscow_hotel`.  
**Location:** `INT. MOSCOW HOTEL — LOBBY — EVENING`  
**Cast:** `hotel_clerk_lyuda` *(NEW)*, `heist_zhenya` *(NEW)*, Player.

---

**[VISUAL]**  
Worn carpet, dim lobby lamps, key rack behind reception. Over at the lounge bar, **`heist_zhenya`** sits in a slightly shiny grey blazer nursing a small glass of cognac.

`hotel_clerk_lyuda` counts the player's bills and sets a brass key tag (`304`) on the counter.

**LYUDA** *(neutral)*  
> Room 304. Lift's broken since Tuesday, take the stairs. Hot water shuts off after eleven, checkout's at ten. Don't lose the key tag, I charge thirty for a new one.

**[ACTION]**  
Zhenya gets off his stool and walks over to the counter, smiling a little too easily.

**ZHENYA** *(happy)*  
> Evening, Lyuda. Nice to see paying guests in here for once.

**LYUDA** *(worried)*  
> You haven't paid for a room since April, Zhenya, and you've been sitting on that one drink since four o'clock. Leave the guest alone.

**ZHENYA** *(neutral)*  
> I'm ordering food in a minute, relax. Hey—grab your key and walk over to the bar with me for thirty seconds. Seriously, hear me out.

**[ACTION]**  
Zhenya leads the player two steps away from the desk and lowers his voice.

**ZHENYA** *(neutral)*  
> Zhenya Kolesnikov. You're the guy Dolgov locked in town over Space 14, right? Everybody around the fountain was talking about it by noon.

**ZHENYA** *(neutral)*  
> Five thousand, yeah? You've been hauling boxes off that Job Board all day for scraps. At that rate you're going to be living in Room 304 till winter.

**[ACTION]**  
Zhenya leans an elbow on the lounge counter.

**ZHENYA** *(neutral)*  
> Four blocks south on the Terrace is the **State Bank**. I ran their armored-car dispatch for six years until the branch manager caught me padding diesel slips and got me blacklisted across the city. Every Friday before the central truck picks up, that vault holds forty, fifty thousand in cash—half of it regional wires from places like where you're from.

**[PLAYER CHOICE]**
- **"Why tell a stranger from Moldova?"**
- **"I'm not getting shot over your old job."**

*(Either response continues:)*

**ZHENYA** *(worried)*  
> Because everybody I know in Moscow is either working for Dolgov or already on a militia list. You? Nobody here has your prints, nobody knows who you are, and you need five grand fast.

**ZHENYA** *(neutral)*  
> Fifty-fifty split. You pay Dolgov, get back on the train, maybe actually keep some real money. I clear my debts and get out of Moscow for good. Just walk down to the bank with me tomorrow and look at the layout. If you hate it, walk away.

**[GAMEPLAY HANDOFF]**  
*Hotel room unlocks (player can rest/save). Flag `met_zhenya` set. Mission **Planning 1: Casing the Bank** begins: Meet Zhenya at the **State Bank** on the Terrace (`moscow`, rows 88–104).*

---

## Scene 5.2: `heist_prep_casing` — Planning 1: Casing the Bank

**Trigger:** Player enters `interior_moscow_bank` with Zhenya during *Planning 1: Casing the Bank*.  
**Location:** `INT. MOSCOW STATE BANK — BANKING HALL — DAY`  
**Cast:** `heist_zhenya`, `bank_manager_galina` *(NEW)*, `teller_kostya`, Guards, Player.

---

**[VISUAL]**  
Wide marble banking floor. A guard stands by the vestibule metal detector; another watches the teller counters (1–8). On the west side of the teller wall is a heavy steel **STAFF ONLY** door.

Zhenya walks beside the player pretending to look at the exchange-rate board, keeping his voice low.

**ZHENYA** *(neutral)*  
> Don't stare at the cameras. West side of the counter—that steel door goes to the security office, where the day-gate switch is. Past that is the vault corridor and the loading bay out back.

**[ACTION]**  
The corner manager office opens. **`bank_manager_galina`** walks straight up to Counter 4 holding a purple-ink memo in **`teller_kostya`**'s face.

**GALINA** *(worried)*  
> Konstantin. Why am I looking at zero Patriot Deposits since Tuesday, and why do you have a phone propped against your stamp pad with a picture of a dog on it?

**KOSTYA** *(worried)*  
> It's not just a dog, Galina Petrovna—well, okay, the logo is a Shiba Inu, but it's a currency chart, and I'm on my lunch break.

**GALINA** *(worried)*  
> You eat lunch in the back room, not behind Counter Four. And button your collar.

**[ACTION]**  
Galina turns to head back to her office—and stops dead staring at Zhenya ten feet away holding a brochure upside down.

**GALINA** *(worried)*  
> Kolesnikov? What are you doing in my lobby? Security told you not to come back in here after the fuel receipts. Viktor!

**ZHENYA** *(worried)*  
> Shit—uh, Galina Petrovna, I'm just walking in with my cousin from Moldova. He wants to open a Patriot Deposit.

**GALINA** *(neutral)*  
> He can open it without you standing on my floor. Get outside before I have Viktor throw you out.

**[ACTION]**  
Zhenya backs out quickly toward the street door muttering under his breath. Galina shuts her office door hard.

Behind Counter 4, Kostya lets out a breath, looks at the player, and blinks.

**KOSTYA** *(happy)*  
> Hey, sorry about that. Wait—did he say Moldova? Are you from Rîbniţa? Do you know Boris Tkach? That's my cousin!

**[ACTION]**  
*(Player finishes checking the floor objectives—staff door, guards, back loading bay outside—and meets Zhenya across the street.)*

**[CUT TO: EXT. TERRACE — ACROSS FROM STATE BANK]**  
Zhenya is smoking behind a newsstand, irritated.

**ZHENYA** *(worried)*  
> God, I can't stand that woman. Six years I worked for them and she talks to me like I stole her purse.

**ZHENYA** *(neutral)*  
> Wait—what was that nervous teller at Counter Four saying to you after she went inside? He's your clerk's cousin from back home? Hold on—that's Kostya. He's the guy who checks Galina's vault-form triplicates because nobody else can read her handwriting.

**ZHENYA** *(happy)*  
> Forget trying to break that steel staff lock under four guards. If he's from your town, let's talk to him. He sits over in **Poet's Square** every evening after shift staring at his phone. Come on.

**[GAMEPLAY HANDOFF]**  
*Mission **Planning 1: Casing the Bank** completes. Mission **Planning 2: The Inside Person** begins: Approach `teller_kostya` at **Poet's Square** in the evening.*

---

## Scene 5.3: `heist_prep_inside` — Planning 2: The Inside Person

**Trigger:** Player approaches `teller_kostya` at Poet's Square (`moscow`, east Terrace) with Zhenya.  
**Location:** `EXT. POET'S SQUARE — BENCH — EVENING`  
**Cast:** `teller_kostya`, `heist_zhenya`, Player.

---

**[VISUAL]**  
Evening streetlights flicker on around the statue. `teller_kostya` sits hunched on a bench staring hard at a plunging red chart on his phone.

**KOSTYA** *(worried)*  
> Come on, bounce. Just go back to sixteen cents. Oh god, I put my May rent in at the top. I'm screwed.

**[ACTION]**  
Zhenya sits down next to him on the bench. Kostya flinches back.

**ZHENYA** *(neutral)*  
> Rough day on the dog chart, Konstantin? Look, your cousin's neighbor from Rîbniţa and I have an easy way for you to cover May rent in one evening.

**KOSTYA** *(worried)*  
> Wait—you're the guy Galina yelled at. Hold on, are you robbing the bank? No. Absolutely not. I'm a licensed junior teller. My cousin Borya got his own stamp back home, my cousin Fyodor's at the Registry, I'm supposed to be the one with a real bank job. If my mum finds out I even talked to you she'll lose her mind.

**ZHENYA** *(worried)*  
> Real bank job? You're sitting on a bench in the dark panicking over a cartoon dog because you can't pay rent, and Galina's already looking for an excuse to fire you.

**KOSTYA** *(worried)*  
> It's a temporary dip, okay? And we have real clients. **Madame Barbu** wires money through us every single month—have you ever seen her signature? I'm not stealing from somebody like that.

**[ACTION]**  
Player tells Kostya plainly that Madame Barbu runs a dive casino in Rîbniţa and bleeds locals dry—including half of Boris's bar friends—and that all Kostya has to do is prop the staff door and write down the day-gate code for a 10% cut.

Kostya pauses, staring down at his red phone screen.

**KOSTYA** *(neutral)*  
> Wait... she runs a casino? Not like an investment group? ...Honestly, she didn't even say thanks when I stayed late fixing her April wire. And Galina docked me half a day last week for eating a pickle sandwich behind the desk.

**ZHENYA** *(neutral)*  
> You don't touch a gun and you don't carry a bag. Friday at five, leave the west staff door propped with a wedge and give us Galina's day-gate code off the triplicate carbon. Ten percent off the top.

**KOSTYA** *(worried)*  
> Wait—okay, rules. Nobody shoots anywhere near Counter Four. Literally don't even aim in my direction. And you have to make it look like I didn't help—shove me down behind the counter or something. Gently. Not in the face, I have a dentist appointment Thursday. And if Borya ever asks, tell him I tried to stop you.

**ZHENYA** *(neutral)*  
> Fine. Gentle shove, ten percent. Bring me the code tomorrow and don't act weird around Galina before Friday.

**[ACTION]**  
Kostya hurries off toward the metro checking his phone again (*"Wait, it went up one percent—no, still down, okay yeah I'm doing it."*).

Zhenya sighs and rubs his neck.

**ZHENYA** *(neutral)*  
> Alright, we've got the staff door and the day-gate code. Problem is there's still four armed guards and a thick Soviet vault door inside. We need a real vault drill and decent ammo.

**ZHENYA** *(worried)*  
> Come down off the Boulevard with me. There's an old army quartermaster named Petya running a fishing cellar with real hardware in the back. Fair warning, he hates me, so let me open the door and then you talk.

**[GAMEPLAY HANDOFF]**  
*Flag `heist_inside_done` set. Mission **Planning 3: The Gear** begins: Follow Zhenya to **Petya's "Fishing & Tackle" Cellar** (`interior_moscow_surplus`).*

---

## Scene 5.4: `heist_prep_gear` — Planning 3: The Gear

**Trigger:** Player enters `interior_moscow_surplus` with Zhenya during *Planning 3: The Gear*.  
**Location:** `INT. PETYA'S CELLAR — MOSCOW BOULEVARD — DAY`  
**Cast:** `surplus_petya` *(NEW)*, `heist_zhenya`, Player.

---

**[VISUAL]**  
Low concrete ceiling, buzzing bulb. Dusty rods out front; behind a curtain in back, steel racks hold heavy drills, vests, and crates.

**`surplus_petya`** sits behind a metal desk wiping a wrench. He looks up, sees Zhenya, and reaches straight for a broom handle leaning against the wall.

**PETYA** *(worried)*  
> Get out, Kolesnikov. You still owe me three hundred from that generator in twenty-two.

**ZHENYA** *(worried)*  
> Petya, I told you, Vadim took that generator, I wasn't even driving the van. Look, I brought a real buyer. Cash.

**PETYA** *(neutral)*  
> What? A tire? I don't sell tires, go see Tolik.

**ZHENYA** *(worried)*  
> *Buyer.* Put your good ear over here. Kid, just talk to him before he swings that broom.

**[ACTION]**  
Petya turns his right ear toward the player, looking them over.

**PETYA** *(neutral)*  
> You're not from Moscow. Where you from? Rîbniţa? Wait—that crazy bastard **Valera** still standing at the old rail border down there?

**[ACTION]**  
Player confirms Valera is still guarding empty dirt and shouting at everyone. Petya sets the broom down and laughs once.

**PETYA** *(happy)*  
> Good guy, Valera. Used to buy Czech surplus boots off my depot by the crate. Alright, you're fine. Kolesnikov stays by the stairs.

**PETYA** *(neutral)*  
> You need a heavy cutting drill for an old vault tumbler, vests, and ammo. I've got one kit left. Normally two grand, **but** two local punks lifted a crate of my drill batteries off my delivery truck down on the river embankment an hour ago.

**PETYA** *(neutral)*  
> Go down to the embankment, take my batteries back off them, and you can have the vault kit free. Leave Kolesnikov up here.

**ZHENYA** *(worried)*  
> Whatever, I'll wait on the steps. Go grab his crate.

**[GAMEPLAY HANDOFF]**  
*On-foot combat/retrieval beat along the Moscow river embankment (`moscow`, rows 105–127): take out the two scavengers, recover `petya_battery_crate`, return to `interior_moscow_surplus`.*

---

### Scene 5.4B: `heist_prep_gear_done` — Hardware Collected

**Trigger:** Player hands `petya_battery_crate` to `surplus_petya`.  
**Location:** `INT. PETYA'S CELLAR`  
**Cast:** `surplus_petya`, `heist_zhenya`, Player.

---

**[VISUAL]**  
Petya checks the battery cells, nods once, and drags a heavy canvas duffel onto the desk—drill, masks, extra magazines.

**PETYA** *(neutral)*  
> Good. Keep the bit wet when you drill or it snaps inside the tumbler. And don't let Kolesnikov hold a gun.

**ZHENYA** *(neutral)*  
> *(lifting the heavy duffel)* Alright, we've got Kostya, we've got the drill, we've got gear. Last thing is the getaway car and our escape route out of the Terrace.

**ZHENYA** *(neutral)*  
> I already paid a deposit to a guy named Tolik behind the rail sidings. Supposed to have a clean black sedan ready for Friday. Let's go check it.

**[GAMEPLAY HANDOFF]**  
*Flag `heist_gear_done` set. Item `heist_drill_kit` acquired. Mission **Planning 4: The Getaway** begins: Meet Zhenya at **Tolik's Lockup** (`interior_moscow_garage`).*

---

## Scene 5.5: `heist_prep_getaway` — Planning 4: The Getaway *(On-Foot Prep — No Playable Driving)*

**Trigger:** Player enters `interior_moscow_garage` with Zhenya during *Planning 4: The Getaway*.  
**Location:** `INT. TOLIK'S LOCKUP — BEHIND THE RAIL SIDINGS — DAY`  
**Cast:** `mechanic_tolik` *(NEW)*, `heist_zhenya`, Player.

---

**[VISUAL]**  
Corrugated metal garage, spare plates leaning against oil drums. Sitting under a hanging bulb is a dented, primer-grey **1991 Zhiguli** with a mismatched blue passenger door and coat-hanger wire holding up the muffler.

**`mechanic_tolik`** steps out from behind the open hood blowing cherry vape smoke.

**TOLIK** *(happy)*  
> Zhenya. Right on time. Fresh plates in the trunk, oil changed, ready for Friday.

**[ACTION]**  
Zhenya stares at the Zhiguli for two quiet seconds.

**ZHENYA** *(worried)*  
> Tolik. What is that. I gave you four hundred for a black Audi.

**TOLIK** *(worried)*  
> Audi guy flaked last night, man, what do you want me to do? Plus think about it. You rob a bank in a black Audi, militia pulls over every black Audi on the ring road. Nobody chases a faded Zhiguli. You blend right in.

**ZHENYA** *(worried)*  
> It has a bright blue door. And the exhaust is tied on with wire.

**TOLIK** *(neutral)*  
> I pulled the back seats out so you can stack fifty kilos of cash in there. Listen, I'm driving for you anyway because Zhenya can't shift for shit—just hear the idle.

**[ACTION]**  
Tolik reaches in and turns the key.  
*SFX: Cough, metallic bang, shaky idle.*

**TOLIK** *(neutral)*  
> Cold start. Warms up in twenty seconds. Just gotta double-clutch going into third.

**TOLIK** *(worried)*  
> And listen—don't ask me to park behind the State Bank. Second that alarm trips, patrol cars block off the whole Terrace in sixty seconds. If I'm sitting behind the loading bay, we're boxed in before the roller door even opens.

**TOLIK** *(neutral)*  
> I'm parking way up north at the **west rail underpass**, past the six-lane Avenue. You run out the loading bay, cut across Red Square and the Avenue on foot, and get to the car. Only catch is the padlocked service gate behind the Terrace alley—two guys from a liquor distributor park their van right across it, and I owe their boss nine hundred so I can't show my face there.

**TOLIK** *(neutral)*  
> Go down there on foot, clear those guys out, and cut the alley gate chain before Friday so you've got a straight shot toward Red Square. Once you reach me at the underpass with the bags, I hit the gas and we're gone.

**ZHENYA** *(worried)*  
> Wait—we have to run all the way from the Terrace past Red Square to the rail underpass carrying duffel bags while cops shoot at us?

**TOLIK** *(neutral)*  
> Better than sitting in a dead-end alley waiting for handcuffs. Clear the gate before Friday.

**[GAMEPLAY HANDOFF]**  
*Pure on-foot prep (no driving): walk to the service alley behind the State Bank loading bay (`moscow`, rows 85–95), deal with the two liquor-distributor thugs, and cut the chained gate leading north toward Red Square so the escape corridor is open. Sets `heist_getaway_done` and unlocks **The State Bank Heist**.*

---

## Scene 5.6A: `heist_start` — The State Bank Heist (Breach)

**Trigger:** Player talks to Zhenya in the State Bank side alley after all 4 prep missions and confirms **"Let's hit the bank."**  
**Location:** `EXT. STATE BANK SIDE ALLEY → INT. STATE BANK BANKING HALL — LATE AFTERNOON (17:05)`  
**Cast:** `heist_zhenya`, `teller_kostya`, `bank_manager_galina`, Guards, Player.

---

**[VISUAL — EXT. SIDE ALLEY]**  
Empty side alley beside the State Bank—no car in sight. Zhenya checks his phone once, pockets it, and pulls a knit ski mask down over his face, hands visibly shaking.

**ZHENYA** *(worried)*  
> Tolik just texted—he's already idling up at the west rail underpass past the Avenue. In through the lobby, through Kostya's propped staff door, hit the security office, open the day gate, drill the vault, out the loading bay, and sprint north to the car. Keep moving.

**[CUT TO: INT. STATE BANK — BANKING HALL]**  
Player and Zhenya walk fast past the vestibule. Behind Counter 4, **`teller_kostya`** widens his eyes, points sharply down at the **west staff door** (propped an inch with a rubber wedge), and whispers way too loud:

**KOSTYA** *(worried)*  
> Door's open. Code is 4-8-1-2. Please remember the dentist thing.

**[ACTION]**  
The manager office opens. **`bank_manager_galina`** steps out holding brochures, stops cold, and stares straight at Zhenya's shiny grey blazer.

**GALINA** *(worried)*  
> Are you serious? Kolesnikov? You put a wool sock over your head and wore the exact same blazer you wore yesterday? **Guard! Hit the alarm!**

**ZHENYA** *(worried)*  
> Fuck! Move! Get through the staff door!

**[ACTION]**  
*SFX: BANK ALARM.*  
Guards pull pistols and duck behind pillars. Behind Counter 4, Kostya throws his hands up, trips backward over his rolling chair, and hits the carpet untouched.

**KOSTYA** *(worried)*  
> Don't shoot me! I'm just a junior teller! Keys are on the desk—ow, my elbow. *(glances up sideways at the player)* Tell Borya I didn't cry.

**[GAMEPLAY HANDOFF]**  
*On-foot combat across `interior_moscow_bank`: fight through vestibule/hall guards → west staff door → Security Office (clear guard, open Day Gate with switch/code `4-8-1-2`) → Secure Corridor (clear vault guard) → Round Vault Door.*

---

## Scene 5.6B: `heist_vault_breach` — The Vault & Militia Arrival

**Trigger:** Player finishes the vault safe/drill minigame at `vault_door_big`.  
**Location:** `INT. STATE BANK — VAULT & SECURE CORRIDOR`  
**Cast:** `heist_zhenya`, `sergeant_kovalyov` *(megaphone O.S.)*, Militia Reinforcements, Player.

---

**[VISUAL]**  
*SFX: Heavy steel bolts retract.*  
The round vault door swings open. Metal shelves stacked with banded cash—plus a thick red-wax-sealed canvas pouch tagged **`BARBU — RÎBNIŢA TRANSFER`**.

Zhenya rushes in stuffing bundles into both duffels, panic turning straight into breathless relief.

**ZHENYA** *(happy)*  
> It's all here. Grab that red pouch too, that's your casino lady's monthly wire. Shit, we actually did it.

**[ACTION]**  
*SFX: Sirens outside + crackling megaphone echoing down the corridor.*

**KOVALYOV (O.S. — MEGAPHONE)** *(worried)*  
> *Attention inside the State Bank. Sergeant Kovalyov, city militia. Put the guns down and come out the front doors. My knees are killing me, don't make me walk up these steps.*

**[ACTION]**  
*SFX: Front doors kicking open; boots rushing into the hall.*

**ZHENYA** *(worried)*  
> Militia's already in the front hall. We can't go back out the lobby—go east through the back office to the **loading bay roller door**, then run north across Red Square and the Avenue to Tolik's car! Don't stop!

**[GAMEPLAY HANDOFF — TWO-STAGE ON-FOOT ESCAPE]**  
1. *Fight out of `interior_moscow_bank`: push through the Back Office into the Loading Bay (rows 20–29 east) against incoming militia and hit the roller door switch to exit onto `moscow`.*
2. ***The Street Escape (`moscow`, on foot):** Sprint and fight all the way across Moscow from the **State Bank** (Terrace, rows 88–104) → through the unlocked alley gate → north across **Red Square** (rows 64–82) → across the **six-lane Avenue** (rows 36–43) → to Tolik's far-away getaway car waiting by the **west rail underpass** (near the rail sidings). City militia pursue from behind and set up firing lines along the square and avenue while Zhenya runs beside you clutching the cash bags.*

---

## Scene 5.6C: `heist_getaway` — Reaching the Car & The Drive-Off *(Pure Cutscene)*

**Trigger:** Player survives the on-foot street fight across Moscow and physically reaches Tolik's idling Zhiguli at the **west rail underpass**.  
**Location:** `EXT. WEST RAIL UNDERPASS → MOSCOW RING ROAD — EVENING`  
**Cast:** `mechanic_tolik`, `heist_zhenya`, `sergeant_kovalyov`, Player.

---

**[VISUAL]**  
Smoke drifts behind the concrete underpass pillars. The primer-grey Zhiguli sits idling noisily by the curb, exhaust rattling. Tolik sees the player and Zhenya sprinting down the ramp with police sirens closing in behind them and kicks open the blue passenger door from inside.

**TOLIK** *(worried)*  
> Get in, get in! Throw the bags in back—slam the blue door hard, the latch sticks!

**[ACTION]**  
Zhenya dives headfirst across the stripped rear floor with both duffels, gasping for air; the player leaps into the passenger seat and slams the blue door twice until it catches.

The Zhiguli lurches forward and fishtails under the concrete bridge just as **`sergeant_kovalyov`** and two winded patrolmen round the corner from the Avenue, pistols raised. For one clear second, the player's face is visible through the cracked glass as the car speeds past.

Kovalyov slows to a walk, bends over briefly with hands on his knees catching his breath, then clicks his shoulder radio.

**KOVALYOV** *(worried)*  
> Dispatch. Lost them at the west rail underpass. Grey Zhiguli with a blue door heading west toward the ring road. Pretty sure one of them's from Valera's town. No, I'm not running another block, put patrol cars on the exit ramp.

**[CUT TO: INT. SPEEDING ZHIGULI — CUTSCENE]**  
*SFX: Horrific third-gear grind.*  
Zhenya grabs the seatback as the car bucks sideways around a trolleybus.

**ZHENYA** *(worried)*  
> Third gear! Tolik!

**TOLIK** *(happy)*  
> *(yanking the shifter twice)* Double-clutch! See? Told you she pulls. No cops behind us.

**[ACTION]**  
Sirens fade behind them. Zhenya slumps back against the metal floor beside the cash bags, chest heaving from the sprint across Moscow, and lets out a ragged laugh.

**ZHENYA** *(happy)*  
> Christ... I thought my lungs were going to burst on Red Square. We actually made it.

**ZHENYA** *(neutral)*  
> Drop us behind the rail yard, Tolik. We split clean right now. Kostya's ten percent goes in a dead drop by Poet's Square, Tolik gets his cut, and your half is **twenty thousand**. Pay off Dolgov, lift the blockade, and get yourself a real place. I'm taking the night flight to Sochi before Galina gives my HR file to the militia.

**[GAMEPLAY HANDOFF]**  
*Flag `heist_done` set. Player receives **20,000**. Player returns to Moscow Hotel / Station Square. Chapter 6 begins: **Pay Dolgov** at Space 14.*

---

# CHAPTER 6: THE DACHA

## Scene 6.1: `paying_dolgov` — Settling With Dolgov

**Trigger:** Player approaches `boss_dolgov` at Space 14 (`moscow`, x 154–173) with `heist_done` set and at least 5,000 cash.  
**Location:** `EXT. STATION SQUARE — DOLGOV'S LOT, BAY 14 — DAY`  
**Cast:** `boss_dolgov`, `dolgov_vitya`, `dolgov_sanya`, Player.

---

**[VISUAL]**  
The black Chaika sits over Bay 14. Dolgov is looking over a printed wedding seating chart on the hood with Sanya while Vitya leans on the fence.

The player walks up and sets a bank-banded brick of **5,000** right on top of the seating chart.

Vitya leans in, squinting at the paper wrap.

**VITYA** *(worried)*  
> Wait—boss, isn't that a State Bank band? Didn't somebody hit the State Bank yester—

**SANYA** *(neutral)*  
> *(elbowing Vitya hard)* Shut up, Vitya. Go check the rear tire.

**[ACTION]**  
Dolgov picks up the stack, thumbs the bills once, and looks up at the player. His expression settles into blunt, slightly surprised respect.

**DOLGOV** *(neutral)*  
> Five thousand. Crisp bills.

**DOLGOV** *(happy)*  
> Honestly, I thought you'd try hopping a freight train in the dark by Thursday. Instead you walk back in here two days later and drop five grand on my hood.

**DOLGOV** *(neutral)*  
> Look, between us, I didn't care that much about the concrete. You just can't walk into a man's lot waving paperwork in front of his crew and expect nothing to happen. You paid what you owed, so we're even.

**[ACTION]**  
Dolgov hands the bills to Sanya.

**DOLGOV** *(neutral)*  
> Sanya, pull the guys off Central Terminal. Express is open both ways. And tell that angry cashier at Window One we're out of her hall.

**DOLGOV** *(neutral)*  
> Listen—you clearly handle yourself when things get loud. Once you figure out where you're staying besides that dump hotel, come back to the lot. I've got real jobs around town that pay well, and half my guys can't follow simple instructions.

**DOLGOV** *(neutral)*  
> Oh, and I'm still parking in fourteen. Go buy yourself a real place, kid.

**[GAMEPLAY HANDOFF]**  
*Player pays 5,000. Flag `moscow_blockade` clears (two-way Express restored). Flag `dolgov_paid` set. Mission **The Dacha** begins: Meet broker **Edik** at the Moscow outskirts Dacha (`dacha`).*

---

## Scene 6.2: `buying_the_dacha` — Outskirts Timber

**Trigger:** Player arrives at `dacha` and talks to `realtor_edik` with 10,000 cash.  
**Location:** `EXT. MOSCOW OUTSKIRTS — OVERGROWN DACHA YARD — AFTERNOON`  
**Cast:** `realtor_edik` *(NEW)*, Player.

---

**[VISUAL]**  
Tall white birches around a big, weathered two-story timber house with a wide porch and overgrown lawn. Three times the size of Apartment 14.

**`realtor_edik`** stands at the bottom of the porch steps in mud-splattered dress shoes, tucking a bottle of air freshener back into his coat pocket as the player comes through the gate.

**EDIK** *(happy)*  
> Hello! Eduard Abramovich—call me Edik. Nice quiet lot, right? Built in '74, real pine walls, big yard, twenty minutes from Station Square. Closest neighbor lives half a kilometer down the road.

**[ACTION]**  
Edik starts up the steps, then reaches back and taps the player's arm.

**EDIK** *(worried)*  
> Step over the third plank there, it's soft. Inside you've got a huge main room, kitchen, upstairs loft. Previous owner moved abroad in '08, his cousin just wants it off his hands. Ten thousand flat, cash only, no bank paperwork. How are we paying?

**[ACTION]**  
Player pulls out two crisp banded stacks—one still showing a faint purple State Bank band.

Edik's eyes flick to the band, then right back up to the player's face. He nods fast.

**EDIK** *(happy)*  
> Cash. Perfect. Look, I don't ask where clients get their money and I don't watch the news, saves everybody a headache.

**[ACTION]**  
Edik hands over a heavy ring of iron keys, pockets the stacks quickly, and starts backing down the gravel path toward the gate.

**EDIK** *(neutral)*  
> Deed's signed in blank, write whatever name you want. Water shutoff's behind the birch stump, shed roof leaks a little when it rains from the east. Enjoy the house!

**[ACTION]**  
Edik walks briskly out the gate and disappears down the road. Quiet settles over the birches.

**[GAMEPLAY HANDOFF]**  
*Player pays 10,000. Flag `dacha_owned` set. Full decorating unlocks for `interior_dacha` + yard. Mission **The Housewarming** triggers when the player starts the party on the porch (allowing time to furnish first if desired).*

---

## Scene 6.3: `the_housewarming` — Everybody Gets Off the Express

**Trigger:** Player triggers the Housewarming at the Dacha porch.  
**Location:** `EXT. THE DACHA — BIRCH YARD & PORCH — EVENING`  
**Cast:** Rîbniţa & Moscow Ensemble — `receptionist_peter`, `roommate_morrie`, `babushka_nina`, `conductor_pavel`, `cashier_zhanna`, `bartender_olga`, `mechanic_sergei`, `baker_dusya`, `casino_barbu`, `host_rustam`, `clerk_boris`, `rep_fyodor`, `teller_kostya`, `guard_valera`, `sergeant_kovalyov`, `neighbor_lena`, `caretaker_gleb`, `heist_zhenya` *(at the tree line)*, Player.  
*(Any NPC killed by the player earlier in sandbox play is omitted cleanly.)*

---

**[VISUAL]**  
String lights stretch from the porch to the birch trees. A folding table holds mismatched bottles, bread, plastic cups, and gifts. The afternoon Express basically emptied straight into your yard.

---

### Beat 1: The Porch — Peter, Morrie & Nina

`receptionist_peter` stands by the railing looking down at his phone with a beer in the other hand. `roommate_morrie` stands beside him in the **hotdog suit**, holding a lukewarm can and leaning over his shoulder. `babushka_nina` is inspecting a peeling spot on the porch railing nearby.

**PETER** *(happy)*  
> Dude, this house is actually crazy. Thanks for floating me that fifty bucks on the train, by the way—bought yearly Hinge Premium the second we got signal in Moscow.

**PETER** *(happy)*  
> Already matched with a girl up here too. Super cool, plays roller derby, drives a Subaru, got a buzzcut—wait. Hold on.

**[ACTION]**  
Peter stops and stares down at his phone. Morrie looks over his shoulder and immediately starts laughing.

**MORRIE** *(happy)*  
> No way! Look at the bottom of her bio! Bro, that says "looking for women." That's five in a row. You literally paid money for the same thing.

**PETER** *(neutral)*  
> ...Okay. Honestly, that is sooo funny. Whatever, I'm getting another beer.

**MORRIE** *(happy)*  
> *(spotting Nina)* Hey Grandma! Nice yard, right? Want a drink?

**NINA** *(worried)*  
> Take that stupid hotdog thing off before you come near the food. *(looks up at the player)* So. You've got a whole second house now. Big yard, birch trees. Must be nice. I'm not jealous, I just hope you actually sweep this one.

---

### Beat 2: The Folding Table — Pavel, Zhanna, Olga, Sergei & Rustam

By the drinks table, **`conductor_pavel`** walks straight up to **`cashier_zhanna`**, who is pouring wine and checking mud on her heels.

**PAVEL** *(neutral)*  
> Cashier Zhanna. Window One. I am Conductor Pavel.

**ZHANNA** *(worried)*  
> Wait... *Pavel?* From the Monday letters? You actually got on a train and came to Moscow?

**PAVEL** *(neutral)*  
> Yes. In letter two hundred and thirteen, paragraph three, I wrote that brake pressure was six point two bar. The gauge read six point four. I typed a corrected sheet.

**[ACTION]**  
Pavel holds out a crisp folded page. Zhanna stares at it for a beat, completely thrown, then takes it anyway.

**ZHANNA** *(worried)*  
> You came all the way up here over zero point two bar. ...Just stand back a little, please.

**[ACTION]**  
A few feet away, **`bartender_olga`**—already tipsy—leans happily against **`host_rustam`**'s arm while **`mechanic_sergei`** stands nearby glaring.

**OLGA** *(happy)*  
> Look at the shoulders on this one, baby. Fifteen years I washed tractor grease out of Sergei's pants and nobody told me guys came this size.

**SERGEI** *(worried)*  
> Big frame, sure, little heavy in the midsection though. You ever work your jaw or cut water weight? Gotta keep facial definition past fifty, man, I study this stuff.

**RUSTAM** *(neutral)*  
> *(looks down at Sergei's arms)* You're skinny, brother. Eat more meat. Olga, pour another.

**DUSYA** *(worried)*  
> *(pulling Sergei's arm)* Come on, hon, leave him alone. Come see the kitchen, Nina says the baseboards are crooked.

---

### Beat 3: The Birch Trees — Barbu & Rustam, The Tkach Family, Valera & Kovalyov, Lena

Near the trees, **`casino_barbu`** stands in her black coat holding a wrapped bottle. She catches **`host_rustam`**'s eye across the lawn.

**RUSTAM** *(neutral)*  
> Zoya. Thirty years. Good coat. Bought it with my red book?

**BARBU** *(neutral)*  
> Your regulars were bleeding you dry, Rustam. I just knew how to collect. Don't ruin the kid's porch, it's tacky.

**RUSTAM** *(happy)*  
> Still cold. I respect it. Next time you walk into Troika, though, we're still talking about those fingers.

**[ACTION]**  
Nearby, **`clerk_boris`** and **`rep_fyodor`** are standing close talking quietly, while **`teller_kostya`** hovers half behind a tree nervously watching Barbu.

**FYODOR** *(happy)*  
> Look at you, Borya. Real jacket and everything. Do they give you your own ink pad too?

**BORIS** *(worried)*  
> Yes, Fedyusha, they gave me a whole desk and everything—oh, look, they put fresh bread out by the porch, are you hungry? Let's get you some bread.

**KOSTYA** *(worried)*  
> *(leaning in to whisper to the player)* Hey, Madame Barbu is right over there. If she says anything about the State Bank, tell her I got tackled by four guys. Also Dogecoin went back up six percent, so I'm basically fine.

**[ACTION]**  
By the gate, **`guard_valera`** punches **`sergeant_kovalyov`** in the arm; Kovalyov winces.

**VALERA** *(happy)*  
> Still shaking down out-of-towners on Red Square? Look at your gut, man. Get down and give me twenty.

**KOVALYOV** *(worried)*  
> Shut up, Valera, my knees are shot and my mother called me four times on the ride over here. Just drink your brandy.

**LENA** *(happy)*  
> *(sitting on the porch edge next to the player with a plastic cup)* Look at this place. Kinda wild after where we started. Hey—I finally hit my savings goal for Lyon, by the way. Leaving next month. Thanks for fixing the train. And for keeping it quiet after ten.

**[ACTION]**  
Out by the birch tree line, **`heist_zhenya`** stands quietly in dark sunglasses holding a small travel bag. He catches the player's eye, lifts a paper cup once, and walks down the road toward the airport.

---

### Beat 4: The Gifts & The Toast — Picking Your Grisha

Everyone gathers loosely around the porch steps as dusk hits. Gifts stack up on the wooden table—every single one matching a different version of Great-Uncle Grisha:

- **PAVEL** places a neat **deck of playing cards** (every card is the seven of clubs):
  > *"Grisha Valkov. Retired magician. Twice arrived at the wrong station at 06:40 sharp. Poor navigation, good punctuality."*
- **OLGA** sets down a **chess clock** stopped at a winning position:
  > *"Magician my ass, Pavel. Grandmaster. Let me win every Thursday just so I'd keep playing with him."*
- **SERGEI** drops a **tiny silver camera with no film**:
  > *"Obviously intelligence, look at his old photos—never sat with his back to a door. Terrible spy though, everyone knew."*
- **DUSYA** sets a **laminated bread receipt** beside a basket of rolls:
  > *"Oh, stop it, all of you. Sweetest customer I had, hon. Two loaves every morning for forty years, never once ate a bite in front of me."*
- **GLEB**, leaning on the porch post with his plum brandy jug:
  > *"He was all three. Easier than arguing. Here, brought brandy."*
- **NINA** puts down an **enamel pot of soup**:
  > *"Bunch of idiots making things up. He was a thin boy who came down at seven and ate whatever I cooked. Eat before it gets cold."*
- **BARBU** leaves a **bottle of cognac** on the table corner:
  > *"A fair opponent. Paid his losses without whining. Rare in Rîbniţa."*

**[ACTION]**  
Everyone quiets down for a second, looking up at the player on the porch steps.

**[PLAYER CHOICE — THE TOAST]**  
*Pick your Grisha (awards matching keepsake for the Dacha; Grisha is **never** confirmed):*

1. **"To Great-Uncle Grisha — the best bad magician in Transnistria."** *(Deck of identical cards)*
2. **"To Great-Uncle Grisha — a grandmaster who didn't care about winning."** *(Stopped chess clock)*
3. **"To Great-Uncle Grisha — whichever spy agency forgot about him."** *(Tiny filmless camera)*
4. **"To Great-Uncle Grisha — just a plain old man who liked bread and soup."** *(Framed bread receipt)*
5. **"Honestly, I didn't know him at all. Thanks for the flat and the parking spot."** *(Empty picture frame)*

**[REACTION]**
- *(Choice 1 — Magician):* **PAVEL** *(happy)*: *"Correct. Thank you."* / **OLGA** *(worried)*: *"Oh, come on, Pavel doesn't even get jokes."*
- *(Choice 2 — Grandmaster):* **OLGA** *(happy)*: *"Ha! Told you, Sergei. Drink up, baby."* / **SERGEI** *(worried)*: *"Nobody plays chess, Olga, be real."*
- *(Choice 3 — Spy):* **SERGEI** *(happy)*: *"Called it."* / **VALERA** *(happy)*: *"Damn right, told me to my face every Sunday."* / **NINA** *(worried)*: *"Lord have mercy, listen to them..."*
- *(Choice 4 — Plain man):* **NINA** *(happy)*: *"Finally somebody with sense. Sit down and eat."* / **DUSYA** *(happy)*: *"Bless him, hon."*
- *(Choice 5 — Didn't know him):* **BARBU** *(happy)*: *"First honest thing said all evening."* / **PETER** *(happy)*: *"Best inheritance ever, honestly. Cheers."*

**[VISUAL]**  
Glasses clink. Right away everyone goes back to arguing and talking over each other as dusk settles over the birch trees.

**[GAMEPLAY HANDOFF]**  
*Flag `housewarming_done` set. Chapter 6 completes and full sandbox opens: two homes (Apartment 14 + Moscow Dacha), free two-way Express, Dolgov's Favors, and all Rîbniţa & Moscow side missions.*
