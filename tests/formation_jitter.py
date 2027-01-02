"""The formation jitter check: a dedicated server and one client, both on the real clock and drawing every frame,
with the player in formation with a moving NPC wing (the client's mp-formation-jitter route). It measures how
steadily the client draws the wing mates next to the player's own ship, and how well its clock follows the
server's. With --route mp-lead-jitter the player trails a moving NPC instead, and only the lead mark is measured.

    python tests/formation_jitter.py RUNS_FOLDER [--exe target/release] [--latency MS[,SPREAD_MS]]
                                     [--network-quality medium] [--hold SECONDS] [--label TEXT]
                                     [--route mp-formation-jitter]
    python tests/formation_jitter.py RUNS_FOLDER --analyse

The server writes server.tsv in the runs folder, on each of its frames:

    T  wall clock  its continuous time (game time and the time not yet stepped)  game time
    O  ship  1 if a player owns it, else 0  position x y z      (each ship near a player)

The client (each client with --clients, client-a.tsv, client-b.tsv...) writes client.tsv, on each frame while in
space:

    F  wall clock at the frame's start  frame time  render time  estimated server time now  transport ping (ms)  position x y z
       velocity x y z  1 if in formation
    M  ship  position x y z                                       (each ship near the player's)
    P  wall clock  round trip  interpolation delay                (each clock answer, if the client has them)
    L  target  position x y z  velocity x y z  lead x y z  lead mark on screen x y  target on screen x y
                                                                  (the player's target's lead mark, if shown)

--latency delays every packet of the client by MS milliseconds each way, plus up to SPREAD_MS more, in order.
The summary goes to jitter-summary.tsv in the runs folder (a labelled row for each client) and to the console:

    mates            ships that stayed within MATE_RANGE of the player's while in formation
    jitter rms/p99   how far a mate's position relative to the player's ship is from a local quadratic fit
                     (FIT_TIME either side), in centimetres
    jitter ms        jitter rms over the speed: the timing error that moves a mate that far
    dv rms           the change per frame of a mate's velocity relative to the player's ship, m/s
    mate-mate        jitter rms of one mate relative to the next: their own manoeuvres, which the clock cannot
                     cause (both are drawn at the same render time), cm
    players, player  the same for the other players' ships in the formation (--clients 2 or more)
    step rms/max     how far each frame's render time step is from its frame time, ms
    lag sd           the spread of (server time at that moment - render time), ms
    est err/sd       the estimated server time now minus the server's, mean and spread, ms
    drawn err        a mate's drawn position minus the server's at the render time, mean and p99, centimetres
    speed            the player's mean speed, m/s
    ping, rtt        the transport ping and the clock's round trips, ms
    delay            the client's mean interpolation delay, ms
    lead rms/p99     how far the target's lead mark, relative to the target on screen, is from a local quadratic fit,
                     in pixels
    lead step        the rms of its second difference from frame to frame, pixels
"""

import argparse
import bisect
import math
import os
import shutil
import socket
import subprocess
import sys
import threading
import time

import game_slots

MATE_RANGE = 300.0
CLOSE_RANGE = 150.0
FIT_TIME = 0.25
SETTLE_TIME = 3.0
LEAD_GAP = 0.1
LEAD_FRAMES = 30
START_TIME = 60.0
STOP_TIME = 10.0
SERVER_LOG = "server.tsv"
CLIENT_LOG = "client.tsv"
SUMMARY = "jitter-summary.tsv"


def free_port():
    addresses = {"", "127.0.0.1"} | {info[4][0] for info in socket.getaddrinfo(socket.gethostname(), None,
                                                                               socket.AF_INET)}
    while True:
        with socket.socket(socket.AF_INET, socket.SOCK_STREAM) as tcp:
            tcp.bind(("", 0))
            port = tcp.getsockname()[1]
            try:
                for address in addresses:
                    with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as udp:
                        udp.bind((address, port))
            except OSError:
                continue
            return port


def send_ctrl_break(process):
    script = ("import ctypes, sys; k = ctypes.windll.kernel32; k.FreeConsole(); "
              "k.AttachConsole(int(sys.argv[1])) or sys.exit(1); k.SetConsoleCtrlHandler(None, True); "
              "sys.exit(0 if k.GenerateConsoleCtrlEvent(1, int(sys.argv[1])) else 1)")
    return subprocess.run([sys.executable, "-I", "-c", script, str(process.pid)],
                          creationflags=subprocess.CREATE_NO_WINDOW).returncode == 0


def background_window():
    startup = subprocess.STARTUPINFO()
    startup.dwFlags |= subprocess.STARTF_USESHOWWINDOW
    startup.wShowWindow = 4
    return startup


def run(folder, exe, options):
    shutil.rmtree(folder, ignore_errors=True)
    accounts = os.path.join(folder, "ServerData", "Accts", "MultiPlayer")
    os.makedirs(accounts)
    port = free_port()
    name = f"LibertyJitter {port}"
    with open(os.path.join(accounts, "LibertyServer.ini"), "w", encoding="utf-8", newline="\r\n") as config:
        config.write(f"[Server]\nname = {name}\ndescription = Liberty test routes\npassword = \n"
                     "new_players = true\ninternet = false\nmax_players = 4\npvp = true\nmultiple_characters = true\n")
    data = os.environ.get("LIBERTY_DATA") or os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))),
                                                          "DATA")
    settings = "Graphics.DrawEvery=1"
    environment = dict(os.environ, LIBERTY_DATA=data, LIBERTY_SETTINGS=settings)
    held = game_slots.take(0, server=True)
    server = None
    clients = []
    try:
        log = open(os.path.join(folder, "server.log"), "w", encoding="utf-8", errors="replace")
        server = subprocess.Popen([os.path.join(exe, "LibertyServer.exe"), f"-p{port}"], cwd=exe,
                                  env=dict(environment, LIBERTY_USER_DATA=os.path.join(folder, "ServerData"),
                                           LIBERTY_TEST_JITTER_SERVER=os.path.join(folder, SERVER_LOG)),
                                  stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, encoding="utf-8",
                                  errors="replace",
                                  creationflags=subprocess.CREATE_NO_WINDOW | subprocess.CREATE_NEW_PROCESS_GROUP)
        ready = threading.Event()
        stopped = threading.Event()

        def read():
            for line in server.stdout:
                log.write(line)
                log.flush()
                if "ready for log in" in line:
                    ready.set()
                if "Server stopped." in line:
                    stopped.set()
            log.close()

        threading.Thread(target=read, daemon=True).start()
        if not ready.wait(START_TIME):
            sys.exit(f"the server did not start (log in {folder})")
        clients = []
        roles = [None] if options.clients == 1 else [chr(ord("a") + index) for index in range(options.clients)]
        for role in roles:
            suffix = "" if role is None else f"-{role}"
            user_data = os.path.join(folder, f"UserData{suffix}")
            os.makedirs(user_data)
            client_environment = dict(environment, LIBERTY_USER_DATA=user_data, LIBERTY_TEST=options.route,
                                      LIBERTY_TEST_PORT=str(port), LIBERTY_TEST_SERVER=name,
                                      LIBERTY_TEST_TIME=str(int(options.hold + 240)),
                                      LIBERTY_TEST_JITTER_HOLD=str(int(options.hold)),
                                      LIBERTY_TEST_JITTER=os.path.join(folder, client_log_name(role)),
                                      LIBERTY_TEST_NETWORK_QUALITY=options.network_quality)
            if role is not None:
                client_environment["LIBERTY_TEST_ROLE"] = role
            if options.latency:
                client_environment["LIBERTY_TEST_LATENCY"] = options.latency
            process = subprocess.Popen([os.path.join(exe, "Lancer.exe"), "-w", "-q", "-m1024", "--no-sound"], cwd=exe,
                                       env=client_environment, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                                       text=True, encoding="utf-8", errors="replace",
                                       creationflags=subprocess.CREATE_NO_WINDOW, startupinfo=background_window())
            clients.append((role, process, open(os.path.join(folder, f"client{suffix}.log"), "w", encoding="utf-8",
                                                errors="replace")))
        results = {}

        def follow(role, process, log):
            for line in process.stdout:
                log.write(line)
                if line.startswith("LIBERTY_TEST ") and " frames:" not in line:
                    results[role] = line[len("LIBERTY_TEST "):].strip()
                    print(f"  {role or ''} {results[role]}", flush=True)
            log.close()

        followers = [threading.Thread(target=follow, args=client, daemon=True) for client in clients]
        for follower in followers:
            follower.start()
        deadline = time.time() + options.hold + 300
        for role, process, _ in clients:
            try:
                process.wait(max(0.0, deadline - time.time()))
            except subprocess.TimeoutExpired:
                process.kill()
        for follower in followers:
            follower.join(10)
        result = "; ".join(f"{role or ''} {results.get(role, 'no report')}".strip() for role, _, _ in clients)
        send_ctrl_break(server)
        stopped.wait(STOP_TIME)
        return result
    finally:
        for process in [client[1] for client in clients] + [server]:
            if process is not None and process.poll() is None:
                process.kill()
                process.wait()
        game_slots.give_back(held)


def client_log_name(role):
    return CLIENT_LOG if role is None else f"client-{role}.tsv"


def read_server(path):
    walls, clocks, games, positions, owned = [], [], [], {}, set()
    with open(path, encoding="utf-8") as file:
        for line in file:
            parts = line.rstrip("\n").split("\t")
            if parts[0] == "T":
                walls.append(float(parts[1]))
                clocks.append(float(parts[2]))
                games.append(float(parts[3]))
            elif parts[0] == "O" and walls:
                times, points = positions.setdefault(parts[1], ([], []))
                if times and times[-1] == games[-1]:
                    continue
                times.append(games[-1])
                points.append([float(part) for part in parts[3:6]])
                if parts[2] == "1":
                    owned.add(parts[1])
    return walls, clocks, positions, owned


def read_client(path):
    frames, answers = [], []
    with open(path, encoding="utf-8") as file:
        for line in file:
            parts = line.rstrip("\n").split("\t")
            if parts[0] == "F":
                values = [float(part) for part in parts[1:]]
                frames.append({"wall": values[0], "delta": values[1], "render": values[2], "estimate": values[3],
                               "ping": values[4], "own": values[5:8], "formation": values[11] > 0, "mates": {}})
            elif parts[0] == "M" and frames:
                frames[-1]["mates"][parts[1]] = [float(part) for part in parts[2:5]]
            elif parts[0] == "L" and frames:
                values = [float(part) for part in parts[2:]]
                frames[-1]["lead"] = (parts[1], [values[9] - values[11], values[10] - values[12], 0.0])
            elif parts[0] == "P":
                answers.append([float(part) for part in parts[1:4]])
    return frames, answers


def server_clock(walls, clocks, wall):
    index = bisect.bisect_right(walls, wall) - 1
    if index < 0:
        return None
    following = clocks[index + 1] if index + 1 < len(clocks) else math.inf
    return min(clocks[index] + wall - walls[index], following)


def truth_at(positions, name, time):
    if name not in positions:
        return None
    times, points = positions[name]
    index = bisect.bisect_right(times, time) - 1
    if index < 0 or index + 1 >= len(times):
        return None
    fraction = (time - times[index]) / (times[index + 1] - times[index])
    return [a + (b - a) * fraction for a, b in zip(points[index], points[index + 1])]


def fit_residual(times, values, center):
    """The distance of values[center] from the least squares quadratic through the points within FIT_TIME of it."""
    t0 = times[center]
    low = bisect.bisect_left(times, t0 - FIT_TIME)
    high = bisect.bisect_right(times, t0 + FIT_TIME)
    if low == 0 or high == len(times) or high - low < 7:
        return None
    sums = [0.0] * 5
    for index in range(low, high):
        x = times[index] - t0
        power = 1.0
        for k in range(5):
            sums[k] += power
            power *= x
    matrix = [[sums[0], sums[1], sums[2]], [sums[1], sums[2], sums[3]], [sums[2], sums[3], sums[4]]]
    determinant = det3(matrix)
    if determinant == 0:
        return None
    squared = 0.0
    for axis in range(3):
        right = [0.0, 0.0, 0.0]
        for index in range(low, high):
            x = times[index] - t0
            value = values[index][axis]
            right[0] += value
            right[1] += value * x
            right[2] += value * x * x
        replaced = [row[:] for row in matrix]
        for row in range(3):
            replaced[row][0] = right[row]
        constant = det3(replaced) / determinant
        squared += (values[center][axis] - constant) ** 2
    return math.sqrt(squared)


def det3(m):
    return (m[0][0] * (m[1][1] * m[2][2] - m[1][2] * m[2][1]) - m[0][1] * (m[1][0] * m[2][2] - m[1][2] * m[2][0])
            + m[0][2] * (m[1][0] * m[2][1] - m[1][1] * m[2][0]))


def rms(values):
    return math.sqrt(sum(value * value for value in values) / len(values)) if values else 0.0


def mean(values):
    return sum(values) / len(values) if values else 0.0


def deviation(values):
    average = mean(values)
    return math.sqrt(mean([(value - average) ** 2 for value in values])) if values else 0.0


def percentile(values, share):
    ordered = sorted(values)
    return ordered[min(len(ordered) - 1, int(share * len(ordered)))] if ordered else 0.0


def mate_errors(names, chosen, positions):
    """([fit residuals, cm], [velocity steps, m/s], [drawn errors, cm]) of the mates' positions relative to the
    player's ship."""
    residuals, velocity_steps, drawn = [], [], []
    for name in names:
        times, relative = [], []
        for frame in chosen:
            if name in frame["mates"]:
                times.append(frame["time"])
                relative.append([a - b for a, b in zip(frame["mates"][name], frame["own"])])
        for index in range(len(times)):
            residual = fit_residual(times, relative, index)
            if residual is not None:
                residuals.append(residual * 100.0)
        for index in range(2, len(times)):
            first_step = times[index - 1] - times[index - 2]
            second_step = times[index] - times[index - 1]
            if first_step <= 0 or second_step <= 0:
                continue
            before = [(a - b) / first_step for a, b in zip(relative[index - 1], relative[index - 2])]
            after = [(a - b) / second_step for a, b in zip(relative[index], relative[index - 1])]
            velocity_steps.append(math.dist(before, after))
        for frame in chosen:
            if name in frame["mates"]:
                truth = truth_at(positions, name, frame["render"])
                if truth is not None:
                    drawn.append(math.dist(frame["mates"][name], truth) * 100.0)
    return residuals, velocity_steps, drawn


def lead_errors(frames):
    """([fit residuals], [second differences]) of the lead mark relative to its target on screen, in pixels, over
    each run of at least LEAD_FRAMES frames showing the same target's mark."""
    runs, current = [], []
    for frame in frames:
        if current and ("lead" not in frame or frame["lead"][0] != current[-1]["lead"][0]
                        or frame["wall"] - current[-1]["wall"] > LEAD_GAP):
            runs.append(current)
            current = []
        if "lead" in frame:
            current.append(frame)
    runs.append(current)
    residuals, steps = [], []
    for run in [run for run in runs if len(run) >= LEAD_FRAMES]:
        times = [frame["wall"] for frame in run]
        marks = [frame["lead"][1] for frame in run]
        residuals += [residual for residual in (fit_residual(times, marks, index) for index in range(len(run)))
                      if residual is not None]
        steps += [math.dist([2 * b - a - c for a, b, c in zip(marks[index - 2], marks[index - 1], marks[index])],
                            [0.0, 0.0, 0.0]) for index in range(2, len(run))]
    return residuals, steps


def lead_summary(frames):
    residuals, steps = lead_errors(frames)
    return {"lead frames": len(steps), "lead rms px": rms(residuals), "lead p99 px": percentile(residuals, 0.99),
            "lead step px": rms(steps), "lead step p99": percentile(steps, 0.99)}


def analyse(folder, label):
    walls, clocks, positions, owned = read_server(os.path.join(folder, SERVER_LOG))
    names = sorted(name for name in os.listdir(folder) if name.startswith("client") and name.endswith(".tsv"))
    summaries = [analyse_client(folder, name, f"{label}{name[len('client'):-len('.tsv')]}", walls, clocks, positions,
                                owned) for name in names]
    summaries = [summary for summary in summaries if summary is not None]
    with open(os.path.join(folder, SUMMARY), "w", encoding="utf-8", newline="\n") as file:
        if summaries:
            file.write("\t".join(summaries[0]) + "\n")
        for summary in summaries:
            file.write("\t".join(f"{value:.3f}" if isinstance(value, float) else str(value)
                                 for value in summary.values()) + "\n")
    return summaries


def analyse_client(folder, name, label, walls, clocks, positions, owned):
    frames, answers = read_client(os.path.join(folder, name))
    first = next((index for index, frame in enumerate(frames) if frame["formation"] and any(
        math.dist(position, frame["own"]) < CLOSE_RANGE for position in frame["mates"].values())), None)
    if first is None:
        print(f"{folder}: {name}: the player was never in formation with the wing")
        summary = dict(label=label, **lead_summary(frames))
        if not summary["lead frames"]:
            return None
        for key, value in summary.items():
            print(f"  {key:14} {value:.3f}" if isinstance(value, float) else f"  {key:14} {value}")
        return summary
    start = frames[first]["wall"] + SETTLE_TIME
    chosen = [frame for frame in frames if frame["formation"] and frame["wall"] >= start]
    game = 0.0
    for frame in frames:
        game += frame["delta"]
        frame["time"] = game

    counts = {}
    for frame in chosen:
        for mate, position in frame["mates"].items():
            if math.dist(position, frame["own"]) < MATE_RANGE:
                counts[mate] = counts.get(mate, 0) + 1
    mates = [mate for mate, count in counts.items() if count > 0.9 * len(chosen)]
    residuals, velocity_steps, drawn = mate_errors([mate for mate in mates if mate not in owned], chosen, positions)
    player_residuals, _, _ = mate_errors([mate for mate in mates if mate in owned], chosen, positions)
    pair_residuals = []
    npcs = [mate for mate in mates if mate not in owned]
    for first_mate, second_mate in zip(npcs, npcs[1:]):
        pair = [dict(frame, own=frame["mates"][second_mate]) for frame in chosen
                if first_mate in frame["mates"] and second_mate in frame["mates"]]
        pair_residuals += mate_errors([first_mate], pair, positions)[0]

    steps, lags, errors = [], [], []
    for previous, frame in zip(chosen, chosen[1:]):
        if frame["time"] - previous["time"] < 0.5:
            steps.append((frame["render"] - previous["render"] - frame["delta"]) * 1000.0)
    for frame in chosen:
        server = server_clock(walls, clocks, frame["wall"])
        if server is not None and server != math.inf:
            lags.append((server - frame["render"]) * 1000.0)
            errors.append((frame["estimate"] - server) * 1000.0)
    trips = [answer[1] * 1000.0 for answer in answers if answer[0] >= start]

    speed = mean([math.dist(frame["own"], previous["own"]) / (frame["time"] - previous["time"])
                  for previous, frame in zip(chosen, chosen[1:]) if frame["time"] > previous["time"]])
    summary = {
        "label": label,
        "frames": len(chosen),
        "fps": len(chosen) / max(1e-9, chosen[-1]["time"] - chosen[0]["time"]) if len(chosen) > 1 else 0,
        "mates": len([mate for mate in mates if mate not in owned]),
        "jitter rms cm": rms(residuals),
        "jitter p99 cm": percentile(residuals, 0.99),
        "jitter ms": rms(residuals) * 10.0 / speed if speed > 0 else 0.0,
        "dv rms m/s": rms(velocity_steps),
        "mate-mate cm": rms(pair_residuals),
        "players": len([mate for mate in mates if mate in owned]),
        "player rms cm": rms(player_residuals),
        "player ms": rms(player_residuals) * 10.0 / speed if speed > 0 else 0.0,
        "step rms ms": rms(steps),
        "step max ms": max((abs(step) for step in steps), default=0.0),
        "lag ms": mean(lags),
        "lag sd ms": deviation(lags),
        "est err ms": mean(errors),
        "est sd ms": deviation(errors),
        "drawn err cm": mean(drawn),
        "drawn p99 cm": percentile(drawn, 0.99),
        "speed m/s": speed,
        "ping ms": mean([frame["ping"] for frame in chosen]),
        "rtt ms": mean(trips),
        "rtt min ms": min(trips, default=0.0),
        "delay ms": mean([answer[2] * 1000.0 for answer in answers if answer[0] >= start]),
        **lead_summary(frames),
    }
    for key, value in summary.items():
        print(f"  {key:14} {value:.3f}" if isinstance(value, float) else f"  {key:14} {value}")
    return summary


def main():
    parser = argparse.ArgumentParser(description="Runs and measures the formation jitter check.")
    parser.add_argument("folder", help="the runs folder")
    parser.add_argument("--exe", default=os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))),
                                                      "target", "release"))
    parser.add_argument("--latency", help="MS[,SPREAD_MS]: each way, on the client")
    parser.add_argument("--network-quality", default="medium", choices=["low", "medium", "high"])
    parser.add_argument("--hold", type=float, default=40.0, help="seconds in formation")
    parser.add_argument("--clients", type=int, default=1, help="players in formation, each with its own client")
    parser.add_argument("--route", default="mp-formation-jitter", help="the client's route")
    parser.add_argument("--label", help="the summary's label (the folder's name)")
    parser.add_argument("--analyse", action="store_true", help="only measure the runs folder's logs")
    options = parser.parse_args()
    folder = os.path.abspath(options.folder)
    if not options.analyse:
        print(f"{folder}: {run(folder, os.path.abspath(options.exe), options)}")
    analyse(folder, options.label or os.path.basename(folder))


if __name__ == "__main__":
    main()
