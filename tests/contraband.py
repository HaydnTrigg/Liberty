"""The contraband cases: the player refuses to give up contraband and is killed for it. The player flies a
Rhino as it is sold with its hold full of Cardamine, starts docked and neutral with every group, launches and
waits for police or pirates to ask for the cargo, keeps it, and waits to be killed. Every group likes every other
group, so nobody in the system fights anybody but the player.

    contraband:li01_01_base   from Planet Manhattan, looping by trade lane past West Point, the Missouri and
                              Baltimore Shipyard and back, without cruise, sitting still a while at each
    contraband:li01_13_base   staying by Rochester Base
    contraband:li01_13_base:split
                              the same, but asked to drop the cargo, the player drops it in four smaller
                              drops and the scanner has to take it all without turning hostile
"""

import re

import client

SYSTEM = "Li01"
BASES = ["Li01_01_Base", "Li01_13_Base"]    # Planet Manhattan, Rochester Base
# the loop from Manhattan: West Point, the Battleship Missouri, Baltimore Shipyard and Manhattan's docking ring
LOOPS = {"Li01_01_Base": ["Li01_09", "Li01_03", "Li01_14", "Dock_Ring_Li01_01"]}
HOLD = 80                                   # the Rhino's
PIECES = 4                                  # the drops the split case gives the cargo in; the cargo bay
                                            # opens for one about every 4 s and the scanner waits 20 s
TIMEOUT = 3600.0


def loop(base, objects):
    """LIBERTY_TEST_LOOP for the patrol from a base: the places of its loop and where they are."""
    return ";".join(f"{place}@{client.point(objects[place.lower()][1])}" for place in LOOPS.get(base, []))


def cases(options):
    """contraband:<base>."""
    ship, equipment = client.read_package("lfr_package")
    world = re.sub(r"(?m)^(rep\s*=\s*)[-0-9.]+(\s*,)", r"\g<1>1\g<2>", client.initial_world())
    groups = client.group_names(world)
    cargo = [f"cargo = commodity_cardamine, {HOLD}"]

    objects = client.system_objects(SYSTEM)

    def case(base, pieces=0):
        def save():
            return client.make_save({"system": SYSTEM, "pos": None, "base": base, "last_base": base,
                                     "description": "LibertyTestContraband", "ship_archetype": ship, "rank": 0},
                                    groups, world, equipment + cargo)

        environment = {"LIBERTY_TEST_LOOP": loop(base, objects)}
        if pieces:
            environment["LIBERTY_TEST_GIVE"] = str(pieces)
        return client.Case(f"contraband:{base}{':split' if pieces else ''}".lower(), "contraband-run", save, environment,
                           options.timeout or TIMEOUT)

    return [case(base) for base in BASES] + [case(BASES[1], PIECES)]
