"""The story cases: the client's "story" route plays the single-player story's missions as a player would,
answering every popup and offer, talking to the characters the mission puts in the base, launching, fighting what
is hostile, docking with the lanes, gates and bases its objectives point at, and keeping formation when one points
at a friendly ship. The player's ship cannot be damaged. A case passes once the story reaches the state that ends
its missions, having taken its branch (heard the lines only that branch has), and the player has flown back to
Planet Manhattan by the best path and docked.

In Mission 1, once Juni has given the player the Starflier, the player sells a Justice Mk I, the shield batteries and
the nanobots, mounts two Justice Mk II and buys 8 water; it tractors the construction machinery dropped after the
Order fight, and at Pittsburgh sells the cargo and its last Justice Mk I and mounts an Adv. Starbeam.

    story:m01a            a new game through Mission 1; after the pirates break the lane to Pittsburgh the player
                          fights them near the transport, then re-enters formation as asked and goes with the
                          convoy (King's line DX_M01_0640_KING, or 0640B if the second transport was lost)
    story:m01b            ... stays out of formation, so the convoy leaves without the player (DX_M01_0630_KING),
                          who leaves the next wave of pirates alone and takes the lane alone, so there is no bonus
                          at Pittsburgh (DX_M01_0690_KING, or 0690C if the second transport was lost)
    story:m01c            ... as m01b, but the player destroys the wave's fighters before taking the lane, for the
                          bonus (DX_M01_0690B_KING)
    story:m01d            ... as m01a, from the save Mission 1 makes on arriving at Fort Bush, so the player comes
                          to the USV Brandt from where that save puts it; in every case the player must keep its
                          slot in the Brandt's formation and enter the trade lanes with it
    story:m02             Mission 2, from a save at Planet Manhattan with it loaded (as Mission 1 and the worth
                          it asks for leave it), in a Patriot with four Justice Mk III, an Adv. Sentry shield, a
                          thruster, and a drone mine launcher and a countermeasure dropper with 20 rounds each
    story:m03 ... m13     each later mission, from a save at the base where it is offered with it loaded, in a
                          Dagger with the Rogues' class 4 Raphael on its two class 4 hardpoints, their class 3 Drail
                          on the other two and a Badariel turret, an Adv. Guardian shield (class 4 graviton), a
                          thruster, and drone mines and a countermeasure dropper with 20 rounds each; the case
                          passes once the story is past the mission
"""

import os

import client

TIMEOUT = 3600.0
BASE = "Li01_01_Base"
MISSION_02_LOADED = 7
DAGGER_LOADOUT = [f"equip = fc_lr_gun01_mark02, HpWeapon0{slot}" for slot in (1, 2)] + [
    f"equip = fc_lr_gun01_mark03, HpWeapon0{slot}" for slot in (3, 4)] + [
    "equip = fc_lr_turret01_mark02, HpTurret01", "equip = shield01_mark04_lf, HpShield01",
    "equip = ge_s_thruster_01, HpThruster01", "equip = mine01_mark01, HpMine01", "cargo = mine01_mark01_ammo, 20",
    "equip = ge_s_cm_01, HpCM01", "cargo = ge_s_cm_01_ammo, 20"]
HAWK_LOADOUT = [f"equip = li_gun01_mark06, HpWeapon0{slot}" for slot in (1, 2)] + [
    f"equip = li_gun01_mark05, HpWeapon0{slot}" for slot in (3, 4)] + [
    "equip = shield01_mark06_lf, HpShield01",
    "equip = ge_s_thruster_01, HpThruster01", "equip = mine01_mark01, HpMine01", "cargo = mine01_mark01_ammo, 20",
    "equip = ge_s_cm_01, HpCM01", "cargo = ge_s_cm_01_ammo, 20"]   # 2 Vengeance Mk III, 2 Vengeance Mk II
ANUBIS_LOADOUT = [f"equip = fc_or_gun01_mark02, HpWeapon0{slot}" for slot in range(1, 7)] + [
    "equip = fc_or_turret01_mark01, HpTurret01", "equip = order_shield, HpShield01",
    "equip = order_thruster, HpThruster01", "equip = mine01_mark01, HpMine01", "cargo = mine01_mark01_ammo, 20",
    "equip = ge_s_cm_01, HpCM01", "cargo = ge_s_cm_01_ammo, 20"]   # 6 Death's Hand Mk II, Death's Hand Turret Mk I
LATER_SHIPS = [(9, "oe_package", ANUBIS_LOADOUT), (8, "gf4_package", HAWK_LOADOUT), (3, "bwf_package", DAGGER_LOADOUT)]
LATER_MISSIONS = {3: "Li01_01_Base", 4: "Li01_01_Base", 5: "Br01_01_Base", 6: "Br05_01_Base", 7: "Br04_01_Base",
                  8: "Ku01_05_Base", 9: "Ku06_01_Base", 10: "Ku06_01_Base", 11: "Li04_06_Base", 12: "Li01_15_Base",
                  13: "St01_01_Base"}   # where each is offered
MISSION_FILES = ["M01A/m01a.ini", "M01B/m01b.ini"] + [f"M{number:02}/m{number:02}.ini" for number in range(2, 14)]
REPUTATIONS = {"rep_hostile_maximum": -1.0, "rep_hostile_threshold": -0.6, "rep_neutral_hostile": -0.2, "rep_neutral": 0.0,
               "rep_neutral_friendly": 0.2, "rep_friend_threshold": 0.6, "rep_friend_maximum": 1.0}
FORT_BUSH_SAVE = "w_tutorialsave"   # the trigger Mission 1 saves at on arriving at Fort Bush
FORT_BUSH_CARGO = ["cargo = commodity_water, 8"]   # what the player buys at Planet Manhattan before
MISSION_2_LOADOUT = [f"equip = li_gun01_mark03, HpWeapon0{slot}" for slot in range(1, 5)] + [
    "equip = shield01_mark02_lf, HpShield01", "equip = ge_s_thruster_01, HpThruster01",
    "equip = mine01_mark01, HpMine01", "cargo = mine01_mark01_ammo, 20",
    "equip = ge_s_cm_01, HpCM01", "cargo = ge_s_cm_01_ammo, 20"]   # a Patriot with 4 Justice Mk III


def story_reputation(number):
    """{group: reputation} of the player after the missions before this one: the last Act_SetRep for the
    player towards each group in those missions' files."""
    reputation = {}
    for path in MISSION_FILES[:number]:
        for _, entries in client.read_ini(f"{client.DATA}/MISSIONS/{path}"):
            for value in entries.get("act_setrep", []):
                if str(value[0]).lower() == "player":
                    level = value[2]
                    reputation[str(value[1]).lower()] = REPUTATIONS.get(level.lower(), 0.0) if isinstance(level, str) else float(level)
    return reputation


def cases(options):
    """story:..."""
    world = client.initial_world()
    groups = client.group_names(world)

    def new_game():
        return client.make_save({"description": "LibertyTestStory"}, groups, world)

    def at_fort_bush():
        values = {"system": "Li01", "pos": "3723, -255, -50098", "rotate": "0, -58, 0", "description": "LibertyTestStory",
                  "money": 10}
        houses = {str(value[1]).lower(): float(value[0]) for _, entries in
                  client.read_ini(os.path.join(client.REPOSITORY, "Rust", "liberty-host", "newplayer.fl"))
                  for value in entries.get("house", [])}
        mission = "[MissionState]\r\nmission_accepted = 1\r\n\r\n" \
                  f"[TriggerSave]\r\ntrigger = {client.create_id(FORT_BUSH_SAVE)}\r\n\r\n" \
                  "[Mission01aSave]\r\nMissionStateNum = 3\r\n\r\n" \
                  "[StoryInfo]\r\nship_bought = false\r\nMission = Mission_01a\r\nMissionNum = 2\r\n" \
                  "delta_worth = -1.000000\r\n\r\n"
        with open(os.path.join(client.TESTS, "template.fl"), encoding="latin-1") as file:
            equipment = [line.strip() for line in file if line.startswith(("equip", "cargo"))] + FORT_BUSH_CARGO
        return client.make_save(values, groups, world, equipment, houses) + mission.encode("latin-1")

    def after_mission_1():
        ship, package = client.read_package("lf_package")
        equipment = [line for line in package if not line.startswith("equip = shield")] + MISSION_2_LOADOUT
        save = client.make_save({"system": "Li01", "pos": None, "base": BASE, "last_base": BASE, "ship_archetype": ship,
                                 "description": "LibertyTestStory", "rank": 1, "money": 2000}, groups, world, equipment)
        story = f"[StoryInfo]\r\nship_bought = false\r\nMission = Mission_02\r\nMissionNum = {MISSION_02_LOADED}\r\n" \
                "delta_worth = -1.000000\r\n\r\n"
        return save + story.encode("latin-1")

    def at_mission(number):
        base = LATER_MISSIONS[number]

        def save():
            package_name, loadout = next((package, loadout) for first, package, loadout in LATER_SHIPS if number >= first)
            ship, package = client.read_package(package_name)
            equipment = [line for line in package if not line.startswith("equip = shield")] + loadout
            values = {"system": base[:4], "pos": None, "base": base, "last_base": base, "ship_archetype": ship,
                      "description": "LibertyTestStory", "rank": 2 * number, "money": 20000}
            story = f"[StoryInfo]\r\nship_bought = {'true' if number >= 5 else 'false'}\r\n" \
                    f"Mission = Mission_{number:02}\r\nMissionNum = {3 * number + 1}\r\ndelta_worth = -1.000000\r\n\r\n"
            return client.make_save(values, groups, world, equipment, story_reputation(number)) + story.encode("latin-1")
        return save

    runs = getattr(options, "story_runs", 1)

    def case(name, save):
        return [client.Case(f"story:{name}" + (f":{run}" if runs > 1 else ""), "story", save, {"LIBERTY_TEST_STORY": name},
                            options.timeout or TIMEOUT) for run in range(1, runs + 1)]

    later = [case(f"m{number:02}", at_mission(number)) for number in LATER_MISSIONS]
    return case("m01a", new_game) + case("m01b", new_game) + case("m01c", new_game) + case("m01d", at_fort_bush) + \
        case("m02", after_mission_1) + \
        [run for runs_of in later for run in runs_of]
