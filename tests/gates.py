"""The jump gate and jump hole cases, gone through in the trading cases' Dromedary.

A jump gate (the Nomad ones too) is docked with from 1 km behind it, and from its front: off each trade lane
that ends near it, or from 1 km in front where there is none. A jump hole is docked with from 1 km in front
only. The save puts the player there, or just behind the far end of the lane, neutral with every group. The
client's "gate" test route (riding the lane first, if there is one) docks and passes once the ship is under
control at the exit; a ship that gives the dock up, stops moving or is not there in time fails it. The
player's ship cannot be damaged. The route reports the ship's path as "sample" lines in client.log, and with
LIBERTY_TEST_GATE_CAPTURE set also saves a picture with each.

jumpgates:<system>:<gate>:front, :behind and :lane-<its first ring>, and jumpholes:<system>:<hole>, are the
cases.
"""

import math

import client
import tradelanes
import trading

DISTANCE = 1000.0       # from the gate, for a case that starts in space near it
LANE_END = 10000.0      # a lane ending this near a gate leads to it: the player can dock from there
TIMEOUT = 150.0
LANE_TIMEOUT = 600.0


def cases(options):
    """jumpgates:<system>:<gate>:<way there> and jumpholes:<system>:<hole>."""
    world = client.initial_world()
    groups = client.group_names(world)
    lanes = tradelanes.read_lanes()
    ship, equipment = client.read_loadout(trading.LOADOUT)
    result = []

    def case(gate, way, spawn, lane):
        system, nickname, position, _, exit_system, exit_position, hole = gate

        def save():
            where = ", ".join(f"{value:.0f}" for value in spawn)
            return client.make_save({"system": system, "pos": where, "description": "LibertyTestGate",
                                     "ship_archetype": ship, "rank": 0}, groups, world, equipment)

        environment = dict(client.dock_environment((system, nickname, spawn, position)),
                           LIBERTY_TEST_GATE_SYSTEM=exit_system,
                           LIBERTY_TEST_GATE_EXIT=client.point(exit_position),
                           LIBERTY_TEST_LANE=",".join(ring for ring, _ in lane))
        name = f"jumpholes:{system}:{nickname}" if hole else f"jumpgates:{system}:{nickname}:{way}"
        return client.Case(name.lower(), "gate", save, environment,
                           options.timeout or (LANE_TIMEOUT if lane else TIMEOUT))

    for gate in sorted(client.gate_places(), key=lambda gate: (gate[0], gate[1])):
        system, _, position, axis = gate[:4]
        hole = gate[-1]
        front, behind = ([position[i] + side * DISTANCE * axis[i] for i in range(3)] for side in (-1.0, 1.0))
        if hole:
            ways = [("front", front, [])]
        else:
            ways = [(f"lane-{way[0][0]}", tradelanes.entry_position(way), way)
                    for lane_system, rings in lanes if lane_system == system
                    for way in (rings, rings[::-1])            # each way along the lane, toward its far end
                    if math.dist(way[-1][1], position) < LANE_END]
            ways = (ways or [("front", front, [])]) + [("behind", behind, [])]
        result.extend(case(gate, name, spawn, lane) for name, spawn, lane in ways)
    return result
