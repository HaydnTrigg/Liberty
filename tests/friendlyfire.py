"""The friendly fire cases: attacking something neutral must turn it hostile. The player flies a Patriot as it
is sold, with guns, a missile launcher and a cruise disruptor launcher, and starts docked at Planet Manhattan.

    friendlyfire:guns       guns on Newark Station until it is hostile
    friendlyfire:missile    one missile into Newark Station: hostile on impact
    friendlyfire:disruptor  a cruise disruptor at a neutral ship: hostile on impact. The ship patrols the
                            contraband case's loop from Manhattan, so there is always traffic to shoot at
"""

import client
import contraband

SYSTEM = "Li01"
BASE = "Li01_01_Base"
STATION = "Li01_08"    # Newark Station
ARMS = ["equip = li_gun01_mark01, HpWeapon01", "equip = li_gun01_mark01, HpWeapon02",
        "equip = missile01_mark01, HpWeapon03", "equip = li_gun01_mark01, HpWeapon04",
        "equip = cruise_disruptor01_mark01, HpTorpedo01",
        "cargo = missile01_mark01_ammo, 20", "cargo = cruise_disruptor01_mark01_ammo, 20"]
TIMEOUT = 900.0


def cases(options):
    """friendlyfire:<weapon>."""
    ship, equipment = client.read_package("lf_package")
    world = client.initial_world()
    groups = client.group_names(world)

    patrol = contraband.loop(BASE, client.system_objects(SYSTEM))

    def save():
        return client.make_save({"system": SYSTEM, "pos": None, "base": BASE, "last_base": BASE,
                                 "description": "LibertyTestFire", "ship_archetype": ship, "rank": 0},
                                groups, world, equipment + ARMS)

    return [client.Case(f"friendlyfire:{weapon}", "friendly-fire", save,
                        {"LIBERTY_TEST_WEAPON": weapon, "LIBERTY_TEST_TARGET": "" if weapon == "disruptor" else STATION,
                         "LIBERTY_TEST_LOOP": patrol if weapon == "disruptor" else ""},
                        options.timeout or TIMEOUT)
            for weapon in ("guns", "missile", "disruptor")]
