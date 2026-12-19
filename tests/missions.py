"""The mission cases: a mission flown from a base, docking to docking.

The save puts the player 2 km from the base in the best-armed Outcast fighter loadout, neutral with every
group. The client's "mission-run" test route docks with the base, whose job board is made to offer one
mission of the case's type from the base's own faction, generated from the case's seed; it accepts it,
launches, destroys what is hostile at each objective, tractors or destroys loot, returns to the base by
the game's best path, and docks once the mission is over, won or lost. The player's ship cannot be damaged.

The types (the job board's numbers): 1 destroy waves of ships, 2 attack a base, 3 kill a target, 4 kill a
target and destroy its cargo, 5 bring its cargo back, 6 tractor its cargo.

missions:generic flies each type twice (--repeat) from Planet Manhattan, with the same seeds every time.
missions:<system>:<base> flies one mission from every base that offers them, its type chosen by the
case's seed. The seeds are new each run unless --seed is given; a base that cannot make the type chosen
is unavailable, not failed.
"""

import random

import client

LOADOUT = "fc_ou_bw_elite2_loadout02"    # the highest level Outcast NPC ship's
GENERIC_BASE = "Li01_01_Base"
GENERIC_SEED = 1000
TYPES = range(1, 7)
TIMEOUT = 1500.0


def mission_bases():
    """The bases whose job board offers missions, as DATA/MISSIONS/mbases.ini has them."""
    offering, current = {}, None
    for section, entries in client.read_ini(f"{client.DATA}/MISSIONS/mbases.ini"):
        if section == "mbase":
            current = str(entries["nickname"][0][0])
            offering[current] = [False, False]
        elif current and section == "mvendor":
            offering[current][0] = int(entries.get("num_offers", [[0, 0]])[0][-1]) > 0
        elif current and section == "basefaction" and "mission_type" in entries:
            offering[current][1] = True
    return sorted((base for base, (offers, missions) in offering.items() if offers and missions), key=str.lower)


def cases(options):
    """missions:generic:type<N>:<run> and missions:<system>:<base>:type<N>."""
    ship, equipment = client.read_loadout(LOADOUT)
    world = client.initial_world()
    groups = client.group_names(world)
    places = client.docking_places()

    def case(name, base, kind, seed):
        system, _, spawn, _ = places[base.lower()]

        def save():
            position = ", ".join(f"{value:.0f}" for value in spawn)
            return client.make_save({"system": system, "pos": position, "last_base": base,
                                     "description": "LibertyTestMission", "ship_archetype": ship, "rank": 0},
                                    groups, world, equipment)

        return client.Case(name.lower(), "mission-run", save,
                           {**client.dock_environment(places[base.lower()]), "LIBERTY_TEST_MISSION_TYPE": str(kind),
                            "LIBERTY_TEST_SEED": str(seed)}, options.timeout or TIMEOUT, f"seed {seed}")

    result = []
    number = 0
    for kind in TYPES:
        for run in range(1, options.repeat + 1):
            number += 1
            seed = options.seed if options.seed is not None else GENERIC_SEED + number
            result.append(case(f"missions:generic:type{kind}:{run}", GENERIC_BASE, kind, seed))
    for base in mission_bases():
        if base.lower() not in places:
            continue
        system = places[base.lower()][0]
        seed = options.seed if options.seed is not None else random.randrange(1, 2 ** 31)
        kind = random.Random(seed).choice(TYPES)
        result.append(case(f"missions:{system}:{base}:type{kind}", base, kind, seed))
    return result
