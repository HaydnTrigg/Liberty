"""The wreck cases: every wreck of the game, shot and looted from the nearest base.

The save puts the player docked at the base of the wreck's system nearest to it, in the trading cases'
Dromedary, neutral with every group. The client's "wreck-run"
test route launches, flies to the wreck by the game's best path, shoots it until it is damaged, tractors all
the loot around it and flies back to the base. A cargo an NPC's scan asks for is dropped. The player's ship
cannot be damaged.

wrecks:<system>:<wreck> is one case.
"""

import math

import client
import trading


def wrecks():
    """[(system, nickname, position)] of every wreck: the systems' hidden "surprise" ships."""
    found = []
    for system, path in client.systems().items():
        for section, entries in client.read_ini(path):
            if section == "object" and str(entries.get("archetype", [[""]])[0][0]).lower().startswith(("suprise", "surprise")):
                found.append((system, str(entries["nickname"][0][0]), [float(part) for part in entries["pos"][0]]))
    return found


def cases(options):
    """wrecks:<system>:<wreck>."""
    ship, equipment = client.read_loadout(trading.LOADOUT)
    world = client.initial_world()
    groups = client.group_names(world)
    places = client.docking_places()

    def case(system, wreck, position):
        near = [base for base, place in places.items() if place[0].lower() == system.lower()]
        base = min(near, key=lambda name: math.dist(places[name][3], position))

        def save():
            return client.make_save({"system": system, "pos": None, "base": base, "last_base": base,
                                     "description": "LibertyTestWrecks", "ship_archetype": ship, "rank": 0},
                                    groups, world, equipment)

        environment = dict(client.dock_environment(places[base]), LIBERTY_TEST_WRECK=wreck,
                           LIBERTY_TEST_WRECK_POSITION=",".join(f"{value:.0f}" for value in position))
        return client.Case(f"wrecks:{system}:{wreck}".lower(), "wreck-run", save, environment,
                           options.timeout or trading.TIMEOUT, f"from {base}")

    return [case(*wreck) for wreck in sorted(wrecks())]
