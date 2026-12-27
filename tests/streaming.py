"""The streaming check of a multiplayer run (run_tests.py --server --streaming): how far what each client shows of
the objects the server streams to it (NPC ships and other players' ships) is from the server's truth, and how
much the streaming costs.

The server writes truth.tsv in the runs folder; on each frame, for each system with players in it:

    T  wall clock  system
    C  account  the time the server stamps on that account's updates (its observer's clock)  the objects it
       has made on that client, each followed by a comma                                    (each player there)
    O  object  1 if a player owns it, else 0  position x y z  orientation x y z w   (each object a player knows)

Each client writes stream.tsv in its case's folder, while in space:

    A  account                                                                       (first)
    S  wall clock  its estimate of the server's time it shows  system                (every 0.1 s)
    O  object  position x y z  orientation x y z w  distance from the player's ship (each object it shows)
    B  wall clock  bytes received  update packets received                          (every second)

The estimate of the server's time is the client's: today it is the latest update's server time plus the time
since it came, at the least delay seen (the client extrapolates to its now). Each shown object that the server
has made on that client is compared with the server's object at that server time (interpolated between the
server's frames), and also at the same wall clock time ("now"); the others, which the client still shows
though the server has none or has not made them there, are counted as stale. The errors are grouped by the
distance from the player's ship.

    python tests/streaming.py RUNS_FOLDER [MORE_RUNS_FOLDERS ...] [--label TEXT]

prints each run's summary and writes it to streaming-summary.tsv in its runs folder, labelled (the runs
folder's name unless --label), so runs of different streaming levels can be compared.
"""

import argparse
import bisect
import glob
import math
import os

TRUTH = "truth.tsv"
STREAM = "stream.tsv"
SUMMARY = "streaming-summary.tsv"
DISTANCES = [(0, 500), (500, 1500), (1500, 2500), (2500, 5000), (5000, math.inf)]
GAP = 2.0       # seconds without a B line that end a stretch of the rates


def read_truth(path):
    """{system: (wall clocks, [{account: (server time, {objects made there})}],
    [{object: (owned, position, orientation)}])}."""
    systems = {}
    frame = None
    with open(path, encoding="utf-8") as file:
        for line in file:
            parts = line.rstrip("\n").split("\t")
            if parts[0] == "T":
                walls, clocks, objects = systems.setdefault(parts[2].lower(), ([], [], []))
                walls.append(float(parts[1]))
                clocks.append({})
                objects.append({})
                frame = (clocks[-1], objects[-1])
            elif parts[0] == "C" and frame:
                frame[0][parts[1]] = (float(parts[2]), set(parts[3].split(",")[:-1]))
            elif parts[0] == "O" and frame:
                values = [float(part) for part in parts[3:]]
                frame[1][parts[1]] = (parts[2] == "1", values[:3], values[3:7])
    return systems


def clock_segments(walls, clocks, account):
    """[(server times, frame indices)] of the account's observer clocks in a system, a new one each time the
    clock starts again."""
    segments = []
    last = None
    for index, frame in enumerate(clocks):
        if account not in frame:
            last = None
            continue
        time = frame[account][0]
        if last is None or time < last:
            segments.append(([], []))
        segments[-1][0].append(time)
        segments[-1][1].append(index)
        last = time
    return segments


def bracket(values, value):
    """(index, fraction) of value between values[index] and values[index + 1], or None outside them."""
    index = bisect.bisect_right(values, value) - 1
    if index < 0 or index + 1 >= len(values) or values[index + 1] <= values[index]:
        return None
    return index, (value - values[index]) / (values[index + 1] - values[index])


def pose(objects, first, second, fraction, name):
    """(owned, position, orientation) of the object between two frames, or None if either lacks it."""
    if name not in objects[first] or name not in objects[second]:
        return None
    owned, position, orientation = objects[first][name]
    _, other_position, other_orientation = objects[second][name]
    if sum(a * b for a, b in zip(orientation, other_orientation)) < 0:
        other_orientation = [-part for part in other_orientation]
    blended = [a + (b - a) * fraction for a, b in zip(orientation, other_orientation)]
    length = math.sqrt(sum(part * part for part in blended)) or 1.0
    return owned, [a + (b - a) * fraction for a, b in zip(position, other_position)], [part / length for part in blended]


def errors(shown, truth):
    """(position error in meters, orientation error in degrees)."""
    _, position, orientation = truth
    dot = abs(sum(a * b for a, b in zip(shown[3:7], orientation)))
    norm = math.sqrt(sum(part * part for part in shown[3:7])) or 1.0
    return math.dist(shown[:3], position), math.degrees(2 * math.acos(min(1.0, dot / norm)))


def read_stream(path):
    """(account, [(wall, estimate, system, [(object, values)])], [(wall, bytes, updates)])."""
    account, samples, rates = None, [], []
    with open(path, encoding="utf-8") as file:
        for line in file:
            parts = line.rstrip("\n").split("\t")
            if parts[0] == "A":
                account = parts[1]
            elif parts[0] == "S":
                samples.append((float(parts[1]), float(parts[2]), parts[3].lower(), []))
            elif parts[0] == "O" and samples:
                samples[-1][3].append((parts[1], [float(part) for part in parts[2:]]))
            elif parts[0] == "B":
                rates.append((float(parts[1]), int(parts[2]), int(parts[3])))
    return account, samples, rates


def percentile(values, share):
    ordered = sorted(values)
    return ordered[min(len(ordered) - 1, int(share * len(ordered)))] if ordered else 0.0


def check(runs_folder):
    """{(kind, distance bin, "server time" or "now"): ([position errors], [orientation errors])}, with the
    stale objects as {("stale", distance bin, "server time"): ([], [])} entries' counts; and the clients'
    [(bytes per second, updates per second, updates per shown object per second)]."""
    truth = read_truth(os.path.join(runs_folder, TRUTH))
    found = {}
    rates = []
    for path in glob.glob(os.path.join(runs_folder, "*", STREAM)):
        account, samples, counters = read_stream(path)
        if account is None:
            continue
        segments = {}
        shown = 0
        for wall, estimate, system, objects in samples:
            if system not in truth:
                continue
            walls, clocks, frames = truth[system]
            if system not in segments:
                segments[system] = clock_segments(walls, clocks, account)
            shown += len(objects)
            matched = None
            for times, indices in segments[system]:
                if walls[indices[0]] - 1.0 <= wall <= walls[indices[-1]] + 1.0:
                    found_bracket = bracket(times, estimate)
                    if found_bracket:
                        matched = (indices[found_bracket[0]], indices[found_bracket[0] + 1], found_bracket[1])
                    break
            if matched is None:
                continue
            made = clocks[matched[0]][account][1]
            now = bracket(walls, wall)
            now = now and (now[0], now[0] + 1, now[1])
            for name, values in objects:
                band = next(f"{low / 1000:g}-{high / 1000:g} km" for low, high in DISTANCES if low <= values[7] < high)
                if name not in made:
                    for key in (("stale", band, "server time"), ("stale", "all", "server time")):
                        found.setdefault(key, ([], []))[0].append(0.0)
                    continue
                for clock, where in (("server time", matched), ("now", now)):
                    real = where and pose(frames, *where, name)
                    if not real:
                        continue
                    kind = "player" if real[0] else "npc"
                    position, angle = errors(values, real)
                    for key in ((kind, band, clock), (kind, "all", clock)):
                        lists = found.setdefault(key, ([], []))
                        lists[0].append(position)
                        lists[1].append(angle)
        seconds = received = updates = 0.0
        for (wall, data, count), (next_wall, next_data, next_count) in zip(counters, counters[1:]):
            if next_wall - wall <= GAP:
                seconds += next_wall - wall
                received += next_data - data
                updates += next_count - count
        if seconds > 0:
            objects_shown = shown / len(samples) if samples else 0.0
            rates.append((received / seconds, updates / seconds,
                          updates / seconds / objects_shown if objects_shown else 0.0))
    return found, rates


def summarise(runs_folder, label=None):
    """Prints and writes the run's summary."""
    label = label or os.path.basename(os.path.normpath(runs_folder))
    found, rates = check(runs_folder)
    rows = []
    for (kind, band, clock), (positions, angles) in sorted(found.items()):
        if kind == "stale":
            rows.append((label, kind, band, clock, len(positions), 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0))
            continue
        rows.append((label, kind, band, clock, len(positions), sum(positions) / len(positions),
                     percentile(positions, 0.5), percentile(positions, 0.95), max(positions),
                     sum(angles) / len(angles), percentile(angles, 0.5), percentile(angles, 0.95), max(angles)))
    with open(os.path.join(runs_folder, SUMMARY), "w", encoding="utf-8") as file:
        file.write("label\tkind\tdistance\tcompared at\tsamples\tposition mean\tposition median\tposition p95\t"
                   "position max\tangle mean\tangle median\tangle p95\tangle max\n")
        for row in rows:
            file.write("\t".join(f"{value:.3f}" if isinstance(value, float) else str(value) for value in row) + "\n")
        for bytes_rate, update_rate, object_rate in rates:
            file.write(f"{label}\tclient\t\trates\t\t{bytes_rate:.1f}\t{update_rate:.2f}\t{object_rate:.3f}\n")
    print(f"{label}: {len(rates)} clients")
    print(f"  {'kind':6} {'distance':11} {'compared at':11} {'samples':>8}  {'position m: mean median p95 max':>34}"
          f"  {'angle deg: mean median p95 max':>34}")
    for row in rows:
        print(f"  {row[1]:6} {row[2]:11} {row[3]:11} {row[4]:8}  " + " ".join(f"{value:8.2f}" for value in row[5:9])
              + "  " + " ".join(f"{value:8.2f}" for value in row[9:]))
    if rates:
        for name, index in (("bytes per second", 0), ("updates per second", 1), ("updates per object per second", 2)):
            values = [rate[index] for rate in rates]
            print(f"  {name} per client: mean {sum(values) / len(values):.2f}, median {percentile(values, 0.5):.2f}, "
                  f"max {max(values):.2f}")


def main():
    parser = argparse.ArgumentParser(description="Compares what multiplayer clients showed with the server's truth.")
    parser.add_argument("runs", nargs="+", help="the runs folders")
    parser.add_argument("--label", help="the summary's label (the runs folder's name)")
    options = parser.parse_args()
    for runs_folder in options.runs:
        summarise(runs_folder, options.label)


if __name__ == "__main__":
    main()
