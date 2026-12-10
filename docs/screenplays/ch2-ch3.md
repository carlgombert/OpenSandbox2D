# Chapters 2 & 3 — Cutscene Screenplay Draft (v2)

*Revised after review & self-critique: cut drawn-on exchanges, dropped Pavel/Tamara safety-logging banter, stripped forced jokes and extra climbing callbacks, added `#PROTECTPETER` above the wave bar, and kept Peter's beach Hinge Premium + aquarium payout dialogue intact.*

---

## Scene 1: `out_of_coal` — Arrival at the Cannery *(Ch. 2 Intro)*

**Trigger:** Immediately after `first_departure` rolls east out of Town Center into `pressworks`.  
**Location:** `EXT. PRESSWORKS CANNERY PLATFORM — MORNING (06:54)`  
**Cast:** `conductor_pavel`, `foreman_tamara`, Player.

---

**[VISUAL]**  
The 6:40 chugs onto the Pressworks siding, wheezes twice, and dies. Smoke thins out to nothing.

Pavel climbs down, checks the tender, and bangs on the empty iron wall. Hollow echo. The player steps onto the platform.

**PAVEL** *(neutral)*  
> We have arrived at Pressworks. It is 06:54. We are not leaving Pressworks.

**PAVEL** *(worried)*  
> Zero kilograms of coal. The depot has not delivered coal since November. Without coal, the boiler cannot hold pressure, and I cannot open the rest of the line.

**[ACTION]**  
Foreman Tamara steps out of the Press Shop door, glancing up from her phone.

**TAMARA** *(neutral)*  
> Wait, did that thing actually die right across my loading bay?

**PAVEL** *(neutral)*  
> Yes. The locomotive weighs sixty-two metric tons. I cannot move it without coal.

**TAMARA** *(neutral)*  
> Ugh. Fine—we've got extra coal stacked behind Press Two from winter. Forty lei.

**[ACTION]**  
Pavel turns squarely to the player.

**PAVEL** *(neutral)*  
> The railway has zero funds. You will purchase the coal.

**[ACTION]**  
Tamara looks at the player, clearly broke, and shrugs.

**TAMARA** *(neutral)*  
> Yeah, you definitely don't have forty lei. Look, half my morning crew no-showed anyway. Clock in at the sorting console inside, run one shift, and I'll pay you forty flat.

**[ACTION]**  
Tamara heads back inside. Pavel stays rigidly beside the locomotive.

**[GAMEPLAY HANDOFF]**  
*Mission **Money for Coal** starts: complete one sorting shift at the Press Shop console (`factory.json`, pays 40 lei) and buy the coal from Tamara.*

---

## Scene 2: `coal_and_hinge` — Coal & The Hinge Date *(Ch. 2 Climax)*

**Trigger:** Player buys the coal from Tamara (spending their 40 lei, leaving them broke) and hands it to Pavel at the train.  
**Location:** `EXT. PRESSWORKS CANNERY YARD — DAY`  
**Cast:** `conductor_pavel`, `foreman_tamara`, `receptionist_peter`, Player.

---

**[VISUAL]**  
A handcart heaped with coal sits beside the engine. Tamara leans near the loading bay door with her phone. Pavel inspects a lump of coal and nods once.

**PAVEL** *(happy)*  
> Forty kilograms. Acceptable grade.

**PAVEL** *(neutral)*  
> I will load the firebox. The 6:40 is now operational for all six stops: Central, Pressworks, Beach, Farm, Hillside Cemetery, and the Terminus.

**[ACTION]**  
*BUT THEN:* Footsteps crunch across the gravel from the east gate. **Peter** walks into the yard wearing his red fez and Turkey jersey, slightly out of breath, checking his phone. He sees Tamara and grins.

**PETER** *(happy)*  
> Yo—Tamara! Hey! Hope it's cool I came straight to the yard, the gate guy just stared at me and pointed.

**[ACTION]**  
Tamara freezes. Her hand drops from her phone.

**TAMARA** *(worried)*  
> Wait. Peter? Oh god. You actually came out to the factory?

**PETER** *(happy)*  
> Yeah! Train wasn't running yet so I walked down from town—wait, is the 6:40 fixed? Sick! Anyway, you ready for the aquarium? They feed the sharks at three.

**[ACTION]**  
Awkward beat. Tamara puts her phone in her pocket and rubs the back of her neck.

**TAMARA** *(worried)*  
> Okay, wait. Pause. Look, I'm really sorry, I should've texted you before you walked all the way down the tracks. I don't want to go on a date with you.

**PETER** *(worried)*  
> Oh—hah, no worries, wait—is it the fez? Because I can totally throw it in my backpack, my buddies told me not to wear it on a first date—

**TAMARA** *(neutral)*  
> No, it's not the fez. I'm a lesbian...

**[ACTION]**  
Dead quiet for a beat, save for the engine hissing. Tamara gives an awkward half-wave (*"Seriously, sorry"*) and ducks back through the Press Shop door.

Pavel, completely unbothered, steps up onto the locomotive footplate.

**PAVEL** *(neutral)*  
> Departure for Central in two minutes. Board only at zero kilometers per hour.

**[ACTION]**  
Pavel disappears into the cab. Fresh smoke puffs from the stack.

Peter stands there for a second, blinks, exhales, and shakes it off. He turns to the player.

**PETER** *(neutral)*  
> Damn. Okay. Honestly, good for her, I guess. Kinda brutal walking forty minutes down the tracks for that, though.

**PETER** *(happy)*  
> Wait—you're the new neighbor in Block 7, right? You busy? I already got off work at the clinic and I am *not* going to the aquarium by myself. Come with me—I'm hopping on the train back to town, meet me at the Town Aquarium!

**[ACTION]**  
*SFX: Train horn.* Peter jogs toward the coach, glancing back.

**PETER** *(happy)*  
> Don't flake on me too, bro! Town Aquarium!

**[GAMEPLAY HANDOFF]**  
*Flag `train_finalized` sets (all local stops open). Mission **Date Night at the Aquarium** starts: Meet Peter at the Town Aquarium (`interior_aquarium`).*

---

## Scene 3A: `aquarium_glass_tap` — Do Not Tap the Glass *(Ch. 3A Intro)*

**Trigger:** Player enters `interior_aquarium` while `Date Night at the Aquarium` is active.  
**Location:** `INT. TOWN AQUARIUM — MAIN HALL`  
**Cast:** `receptionist_peter`, Player, Fish People (in tank).

---

**[VISUAL]**  
Blue caustic light ripples across the marble floor. Peter waits near the lobby desk, completely back to upbeat energy.

**PETER** *(happy)*  
> Yo, you actually pulled up! Appreciate it, bro. Come on, I haven't been in here since freshman year.

**[ACTION]**  
Peter and the player walk down the hall past the whale and shark tanks until Peter slows down in front of **Exhibit 7**.

A tall glass tank sits beside a red-and-white warning plaque: **`EXHIBIT 7: DNIESTER FISH PEOPLE — DO NOT TAP ON THE GLASS.`**  
Inside the murky green water, four bipedal fish-headed figures in damp track pants and rubber boots stand motionless behind fake coral, staring straight out with dead, glassy eyes.

**PETER** *(neutral)*  
> Wait... what the hell is this tank? "Dniester Fish People"? Are those guys wearing track pants in there?

**PETER** *(neutral)*  
> Why aren't they moving? They're just standing there staring at us.

**[ACTION]**  
Peter glances at the warning sign and chuckles.

**PETER** *(happy)*  
> "Do not tap on the glass." Pfft, every tank says that. The garden eels dive into the sand when you tap—watch this, I bet they do a little swim.

**[ACTION]**  
Peter leans in and knocks sharply on the glass.

*SFX: TAP. TAP. TAP.*

Beat. Dead silence.

Inside the tank, the lead Fish Person slowly turns its head straight toward Peter—and pulls a wet pistol out from behind a fake rock.

**PETER** *(worried)*  
> Uh. Did that one just take out a gun?

**[ACTION]**  
*SFX: MASSIVE GLASS SHATTER + RUSHING WATER.*  
The front pane explodes across the marble floor. Armed Fish People spill out of the tank, gurgling wetly and opening fire.

Peter scrambles behind a marble column, clutching his fez.

**PETER** *(worried)*  
> BRO! THEY HAVE GUNS! WHY DO THE FISH PEOPLE HAVE GUNS?! SHOOT THEM!

**[GAMEPLAY HANDOFF]**  
*Wave defense begins immediately:*
- *At the top of the screen, **`#PROTECTPETER`** displays above the wave progress bar.*
- *Fish people spawn in waves from the shattered tank and shoot at both Peter and the player.*
- *Peter has a large health pool; if Peter dies, the entire mission restarts.*
- *If the player dies, the player respawns at the aquarium front door and rejoins the fight.*

---

## Scene 3B: `aquarium_aftermath` — Screw Fish *(Ch. 3A Outro)*

**Trigger:** Immediately after the final wave of fish people is killed.  
**Location:** `INT. TOWN AQUARIUM — MAIN HALL`  
**Cast:** `receptionist_peter`, Player.

---

**[VISUAL]**  
Quiet returns to the flooded hall. Peter steps out from behind the marble column, breathing hard, checking himself for bullet holes.

**PETER** *(worried)*  
> Holy shit. Holy shit, I thought I was actually dead. You just saved my life, bro. Like, genuinely.

**[ACTION]**  
Peter nudges a soaked pistol on the tile with his sneaker, fear turning straight into pure spite.

**PETER** *(worried)*  
> They didn't even have a sign saying they were armed! Just "do not tap the glass"! First Tamara, then a carp in Adidas pants almost smoked me.

**PETER** *(happy)*  
> You know what? Screw fish. I need to go fishing. I need to pull some fish out of the Dniester and look them dead in the eye.

**PETER** *(happy)*  
> I've got two old rods in my trunk. Catch the 6:40 down to the Beach and meet me by the water—I'll show you how to cast.

**[GAMEPLAY HANDOFF]**  
*Flags `aquarium_defense_done` and `aquarium_fish_buyer_open` set (selling fish at the aquarium unlocks). Mission **Fishing with Peter** starts: Meet Peter at the Beach (`beach`).*

---

## Scene 4A: `beach_fishing_intro` — Rods Out *(Ch. 3B Intro)*

**Trigger:** Player talks to Peter at the fishing spot on `beach` while `Fishing with Peter` is active.  
**Location:** `EXT. DNIESTER BEACH — SHORELINE`  
**Cast:** `receptionist_peter`, Player.

---

**[VISUAL]**  
Peter stands near the shoreline with two fishing rods—one in hand, one leaning beside him.

**PETER** *(happy)*  
> There's my guy! Grab that extra rod, fresh line and everything.

**PETER** *(neutral)*  
> Quick rundown if you haven't fished out here: hold the button to charge your cast, let go to toss it out. Wait till it actually pulls under—ignore the nibbles—then hit it to hook 'em, and hold and release to keep the bar over the fish till it reels in.

**PETER** *(happy)*  
> Let's pull three out of here. Show these river bastards who runs Rîbniţa.

**[GAMEPLAY HANDOFF]**  
*Objective updates: Catch 3 fish at the beach fishing spot (`fishing.json`). Peter fishes beside you.*

---

## Scene 4B: `beach_three_fish` — Three Fish & Hinge Premium *(Ch. 3B Midpoint Cutscene)*

**Trigger:** Automatically queues right after the player catches their 3rd fish.  
**Location:** `EXT. DNIESTER BEACH — WATER'S EDGE`  
**Cast:** `receptionist_peter`, Player.

---

**[VISUAL]**  
Letterbox slides in. Wide shot of the shoreline: the player and Peter stand side by side facing south over the water, both holding their fishing rods cast out into the river. A bucket sits between them.

A quiet beat. Both bobbers float gently.

**PETER** *(neutral)*  
> Dude... can I tell you something kind of insane?

**PETER** *(worried)*  
> Tamara today? That's the fourth girl I've been into who turned out to be a lesbian.

**PETER** *(worried)*  
> Not even exaggerating, bro. First it was Ana from my chem lab—super cool, loved bouldering, dating my buddy's sister now. Then Katya from rec league. Then Daria from the library. Now Tamara.

**[ACTION]**  
Peter stares down at his bobber. Beat.

**PETER** *(happy)*  
> Like, statistically, what are the odds in a town this size? Four for four. That is sooo funny, honestly.

**[ACTION]**  
Another quiet beat. Peter stops smiling and stares out across the river, thinking for a second. Suddenly he perks up.

**PETER** *(neutral)*  
> Wait. Hold on. No, dude—I know what the problem is.

**PETER** *(happy)*  
> It's the free algorithm. Think about it. Free Hinge just dumps whoever's left in a fifty-kilometer radius onto your feed. No advanced filters, no unlimited likes, you can't even see who liked you first.

**PETER** *(happy)*  
> I need Hinge Premium, man. The yearly subscription. Otherwise I'm gonna spend all of junior year walking forty minutes down train tracks just to get politely turned down in front of Pavel.

**[ACTION]**  
Peter checks his pockets, winces, then glances over at the player—remembering Tamara took everything you made for Pavel's coal.

**PETER** *(worried)*  
> Only catch is I'm totally broke till my clinic check hits Friday. And Tamara cleaned you out on that coal, right?

**[ACTION]**  
Peter looks down at the bucket of fish between them, then snaps his fingers.

**PETER** *(happy)*  
> Wait—the fish! Dude, the Town Aquarium just lost an entire tank today, remember? They buy live river fish straight at the front desk to restock exhibits. Cash on the spot, no questions asked.

**PETER** *(happy)*  
> Let's haul these back to town and sell 'em at the aquarium. Boom—yearly Hinge Premium, problem solved. Meet me at the desk!

**[GAMEPLAY HANDOFF]**  
*Objective updates: Return to the Town Aquarium (`interior_aquarium`) and sell your 3 fish at the aquarium desk.*

---

## Scene 5: `fifty_dollars_short` — Fifty Dollars Short *(Ch. 3B Payout)*

**Trigger:** Immediately after the player sells the 3 fish at the Town Aquarium desk.  
**Location:** `INT. TOWN AQUARIUM — LOBBY DESK`  
**Cast:** `receptionist_peter`, Player.

---

**[VISUAL]**  
Peter stands next to the player by the aquarium desk, counting the payout in one hand while staring at the Hinge Premium checkout screen on his phone in the other.

**PETER** *(neutral)*  
> Okay, sick, not bad for twenty minutes of fishing. Let me punch this into the converter real quick...

**[ACTION]**  
He taps his phone twice. Stops. Squints at the screen.

**PETER** *(worried)*  
> Wait. Hang on. Divide by eighteen, carry the... bro, we're still fifty dollars short. A yearly Hinge Premium plan costs *that* much?!

**[ACTION]**  
Peter taps his phone against his chin, pacing a half-step, then stops and looks directly at the player.

**PETER** *(neutral)*  
> Wait a second. Hold on. Didn't you move all the way out here because your great-uncle died and left you everything?

**PETER** *(neutral)*  
> Did you ever actually get the will from your great-uncle? Like, the money part?

**[ACTION]**  
Player stays silent. Peter reacts immediately.

**PETER** *(worried)*  
> What do you mean old Gruzin told you there wasn't anything else? Dude, Grisha came into my clinic every Thursday wearing a nicer watch than the doctor. No way he only left you a leaky flat and a casino bet.

**PETER** *(happy)*  
> Go back to the Administration Building and ask to claim the rest of the will. Make Gruzin actually open the folder and check—the guy can't read anything past three feet anyway.

**PETER** *(happy)*  
> If Grisha stashed fifty bucks somewhere in probate, I'm finally beating the free algorithm. Go check!

**[GAMEPLAY HANDOFF]**  
*Objective updates: Go to the Administration Building (`interior_admin`) and ask Notary Gruzin to claim the rest of Grisha's will.*

---

## Scene 6: `the_cutoff_will` — Page One of Two *(Ch. 3 Finale → Unlocks Moscow)*

**Trigger:** Player enters `interior_admin` and talks to Notary Gruzin during the final step of `Fishing with Peter`.  
**Location:** `INT. ADMINISTRATION BUILDING — MAIN HALL`  
**Cast:** `notary_gruzin`, `clerk_boris`, Player.

---

**[VISUAL]**  
Boris is sweating behind his counter; Gruzin sits hunched over his desk squinting through his scratched 1998 distance glasses.

The player walks straight up to Gruzin's desk.

**GRUZIN** *(neutral)*  
> Eh? Valkov's heir again? Step into the light, dammit. What do you want now?

**[ACTION]**  
*(Player asks to claim the rest of Great-Uncle Grisha's will.)*

**GRUZIN** *(worried)*  
> Claim "the rest"? Christ, I already told you on day one, there *is* no rest! Fine—watch me pull the folder right in front of your face so you stop wasting my afternoon.

**[ACTION]**  
*SFX: Paper rustle.* Gruzin yanks Grisha's yellowed folder, opens Page 1, and holds it two inches from his nose.

**GRUZIN** *(neutral)*  
> Right here: "Apartment 14, Block 7, along with any outstanding debts. And the rest to—"

**[ACTION]**  
Gruzin stops. Squints closer. Flips the page over—blank. Shakes the folder upside down; a single bent paperclip hits the desk.

**GRUZIN** *(worried)*  
> Wait a minute. That's not a period after "to." That's a dead fruit fly squashed into the ink. The sentence just cuts off.

**[ACTION]**  
Boris creeps over from his counter and peers anxiously over Gruzin's shoulder.

**BORIS** *(worried)*  
> Uh... Anatoly Petrovich? Bottom right corner. That says "Page 1 of 2." And—oh god, please tell me that's not a Central Registry transfer stamp!

**GRUZIN** *(worried)*  
> Give me your reading glasses, Boris, and stop breathing in my good ear!

**[ACTION]**  
Gruzin holds Boris's glasses over his own and reads the tiny purple stamp at the bottom of the sheet.

**GRUZIN** *(worried)*  
> Son of a bitch. "Page 2 archived at the Central Administrative Registry, Moscow." The sneaky old bastard filed the second half in Moscow in '96 so nobody here could collect without buying a train ticket.

**BORIS** *(worried)*  
> Oh my god, we probated half a will without attaching Page 2! If the ministry audits this cabinet I'm losing my pension! Please go claim it before an inspector notices!

**[ACTION]**  
Gruzin hands Boris's glasses back, scribbles a slip of paper, and shoves it across to Boris.

**GRUZIN** *(neutral)*  
> Boris, stamp the Registry Claim Slip. Blue ink.

*SFX: Heavy stamp THUNK. THUNK.*

**GRUZIN** *(neutral)*  
> Take this slip to the Terminus—it gets you on the Moscow Express.

**BORIS** *(worried)*  
> Look for my older brother **Fyodor Tkach** in the east corridor of the Moscow Registry! He's been waiting on a stamp there since '94, he'll show you which window to use—and please don't tell anyone how long Page 1 sat in this drawer!

**[GAMEPLAY HANDOFF]**  
*Flag `will_moscow_discovered` sets, item `moscow_registry_slip` given, Chapter 3 completes, and the **Moscow Express** unlocks at the Terminus (Chapter 4: Moscow).*

---

## Appendix A — Chapter 1 Hinge Dialogue Reconciliation

To align existing Ch. 1 dialogue in [receptionist_peter.json](../../content/dialogue/receptionist_peter.json) and [foreman_tamara.json](../../content/dialogue/foreman_tamara.json) with Scene 2 *(prior to `train_finalized`)*:

- **Peter (`receptionist_peter.json` → `hinge`, before Scene 2):**
  > *"Dude, slim pickings in Rîbniţa, I have to set my radius to like fifty kilometers just to see college girls. Actually just matched with that factory foreman Tamara though—think we're gonna hit the aquarium once the train's running. That is sooo funny, right? A factory foreman!"*
- **Tamara (`foreman_tamara.json` → `hinge`, before Scene 2):**
  > *"Bleak, honestly. Every guy on Hinge out here is holding a fish or flexing in a dirty bathroom mirror. Matched with that clinic guy Peter in the red fez just to prove to myself I'm still trying—he keeps texting me about the aquarium. I really need to deal with that."*
