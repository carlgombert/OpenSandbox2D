# Free Town: story, missions, cutscenes

*Draft v0.3. The town is Rîbniţa. How missions, beats and cutscenes run in the game: [missions.md](missions.md).*

## 1. Principles

- **Not a story game.** It is a sandbox with stories in it. Missions are offered, never forced. Cutscenes are events the world throws at you, not gates.
- **No ending.** The game never ends. Paying the debt and fixing the train are milestones, not finales.
- **Deadpan.** Locals treat absurd things as paperwork. The humor comes from sincerity.
- **Missions walk you around.** Each mission sends the player to a new place and a new person, so the early game doubles as a tour of the map.
- **Every cutscene has a fallback.** If a needed NPC is dead, absent, or the player skipped ahead, someone else delivers the beat (or a short text card does). Nothing hard-locks.
- **Grisha stays unresolved.** The game never says who he really was.

## 2. Premise

**Great-Uncle Grisha Valkov** died in Rîbniţa. You barely knew him: a few postcards, one birthday sock. A notary writes that you inherited **Apartment 14, Block 7**. You plan to sell it and leave within the week.

But Grisha owed the casino. Not money: he lost a bet that **the 6:40 train would arrive on time once in his lifetime.** He died, so he lost. The casino owner holds a legal claim on the flat. Nobody thinks this is strange.

You arrive on the 6:40, which breaks down in a field outside town on the morning you arrive (its governor valve cracks, as it does every spring). You walk the rest. From then on the train is not running at all, and getting it running is the early game.

### Running gags

- **Who was Grisha?** Everyone is certain and everyone disagrees. Conductor: retired magician. Bartender: chess grandmaster. Mechanic: "a spy, but a bad one." Baker: "a very good customer." None of them lies on purpose.
- **The spoon.** The notary's envelope contains a spoon that is "not in the will." NPCs recognize it differently: a family heirloom, evidence, a chess trophy, a stirring tool of some renown. It is never explained.
- **On time, in spirit.** The official definition of "on time" gets looser as the game goes on.

## 3. Missions and milestones

Missions are listed in a simple in-game journal. Most can be done in any order within their group.

### Intro group (days 1 to 3)

| Mission | Where | Who | What it introduces |
| --- | --- | --- | --- |
| **Prologue: The 6:40** *(cutscene, not a mission)* | Sets, then the Administration Building | Pavel | The breakdown, the walk in, the civic quarter |
| **The Reading** *(cutscene, not a mission)* | Administration Building | Notary Gruzin, Madame Barbu, Clerk Boris | First sight of the casino owner; gives the key, the spoon and ticket 640 |
| **Apartment 14** | Home, courtyard | Nina (or Lena) | Home, decorating, courtyard |
| **The Ledger** | Bar, Barbu's back office | Madame Barbu, Olga | The bar's gaming floor and office, the debt (opens "Pay the Debt") |
| **The 6:40** | Station | Pavel | Why the train stopped; leads into Fix the 6:40 |

The prologue and the reading are not missions: they always play, in order, at a new game. The three missions all start when the reading ends, and can be done in any order. The first one the player sees in the HUD tracker is Apartment 14.

### Early-game mission: **Fix the 6:40**

Pavel will not dispatch the train until three problems are fixed. Do them in any order. The train does not run yet, so **everything happens in the town center**; together the three steps tour most of it.

1. **The Governor Valve** (engine part). *Ivan, Notary Gruzin, Dusya. Furniture shop, Administration, Monument Square.*
   - Pavel says the valve cracked in the spring and the spare is "on order" (since 1981).
   - Ivan recognizes the part: "Same factory as the tractor on the square. Same mistake." **The Tractor That Waited** has the same governor valve. It waited for spare parts for seven years; now it can be one.
   - The monument is town property. Notary Gruzin drafts a **Deed of Temporary Donation**. The tractor has to sign it, so you ink one of its tires and press the deed against it.
   - Borrow Ivan's `wrench` (on the usual condition that it comes back) and unbolt the valve. Do it at night: by day Dusya watches the square from her kiosk, and by morning the whole courtyard knows.
   - The plinth's sign gets a new line afterwards: "Temporarily on loan to the railway."
2. **The Signal Lantern** (the line has no working signal). *Notary Gruzin, Lena, Nina. Lost Property, Lena's flat, Apartment 14.*
   - Grisha's envelope from The Reading holds a spoon and a **lost-property ticket, number 640**.
   - Lost Property in the depot is never staffed. Lena admits it is "technically my desk. Technically, I am never at it." She keeps the key in her flat and gives it to you after her shift (from 14:00) if you promise not to ring the bell.
   - Ticket 640 is on shelf six, under about three hundred umbrellas: a railway signal lantern, logged as "small red umbrella, glows."
   - It is dry. Nina keeps kerosene in the kitchen of Apartment 14 "for when the power goes, which is Tuesdays." She trades it for bread from Dusya's kiosk.
3. **The Stamp** (a timetable is not valid until stamped).
   Clerk Boris at the **Administration Building** has the stamp. He cannot find it, because he left it with Olga at the **bar** as collateral for a tea debt. Pay the tea debt (or win it back at a table), and the stamp is yours.

When all three are done, **First Departure** (cutscene, section 4) plays. Pavel dispatches the train.

**Reward and unlock:** the train works. Stations open one by one (section 6). Pavel starts selling tickets and complains about it.

### Milestone missions (any time after the intro)

| Mission | Trigger | Notes |
| --- | --- | --- |
| **Pay the Debt** | After The Ledger | Pay Madame Barbu in cash, win it back at the tables, or complete **On Time**. All three clear the debt. |
| **On Time** | After Fix the 6:40 | Make the 6:40 actually arrive at the terminus on time. You will need to clear the line, bribe or help three people, and stand on the platform with a stopwatch. Pavel and Madame Barbu both watch. Clears the debt in the most absurd way. |
| **The Wake** | Day 7, 19:00 (fixed) | See section 4. Not a mission you pass or fail. |
| **The Spoon Tour** | After the Wake | Optional chain. Ask five people about the spoon, collect five stories, and receive a small reward from each. |
| **Bread Run** | After Apartment 14 | Nina's repeatable errand. Her gossip grows with how much bread you bring. |
| **Pressworks Overtime** | After **Pressworks Rush** | Repeatable job. Ride the train to the Pressworks stop, work a shift, get paid. |
| **Terminus** | After the train runs | Ride to the last station. A quiet, strange visit (section 6). |

More can be added as the town grows. Each should send the player somewhere new.

## 3.5 Mission catalog (side missions)

Each entry lists giver, trigger, steps, flags, and reward. Flags follow the existing `snake_case` style. Existing flags and items are reused where they exist.

### The Wrench Loop
- **Giver:** Ivan. **Trigger:** `helped_sergei` is set (the player gave Sergei the wrench).
- **Premise:** Ivan lent the wrench "on the condition that it comes back." Sergei says it was a gift. Neither will let it go.
- **Steps:**
  1. Ivan asks for his wrench back.
  2. Sergei refuses and claims it was always his.
  3. Pavel mentions a wrench once ran over by a train. Check the **depot lost-property office**, where it was logged as a "small iron umbrella."
  4. Return it to Ivan. He says it is the wrong wrench because it is longer.
  5. Ivan decides he likes the new one. Sergei keeps the old one after all.
- **Flags:** `wrench_loop_active`, `wrench_loop_done`.
- **Reward:** coins, and Ivan stops saying "no free advice" once a day.
- **Introduces:** the depot.

### The Chair Count
- **Giver:** Ivan. **Trigger:** Day 2 (Wake week), must be done before the Wake.
- **Premise:** Ivan rents chairs for the Wake. The count must be exact.
- **Steps:** Collect twelve chairs from around town (bar, Barbu's office, Administration Building, station, clinic waiting room, courtyard). Each has a one-line story, such as "Grisha lost at chess in this one." Return them to the courtyard.
- **Twist:** The count is always one more than Ivan's list. At the Wake, the thirteenth chair is left empty. Nobody explains it.
- **Flags:** `chair_count_active`, `chair_count_done`, plus a collected-chairs counter.
- **Reward:** coins, a furniture discount from Ivan, and a visible empty chair at the Wake.
- **Introduces:** most key interiors, as a quick tour.

### Tea Debt
- **Giver:** Olga. **Trigger:** After The Ledger, or when the player asks about the stamp.
- **Premise:** Olga keeps a ledger in cups of tea, not money. Clerk Boris owes forty cups, and his stamp is her collateral. This mission is also step 3 of Fix the 6:40.
- **Steps (choose how to pay):**
  - **Pay cash:** one coin per cup.
  - **Play for tea:** Olga lets you bet cups at blackjack.
  - **Collect favors:** other locals owe Olga cups. Nina owes three, Sergei owes one and a kettle, Pavel owes none "on principle."
- **Flags:** `tea_debt_active`, `tea_debt_paid`.
- **Reward:** the stamp, and Olga's wary respect.

### Pressworks Rush
- **Giver:** Foreman Tamara. **Trigger:** After First Departure, once the Pressworks stop is open.
- **Premise:** The Pressworks has pressed 400 whistles for Mitya's lifeguard hut ("so it never happens again"). They must reach **River Halt** on the 6:40, within tolerance.
- **Steps:**
  1. Pick up the crate from Tamara at 6:25.
  2. The crate is heavy and slows movement while carried.
  3. Board the 6:40. It leaves at 6:41, which Tamara counts as one minute late and docks you for.
  4. Deliver the crate to Mitya at River Halt.
- **Flags:** `press_rush_active`, `press_rush_done`.
- **Reward:** coins (reduced for each late minute), and Tamara opens **Pressworks Overtime**.

### The Pigeon Mail
- **Giver:** Nina. **Trigger:** After the train runs.
- **Premise:** Nina's pigeons carry letters to her sister Galya in the next village. Three pigeons have not come back.
- **Steps:**
  1. Nina gives you a letter and asks you to find the pigeons.
  2. One is on the farm roof (Sergei has been feeding it scrap).
  3. One is on the river pier (Mitya has named it).
  4. One is at the cemetery (Gleb thinks it belongs there).
  5. All three followed the letters to the **Terminus**, where the guard has been reading them aloud to the barrier.
  6. Return with Galya's reply. It mentions Grisha and contradicts everything.
- **Flags:** `pigeon_mail_active`, `pigeon_mail_done`.
- **Reward:** a new Nina gossip tier, coins, and a gentle tour of the line.

### The House Rules
- **Giver:** Madame Barbu. **Trigger:** After The Ledger, once the player has gambled at least once.
- **Premise:** A player insists the roulette ball landed on a color that does not exist. Madame Barbu asks you, an outsider, to settle it.
- **Steps:**
  1. Interview three witnesses (Olga, a regular, a dealer).
  2. Ask Sergei to look at the wheel.
  3. Consult the house rulebook at the **Administration Building** (Clerk Boris wants a form).
  4. Rule: for the house, for the player, or **add the color**.
- **Optional outcome:** if you add the color, the roulette table gets a decorative blue pocket as a joke payout. Check with the casino math before this goes in.
- **Flags:** `house_rules_active`, `house_rules_done`, `house_rules_ruling`.
- **Reward:** chips, and Barbu's trust (used in the debt phase dialogue).

### The Sealed Envelope
- **Giver:** Joffery Hopstein. **Trigger:** After he makes his offer (`epstein_pitch`).
- **Premise:** This is the existing parcel job, expanded. Hopstein asks you to take a sealed envelope somewhere and not open it.
- **Steps:**
  1. Accept the job and receive `sealed_parcel`.
  2. Hopstein names the drop-off. Early on it is the depot lost-property office. After the train runs it is the **Terminus guard hut**.
  3. Leave it and return to Hopstein.
- **Outcomes:**
  - **Unopened** (`epstein_job_complete`): coin, and Hopstein offers another favor.
  - **Opened** (`epstein_job_failed`): inside is a single line, "Thank you for looking." He is politer and more distant afterward, and Olga mentions he has been "very courteous" to her lately.
- **Reward:** coins and future favors. The envelope's real purpose is never explained.

## 4. Cutscenes

Short, skippable, replayable from a journal. Each has a fallback.

1. **Prologue: The 6:40** (`content/cutscenes/prologue.json`). Plays at a new game, before you can move. Five shots, each with its own time of day so the light moves from dawn to morning:
   1. *The breakdown* (set `set_breakdown`, 6:36). Open steppe, sunflowers, a telegraph line. The 6:40 coasts in from the west, chugs twice, clunks, and its smoke dies. Pavel, over the speaker: "Attention, passengers. This is the 6:40. We have arrived. ...We have arrived here." You and Pavel climb down. Pavel: "Governor valve. It cracks every spring. This spring it waited for you." He points you east, knocks on the engine, and you start walking.
   2. *Along the line* (set `set_tracks`, 7:06). A fixed shot: you walk the shoulder beside the rails, past birches, a kilometre post and a fence with a section missing.
   3. *The road in* (set `set_road`, 7:36). The camera drifts north with you up a dirt road between sunflowers and corn, past a tractor in the furrows and a bus stop for a bus that is not coming. Banner: "RÎBNIŢA 2 / Administration straight on. Everything else also straight on."
   4. *The Administration* (town, 8:00). You come up the south path across the plaza to the door. Banner: "ADMINISTRATION / Notary: by appointment. Stamps: by queue. Forms: by form."
   5. *Inside.* The door, a fade, and you step into the hall. The reading follows without a break.
   *(Fallback: none needed. It plays once, at a new game. Esc skips to the hall.)*
2. **The Reading of the Will** (`the_reading.json`). Clerk Boris: "Take a number." You take number one; Boris calls it, then points you to the notary. Gruzin comes out of his office, reads the will in the hall, and finds there is no "rest". Madame Barbu, from the back bench: "There is a debt." You may ask Gruzin questions (a short branching dialogue: the debt, selling the flat, Grisha). He hands you the key, the spoon and ticket 640. Boris: "On the record." Barbu introduces herself, invites you to the bar "not urgently", and leaves. *(Fallback: if the notary is dead, Clerk Boris reads from a photocopy.)*
3. **Apartment 14** (`apartment_14.json`). Plays the first time you enter the flat. Babushka Nina is already at the table. "Your uncle said you'd be late. He said it in 1998." She introduces herself and leaves. *(Fallback, `apartment_14_lena.json`: if Nina is dead, Lena hears the key through the wall and comes in instead.)*
4. **The Ledger.** In her office at the back of the bar, Madame Barbu opens a leather book. The bet is in Grisha's handwriting, with the timetable stapled to the page. She makes a very reasonable offer. *(Fallback: Olga reads the ledger.)*
5. **First Departure.** After Fix the 6:40. The whole town is on the platform. The train starts, rolls, and stops, then leaves at 6:41. Pavel: "One minute is within the tolerance." Olga: "Of what?" Pavel: "Of the tolerance."
6. **The Wake.** See below.
7. **On Time.** Plays when the 6:40 arrives exactly on time. Nobody knows what to do. Pavel takes off his cap. Madame Barbu closes the book. Olga serves tea to everyone, and the bar stays open. Nothing ends.

### The Wake (set day)

- **Day 7, 19:00, in the courtyard.** Fixed. It plays whether or not the player has done other missions.
- **Locals mention it beforehand**, starting on day 2: Nina is cooking, Ivan is lending chairs (rented, not lent), Lena wants quiet before and after, Olga asks if you have prepared remarks.
- **The cutscene.** Everyone gives a short eulogy for a different Grisha. They contradict each other, then argue, then agree on one detail: he was always on time for things that did not matter.
- **The player gives a eulogy** and picks which Grisha to describe (magician, grandmaster, spy, plain man, or "I didn't know him"). The choice becomes **your Grisha**: later lines from Nina and a few others half-remember it as if it were true. Never confirmed, never denied.
- **If the player is absent**, it goes on without them. Nina saves a plate.
- **If a key NPC is dead**, their chair is empty and someone says "he would have said something about that."

## 5. Dialogue that changes over time

Every key character has a few dialogue **phases**, chosen by game state, so the town feels like it notices you.

| Phase | When | Tone |
| --- | --- | --- |
| **Stranger** | Days 1 to 6 | Polite, curious, slightly suspicious. They assume you are leaving. |
| **Wake week** | Day 2 up to the Wake | Everyone mentions the Wake, asks about your remarks, and hints at their own version of Grisha. |
| **Neighbor** | After the Wake | They talk about you as one of them. "Your uncle's flat" becomes "your flat." |
| **Train era** | After Fix the 6:40 | Pavel is smug, Lena is relieved, everyone mentions places you can now reach. |
| **Debt era** | While the debt is open / after it is cleared | Barbu and Olga talk about the bet differently. After it is cleared, they treat you like a regular. |

Rules:
- Phases stack: a line can depend on more than one (for example, post-Wake and train fixed).
- Older lines are not deleted; they become unlocked "ask again" topics.
- English only on screen. Legacy `ru` keys are ignored.

**Sample, Nina, by phase**

> *Stranger:* "You came without bread. Hm. Sit anyway."
> *Wake week:* "Prepare something nice about Grisha. Not too nice. He would be suspicious."
> *Neighbor:* "Your flat's lamp is on again. I am not watching. I am only noticing."
> *Train era:* "Pavel says the train works now. Pavel also says many things."

## 6. Places

### Existing maps and what they become

- **Town center**: hub. Courtyard, Block 7 (Apartment 14, and Lena's flat next door), furniture shop, the bar with its gaming floor and Barbu's office, station, park pond, garages. East of the old town is the **civic quarter**: Block 4 (shops on the ground floor), the Planned Parenthood clinic, Monument Square, the depot and lost property, and the Administration Building.
- **Farm**: Sergei, scrap, the tractor. Becomes a train stop: **Farm Halt**.
- **Pressworks (factory)**: Tamara, the press line, repeatable shifts. Train stop: **Pressworks**.
- **Beach (river)**: Mitya's lifeguard hut, the pier. Train stop: **River Halt**.

### New locations (suggestions)

| Location | What it is | Why it exists |
| --- | --- | --- |
| **Administration Building** | Stern Soviet block with stamps, forms, and one very full coat rack. Notary Gruzin and Clerk Boris. | Reading of the Will; the stamp. |
| **Barbu's office** (in the bar) | A panelled room behind the gaming floor: ebony desk, the ledger on a lectern, a safe dated 1997, a portrait of a horse. | The Ledger; debt; House Rules. |
| **Block 4** | Five-storey panel block like Block 7, with a **clothes shop** and a **barber** on the ground floor. Both are "opening soon." | Future shops (clothing, haircuts). Doors are drawn, not yet linked. |
| **Planned Parenthood** | Two-storey mint-green clinic beside the Administration Building. Reception, waiting room, exam room behind a screen. Free and confidential. | Fills out the civic quarter; a quiet, ordinary place in an absurd town. |
| **Lena's flat** | Apartment 15, Block 7, next door to yours. Tidy, a timetable on the wall, three alarm clocks. | Lena lives here (not in Apartment 14). |
| **Bread Kiosk** | Courtyard stall run by Dusya. Sells bread, feeds Nina's errands. | Bread Run; a daily reason to cross the courtyard. |
| **Station depot and lost property office** | East end of the line, in the civic quarter. Never staffed; Lena has the key. Contains Grisha's old luggage tag and about 4,000 umbrellas. | Fix the 6:40 flavor; spoon-tour stop. |
| **Monument Square** | Monument to an unnamed tractor, "The Tractor That Waited." | Center landmark; donates its governor valve in Fix the 6:40. |
| **Hillside Cemetery** | Grisha has three headstones, each from a different town. The caretaker, Gleb, tends all three. | Keeps Grisha unresolved; unlocked by the train. |
| **Terminus: the Old Customs Post** | End of the line. A guard hut that guards nothing, a barrier that rises on its own, one very patient guard. | Terminus mission; late-game curiosity. |

If the map gets bigger, the line could also reach one or two small neighboring villages with their own shops and characters.

### Train stations and unlock order

All locked until **First Departure**. After that, Pavel opens them as he completes inspections (each one is a short unlock beat).

1. **Town Center** (existing station).
2. **Pressworks**, then **Farm Halt**.
3. **River Halt**.
4. **Hillside Cemetery stop.**
5. **Terminus** (Old Customs Post).

## 7. Cast

### Existing key characters and their role in the story

| Id | Story role |
| --- | --- |
| `babushka_nina` | Already in the kitchen; hosts the Wake; Grisha's most loyal (and least reliable) witness. |
| `shopkeeper_ivan` | Furniture; supplies the wrench; rents chairs for the Wake. |
| `bartender_olga` | Holds the stamp as collateral; keeps the gaming-floor books straight; serves tea at every milestone. |
| `conductor_pavel` | Main quest-giver for Fix the 6:40 and On Time; unlocks stations. Refuses to dispatch until valve, lantern and stamp are in. |
| `neighbor_lena` | Station shift worker; first person you meet; sympathetic voice of reason. Lives next door (Apartment 15). Holds the Lost Property key. |
| `mechanic_sergei` | Gives scrap steel; believes Grisha was a bad spy. |
| `joffery_hopstein` | Lives at the east edge of town. Offers "favors," mainly the sealed-envelope delivery. Polite, vague, never explains. |

### New key characters (proposed)

| Name | Role | Voice |
| --- | --- | --- |
| **Madame Zoya Barbu** | Runs the bar's gaming floor from her back office; holds the bet. Polite, unhurried, always right about the odds. | Warm, precise, never raises her voice. Treats everything as a business proposition. |
| **Notary Anatoly Gruzin** | Reads the will; keeps losing his glasses. | Formal, apologetic, reads everything as if it were a warning label. |
| **Clerk Boris Tkach** | Administration; loses the stamp; refuses to stamp without a form. | Tired, procedural, quietly funny. |
| **Foreman Tamara** | Pressworks. Meets you after the train runs. | Blunt, practical, expects you to keep up. |
| **Mitya** | Lifeguard at the river beach; owns a very dignified whistle, currently missing. | Cheerful, earnest, mildly dramatic about water. |
| **Dusya** | Bread kiosk, courtyard. | Chatty, knows every rumor, sells the best bread in town. |
| **Gleb** | Cemetery caretaker. | Quiet. Believes all three headstones are correct. |

### Grisha: what each character says (all contradictory)

| Character | Grisha was... |
| --- | --- |
| Pavel | A retired magician who always arrived exactly on time at the wrong station. |
| Olga | A chess grandmaster who lost on purpose. |
| Sergei | A spy, but a bad one. |
| Dusya | A very good bread customer. |
| Nina | "Such a thin boy. Always eating other people's soup." |
| Madame Barbu | A fair opponent. |
| Gleb | "All three. It is simpler." |

## 8. Multiplayer (Stardew-style)

- The **host's world owns the story**. Missions, cutscene history, and relationship phases live in the host save.
- Other players are **co-heirs**: the will says "to my relatives, and whoever else turns up." They arrive on the same stalled train and each gets a bed in Apartment 14.
- A cutscene triggered by one player pauses the others (or lets them watch). Each cutscene plays **once per world**, not once per player.
- Shared missions count for everyone; personal items (wrench, valve, lantern) are per-player but can be handed off.
- Wake eulogies: each player picks their own Grisha. NPCs may mention more than one.

## 9. Open questions

1. Should the first mission group be mandatory-feeling (strong nudges from NPCs) or nearly invisible?
2. Is the stamp-and-tea-debt plot the right level of silly, or should "Fix the 6:40" be even more absurd?
3. Should Pavel keep a visible "tolerance" meter (how many minutes still counts as on time)?
4. How big should the world grow beyond the train line? Neighboring villages, or one larger town?
5. Should the story have seasonal events (a second wake, an annual "Train Day") later on?
6. The story says the train is not running until First Departure, but tickets work today (milestone 6). Should the ticket kiosk be locked behind `mission_fix_the_640_done`, or should early rides be a "replacement bus" gag?
