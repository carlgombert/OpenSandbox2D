#!/usr/bin/env python3
"""Generate the jobs owned businesses offer (docs/business.md).

Each job is a short mission that takes the owner out into the world:
  * a counter shift at the venue's real counter (minigame kind "counter"), or
  * an errand built from existing mechanics (hens, deliveries, the squat rack).

Writes, from the tables below:
  content/data/business/jobs.json           job board entries (pay, buzz, mission id)
  content/data/business/minigames.json      counter shifts and other job minigames
  content/story/spots_business.json         the prompts at counters and pick-up/drop-off points
  content/story/missions/90_biz_*.json      one mission per job (group "business")

Run from the repo root: python3 tools/gen_business_jobs.py
"""
import json
import os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
MISSIONS = os.path.join(ROOT, "content", "story", "missions")

# ticker: (job slug, title, giver npc, pitch, map, x, y, place label, minigame title, rush line, pay)
SHIFTS = {
    "RFM": ("bake_counter", "Sell the morning bake", "mechanic_sergei",
            "Dusya's off sick and the bread won't sell itself. Mind the table at the farmhouse for an hour?",
            "interior_farmhouse", 10, 7.5, "The bread table", "MORNING BAKE", "The early train's in. Everyone wants rye.", 25),
    "STYL": ("mind_shop", "Mind the shop for Vika", None,
             "Vika has a fitting across town. Somebody has to watch the till and keep Arkady's chair busy.",
             "interior_clothes", 10, 8, "Shop counter", "SATURDAY SHOP", "A wedding party just walked in.", 25),
    "IVNF": ("showroom", "Cover the showroom", "shopkeeper_ivan",
             "Ivan needs an afternoon at the wholesaler. He says don't sell anything below the price on the tag.",
             "interior_shop", 6, 6.5, "Showroom counter", "SHOWROOM", "Three couples from Block 7, all moving in.", 25),
    "TCF": ("parcel_window", "Work the parcel window", "guard_valera",
            "Valera's doing inspections all day. The window needs somebody who can read a label.",
            "interior_customs", 8, 7.5, "Parcel window", "PARCEL WINDOW", "The Moscow van just unloaded.", 30),
    "CMOT": ("darts_night", "Pour on darts night", None,
             "League night and the bar's one short. Pour, take the money, keep the darts players happy.",
             "interior_como_tap", 19, 8.5, "Behind the bar", "DARTS NIGHT", "The away team's here.", 30),
    "RHT": ("work_bar", "Work the bar for Barbu", "casino_barbu",
            "Olga wants a night off. Barbu wants someone she can see from the office.",
            "interior_bar", 4, 5.5, "The bar", "BAR SHIFT", "A table just won at roulette. Rounds for everyone.", 30),
    "AQR": ("school_trip", "Sell tickets on school-trip day", None,
            "Two coaches from Tiraspol at ten. The curator can't do tickets and the eels.",
            "interior_aquarium", 11, 21, "Ticket desk", "SCHOOL TRIP", "Second coach is early.", 30),
    "RPW": ("orders_desk", "Mind the orders desk", "foreman_tamara",
            "Tamara's on the floor all day. Buyers keep turning up at the office wanting their orders.",
            "interior_factory_office", 6.5, 6.5, "Orders desk", "ORDERS DESK", "A truck from Tiraspol, three buyers in it.", 30),
    "RECW": ("front_desk", "Run the front desk", None,
             "Exam week. Half the university is here at seven in the morning wanting day passes.",
             "interior_recwell", 21, 14.5, "Front desk", "FRONT DESK", "The morning lecture just let out.", 30),
    "ARMS": ("cover_counter", "Cover the counter", "gun_clerk",
             "Opening day of the hunting season. The manager needs a second pair of hands.",
             "interior_gunshop", 8, 7.5, "Shop counter", "OPENING DAY", "The hunting club's here, all of it.", 35),
    "CLIN": ("reception", "Help at reception", "receptionist_peter",
             "Flu season. Peter is drowning in appointment cards.",
             "interior_clinic", 7.5, 6.5, "Reception", "RECEPTION", "The factory sent its whole shift for check-ups.", 35),
    "CHPT": ("lunch_rush", "Cover the lunch rush", "chipotle_zoya",
             "Two of mine called in sick and the 12:40 is due. Get behind the counter?",
             "interior_chipotle", 27.5, 13.5, "Register", "LUNCH RUSH", "The 12:40 just pulled in.", 40),
    "ARNA": ("kickoff", "Sell tickets before kick-off", None,
             "Derby day. The ticket desk opens in an hour and the regular girl's at her sister's wedding.",
             "interior_arena_lobby", 14, 7.5, "Ticket desk", "KICK-OFF", "Away fans off the bus.", 40),
    "DRF": ("ticket_window", "Cover a ticket window", "conductor_pavel",
            "Pavel can't sell tickets and run the 640 at once. He's tried.",
            "interior_station", 5, 4.5, "Ticket window", "TICKET WINDOW", "The Moscow Express is boarding.", 40),
    "MHOT": ("front_desk", "Cover the front desk", "hotel_clerk_lyuda",
             "A delegation checks in at six. Lyuda needs someone on the desk while she does the keys.",
             "interior_moscow_hotel", 15, 7.5, "Front desk", "CHECK-IN", "The delegation's bus is outside.", 45),
    "CTRK": ("cashier_cage", "Run the cashier cage", "host_rustam",
             "Friday night. Rustam wants the owner in the cage where the money is.",
             "interior_moscow_casino", 3.5, 6.5, "Cashier cage", "FRIDAY NIGHT", "A high roller just cashed out.", 50),
    "PBB": ("teller_window", "Cover a teller window", "teller_kostya",
            "Payday. Kostya says it's the best day for selling deposit accounts and the worst for queues.",
            "interior_moscow_bank", 24, 6.5, "Teller window", "PAYDAY", "The ministry got paid.", 50),
}

SHIFT_BUZZ = 30


def errand_hens():
    jid = "chpt_hens"
    return {
        "job": {"id": jid, "ticker": "CHPT", "kind": "errand", "titleEn": "Chicken run",
                "pitchEn": "The poultry van didn't come. Sergei says we can have three hens if we catch them ourselves.",
                "whereEn": "The farm, then back to Chipotle", "pay": 45, "buzz": 45, "minStars": 1, "icon": "icon_chicken"},
        "giver": "chipotle_zoya",
        "objectives": [
            {"id": "catch", "en": "Catch three of Sergei's hens.",
             "hint": "Farm stop. Sprint at a hen until she's out of breath, then grab her. Don't shoot in Sergei's yard.",
             "done": {"any": [{"item": "chicken", "min": 3}, {"flag": f"bizjob_{jid}_delivered"}]},
             "target": {"map": "farm", "x": 11, "y": 21, "label": "The hen yard"}},
            {"id": "deliver", "en": "Bring the hens to Zoya at the register.",
             "done": {"flag": f"bizjob_{jid}_delivered"},
             "target": {"map": "interior_chipotle", "x": 27, "y": 13, "label": "Register"}},
        ],
        "spots": [
            {"id": f"biz_{jid}_deliver", "map": "interior_chipotle", "x": 27.5, "y": 13.5, "radius": 2.0,
             "prompt": "Hand the hens to Zoya",
             "show": {"flag": f"mission_biz_{jid}_active", "item": "chicken", "min": 3, "notFlag": f"bizjob_{jid}_delivered"},
             "effects": [{"takeItem": "chicken", "count": 3}, {"setFlag": f"bizjob_{jid}_delivered"},
                         {"toast": "Zoya takes the hens round the back without a word."}]},
        ],
        "noPolice": ["farm"],
    }


def errand_squat():
    jid = "recw_squat_demo"
    return {
        "job": {"id": jid, "ticker": "RECW", "kind": "errand", "titleEn": "Show the new members leg day",
                "pitchEn": "Six new members signed up and none of them have touched the squat rack. Show them how it's done.",
                "whereEn": "RecWell, the squat rack", "pay": 30, "buzz": 40, "minStars": 1, "icon": "ui_trophy"},
        "giver": None,
        "objectives": [
            {"id": "lift", "en": "Do a set on the squat rack while the new members watch.",
             "hint": "Click or press Space at the bottom of each rep.",
             "done": {"flag": f"bizjob_{jid}_done"},
             "target": {"map": "interior_recwell", "x": 8, "y": 6, "label": "Squat rack"}},
        ],
        "spots": [
            {"id": f"biz_{jid}", "map": "interior_recwell", "x": 8, "y": 6, "radius": 1.8,
             "prompt": "Show them a proper squat",
             "show": {"flag": f"mission_biz_{jid}_active", "notFlag": f"bizjob_{jid}_done"},
             "effects": [{"minigame": f"biz_{jid}"}], "repeat": True},
        ],
        "minigame": {"id": f"biz_{jid}", "kind": "squat", "title": "LEG DAY DEMO",
                     "hint": "SPACE or click at the bottom of each rep. Six good ones.",
                     "reps": 6, "strikes": 4, "cycle": 2.1, "fatigue": 0.05, "zone": 0.22,
                     "zoneShrink": 0.01, "minZone": 0.1,
                     "onWin": [{"setFlag": f"bizjob_{jid}_done"},
                               {"toast": "The new members clap. One of them asks if you do personal training."}],
                     "onLose": [{"toast": "The bar wins this one. Take a breath and go again."}]},
    }


def errand_delivery(jid, ticker, title, pitch, where, giver, item, pick, drop, pick_prompt, drop_prompt,
                    pick_en, drop_en, done_toast, pay, buzz, min_stars, icon, count=1):
    """Pick something up at one place and take it to another."""
    have = {"item": item, "min": count} if count > 1 else {"item": item}
    return {
        "job": {"id": jid, "ticker": ticker, "kind": "errand", "titleEn": title, "pitchEn": pitch,
                "whereEn": where, "pay": pay, "buzz": buzz, "minStars": min_stars, "icon": icon},
        "giver": giver,
        "objectives": [
            {"id": "pick_up", "en": pick_en,
             "done": {"any": [have, {"flag": f"bizjob_{jid}_delivered"}]},
             "target": {"map": pick[0], "x": pick[1], "y": pick[2], "label": pick[3]}},
            {"id": "deliver", "en": drop_en,
             "done": {"flag": f"bizjob_{jid}_delivered"},
             "target": {"map": drop[0], "x": drop[1], "y": drop[2], "label": drop[3]}},
        ],
        "spots": [
            {"id": f"biz_{jid}_pick", "map": pick[0], "x": pick[1], "y": pick[2], "radius": 2.0,
             "prompt": pick_prompt,
             "show": {"flag": f"mission_biz_{jid}_active", "notFlag": f"bizjob_{jid}_delivered",
                      "not": have},
             "effects": [{"giveItem": item, "count": count}], "repeat": True},
            {"id": f"biz_{jid}_drop", "map": drop[0], "x": drop[1], "y": drop[2], "radius": 2.0,
             "prompt": drop_prompt,
             "show": dict({"flag": f"mission_biz_{jid}_active", "notFlag": f"bizjob_{jid}_delivered"}, **have),
             "effects": [{"takeItem": item, "count": count}, {"setFlag": f"bizjob_{jid}_delivered"},
                         {"toast": done_toast}], "repeat": True},
        ],
    }


ERRANDS = [
    errand_hens(),
    errand_squat(),
    errand_delivery(
        "ivnf_admin_delivery", "IVNF", "Deliver an order to the Administration",
        "The Administration ordered new curtain rails for the notary's window. Ivan won't close the shop to carry them over.",
        "Ivan's, then the Administration", "shopkeeper_ivan", "sealed_parcel",
        ("interior_shop", 6, 6.5, "Ivan's counter"), ("interior_admin", 17, 6, "Notary's window"),
        "Take the order from Ivan's counter", "Hand over the curtain rails",
        "Collect the order at Ivan's counter.", "Take it to the notary's window at the Administration.",
        "Signed for in triplicate. The notary says the old rails were fine.", 40, 40, 1, "icon_sealed_parcel"),
    errand_delivery(
        "rfm_bread_round", "RFM", "Bread round",
        "Olga at the bar takes three loaves a day. The van's broken, so today somebody walks them over.",
        "The farmhouse, then the bar", "mechanic_sergei", "bread",
        ("interior_farmhouse", 10, 7.5, "The bread table"), ("interior_bar", 4, 5.5, "The bar"),
        "Pick up three loaves", "Leave the bread with Olga",
        "Pick up three loaves at the farmhouse.", "Take them to Olga at the bar.",
        "Olga squeezes every loaf before she signs.", 30, 35, 1, "icon_bread", count=3),
    errand_delivery(
        "tcf_moscow_letter", "TCF", "Urgent letter to Moscow",
        "A bonded letter has to be in Moscow today. The courier quit. Valera says you have a ticket and two legs.",
        "Customs, then Moscow station", "guard_valera", "courier_envelope",
        ("interior_customs", 8, 7.5, "Parcel window"), ("interior_moscow_station", 36, 16.5, "Station kiosk"),
        "Take the bonded letter", "Hand the letter to the kiosk",
        "Collect the letter at the customs window.", "Take it to the press kiosk in Moscow station.",
        "The kiosk woman stamps it, then sells you a newspaper.", 90, 60, 2, "icon_courier_envelope"),
    errand_delivery(
        "mhot_guest_luggage", "MHOT", "Fetch a guest's luggage",
        "A guest left his cases at the station and won't go back for them. Lyuda says he tips well.",
        "Moscow station, then the hotel", "hotel_clerk_lyuda", "porter_suitcases",
        ("interior_moscow_station", 35, 10.5, "Left luggage"), ("interior_moscow_hotel", 15, 7.5, "Front desk"),
        "Pick up the guest's cases", "Hand the cases to Lyuda",
        "Collect the cases at Moscow station.", "Bring them to the hotel front desk.",
        "Lyuda sends the cases up. The guest does tip well.", 60, 45, 1, "icon_porter_suitcases"),
]


def mission(jid, title, giver, summary, objectives, no_police=None):
    m = {
        "id": f"biz_{jid}",
        "title": title,
        "group": "business",
    }
    if giver:
        m["giver"] = giver
    m["summary"] = summary
    if no_police:
        m["noPolice"] = no_police
    m["start"] = {"flag": f"bizjob_{jid}_go"}
    m["ordered"] = True
    m["objectives"] = objectives
    m["onComplete"] = [{"clearFlag": f"bizjob_{jid}_go"}]
    m["replay"] = {"clear": [f"bizjob_{jid}_*"], "start": [{"setFlag": f"bizjob_{jid}_go"}]}
    return m


def main():
    jobs, minigames, spots = [], [], []
    for old in os.listdir(MISSIONS):
        if old.startswith("90_biz_"):
            os.remove(os.path.join(MISSIONS, old))

    missions = {}
    for ticker, (slug, title, giver, pitch, mp, x, y, label, mg_title, rush, pay) in SHIFTS.items():
        jid = f"{ticker.lower()}_{slug}"
        jobs.append({"id": jid, "ticker": ticker, "kind": "shift", "titleEn": title, "pitchEn": pitch,
                     "whereEn": label, "pay": pay, "buzz": SHIFT_BUZZ, "minStars": 1, "icon": "ui_coin",
                     "mission": f"biz_{jid}"})
        minigames.append({"id": f"biz_{jid}", "kind": "counter", "title": mg_title,
                          "hint": "Pick what they ask for, then hand it over.", "ticker": ticker,
                          "rush": rush, "onWin": [{"setFlag": f"bizjob_{jid}_worked"}]})
        spots.append({"id": f"biz_{jid}", "map": mp, "freePlay": True, "x": x, "y": y, "radius": 2.0,
                      "prompt": "Take over the counter",
                      "show": {"flag": f"mission_biz_{jid}_active", "notFlag": f"bizjob_{jid}_worked"},
                      "effects": [{"minigame": f"biz_{jid}"}], "repeat": True})
        missions[jid] = mission(jid, title, giver, pitch, [
            {"id": "work", "en": "Take over behind the counter.",
             "hint": "Pick each customer's order onto the tray, then hand it over.",
             "done": {"flag": f"bizjob_{jid}_worked"},
             "target": {"map": mp, "x": x, "y": y, "label": label}}])

    for e in ERRANDS:
        job = e["job"]
        jid = job["id"]
        job["mission"] = f"biz_{jid}"
        jobs.append(job)
        for s in e["spots"]:
            s = dict(s)
            s["freePlay"] = True
            spots.append({k: s[k] for k in ["id", "map", "freePlay"] + [k for k in s if k not in ("id", "map", "freePlay")]})
        if "minigame" in e:
            minigames.append(e["minigame"])
        missions[jid] = mission(jid, job["titleEn"], e.get("giver"), job["pitchEn"], e["objectives"], e.get("noPolice"))

    for jid, m in missions.items():
        with open(os.path.join(MISSIONS, f"90_biz_{jid}.json"), "w") as f:
            json.dump(m, f, indent=2, ensure_ascii=False)
            f.write("\n")

    def write(path, data):
        with open(os.path.join(ROOT, path), "w") as f:
            json.dump(data, f, indent=2, ensure_ascii=False)
            f.write("\n")

    write("content/data/business/jobs.json", jobs)
    write("content/data/business/minigames.json", {"minigames": minigames})
    write("content/story/spots_business.json", {"spots": spots})
    print(f"{len(jobs)} jobs, {len(minigames)} minigames, {len(spots)} spots, {len(missions)} missions")


if __name__ == "__main__":
    main()
