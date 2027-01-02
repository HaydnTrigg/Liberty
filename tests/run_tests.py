"""Runs the tests, many clients at once, from one queue: a finished client's place goes to the next case,
whatever its kind.

    python tests/run_tests.py [SELECTOR ...] [--list] [--exe target/release] [--jobs N]
                              [--tick-rate HZ] [--draw-every N] [--repeat N] [--story-runs N] [--seed N]
                              [--timeout SECONDS] [--grid] [--use-sound] [--verbose] [--tag TEXT]

A selector takes every case whose name starts with it (by whole parts, ignoring case); without one,
every case runs. The names:

    tradelanes                        every trade lane (tests/tradelanes.py)
    tradelanes:li01                   New York's lanes
    laneattacks                       a forced trade lane attack whose attackers must come, per seed (tests/laneattacks.py)
    missions                          every mission case (tests/missions.py)
    missions:generic                  each mission type twice from Planet Manhattan
    missions:li01                     a mission of a random type from every base of New York that offers them
    missions:li01:li01_01_base        ... from Planet Manhattan
    trading                           cargo from every base to Planet Manhattan (tests/trading.py)
    trading:li01                      ... from New York's bases
    wrecks                            every wreck, shot and looted (tests/wrecks.py)
    wrecks:li01                       ... New York's wrecks
    deaths                            every way to die (tests/deaths.py)
    docking                           every base, docked with from space (tests/docking.py)
    bases                             every base's bar and dealers, every character talked to (tests/bases.py)
    bases:li01:li01_01_base           ... Planet Manhattan's
    jumpgates                         every jump gate, gone through (tests/gates.py)
    jumpgates:li01                    ... New York's
    jumpgates:li01:li01_to_li02       ... one of them, from each way
    jumpholes                         every jump hole, gone through (tests/gates.py)
    friendlyfire                      attacks that must turn the neutral hostile (tests/friendlyfire.py)
    contraband                        keeping contraband until killed for it (tests/contraband.py)
    collisions                        a ship with no pilot sent at a planet, a station, a ship, an asteroid
                                      (tests/collisions.py)
    story                             the story's first missions, each branch (tests/story.py)
    story:m01a                        Mission 1 in formation (story:m01b and m01c the other branch)

--tick-rate makes every frame last 1/HZ seconds of game time, with no vsync and no frame rate cap, so
the game runs faster than real time; without it the game follows the real clock. --draw-every N draws
only every Nth frame. --jobs is the number of clients at once (the machine's thread count). The clients
are 800 x 600 windows, muted unless --use-sound; --grid lays them out on the primary monitor.

A case is unavailable, not failed, when the game cannot make its mission at its base. Logs and
results.tsv (written as cases finish) go in build/test-runs/<exe folder>-suite[-<tag>]/.

--server runs the cases in multiplayer: one local dedicated server (LibertyServer.exe) for the run, which
waits for the machine's one server slot (tests/game_slots.py), with an account for each case whose one
character is the case's save (its [Player] section: base or place, ship, equipment, cash, reputation), so
each client logs in with its own account and starts where the single player case does. The server keeps
the real clock, so the clients do too (--tick-rate is not used) and a case has MULTIPLAYER_TIME_SCALE times
its time. The cases of SINGLE_PLAYER_ONLY are unavailable in multiplayer, with the reason.

--census counts the NPC ships near each player in space every second of game time (tests/census.py) and
summarises the counts by system at the end; run the same cases with the same --seed in single player and
with --server, then compare the two runs with tests/census.py.

--streaming (with --server) has the server write its objects' truth and each client what it shows of them
and what it receives, and checks them at the end (tests/streaming.py): the position and orientation
errors of the remote objects, and each client's bytes and updates per second.
"""

import argparse
import os
import shutil
import sys
import threading
import time
from concurrent.futures import ThreadPoolExecutor

import bases
import census
import client
import collisions
import contraband
import deaths
import docking
import friendlyfire
import gates
import laneattacks
import missions
import server
import story
import streaming
import tradelanes
import trading
import wrecks
import window_grid


MULTIPLAYER_TIME_SCALE = 4
MULTIPLAYER_JOBS = 32
# Cases that need what multiplayer does not have yet: (name prefix, why).
SINGLE_PLAYER_ONLY = [
    ("story", "the story runs only in single player"),
    ("deaths:rochester", "its Content.RandomPopulation=0 and the munition hits it traces (TestHooks) stay in the server"),
    ("contraband:li01_13_base:split", "it waits for the scan's result (TestHooks), which stays in the server"),
]


def single_player_only(case):
    """Why the case cannot run in multiplayer, or None."""
    return next((why for prefix, why in SINGLE_PLAYER_ONLY if case.name == prefix or case.name.startswith(prefix + ":")),
                None)


def selected(cases, selectors):
    """The cases the selectors take, in the selectors' order; a selector that takes none is an error."""
    if not selectors:
        return cases
    result, taken = [], set()
    for selector in selectors:
        prefix = selector.lower().rstrip(":")
        matches = [case for case in cases if case.name == prefix or case.name.startswith(prefix + ":")]
        if not matches:
            sys.exit(f"no test is named {selector} (see --list)")
        result.extend(case for case in matches if case.name not in taken)
        taken.update(case.name for case in matches)
    return result


def group_of(name):
    return ":".join(name.split(":")[:2])


def main():
    parser = argparse.ArgumentParser(description="Runs the tests.")
    parser.add_argument("selectors", nargs="*", help="the tests to run (all)")
    parser.add_argument("--list", action="store_true", help="list the selected tests and stop")
    parser.add_argument("--exe", default=os.path.join("target", "release"),
                        help="the folder the programs are in (cargo build --release --features liberty-host/testing makes it)")
    parser.add_argument("--jobs", type=int, help=f"clients at once (the thread count, {os.cpu_count()}; with --server "
                        f"at most MULTIPLAYER_JOBS, {MULTIPLAYER_JOBS})")
    parser.add_argument("--tick-rate", type=float, default=0.0,
                        help="frames per second of game time, at full speed (0: the real clock)")
    parser.add_argument("--draw-every", type=int, default=1, help="draw only every Nth frame (1: every frame)")
    parser.add_argument("--repeat", type=int, default=2, help="missions:generic: runs of each type (2)")
    parser.add_argument("--story-runs", type=int, default=1, help="story: runs of each case, as story:<case>:<run> (1)")
    parser.add_argument("--seed", type=int, help="the seed of every mission, trading and base case")
    parser.add_argument("--timeout", type=float, help="real seconds a case may take (by the suite)")
    parser.add_argument("--show", action="store_true", help="show the clients' windows, still without taking the "
                        "focus (minimized without)")
    parser.add_argument("--grid", action="store_true", help="lay the clients' windows out in a grid")
    parser.add_argument("--use-sound", action="store_true", help="play the clients' sound (muted without)")
    parser.add_argument("--verbose", action="store_true", help="print every report of every client")
    parser.add_argument("--tag", help="appended to the runs folder's name")
    parser.add_argument("--census", action="store_true", help="count the NPC ships near the players (tests/census.py)")
    parser.add_argument("--streaming", action="store_true", help="with --server: check the remote objects the "
                        "clients show against the server's (tests/streaming.py)")
    parser.add_argument("--network-quality", choices=["low", "medium", "high"], help="with --server: the clients' "
                        "Network quality option (their saved option without)")
    parser.add_argument("--server", action="store_true", help="run the cases in multiplayer, on one local dedicated "
                        "server")
    options = parser.parse_args()

    if not os.path.isdir(client.DATA):
        sys.exit(f"no DATA folder in {client.REPOSITORY}")
    cases = selected(tradelanes.cases(options) + missions.cases(options) + trading.cases(options)
                     + wrecks.cases(options)
                     + deaths.cases(options) + docking.cases(options) + bases.cases(options) + gates.cases(options) + friendlyfire.cases(options) + contraband.cases(options) + collisions.cases(options) + laneattacks.cases(options) + story.cases(options), options.selectors)
    if options.list:
        for case in cases:
            print(case.name)
        print(f"{len(cases)} tests")
        return

    exe_folder = os.path.join(client.REPOSITORY, options.exe)
    if not os.path.exists(os.path.join(exe_folder, "Lancer.exe")):
        sys.exit(f"no Lancer.exe in {exe_folder}: run cargo build --release --features liberty-host/testing first (--exe)")
    runs_folder = os.path.join(client.REPOSITORY, "build", "test-runs",
                               os.path.basename(exe_folder) + ("-server" if options.server else "-suite")
                               + (f"-{options.tag}" if options.tag else ""))
    os.makedirs(runs_folder, exist_ok=True)
    jobs = max(1, options.jobs or (min(os.cpu_count(), MULTIPLAYER_JOBS) if options.server else os.cpu_count()))
    host = None
    if options.server:
        for case in cases:
            case.timeout = options.timeout or case.timeout * MULTIPLAYER_TIME_SCALE
        shutil.rmtree(os.path.join(runs_folder, "ServerData"), ignore_errors=True)
        for name in (census.FILE, streaming.TRUTH):
            if os.path.exists(os.path.join(runs_folder, name)):
                os.remove(os.path.join(runs_folder, name))
        host_environment = dict(os.environ, LIBERTY_DATA=client.DATA)
        if options.census:
            host_environment["LIBERTY_TEST_CENSUS"] = os.path.join(runs_folder, census.FILE)
        if options.streaming:
            host_environment["LIBERTY_TEST_STREAM"] = os.path.join(runs_folder, streaming.TRUTH)
        host = server.Server(exe_folder, runs_folder, jobs, host_environment)
        print("waiting for the server slot", flush=True)
        host.start([case for case in cases if single_player_only(case) is None])
    windows = window_grid.WindowGrid(jobs) if options.grid else None
    results = []
    lock = threading.Lock()
    stopping = threading.Event()
    results_path = os.path.join(runs_folder, "results.tsv")
    open(results_path, "w", encoding="utf-8").close()

    def run(case):
        if stopping.is_set():
            return

        def say(report):
            if options.verbose:
                print(f"    {case.name}: {report}", flush=True)

        try:
            if host is not None and single_player_only(case) is not None:
                status, why, seconds, speed = "unavailable", f"multiplayer: {single_player_only(case)}", 0.0, None
            elif host is not None and not host.running():
                status, why, seconds, speed = "failed", "the server is not running", 0.0, None
            else:
                status, why, seconds, speed = client.run_client(
                    case, exe_folder, os.path.join(runs_folder, case.name.replace(":", "_")), options, windows, say,
                    host)
        except Exception as error:  # a case the script cannot run must not stop the others
            status, why, seconds, speed = "failed", f"{type(error).__name__}: {error}", 0.0, None
        if stopping.is_set():
            return
        with lock:
            results.append((case, status, why))
            detail = ", ".join(part for part in (f"{seconds:.0f} s", f"{speed:.1f}x" if speed else "", case.note) if part)
            print(f"[{len(results)}/{len(cases)}] {'pass' if status == 'passed' else status.upper()}  {case.name}"
                  f" ({detail})" + (f": {why}" if why else ""), flush=True)
            with open(results_path, "a", encoding="utf-8") as file:
                file.write(f"{case.name}\t{status}\t{seconds:.0f}\t{case.note}\t{why}\n")

    print(f"{len(cases)} tests, {jobs} clients at once (logs in {runs_folder})", flush=True)
    start = time.time()
    pool = ThreadPoolExecutor(jobs)
    try:
        futures = [pool.submit(run, case) for case in cases]
        while not all(future.done() for future in futures):
            time.sleep(0.5)    # waiting this way, Ctrl+C is answered at once
        for future in futures:
            future.result()
        pool.shutdown()
    except KeyboardInterrupt:
        stopping.set()
        pool.shutdown(wait=False, cancel_futures=True)
        client.stop_clients()
        print("interrupted", flush=True)
    finally:
        if host is not None and not host.stop():
            print("the server did not stop on Ctrl+Break", flush=True)

    totals = {"passed": 0, "failed": 0, "unavailable": 0}
    groups = {}
    for case, status, _ in results:
        totals[status] += 1
        groups.setdefault(group_of(case.name), dict.fromkeys(totals, 0))[status] += 1
    print("by group:")
    for group, counts in sorted(groups.items()):
        print(f"  {group}: {counts['passed']} passed, {counts['failed']} failed, {counts['unavailable']} unavailable")
    for case, status, why in results:
        if status == "failed":
            print(f"FAIL  {case.name}{f' ({case.note})' if case.note else ''}: {why}")
    if options.streaming and host is not None:
        streaming.summarise(runs_folder, options.tag)
    if options.census:
        print("census (NPC ships within 5 and 10 km: mean, minimum, maximum):")
        census.show(census.write(runs_folder))
    print(f"{totals['passed']} passed, {totals['failed']} failed, {totals['unavailable']} unavailable, "
          f"of {len(cases)} ({time.time() - start:.0f} s)")
    sys.exit(0 if totals["passed"] + totals["unavailable"] == len(cases) else 1)


if __name__ == "__main__":
    main()
