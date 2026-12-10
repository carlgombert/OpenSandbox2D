# Free Town dialogue

Reading copy generated from all `content/dialogue/*.json` files. Source of truth is the JSON.

All player-facing dialogue is **English only** (`en` field; no `ru` fields). Voice profiles and cross-character links live in [characters.md](characters.md).

| File | Graph id | Character |
| --- | --- | --- |
| `babushka_nina.json` | `nina_intro` | Babushka Nina |
| `baker_dusya.json` | `baker_dusya` | Dusya |
| `bartender_olga.json` | `olga_bar` | Olga |
| `caretaker_gleb.json` | `caretaker_gleb` | Gleb |
| `cashier_zhanna.json` | `cashier_zhanna` | Zhanna |
| `casino_barbu.json` | `casino_barbu` | Madame Barbu |
| `clerk_boris.json` | `clerk_boris` | Clerk Boris |
| `conductor_pavel.json` | `conductor_pavel` | Pavel |
| `epstein_island.json` | `epstein_island` | Joffery Hopstein |
| `foreman_tamara.json` | `foreman_tamara` | Foreman Tamara |
| `guard_valera.json` | `guard_valera` | Valera |
| `host_rustam.json` | `host_rustam` | Rustam |
| `lifeguard_mitya.json` | `lifeguard_mitya` | Mitya |
| `mechanic_sergei.json` | `mechanic_sergei` | Sergei |
| `neighbor_lena.json` | `neighbor_lena` | Lena |
| `notary_gruzin.json` | `notary_gruzin` | Notary Gruzin |
| `reading_gruzin.json` | `reading_gruzin` | Notary Gruzin (The Reading cutscene) |
| `receptionist_peter.json` | `receptionist_peter` | Peter |
| `rep_fyodor.json` | `rep_fyodor` | Fyodor Tkach |
| `roommate_morrie.json` | `roommate_morrie` | Morrie |
| `sergeant_kovalyov.json` | `sergeant_kovalyov` | Sgt. Kovalyov |
| `shopkeeper_ivan.json` | `ivan_shop` | Ivan |
| `teller_kostya.json` | `teller_kostya` | Kostya |

## Babushka Nina (`nina_intro`)

File: `content/dialogue/babushka_nina.json` · Start: `greet`

### `greet` · neutral

> Oh, it's you. Grisha's kid. Did you bring bread or are you just gonna stand in front of me blocking the sun?

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Here. Bread. | item `bread` | takeItem `bread`, setFlag `fed_nina` | `thanks` |
| I already brought you bread. | flag `fed_nina` | — | `remembered` |
| Do you have any kerosene? | item `signal_lantern` | — | `kerosene` |
| I just wanted to talk. | — | — | `hub` |
| Leave me alone, old woman. | intimidation ≥ 3 | — | `scared` |
| Goodbye. | — | — | end |

### `thanks` · happy

> Rye. Good, at least it's not that soft white garbage they eat in the West. Here, take a coin. Shut up and take it, don't argue with your elders. Back under Brezhnev this bought a loaf, a ticket, and change left over. Now it's worthless.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Thank you, Babushka. | — | giveItem `coin` | `hub` |
| Bye. | — | giveItem `coin` | end |

### `remembered` · happy

> I remember, I'm not losing my mind yet. You've got some manners, I'll give you that. Don't sit down, the bench is damp, you'll freeze your kidneys off. Stand.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Can we talk? | — | — | `hub` |
| I should go. | — | — | end |

### `hub` · neutral

> Well? Talk, then. My knees aren't letting me go anywhere.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| How's the courtyard? | — | — | `courtyard` |
| Any news about the neighbors? | — | — | `gossip` |
| Where can I get food? | — | — | `food` |
| Do you know Ivan, at the furniture shop? | — | — | `about_ivan` |
| What about Olga at the bar? | — | — | `about_olga` |
| Lena asked me to keep it down. | flag `lena_quiet` | — | `about_lena` |
| What's that clinic across the street? | — | — | `clinic` |
| Did you know my uncle well? | — | — | `grisha` |
| I should go. | — | — | `bye` |

### `courtyard` · neutral

> Falling to shit. Third-floor lightbulb's been blown since Easter and nobody lifts a finger. Under the Soviets the housing office sent a man the same afternoon. Now you call them and some girl chewing gum tells you to fill out a form.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Was it really that much better back then? | — | — | `soviet` |
| Have you lived here long? | — | — | `how_long` |
| Right. | — | — | `hub` |

### `soviet` · neutral

> What the hell do you know, you weren't even alive. Everybody had a job. Nobody was starving in the street. Men worked at the factory and kept their mouths shut, women cooked and raised kids, and nobody walked around looking like a freak.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Didn't people wait in line for hours for sausage? | — | — | `soviet_argue` |
| Mm. | — | — | `hub` |

### `soviet_argue` · worried

> Yeah, and it was real meat, not soy and sawdust from Romania! Don't lecture me about my own life with that American garbage off your phone.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Alright, sorry. | — | — | `hub` |

### `how_long` · neutral

> Forty-one years in this block. My Kolya carried me over the threshold in '85, God rest his soul. They dragged that tractor onto the square the same summer. Every man on the crew was piss drunk, Kolya worst of all.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I'm sorry about your husband. | — | — | `kolya` |
| Huh. | — | — | `hub` |

### `kolya` · neutral

> Nothing to be sorry for, he lived a proper life. Yeah, he drank, so what? He never missed Easter service and he never once let me haul a bucket of coal. Try finding a real man like that now. Half the boys here wear earrings and cry.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Okay. | — | — | `hub` |

### `gossip` · neutral

> Ivan sits in his dark shop all night on that computer instead of finding a wife. Olga's drunk by noon. And Sergei dumped her for Dusya—that shameless bitch at the bread kiosk batting her eyes at every man with a wallet.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I'll remember that. | — | setFlag `nina_gossip` | `hub` |
| Anyone else? | — | setFlag `nina_gossip` | `gossip_more` |

### `gossip_more` · worried

> That Turk boy over at the clinic with the stupid red hat and little hoop earrings—what is he even doing in our town? And that rich foreigner on the east side handing out candy to kids. I tell the mothers, keep your children indoors, God knows what he is.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Noted. | — | — | `hub` |

### `food` · neutral

> Bread comes to me, I don't chase after it. Go to Dusya's kiosk if you can stomach looking at her smug face. What, you thought I was gonna cook you dinner? I cooked for one man for forty years, I'm retired.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| You're tough. | — | — | `food_hard` |
| Alright. | — | — | `hub` |

### `food_hard` · neutral

> Oh, shut up. I waited three hours in February frost for a tin of sprats when I was your age. You've got a kiosk thirty paces away.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I'll bring bread. | — | — | `hub` |

### `about_ivan` · neutral

> Ivan's thirty years old, no wife, pale as lard, never leaves that shop. I asked him what he's always watching on that screen and he muttered something about 'red pills.' Whatever that is, he needs a haircut, a priest, and a kick in the ass.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Fair. | — | — | `hub` |
| Does he fight? | — | — | `ivan_fight` |

### `ivan_fight` · worried

> Him? He'd pass out if you yelled at him. Although, you watch out for the quiet ones—my husband's cousin never said two words in his life, then one winter he took a hatchet to his neighbor's fence.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Understood. | — | — | `hub` |

### `about_olga` · neutral

> A drunken embarrassment. Divorced, pouring booze for degenerates in that filthy casino, owing money to that bloodsucker Barbu. Her poor mother died of shame before it even happened. At least she doesn't burn the tea, I'll give her that.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Noted. | — | — | `hub` |

### `about_lena` · neutral

> Lena. Almost thirty, no husband, no children, stomping around in men's pants talking about moving to France. France! Full of Arabs and rainbow flags, God forgive me. Still, she wipes her feet and keeps quiet, so don't wake her up after ten.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I'll keep it down. | — | — | `hub` |

### `clinic` · worried

> Don't even point at that godforsaken building. 'Planned Parenthood.' Right across from Saint Nicholas Church! They murder babies in there and hand out condoms to schoolgirls like it's candy. Whole town's going straight to hell for letting it stay open.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| It's just a health clinic, Nina. | — | — | `clinic_argue` |
| Have you ever been inside? | — | — | `clinic_inside` |
| Okay. | — | — | `hub` |

### `clinic_argue` · worried

> Lord have mercy, listen to you. Health! Killing unborn children is health now? Father Alexei says the West rotted everyone's brains and I'm looking right at the proof.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Okay, okay. | — | — | `hub` |

### `clinic_inside` · neutral

> Once, when my blood pressure spiked and the hospital didn't answer. That Turk behind the desk gave me tea in a little glass and called me 'auntie.' I'm not his damn auntie. I only went because I didn't want to die on the pavement.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Got it. | — | — | `hub` |

### `grisha` · happy

> Grisha... he came down every evening at seven, ate whatever I put on the table, never complained once. Forty years. A proper gentleman, not like the loudmouths around here. He served, you know. Never bragged about it either.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Sounds like you two were close. | — | — | `grisha_close` |
| Thanks, Nina. | — | — | `hub` |

### `grisha_close` · worried

> Watch your filthy mind. I'm a decent Orthodox widow and he was a respectful man. We ate soup and talked about the radio, nothing the Blessed Virgin couldn't sit and watch.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I didn't mean anything by it. | — | — | `hub` |

### `scared` · worried

> Christ Almighty, what's wrong with you? Your uncle would've boxed your ears for talking to me like that. Get out of my face! ...And bring the bread next time anyway, you little bastard.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I'm going. | — | — | end |

### `bye` · neutral

> Go on, then. And if you're carrying a gun like half the animals in this town, don't wave it near my pigeons.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Bye. | — | — | end |

### `kerosene` · neutral

> Kerosene? What for, you want to burn the block down? Oh, a lantern. Yes, I have kerosene. In your kitchen, behind the stove, for when the power goes. Which is Tuesdays. Since 1991, Tuesdays.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Can I have some? | — | — | `kerosene_price` |

### `kerosene_price` · neutral

> Nothing is free in this world except the sun, and they'd charge for that if they could. A loaf of bread. Real bread, not the sweet garbage Dusya bakes for the men.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Here. Bread. | item `bread` | takeItem `bread`, takeItem `signal_lantern`, giveItem `signal_lantern_full`, setFlag `lantern_filled` | `kerosene_done` |
| I'll come back. | — | — | `hub` |

### `kerosene_done` · happy

> Give that here, you'll spill it on your shoes. There. Wick trimmed, glass wiped. Kolya did this every night for the depot. Thirty years, and they gave him a clock that doesn't work.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Thank you, Nina. | — | — | `hub` |


## Dusya (`baker_dusya`)

File: `content/dialogue/baker_dusya.json` · Start: `greet`

### `greet` · happy

> Well hello, sweetheart! Fresh rye right out of the oven—well, mostly fresh, don't tell Nina. Oh, you're Grisha's heir, aren't you? Come closer, let me see you, the whole courtyard's been buzzing since morning.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| One loaf, please. | item `coin` | takeItem `coin`, giveItem `bread` | `sold` |
| Anything new on the square? | flag `valve_taken` | — | `tractor_gossip` |
| What are people saying? | — | — | `gossip` |
| Did you know Grisha? | — | — | `grisha` |
| Tell me about the wake. | — | — | `wake` |
| Goodbye. | — | — | end |

### `sold` · happy

> Here you go, hon, nice dark crust. If Babushka Nina asks, tell her I just pulled it off the rack—she comes over here squeezing every loaf like she's inspecting grenades, bless her miserable little heart.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `gossip` · neutral

> Oh, I hate gossip, hon, really, but everyone's saying you're either flipping Apartment 14 tomorrow or you're a spy like Grisha. Sergei swears you're undercover. Speaking of Sergei, you haven't been talking to Olga at the bar, have you?

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Why? What's going on with you and Sergei? | — | — | `sergei` |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `sergei` · happy

> Oh, honey, don't listen to that bitter drunk. Poor Olga really needs help, drinking on shift like that. Sergei was miserable. He walked right up to my window, looked me dead in the eyes, and asked me out. Only guy here who even washes his face!

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Nina says you stole him. | — | — | `sergei_nina` |
| Something else. | — | — | `hub` |

### `sergei_nina` · worried

> Nina hasn't had a man look twice at her since 1978, sweetheart, and she still buys her bread from me every Tuesday. If Olga wanted to keep a man who takes care of his jawline, maybe she shouldn't have smelled like cheap vodka by noon.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Fair enough. | — | — | `hub` |

### `grisha` · neutral

> Sweetest old customer I ever had, bless him. Bought two loaves every single morning—one dark rye, one white—for forty years, never argued over change once. Funny thing is, I never once saw him take a bite of bread.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Then who ate it? | — | — | `who` |
| Something else. | — | — | `hub` |

### `who` · neutral

> No idea, hon! Probably Nina's fat pigeons, or maybe he was feeding half the strays behind the station. Either way, his money was always good.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `wake` · neutral

> Day seven, seven o'clock right out in the courtyard. Nina's making soup and glaring at everybody, Ivan's dragging out his heavy chairs, and I'm baking the rolls, obviously. You're the heir, hon, people are gonna expect you to say a few words.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| What am I even supposed to say? | — | — | `say` |
| Something else. | — | — | `hub` |

### `say` · happy

> Oh, just smile and say he was a good man, sweetheart. Half the block thinks he was KGB and the other half thinks he ran numbers, so nobody's gonna fact-check you.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `hub` · neutral

> Need anything else, sweetheart? Fresh rolls are coming out in ten.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| One loaf, please. | item `coin` | takeItem `coin`, giveItem `bread` | `sold` |
| What's the gossip? | — | — | `gossip` |
| About you and Sergei. | — | — | `sergei` |
| Grisha. | — | — | `grisha` |
| The wake. | — | — | `wake` |
| Goodbye. | — | — | end |

### `tractor_gossip` · happy

> Oh, sweetheart, you missed it! Somebody took a piece off the tractor in the night. Nina says it was Ivan. I said, hon, Ivan can't lift a chair. Anyway, I didn't see a thing. I'm asleep by ten.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Huh. | — | — | `hub` |


## Olga (`olga_bar`)

File: `content/dialogue/bartender_olga.json` · Start: `greet`

### `greet` · happy

> Oooooh, well hey there! Fresh meat! C'mere, let me get a look at you—yeah, not bad at all, baby. Tables are in the back, blackjack, roulette, slots. Or pull up a stool with me and I'll pour you a 'tea.'

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Tea, please. | — | — | `tea` |
| How do I play? | — | — | `games_help` |
| Let's talk. | — | — | `hub` |
| I already had tea. | flag `olga_tea` | — | `tea_again` |
| Boris wants his stamp back. | flag `tea_debt_active` | — | `boris_stamp` |
| I'll come by later. | — | — | end |

### `tea` · happy

> Here you go, sweetheart, careful, it's hot. Threw a splash of vodka in there on the house—shut up, don't let that dried-up bitch in the back hear. And don't set it on the roulette felt or I gotta scrub it at two in the morning.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Thanks, Olga. | — | setFlag `olga_tea` | `hub` |
| Going to play. | — | setFlag `olga_tea` | end |

### `tea_again` · neutral

> Second one costs money, honey, what do I look like, your mom? ...Ah fuck it, you're cute, I'll pour half a glass. Just don't tell anybody.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Let me think. | — | — | `hub` |
| Alright. | — | — | end |

### `games_help` · neutral

> Rules are tacked up by the tables. Blackjack you try to hit twenty-one, roulette you throw your cash on a number and pray to Jesus. I had a system on red once, won four nights in a row. Then I lost my rent and my gold earrings.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Fair enough. | — | — | `hub` |
| What about limits? | — | — | `limits` |

### `limits` · neutral

> Limits? Shit, Madame'll take your shirt, your boots, and your dead uncle's teeth if you'll bet 'em. Seriously, babe, know when to walk away. Look at me.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Got it. | — | — | `hub` |
| What happened to you? | — | — | `debt` |

### `debt` · worried

> Got stupid on the slots after the divorce, ran up eleven grand with Madame Barbu. Now I'm pouring drinks here till I drop dead just to pay the fucking interest. Don't give me that sad face, honey, pour yourself another and lean closer.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| That's rough, Olga. | — | — | `hub` |

### `hub` · neutral

> What's on your mind, sugar? Talk fast, my glass is empty and my feet are killing me.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Who comes here? | — | — | `regulars` |
| Do you know Pavel? | — | — | `about_pavel` |
| Nina told me about your tea. | flag `nina_gossip` | — | `nina_tea` |
| Ivan keeps talking up his chairs. | flag `ivan_pitch` | — | `ivan_chairs` |
| What if someone starts shooting? | — | — | `violence` |
| Do you know Sergei, the mechanic? | — | — | `sergei` |
| I should go. | — | — | `bye` |

### `regulars` · neutral

> Factory guys, drunks, Boris hiding from his desk after five—oh, and the idiots who owe Madame money, sitting in the dark corner sweating. I don't bother with names anymore. You I'll remember though, cutie.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| That's a little creepy. | — | — | `regulars_eerie` |
| Good to know. | — | — | `hub` |

### `regulars_eerie` · happy

> Aw, lighten up, baby, it's a dive casino in Rîbniţa, not a monastery. Take a shot and loosen up.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Fair. | — | — | `hub` |

### `about_pavel` · happy

> Hahaha, Pavel! Walked in once, asked our closing hour, wrote it down, left. I said 'stay, baby, have a drink,' and he goes 'Alcohol impairs reaction time.' Total weirdo. Pretty broad shoulders though.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Sounds like him. | — | — | `hub` |

### `nina_tea` · neutral

> That old hag actually said something nice about me? Probably right after she told the whole block I'm a washed-up lush. Look, I'm drunk, yeah, mind your own damn business, Nina.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Her words, not mine. | — | — | `hub` |

### `ivan_chairs` · happy

> Oh yeah, his chairs are tanks, some drunk chucked one across the room last month and barely scuffed it. Poor Ivan though, guy's strung way too tight. I asked if he had a girlfriend and I swear he nearly pissed himself.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Good advertising. | — | — | `hub` |

### `violence` · neutral

> Somebody pulls a gun, I hit the floor behind the counter, grab the good bottle so it doesn't break, and wait till they leave. Happened twice last summer. Doesn't even ruin my buzz anymore.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Cool-headed. | — | — | `hub` |
| Understood. | — | — | end |

### `sergei` · worried

> Oh, fuck Sergei. Fifteen years I cooked for that asshole, washed the tractor grease out of his pants, and a year ago he drops me for Dusya! That dough-faced bitch from the bread kiosk! Told me I was 'holding back his looks' or some shit. Unbelievable.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I'm sorry, Olga. | — | — | `sergei_sorry` |
| He sounds like a piece of shit. | — | — | `sergei_ass` |

### `sergei_sorry` · neutral

> Ah, screw him, I don't need pity, I need another drink. ...Hey, you're kinda sweet, you know that? You seeing anybody? Because I get off shift at eleven.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Let's talk about something else. | — | — | `hub` |

### `sergei_ass` · happy

> Ha! Damn right he is! Forty-year-old grease monkey walking around like he's a movie star! Hey, I like you, baby. Next splash is free, just keep your voice down before Barbu docks me again.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Cheers. | — | — | `hub` |

### `bye` · happy

> Aw, leaving me already? Come back tonight, handsome, I get bored behind this counter.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Bye. | — | — | end |

### `boris_stamp` · happy

> Boris! Forty teas, baby. Forty. He sits at the end of my bar sweating into his collar going 'one more tea, for the nerves.' I'm holding that stamp till his tab's paid, sweetheart.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| He can't stamp anything without it. | — | — | `boris_stamp_rant` |
| Fair enough. | — | — | `hub` |

### `boris_stamp_rant` · worried

> Yeah, well, I can't pay Barbu without his forty teas, can I? You know what she charges me in interest? You know what Sergei left me with? A slot habit and his mother's fucking sofa.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| That's rough, Olga. | — | — | `boris_stamp_give` |

### `boris_stamp_give` · neutral

> ...Ugh. Fine. Take the damn thing, it's in the tip jar. If Barbu finds it back there she'll sell it to him at double. Tell Boris he owes me forty teas and an apology.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I'll tell him. | — | giveItem `municipal_stamp`, setFlag `got_stamp` | `hub` |


## Gleb (`caretaker_gleb`)

File: `content/dialogue/caretaker_gleb.json` · Start: `greet`

### `greet` · neutral

> Hmph. Somebody actually climbed up the hill. Scrape your boots off before you track clay onto my porch, I just swept. What do you want?

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I'm looking for Grisha Valkov's grave. | — | — | `grave` |
| Do you live out here? | — | — | `live` |
| Can I see the chapel? | — | — | `chapel` |
| Goodbye. | — | — | end |

### `grave` · neutral

> Which damn one? Guy's got three stones up here. One says 'magician' by my shed, one says 'chess master' over by the wall, and some little plain concrete slab down by the hedge. Three different flatbed trucks dumped 'em here last week.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Which one is actually him? | — | — | `which` |
| Something else. | — | — | `hub` |

### `which` · neutral

> Hell if I know, I didn't dig 'em back up to check. Those granite slabs weigh two hundred kilos apiece, busted my back moving 'em off the gravel. They all stay. I sweep around all three and call it a day.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| That doesn't make any sense. | — | — | `sense` |
| Something else. | — | — | `hub` |

### `sense` · happy

> Yeah, well, neither does half the bullshit going on down in town. At least up here nobody's yelling at me about permits or trying to sell me anything.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `live` · neutral

> Thirty years in that wooden shack. Pay's shit, roof leaks in November, nobody comes up here unless somebody died. Suits me fine. Got a woodstove and a jug of plum brandy, what else do I need.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `chapel` · neutral

> Padlocked. Key's on my belt. I unlock it for funerals, weddings, and when hail's big enough to crack a skull. You don't look dead or married, so it stays shut.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `hub` · neutral

> Still standing there? What else.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Grisha's graves. | — | — | `grave` |
| Your shack. | — | — | `live` |
| The chapel. | — | — | `chapel` |
| Goodbye. | — | — | end |


## Zhanna (`cashier_zhanna`)

File: `content/dialogue/cashier_zhanna.json` · Start: `greet`

### `greet` · neutral

> Tickets are window two. This is window one, enquiries. Yes? What is it?

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| When's the next train to Rîbniţa? | — | — | `times` |
| Do you get many people from Rîbniţa? | — | — | `provincials` |
| How long have you worked here? | — | — | `years` |
| Goodbye. | — | — | end |

### `times` · neutral

> Eight ten, fourteen forty, twenty-one oh five. It is written on the board behind you. In letters this big. Turn around.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `provincials` · neutral

> From Rîbniţa? Every day. You come up with one suitcase and a cousin's address on a cigarette packet, and you ask me where the Kremlin is. Out the door, down the street. It's red.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| There's a conductor at Central, Pavel... | — | — | `pavel` |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `pavel` · worried

> Pavel. Oh, God. He writes to me. Every Monday, typed. 'Dear Comrade Cashier, on the fourth the Express arrived at the Terminus four minutes behind the timetable.' I sell tickets. What do I do with that?

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Do you write back? | — | — | `pavel_back` |
| Something else. | — | — | `hub` |

### `pavel_back` · neutral

> No. They go in the drawer. Two hundred, maybe more. My sister says he's sweet on me. If he ever comes up here in person I'm calling the militia.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `years` · neutral

> Nineteen years. It's temporary. I have an application in at the Ministry across the square, second floor, the office with the plants. They told me any month now.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Any month now? | — | — | `file` |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `file` · worried

> Don't look at me like that. My file is on the desk, I've seen it. It has a paperclip on it now. It didn't have one before. That means somebody touched it.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `hub` · neutral

> What else? I don't have all day.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| When's the next train? | — | — | `times` |
| Do you get many people from Rîbniţa? | — | — | `provincials` |
| How long have you worked here? | — | — | `years` |
| Goodbye. | — | — | end |


## Madame Barbu (`casino_barbu`)

File: `content/dialogue/casino_barbu.json` · Start: `greet`

### `greet` · happy

> Shut the door behind you, I don't pay to heat the hallway. Ah—Grisha's heir. Same cheap coat, same lost look on your face. Stand there, don't lean on my desk. What do you want?

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| What ledger? | — | — | `ledger` |
| You knew Grisha? | — | — | `grisha` |
| Anything I can do for you? | — | — | `rules` |
| About the bet. I'd like to pay. | flag `heard_bet` | — | `pay` |
| I need the timetable in your ledger. | flag `mission_stamped_timetable_active` | setFlag `barbu_refused_timetable` | `timetable_no` |
| I'll be going. | — | — | end |

### `ledger` · neutral

> Read it yourself. 'Valkov, G. Wager: the 6:40 arrives on time once in his lifetime. Collateral: Apartment 14.' Witnessed, stamped, signed in ink. Then the old fool died before the train ever made it. Now the flat belongs to my balance sheet.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| That's absurd. | — | setFlag `heard_bet` | `absurd` |
| So the flat is yours? | — | setFlag `heard_bet` | `flat` |

### `absurd` · neutral

> Spare me. Broke people always start whining about fairness the second it's time to pay up. Nobody put a gun to his head to sign my book. Pay what's owed or get out of my office.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| So the flat is yours? | — | — | `flat` |
| Something else. | — | — | `hub` |

### `flat` · neutral

> I hold the lien. You want the deed clear, you've got three options: bring me the cash, win it off my tables—good luck with that—or somehow get that rusted-out train to the terminus on schedule. Until then, you're just keeping my wallpaper warm.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| The train doesn't even run. | — | — | `no_train` |
| Something else. | — | — | `hub` |

### `no_train` · happy

> Sounds like a you problem. Go work a shift at the cannery if you're desperate—there's money out there for anyone who isn't lazy. Half this town just wants to sit on their ass and complain they've got nothing.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `pay` · neutral

> Cash only, clean bills, counted before you step in here. I'm not sitting around watching you fish crumpled coins out of your pockets like a beggar.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `grisha` · neutral

> Grisha? Paid his losses without crying, I'll give him that. Completely zero ambition though. Lived forty years in a concrete box and didn't even try to own the building. Pathetic way to waste a life.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `rules` · neutral

> Maybe. Some idiot at roulette is screaming that the ball dropped on a color that doesn't exist. Normally I'd have him thrown in the alley, except he loses four hundred lei a week here. Go smooth it over so I don't lose a whale.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I'll look into it. | — | setFlag `house_rules_active` | `rules_yes` |
| Not today. | — | — | `hub` |

### `rules_yes` · happy

> Talk to the dealer, talk to Olga, and pull the house rulebook from Administration. That sweaty little rat Boris has it, he'll probably beg you for a form. And don't buy Olga a drink—she steals enough of my vodka already.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Of course. | — | — | `hub` |
| Goodbye. | — | — | end |

### `hub` · neutral

> Make it quick. Unless you're putting money on my desk, you're wasting my afternoon.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Tell me about the ledger. | — | — | `ledger` |
| Tell me about Grisha. | — | — | `grisha` |
| Any work? | — | — | `rules` |
| What's going on with Olga? | — | — | `olga` |
| How did you end up owning this place? | — | — | `bootstraps` |
| Goodbye. | — | — | end |

### `olga` · neutral

> Olga? She pissed away eleven thousand lei on my slots because she has the self-control of a stray dog. Now she works it off behind my bar for pennies. People act like I'm a monster—excuse me, did I force her to pull the lever?

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| That's pretty cold. | — | — | `hub` |
| Something else. | — | — | `hub` |

### `bootstraps` · happy

> One folding table and a rigged deck in a damp basement in '96. No husband, no rich daddy, no handouts. Everybody in town stood in the exact same mud—difference is I worked while they got drunk crying about the USSR.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Not everybody gets the same breaks. | — | — | `bootstraps_poor` |
| Impressive. | — | — | `hub` |

### `bootstraps_poor` · neutral

> Oh, god, save the socialist bullshit for Lena. People are poor because they're weak, lazy, and stupid with their money. Look out the window if you don't believe me. Now get out unless you brought cash.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |

### `timetable_no` · neutral

> That timetable is the terms of the wager. 'The 6:40 arrives on time.' On time according to what? According to that page. It stays stapled where Grisha put it. In my book, in my safe.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Pavel needs it to run the train. | — | — | `timetable_pavel` |
| Fine. | — | — | `hub` |

### `timetable_pavel` · happy

> Then Pavel can draw one with a ruler, he'd enjoy that. You want to win your flat back with my own evidence? Get out. And shut the door, I'm not heating the hallway.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Goodbye. | — | — | end |


## Clerk Boris (`clerk_boris`)

File: `content/dialogue/clerk_boris.json` · Start: `greet`

### `greet` · worried

> Oh—god, please tell me you took a ticket. Did you take a number? Okay, good, great, please hold onto it—not that I can stamp anything right now, I'm so sorry, please don't file a complaint with the ministry, I'm trying to fix it.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Why can't you stamp anything? | — | — | `why` |
| I need a timetable stamped. | — | — | `stamp` |
| Did you know Grisha Valkov? | — | — | `grisha` |
| Your stamp. And a timetable. | item `timetable`, flag `got_stamp` | takeItem `municipal_stamp`, takeItem `timetable`, giveItem `timetable_stamped`, setFlag `timetable_stamped`, setFlag `boris_stamp_back` | `stamped` |
| I got your stamp back. | item `municipal_stamp` | takeItem `municipal_stamp`, setFlag `boris_stamp_back` | `stamp_back` |
| I'll leave you to it. | — | — | end |

### `why` · worried

> Keep your voice down, please, if Gruzin hears me I'm dead. I don't have the municipal stamp. Olga at the casino bar took it off me last Thursday as collateral for my... my tea tab.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| A tea tab? | — | — | `tea` |
| Something else. | — | — | `hub` |

### `tea` · worried

> Yes! Forty cups of 'tea,' on paper, because if HR sees a bar tab on my record I lose my pension! Look, Madame Barbu yells at me, Pavel yells at me, I go in there after five to calm my nerves and Olga took my stamp till I pay!

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I'll sort it out with Olga. | — | setFlag `tea_debt_active` | `tea_yes` |
| That's your problem. | — | — | `hub` |

### `tea_yes` · happy

> Wait, seriously?! Oh, thank god—thank you so much! Please don't tell Madame Barbu it was missing, she'll have my ass in a sling. Just bring it back in a paper bag, okay? Nobody needs to know!

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| You're welcome. | — | — | `hub` |
| Goodbye. | — | — | end |

### `stamp` · worried

> Oh Jesus, another timetable? Pavel already came in here screaming about Form 9-A! Look, I literally cannot validate anything without the official blue ink stamp—if I just sign it in pen they'll audit me and dock three months' pay!

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Where is the stamp? | — | — | `why` |
| Something else. | — | — | `hub` |

### `grisha` · neutral

> Grisha Valkov? Honestly, best citizen in this whole town. Never yelled, always had exact change, filled out Form 12-B in neat block letters without missing a single box. I kept a photocopy in my desk drawer just to remind myself normal people exist.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `hub` · worried

> Yeah? What else? Please make it quick, my stomach is killing me.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| About the stamp. | — | — | `why` |
| About Grisha. | — | — | `grisha` |
| Goodbye. | — | — | end |

### `stamped` · worried

> Oh thank god, oh my god. A paper bag would've been nice, but okay, give it here. There. Form 9-A, blue ink, valid. I did not see where it came from. I mean it. I didn't see anything.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Thanks, Boris. | — | — | `hub` |
| It came from Barbu's safe. | — | — | `stamped_no` |

### `stamped_no` · worried

> No! No, no, no, don't tell me that, I can't know that, I have a pension! I stamped a timetable. People bring me timetables. Please leave before I remember your face.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Sorry. | — | — | end |

### `stamp_back` · happy

> My stamp! Oh, thank you, thank you, it even still has ink. Did she say anything? No, don't tell me. Bring me whatever needs stamping, I'll do it right now. No number.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I'll be back. | — | — | `hub` |


## Pavel (`conductor_pavel`)

File: `content/dialogue/conductor_pavel.json` · Start: `greet`

### `breakdown` · worried

> It did not break down. The governor valve cracked at kilometer four. That cast-iron valve cracks every spring between April fourth and April nineteenth due to thermal fatigue. The replacement has been backordered since 1981. Therefore the 6:40 cannot move.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Can it be fixed? | — | — | `breakdown_fix` |
| Never mind. | — | — | `greet` |

### `breakdown_fix` · neutral

> Yes. I am a conductor, not a mechanic, although I can operate a torque wrench if necessary. I will write a list of the three required parts. Return when you are prepared to work.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Fair enough. | — | — | `greet` |

### `greet` · neutral

> This is the station. State your business. If you are not purchasing transit or reporting an obstruction, stand behind the yellow line.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Your train broke down this morning. | flag `prologue_done` | setFlag `asked_pavel_train` | `breakdown` |
| I'm ready to work. | flag `asked_pavel_train` | setFlag `pavel_list` | `the_list` |
| About the list. | flag `pavel_list` | — | `the_list` |
| I brought a governor valve. | item `governor_valve` | takeItem `governor_valve`, setFlag `valve_fitted` | `valve_in` |
| I found a signal lantern. | item `signal_lantern` | — | `lantern_dry` |
| Here's the signal lantern. | item `signal_lantern_full` | takeItem `signal_lantern_full`, setFlag `lantern_fitted` | `lantern_in` |
| A stamped timetable. | item `timetable_stamped` | setFlag `timetable_filed` | `timetable_in` |
| How do I ride? | — | — | `how_ride` |
| Where does the train go? | — | — | `destinations` |
| Can we talk? | — | — | `hub` |
| Lena says hello. | flag `lena_quiet` | — | `lena_hello` |
| Sorry, I'm leaving. | — | — | end |

### `how_ride` · neutral

> Purchase a ticket at the exterior kiosk. Board only when the locomotive has reached zero kilometers per hour. Do not stand on the rails. A passenger stood on the rails in October 2023. I pulled him off by his collar. He was crying.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Got it. | — | setFlag `pavel_rules` | `hub` |
| How much? | — | — | `price` |

### `price` · neutral

> Fifteen lei. No discounts for students, pensioners, or relatives of railway employees. People make jokes about bargaining. I do not understand why they do that. The fare is printed on the sign.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Okay. | — | setFlag `pavel_rules` | `hub` |

### `destinations` · neutral

> Six stops. Central, Pressworks, Beach, Farm, Hillside Cemetery, Terminus. Forty-one minutes end to end at standard operating speed. Currently the speed is zero.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| What's at the farm? | — | — | `why_farm` |
| The beach, this time of year? | — | — | `beach` |
| What's at Pressworks? | — | — | `pressworks` |
| Clear. | — | — | `hub` |

### `why_farm` · happy

> The collective farm. Sergei works there. He is a very impressive mechanic. He can lift a tractor alternator with one hand and he never wears gloves. I bought the same steel-toe boots he wears. They give me blisters, which I do not mention to anyone.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| You really look up to him. | — | — | `sergei_fan` |
| Understood. | — | — | `hub` |

### `sergei_fan` · neutral

> He has strong posture and high confidence. Last Tuesday he walked up to a woman at the bread kiosk and spoke to her with zero hesitation. I observed from twelve meters away to study his shoulder alignment. He is a very cool man.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Okay, Pavel. | — | — | `hub` |

### `beach` · neutral

> The Dniester riverfront. In winter the water temperature is four degrees Celsius. I enter the water every Sunday at 07:00 for six minutes. Cold exposure increases masculine resilience. My lips turn blue, which is normal.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Okay. | — | — | `hub` |

### `pressworks` · neutral

> Can-pressing plant. Two hydraulic presses and three cranes. Eleven worker fingers have been amputated there since 1990. The foreman Tamara stares at her phone during operation. That is a safety violation. I have logged it.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Good to know. | — | — | `hub` |

### `hub` · neutral

> Do you have another question? I need to inspect the switches at the top of the hour.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Why are you so strict? | — | — | `strict` |
| What about Lena? | — | — | `about_lena` |
| And Olga, at the bar? | — | — | `about_olga` |
| Sergei asked for a wrench. | flag `sergei_needs_wrench` | — | `about_sergei` |
| I already know the rules. | flag `pavel_rules` | — | `knows_rules` |
| Do you ever take a day off? | — | — | `day_off` |
| I should go. | — | — | `bye` |

### `strict` · neutral

> I am not strict. If departure is 06:40 and the train departs at 06:41, that is an error of sixty seconds. Calling it 'strict' is inaccurate. It is arithmetic.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| That makes sense. | — | — | `hub` |
| That's a bit much. | — | — | `strict_hard` |

### `strict_hard` · neutral

> Sixty seconds across six stations equals six minutes. Multiplied by three hundred sixty-five days, that is thirty-six point five hours of wasted time per year. A serious man does not tolerate thirty-six point five hours of sloppiness.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Alright. | — | — | `hub` |

### `about_lena` · neutral

> Lena Moraru. Ticket clerk. Her handwriting is legible and her cash drawer always balances. However, she was late four times this year: one minute, one minute, two minutes, and one minute. I documented all four instances.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I won't tell her. | — | — | `hub` |

### `lena_hello` · neutral

> Acknowledged. That is inefficient. She was in this building at 05:00 this morning and sat four meters from my desk. Why did she route a greeting through a third party?

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I'll tell her you got it. | — | — | `hub` |
| It's just a friendly gesture, Pavel. | — | — | `lena_cruel` |

### `lena_cruel` · worried

> I am not being unfriendly. I said 'acknowledged.' People keep telling me I missed a joke or a tone. There was no joke. She said hello and I confirmed receipt.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Understood. | — | — | `hub` |

### `about_olga` · neutral

> I went in once to log their closing hour for noise complaints. She told me to sit and have a drink. I stated that alcohol lowers testosterone and slows reflexes, then left. She laughed. I did not tell a joke.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Fair. | — | — | `hub` |

### `about_sergei` · happy

> Tell Sergei hello from me. Also remind him not to leave tools on the trackbed. In 2019 the 6:40 flattened his wrench. I kept it in lost property. Even crushed flat, you can tell he chooses heavy, manly tools. Unlike Ivan.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I'll warn him. | — | — | `hub` |

### `knows_rules` · happy

> Good. Ninety-four percent of passengers do not read the posted regulations. You are in the remaining six percent. I respect discipline.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I try. | — | — | `hub` |

### `day_off` · neutral

> No. I have not taken a sick day in eleven years. My father ran this depot for thirty-two years and only stayed home when he broke his collarbone. Real men do not complain about exhaustion. I drink black tea and stand straight.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Doesn't that get lonely? | — | — | `day_off_lonely` |
| Respect. | — | — | `hub` |

### `day_off_lonely` · worried

> No. Sometimes Sergei nods at me when he comes in from the farm. That is sufficient social contact for a man.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Okay, Pavel. | — | — | `hub` |

### `bye` · neutral

> Do not obstruct the threshold. Move along.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Leaving. | — | — | end |

### `the_list` · neutral

> Three items. One: a governor valve for the engine. Two: a signal lantern, because this line has had no working signal since 2004. Three: an official timetable, stamped. The 6:40 does not depart without all three.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Where do I get a valve? | — | — | `list_valve` |
| A signal lantern? | — | — | `list_lantern` |
| Which timetable? | — | — | `list_timetable` |
| I'll get started. | — | — | end |

### `list_valve` · neutral

> The spare has been on order since 1981. I telephone the depot in Tiraspol on the first Monday of every month. Ivan at the furniture shop owns wrenches. He once told me he understands engines. I did not ask a follow-up question.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| And the rest of the list? | — | — | `the_list` |
| Got it. | — | — | end |

### `list_lantern` · neutral

> The last lantern was reported missing in March 2004. Everything left on this line goes to Lost Property in the depot. Lena is responsible for that office. She is never at it. I have documented this.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| And the rest of the list? | — | — | `the_list` |
| Got it. | — | — | end |

### `list_timetable` · worried

> One official copy remains. Grisha stapled it into Madame Barbu's ledger for his wager. I asked her for it three times. Form 9-A also requires Clerk Boris's blue stamp. Black ink is not accepted.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| And the rest of the list? | — | — | `the_list` |
| Got it. | — | — | end |

### `valve_in` · happy

> GV-1 governor valve. Cast iron. This is from the monument tractor. The tractor waited seven years for spare parts and never received any, so this valve has never been used. It is in excellent condition.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Will it fit? | — | — | `valve_fit` |
| Good. | — | — | `hub` |

### `valve_fit` · neutral

> The bolt pattern is identical. I will install it tonight with a torque wrench. I have also logged that the railway owes the town one tractor valve, to be returned on receipt of the spare.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Good. | — | — | `hub` |

### `lantern_dry` · neutral

> The tank is empty. An empty lantern is not a signal. Fill it with kerosene. Not diesel. Diesel smokes, the smoke coats the lens, and a driver cannot tell a brown signal from a dirty window.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I'll find kerosene. | — | — | `hub` |

### `lantern_in` · happy

> Red lens, intact. Wick trimmed. Kerosene, not diesel. This is the first working signal on the Rîbniţa line since March 2004. I will hang it at the end of the platform at 06:00.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Good. | — | — | `hub` |

### `timetable_in` · neutral

> Blue stamp. Form 9-A. Valid. I will copy it by hand tonight and post the copy on the platform. Keep the original. Customs at the Terminus will ask to see it, and they do not accept copies.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Don't you want to know where it's from? | — | — | `timetable_where` |
| Good. | — | — | `hub` |

### `timetable_where` · neutral

> No. It is stamped. Where a stamped document came from is the responsibility of the clerk who stamped it.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Fair enough. | — | — | `hub` |


## Joffery Hopstein (`epstein_island`)

File: `content/dialogue/epstein_island.json` · Start: `greet`

### `greet` · neutral

> Hey, hello. Nobody wanders all the way over to the east side by accident, so I figure you're either lost or you're curious. I love curious people—curiosity's the best thing a young person can have. Can I get you water, tea, anything?

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| What can you help with? | — | — | `offer` |
| Who are you? | — | — | `who` |
| Let's talk. | — | — | `hub` |
| I left it where you said. | item `sealed_parcel` | takeItem `sealed_parcel`, giveItem `coin`, setFlag `epstein_job_complete` | `job_done` |
| I opened it. | item `sealed_parcel` | takeItem `sealed_parcel`, setFlag `epstein_job_failed` | `job_opened` |
| Goodbye. | — | — | end |

### `offer` · happy

> Look, I put people in rooms together. Money, science, introductions, whatever gets somebody ahead. I've mentored tons of bright young kids, paid tuition, flew 'em places. People love twisting that stuff, it's exhausting.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I'm interested. | — | setFlag `epstein_pitch` | `hub` |
| That's pretty vague. | — | — | `vague` |

### `vague` · neutral

> Well, yeah, you don't put everything in an email, right? That's how idiots get indicted. Tell me what you actually want and we'll figure something out, no big deal.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Alright. | — | — | `hub` |

### `who` · neutral

> Retired financier, former philanthropist—everybody got real uptight about taking my checks. Used to split time between 71st Street, Palm Beach, New Mexico, the island. Now I've got a porch in Moldova. Worse weather, zero paparazzi.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| People say you died in prison. | — | — | `faked_death` |
| Why Moldova? | — | — | `moldova` |
| Got it. | — | — | `hub` |

### `faked_death` · happy

> Haha, yeah, sure, both guards fell asleep at the exact same minute and both hallway cameras broke on the same night. Come on. Use your head. A lot of very nervous billionaires wanted that trial cancelled, so we worked something out.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| How did that work? | — | — | `how_escape` |
| So you're hiding out here. | — | — | `hiding` |
| I see. | — | — | `hub` |

### `how_escape` · neutral

> You have enough photos of enough important guys in bad situations, doors just magically unlock. Some paperwork, a private charter out of Teterboro, a car from Chişinău. Honestly wasn't even that stressful once we cleared customs.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| And now Moldova. | — | — | `moldova` |
| Understood. | — | — | `hub` |

### `hiding` · neutral

> I wouldn't say hiding. I'm taking a break. Half the people here don't read English and the other half think the FBI's a hoax anyway. Very relaxing.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Fair enough. | — | — | `hub` |

### `moldova` · neutral

> Zero extradition headaches, cheap real estate, nobody's digging through your trash looking for flight logs. Only downside is trying to find a decent massage therapist out here. People are so weirdly suspicious.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| What do you do for fun? | — | — | `music` |
| You could have gone anywhere. | — | — | `anywhere` |
| Makes sense. | — | — | `hub` |

### `anywhere` · neutral

> Sure, Dubai, Tel Aviv, whatever—too many journalists hanging around hotel lobbies. Nobody's sending a New York Times reporter to Rîbniţa, Moldova. Place isn't even on half the maps.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Got it. | — | — | `hub` |

### `music` · happy

> Been listening to a lot of music lately. Drake, some sombr. Nice vibe, chill, nothing too aggressive. Put it on in the evening when I have people stop by—keeps the mood relaxed.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Drake? | — | — | `drake` |
| Sombr? | — | — | `sombr` |
| Not what I pictured. | — | — | `music_unexpected` |

### `drake` · happy

> Yeah, huge Drake guy. Honestly I feel for him—you text one or two younger people giving career advice and suddenly the whole internet acts like you're a monster. Total witch hunt.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Right. | — | — | `hub` |

### `sombr` · happy

> Oh yeah, super talented kid. Very young, very fresh energy. I always try to stay plugged into what the younger crowd is listening to, keeps you sharp.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Okay. | — | — | `hub` |

### `music_unexpected` · neutral

> Everybody assumes rich guys just sit around listening to Mozart. No, man, you gotta play what your guests actually like, otherwise it gets stiff.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Got it. | — | — | `hub` |

### `hub` · neutral

> What else? Don't rush off, I've got nothing on the calendar all week.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Who did you used to know? | — | — | `important_people` |
| About that job. | flag `epstein_pitch` | — | `job_offer` |
| What's on the island? | flag `epstein_pitch` | — | `island` |
| I should go. | — | — | `bye` |

### `island` · happy

> Little Saint James? Beautiful spot, man. Sun, turquoise water, private dock, Harvard physicists debating string theory over lunch, a couple royals, terrific massages. People made up all this wild crap about it—really it was just a very exclusive salon.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I see. | — | — | `hub` |

### `important_people` · neutral

> Presidents, hedge fund guys, Nobel laureates, princes—you name it, they were eating at my dining table and asking me for tax advice. Hilarious watching all of 'em go on CNN pretending they barely met me at one cocktail party.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Trump? | — | — | `trump` |
| Musk? | — | — | `musk` |
| Never mind. | — | — | `hub` |

### `trump` · neutral

> Donald? We were inseparable for ten years in Palm Beach. Loud guy, nightmare to do real estate with. We blew up over a mansion bid and stopped talking. Now he tells press he kicked me out of Mar-a-Lago on principle, yeah right.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| That's all? | — | — | `trump_more` |
| Alright. | — | — | `hub` |

### `trump_more` · neutral

> Look, I'm not getting into details, I like breathing. Just funny how short his memory gets when a camera's on.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Got it. | — | — | `hub` |

### `musk` · happy

> Hahaha, Elon. Jesus, that guy was pathetic. Emailing me every three months begging to come to the island—'which night is the wildest party?'—like some dorky transfer student trying to get into a frat. I kept blowing him off.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Why not? | — | — | `musk_why` |
| He was that desperate? | — | — | `musk_desperate` |
| I saw the files. | — | — | `musk_files` |
| Understood. | — | — | `hub` |

### `musk_why` · neutral

> Bad vibe, man. Total try-hard. You bring a guy like that to a private dinner and he kills the whole room talking about Mars for two hours.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Clear. | — | — | `hub` |

### `musk_desperate` · neutral

> Oh, nonstop. 'Can I fly down Thursday?' 'Who's gonna be there?' 'Is there room on the jet?' Honestly gave me secondhand embarrassment. Guy's worth two hundred billion and still couldn't get on my guest list.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Got it. | — | — | `hub` |

### `musk_files` · neutral

> Then you saw the emails yourself! Everybody's in those files, man, half of Manhattan is in my Rolodex. Doesn't prove shit unless somebody was dumb enough to take pictures.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Alright. | — | — | `hub` |

### `job_offer` · neutral

> Super simple errand. I need a sealed parcel moved from point A to point B. Don't peek inside, don't chat about it at the bar. You handle it clean and you'll see I take very good care of people who help me out.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| What's inside? | — | — | `job_contents` |
| How much? | — | — | `job_pay` |
| I'll do it. | — | setFlag `epstein_job_active`, giveItem `sealed_parcel` | `job_accept` |
| No thanks. | — | — | `hub` |

### `job_contents` · neutral

> Documents. Maybe a thumb drive. Point is, it's none of your business and you're way better off not knowing. Break the seal and we're done—and trust me, you want to stay on my good side.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Understood. | — | setFlag `epstein_job_active`, giveItem `sealed_parcel` | `job_accept` |
| Then no. | — | — | `hub` |

### `job_pay` · neutral

> One coin up front, second coin when you get back. Or owe me a favor instead—honestly, my favors are worth way more than pocket change.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I'll take the coin. | — | setFlag `epstein_job_active`, giveItem `sealed_parcel`, giveItem `coin` | `job_accept` |
| A favor is fine. | — | setFlag `epstein_job_active`, giveItem `sealed_parcel` | `job_accept` |

### `job_accept` · neutral

> Great. Pick it up by the station kiosk, drop it on the courtyard bench, and just keep walking—don't rubberneck to see who grabs it. Then come back here.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I'll be back. | — | — | end |

### `job_done` · happy

> Clean job, seal's untouched—knew I liked your face. Here's your second coin. Stop by anytime, seriously, I'm always looking for reliable people who know how to keep quiet.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Thanks. | — | — | end |

### `job_opened` · worried

> You broke the seal? Jesus, I thought you were smarter than that. Get off my porch and forget we ever talked. Whatever you think you saw, keep your fucking mouth shut—I still have attorneys on retainer in four countries.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Alright. | — | — | end |

### `bye` · neutral

> See you around. Swing back whenever—bring friends if you want.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Bye. | — | — | end |


## Foreman Tamara (`foreman_tamara`)

File: `content/dialogue/foreman_tamara.json` · Start: `greet`

### `greet` · neutral

> Hey, no hard hat, stay behind the yellow line. Sorry, give me one second... okay, yeah, what do you need?

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| The 6:40 runs on a tractor valve now. | — | — | `valve` |
| Did you know Grisha Valkov? | — | — | `grisha` |
| Any work going? | — | — | `work` |
| Slow day? | — | — | `phone` |
| Goodbye. | — | — | end |

### `valve` · happy

> Wait, a tractor valve? On the actual train? Okay diva, I love that for you. If it cracks, bring it down here and I'll stamp a real one on Press Two—honestly better than letting Sergei touch it.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `work` · neutral

> Shifts start at six, wear heavy boots, keep your hands out of the crimper. It's easy once you get the rhythm, just dead boring. Half the guys on the line are basically NPCs, nobody talks, I just keep an earbud in till five.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `grisha` · happy

> Oh, Grisha? Yeah, he wandered onto the floor once, didn't say a word, jammed a teaspoon into the belt gearbox, and somehow fixed it. Weird old guy, honestly kinda respected it. Way more interesting than anybody else around here.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| You don't like the crowd in town? | — | — | `hinge` |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `phone` · happy

> No because literally what else is there to look at in here, gray walls and fish cans? Just trying to find this old archive jacket on Pinterest—actual ballhog stuff, not mall crap. Once a brand hits TikTok it's ruined anyway.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| What's the dating scene like out here? | — | — | `hinge` |
| Something else. | — | — | `hub` |

### `hinge` · worried

> Bleak, honestly. Every guy on Hinge out here is holding a fish or flexing in a dirty bathroom mirror, completely botted. That clinic guy Peter popped up in a red fez with a climbing prompt—I sent him 'okay diva' and unmatched. Like, be serious.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Rough scene. | — | — | `hub` |
| Goodbye. | — | — | end |

### `hub` · neutral

> Yeah? Anything else? Press Two's about to cycle.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| The valve. | — | — | `valve` |
| Work. | — | — | `work` |
| Grisha. | — | — | `grisha` |
| Slow day? | — | — | `phone` |
| Hinge. | — | — | `hinge` |
| Goodbye. | — | — | end |


## Valera (`guard_valera`)

File: `content/dialogue/guard_valera.json` · Start: `greet`

### `greet` · neutral

> Whoa, whoa, hold up, man! Stop right there! Papers! You got documents on you? No? Look, here's the thing, bro, I don't even want to hassle you, just pull something out of your pocket so I can say I checked.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Show you what? | — | — | `present` |
| What are you guarding out here? | — | — | `guarding` |
| Did you know Grisha Valkov? | — | — | `grisha` |
| I'll head back. | — | — | end |

### `present` · neutral

> Literally anything, dude. A ticket, a spoon, a knife, I don't give a fuck. Some soft desk jockey in Chişinău wrote I have to 'inspect an item.' I don't make the rules, I just sit here hoping somebody tries me so I can throw hands.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I have a spoon, actually. | — | — | `spoon` |
| Something else. | — | — | `hub` |

### `spoon` · happy

> A fucking spoon? Haha, alright, man, I can respect that. Your crazy old uncle used to flash a spoon at me every Sunday just to bust my balls. Go on, walk past. Ain't shit out there except weeds and stray dogs anyway.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `guarding` · worried

> Here's the thing, man, this used to be the border, then the politicians moved it twice and didn't tell anybody because politicians are spineless parasites. Now I guard empty dirt. Gate goes up by itself at night, probably government drone shit.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `grisha` · happy

> Grisha? Crazy old bastard, I liked him. Everybody in this town is soft as baby shit, crying on their phones. Grisha walked up every Sunday, told me to my face he was a spy, and dared me to arrest him. Dude had balls, man.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `pigeons` · neutral

> Yeah, that crazy babushka's pigeons land on my booth with little notes on their legs. I read 'em out loud cuz I'm bored out of my mind out here. Half of it's her raging about modern men being pussies. Honestly, she's got a point.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `hub` · neutral

> What else, bro? Spit it out, I've been staring at this rusted gate for nine hours and I'm about ready to spar a tree.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| What are you guarding? | — | — | `guarding` |
| About Grisha. | — | — | `grisha` |
| Those pigeons. | — | — | `pigeons` |
| Goodbye. | — | — | end |


## Rustam (`host_rustam`)

File: `content/dialogue/host_rustam.json` · Start: `greet`

### `greet` · neutral

> Welcome, brother. Troika. Tables are open, bar is open, gents' toilet is broken. Go to the ladies', nobody cares after midnight.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Who runs this place? | — | — | `runs` |
| Any advice for the tables? | — | — | `advice` |
| You look like you used to lift. | — | — | `lift` |
| I'm from Rîbniţa. | — | — | `ribnita` |
| Goodbye. | — | — | end |

### `runs` · neutral

> I run it. Owner lives in Cyprus. Once a month he sends a man, the man counts the money, the man flies home. Very good arrangement. Nobody bothers me.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `advice` · neutral

> Don't drink at the roulette. You win something big, you take it and you go home to bed. People stay. Everybody stays. Then at five in the morning I'm carrying them out to a taxi.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `lift` · worried

> Seoul, eighty-eight. Hundred and ten kilos. Fourth place. The Bulgarian took bronze, and the Bulgarian was full of horse medicine. Everybody knew. Nobody did nothing.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| That's rough. | — | — | `lift_more` |
| Something else. | — | — | `hub` |

### `lift_more` · neutral

> I still have his name on a paper in my wallet. Not for anything. Just I have it.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `ribnita` · happy

> Rîbniţa! Then you know Madame Barbu. Ninety-four, she dealt blackjack here, that table there. Best hands I ever saw. Then one night she's gone, with eleven of my regulars and the red book.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| The red book? | — | — | `redbook` |
| Something else. | — | — | `hub` |

### `redbook` · neutral

> Who owes, how much, since when. She went home and opened her own place with my book. I respect it. She comes back here, I break her fingers. But I respect it.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `hub` · neutral

> What else, brother?

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Who runs this place? | — | — | `runs` |
| Any advice for the tables? | — | — | `advice` |
| You look like you used to lift. | — | — | `lift` |
| Goodbye. | — | — | end |


## Mitya (`lifeguard_mitya`)

File: `content/dialogue/lifeguard_mitya.json` · Start: `greet`

### `greet` · worried

> HEY! Back away from the bank! Oh—okay, sorry, sorry, thought your ankle rolled. You'd be amazed how fast someone goes headfirst into cold shallow water and blacks out. Did you eat within the last thirty minutes?

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| You look stressed out. | — | — | `lantern` |
| Did you know Grisha Valkov? | — | — | `grisha` |
| How's the water today? | — | — | `water` |
| Goodbye. | — | — | end |

### `lantern` · worried

> I'm losing my shit here! A massive goddamn seagull swooped right off the railing, yanked my regulation whistle off my lanyard, and flew to the pier! How do I keep beach discipline without a whistle?! My voice cracks when I yell!

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I'll get it back for you. | — | setFlag `mitya_whistle_lost` | `lantern_yes` |
| Something else. | — | — | `hub` |

### `lantern_yes` · happy

> Oh thank god, seriously, watch your footing on the wet planks, don't run! If you pull that whistle off that feathery bastard I swear I will write you a personal commendation for the municipal safety log!

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `water` · neutral

> Fourteen degrees, mean current off the sandbar, zero visibility. Everybody treats the Dniester like a kiddie pool till they cramp up and go under. Only lunatic swimming now is Pavel on Sundays, and he won't wear a float.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `grisha` · worried

> Don't get me started on Grisha, gave me gray hairs! Showed up at 6:40 every morning, swam straight past the safety buoy, waved at me like a maniac, and vanished before I could untie the rowboat. Drove me insane!

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `hub` · neutral

> Yeah, talk to me, just don't block my sightline to the pier! Eyes on the water, always!

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| The whistle. | — | — | `lantern` |
| The water. | — | — | `water` |
| Grisha. | — | — | `grisha` |
| Goodbye. | — | — | end |


## Sergei (`mechanic_sergei`)

File: `content/dialogue/mechanic_sergei.json` · Start: `greet`

### `greet` · neutral

> Yeah? Watch where you're stepping, I've got a whole Belarus tractor torn down here. Don't stand in my light either, I'm working. You here to help or just staring?

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I can help. | — | — | `help` |
| Just walking around. | — | — | `walking` |
| Let's talk. | — | — | `hub` |
| I brought a wrench. | item `wrench` | takeItem `wrench`, setFlag `helped_sergei` | `wrench_thanks` |
| I already brought you a wrench. | flag `helped_sergei` | — | `already_helped` |
| I'll go. | — | — | end |

### `help` · neutral

> Good, finally somebody useful. I need a heavy adjustable wrench. Mine disappeared—some jealous bastard probably stole it. Grip strength only gets you so far on a rusted bolt.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I'll find one. | — | setFlag `sergei_needs_wrench` | `help_hint` |
| Here you go. | item `wrench` | takeItem `wrench`, setFlag `helped_sergei` | `wrench_thanks` |
| Not now. | — | — | `hub` |

### `help_hint` · neutral

> Hit up Ivan at the furniture shop. He'll whine that he doesn't sell tools, don't buy it, he's got a whole drawer in back. Poor kid's completely non-NT, sits in the dark all day with zero frame and wonders why women cross the street when he walks by.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I'll go. | — | — | end |
| One more thing. | — | — | `hub` |

### `walking` · neutral

> Walk wherever you want, just stay off my parts tarp. Step on a bolt and bust your ass, I'm not carrying you back to town.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I'll be careful. | — | — | `hub` |
| Alright. | — | — | end |

### `wrench_thanks` · happy

> Fuck yeah, that's what I'm talking about. Watch, I'll have this diesel purring in ten minutes—any other clown in this oblast would burn half a day on it. Here, take a coin. Go buy yourself some decent skincare or whatever.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Thanks. | — | giveItem `coin` | `hub` |
| Keep the money. | — | — | `no_coin` |

### `no_coin` · neutral

> Alright, high-trust move, I respect it. Swing by whenever you want. Most guys in this town don't have the nerve to hang around me—makes 'em look bad by comparison.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I will. | — | — | `hub` |

### `already_helped` · happy

> Yeah, I remember, I've got it right on the bench. Good steel. You actually come through, unlike half the jestering losers in town.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Glad to hear it. | — | — | `hub` |
| Bye. | — | — | end |

### `hub` · neutral

> Yeah, go ahead, talk while I wrench. And stop slouching, man, fix your neck posture or you're gonna ruin your jawline.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| What are you fixing? | — | — | `fixing` |
| About the train. | — | — | `train` |
| What do you think of Pavel? | — | — | `about_pavel` |
| Why live out here and not in town? | — | — | `town` |
| Where do I get a wrench? | flag `sergei_needs_wrench` | — | `help_hint` |
| I already gave you the wrench. | flag `helped_sergei` | — | `already_helped` |
| I heard about you and Olga. | — | — | `olga` |
| I should go. | — | — | `bye` |

### `fixing` · neutral

> Everything in Rîbniţa that runs on fuel or steel. Tractors, pumps, half the Ladas in the courtyard. Swapped a whole hitch yesterday in twenty minutes without even sweating. Guys call me when they can't hack it.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I see. | — | — | `hub` |
| Does stuff break a lot? | — | — | `breaks` |

### `breaks` · neutral

> Every damn day. Nobody maintains shit—machines or their own bodies. Look at the men around here, beer guts at thirty, mouths hanging open. Me? Hard chew gum two hours a day, cold water on the face, heavy lifting. Built different.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Right. | — | — | `hub` |

### `train` · neutral

> The 6:40? Hand me the keys for forty-eight hours and that thing'd run like a Swiss watch. Pavel's all wrapped up in 'certified parts' and paperwork. Dude, I could machine a governor valve out of scrap iron before breakfast.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I get it. | — | — | `hub` |

### `about_pavel` · happy

> Pavel's totally non-NT, obviously, guy's got zero game and talks like a manual, but hey—he knows a real man when he sees one. Always watching how I stand, bought the same boots as me. Kinda weird, honestly, but I don't blame him.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| He told me about a wrench on the tracks. | flag `pavel_rules` | — | `pavel_track` |
| Fair. | — | — | `hub` |

### `pavel_track` · worried

> Jesus, he's still talking about that? One time! I set a wrench down for thirty seconds to go cold approach some girl waiting for the bus, train rolled over it. Guy's got autism-level memory for the wrong shit.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Lesson learned. | — | — | `hub` |

### `town` · neutral

> Town's full of broke gossips and low-energy guys standing around drinking kvass. Out here I've got space, iron, fresh air. Only time I head in is for parts or to see Dusya.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Same here. | — | — | `hub` |
| So you still go into town sometimes. | — | — | `need_town` |

### `need_town` · happy

> Yeah, gotta hit the bread kiosk. Straight cold approached Dusya right through the service window—no jestering, no pathetic small talk, just eye contact and confidence. Worked instantly. Guys like Ivan could study me for ten years and still strike out.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Got it. | — | — | `hub` |

### `olga` · neutral

> Olga? Come on, look at her and look at me. Hammered by lunchtime, dumping her pay into slots, completely let herself go. I'm ascending every year and she's tanking my looksmatch. Dusya actually respects a guy who puts in the work.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| You cheated on her. | — | — | `olga_cheat` |
| Okay. | — | — | `hub` |

### `olga_cheat` · worried

> Oh, don't start that moralizing shit. Things overlapped by a couple months, big fucking deal. When a guy levels up and his wife turns into a barfly, what's he supposed to do, stay miserable to be polite? Be real.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I doubt that's how she sees it. | — | — | `hub` |
| Whatever you say. | — | — | `hub` |

### `bye` · neutral

> Later. Keep your tongue on the roof of your mouth, man, trust me on that one.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Will do. | — | — | end |


## Lena (`neighbor_lena`)

File: `content/dialogue/neighbor_lena.json` · Start: `greet`

### `greet` · neutral

> Oh, hey. You're the new neighbor, right? Sorry, I just dragged myself off shift, I'm dead on my feet. What's up? Keep your voice down a little if you can, these walls don't block shit.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I'll keep it quiet after ten. | — | — | `quiet_deal` |
| How are you holding up? | — | — | `how_are` |
| Got a minute? | — | — | `hub` |
| Pavel's yelling again? | flag `pavel_rules` | — | `pavel_yell` |
| Is Lost Property your desk? | flag `mission_signal_lantern_active` | — | `lost_desk` |
| I'll let you rest. | — | — | end |

### `quiet_deal` · happy

> God, thank you. Seriously. I hate being the nagging neighbor, I just have to be up at four-thirty every morning and if I lose another hour of sleep I'm actually gonna lose my mind.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Got it. | — | setFlag `lena_quiet` | `hub` |
| Have a good shift. | — | setFlag `lena_quiet` | end |

### `how_are` · worried

> Honestly? Like shit. People have been screaming at me through the ticket glass all week because the train's dead, like I went out to the field and broke the valve myself. I just want to lie face down on the rug.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Can I bring you anything? Sugar? | — | — | `sugar` |
| That sounds rough. | — | — | `hub` |

### `sugar` · happy

> Aw, really? Thanks, that's actually really nice of you. Wait—still no hammering furniture at midnight though, okay? I'm serious.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Deal. | — | — | `hub` |

### `hub` · neutral

> Yeah, what's up? Sorry if I zone out, I had two coffees and zero actual food today.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Where do you work? | — | — | `job` |
| What's Pavel like? | — | — | `about_pavel` |
| What's the deal with Nina? | — | — | `about_nina` |
| What's the deal with my apartment? | — | — | `apartment` |
| I've been keeping it quiet. | flag `lena_quiet` | — | `quiet_ok` |
| You don't seem like you love it here. | — | — | `france` |
| Do you know Ivan, from the furniture shop? | — | — | `ivan` |
| I should go. | — | — | `bye` |

### `job` · neutral

> Ticket window at the station. Seven fucking years of handing out paper stubs, getting yelled at by commuters, and listening to Pavel recite regulations. I got a literature degree for this. Awesome.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| That's rough. | — | — | `hub` |
| Want me to pass anything on to him? | — | — | `message` |

### `message` · neutral

> Tell him showing up at 5:01 isn't a felony. He won't get it, he'll just blink at you and quote page twelve of the manual, but at least I'll know somebody said it.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I'll tell him. | — | setFlag `lena_quiet` | `hub` |

### `about_pavel` · neutral

> Pavel's weird, man. I don't think he's cruel, his brain just runs on train timetables. Writes me up for being sixty seconds late, then holds an umbrella over me in the rain without saying a word. Drives me nuts.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Sounds right. | — | — | `hub` |

### `pavel_yell` · worried

> Yeah, I can hear him through the plexiglass all morning. He doesn't even curse, he just barks out exact times at maximum volume. My head's still pounding.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Hang in there. | — | — | `hub` |
| Maybe get a drink at Olga's? | — | — | `olga_suggest` |

### `olga_suggest` · happy

> God, maybe. Olga pours way too heavy and she'll rant about Sergei for forty minutes, but honestly? After today, getting half-drunk in a dark room sounds amazing.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Go for it. | — | — | `hub` |

### `about_nina` · worried

> Nina's exhausting. Every day it's 'why aren't you married' or some rant about immigrants or the clinic. She called Peter 'the Turk' right in front of me yesterday. Bring her bread if you want peace, just don't engage.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I'll remember. | — | — | `hub` |

### `apartment` · neutral

> It's fine, honestly, better than half the block. Grisha kept it tidy. You can buy furniture from Ivan if you want—just please don't drag a dresser across the floorboards at three a.m.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Is Ivan's stuff any good? | — | — | `ivan_quiet` |
| Okay. | — | — | `hub` |

### `ivan_quiet` · neutral

> The furniture's solid, just heavy as hell. You drop a table on the stairwell and the whole building shakes.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I'll be careful. | — | — | `hub` |

### `quiet_ok` · happy

> Yeah, I noticed! Seriously, thank you. First time I've slept through the night in months.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I try. | — | — | `hub` |

### `france` · worried

> I hate this town. Sorry, I know you just got here, I'm just so fucking done with Rîbniţa. I've been studying French for two years and putting every spare lei in a jar so I can get to Lyon. Every time I get close, the boiler dies or rent jumps.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Why Lyon? | — | — | `france_why` |
| You'll make it out. | — | — | `hub` |

### `france_why` · happy

> I don't know, a college friend moved there and says you can just walk around, sit at a cafe, read a book, and nobody's up your ass about church or marriage or 1983. Just somewhere normal, you know?

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I hope you get there. | — | — | `hub` |

### `ivan` · worried

> Ugh, Ivan. I try not to judge, he's probably just lonely, right? Except he stares at me through his shop window every day when I walk home. He knows my shift times and I never told him. I take the back alley now, creeps me the fuck out.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Don't blame you. | — | — | `hub` |

### `bye` · neutral

> Alright, see you around. Don't slam the door, the latch is busted.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Bye. | — | — | end |

### `lost_desk` · worried

> Ugh. Technically, yes. Technically, I'm never at it. Pavel put it in my contract in 2019 and I just... didn't. There's a bell on the counter. If anyone rings it I'm supposed to run over from the ticket window.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I've got a claim ticket. | — | — | `lost_key` |

### `lost_key` · neutral

> Oh my god, someone actually has a ticket. Okay. The key's on my coat rack, inside my door. Grab it after my shift, I'm not walking it over at five a.m. Just promise me you won't ring that fucking bell.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I won't ring the bell. | — | setFlag `lena_key_promised` | `lost_thanks` |
| No promises. | — | — | `lost_bell` |

### `lost_bell` · worried

> Seriously? Then no key. That bell goes straight through my skull, and Pavel times how long it takes me to get there. Okay?

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Fine. I won't ring it. | — | setFlag `lena_key_promised` | `lost_thanks` |

### `lost_thanks` · happy

> Thank you. I'm home after two, the door's open, just take it. If Ivan asks where you got it, you found it. I don't want him knowing which hook my keys are on.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Got it. | — | — | `hub` |


## Notary Gruzin (`notary_gruzin`)

File: `content/dialogue/notary_gruzin.json` · Start: `greet`

### `greet` · neutral

> Eh? Who's standing there? Step closer into the light, dammit, I can't see a face past three feet without my spectacles—and don't tell me they're on my nose, my prescription's from 1998 anyway! Ah. Valkov's heir. What do you need?

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| The will? | — | — | `will` |
| What was Grisha like? | — | — | `grisha` |
| I need to borrow the tractor. | flag `mission_governor_valve_active` | — | `tractor` |
| I lost the deed. | flag `deed_drafted` | — | `deed_again` |
| I lost the claim ticket. | flag `mission_signal_lantern_active` | — | `ticket_again` |
| Can I help you with anything? | — | — | `glasses` |
| Goodbye. | — | — | end |

### `will` · neutral

> Same mess I read before! 'To my great-nephew or great-niece: Apartment 14, Block 7, and its debts. To everyone else: the rest.' Plus one rusty teaspoon and lost-property ticket 640 in the envelope. Don't ask me why he stuffed cutlery in a file.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Why a spoon? | — | setFlag `will_read` | `spoon` |
| What debts? | — | setFlag `will_read` | `debts` |

### `spoon` · neutral

> I yelled at him about it when he sealed it! He just grinned and told me every man ought to leave behind something that annoys the lawyers. Then the old crook walked out with my good fountain pen.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| What debts? | — | — | `debts` |
| Something else. | — | — | `hub` |

### `debts` · worried

> Madame Barbu, back of the casino bar. Stupid wager over whether the 6:40 train would arrive on time. Normally I'd laugh a bar bet out of probate, except he had it notarized by me! I was too drunk at the '99 Christmas party to read the fine print!

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `grisha` · neutral

> Stubborn old pain in the ass, God rest him. Showed up on the dot every spring pretending he wanted to rewrite his will, wasted forty minutes of my morning, changed nothing, and stole a pen off my desk.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `glasses` · neutral

> Unless you've got a pair of reading glasses with lenses thick as jam jars, no. My spares vanished somewhere between my desk and Boris's filing cabinet. Don't bother looking, Boris drops into a panic attack if anyone touches his folders.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| You're wearing glasses right now. | — | — | `on_face` |
| I'll keep an eye out. | — | — | `hub` |

### `on_face` · happy

> These are my distance lenses, smartass! Half-scratched to hell and crooked besides. Everybody in this building thinks they're a comedian.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `hub` · neutral

> Anything else on the estate? Speak up, my left ear's been ringing since Thursday.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Read the will again. | — | — | `will` |
| About Grisha. | — | — | `grisha` |
| Goodbye. | — | — | end |

### `tractor` · neutral

> Borrow the... the monument? Ha! That tractor's been town property since they dragged it onto the square in '85. You can't just borrow a monument, there's paperwork. There's a form for everything, god help us.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| What form? | — | — | `tractor_deed` |

### `tractor_deed` · neutral

> Deed of Temporary Donation. Town lends, railway borrows, the donor signs. The donor's the tractor, dammit, so the tractor signs. Don't look at me like that, I didn't write the law.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| How does a tractor sign? | — | — | `tractor_sign` |

### `tractor_sign` · happy

> With its foot! Ink one of the tyres and press the deed on it. Here's the deed, here's my ink pad. That pad's from 1987, same as the pen they stole, so bring it back. Now get out of my light.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Thanks, Gruzin. | — | giveItem `deed_donation`, setFlag `deed_drafted` | end |

### `deed_again` · neutral

> Lost it? Christ. Fine, I keep a stack, already stamped. Don't tell the ministry. And don't lose this one, I'm not made of deeds.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I won't. | — | giveItem `deed_donation` | `hub` |

### `ticket_again` · neutral

> Lost the ticket? It's a number, not a relic. Six, four, zero. There. I wrote it on the back of a parking fine. Lost Property won't know the difference, nobody's been in there since Gorbachev.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Thanks. | — | giveItem `ticket_640` | `hub` |


## Notary Gruzin (The Reading cutscene) (`reading_gruzin`)

File: `content/dialogue/reading_gruzin.json` · Start: `ask`

### `ask` · neutral

> Alright, before I hand over the keys—any questions? Spit it out, usually the relatives start yelling about money right about now.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| What debt? | — | — | `debt` |
| Can I sell the flat? | — | setFlag `heard_stamp_lost` | `sell` |
| What was Grisha to you? | — | — | `grisha` |
| No questions. Go on. | — | — | end |

### `more` · neutral

> Anything else? My knees are stiffening up standing here.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| What debt? | — | — | `debt` |
| Can I sell the flat? | — | setFlag `heard_stamp_lost` | `sell` |
| What was Grisha to you? | — | — | `grisha` |
| That's all. Go on. | — | — | end |

### `debt` · worried

> Let that shark Barbu tell you herself, she's practically salivating over there. Go see her in the back of the casino bar, she'll slap the ledger in your face soon enough.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `more` |
| Go on with the will. | — | — | end |

### `sell` · neutral

> Hah! Sure, once you clear Barbu's lien, find some lunatic willing to buy property in Rîbniţa, and get the deed stamped by Boris over there—assuming the idiot ever gets his municipal stamp back from the bar.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `more` |
| Go on with the will. | — | — | end |

### `grisha` · happy

> Client of mine for forty years. Came in every April threatening to cut everybody out of his will, drank my tea, changed nothing, and stole a fountain pen off my desk in '87. Still annoyed about that pen.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `more` |
| Go on with the will. | — | — | end |


## Peter (`receptionist_peter`)

File: `content/dialogue/receptionist_peter.json` · Start: `greet`

### `greet` · happy

> Yo, what's up! Come on in, take a seat wherever. Tea's free, nurse is backed up like twenty minutes, and obviously nobody here's gonna ask why you stopped in. You just move into Block 7?

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Some tea, please. | — | — | `tea` |
| What is this place? | — | — | `clinic` |
| Did you know Grisha Valkov? | — | — | `grisha` |
| Nice hat. | — | — | `fez` |
| You look busy. | — | — | `kettle` |
| Goodbye. | — | — | end |

### `hub` · neutral

> What else is going on, man? Need a refill or anything?

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Some tea, please. | — | — | `tea` |
| What is this place? | — | — | `clinic` |
| Did you know Grisha Valkov? | — | — | `grisha` |
| Nice hat. | — | — | `fez` |
| You look busy. | — | — | `kettle` |
| Not everyone in town loves this place. | — | — | `nina` |
| What do you do outside of work? | — | — | `fun` |
| Any luck on Hinge out here? | — | — | `hinge` |
| Who's your roommate? | — | — | `morrie` |
| Goodbye. | — | — | end |

### `tea` · happy

> Got you, bro. Grab it by the rim, the tulip glass gets hot as hell. Two sugars? Yeah, you definitely look like a two-sugar guy. Drink up.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Thanks, Peter. | — | setFlag `peter_tea` | `hub` |
| Goodbye. | — | setFlag `peter_tea` | end |

### `clinic` · neutral

> Planned Parenthood. Check-ups, STI tests, birth control, prescriptions, all free and confidential. I just run the front desk between university classes—super chill gig, pays for beer and chalk, and I can swipe on Hinge when it's slow.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Any luck on Hinge out here? | — | — | `hinge` |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `hinge` · happy

> Dude, slim pickings in Rîbniţa, I have to set my radius to like fifty kilometers just to see college girls. Matched with that factory foreman Tamara last week—she replied 'okay diva' to my climbing pic and unmatched me. That is sooo funny.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Brutal. | — | — | `hub` |

### `morrie` · happy

> Oh, Morrie! Dude's my roommate—currently crashing on my floor till we find our own flat. He's usually posted up at Olga's bar in a giant hotdog costume. Great guy, just don't touch the sketchy unlabeled peptide vials he keeps in the fridge.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Sounds like a character. | — | — | `hub` |

### `nina` · happy

> Hahaha, oh man, Babushka Nina! That is sooo funny. She literally crosses herself and spits every time she walks by the window. Still marched in here last month for her blood pressure, called me 'the Turk' right to my face, and downed two glasses of tea.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Doesn't that annoy you? | — | — | `nina_bother` |
| Something else. | — | — | `hub` |

### `nina_bother` · neutral

> Nah, whatever, she's like eighty-five and mad at literally everything. Plus I am wearing a fez and a Turkey jersey right now, so I'm kinda walking into it. Long as she takes her blood pressure meds, I don't care.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Fair. | — | — | `hub` |

### `fun` · happy

> Bouldering up at the limestone cliffs by the Dniester, mostly, plus pickup hoops with my buddies after class. And Friday nights we get absolutely hammered at Olga's—you should totally pull up with us this weekend, man.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| You play a lot of basketball? | — | — | `basketball` |
| Rock climbing sounds intense. | — | — | `climb` |
| Maybe I will. | — | — | `hub` |

### `basketball` · happy

> Hell yeah, rec league every Wednesday. No disrespect to women's hoops, they're super fundamental, but I genuinely think I could cook the worst player on a pro women's roster one-on-one. I'm quick and I've got a nasty step-back.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Bold claim, Peter. | — | — | `basketball_bold` |
| Something else. | — | — | `hub` |

### `basketball_bold` · happy

> No, seriously! I'm not saying the starters, I'd get cooked by the starters, I'm talking the twelfth woman off the bench! My friends roasted me for two hours over that, it was hilarious.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Sure, man. | — | — | `hub` |

### `climb` · happy

> Dude, it's the best thing ever. You forget about exams, hangovers, Hinge ghosts, all of it, because you're fifty feet up a rock face. Come out Saturday, I've got extra climbing shoes in my trunk.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I'll think about it. | — | — | `hub` |

### `grisha` · neutral

> Oh, Grisha! Legend. Came in every Thursday at ten for his blood pressure, then sat on that bench drinking three glasses of tea. Swore up and down he invented the tulip tea glass in 1962. I was like, 'That is sooo funny, Grisha,' and kept refilling it.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `fez` · happy

> Ayy, appreciate it! Found it in my grandpa's closet along with the old Turkey match jersey. Wore it to a party as a bit once, got like eight matches on Hinge with it in my main photo, so now it's just my whole look.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `kettle` · worried

> Bro, the electric kettle crapped out Monday, so I've been boiling the tea water in the medical autoclave. Please do not rat me out to the nurse. She will actually murder me.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Your secret's safe. | — | — | `kettle_ok` |
| I'm telling the nurse. | — | — | `kettle_no` |

### `kettle_ok` · happy

> My man! Doctor-patient confidentiality, baby, it's right there on the poster. I owe you a beer Friday.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `kettle_no` · worried

> Whoa, chill, dude! Don't be a narc! She'll lecture me for six months straight. I'll buy your first two rounds at Olga's Friday, seriously, shut up about the autoclave.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |


## Fyodor Tkach (`rep_fyodor`)

File: `content/dialogue/rep_fyodor.json` · Start: `greet`

### `greet` · happy

> Someone from home! Sit, sit. Rîbniţa Representation, Fyodor Tkach. Tell me, is the bread kiosk still by the station? The yellow one?

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| What is this desk? | — | — | `desk` |
| How long have you been in Moscow? | — | — | `stamp` |
| Are you related to Boris Tkach? | — | — | `boris` |
| Where do I go about a will? | — | — | `will` |
| Goodbye. | — | — | end |

### `desk` · neutral

> The Representation. Anybody from Rîbniţa with business at the Registry comes to me first, and I tell them which window. It's an official post. There was a plaque. It's in the drawer now.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `stamp` · worried

> Since ninety-four. I came up for one stamp on my mother's pension papers. Window 31 sent me to 12, 12 sent me to the Ministry, the Ministry sent me back to 31. Then they gave me this desk to wait at.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| You've waited thirty years? | — | — | `stamp2` |
| Something else. | — | — | `hub` |

### `stamp2` · neutral

> Thirty-one in March. The papers are all in order now. It's only the stamp. Some days I think about going home without it, and then I think, then what was all that for?

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `boris` · happy

> Borya! My little brother. He writes every New Year. He says they've given him his own stamp at the Administration. Imagine that. Our family, with a stamp.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| About his stamp... | — | — | `boris_stamp` |
| Something else. | — | — | `hub` |

### `boris_stamp` · worried

> What about it? No. Don't. Whatever it is, don't tell me. Let me keep it the way he wrote it.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `will` · neutral

> A will? Window 7 does wills, but window 7 only takes papers stamped at window 40, and 40 closes at noon. Come early. Bring the telegram, they like a telegram.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `hub` · happy

> What else? Ask me anything. Nobody asks me anything.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| What is this desk? | — | — | `desk` |
| How long have you been in Moscow? | — | — | `stamp` |
| Are you related to Boris Tkach? | — | — | `boris` |
| Where do I go about a will? | — | — | `will` |
| Goodbye. | — | — | end |


## Morrie (`roommate_morrie`)

File: `content/dialogue/roommate_morrie.json` · Start: `greet`

### `greet` · happy

> Yooo, what's good man! You're the new guy in Block 7, right? I'm Morrie, Peter's roommate. Pull up a stool, first drink's on me—Olga already knows my tab's good for it.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Are you wearing a hotdog costume? | — | — | `costume` |
| You live with Peter from the clinic? | — | — | `peter` |
| What are you up to? | — | — | `hub` |
| Catch you later. | — | — | end |

### `costume` · happy

> Oh, this? Found it in a thrift bin behind the market for twenty lei. Super warm, honestly way better than a coat. Plus it's a built-in filter—any girl who walks up to a guy in a full hotdog suit at a bar is guaranteed to be a good time.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Can't argue with that. | — | — | `hub` |
| Fair enough, bye. | — | — | end |

### `peter` · happy

> Yeah, crashing in his little kommunalka room till we split a real apartment. Love that guy, best roommate ever, even if he gets mad when I leave peptide vials next to his milk. Feel bad for him on Hinge though, dude's got the worst luck alive.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| What's wrong with his luck? | — | — | `peter_hinge` |
| Something else. | — | — | `hub` |

### `peter_hinge` · neutral

> Every girl he likes turns out gay, man, it's insane. I keep telling him his problem is swiping on calm, stable girls who read books. You gotta go for a girl with bangs and a couple red flags, then at least you know she's into dudes.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Solid advice. | — | — | `hub` |

### `hub` · happy

> Bro, what's the move today? I'm already two beers and a thirty-milligram Adderall deep so I'm locked in for whatever.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| How's the dating life going? | — | — | `dating` |
| Wait, Adderall and beer at this hour? | — | — | `peptides` |
| About the hotdog suit. | — | — | `costume` |
| About Peter. | — | — | `peter` |
| What do you think of Olga? | — | — | `about_olga` |
| Do you know Babushka Nina? | — | — | `about_nina` |
| I gotta head out. | — | — | `bye` |

### `dating` · happy

> Dude, met this girl at the bus stop last week—total smoke show, super intense. She threw my laptop off the balcony Tuesday because I took four minutes to text back. Honestly? I think I'm in love.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| That sounds genuinely insane. | — | — | `dating_bpd` |
| Good luck with that. | — | — | `hub` |

### `dating_bpd` · neutral

> Nah man, you don't get it. Normal girls are boring as hell. You ever date a girl with BPD? Highest highs of your life, feels like being hit by lightning every weekend. Just gotta remember to hide your car keys when she drinks tequila.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Sure, Morrie. | — | — | `hub` |

### `peptides` · happy

> Gotta stay sharp, man. Hit a nasty bench session at midnight, pinned some BPC-157 for my shoulder, popped an Addy this morning, now I'm just coasting. You ever run peptides? Stuff fixes your tendons in like four days.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Where are you even getting peptides here? | — | — | `peptides_source` |
| I'll pass. | — | — | `hub` |

### `peptides_source` · worried

> Guy on Telegram ships little unlabeled vials out of Chişinău wrapped in foil. Peter swears it's gonna give me a third kidney, whatever, my elbow stopped clicking and I hit a PR yesterday. Don't knock it till you try it.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Noted. | — | — | `hub` |

### `about_olga` · happy

> Love Olga, man! Only bartender in town who doesn't give me weird looks about the hotdog suit and actually pours heavy. She let me keep a backup case of beers behind the cooler last Friday.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Nice. | — | — | `hub` |

### `about_nina` · happy

> Oh, the little grandma on the bench? She's hilarious! I always yell 'morning Grandma!' when I walk past and she starts crossing herself and screaming at me in Russian. Think she's warming up to me though.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I really doubt that. | — | — | `hub` |

### `bye` · happy

> Alright bro, catch you tonight! Come grab a drink with me and Peter whenever, door's always open—literally, the lock's busted.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Later, Morrie. | — | — | end |


## Sgt. Kovalyov (`sergeant_kovalyov`)

File: `content/dialogue/sergeant_kovalyov.json` · Start: `greet`

### `greet` · neutral

> Citizen. Sergeant Kovalyov, city militia. Documents, please.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I already sorted this out with you. | flag `moscow_registered` | — | `known` |
| Here. | — | — | `docs` |
| What's the problem? | — | — | `problem` |
| Do you know a Valera? Border guard. | — | — | `valera` |
| I'll be going. | — | — | `bye` |

### `docs` · neutral

> Rîbniţa. Mm. And your registration? Visitors staying longer than three days register at the district office. I don't see a registration. That's a fine.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I've been here an hour. | — | — | `hour` |
| How much? | — | — | `howmuch` |
| Something else. | — | — | `hub` |

### `hour` · neutral

> An hour, three days. I can't tell by looking at you. That's what the registration is for.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| How much? | — | — | `howmuch` |
| Something else. | — | — | `hub` |

### `howmuch` · neutral

> Officially, you go to the district office, you take a number, you fill a form, you wait, then you pay the fine. Or I take care of it here. Whatever you have. A coin is fine.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Here's a coin. | item `coin` | takeItem `coin`, setFlag `moscow_registered` | `paid` |
| I don't have anything. | — | — | `broke` |
| Something else. | — | — | `hub` |

### `paid` · happy

> Good. Now you're registered. With me. Anybody stops you on the square, you say you already spoke to Kovalyov.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `broke` · worried

> Nothing? Then be careful on the square. My colleague by the cathedral isn't as patient as I am. He has a quota.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `known` · happy

> Yes, yes, I remember. Go on, enjoy the square. Don't feed the pigeons, there's a fine for that too.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `problem` · neutral

> No problem. Routine check. Out-of-towners get checked, it's for your own safety. Lot of pickpockets on the square.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Here are my documents. | — | — | `docs` |
| Something else. | — | — | `hub` |

### `valera` · happy

> Valera? Big moustache, always shouting? We did our service together, checkpoint on the Dniester. He'd get us up at three in the morning for push-ups. Nobody asked him to.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| He's still at a checkpoint. | — | — | `valera_post` |
| Something else. | — | — | `hub` |

### `valera_post` · neutral

> Lucky bastard. Nobody checks on you out there. I've got a lieutenant, a captain, four thousand tourists and my mother calling every hour about her knees.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `bye` · neutral

> Move along, then.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Goodbye. | — | — | end |

### `hub` · neutral

> Anything else, citizen?

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Here are my documents. | — | — | `docs` |
| Do you know a Valera? Border guard. | — | — | `valera` |
| Goodbye. | — | — | end |


## Ivan (`ivan_shop`)

File: `content/dialogue/shopkeeper_ivan.json` · Start: `greet`

### `greet` · neutral

> Oh. Um. Hey. Yeah, I'm open. Furniture, cash only, the card reader's been broken since like... yeah. Look around if you want. Just please don't sit on anything.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| What are you selling? | — | — | `stock` |
| How do I buy? | — | — | `how_buy` |
| Got a minute to talk? | — | — | `hub` |
| Sergei needs a wrench. | flag `sergei_needs_wrench` | — | `wrench_ask` |
| Pavel's train needs a governor valve. | flag `mission_governor_valve_active` | setFlag `ivan_valve_tip` | `valve` |
| About the tractor valve. | flag `ivan_valve_tip` | — | `valve_again` |
| Here's your wrench back. | item `wrench`, flag `valve_taken` | takeItem `wrench`, setFlag `ivan_wrench_back` | `wrench_back` |
| I'll come back later. | — | — | end |

### `stock` · neutral

> Beds, tables, crates, counters. Old Soviet hardwood, mostly. Not that IKEA particleboard shit. They actually engineer that stuff to break after two years so you keep paying them. There's a three-hour video about it. I watched it twice.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Sounds solid. | — | setFlag `ivan_pitch` | `hub` |
| Is it expensive? | — | — | `price` |

### `price` · neutral

> More than the outdoor market, yeah. Because the market stuff is cheap Chinese junk that splits in a week. ...Sorry, that's not like a racist thing, it's literally just manufacturing standards.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Right. | — | — | `hub` |

### `how_buy` · neutral

> Catalog's right there on the counter. You pick it, pay cash, haul it home yourself. I don't do delivery. I don't really... leave the shop much.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Got it. | — | — | `hub` |
| Thanks. | — | — | end |

### `hub` · neutral

> Um. Yeah? Did you need something else, or...

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Where's the furniture from? | — | — | `origin` |
| Do you know Nina? | — | — | `about_nina` |
| What about Olga at the bar? | — | — | `about_olga` |
| Got any tools? | — | — | `tools` |
| About the wrench for Sergei. | flag `sergei_needs_wrench` | — | `wrench_ask` |
| The wrench helped. | flag `helped_sergei` | — | `wrench_done` |
| Do you know Lena? She lives next to me. | — | — | `lena` |
| What's playing on your computer? | — | — | `screen` |
| I should go. | — | — | `bye` |

### `origin` · neutral

> Estate cleanouts. Old people die and their kids just want the flat cleared out so they can move to Germany or whatever. I sand it down, reglue the joints, oil it. Gives me something to do with my hands while I listen to streams.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I can live with that. | — | — | `hub` |

### `about_nina` · neutral

> Nina's actually pretty based, honestly. She says shit nobody else has the balls to say anymore. Annoying though—she tried to trade me half a loaf of rye for a stool last month.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Fair. | — | — | `hub` |

### `about_olga` · worried

> Ugh. Olga. Went in once for a soda and she called me 'sweetheart' and asked if I'd ever kissed a girl, right in front of everybody. Typical drunk foid shit—sorry, whatever, she's obnoxious. Don't play cards there, house edge is rigged.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Noted. | — | — | `hub` |

### `tools` · neutral

> I sell furniture, man, not hardware. ...Okay, I do have a few wrenches in the back. I'm just not like a public lending library.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Good to know. | — | — | `hub` |

### `wrench_ask` · worried

> Sergei. Of fucking course. Dude acts like he's God's gift to women and can't even keep track of his own tools. Always strutting in here calling me 'little bro.' Take this one, fine. Bring it back. I scratched my initials into the handle.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I'll take it. | — | giveItem `wrench` | `wrench_given` |
| I already have one. | item `wrench` | — | `wrench_have` |
| Later. | — | — | `hub` |

### `wrench_given` · neutral

> Just don't drop it on the train tracks. Sergei did that once and Pavel came in here and lectured me about rail safety for forty minutes straight.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I'll deliver it. | — | — | `hub` |
| Bye. | — | — | end |

### `wrench_have` · neutral

> Oh. Then why'd you... okay. Just take that one out to him, then.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| On my way. | — | — | end |

### `wrench_done` · happy

> Oh, sick, it worked? Cool. Did he say anything? Like, about me? ...No, never mind, I don't even care what that guy thinks.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Glad to help. | — | — | `hub` |

### `lena` · happy

> Lena? Yeah, I know who she is. Her shift ends at two, she passes my window at like 2:09, 2:10—not that I'm timing it, my workbench just faces the street, dude. She's not like the other girls here. She actually reads. Has she... ever said anything about me?

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Not that I've heard. | — | — | `lena_no` |
| That's kinda creepy, Ivan. | — | — | `lena_creepy` |
| Never mind. | — | — | `hub` |

### `lena_no` · worried

> Yeah. Figures. Why would she look at a guy who fixes chairs when she's busy dreaming about some six-foot French guy in Lyon. Fucking feminoids, man—all of 'em have their brains fried by Instagram. Not her specifically, I just mean statistically.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Okay... | — | — | `hub` |

### `lena_creepy` · worried

> How is it creepy?! I've literally never even spoken to her! That's the exact opposite of harassing someone! God, you can't even notice a woman exists anymore without some normie calling you a creep. Just drop it.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Sure. | — | — | `hub` |

### `screen` · neutral

> Just this guy on Rumble. He breaks down why Western civilization is collapsing and why guys can't get dates anymore. It's not even politics, it's just evolutionary biology and data. I can send you a clip if you're not gonna be weird about it.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| What's his main point? | — | — | `screen_what` |
| No thanks. | — | — | `screen_no` |

### `screen_what` · neutral

> Birth rates, man. Microplastics in the water, that abortion clinic across the courtyard, the banks—I mean, look up who runs the banks. I'm not saying anything crazy, I'm just saying nobody talks about it on TV.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I'm gonna stop you right there. | — | — | `hub` |

### `screen_no` · neutral

> Yeah, whatever. Most people just want to stay asleep. Took me a couple years to take the blackpill too.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Mm. | — | — | `hub` |

### `bye` · neutral

> Okay. Um. Pull the door shut hard, the latch sticks. Thanks. Bye.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Leaving. | — | — | end |

### `valve` · worried

> Wait, a governor valve? The cast-iron one? Dude. That's the same factory as the tractor on the square. Same mistake. It's been sitting on that plinth since like '85 with the exact same valve in it. Nobody ever drove it.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Could I take it off the tractor? | — | — | `valve_tractor` |

### `valve_tractor` · neutral

> I mean, um, it's town property? It's a monument. Gruzin has like a whole folder on it. If you just go and unbolt it, some normie films you and it's on the courtyard chat in five minutes.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I'll talk to Gruzin. | — | — | `valve_wrench` |

### `valve_wrench` · neutral

> You'll need a seventeen either way. It's literally my good one, so bring it back. And, um, do it at night. Dusya sees everything from that kiosk. She told Lena about my, like, window thing.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I'll take it. | — | giveItem `wrench` | `hub` |
| I've got a wrench. | item `wrench` | — | `hub` |

### `valve_again` · neutral

> Did you get it off yet? At night, dude. Seventeen-mil bolts. Lefty-loosey. ...Sorry. You probably know that.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Can I borrow the wrench again? | — | giveItem `wrench` | `hub` |
| Thanks. | — | — | `hub` |

### `wrench_back` · happy

> Oh. You actually brought it back. Huh. Nobody brings stuff back. Sergei's had my socket set since like 2021. Cool. Thanks, I guess.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Sure. | — | — | `hub` |


## Kostya (`teller_kostya`)

File: `content/dialogue/teller_kostya.json` · Start: `greet`

### `greet` · happy

> Hi, hello, welcome to the State Bank! I'm Konstantin. Kostya. Are you here to open a deposit? Please say yes, I'm two deposits off my quarter.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| What's a deposit? | — | — | `deposit` |
| I'd like to open one. | — | — | `open` |
| Who banks here? | — | — | `who` |
| What were you looking at under the desk? | — | — | `charts` |
| Do you know Boris? A clerk in Rîbniţa. | — | — | `boris` |
| Goodbye. | — | — | end |

### `boris` · happy

> Borya? Borya's my cousin! Mum's side. Is he still sweating through his shirts? He sent me a card at New Year. Well, it was a form. But he signed it.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Do you work near the vault? | — | — | `vault` |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `vault` · worried

> Me? No. Well, I do the vault forms. Anything over a hundred thousand needs a form in triplicate, and I check the triplicates, because nobody else can read Galina Petrovna's handwriting. Why?

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `deposit` · happy

> Okay, so basically, the Patriot Deposit. You put money in, the state holds it, and at the end of the term you get it back plus nine percent. Or seven. Depends on the term. And on the state, honestly.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| I'd like to open one. | — | — | `open` |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `open` · happy

> Amazing. Okay. I need your passport, your Moscow registration, a salary certificate, and a letter from your employer. You have Moscow registration, right?

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| No. I'm from Rîbniţa. | — | — | `nonres` |
| Something else. | — | — | `hub` |

### `nonres` · worried

> Rîbniţa. Okay. Okay, hold on. So that's a non-resident account, which is a different form, which is counter four, and counter four has been closed since March. I'm so sorry. It's a really good product.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `who` · neutral

> Pensioners, mostly. Pensioners, and one lady from your way, actually. Madame Barbu? She wires money in every month like clockwork. Big amounts. Honestly she's kind of my role model.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| What's she like? | — | — | `barbu` |
| Something else. | — | — | `hub` |

### `barbu` · happy

> I've never met her. I've seen her signature, though. You can tell a lot from a signature. Hers goes up at the end, like this. That's confidence. That's someone who's never been told no.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `charts` · worried

> Nothing. Charts. Personal charts, on my lunch. I eat at the desk, it's allowed. Do you know anything about Dogecoin? No? Okay. Forget I asked. Please don't tell Galina Petrovna.

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| Something else. | — | — | `hub` |
| Goodbye. | — | — | end |

### `hub` · happy

> What else can I help you with today?

| Choice | requires | effects | next |
| --- | --- | --- | --- |
| What's a deposit? | — | — | `deposit` |
| Who banks here? | — | — | `who` |
| What were you looking at under the desk? | — | — | `charts` |
| Do you know Boris? A clerk in Rîbniţa. | — | — | `boris` |
| Goodbye. | — | — | end |
