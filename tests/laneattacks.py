"""The trade lane attack cases: the player travels a lane whose attack is forced, and the attackers must come.

The save puts the player just behind the entry ring of LANE in New York, liked by the groups the Liberty Navy
likes and disliked by those it dislikes, so the attackers (pirates hostile to the lane's owner) are hostile to
the player. The client's "lane-attack" route seeds the game (LIBERTY_TEST_SEED), forces the lane's attack
(TestCommand::ForceTradeLaneAttacks: no chance roll, no wait since the lane's last attack), makes the player
invulnerable and docks with the entry ring. The whole attacking squad waits at the ring (one 25 s Delay directive
shared by every member) until a player out of a lane is within TradeLaneAttackParameters::ARRIVAL_RANGE, so while
the player is in the lane no member of the squad (the hostile ships the route sees standing still within 300 m of
each other from the lane) may move more than HOLD_DRIFT (50 m); a squad that dies before the player arrives passes.
Once the player is out of the lane every attacker must move (faster than 20 m/s for 2 s) within the route's
MOVE_TIME (6 s); the route reports when one first moves towards the player (as fast, as long), or that none did
within TOWARD_TIME (12 s), which a squad that its AI finds outmatched does when it flees. Then the route kills the
leader twice (TestCommand::KillLaneAttackLeader), and each time every attacker, the new leader too, must move within
MOVE_TIME of the old leader's death: the broken wait never comes back.

    laneattacks:<seed>         one case per seed (SEEDS, or --seed)
    laneattacks:<seed>:early   the leader is killed as soon as the route sees the squad, while the player is still
                               in the lane, so the new leader takes over the squad's wait, which must hold until
                               the player arrives

With LIBERTY_TEST_LANE_ATTACK set to a file, the server writes every attacker's state on every tick into it
(time, id, leader or follower, formation leader, position, speed, throttle, distance to the nearest player,
behavior, directive, content directive, meta behavior, combat state, target).
"""

import client
import tradelanes

SYSTEM = "Li01"
LANE = ["Li01_Trade_Lane_Ring_30", "Li01_Trade_Lane_Ring_31", "Li01_Trade_Lane_Ring_32", "Li01_Trade_Lane_Ring_33",
        "Li01_Trade_Lane_Ring_34", "Li01_Trade_Lane_Ring_35", "Li01_Trade_Lane_Ring_36"]
LIKED_AS = "li_n_grp"
SEEDS = [1, 2, 3, 4, 5]
TIMEOUT = 600.0


def feelings(world, group):
    """{group: the feeling of the world's group towards it}."""
    result, current = {}, None
    for line in world.splitlines():
        key, _, value = line.partition("=")
        key = key.strip().lower()
        if key == "nickname":
            current = value.strip().lower()
        elif key == "rep" and current == group:
            feeling, _, other = value.partition(",")
            result[other.strip().lower()] = float(feeling)
    return result


def cases(options):
    """laneattacks:<seed> and laneattacks:<seed>:early."""
    world = client.initial_world()
    groups = client.group_names(world)
    reputation = feelings(world, LIKED_AS)
    rings = [(ring, client.system_objects(SYSTEM)[ring.lower()][1]) for ring in LANE[:2]]

    def save():
        position = ", ".join(f"{value:.0f}" for value in tradelanes.entry_position(rings))
        return client.make_save({"system": SYSTEM, "pos": position}, groups, world, reputation=reputation)

    seeds = [options.seed] if options.seed is not None else SEEDS

    def case(seed, early):
        environment = {"LIBERTY_TEST_LANE": ",".join(LANE), "LIBERTY_TEST_SEED": str(seed)}
        if early:
            environment["LIBERTY_TEST_EARLY_KILL"] = "1"
        return client.Case(f"laneattacks:{seed}{':early' if early else ''}", "lane-attack", save, environment,
                           options.timeout or TIMEOUT, f"seed {seed}")

    return [case(seed, early) for seed in seeds for early in (False, True)]
