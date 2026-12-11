# Free Town: story, missions, cutscenes

*Draft v0.5. The town is Rîbniţa. How missions, beats and cutscenes run in the game: [missions.md](missions.md). Full scene-by-scene screenplays: [Chapters 2–3](screenplays/ch2-ch3.md), [Chapters 4–6](screenplays/ch4-ch6.md), [Side Missions](screenplays/side-missions.md).*

**Scope note:** The story is fully planned through the housewarming at the Moscow dacha (end of Chapter 6). That is a **planning cutoff, not an ending**. The story continues after it; what happens next is undecided (section 11). Until it is written, the game drops into an open sandbox after the housewarming so the build stays playable.

## 1. Principles

- **Causal chain ("but then" / "therefore", seldom "and then").** Story beats connect through complications (*but then*) or consequences (*therefore*), not disconnected errands (*and then*).
- **A story game with sandbox windows.** The main story is a spine of required chapters with **hard locks**. Between gates, the player is free: side missions, jobs, gambling, decorating. Story beats are required. Side missions are always offered, never forced.
- **Locks are in-world.** A lock is a person saying no, a barrier that stays down, a gang at the station. Never an invisible wall.
- **Early missions explore the map.** Many missions introduce a new place or person, but not every story mission has to.
- **Nothing traps the player.** Story items can be re-obtained, and there is always a way to earn money (section 3.3).
- **Grisha stays unresolved.** The game never says who he really was.

## 2. Premise

**Great-Uncle Grisha Valkov** died in Rîbniţa. You barely knew him: a few postcards, one birthday sock. A notary writes that you inherited **Apartment 14, Block 7**. You plan to sell it and leave.

The will leaves you Apartment 14 (and its debts) and mentions "the rest," which Notary Gruzin initially brushes off as nothing. Later, when you come back to claim it, he realizes the document actually cuts off mid-sentence and the rest is filed in Moscow. Meanwhile Grisha owed the casino. Not money: he lost a bet that **the 6:40 train would arrive on time once in his lifetime.** He died, so he lost. The casino owner holds a legal claim on the flat. Nobody thinks this is strange.

You arrive on the 6:40, which breaks down in a field outside town on the morning you arrive (its governor valve cracks, as it does every spring). You walk the rest. Until the train is fixed you cannot leave the town center.

### Running gag

- **Who was Grisha?** Everyone is certain and everyone disagrees. Conductor: retired magician. Bartender: chess grandmaster. Mechanic: "a spy, but a bad one." Baker: "a very good customer." None of them lies on purpose.

## 3. Story structure

### 3.1 Chapters and locks

| Ch. | Chapter | Gate (required to advance) | Open during | Locked until the gate clears |
| --- | --- | --- | --- | --- |
| 1 | **Arrival** | Fix the 6:40, then First Departure | Town center only | Everything outside town center; the ticket kiosk |
| 2 | **Money** | First canning shift; buy coal from Tamara and hand it to Pavel (finalizes the train; Hinge-date cutscene with Tamara & Peter) | Cannery | Other stops until coal is handed to Pavel |
| 3 | **The Aquarium & The Beach** | Meet Peter at the Aquarium and survive the fish-people waves; fish 3 fish with Peter at the Beach, sell them at the Aquarium, and go to Administration to read/claim the will | All local stops (town center, Cannery, Aquarium, Beach, Farm, Cemetery, Terminus) | Selling fish at the Aquarium (until Peter is saved); the Moscow Express |
| 4 | **Moscow** | Travel to Moscow to claim the rest of the will; read it; upset the boss | Rîbniţa sandbox before boarding; Moscow job board, hotel | **Return to Rîbniţa** (blockade) |
| 5 | **The Heist** | Buy a room; meet the contact; planning; the heist; the getaway | Moscow sandbox, planning missions in any order | The blockade stays until the boss is paid |
| 6 | **The Dacha** | Pay the boss; buy the dacha; housewarming | Both cities open | |
| 7+ | *Undecided* | | | |

### 3.2 Suggested gate flags

`mission_fix_the_640_done`, `first_departure_done`, `coal_bought`, `train_finalized`, `peter_aquarium_invited`, `aquarium_defense_done`, `aquarium_fish_buyer_open`, `beach_fishing_intro_done`, `beach_fish_caught_3`, `fish_sold_aquarium`, `will_moscow_discovered`, `rest_of_will_read`, `boss_upset`, `moscow_blockade`, `room_bought`, `heist_planning_count`, `heist_done`, `boss_paid`, `dacha_owned`, `housewarming_done`.

### 3.3 Softlock protection

- **Money floors.** Rîbniţa has the cannery and selling fish at the aquarium. Moscow has a job board (courier, porter, queue-holder for hire). A gate that needs money must always be reachable by working.
- **Key items cannot be lost.** The key, the lost-property ticket and the Moscow Registry referral/papers are undroppable or can be re-issued (Gruzin, Lena, the Registry).
- **Autosave at every gate.**
- **One-way warning.** Before boarding the Express the first time, the game warns that the player cannot come back until the heist is done. After that, there is no way home.

## 4. The chapters

### Chapter 1: Arrival (town center only)

Prologue and The Reading always play first. Then the sandbox window opens: Apartment 14, The Ledger, Bread Run, and the Pay the Debt chain, all inside the town center.

**Gate: Fix the 6:40.** Pavel will not dispatch the train until three problems are fixed, in any order. The train does not run yet, so **everything happens in the town center**; together the three steps tour most of it.

1. **The Governor Valve** (engine part). *Ivan, Notary Gruzin, Dusya. Furniture shop, Administration, Monument Square.*
   - Pavel says the valve cracked in the spring and the spare is "on order" (since 1981).
   - Ivan recognizes the part: "Same factory as the tractor on the square. Same mistake." **The Tractor That Waited** has the same governor valve. It waited for spare parts for seven years; now it can be one.
   - The monument is town property. Notary Gruzin drafts a **Deed of Temporary Donation**. The tractor has to sign it, so you ink one of its tires and press the deed against it.
   - Borrow Ivan's `wrench` (on the usual condition that it comes back) and unbolt the valve. Do it at night: by day Dusya watches the square from her kiosk, and by morning the whole courtyard knows.
   - The plinth's sign gets a new line afterwards: "Temporarily on loan to the railway."
2. **The Signal Lantern** (the line has no working signal). *Notary Gruzin, Lena, Nina. Lost Property, Lena's flat, Apartment 14.*
   - Grisha's envelope from The Reading holds a **lost-property ticket**.
   - Lost Property in the depot is never staffed. Lena admits it is "technically my desk. Technically, I am never at it." She keeps the key in her flat and gives it to you after her shift (from 14:00) if you promise not to ring the bell.
   - The ticket matches an item on shelf six, under about three hundred umbrellas: a railway signal lantern, logged as "small red umbrella, glows."
   - It is dry. Nina keeps kerosene in the kitchen of Apartment 14 "for when the power goes, which is Tuesdays." She trades it for bread from Dusya's kiosk.
3. **The Stamped Timetable** (a timetable is not valid until Clerk Boris stamps it). *Madame Barbu, Clerk Boris. Barbu's office, Administration Building.* **Proposal, replace freely.**
   - Pavel needs an official timetable. The only copy is the one Grisha stapled into the ledger in Barbu's office, and Barbu keeps the ledger locked in her safe.
   - She will not lend it. It is evidence in the bet.
   - After closing, the bar is busy but the back door is not. Sneak into the office, crack the safe in a small version of the safe minigame (an early taste of the heist), and take the timetable.
   - Take it to Clerk Boris, who stamps it without comment: "I did not see where it came from."
   - Barbu notices it is missing. This is not a fail state. She mentions it later, politely.

When all three are done, **First Departure** plays (section 6). The ticket kiosk opens.

**As built** (missions `30`–`34`, `content/story/spots.json`, `locks.json`):

- *The 6:40* now ends with Pavel's list ("I'm ready to work", flag `pavel_list`). That starts *Fix the 6:40* (three unordered steps) and its three sub-missions together. When all three are handed to Pavel, the `first_departure` beat plays at once. The cutscene cuts to the platform at 06:37 the next morning.
- **Valve:** Ivan's tip and wrench (`ivan_valve_tip`), then Gruzin's deed (`deed_drafted`; he gives his 1987 ink pad with it). The tractor spot signs it (`tractor_signed`). The valve spot only works from 22:00 to 06:00 and needs the wrench (`valve_taken`, cutscene `the_valve`). Then hand it to Pavel (`valve_fitted`). Return the wrench to Ivan for a line.
- **Lantern:** Lena promises the key (`lena_key_promised`). The coat-rack spot in her flat works outside her 05–14 shift. Lost Property's door (town center 123,15) stays shut without the key. Shelf six takes ticket 640 (`lantern_found`). Nina fills the lantern for a loaf of bread (`lantern_filled`). Pavel turns away a dry lantern (`lantern_fitted`).
- **Timetable:** Barbu refuses (`barbu_refused_timetable`). The safe spot works 20:00–24:00 while she works the floor (`took_timetable`, cutscene `the_safe`: the combination is the year painted on the door, 1997). Boris cannot stamp without his stamp. Olga gives it back after her rant (`got_stamp`). This folds the old "Boris's stamp" thread into this step. Boris stamps it (`timetable_stamped`: "I did not see where it came from."). Pavel copies it and tells you to **keep the original for customs at the Terminus** (Chapter 3). The item `timetable_stamped` stays in the bag.
- **Barbu notices:** after First Departure, the next visit to the bar while she is awake plays `barbu_notices`. It is polite, and it reminds you the 6:40 left at 6:41, so the bet stands.
- **Fallbacks:** each step has a way through if its person is dead: Ivan's crates, Gruzin's pre-stamped deeds, Lena's key always on the rack, Nina's can behind the stove, Barbu's safe at any hour, Olga's tip jar, Boris's desk. **Pavel has none:** the whole gate assumes he is alive. That still needs a design decision.
- First Departure ends with the train leaving and the player on the platform. The stop at the Cannery (Chapter 2's opening) is not built yet.

### Chapter 2: Money (the cannery)

First Departure rolls out at 6:41 ("within tolerance"), **but then** coughs to a stop at the **Cannery** (`pressworks`). The boiler is out of coal. Pavel: "The coal budget was in the valve."

- **Therefore:** The cannery sells coal. **Foreman Tamara** offers to sell you a load, **but** you have no money, **therefore** she puts you on a shift.
- **The first canning shift** is the intro to the sorting/canning minigame (`factory.json`): simple, impossible to fail, and it pays **exactly the price of the coal**, leaving the player broke again right after the purchase. Later shifts are harder, scored, and pay variable amounts (**Cannery Overtime**, section 5).
- **Cutscene — Coal & The Hinge Date:** You buy the coal from Tamara and hand it to Pavel to **finalize the train** (opening all local stops on the line).
  - **But then:** During the cutscene, **Peter** awkwardly walks up and says he arrived to pick up Tamara for their **Hinge date to the aquarium**.
  - **However:** Tamara comes out as **lesbian** and tells Peter she doesn't want to go on a date with him.
  - **Therefore:** Peter takes it in stride, says okay, and tells the player to go with him instead and **meet him at the Town Aquarium**.

### Chapter 3: The Aquarium & The Beach

*Replaces the old four-stop "The Line" gate chain. All local stops (Cannery, Beach, Farm, Hillside Cemetery, Terminus) are reachable once Pavel gets the coal at the end of Chapter 2.*

#### 1. Date Night at the Aquarium (Aquarium Defense)

- **Trigger:** Immediately after the Coal & Hinge Date cutscene. Main quest: **meet Peter at the Town Aquarium** (`interior_aquarium`).
- **Cutscene — Do Not Tap the Glass:** You meet Peter inside the aquarium and walk around the exhibits, **but then** Peter taps on the glass of the **fish people display** even though you're not supposed to.
- **Therefore:** Armed **fish people with guns** smash out of the tank and try to kill Peter (and the player).
- **Mission mechanics:**
  - **Wave combat:** Kill the fish people across escalating waves while defending Peter. A **wave progress bar** sits at the top of the screen under the header **`#PROTECTPETER`**.
  - **Targeting:** Fish people shoot at both Peter and the player.
  - **Fail / respawn rules:** Peter has a **large health pool**, **but** if Peter dies, the **entire mission restarts**. If the player dies, the player **respawns at the door to the aquarium** and rejoins the fight.
- **Resolution:** Once the waves are cleared and Peter is saved, **selling fish at the aquarium** unlocks, and the whole ordeal makes Peter want to go fishing — **therefore** he tells the player to **meet him at the Beach**.

#### 2. Fishing with Peter & The Cut-Off Will

- **Step 1 — Meet Peter at the Beach (`beach`):** Peter explains how the fishing minigame works (`fishing.json`).
- **Step 2 — Catch 3 fish:** The player fishes off the beach until they catch 3 fish.
- **Step 3 — Cutscene (Three Fish & Hinge Premium):** Right after the 3rd fish, a cutscene plays of the player and Peter standing by the water with their rods in.
  - Peter complains that Tamara is the **fourth girl he's been into who turned out to be lesbian**.
  - He pauses for a second, thinks it over, and concludes he needs to buy **Hinge Premium** (a yearly subscription).
  - **Therefore:** Because the player is broke after buying the coal, Peter explains they can **sell their fish at the aquarium** to raise the cash.
- **Step 4 — Sell the fish at the Aquarium:** Return to `interior_aquarium` and sell the 3 fish (fish-selling stays open afterward as a sandbox way to earn money).
- **Step 5 — Fifty Dollars Short:** **But then**, after selling the fish, they are still **\$50 short** of a yearly Hinge Premium subscription. **Therefore** Peter asks the player: *"Did you ever get the will from your great-uncle?"*
- **Step 6 — Read / Claim the Will at Administration (`interior_admin`):** **Therefore** the player goes to the Administration Building to ask to claim Grisha's will.
  - **But then**, when Notary Gruzin reads through the will in the Administration Building, he realizes the document **cuts off mid-sentence** — and the **rest of the will is filed at the Administration / Registry building in Moscow**.
- **Gate clear:** Finishing this scene sets `will_moscow_discovered` and unlocks the **Moscow Express** at the Terminus directly (with Gruzin's Registry referral/paperwork serving as the travel pass). **There is no Wake chapter.**

### Chapter 4: Moscow

Once Administration reveals the rest of the will is in Moscow, there is a Rîbniţa sandbox window (Neighbor phase). When the player is ready, they board the Express at the Terminus (with the one-way warning) to finally claim the rest of the will — hoping for real cash (and enough to cover the \$50 shortfall for Peter's Hinge Premium).

1. **Arrival.** Central Terminal. The Express platform is the only one the player can use.
2. **The Registry.** An enormous building with a counter in every wall. **Fyodor Tkach** (Clerk Boris's brother, in Moscow "for a stamp" since 1994) runs the **Rîbniţa Representation**, a desk in a hallway, and points you to the right window. **But then** the final page reads, in Grisha's hand: *"...and the rest to my heir: parking space 14."* That is the lousy will.
3. **Upsetting the boss.** **Therefore** you go check out space 14, **but then** it is occupied by a long black car belonging to **Mr. Dolgov** (placeholder name). You politely ask him to move, in front of his men. Nobody has ever asked before. The silence is long. **Therefore** Dolgov, very politely, says the player now owes him for the inconvenience, and names a sum.
4. **The blockade.** **Therefore** when you head back to the station, gangsters stand at every entrance: "The station is closed for you." This is a hard lock. **It lifts only when the boss is paid**, which means the heist.

**Sandbox window:** the Moscow job board, the hotel, the Representation desk. The player needs money for a hotel room, and the job board provides it.

### Chapter 5: The Heist

1. **The room.** Buy a room at the hotel. This is what makes the next beat happen.
2. **The lobby.** A friendly stranger (**Zhenya**, placeholder) overhears the player at the front desk and mentions "an opportunity": a big bank, a vault, and a crew that needs a person with a clean record and nothing to lose.
3. **Planning missions.** Complete **any three of four**, in any order:

| Mission | What it adds |
| --- | --- |
| **Casing the Bank** | Floor layout, guard schedule, and the queue, which is the real obstacle |
| **The Inside Person** | A bank clerk (cousin of Clerk Boris) who knows the vault forms |
| **The Gear** | Weapons, uniforms, tools |
| **The Getaway** | The route, and a car that is never quite as described |

4. **The Heist.** Loud only. One long mission:
   - **Fight through the bank.** Lots of armed guards to kill.
   - **The safe-opening minigame.** Once the alarm trips, the police are on their way, so the player works the safe against a clock.
   - **The vault.** Take the cash.
5. **The escape.** The player has to **leave the bank and reach the safe point, the getaway car, alive**, while the police try to kill them. They come in waves from the street, and the player fights or runs the whole way. Dying sends the player back to the last checkpoint. Reaching the car is the only way to end the mission.
6. **The drive-off.** Once the player reaches the car, a cutscene plays of them driving off. The heist is done and the money is theirs.

### Chapter 6: The Dacha

1. **Pay Dolgov.** He accepts politely. He says he had not known about the space either, and was not upset. The blockade lifts immediately and nobody mentions it again.
2. **Buy the dacha.** A bigger house on the Moscow outskirts: the player's second home, with a larger decorating project than Apartment 14.
3. **The housewarming.** NPCs from both cities arrive by train, each bringing a gift matching their version of Grisha. The player gives a short toast and picks **their Grisha** (magician, grandmaster, spy, plain man, or "I didn't know him"), and it is never confirmed:
   - magician: a deck of cards, all the same card
   - grandmaster: a chess clock stopped at a winning position
   - spy: a tiny camera with no film
   - plain man: a receipt for one loaf of bread
   - "I didn't know him": an empty picture frame
4. **Sandbox opens.** The player now has two homes, both cities, and Dolgov's favors (section 5.3). **The story pauses here.** What follows is undecided.

## 5. Side missions (sandbox)

### 5.1 Index

| Mission | Available | Who | Notes |
| --- | --- | --- | --- |
| **Apartment 14** | Ch. 1 | Nina | Home, decorating, courtyard |
| **The Ledger** | Ch. 1 | Madame Barbu, Olga | The bar's gaming floor and office, the debt (opens Pay the Debt) |
| **Bread Run** | After Apartment 14 | Nina, Dusya | Repeatable errand. Her gossip grows with how much bread you bring. |
| **Pay the Debt** | After The Ledger | Madame Barbu | Pay in cash, win it back at the tables, or complete On Time. All three clear the debt. |
| **Cannery Rush** | After the first shift | Tamara | See catalog |
| **Cannery Overtime** | After Cannery Rush | Tamara | Repeatable canning shifts |
| **On Time** | After the train is finalized | Pavel, Barbu | Make the 6:40 arrive at the terminus on time. Clear the line, bribe or help three people, and stand on the platform with a stopwatch. Clears the debt in the most absurd way. |
| **Who Was Grisha?** | After First Departure | Five NPCs | Ask five people about Grisha, collect five contradictory stories, and receive a small reward from each. |
| **Shelved Line side quests** | *Shelved* | Sergei, Mitya, Gleb, Valera | The four former "Line" missions (*Scrap Run*, *Water for the Boiler*, *Three Headstones*, *Customs Formalities*) are kept as optional side-quest ideas, shelved for now. |
| **Dolgov's Favors** | After the dacha | Dolgov | Section 5.3 |
| **Leg Day** | After meeting Carl | Carl | Carl's first side quest. The RecWell is packed, so you clear it out, then squat. Leads to Item Four. See catalog |
| **Item Four** | After Leg Day, or after agreeing to study with Carl | Carl, AXO | Carl's second side quest, at Walter Library. AXO has his study room and item four on their agenda is about him. You listen in through the vents from inside the rolling stacks. Item four turns out to be Hailey's library card. Leads to Item Six. See catalog |
| **Instagram Notes** | After meeting Carl | Morrie | Karaoke night at the Como Tap. Darts with Peter, then Morrie talks to Vivian and loses his head. Survive her friends, swab the suit, fight through the clinic picket, clone Morrie in the STAFF ONLY room. See catalog |

### 5.2 Catalog

Each entry lists giver, trigger, steps, flags, and reward. Flags follow the existing `snake_case` style. Existing flags and items are reused where they exist.

#### The Wrench Loop
- **Giver:** Ivan. **Trigger:** `helped_sergei` is set (the player gave Sergei the wrench). Needs Farm Halt open.
- **Premise:** Ivan lent the wrench "on the condition that it comes back." Sergei says it was a gift. Neither will let it go.
- **Steps:**
  1. Ivan asks for his wrench back.
  2. Sergei refuses and claims it was always his.
  3. Pavel mentions a wrench once ran over by a train. Check the **depot lost-property office**, where it was logged as a "small iron umbrella."
  4. Return it to Ivan. He says it is the wrong wrench because it is longer.
  5. Ivan decides he likes the new one. Sergei keeps the old one after all.
- **Flags:** `wrench_loop_active`, `wrench_loop_done`.
- **Reward:** coins, and Ivan stops saying "no free advice" once a day.

#### Cannery Rush
- **Giver:** Foreman Tamara. **Trigger:** After the first canning shift, once River Halt is open.
- **Premise:** The Cannery has stamped 400 tin whistles from offcuts for Mitya's lifeguard hut ("so it never happens again"). They must reach **River Halt** on the 6:40, within tolerance.
- **Steps:**
  1. Pick up the crate from Tamara at 6:25.
  2. The crate is heavy and slows movement while carried.
  3. Board the 6:40. It leaves at 6:41, which Tamara counts as one minute late and docks you for.
  4. Deliver the crate to Mitya at River Halt.
- **Flags:** `cannery_rush_active`, `cannery_rush_done` (renamed from `press_rush_*`).
- **Reward:** coins (reduced for each late minute), and Tamara opens **Cannery Overtime**.

#### The Pigeon Mail
- **Giver:** Nina. **Trigger:** After the Terminus opens.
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

#### The House Rules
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

#### The Sealed Envelope
- **Giver:** Joffery Hopstein. **Trigger:** After he makes his offer (`epstein_pitch`).
- **Premise:** This is the existing parcel job, expanded. Hopstein asks you to take a sealed envelope somewhere and not open it.
- **Steps:**
  1. Accept the job and receive `sealed_parcel`.
  2. Hopstein names the drop-off. Early on it is the depot lost-property office. After the Terminus opens it is the **Terminus guard hut**.
  3. Leave it and return to Hopstein.
- **Outcomes:**
  - **Unopened** (`epstein_job_complete`): coin, and Hopstein offers another favor.
  - **Opened** (`epstein_job_failed`): inside is a single line, "Thank you for looking." He is politer and more distant afterward, and Olga mentions he has been "very courteous" to her lately.
- **Reward:** coins and future favors. The envelope's real purpose is never explained.

#### Leg Day
- **Runs in story and free play** (every piece is marked `"freePlay": true`).
- **Giver:** Carl (`friend_carl`). **Trigger:** say yes to lifting in his dialogue ("Let's go. Walter after." or "Let's go. Just the lift."), which sets `carl_lift_started`. Mission file: `content/story/missions/70_leg_day.json`.
- **Premise:** Carl asks everyone if they want to lift. This time you say yes. It's leg day, and every machine at the RecWell (Town Center, south side) is taken.
- **Steps:**
  1. **To the rec** (`to_the_rec`, beat fires as soon as the dialogue closes): fade, banner, and you're standing in the RecWell lobby with Carl. He switches from chest and tris to leg day, then notices every rack, bench, the leg press and the treadmills are taken. Sets `rec_walk_seen`.
  2. **Every machine is taken:** encounter `recwell` starts with nine regulars standing calm at the machines (`calmUntil`). Carl follows you as an ally with his gun out and shoots at whoever you're fighting; your bullets pass through him, and the real Carl is hidden while it runs. The regulars keep their guns put away until the fight starts. Asking the guy in the middle squat rack (spot `recwell_ask_rack`) plays `recwell_all_taken`: he has "like six more sets bro", the next guy is curling in the squat rack, and Carl is not waiting. Sets `recwell_brawl`. Shooting first also starts the fight (`encounter_recwell_regulars_roused`).
  3. **Clear the rec:** kill everyone. Sets `encounter_recwell_done`. Carl stands by the middle rack to spot you.
  4. **Leg day** (spot `recwell_squat`, minigame `leg_day`, kind `squat`): eight reps, seen from the mirror with Carl spotting. Each rep the bar sinks and rises on its own; press at the bottom. A shallow press or no press is a strike; three strikes and you rack it and can try again. Reps get faster and the window narrower. Win sets `leg_day_done`.
  5. **Catch your breath** (`leg_day_after`): Carl is hyped about your depth, his quads are cooked, his OS shell still segfaults, and you're coming to Walter. Sets `leg_day_after_seen` and `carl_walter_next`. If Carl is dead by then, `leg_day_after_alone` plays a banner instead.
- **No police:** the mission has `"noPolice": ["interior_recwell"]`, so nothing that happens in the rec while Leg Day is active gets reported. Crimes elsewhere still count. If you shoot the real Carl afterwards he runs (panic `flee`); he doesn't fight back.
- **The regulars:** on a normal day six gym-goers (`bg_rec_*`) are working out at the machines. They clear out once the quest starts (the fight brings its own people) and come back the first time you walk in after it's done: `rec_reopens` sets `rec_reopened` once you leave the rec after Carl's talk.
- **Flags:** `carl_lift_started`, `rec_walk_seen`, `recwell_brawl`, `encounter_recwell_regulars_roused`, `encounter_recwell_done`, `leg_day_done`, `leg_day_after_seen`, `carl_walter_next`, `rec_reopened`.
- **Reward:** none yet. **Next:** Item Four (`carl_walter_next` opens "Let's hit Walter." in Carl's hub).

#### Item Four
- **Runs in story and free play** (mission, beats, spots, cutscenes and the casing job are all `"freePlay": true`).
- **Giver:** Carl (`friend_carl`). **Trigger:** "Let's hit Walter." in his hub, then "Let's go." It sets `carl_walter_started`. The hub choice shows once you've agreed to study with him (`carl_study_invite`, outside Leg Day) or after Leg Day (`leg_day_after_seen`); his post-Leg Day talk and "walter" replies also offer "Let's go now." Mission file: `content/story/missions/71_item_four.json`. Place: [walter.md](walter.md).
- **Premise:** Carl studies in Walter's Study Room 3 every night. Tonight the easel by the gates says Alpha Chi Omega has it for finals, every night, "Item four: see Sadie." Carl is sure item four is him: they're all friends with his ex, and his name keeps coming up in the group chat. He's half right.
- **The chapter:** Sadie (president, runs everything as an agenda), Brooke (treasurer, blunt, keeps receipts), Kenzie (on the door with the sign-in sheet, can't confront anyone), Bea (dating Carl's friend Danny; she leaked the group chat to him, so she was kicked out of item four as a conflict of interest), and Hailey, Carl's ex, who stopped coming in April.
- **Steps:**
  1. **To Walter** (`to_walter`): banner, the 1F rotunda. Carl walks through the security gate. The gate display reads WELCOME BACK, MOORE H. ITEMS OVERDUE: 3, and Rimma says "Good evening, Hailey." without looking up. Carl answers "Evening!". He sees the easel and spirals. He sends you to find Bea on the third floor while he hides in the Reading Room. Sets `walter_arrived`.
  2. **Find Bea** in the west fixed stacks (3F). She's nervous, overshares, and tells you how to listen: open an aisle of the rolling stacks with the handwheel, walk to the glass, and keep still at a vent while Sadie isn't looking. Look out for the grad student at the panel, who rolls the shelves after a buzzer and never looks down the aisle. Sets `bea_talked`.
  3. **Listen in** (casing job `walter_listening`, "LISTENING IN", counter "Overheard"): three vents, any order, each one a short overheard scene: "Item four... It's Carl." / "Every night. Third floor. Under her name. Since April." / "So we do it tonight... And she wants the Brita back." Sadie and Brooke watch through the glass and Kenzie watches the corridor. Meanwhile the grad student opens random aisles, and getting squeezed hurts and makes you yelp. Caught: `walter_caught`, Kenzie walks you down to the Reading Room. All three: `walter_listened`. Objectives `vent_west`, `vent_middle`, `vent_east` ("Listen at the vent between shelves 300 and 400", 500/600, 700/800) mark each unheard vent in turn.
  4. **Tell Carl** in the Reading Room. You relay it line by line and he spirals: under whose name, a callout post, the Brita. He goes up to Room 3 himself. Sets `carl_told`. He waits in the corridor.
  5. **Knock** (spot `walter_knock` at Room 3's door, then `walter_reveal`): item four is under the sticky note. **Carl has Hailey's library card.** He's signed into Room 3 as H. Moore every night since April. Three overdue copies of Cracking the Coding Interview have frozen her account at 340 lei, so she can't check out a book with four finals coming. A 2 a.m. camera still shows a navy crewneck with a little orange logo asleep in a carrel. Tonight's plan was to report the card stolen and get its user banned. Hailey arrives: she wants her card, her Brita, and (keep it) the crewneck Carl is wearing, which is hers. Carl: "Bro. It's a library card. Libraries are free." The card fell into Peter's couch in May. The Brita is in Peter's fridge; Morrie uses it "for his stuff". Sadie gives you the errand. Carl stays: "item five is the apology." Sets `walter_reveal_seen`, and Hailey now appears in Room 3.
  6. **The couch and the fridge** (Peter and Morrie's flat, spots `walter_couch` and `walter_fridge`, either order): `library_card_hailey` (plus 2 lei and a sock) and `brita_pitcher` (the filter is soaked in something blue).
  7. **Back to Hailey:** hand them over one at a time ("Here's your library card." / "Here's your Brita."). That sets `card_returned` and `brita_returned`, and `walter_after` plays. Carl apologizes off his napkin: the card, the Brita, the crewneck. Hailey: "Okay. Thank you." The fines are still his: 340, plus a filter. Rimma does payment plans. Carl asks for item six to be food: Chipotle, reached by train, which he found on the fourth-floor catalog. Sadie: "Item six is Chipotle. Members, guests, and Carl. Carl's paying." Hailey: "Extra guac." Sets `walter_after_seen`, `carl_chipotle_next` and `axo_chipotle_in`.
- **Fallbacks:** every killable speaker in the cutscenes has a fallback line. If one of the girls is dead, her overheard lines come from an unnamed "voice through the vent". If Carl dies after the gate, there is no one to tell: the knock is next, `walter_reveal_alone` tells it without him, and `walter_after_alone` closes it ("Item five is off the agenda."). If Bea is dead, the vents open anyway. If Hailey dies after the reveal, `walter_after_no_hailey` ends the mission. A dead sentry stops watching. If the grad student is dead, the shelves only move when you crank them.
- **Flags:** `carl_walter_started`, `walter_arrived`, `bea_talked`, `axo_vent_1`, `axo_vent_2`, `axo_vent_3`, `walter_listened`, `carl_told`, `walter_knocked`, `walter_reveal_seen`, `card_found`, `brita_found`, `card_returned`, `brita_returned`, `walter_after_seen`, `carl_chipotle_next`, `axo_chipotle_in`.
- **Items:** `library_card_hailey`, `brita_pitcher` (both handed back).
- **Reward:** the chapter likes you; Carl is on a payment plan (forty lei every Monday). **Next:** Chipotle, by train, with Carl and the chapter. The restaurant is out of chicken, so you hunt chickens at the farm and bring them back for the burrito bowls. See Item Six below and [chipotle.md](chipotle.md).

### Item Six: Chipotle

- **Start:** Carl, after Item Four: "Let's go to Chipotle." In free play: "There's a Chipotle stop on the local line." Sets `chipotle_started`.
- **Steps:** ride the local line to the Chipotle stop. Zoya at the register: no chicken, the supplier didn't come. Ride back to the farm, where Sergei's hens are loose in the yard (Sergei: sprint to scatter them, corner them on the fence, no guns). Catch three and bring them to the register. Carl's card is declined twice (Rimma took the forty), Hailey pays, everyone eats.
- **Flags:** `chipotle_started`, `chipotle_no_chicken`, `farm_hens_seen`, `chicken_delivered`, `chipotle_done`, `chipotle_left`.
- **Reward:** a burrito bowl; Zoya sells them afterwards for 16 lei.

#### Instagram Notes

- **Giver:** Morrie (`roommate_morrie`), hub choice "What are you doing tonight?" once you've met Carl. "I'm in." sets `como_night_invited`. Mission file: `content/story/missions/71_instagram_notes.json`. Screenplay: `docs/screenplays/side-missions.md` (Side 20).
- **Steps:**
  1. **Pregame** (beat `como_pregame`, flat, 21:00 to 02:00): the three are home 20:00 to 02:00 while the invite stands. Sets `como_pregame_done` and drops you outside Block 11.
  2. **The walk** (`content/story/walks.json`, `como_walk`): stand-ins for Morrie, Peter and Carl lead the way to the Como Tap, stop and turn round if you fall 8 tiles behind, and bark on the way. The real three are already at the bar.
  3. **Darts** (beat `como_darts`, then minigame `como_darts`, kind `darts`): 3 rounds x 3 darts against Peter's script (45, 39, then a dart in the wall: 110). Win or lose sets `como_darts_played`; a win also sets `como_darts_won`.
  4. **Vivian** (beat `como_vivian`): Morrie walks up, the karaoke ducks, Vivian shoots him (`shoot` step, sawed-off, head) and the music cuts. Sets `como_morrie_shot`. Shooting first skips to the fight (`como_crossfire`); a player with no gun is handed a pistol (`instagram_gun`).
  5. **Karaoke night** (encounter `como_tap`): `vivian_table` (Vivian and three friends) wakes on the shot; `vivian_late` (four more) comes through the front door 6 s later, Peter barking "There's MORE of them??". Peter (revolver) and Carl (smg) fight beside you.
  6. **Aftermath** (beat `como_aftermath`): Peter's cloning plan; gives `dna_vial_empty`, sets `como_fight_done`. Spot `morrie_dna_swab` swaps it for `dna_vial_morrie` and sets `morrie_dna_taken`.
  7. **Walk to the clinic** (`clinic_walk`, Peter and Carl) and **the picket** (beat `clinic_picket` near the steps, then encounter `clinic_picket`, eight protestors). A brighter street lamp (`lamp_post_bright`) lights the lawn while the picket is up. The clinic door is locked until the fight is won.
  8. **The back room** (beat `clinic_back_room`): Peter opens the STAFF ONLY door (`clinic_back_unlocked`), map `interior_clinic_back`. Spot `clinic_clone_pod` takes the vial and plays `morrie_reborn`, which sets `morrie_cloned` and `instagram_notes_done`.
- **Morrie's body:** `content/story/deaths.json` keeps Morrie dead and headless at the bar from `como_morrie_shot` until `morrie_cloned`; then he is back on his schedule. Morrie's hub gets "About Vivian." afterwards.
- **Music:** the Como Tap plays `content/audio/como_karaoke.wav` from 60 s in (`content/data/music.json`). It cuts at the shot and stays off until Morrie is cloned.
- **No police:** `"noPolice": true` for the whole mission.
- **Flags:** `como_night_invited`, `como_pregame_done`, `como_arrived`, `como_darts_ready`, `como_darts_played`, `como_darts_won`, `como_morrie_shot`, `encounter_como_tap_*`, `como_fight_done`, `morrie_dna_taken`, `clinic_picket_seen`, `encounter_clinic_picket_*`, `clinic_back_unlocked`, `morrie_cloned`, `instagram_notes_done`.
- **Reward:** 60 lei from Morrie ("next round's on him"). Replayable from the journal in free play.

### 5.3 Dolgov's Favors (Moscow crime missions)

The Moscow counterpart to Hopstein: bigger, riskier, and with real consequences. Moscow is a sandbox; Dolgov's favors are the main repeatable content.

- **Tone:** Dolgov is polite and unhurried. He treats violence as scheduling.
- **Rules:** offered, never forced. Each favor has a **risk** (armed guards, police, rival crews), a **fail state** (lost cargo, a rival gets there first, Dolgov is "disappointed"), and a **reward** (money, dacha furnishings, a better offer next time).
- **Unlock:** Dolgov starts offering favors after the dacha (Chapter 6). Before that he only wants his money.

Mission seeds:

| Favor | Premise |
| --- | --- |
| **The Space** | A rival is parking in a space Dolgov "has parked in since 1989." Hold it by any means. |
| **The Quiet Delivery** | Carry a crate on the Express past the Terminus guard. The guard has been reading other people's mail. |
| **A Friendly Reminder** | Remind a shopkeeper about an overdue arrangement. The shopkeeper pays in bread. |
| **The Wrong Car** | Retrieve a car from a locked lot before its owner notices. Chase. |
| **The Courier** | Carry a sealed case across the city while someone else tries to carry it for you. |

Open: whether Dolgov's favors escalate into a ladder (section 11).

## 6. Cutscenes

Short, replayable from a journal. Skipping a cutscene skips the viewing, not the state change. Detailed scene scripts live in [screenplays/ch2-ch3.md](screenplays/ch2-ch3.md), [screenplays/ch4-ch6.md](screenplays/ch4-ch6.md), and [screenplays/side-missions.md](screenplays/side-missions.md).

1. **Prologue: The 6:40** (`content/cutscenes/prologue.json`). Plays at a new game, before you can move. Five shots, each with its own time of day so the light moves from dawn to morning:
   1. *The breakdown* (set `set_breakdown`, 6:36). Open steppe, sunflowers, a telegraph line. The 6:40 coasts in from the west, chugs twice, clunks, and its smoke dies. Pavel, over the speaker: "Attention, passengers. This is the 6:40. We have arrived. ...We have arrived here." You and Pavel climb down. Pavel: "Governor valve. It cracks every spring. This spring it waited for you." He points you east, knocks on the engine, and you start walking.
   2. *Along the line* (set `set_tracks`, 7:06). A fixed shot: you walk the shoulder beside the rails, past birches, a kilometre post and a fence with a section missing.
   3. *The road in* (set `set_road`, 7:36). The camera drifts north with you up a dirt road between sunflowers and corn, past a tractor in the furrows and a bus stop for a bus that is not coming. Banner: "RÎBNIŢA 2 / Administration straight on. Everything else also straight on."
   4. *The Administration* (town, 8:00). You come up the south path across the plaza to the door. Banner: "ADMINISTRATION / Notary: by appointment. Stamps: by queue. Forms: by form."
   5. *Inside.* The door, a fade, and you step into the hall. The reading follows without a break.
   *(Plays once, at a new game. Esc skips to the hall.)*
2. **The Reading of the Will** (`the_reading.json`). Clerk Boris: "Take a number." You take number one; Boris panics and sends you to the notary. Gruzin comes out of his office, reads the will in the hall—Apartment 14 plus debts, and "the rest"—and dismisses "the rest" as nothing without noticing the page is incomplete. Madame Barbu, from the back bench: "There is a debt." You may ask Gruzin questions (a short branching dialogue: the debt, selling the flat, Grisha). He hands you the key, a tarnished teaspoon, and lost-property ticket 640. Barbu introduces herself, invites you to the bar, and leaves.
3. **Apartment 14** (`apartment_14.json`). Plays the first time you enter the flat. Babushka Nina is already at the table. "Your uncle said you'd be late. He said it in 1998." She introduces herself and leaves.
4. **The Ledger.** In her office at the back of the bar, Madame Barbu opens a leather book. The bet is in Grisha's handwriting, with the timetable stapled to the page. She makes a very reasonable offer.
5. **First Departure.** After Fix the 6:40. The whole town is on the platform. The train starts, rolls, and stops, then leaves at 6:41. Pavel: "One minute is within the tolerance." Olga: "Of what?" Pavel: "Of the tolerance." The train rolls on to the Cannery, where the boiler runs out of coal (Chapter 2).
6. **Coal & The Hinge Date.** At the Cannery, you buy coal from Tamara and hand it to Pavel to finalize the train. Peter awkwardly walks up saying he arrived to pick up Tamara for their Hinge date to the aquarium. Tamara comes out as lesbian and turns him down. Peter shrugs it off and tells you to go with him instead and meet him at the Town Aquarium.
7. **Do Not Tap the Glass.** Inside the Town Aquarium, you and Peter walk around the exhibits. Peter taps on the glass of the fish people display despite the warning. Armed fish people smash out of the glass and open fire, launching the aquarium defense mission.
8. **Three Fish & Hinge Premium.** On the Beach, right after catching your 3rd fish: you and Peter stand by the water with rods in hand. Peter complains Tamara is the fourth girl he's been into who turned out to be lesbian, thinks for a beat, and decides he needs a yearly Hinge Premium subscription. Because you're broke after buying the coal, he explains you can sell your fish at the aquarium to pay for it.
9. **Fifty Dollars Short & The Cut-Off Will.** After selling the fish at the aquarium, you come up \$50 short of yearly Hinge Premium. Peter asks if you ever claimed Grisha's will. At the Administration Building, Gruzin reads through the will and realizes it cuts off mid-sentence — the rest is at the Administration / Registry building in Moscow, unlocking the Moscow Express.
10. **The Rest of the Will.** At the Registry, Fyodor leads the player to the right window. The final page: "...and the rest to my heir: parking space 14." A long silence, then Fyodor: "That is a space."
11. **Parking Space 14.** The player asks Dolgov to move his car. His men go quiet. Dolgov names a sum for the inconvenience, very politely.
12. **The Blockade.** Gangsters at the station: "The station is closed for you."
13. **The Lobby.** At the hotel front desk, Zhenya overhears the player and makes his offer.
14. **The Getaway.** The drive-off after the player reaches the getaway car.
15. **Paying Dolgov.** He accepts, says he was not upset, and the gangsters at the station step aside without comment.
16. **The Housewarming.** NPCs from both cities arrive by train. Each brings a gift that suits their version of Grisha. The player gives a short toast and picks their Grisha. Nina inspects the dacha: "You have another flat. I am not jealous. I am only noticing." Madame Barbu attends with a gift and no explanation. **The story pauses here.**
17. **On Time** (optional, sandbox). Plays when the 6:40 arrives exactly on time. Nobody knows what to do. Pavel takes off his cap. Madame Barbu closes the book. Olga serves tea to everyone, and the bar stays open. Nothing ends.

## 7. Dialogue that changes over time

Every key character has a few dialogue **phases**, chosen by game state, so the town feels like it notices you.

| Phase | When | Tone |
| --- | --- | --- |
| **Stranger** | Start until First Departure | Polite, curious, slightly suspicious. They assume you are leaving. |
| **Train era** | After First Departure | Pavel is smug, Lena is relieved, everyone mentions places you can now reach. |
| **Neighbor** | After Chapter 3 (train finalized & aquarium saved) | They talk about you as one of them. "Your uncle's flat" becomes "your flat." |
| **Moscow era** | After the player reaches Moscow | Rîbniţa NPCs ask about the city; Moscow NPCs treat you as an outsider with a parking space. |
| **Debt era** | While the debt is open / after it is cleared | Barbu and Olga talk about the bet differently. After it is cleared, they treat you like a regular. |

Rules:
- Phases stack: a line can depend on more than one (for example, Neighbor phase and debt cleared).
- Older lines are not deleted; they become unlocked "ask again" topics.
- English only on screen. Legacy `ru` keys are ignored.

**Sample, Nina, by phase**

> *Stranger:* "You came without bread. Hm. Sit anyway."
> *Train era:* "Pavel says the train works now. Pavel also says many things."
> *Neighbor:* "Your flat's lamp is on again. I am not watching. I am only noticing."
> *Moscow era:* "You have another flat. I am not jealous. I am only noticing."

## 8. Places

### Existing maps and what they become

- **Town center**: hub, and the only place the player can go until the train is fixed. Courtyard, Block 7 (Apartment 14, and Lena's flat next door), furniture shop, the bar with its gaming floor and Barbu's office, station, park pond, garages. East of the old town is the **civic quarter**: Block 4 (shops on the ground floor), the Planned Parenthood clinic, **Town Aquarium** (`interior_aquarium`, including the fish people display and fish-buying counter unlocked in Chapter 3), Monument Square, the depot and lost property, and the Administration Building.
- **Farm**: Sergei, scrap, the tractor. Train stop: **Farm Halt**.
- **Cannery** (formerly the Pressworks): Tamara, the canning/sorting line, coal purchase, repeatable shifts. The first stop the player reaches after the train is fixed.
- **Beach (river)**: Mitya's lifeguard hut, the pier, fishing spot (`fishing.json`). Train stop: **River Halt**. Chapter 3 fishing mission with Peter.

### New locations (suggestions)

| Location | What it is | Why it exists |
| --- | --- | --- |
| **Administration Building** | Stern Soviet block with stamps, forms, and one very full coat rack. Notary Gruzin and Clerk Boris. | Reading of the Will; the stamp. |
| **Barbu's office** (in the bar) | A panelled room behind the gaming floor: ebony desk, the ledger on a lectern, a safe dated 1997, a portrait of a horse. | The Ledger; debt; House Rules; the Stamped Timetable. |
| **Block 4** | Five-storey panel block like Block 7, with a **clothes shop** (Vika) and a **barber** (Arkady) on the ground floor. | The only places to change your look after the character creator: the barber's chair (haircut, colour) and the fitting booth (outfits). Prices in `player_looks.json`, shops in `look_shops.json`. |
| **Planned Parenthood** | Two-storey mint-green clinic beside the Administration Building. Reception, waiting room, exam room behind a screen. Free and confidential. | Fills out the civic quarter; a quiet, ordinary place in an absurd town. |
| **Lena's flat** | Apartment 15, Block 7, next door to yours. Tidy, a timetable on the wall, three alarm clocks. | Lena lives here (not in Apartment 14). |
| **Nina's flat** | Apartment 12, Block 7 (entrance 1A). Wall carpet, Kolya's photo on the radiogram, bundles of pigeon letters for the Terminus. | Nina sleeps here. |
| **Block 3** | The grey four-storey block east of the park. Joffery Hopstein's ground-floor flat: velvet sofa, a rolodex with the names cut off. | Hopstein sleeps here and sits on the stoop by day. |
| **Block 9 and the south lane** | A five-storey block on a quiet street along the south edge of town, past the allotments. Entrance 1 is a communal flat (Olga, Dusya, Boris; one kitchen, one rota). Entrance 2 is Notary Gruzin's flat. | Homes for the town's workers. |
| **Block 11** | Four-storey brick block at the east end of the south lane. Entrance 1: Vika's flat (the balcony). Entrance 2: Peter and Morrie's two-room flat. Entrance 3: Arkady's flat, which looks like a dressing room. | Peter and Morrie moved out of the communal flat; their old room is empty. |
| **Back rooms** | Ivan's room behind the furniture shop, Madame Barbu's room behind her office, Pavel's stationmaster's room off the station hall. | They live where they work. Sleepers lie in their beds; they get up on the bedside tile. |
| **Out of town** | Sergei's farmhouse, Gleb's hut, Valera's customs barracks (door 4), Mitya's room behind the kvas pavilion, Tamara's bed in the Pressworks office. | Everyone sleeps indoors. |
| **Bread Kiosk** | Courtyard stall run by Dusya. Sells bread, feeds Nina's errands. | Bread Run; a daily reason to cross the courtyard. |
| **Station depot and lost property office** | East end of the line, in the civic quarter. Never staffed; Lena has the key. Contains Grisha's old luggage tag and about 4,000 umbrellas. | Fix the 6:40; the Wrench Loop. |
| **Monument Square** | Monument to an unnamed tractor, "The Tractor That Waited." | Center landmark; donates its governor valve in Fix the 6:40. |
| **Hillside Cemetery** | Grisha has three headstones, each from a different town. The caretaker, Gleb, tends all three. | Keeps Grisha unresolved; optional side stop. |
| **Terminus: the Old Customs Post** | End of the line. A guard hut that guards nothing, a barrier that rises on its own, one very patient guard, and the Moscow Express standing at the platform. | Departure point for the Moscow Express (Chapter 4). |

### Moscow (suggestions; district layout is up to the build)

| Location | What it is | Why it exists |
| --- | --- | --- |
| **Central Terminal** | Huge station. The Express platform is the only one the player may use. Gangsters guard the exits during the blockade. | Arrival; the blockade. |
| **The Registry** | An enormous building with a counter in every wall. | The rest of the will. |
| **Rîbniţa Representation** | A desk in a hallway, run by Fyodor Tkach. | A friendly face; a bit of home. |
| **Dolgov's lot (space 14)** | A parking lot with one long black car in the wrong place. | Upsetting the boss. |
| **The Hotel** | A tall, cold hotel with a lobby where deals happen. | The room; Zhenya; planning. |
| **The Bank** | The big bank, vault and safe deposit boxes. | The heist. |
| **The Job Board** | A notice board of courier, porter and queue-holder jobs. | The money floor. |
| **The Dacha** | A big house on the outskirts. Larger than Apartment 14. | The second home; the housewarming. |

### Train stations and unlock order

All locked until **First Departure**.

1. **Cannery / Pressworks** (Chapter 2; First Departure runs out of coal here).
2. **All local stops** (**Beach / River Halt**, **Farm Halt**, **Hillside Cemetery**, **Terminus**) open once you buy coal from Tamara and hand it to Pavel to finalize the train (end of Chapter 2).
3. **Moscow**, by the Express from the Terminus, after Chapter 3 (`will_moscow_discovered`).

## 9. Cast

### Existing key characters and their role in the story

| Id | Story role |
| --- | --- |
| `babushka_nina` | Already in the kitchen; Grisha's most loyal (and least reliable) witness. |
| `shopkeeper_ivan` | Furniture; supplies the wrench for Fix the 6:40. |
| `bartender_olga` | Runs the bar and keeps the gaming-floor books straight; serves tea at every milestone. |
| `conductor_pavel` | Main quest-giver for Fix the 6:40; finalizes the train once you bring him coal at the Cannery. Refuses to dispatch until valve, lantern and stamp are in. |
| `neighbor_lena` | Station shift worker; first person you meet; sympathetic voice of reason. Lives next door (Apartment 15). Holds the Lost Property key. |
| `mechanic_sergei` | Farm mechanic; believes Grisha was a bad spy; side-quest character (Wrench Loop / optional farm jobs). |
| `receptionist_peter` | Planned Parenthood front desk. Drives Chapter 3: shows up for a Hinge date with Tamara, gets turned down when she comes out as lesbian, takes you to the Town Aquarium instead, taps the fish-people tank glass, takes you beach fishing, and decides he needs Hinge Premium—sparking the push to claim the rest of Grisha's will. |
| `foreman_tamara` | The Cannery. Sells coal and runs the first sorting shift in Chapter 2; comes out as lesbian when Peter arrives for their Hinge date. |
| `joffery_hopstein` | Lives at the east edge of town. Offers "favors," mainly the sealed-envelope delivery. Polite, vague, never explains. |

### New / supporting key characters

| Name | Role | Voice |
| --- | --- | --- |
| **Madame Zoya Barbu** | Runs the bar's gaming floor from her back office; holds the bet. Polite, unhurried, always right about the odds. | Warm, precise, never raises her voice. Treats everything as a business proposition. |
| **Notary Anatoly Gruzin** | Reads the will in Administration; discovers in Chapter 3 that it cuts off and the rest is filed in Moscow. | Formal, gruff, impatient old-man grumbling. |
| **Clerk Boris Tkach** | Administration; keeps the stamp; will stamp anything as long as he did not see where it came from. | Tired, procedural, quietly funny. |
| **Mitya** | Lifeguard at the river beach; owns a very dignified whistle, currently missing. | Cheerful, earnest, mildly dramatic about water. |
| **Dusya** | Bread kiosk, courtyard. | Chatty, knows every rumor, sells the best bread in town. |
| **Gleb** | Cemetery caretaker. | Quiet. Believes all three headstones are correct. |
| **Fyodor Tkach** | Runs the Rîbniţa Representation in Moscow. Clerk Boris's brother. | Mild, hopeful, been there too long. |
| **Mr. Dolgov** *(placeholder)* | Moscow crime boss. Owns the car in space 14. Gives favors. | Polite, unhurried, treats violence as scheduling. |
| **Zhenya** *(placeholder)* | The hotel-lobby contact who organizes the heist. | Friendly, a bit too friendly. |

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

## 10. Multiplayer (Stardew-style)

- The **host's world owns the story**. Missions, cutscene history, chapter gates and relationship phases live in the host save.
- Other players are **co-heirs**: the will says "to my relatives, and whoever else turns up." They arrive on the same stalled train and each gets a bed in Apartment 14.
- A cutscene triggered by one player pauses the others (or lets them watch). Each cutscene plays **once per world**, not once per player.
- Gates advance for the whole world. The blockade and the heist apply to everyone.
- Shared missions count for everyone; personal items (wrench, valve, lantern) are per-player but can be handed off.
- Housewarming toasts: each player picks their own Grisha, and housewarming gifts reflect each player's own pick.

## 11. What comes after the housewarming (undecided)

The story continues past Chapter 6; none of the following is decided. These are directions from earlier discussion, kept here so they are not lost.

- **Dolgov's ladder.** His favors escalate and the player rises in his organization. Open: whether Madame Barbu works for him (it would make the home debt part of a larger ledger).
- **Homecoming.** The heist makes the player wanted, and the heat follows them to Rîbniţa. The town covers for you, in a deadpan way.
- **The finale gag: On Time.** The original bet, paid off at scale.
- **Through Service.** The 6:40 and the Express as an ongoing railway management loop.
- **The railway as the "rest."** An earlier idea was that the final page left Grisha's share of the railway to the player. Parking space 14 replaced it for now.
- **Inspector Voronina** (an auditor from Moscow). Cut from the main plan; could return.
- **Seasonal events** (an annual Train Day), and **neighboring villages**.

## 12. Open questions and cleanup

**Open questions**

1. Does Madame Barbu work for Dolgov?
2. Should Pavel keep a visible "tolerance" meter?
3. Is the one-way warning before boarding the Express acceptable, or should the player be able to go back and forth until the room is bought?
4. How hard should the heist (and the aquarium fish-people waves) be, and what is the fail state if the player is overwhelmed in the bank?
5. What is Dolgov's sum, and how much should the heist pay beyond it?
6. Names for the boss and the lobby contact (both are placeholders).
7. Is breaking into Barbu's safe the right mission for the stamp (Chapter 1, step 3)?

**Resolved in v0.5**

- Coal at the Cannery is confirmed as the Chapter 2 money gate, ending with Pavel finalizing the train and Peter/Tamara's Hinge date mix-up.
- Chapter 3's four "The Line" gate missions (*Scrap Run*, *Water for the Boiler*, *Three Headstones*, *Customs Formalities*) are shelved as optional side quests and replaced in the main story by the Peter arc: Aquarium fish-people defense → Beach fishing (3 fish) → Hinge Premium / fish sale at Aquarium (\$50 short) → Administration reading/checking the will and discovering it cuts off and continues in Moscow.
- **The Wake is cut.** Reading/checking the will at the Administration Building unlocks the Moscow Express directly, keeping the causal chain tight.
- Grisha remains the player's **great-uncle** (Peter asks about your great-uncle's will).
- Narrative causality rule adopted: beats connect by **"but then"** or **"therefore"**, seldom **"and then"**.

**Resolved in v0.4**

- The ticket kiosk is locked until First Departure.
- Pressworks is now the Cannery.
- Tea debt is cut, and the stamp now has its own mission.
- The spoon, ticket 640 and box 640 gags are cut.
- Fallback cutscenes are removed.

**Cleanup**

- Existing dialogue in `receptionist_peter.json` and `foreman_tamara.json` still references Tamara unmatching Peter with `"okay diva"` — needs aligning with the planned Hinge date to the aquarium.
- `content/data/stations.json` (and `docs/moscow.md`, `ExpressLineTests`) still gate the Moscow Express on `wake_done`, and Nina's closing line in `content/cutscenes/first_departure.json` still mentions Grisha's wake — update when implementing Chapter 3.
- The flags in the code are still `epstein_*` while the character is Hopstein. Rename?
- "Planned Parenthood" is a real organization's name. Consider a generic name.