"""The death cases: the player's ship, which can be damaged, meets its end in each way, and the client has to
live through it. The player flies a Starflier as it is sold, without its shield.

    deaths:planet          flies into Planet Manhattan
    deaths:sun             flies into New York's sun
    deaths:mission:type<N> takes a mission of each type at Planet Manhattan and lets its enemies kill it
    deaths:base:<run>      rams Newark Station until destroyed
    deaths:asteroid:<run>  cruises about the Badlands asteroid field until destroyed
    deaths:hostile:<run>   hostile to every group, launches from Planet Manhattan and waits
    deaths:radiation       sits in the radiation where Liberty Navy Patrol 27 was lost
    deaths:rochester       a Rhino as it is sold, held still beside Rochester (Li01_13) with no random population while
                           the hostile station shoots at it; every shot is traced, and the case fails if one
                           passes through the ship without a collision
"""

import client

SYSTEM = "Li01"
BASE = "Li01_01_Base"
HOSTILE = -0.9
RUNS = 5
MISSION_SEED = 2000
TIMEOUT = 1500.0
ROCHESTER = "Li01_13"
ROCHESTER_GROUP = "fc_j_grp"
ROCHESTER_POSITION = "-31429.43, -85.63, -60439.16"
ROCHESTER_ROTATE = "178.3955, -86.8614, -177.7316"
ROCHESTER_WATCH = 300


def cases(options):
    """deaths:..."""
    ship, equipment = client.read_package("gf1_package")
    equipment = [line for line in equipment if not line.startswith("equip = shield")]
    rhino, rhino_equipment = client.read_package("lfr_package")
    world = client.initial_world()
    groups = client.group_names(world)
    objects = client.system_objects(SYSTEM)

    def save(position=None, reputation=0):
        """In space at the position, or docked at Planet Manhattan without one."""
        values = {"system": SYSTEM, "last_base": BASE, "description": "LibertyTestDeaths",
                  "ship_archetype": ship, "rank": 0}
        values.update({"pos": None, "base": BASE} if position is None
                      else {"pos": ", ".join(f"{value:.0f}" for value in position)})
        return lambda: client.make_save(values, groups, world, equipment, reputation)

    def case(name, route, save, environment, note=""):
        return client.Case(f"deaths:{name}", route, save, environment, options.timeout or TIMEOUT, note)

    def death(name, how, save, where, **more):
        environment = {"LIBERTY_TEST_DEATH": how, "LIBERTY_TEST_POINT": client.point(where)}
        environment.update({f"LIBERTY_TEST_{key.upper()}": str(value) for key, value in more.items()})
        return case(name, "death-run", save, environment)

    def beside(position, distance):
        return [position[0], position[1], position[2] + distance]

    planet = objects["li01_01"][1]
    sun = objects["sun_li01"][1]
    newark = objects["li01_08"][1]
    asteroids = objects["zone_li01_badlands_asteroids"]
    radiation = objects["zone_li01_badlands_radiation"][1]
    dock = objects["dock_ring_li01_01"][1]
    home = client.dock_environment(client.docking_places()[BASE.lower()])

    def rochester():
        values = {"system": SYSTEM, "last_base": BASE, "description": "LibertyTestDeaths", "ship_archetype": rhino,
                  "rank": 0, "pos": ROCHESTER_POSITION, "rotate": ROCHESTER_ROTATE}
        made = client.make_save(values, groups, world, rhino_equipment)
        return made.replace(f"house = 0, {ROCHESTER_GROUP}".encode("latin-1"), f"house = {HOSTILE}, {ROCHESTER_GROUP}".encode("latin-1"))

    result = [death("planet", "fly", save(beside(planet, 8000)), planet),
              death("sun", "fly", save(beside(sun, 16000)), sun)]
    result.append(case("rochester", "solar-fire", rochester,
                       {"LIBERTY_SETTINGS": "Content.RandomPopulation=0", "LIBERTY_TEST_WATCH": str(ROCHESTER_WATCH)}))
    for kind in range(1, 7):
        seed = options.seed if options.seed is not None else MISSION_SEED + kind
        result.append(case(f"mission:type{kind}", "mission-run", save(),
                           {**home, "LIBERTY_TEST_MISSION_TYPE": str(kind),
                            "LIBERTY_TEST_SEED": str(seed), "LIBERTY_TEST_DIE": "1"}, f"seed {seed}"))
    for run in range(1, RUNS + 1):
        result.append(death(f"base:{run}", "ram", save(beside(newark, 3000 + 100 * run)), newark, target="Li01_08"))
    size = min(float(part) for part in asteroids[0]["size"][0])
    for run in range(1, RUNS + 1):
        start = [asteroids[1][0] + 300 * run, asteroids[1][1], asteroids[1][2]]
        result.append(death(f"asteroid:{run}", "roam", save(start), asteroids[1], radius=f"{size:.0f}"))
    for run in range(1, RUNS + 1):
        result.append(death(f"hostile:{run}", "wait", save(reputation=HOSTILE), dock))
    result.append(death("radiation", "wait", save(radiation), radiation))
    return result
