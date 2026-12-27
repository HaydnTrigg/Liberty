"""The collision cases: the server sends a ship with no pilot, like the player's, at an object, and the ship has
to collide with it and be damaged, not destroyed (a planet would destroy it, so there is no planet case). In
multiplayer the server checks these collisions itself, as the client does in single player. The player starts in
space near the object, protected, and holds still.

    collisions:station   at Newark Station
    collisions:ship      two ships at each other, ahead of the player
    collisions:asteroid  at the nearest asteroid of the Badlands field
"""

import client

SYSTEM = "Li01"
BASE = "Li01_01_Base"
TIMEOUT = 300.0


def cases(options):
    """collisions:<target>."""
    world = client.initial_world()
    groups = client.group_names(world)
    objects = client.system_objects(SYSTEM)

    def save(position):
        return lambda: client.make_save({"system": SYSTEM, "last_base": BASE, "description": "LibertyTestCollisions",
                                         "rank": 0, "pos": client.point(position)}, groups, world)

    def beside(nickname, distance):
        position = objects[nickname][1]
        return [position[0], position[1], position[2] + distance]

    def case(name, target, position):
        return client.Case(f"collisions:{name}", "ram", save(position), {"LIBERTY_TEST_TARGET": target},
                           options.timeout or TIMEOUT)

    field = objects["zone_li01_badlands_asteroids"][1]
    return [case("station", "Li01_08", beside("li01_08", 1500)),
            case("ship", "ship", beside("li01_01", 8000)),
            case("asteroid", "asteroid", [field[0] + 300, field[1], field[2]])]
