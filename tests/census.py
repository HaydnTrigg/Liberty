"""The population census of a run (run_tests.py --census): how many NPC ships are near each player in space.

Whoever hosts the server (the client in single player, LibertyServer with --server) writes census.tsv: every
second of the server's game time, for each player with a ship in space, a line of the game time, the
player's account, the system, and the NPC ships of that system within 5 km and within 10 km of the ship.
A run's summary (census-summary.tsv in its runs folder) has, for each system, the samples and the mean,
minimum and maximum of both counts.

    python tests/census.py RUNS_FOLDER [OTHER_RUNS_FOLDER] [--only SELECTOR ...]

prints a run's summary, or two runs' side by side with the difference of the means (the second's against
the first's, in percent), such as a single player run and a --server run of the same cases and seed.
--only counts only the cases a selector takes (as run_tests.py's selectors do).
"""

import argparse
import glob
import os

import server

FILE = "census.tsv"
SUMMARY = "census-summary.tsv"
RANGES = ("5 km", "10 km")


def taken(name, selectors, separator=":"):
    return not selectors or any(name == selector or name.startswith(selector + separator) for selector in selectors)


def read(runs_folder, selectors=()):
    """{system: [(count within 5 km, count within 10 km), ...]} of the run's census files, of the cases the
    selectors take (all without one): the server's in the runs folder, whose accounts' cases server.ACCOUNTS
    has, and each case's in its own."""
    selectors = [selector.lower().rstrip(":") for selector in selectors]
    cases = {}
    if os.path.exists(os.path.join(runs_folder, server.ACCOUNTS)):
        with open(os.path.join(runs_folder, server.ACCOUNTS), encoding="utf-8") as file:
            cases = dict(line.rstrip("\n").split("\t") for line in file)
    paths = [path for path in glob.glob(os.path.join(runs_folder, "*", FILE))
             if taken(os.path.basename(os.path.dirname(path)), [selector.replace(":", "_") for selector in selectors],
                      "_")]
    samples = {}
    for path, server_file in [(path, True) for path in glob.glob(os.path.join(runs_folder, FILE))] + \
            [(path, False) for path in paths]:
        with open(path, encoding="utf-8") as file:
            for line in file:
                _, account, system, near, far = line.rstrip("\n").split("\t")
                if not server_file or taken(cases.get(account, ""), selectors):
                    samples.setdefault(system.lower(), []).append((int(near), int(far)))
    return samples


def summary(samples):
    """{system: (samples, [(mean, minimum, maximum) for each range])}, with "all" for every sample."""
    every = [sample for values in samples.values() for sample in values]
    result = {}
    for system, values in sorted(samples.items()) + ([("all", every)] if every else []):
        result[system] = (len(values), [(sum(counts) / len(counts), min(counts), max(counts))
                                        for counts in zip(*values)])
    return result


def write(runs_folder):
    """Writes the run's summary and returns it."""
    result = summary(read(runs_folder))
    with open(os.path.join(runs_folder, SUMMARY), "w", encoding="utf-8") as file:
        file.write("system\tsamples\t" + "\t".join(f"{kind} {name}" for name in RANGES
                                                    for kind in ("mean", "min", "max")) + "\n")
        for system, (count, ranges) in result.items():
            file.write(f"{system}\t{count}\t" + "\t".join(f"{mean:.2f}\t{low}\t{high}" for mean, low, high in ranges)
                       + "\n")
    return result


def show(result):
    print(f"{'system':8} {'samples':>8}  " + "  ".join(f"{name:>16}" for name in RANGES))
    for system, (count, ranges) in result.items():
        print(f"{system:8} {count:8}  " + "  ".join(f"{mean:6.2f} {low:4} {high:4}" for mean, low, high in ranges))


def compare(first, second):
    print(f"{'system':8} {'samples':>13}  " + "  ".join(f"{name + ' means':>22}" for name in RANGES))
    for system in [system for system in first if system in second]:
        (count, ranges), (other_count, other_ranges) = first[system], second[system]
        parts = []
        for (mean, _, _), (other, _, _) in zip(ranges, other_ranges):
            change = f"{(other - mean) / mean * 100:+5.0f}%" if mean else "     -"
            parts.append(f"{mean:6.2f} {other:6.2f} {change}")
        print(f"{system:8} {count:6} {other_count:6}  " + "  ".join(f"{part:>22}" for part in parts))


def main():
    parser = argparse.ArgumentParser(description="Summarises or compares runs' population censuses.")
    parser.add_argument("runs", nargs="+", help="one runs folder, or two to compare")
    parser.add_argument("--only", nargs="+", default=[], metavar="SELECTOR", help="only these cases")
    options = parser.parse_args()
    if len(options.runs) > 2:
        parser.error("one runs folder, or two to compare")
    results = [summary(read(folder, options.only)) for folder in options.runs]
    if len(results) == 1:
        show(results[0])
    else:
        compare(*results)


if __name__ == "__main__":
    main()
