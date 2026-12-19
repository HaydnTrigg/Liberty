"""The trade lane cases: every lane of every system, flown there and back in one client.

Every trade lane is read from DATA/UNIVERSE. Its save puts the player just behind the lane's entry ring,
with every reputation (the player's towards each group and each group's towards the others) at 0, so
nobody is hostile. The client's "tradelane" test route gets the rings of the way there and of the way
back (LIBERTY_TEST_LANE): it switches off the random trade lane attacks, docks with the entry ring,
travels to the far end, then docks with the ring it came out of and travels back. Falling out of the
lane fails the case.
"""

import math

import client

ENTRY_DISTANCE = 1000.0    # how far behind the entry ring the player starts, in meters
ENTRY_HEIGHT = 200.0
TIMEOUT = 300.0


def read_lanes():
    """[(system, [(ring nickname, position), ...])]: every lane, its rings from the first to the last."""
    lanes = []
    for system, path in client.systems().items():
        rings = {}
        for section, entries in client.read_ini(path):
            if section == "object" and ("next_ring" in entries or "prev_ring" in entries):
                nickname = str(entries["nickname"][0][0])
                rings[nickname.lower()] = (nickname, entries)
        for nickname, ring in rings.values():
            if "prev_ring" in ring:
                continue
            lane = [(nickname, tuple(float(part) for part in ring["pos"][0]))]
            while "next_ring" in ring and len(lane) <= len(rings):
                nickname, ring = rings[str(ring["next_ring"][0][0]).lower()]
                lane.append((nickname, tuple(float(part) for part in ring["pos"][0])))
            lanes.append((system, lane))
    return lanes


def entry_position(rings):
    """The start behind the entry ring, on the line from the second ring through the first."""
    first, second = rings[0][1], rings[1][1]
    length = math.dist(first, second) or 1.0
    position = [first[axis] + (first[axis] - second[axis]) / length * ENTRY_DISTANCE for axis in range(3)]
    position[1] += ENTRY_HEIGHT
    return position


def neutral_world(world):
    """The world's groups with every feeling at 0."""
    return "\r\n".join(f"rep = 0, {line.partition('=')[2].split(',', 1)[1].strip()}"
                       if line.partition("=")[0].strip().lower() == "rep" else line
                       for line in world.splitlines())


def cases(options):
    """A case for each lane: tradelanes:<system>:<first ring>-<last ring's number>."""
    world = client.initial_world()
    groups = client.group_names(world)
    neutral = neutral_world(world)
    result = []
    for system, rings in read_lanes():
        name = f"{rings[0][0]}-{rings[-1][0].rsplit('_', 1)[-1]}"

        def save(system=system, rings=rings):
            position = ", ".join(f"{value:.0f}" for value in entry_position(rings))
            return client.make_save({"system": system, "pos": position}, groups, neutral)

        ways = ";".join(",".join(ring for ring, _ in way) for way in (rings, rings[::-1]))
        result.append(client.Case(f"tradelanes:{system}:{name}".lower(), "tradelane", save,
                                  {"LIBERTY_TEST_LANE": ways},
                                  options.timeout or TIMEOUT))
    return result
