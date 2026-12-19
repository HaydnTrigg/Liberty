"""The trading cases: from every base that sells commodities, cargo taken to Planet Manhattan.

The save puts the player docked at the base in a Dromedary (guns, the largest hold and a quick turn), rich
and neutral with every group. The client's "trade-run" test route buys 1 to 10 of every commodity the base
sells (chosen from the case's seed), launches, flies to Manhattan by the game's best path, docks and sells
it; from Manhattan itself it only takes off and lands. A cargo an NPC's scan asks for is dropped. The
player's ship cannot be damaged.

trading:<system>:<base> is one case; the seeds are new each run unless --seed is given.
"""

import random

import client

LOADOUT = "gd_z_bw_freighter_loadout03"    # the best of the Dromedary's (bw_freighter) NPC loadouts
DESTINATION = "Li01_01_Base"
MONEY = 10000000
TIMEOUT = 3600.0


def selling_bases():
    """The bases, lowercase, whose market sells a commodity."""
    return {str(entries["base"][0][0]).lower()
            for section, entries in client.read_ini(f"{client.DATA}/EQUIPMENT/market_commodities.ini")
            if section == "basegood" and any(good[5] == 0 for good in entries.get("marketgood", []))}


def cases(options):
    """trading:<system>:<base>."""
    ship, equipment = client.read_loadout(LOADOUT)
    world = client.initial_world()
    groups = client.group_names(world)
    places = client.docking_places()
    destination = client.dock_environment(places[DESTINATION.lower()])

    def case(base, seed):
        start = places[base][0]

        def save():
            return client.make_save({"system": start, "pos": None, "base": base, "last_base": base,
                                     "description": "LibertyTestTrading", "ship_archetype": ship,
                                     "money": MONEY, "rank": 0}, groups, world, equipment)

        return client.Case(f"trading:{start}:{base}".lower(), "trade-run", save,
                           dict(destination, LIBERTY_TEST_SEED=str(seed)), options.timeout or TIMEOUT,
                           f"seed {seed}")

    return [case(base, options.seed if options.seed is not None else random.randrange(1, 2 ** 31))
            for base in sorted(selling_bases() & places.keys())]
