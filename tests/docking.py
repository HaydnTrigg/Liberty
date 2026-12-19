"""The docking cases: every base a player's ship can dock with, docked with once from space.

The save puts the player 2 km from the base in the mission cases' fighter, neutral with every group. The
client's "docking" test route docks with the base and passes once it is in; a ship not in within 60 seconds
fails it. The player's ship cannot be damaged.

docking:<system>:<base> is one case.
"""

import client
import missions

TIMEOUT = 60.0


def cases(options):
    """docking:<system>:<base>."""
    ship, equipment = client.read_loadout(missions.LOADOUT)
    world = client.initial_world()
    groups = client.group_names(world)

    def case(base, place):
        system, _, spawn, _ = place

        def save():
            position = ", ".join(f"{value:.0f}" for value in spawn)
            return client.make_save({"system": system, "pos": position, "last_base": base,
                                     "description": "LibertyTestDocking", "ship_archetype": ship, "rank": 0},
                                    groups, world, equipment)

        return client.Case(f"docking:{system}:{base}".lower(), "docking", save, client.dock_environment(place),
                           options.timeout or TIMEOUT)

    return [case(base, place) for base, place in sorted(client.docking_places().items())]
