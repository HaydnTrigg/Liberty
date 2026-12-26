"""The base cases: the bar and the dealers of every base a player can dock with, every character talked to.

The save puts the player docked at the base in the docking cases' fighter, neutral with every group. The
client's "base-rooms" test route goes by the navigation bar to the bar, the commodity trader, the equipment
dealer (who sells the weapons too) and the ship dealer, in that order, those the base has: rooms of their
own or desks on the deck. It talks to every character there that has something to say, in the order of
their places, declining every offer; then it opens and closes the room's vendor windows (the bar's job board
and news, the dealers' windows, a dealer being talked to first). On entering a room and after every talk and
window it checks the room: every character must have been made with each part and accessory of its costume
attached to its body, every bone finite and unscaled, and stand near its place; every other object of the
room's scene must have a finite transform, scaled neither up nor down nor flat. Else the case fails naming
the base, the room, and the character and part or the object. The game's random numbers are seeded from the
case's seed (1, or --seed), so a case meets the same characters and offers every run.

bases:<system>:<base> is one case.
"""

import os

import client
import missions

ROOMS = ["Bar", "Trader", "Equipment", "ShipDealer"]
DEALERS = {"startdealer", "startequipdealer", "startshipdealer"}    # the hotspots of a dealer's desk
SEED = 1
TIMEOUT = 600.0


def base_rooms():
    """{base, lowercase: [the ROOMS it has, in ROOMS order]}: its bar, and each dealer that has a desk in a room
    of that name or in a virtual room of the deck."""
    rooms = {}
    for section, entries in client.read_ini(os.path.join(client.DATA, "UNIVERSE", "universe.ini")):
        if section != "base" or "file" not in entries:
            continue
        names = set()
        for room_section, room in client.read_ini(os.path.join(client.DATA, str(entries["file"][0][0]))):
            if room_section != "room":
                continue
            nickname = str(room["nickname"][0][0]).lower()
            if nickname == "bar":
                names.add(nickname)
            names.update(str(hotspot.get("virtual_room", [[nickname]])[0][0]).lower()
                         for hotspot_section, hotspot in client.read_ini(os.path.join(client.DATA, str(room["file"][0][0])))
                         if hotspot_section == "hotspot" and str(hotspot["behavior"][0][0]).lower() in DEALERS)
        rooms[str(entries["nickname"][0][0]).lower()] = [name for name in ROOMS if name.lower() in names]
    return rooms


def cases(options):
    """bases:<system>:<base>."""
    ship, equipment = client.read_loadout(missions.LOADOUT)
    world = client.initial_world()
    groups = client.group_names(world)
    rooms = base_rooms()
    seed = options.seed if options.seed is not None else SEED

    def case(base, system):
        def save():
            return client.make_save({"system": system, "pos": None, "base": base, "last_base": base,
                                     "description": "LibertyTestBases", "ship_archetype": ship, "rank": 0},
                                    groups, world, equipment)

        return client.Case(f"bases:{system}:{base}".lower(), "base-rooms", save,
                           {"LIBERTY_TEST_ROOMS": ",".join(rooms[base]), "LIBERTY_TEST_SEED": str(seed)},
                           options.timeout or TIMEOUT, f"seed {seed}")

    return [case(base, place[0]) for base, place in sorted(client.docking_places().items()) if rooms.get(base)]
