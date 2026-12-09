# Free Town: story, missions, cutscenes

*Draft v0.2. Writing only, no code. The town name is a placeholder.*

## 1. Principles

- **Not a story game.** It is a sandbox with stories in it. Missions are offered, never forced. Cutscenes are events the world throws at you, not gates.
- **No ending.** The game never ends. Paying the debt and fixing the train are milestones, not finales.
- **Deadpan.** Locals treat absurd things as paperwork. The humor comes from sincerity.
- **Missions walk you around.** Each mission sends the player to a new place and a new person, so the early game doubles as a tour of the map.
- **Every cutscene has a fallback.** If a needed NPC is dead, absent, or the player skipped ahead, someone else delivers the beat (or a short text card does). Nothing hard-locks.
- **Grisha stays unresolved.** The game never says who he really was.

## 2. Premise

**Great-Uncle Grisha Valkov** died in Nistrovka. You barely knew him: a few postcards, one birthday sock. A notary writes that you inherited **Apartment 14, Block 7**. You plan to sell it and leave within the week.

But Grisha owed the casino. Not money: he lost a bet that **the 6:40 train would arrive on time once in his lifetime.** He died, so he lost. The casino owner holds a legal claim on the flat. Nobody thinks this is strange.

The train, meanwhile, is not running at all.

### Running gags

- **Who was Grisha?** Everyone is certain and everyone disagrees. Conductor: retired magician. Bartender: chess grandmaster. Mechanic: "a spy, but a bad one." Baker: "a very good customer." None of them lies on purpose.
- **The spoon.** The notary's envelope contains a spoon that is "not in the will." NPCs recognize it differently: a family heirloom, evidence, a chess trophy, a stirring tool of some renown. It is never explained.
- **On time, in spirit.** The official definition of "on time" gets looser as the game goes on.

## 3. Missions and milestones

Missions are listed in a simple in-game journal. Most can be done in any order within their group.

### Intro group (days 1 to 3)

| Mission | Where | Who | What it introduces |
| --- | --- | --- | --- |
| **Arrival** | Station platform | Lena, Pavel | Station, the stalled train |
| **The Reading** | Administration Building *(new)* | Notary Gruzin, Madame Barbu | Administration Building, first sight of the casino owner |
| **Apartment 14** | Home, courtyard | Nina, Lena | Home, decorating, courtyard |
| **The Ledger** | Casino | Madame Barbu, Olga | Casino, the debt (opens "Pay the Debt") |

### Early-game mission: **Fix the 6:40**

Pavel will not dispatch the train until three problems are fixed. Do them in any order. Together they cover most of the map.

1. **The Governor Valve** (engine part).
   Sergei at the **farm** has the right tractor and no spare parts; he asks for a wrench (existing `wrench` item, from Ivan's shop). He gives you scrap steel. The **Pressworks** foreman, Tamara, presses the scrap into a valve, but only if you work one shift on the line.
2. **The Signal Lantern** (the line has no working signal).
   The old lantern hangs in the lifeguard hut at the **river beach**. Lifeguard Mitya will lend it if you retrieve his whistle, which a seagull-adjacent bird took to the pier.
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
- **Steps:** Collect twelve chairs from around town (bar, casino, Administration Building, station, farm, courtyard). Each has a one-line story, such as "Grisha lost at chess in this one." Return them to the courtyard.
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
- **Note:** The player has already been to the Pressworks on foot (for the valve). This mission is the first time they travel *from* it by train. The cargo goes the other direction.
- **Premise:** The Pressworks has pressed 400 whistles for Mitya's lifeguard hut. They must reach **River Halt** on the 6:40, within tolerance.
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

1. **The Stop.** The train halts 400 meters short of the station. The conductor announces: "Nistrovka. You have arrived." You walk the rest. *(Fallback: none needed, plays at new game.)*
2. **The Reading of the Will.** The notary reads it aloud in a nearly empty office while a woman in the back row (Madame Barbu) takes notes. You are handed an apartment key, an envelope, and a spoon. *(Fallback: if the notary is dead, Clerk Boris reads from a photocopy.)*
3. **Apartment 14.** The key works. Babushka Nina is already in the kitchen, eating. "Your uncle said you'd be late. He said it in 1998." *(Fallback: Lena finds you at the door instead.)*
4. **The Ledger.** At the casino, Madame Barbu opens a leather book. The bet is in Grisha's handwriting, with the timetable stapled to the page. She makes a very reasonable offer. *(Fallback: Olga reads the ledger.)*
5. **First Departure.** After Fix the 6:40. The whole town is on the platform. The train starts, rolls, and stops, then leaves at 6:41. Pavel: "One minute is within the tolerance." Olga: "Of what?" Pavel: "Of the tolerance."
6. **The Wake.** See below.
7. **On Time.** Plays when the 6:40 arrives exactly on time. Nobody knows what to do. Pavel takes off his cap. Madame Barbu closes the book. Olga serves tea to everyone, and the casino stays open. Nothing ends.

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

- **Town center**: hub. Courtyard, Block 7, furniture shop, bar/casino floor, station, new Administration Building.
- **Farm**: Sergei, scrap, the tractor. Becomes a train stop: **Farm Halt**.
- **Pressworks (factory)**: Tamara, the valve, repeatable shifts. Train stop: **Pressworks**.
- **Beach (river)**: lifeguard hut, lantern, pier. Train stop: **River Halt**.

### New locations (suggestions)

| Location | What it is | Why it exists |
| --- | --- | --- |
| **Administration Building** | Stern Soviet block with stamps, forms, and one very full coat rack. Notary Gruzin and Clerk Boris. | Reading of the Will; the stamp. |
| **Casino** (big, multi-room) | Already planned in the concept doc. Madame Barbu's office, ledger room, back room for high stakes. | The Ledger; debt; gambling. |
| **Bread Kiosk** | Courtyard stall run by Dusya. Sells bread, feeds Nina's errands. | Bread Run; a daily reason to cross the courtyard. |
| **Station depot and lost property office** | Behind the platform. Contains Grisha's old luggage tag and about 4,000 umbrellas. | Fix the 6:40 flavor; spoon-tour stop. |
| **Monument Square** | Monument to an unnamed tractor, "The Tractor That Waited." | Center landmark; gag; Wake backdrop for flavor. |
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
| `bartender_olga` | Holds the stamp as collateral; keeps the casino books straight; serves tea at every milestone. |
| `conductor_pavel` | Main quest-giver for Fix the 6:40 and On Time; unlocks stations. |
| `neighbor_lena` | Station shift worker; first person you meet; sympathetic voice of reason. |
| `mechanic_sergei` | Gives scrap steel; believes Grisha was a bad spy. |
| `joffery_hopstein` | Lives at the east edge of town. Offers "favors," mainly the sealed-envelope delivery. Polite, vague, never explains. |

### New key characters (proposed)

| Name | Role | Voice |
| --- | --- | --- |
| **Madame Zoya Barbu** | Casino owner; holds the bet. Polite, unhurried, always right about the odds. | Warm, precise, never raises her voice. Treats everything as a business proposition. |
| **Notary Anatoly Gruzin** | Reads the will; keeps losing his glasses. | Formal, apologetic, reads everything as if it were a warning label. |
| **Clerk Boris Tkach** | Administration; loses the stamp; refuses to stamp without a form. | Tired, procedural, quietly funny. |
| **Foreman Tamara** | Pressworks. | Blunt, practical, expects you to keep up. |
| **Mitya** | Lifeguard; owns the lantern and a very dignified whistle. | Cheerful, earnest, mildly dramatic about water. |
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
