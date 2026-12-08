# Free Town dialogue

Dump of all player-facing dialogue from `content/dialogue/`. Source of truth is the JSON; this file is a reading copy.

On-screen dialogue is **English only**. JSON may still contain legacy `ru` fields; the game does not display them. New writing should prioritize `en`.

| File | Graph id | Character |
| --- | --- | --- |
| `babushka_nina.json` | `nina_intro` | Babushka Nina |
| `shopkeeper_ivan.json` | `ivan_shop` | Shopkeeper Ivan |
| `bartender_olga.json` | `olga_bar` | Bartender Olga |
| `conductor_pavel.json` | `conductor_pavel` | Conductor Pavel |
| `neighbor_lena.json` | `neighbor_lena` | Neighbor Lena |
| `mechanic_sergei.json` | `mechanic_sergei` | Mechanic Sergei |

## Voice rules

| Character | How they talk | Addresses the player as |
| --- | --- | --- |
| Nina | Gruff, repeats herself, complains about small concrete things (the stairwell bulb, her knees, the pigeons) | ты |
| Ivan | Short and businesslike; talks about prices, stock, and what’s heavy | ты |
| Olga | Dry and tired; treats gunfire and debts as chores | ты |
| Pavel | Formal, by the book, always comes back to the timetable | вы |
| Lena | Polite, worn out, complains quietly | ты |
| Sergei | Blunt; talks about machines, not ideas | ты |

The player says вы to Nina, Ivan, and Pavel, and ты to Olga, Lena, and Sergei.

## What changed

- Removed the aphorisms and stacked metaphors (Pavel yelling at minutes, mud forgiving, furniture as a person). Each line now says one plain thing, and only some lines are jokes.
- Took key prompts (F, G, V) out of speech. Show those in the UI instead.
- Replaced the tram with a trolleybus.
- Gave each character a different rhythm and vocabulary, so they no longer all gossip in the same cadence.
- UI and dialogue display are English-only; do not restore bilingual HUD.

## Babushka Nina (`nina_intro`)

Start: `greet`

### `greet` · neutral

- **ru:** О, явился. Хлеб принёс?
- **en:** Oh, there you are. Did you bring any bread?

| Choice (en) | ru | requires | effects | next |
| --- | --- | --- | --- | --- |
| Here, take the bread. | Вот, возьмите. | item `bread` | takeItem `bread`, setFlag `fed_nina` | `thanks` |
| I already brought some. | Я же уже приносил. | flag `fed_nina` | — | `remembered` |
| Let’s just talk. | Давайте просто поговорим. | — | — | `hub` |
| Leave me alone, old woman. | Отстань, бабка. | intimidation ≥ 3 | — | `scared` |
| Goodbye. | До свидания. | — | — | end |

### `thanks` · happy

- **ru:** Ну вот, другое дело. Держи монетку. На троллейбус не хватит, но хоть что-то.
- **en:** Well, that’s more like it. Here, take a coin. It won’t cover the trolleybus, but it’s something.

| Choice (en) | ru | effects | next |
| --- | --- | --- | --- |
| Thanks. | Спасибо. | giveItem `coin` | `hub` |
| Bye. | Пока. | giveItem `coin` | end |

### `remembered` · happy

- **ru:** Помню, приносил. Не все такие. Садись... хотя нет, скамейка мокрая. Стой.
- **en:** I remember, you did. Not everyone does. Sit down... actually no, the bench is wet. Stand.

| Choice (en) | ru | next |
| --- | --- | --- |
| Let’s talk. | Давайте поговорим. | `hub` |
| I should go. | Мне пора. | end |

### `hub` · neutral

- **ru:** Ну, спрашивай. Я тут всё равно весь день.
- **en:** Go on, ask. I’m here all day anyway.

| Choice (en) | ru | requires | next |
| --- | --- | --- | --- |
| How’s the courtyard? | Как во дворе дела? | — | `courtyard` |
| Any news about the neighbors? | Что про соседей слышно? | — | `gossip` |
| Where can I get food? | Где тут можно поесть? | — | `food` |
| Do you know Ivan? | Вы Ивана знаете? | — | `about_ivan` |
| What about Olga at the bar? | А Ольга из бара? | — | `about_olga` |
| Lena asked me to keep it down. | Лена просила потише. | flag `lena_quiet` | `about_lena` |
| I should go. | Мне пора. | — | `bye` |

### `courtyard` · neutral

- **ru:** Всё по-старому. В подъезде на третьем лампочка с весны не горит, никто не меняет. Голуби вот хорошо живут.
- **en:** Same as ever. The bulb on the third floor has been out since spring and nobody changes it. The pigeons are doing well, at least.

| Choice (en) | ru | next |
| --- | --- | --- |
| Got it. | Понятно. | `hub` |
| Have you lived here long? | Вы тут давно живёте? | `how_long` |

### `how_long` · neutral

- **ru:** Сорок один год. Памятник при мне ставили. Помню, как мужики его везли, чуть не уронили.
- **en:** Forty-one years. They put that monument up while I was living here. I remember the men hauling it in. They nearly dropped it.

| Choice (en) | ru | next |
| --- | --- | --- |
| Wow. | Ого. | `hub` |

### `gossip` · neutral

- **ru:** Иван за стулья дерёт, как за дворцовую мебель. Ольга в баре людей до последней копейки обирает, ещё и чаем поит. А Павел на станции орёт на всех, кто на минуту опоздал.
- **en:** Ivan charges palace prices for a chair. Olga cleans people out at the bar down to the last kopek, then serves them tea. And Pavel at the station yells at anybody who’s a minute late.

| Choice (en) | ru | effects | next |
| --- | --- | --- | --- |
| I’ll remember that. | Запомню. | setFlag `nina_gossip` | `hub` |

### `food` · neutral

- **ru:** Хлеб ко мне. Остальное сам найдёшь. Я тебе не столовая.
- **en:** The bread comes to me. The rest you find yourself. I’m not a canteen.

| Choice (en) | ru | next |
| --- | --- | --- |
| You’re tough. | Суровая вы. | `food_hard` |
| Alright. | Ладно. | `hub` |

### `food_hard` · neutral

- **ru:** Какая есть. У меня пенсия, а не буфет.
- **en:** That’s how it is. I get a pension, I don’t run a buffet.

| Choice (en) | ru | next |
| --- | --- | --- |
| I’ll bring bread. | Принесу хлеба. | `hub` |

### `about_ivan` · neutral

- **ru:** Иван нормальный, пока платишь. А не платишь — слова от него не добьёшься.
- **en:** Ivan’s fine as long as you pay. Don’t, and you won’t get a word out of him.

| Choice (en) | ru | next |
| --- | --- | --- |
| Right. | Ясно. | `hub` |
| Does he fight? | А драться он умеет? | `ivan_fight` |

### `ivan_fight` · worried

- **ru:** Умеет. А я нет. У меня колени.
- **en:** He can. I can’t. My knees.

| Choice (en) | ru | next |
| --- | --- | --- |
| Understood. | Понял. | `hub` |

### `about_olga` · neutral

- **ru:** Ольга всякого навидалась и делает вид, что нет. Чай у неё хороший. А в карты я бы с ней не садилась.
- **en:** Olga’s seen everything and acts like she hasn’t. Her tea is good. I wouldn’t sit down to cards with her.

| Choice (en) | ru | next |
| --- | --- | --- |
| Noted. | Учту. | `hub` |

### `about_lena` · neutral

- **ru:** Лена в шесть утра на смену встаёт. После десяти шуметь не надо, а то потом ходит по двору с таким лицом.
- **en:** Lena’s up at six for her shift. Don’t make noise after ten, or she’ll go around the courtyard with that look on her face.

| Choice (en) | ru | next |
| --- | --- | --- |
| I’ll keep it down. | Буду потише. | `hub` |

### `scared` · worried

- **ru:** Ты чего... ладно, ладно, иди. Только хлеба потом всё равно принеси.
- **en:** What’s got into you... fine, fine, go. Just bring the bread later anyway.

| Choice (en) | ru | next |
| --- | --- | --- |
| I’m going. | Ухожу. | end |

### `bye` · neutral

- **ru:** Иди. И с пистолетом тут не бегай, голуби пугаются.
- **en:** Go on. And don’t run around here with a gun, you’ll scare the pigeons.

| Choice (en) | ru | next |
| --- | --- | --- |
| Bye. | Пока. | end |

## Shopkeeper Ivan (`ivan_shop`)

Start: `greet`

### `greet` · neutral

- **ru:** Мебель, за наличные. Смотри сколько хочешь, но ничего не ломай.
- **en:** Furniture, cash only. Look as much as you like, but don’t break anything.

| Choice (en) | ru | requires | next |
| --- | --- | --- | --- |
| What are you selling? | Что у вас есть? | — | `stock` |
| How do I buy? | Как у вас покупать? | — | `how_buy` |
| Let’s talk. | Давайте поговорим. | — | `hub` |
| Sergei needs a wrench. | Сергею нужен гаечный ключ. | flag `sergei_needs_wrench` | `wrench_ask` |
| I’ll come back later. | Зайду потом. | — | end |

### `stock` · neutral

- **ru:** Кровати, столы, ящики, прилавки. Всё тяжёлое. Сломаешь — твоя проблема, не моя.
- **en:** Beds, tables, crates, counters. All heavy. If you break one, that’s your problem, not mine.

| Choice (en) | ru | effects | next |
| --- | --- | --- | --- |
| Convincing. | Убедили. | setFlag `ivan_pitch` | `hub` |
| Expensive? | Дорого? | — | `price` |

### `price` · neutral

- **ru:** Дороже, чем на рынке. Зато не развалится. Хочешь — бери, не хочешь — смотри дальше.
- **en:** More than at the market. But it won’t fall apart. Take it or leave it.

| Choice (en) | ru | next |
| --- | --- | --- |
| Clear. | Ясно. | `hub` |

### `how_buy` · neutral

- **ru:** Подойди к прилавку, там каталог. Домой сам понесёшь, сам расставишь. Я не грузчик.
- **en:** Come to the counter, there’s a catalog. You carry it home and set it up yourself. I’m not a mover.

| Choice (en) | ru | next |
| --- | --- | --- |
| Got it. | Понял. | `hub` |
| Thanks. | Спасибо. | end |

### `hub` · neutral

- **ru:** Ну? Давай быстрее, у меня тут дел полно.
- **en:** Well? Make it quick, I’ve got work to do.

| Choice (en) | ru | requires | next |
| --- | --- | --- | --- |
| Where’s the furniture from? | Откуда мебель? | — | `origin` |
| Do you know Nina? | Вы Нину знаете? | — | `about_nina` |
| What about the bar? | Что там с баром? | — | `about_olga` |
| Got any tools? | Инструмент есть? | — | `tools` |
| About the wrench for Sergei. | Про ключ для Сергея. | flag `sergei_needs_wrench` | `wrench_ask` |
| The wrench helped. | Ключ пригодился. | flag `helped_sergei` | `wrench_done` |
| I should go. | Мне пора. | — | `bye` |

### `origin` · neutral

- **ru:** Беру из старых мастерских, привожу в порядок. Скрипит — это нормально, дерево старое.
- **en:** I pick it up from old workshops and fix it up. A bit of creaking is normal, the wood is old.

| Choice (en) | ru | next |
| --- | --- | --- |
| I can live with that. | Ничего, переживу. | `hub` |

### `about_nina` · neutral

- **ru:** Нина хорошая. Но я мебель продаю, а не хлеб меняю.
- **en:** Nina’s nice. But I sell furniture, I don’t trade for bread.

| Choice (en) | ru | next |
| --- | --- | --- |
| Fair. | Справедливо. | `hub` |

### `about_olga` · neutral

- **ru:** Чай у Ольги хороший. А вот в карты у неё садиться не советую. Лучше стул купи, он хотя бы у тебя останется.
- **en:** Olga’s tea is good. I wouldn’t sit down to cards with her, though. Buy a chair instead. At least you get to keep it.

| Choice (en) | ru | next |
| --- | --- | --- |
| Is that an ad? | Это реклама? | `hub` |

### `tools` · neutral

- **ru:** Стулья продаю, не гайки. Хотя пара ключей у меня где-то валяется.
- **en:** I sell chairs, not hardware. Though I might have a couple of wrenches lying around somewhere.

| Choice (en) | ru | next |
| --- | --- | --- |
| I’ll take the hint. | Намёк понял. | `hub` |

### `wrench_ask` · neutral

- **ru:** Сергей опять без ключа? Вот ведь. Держи, только верни. А то я знаю, где его ферма.
- **en:** Sergei’s out of wrenches again? Typical. Take this one, but bring it back. I know where his farm is.

| Choice (en) | ru | requires | effects | next |
| --- | --- | --- | --- | --- |
| I’ll take it. | Возьму. | — | giveItem `wrench` | `wrench_given` |
| I already have one. | У меня уже есть. | item `wrench` | — | `wrench_have` |
| Later. | Потом. | — | — | `hub` |

### `wrench_given` · neutral

- **ru:** Под поезд только не урони. Павел потом всем мозг вынесет.
- **en:** Just don’t drop it under a train. Pavel will never shut up about it.

| Choice (en) | ru | next |
| --- | --- | --- |
| I’ll deliver it. | Отнесу. | `hub` |
| Bye. | Пока. | end |

### `wrench_have` · neutral

- **ru:** Так чего пристаёшь? Неси Сергею.
- **en:** Then why are you bothering me? Take it to Sergei.

| Choice (en) | ru | next |
| --- | --- | --- |
| On my way. | Уже иду. | end |

### `wrench_done` · happy

- **ru:** Выходит, ферма ещё жива. Хорошо. Мне меньше жалоб, ему меньше нытья.
- **en:** So the farm’s still running. Good. Fewer complaints for me, less moaning from him.

| Choice (en) | ru | next |
| --- | --- | --- |
| Glad to help. | Рад помочь. | `hub` |

### `bye` · neutral

- **ru:** Дверь за собой закрой.
- **en:** Close the door behind you.

| Choice (en) | ru | next |
| --- | --- | --- |
| Leaving. | Ухожу. | end |

## Bartender Olga (`olga_bar`)

Start: `greet`

### `greet` · neutral

- **ru:** Блэкджек, рулетка и автоматы — в зале. Чай тоже есть, если хочешь.
- **en:** Blackjack, roulette and slots are in the main room. There’s tea too, if you want some.

| Choice (en) | ru | requires | next |
| --- | --- | --- | --- |
| Tea, please. | Чаю, пожалуйста. | — | `tea` |
| How do I play? | Как тут играть? | — | `games_help` |
| Let’s talk. | Поговорим? | — | `hub` |
| I already had tea. | Я уже пил чай. | flag `olga_tea` | `tea_again` |
| I’ll come by later. | Зайду позже. | — | end |

### `tea` · happy

- **ru:** Держи, горячий. Только не ставь чашку на стол с рулеткой, мне потом оттирать.
- **en:** Here. It’s hot. Don’t put the cup down on the roulette table, I’m the one who has to wipe it.

| Choice (en) | ru | effects | next |
| --- | --- | --- | --- |
| Thanks. | Спасибо. | setFlag `olga_tea` | `hub` |
| Going to play. | Пойду сыграю. | setFlag `olga_tea` | end |

### `tea_again` · neutral

- **ru:** Второй чай — за деньги. Здесь не санаторий.
- **en:** A second tea costs money. This isn’t a sanatorium.

| Choice (en) | ru | next |
| --- | --- | --- |
| Let me think. | Подумаю. | `hub` |
| Alright. | Ладно. | end |

### `games_help` · neutral

- **ru:** Правила на столах написаны. Выиграть можно, но редко. Проиграешь — сам виноват. Утешать не буду.
- **en:** The rules are posted at the tables. You can win, but not often. If you lose, that’s on you. I won’t comfort you.

| Choice (en) | ru | next |
| --- | --- | --- |
| Fair enough. | Честно. | `hub` |
| What about limits? | А лимиты? | `limits` |

### `limits` · neutral

- **ru:** Какие лимиты? Ставишь, сколько в кармане. А за столом лимит мой.
- **en:** Limits? You bet what’s in your pocket. The table limit is mine.

| Choice (en) | ru | next |
| --- | --- | --- |
| Got it. | Понял. | `hub` |

### `hub` · neutral

- **ru:** Слушаю. Только покороче, у меня раздача.
- **en:** I’m listening. Keep it short, I’ve got a deal going.

| Choice (en) | ru | requires | next |
| --- | --- | --- | --- |
| Who comes here? | Кто сюда ходит? | — | `regulars` |
| Do you know Pavel? | Ты Павла знаешь? | — | `about_pavel` |
| Nina told me about your tea. | Нина про твой чай рассказывала. | flag `nina_gossip` | `nina_tea` |
| Ivan keeps praising his chairs. | Иван свои стулья нахваливал. | flag `ivan_pitch` | `ivan_chairs` |
| What if someone starts shooting? | А если кто-то начнёт стрелять? | — | `violence` |
| I should go. | Мне пора. | — | `bye` |

### `regulars` · neutral

- **ru:** Кто платит, тот и ходит. Кто должен — тоже ходит, только в углу сидит. Лица я запоминаю, имена не очень.
- **en:** People who pay. People who owe, too, but they sit in the corner. I remember faces. Names, not so much.

| Choice (en) | ru | next |
| --- | --- | --- |
| A bit creepy. | Жутковато. | `regulars_eerie` |
| Convenient. | Удобно. | `hub` |

### `regulars_eerie` · neutral

- **ru:** Это бар, а не церковь. Всякие сидят.
- **en:** It’s a bar, not a church. All kinds sit here.

| Choice (en) | ru | next |
| --- | --- | --- |
| Noted. | Учту. | `hub` |

### `about_pavel` · neutral

- **ru:** Павел? Зашёл один раз, спросил, во сколько закрываемся, и ушёл. Живёт по расписанию.
- **en:** Pavel? Came in once, asked what time we close, and left. He lives by the timetable.

| Choice (en) | ru | next |
| --- | --- | --- |
| Sounds like him. | Похоже на него. | `hub` |

### `nina_tea` · happy

- **ru:** Нина права, чай у меня хороший. Она бы и в блэкджек выиграла, если б ей хлебом разрешили ставить. Не разрешаю.
- **en:** Nina’s right, the tea is good. She’d win at blackjack, too, if I let her bet bread. I don’t.

| Choice (en) | ru | next |
| --- | --- | --- |
| Shame. | Жаль. | `hub` |

### `ivan_chairs` · neutral

- **ru:** Стулья у Ивана крепкие, я три взяла. Один пьяный уже швырнул свой об пол — целый.
- **en:** Ivan’s chairs are solid. I bought three. A drunk already threw one on the floor, and it survived.

| Choice (en) | ru | next |
| --- | --- | --- |
| Good advertising. | Хорошая реклама. | `hub` |

### `violence` · neutral

- **ru:** Пригибаюсь. Потом вытираю стойку. Потом звоню в уборку.
- **en:** I duck. Then I wipe the counter. Then I call the cleaners.

| Choice (en) | ru | next |
| --- | --- | --- |
| Cool-headed. | Хладнокровно. | `hub` |
| Understood. | Понял. | end |

### `bye` · neutral

- **ru:** Удачи. Хотя удача сюда заходит редко.
- **en:** Good luck. Though luck doesn’t come in here much.

| Choice (en) | ru | next |
| --- | --- | --- |
| Bye. | Пока. | end |

## Conductor Pavel (`conductor_pavel`)

Start: `greet`

### `greet` · neutral

- **ru:** Станция. Если по делу — слушаю. Если просто стоите, отойдите от путей.
- **en:** This is a station. If you have business, I’m listening. If you’re just standing around, step away from the tracks.

| Choice (en) | ru | requires | next |
| --- | --- | --- | --- |
| How do I ride? | Как проехать? | — | `how_ride` |
| Where does the train go? | Куда идёт поезд? | — | `destinations` |
| Can we talk? | Можно поговорить? | — | `hub` |
| Lena says hello. | Вам привет от Лены. | flag `lena_quiet` | `lena_hello` |
| Sorry, I’m leaving. | Извините, ухожу. | — | end |

### `how_ride` · neutral

- **ru:** Билет берёте в киоске на улице, потом на посадку. На рельсах не стоять.
- **en:** You buy a ticket at the kiosk outside, then you board. Don’t stand on the rails.

| Choice (en) | ru | effects | next |
| --- | --- | --- | --- |
| Got it. | Понятно. | setFlag `pavel_rules` | `hub` |
| How much? | Сколько стоит? | — | `price` |

### `price` · neutral

- **ru:** Пятнадцать. Скидок нет.
- **en:** Fifteen. No discounts.

| Choice (en) | ru | effects | next |
| --- | --- | --- | --- |
| Okay. | Ясно. | setFlag `pavel_rules` | `hub` |

### `destinations` · neutral

- **ru:** Город, пляж, ферма. Больше никуда. Между станциями ничего интересного нет.
- **en:** Town, beach, farm. That’s all. There’s nothing interesting between stations.

| Choice (en) | ru | next |
| --- | --- | --- |
| What’s at the farm? | А на ферме что? | `why_farm` |
| The beach in winter? | Пляж зимой? | `beach` |
| Clear. | Ясно. | `hub` |

### `why_farm` · neutral

- **ru:** Там Сергей, механик. Что в городе ломается, везут к нему. Грязи там много, но поезд из-за неё опаздывать не должен.
- **en:** Sergei the mechanic is out there. Whatever breaks in town gets taken to him. It’s muddy, but that’s no reason for the train to run late.

| Choice (en) | ru | next |
| --- | --- | --- |
| Understood. | Понял. | `hub` |

### `beach` · neutral

- **ru:** Пляж никуда не делся. Купаться или нет — ваше дело. Поезд ходит по расписанию.
- **en:** The beach hasn’t gone anywhere. Swim or don’t, that’s up to you. The train runs on schedule.

| Choice (en) | ru | next |
| --- | --- | --- |
| Okay. | Ясно. | `hub` |

### `hub` · neutral

- **ru:** Что-то ещё? Время идёт.
- **en:** Anything else? Time’s passing.

| Choice (en) | ru | requires | next |
| --- | --- | --- | --- |
| Why are you so strict? | Почему вы такой строгий? | — | `strict` |
| What about Lena? | Что скажете про Лену? | — | `about_lena` |
| And Olga? | А про Ольгу? | — | `about_olga` |
| Sergei asked for a wrench. | Сергей просил ключ. | flag `sergei_needs_wrench` | `about_sergei` |
| I already know the rules. | Правила я уже знаю. | flag `pavel_rules` | `knows_rules` |
| I should go. | Мне пора. | — | `bye` |

### `strict` · neutral

- **ru:** Работа такая. Поезд опозданий не прощает, значит, и я не должен.
- **en:** It’s the job. A train doesn’t forgive delays, so I can’t either.

| Choice (en) | ru | next |
| --- | --- | --- |
| That makes sense. | Понимаю. | `hub` |
| That’s a bit much. | Это чересчур. | `strict_hard` |

### `strict_hard` · neutral

- **ru:** Лучше строго, чем опоздать. Опоздание бьёт по всем.
- **en:** Better strict than late. A delay costs everybody.

| Choice (en) | ru | next |
| --- | --- | --- |
| Alright. | Ладно. | `hub` |

### `about_lena` · neutral

- **ru:** Лена работает аккуратно. Раз в месяц опаздывает на минуту и каждый раз делает такое лицо, будто это не её вина.
- **en:** Lena’s a careful worker. Once a month she’s a minute late, and every time she makes a face like it isn’t her fault.

| Choice (en) | ru | next |
| --- | --- | --- |
| I won’t tell her. | Я ей не скажу. | `hub` |

### `lena_hello` · neutral

- **ru:** Передайте, что привет принят. И что на работу лучше приходить вовремя, чем присылать приветы.
- **en:** Tell her the greeting is received. And that she’d do better arriving on time than sending hellos.

| Choice (en) | ru | next |
| --- | --- | --- |
| I’ll tell her. | Передам. | `hub` |
| You could be nicer. | Могли бы и помягче. | `lena_cruel` |

### `lena_cruel` · neutral

- **ru:** Расписание не я составлял. Я его просто читаю.
- **en:** I didn’t write the timetable. I just read it.

| Choice (en) | ru | next |
| --- | --- | --- |
| Understood. | Понял. | `hub` |

### `about_olga` · neutral

- **ru:** В бар не хожу. Мне вставать в пять.
- **en:** I don’t go to the bar. I get up at five.

| Choice (en) | ru | next |
| --- | --- | --- |
| Fair. | Логично. | `hub` |

### `about_sergei` · neutral

- **ru:** Пусть чинит. Только ключи на путях пусть не оставляет. Я один раз уже вытаскивал оттуда чужой инструмент.
- **en:** Let him fix things. Just tell him not to leave tools on the tracks. I’ve already pulled someone else’s tool out of there once.

| Choice (en) | ru | next |
| --- | --- | --- |
| I’ll warn him. | Предупрежу. | `hub` |

### `knows_rules` · happy

- **ru:** Хорошо. Значит, объявления кто-то читает. Редкость.
- **en:** Good. So someone actually reads the notices. That’s rare.

| Choice (en) | ru | next |
| --- | --- | --- |
| I try. | Стараюсь. | `hub` |

### `bye` · neutral

- **ru:** В дверях не стойте. Проходите.
- **en:** Don’t stand in the doorway. Move along.

| Choice (en) | ru | next |
| --- | --- | --- |
| Leaving. | Ухожу. | end |

## Neighbor Lena (`neighbor_lena`)

Start: `greet`

### `greet` · neutral

- **ru:** А, сосед. Если шуметь пришёл — не надо. Если по делу, говори потише.
- **en:** Oh, hi, neighbor. If you’re here to make noise, don’t. If it’s something else, keep your voice down.

| Choice (en) | ru | requires | next |
| --- | --- | --- | --- |
| I’ll be quieter after ten. | После десяти буду потише. | — | `quiet_deal` |
| How are you? | Как дела? | — | `how_are` |
| Let’s talk. | Поговорим? | — | `hub` |
| Pavel’s yelling again. | Павел опять кричит. | flag `pavel_rules` | `pavel_yell` |
| Alright, I’m off. | Ладно, пойду. | — | end |

### `quiet_deal` · happy

- **ru:** Вот и договорились. Я не вредная, просто мне в шесть утра на смену.
- **en:** There, that’s settled. I’m not being difficult, I just have a six a.m. shift.

| Choice (en) | ru | effects | next |
| --- | --- | --- | --- |
| Got it. | Понял. | setFlag `lena_quiet` | `hub` |
| Have a good shift. | Хорошей смены. | setFlag `lena_quiet` | end |

### `how_are` · neutral

- **ru:** Устала, если честно. Сплю плохо, на работе нервы. Приду домой — чай, и всё.
- **en:** Tired, honestly. I sleep badly and work wears me out. I get home, have some tea, and that’s it.

| Choice (en) | ru | next |
| --- | --- | --- |
| I can lend you some sugar. | Могу сахар одолжить. | `sugar` |
| Sounds rough. | Тяжело. | `hub` |

### `sugar` · happy

- **ru:** Спасибо, это мило. Но после десяти всё равно не греми.
- **en:** Thanks, that’s kind. But still, no banging around after ten.

| Choice (en) | ru | next |
| --- | --- | --- |
| Fair. | Справедливо. | `hub` |

### `hub` · neutral

- **ru:** Ну что? Только тихо, стены тонкие.
- **en:** So? Quietly, please. The walls are thin.

| Choice (en) | ru | requires | next |
| --- | --- | --- | --- |
| Where do you work? | Где ты работаешь? | — | `job` |
| What’s Pavel like? | Что за человек Павел? | — | `about_pavel` |
| What about Nina in the courtyard? | А Нина во дворе? | — | `about_nina` |
| What’s the deal with my apartment? | Что за квартира мне досталась? | — | `apartment` |
| I promised quiet. | Я же обещал тишину. | flag `lena_quiet` | `quiet_ok` |
| I should go. | Мне пора. | — | `bye` |

### `job` · neutral

- **ru:** На станции, в кассе. Бумаги, люди, свистки. Павел кричит, если на минуту опоздаешь. Иногда мне самой хочется на него наорать.
- **en:** At the station, in the ticket office. Paperwork, people, whistles. Pavel yells if you’re a minute late. Sometimes I’d like to yell right back.

| Choice (en) | ru | next |
| --- | --- | --- |
| I sympathize. | Сочувствую. | `hub` |
| Want me to tell him anything? | Что-нибудь ему передать? | `message` |

### `message` · neutral

- **ru:** Скажи ему, что минута — это не преступление. Он не послушает, но мне станет легче.
- **en:** Tell him a minute isn’t a crime. He won’t listen, but I’ll feel better.

| Choice (en) | ru | effects | next |
| --- | --- | --- | --- |
| I’ll tell him. | Передам. | setFlag `lena_quiet` | `hub` |

### `about_pavel` · neutral

- **ru:** Нормальный мужик, пока вовремя приходишь. Опоздаешь — запишет в журнал и два дня будет припоминать.
- **en:** He’s fine as long as you show up on time. Be late and he writes it in the logbook and brings it up for two days.

| Choice (en) | ru | next |
| --- | --- | --- |
| Sounds right. | Точно. | `hub` |

### `pavel_yell` · neutral

- **ru:** Знаю. На станции его и в кассе слышно. У меня потом весь вечер звон в ушах.
- **en:** I know. You can hear him all the way in the ticket office. My ears ring the rest of the evening.

| Choice (en) | ru | next |
| --- | --- | --- |
| Hang in there. | Держись. | `hub` |
| Maybe tea at Olga’s? | Может, чаю у Ольги? | `olga_suggest` |

### `olga_suggest` · neutral

- **ru:** Можно. Ольга нальёт и ничего не спросит. После смены это то, что надо.
- **en:** Could be. Olga will pour it and not ask questions. That’s what you want after a shift.

| Choice (en) | ru | next |
| --- | --- | --- |
| Got it. | Понял. | `hub` |

### `about_nina` · neutral

- **ru:** Нина голубей кормит. Принесёшь ей хлеба — будет к тебе добрая. А будешь шуметь — весь двор запомнит.
- **en:** Nina feeds the pigeons. Bring her bread and she’ll like you. Make noise and the whole courtyard will remember it.

| Choice (en) | ru | next |
| --- | --- | --- |
| I’ll remember. | Запомню. | `hub` |

### `apartment` · neutral

- **ru:** Жить можно. Обставить можно, у Ивана мебель есть. Только не собирай ничего в три часа ночи, у меня смена, а не концерт.
- **en:** It’s livable. You can furnish it, Ivan sells furniture. Just don’t put anything together at three in the morning. I have a shift, not a concert.

| Choice (en) | ru | next |
| --- | --- | --- |
| Is Ivan’s furniture any good? | А у Ивана мебель нормальная? | `ivan_quiet` |
| Okay. | Ладно. | `hub` |

### `ivan_quiet` · neutral

- **ru:** Нормальная. Только тяжёлая. Уронишь на лестнице — весь дом услышит.
- **en:** Decent. Heavy, though. Drop it on the stairs and the whole building will hear.

| Choice (en) | ru | next |
| --- | --- | --- |
| I won’t. | Не уроню. | `hub` |

### `quiet_ok` · happy

- **ru:** Вот видишь, можно быть нормальным соседом. Редко, но можно.
- **en:** See? You can be a decent neighbor. It doesn’t happen often, but it can.

| Choice (en) | ru | next |
| --- | --- | --- |
| I’m trying. | Стараюсь. | `hub` |

### `bye` · neutral

- **ru:** Иди, только дверью не хлопай.
- **en:** Go on. Just don’t slam the door.

| Choice (en) | ru | next |
| --- | --- | --- |
| Bye. | Пока. | end |

## Mechanic Sergei (`mechanic_sergei`)

Start: `greet`

### `greet` · neutral

- **ru:** Чего надо? Если помочь — давай. Если просто смотреть, отойди, тут трактор разобран.
- **en:** What do you need? If you want to help, fine. If you’re just looking, step back, there’s a tractor in pieces here.

| Choice (en) | ru | requires | effects | next |
| --- | --- | --- | --- | --- |
| I can help. | Могу помочь. | — | — | `help` |
| Just walking around. | Просто гуляю. | — | — | `walking` |
| Let’s talk. | Поговорим? | — | — | `hub` |
| I brought a wrench. | Я ключ принёс. | item `wrench` | takeItem `wrench`, setFlag `helped_sergei` | `wrench_thanks` |
| I already brought you a wrench. | Я тебе ключ уже приносил. | flag `helped_sergei` | — | `already_helped` |
| I’ll go. | Пойду. | — | — | end |

### `help` · neutral

- **ru:** Мне нужен гаечный ключ. Мой пропал, а пальцами много не открутишь.
- **en:** I need a wrench. Mine’s gone missing, and you can’t turn much with your fingers.

| Choice (en) | ru | requires | effects | next |
| --- | --- | --- | --- | --- |
| I’ll look for one. | Поищу. | — | setFlag `sergei_needs_wrench` | `help_hint` |
| Here you go. | Вот, держи. | item `wrench` | takeItem `wrench`, setFlag `helped_sergei` | `wrench_thanks` |
| Not now. | Не сейчас. | — | — | `hub` |

### `help_hint` · neutral

- **ru:** У Ивана в магазине спроси. Он говорит, что торгует одной мебелью, но железки у него где-то водятся.
- **en:** Ask Ivan at the shop. He says he only sells furniture, but he’s got hardware somewhere.

| Choice (en) | ru | next |
| --- | --- | --- |
| I’ll go. | Схожу. | end |
| One more question. | Ещё вопрос. | `hub` |

### `walking` · neutral

- **ru:** Гуляй. Только по грядкам не ходи и под ноги смотри, тут болты валяются.
- **en:** Walk around. Just stay off the beds and watch your step, there are bolts all over the ground.

| Choice (en) | ru | next |
| --- | --- | --- |
| I’ll be careful. | Буду осторожен. | `hub` |
| Alright. | Ладно. | end |

### `wrench_thanks` · happy

- **ru:** Вот это дело. Теперь работа пойдёт. Держи монету, это не зарплата, просто спасибо.
- **en:** Now we’re talking. Work can actually get done. Here’s a coin. Not wages, just thanks.

| Choice (en) | ru | effects | next |
| --- | --- | --- | --- |
| Thanks. | Спасибо. | giveItem `coin` | `hub` |
| I don’t need money. | Деньги не нужны. | — | `no_coin` |

### `no_coin` · neutral

- **ru:** Как знаешь. Тогда заходи просто так, поболтаем.
- **en:** Suit yourself. Come by anytime, then, we can talk.

| Choice (en) | ru | next |
| --- | --- | --- |
| I will. | Зайду. | `hub` |

### `already_helped` · happy

- **ru:** Помню. С тех пор ключ у меня. Обычно люди приходят только когда им что-то нужно.
- **en:** I remember. I’ve had the wrench ever since. Usually people only show up when they want something.

| Choice (en) | ru | next |
| --- | --- | --- |
| Glad to hear it. | Рад. | `hub` |
| Bye. | Пока. | end |

### `hub` · neutral

- **ru:** Говори. Только без бумажек, у меня руки заняты.
- **en:** Go ahead. Just no paperwork, my hands are full.

| Choice (en) | ru | requires | next |
| --- | --- | --- | --- |
| What are you fixing? | Что чинишь? | — | `fixing` |
| About the train. | Про поезд. | — | `train` |
| About Pavel. | Про Павла. | — | `about_pavel` |
| What’s going on in town? | Что там в городе? | — | `town` |
| Where do I get a wrench? | Где взять ключ? | flag `sergei_needs_wrench` | `help_hint` |
| I already gave you the wrench. | Я ж тебе ключ отдал. | flag `helped_sergei` | `already_helped` |
| I should go. | Мне пора. | — | `bye` |

### `fixing` · neutral

- **ru:** Что сломалось, то и чиню. Трактор, прицеп, иногда у соседей насос. Вчера вот сцепку менял.
- **en:** Whatever’s broken. Tractor, trailer, sometimes a neighbor’s pump. Yesterday I replaced a hitch.

| Choice (en) | ru | next |
| --- | --- | --- |
| I see. | Понятно. | `hub` |
| Does it break often? | Часто ломается? | `breaks` |

### `breaks` · neutral

- **ru:** Постоянно. Чем люди больше торопятся, тем больше ломают. Мне это на руку.
- **en:** All the time. The more people rush, the more they break. Works out fine for me.

| Choice (en) | ru | next |
| --- | --- | --- |
| Makes sense. | Логично. | `hub` |

### `train` · neutral

- **ru:** Поезд понятный: едет или не едет. С людьми сложнее. Поэтому я больше по железу.
- **en:** A train’s straightforward. It runs or it doesn’t. People are harder. That’s why I stick to machines.

| Choice (en) | ru | next |
| --- | --- | --- |
| I get it. | Понимаю. | `hub` |

### `about_pavel` · neutral

- **ru:** Павел орёт на опоздавших, я на ржавчину. Оба правы, обоим не до шуток.
- **en:** Pavel yells at latecomers, I yell at rust. We’re both right, and neither of us is any fun.

| Choice (en) | ru | requires | next |
| --- | --- | --- | --- |
| He told me about tools left on the tracks. | Он говорил про ключи на путях. | flag `pavel_rules` | `pavel_track` |
| Fair. | Ясно. | — | `hub` |

### `pavel_track` · neutral

- **ru:** Было один раз. Оставил ключ на путях, поезд проехал, и ключа не стало. С тех пор не оставляю.
- **en:** It happened once. I left a wrench on the tracks, a train ran over it, and that was the end of the wrench. I don’t do that anymore.

| Choice (en) | ru | next |
| --- | --- | --- |
| Lesson learned. | Урок усвоен. | `hub` |

### `town` · neutral

- **ru:** В городе асфальт и суета. Здесь грязь, но тихо. Мне так больше нравится.
- **en:** In town it’s pavement and noise. Out here it’s mud, but it’s quiet. I like it better.

| Choice (en) | ru | next |
| --- | --- | --- |
| Same here. | Мне тоже. | `hub` |
| Sometimes you need the town. | Иногда город нужен. | `need_town` |

### `need_town` · neutral

- **ru:** Нужен, конечно. Ивану за мебелью, Ольге за чаем. Но потом возвращайся.
- **en:** Sure you do. Ivan for furniture, Olga for tea. Then come back.

| Choice (en) | ru | next |
| --- | --- | --- |
| I will. | Вернусь. | `hub` |

### `bye` · neutral

- **ru:** Давай. Если услышишь скрежет, это я без ключа.
- **en:** See you. If you hear grinding, that’s me without a wrench.

| Choice (en) | ru | next |
| --- | --- | --- |
| Will do. | Услышу. | end |

## Joffery Hopstein (`epstein_island`)

Start: `greet`. Graph: [content/dialogue/epstein_island.json](../content/dialogue/epstein_island.json).

The authored tree in JSON matches the polished draft: Moldova backstory, music branch, Trump and Musk branches, island line, and the delivery job. The only implementation-specific addition is two return choices on `greet` so the current dialogue runner can actually reach `job_done` and `job_opened` after the player leaves with the parcel.

Job wiring in the shipped graph:

| Choice / node | Effects / note |
| --- | --- |
| `job_offer` -> `I'll do it.` | `setFlag epstein_job_active`, `giveItem sealed_parcel` |
| `job_contents` -> `Understood.` | `setFlag epstein_job_active`, `giveItem sealed_parcel` |
| `job_pay` -> `I'll take the coin.` | `setFlag epstein_job_active`, `giveItem sealed_parcel`, `giveItem coin` |
| `job_pay` -> `Favor is fine.` | `setFlag epstein_job_active`, `giveItem sealed_parcel` |
| `job_accept` | Concrete line filled in as station kiosk -> courtyard bench |
| `greet` -> `I left it where you said.` | `takeItem sealed_parcel`, `giveItem coin`, `setFlag epstein_job_complete` -> `job_done` |
| `greet` -> `I opened it.` | `takeItem sealed_parcel`, `setFlag epstein_job_failed` -> `job_opened` |

`job_done` uses portrait `happy`.
