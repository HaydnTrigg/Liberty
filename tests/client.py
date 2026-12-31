"""The tests' common parts: reading the game's data, and running one client on a test case."""

import dataclasses
import math
import os
import re
import shutil
import struct
import subprocess
import threading
import time

import census
import game_slots
import streaming

TESTS = os.path.dirname(os.path.abspath(__file__))
REPOSITORY = os.path.dirname(TESTS)
DATA = os.path.join(REPOSITORY, "DATA")
SPAWN_DISTANCE = 2000.0                   # from a base, for a case that starts in space near one
SAVE_NAME = "Save7e57.fl"  # a case's save is copied into its save folder under this name
UNAVAILABLE = "no mission of type"  # a client's failure that only says the case cannot be run

_running = set()
_lock = threading.Lock()


@dataclasses.dataclass
class Case:
    """One test: a client playing a route of Rust/liberty-client/src/test on a save."""

    name: str            # its place in the suite, such as tradelanes:li01:<lane>; selectors match its start
    route: str           # LIBERTY_TEST
    save: object         # () -> the save's bytes
    environment: dict    # the route's variables
    timeout: float       # real seconds it may take
    note: str = ""       # shown with its result, such as its seed


def background_window(shown=False):
    """Start-up info that opens the client's window minimized, or shown if asked, and not activated, so a test
    run never takes the user's focus or mouse."""
    startup = subprocess.STARTUPINFO()
    startup.dwFlags |= subprocess.STARTF_USESHOWWINDOW
    startup.wShowWindow = 4 if shown else 7    # SW_SHOWNOACTIVATE, SW_SHOWMINNOACTIVE
    return startup


def read_ini(path):
    """[(section, {key: [[value, ...], ...]})] of a binary (BINI) or text ini file."""
    with open(path, "rb") as file:
        data = file.read()
    sections = []
    if data[:4] != b"BINI":
        for line in data.decode("latin-1").splitlines():
            line = line.split(";")[0].strip()
            if line.startswith("["):
                sections.append((line.strip("[]").lower(), {}))
            elif "=" in line and sections:
                key, value = line.split("=", 1)
                sections[-1][1].setdefault(key.strip().lower(), []).append([part.strip() for part in value.split(",")])
        return sections

    strings = struct.unpack_from("<I", data, 8)[0]

    def text(offset):
        return data[strings + offset:data.index(b"\0", strings + offset)].decode("latin-1")

    position = 12
    while position < strings:
        name, entry_count = struct.unpack_from("<HH", data, position)
        position += 4
        entries = {}
        for _ in range(entry_count):
            key, value_count = struct.unpack_from("<HB", data, position)
            position += 3
            values = []
            for _ in range(value_count):
                kind = data[position]
                position += 1
                if kind == 1:
                    values.append(struct.unpack_from("<i", data, position)[0])
                elif kind == 2:
                    values.append(struct.unpack_from("<f", data, position)[0])
                else:
                    values.append(text(struct.unpack_from("<I", data, position)[0]))
                position += 4
            entries.setdefault(text(key).lower(), []).append(values)
        sections.append((text(name).lower(), entries))
    return sections


def systems():
    """{system nickname: its ini file's path}."""
    universe = os.path.join(DATA, "UNIVERSE")
    return {str(entries["nickname"][0][0]): os.path.join(universe, str(entries["file"][0][0]))
            for section, entries in read_ini(os.path.join(universe, "universe.ini"))
            if section == "system" and "file" in entries}


def spawn_point(dock, center, spheres):
    """SPAWN_DISTANCE from the dock, away from its planet or station if that is outside every one of the
    (place, radius) spheres, else along an axis or a diagonal that is."""
    away = [dock[axis] - center[axis] for axis in range(3)]
    length = math.hypot(*away)
    directions = ([[part / length for part in away]] if length > 1.0 else []) + \
        [[1, 0, 0], [-1, 0, 0], [0, 0, 1], [0, 0, -1], [0, 1, 0], [0, -1, 0]] + \
        [[x, 0, z] for x in (math.sqrt(0.5), -math.sqrt(0.5)) for z in (math.sqrt(0.5), -math.sqrt(0.5))]
    points = [[dock[axis] + direction[axis] * SPAWN_DISTANCE for axis in range(3)] for direction in directions]
    return next((point for point in points
                 if all(math.dist(point, position) > radius for position, radius in spheres)), points[0])


# Story bases no player can dock with: a shield closes Ku07_02_Base's docking port.
CLOSED_BASES = {"ku07_02_base"}


def solar_sizes():
    """{solar archetype, lowercase: its radius}."""
    return {str(entries["nickname"][0][0]).lower(): float(entries["solar_radius"][0][0])
            for section, entries in read_ini(f"{DATA}/SOLAR/solararch.ini")
            if section == "solar" and "solar_radius" in entries}


def system_layout(path, sizes):
    """([(entries, position)] of the system's objects, the (place, radius) spheres a ship must not start in)."""
    objects, spheres = [], []
    for section, entries in read_ini(path):
        if section != "object":
            continue
        position = [float(part) for part in entries["pos"][0]]
        objects.append((entries, position))
        # A ship must start well out of a planet's or sun's atmosphere, and not inside another object.
        if "atmosphere_range" in entries:
            spheres.append((position, float(entries["atmosphere_range"][0][0]) + 1000.0))
        else:
            size = sizes.get(str(entries.get("archetype", [[""]])[0][0]).lower(), 0.0)
            spheres.append((position, size + 100.0))
    return objects, spheres


def gate_places():
    """[(system, gate nickname, its place, its z axis, the system it leads to, the place there, whether it is a
    jump hole)] of every jump gate and jump hole. A gate is entered going along its z axis, so its front is the
    other way. An airlock is neither, and the story keeps them shut."""
    sizes = solar_sizes()
    layouts = {system.lower(): (system, *system_layout(path, sizes)) for system, path in systems().items()}
    where = {(system, str(entries["nickname"][0][0]).lower()): position
             for system, (_, objects, _) in layouts.items() for entries, position in objects}
    places = []
    for system, objects, _ in layouts.values():
        for entries, position in objects:
            if "goto" not in entries or "airlock" in str(entries["archetype"][0][0]).lower():
                continue
            target, exit_object = (str(part) for part in entries["goto"][0][:2])
            x, y, z = (math.radians(float(part)) for part in entries.get("rotate", [[0, 0, 0]])[0])
            axis = (math.cos(x) * math.cos(z) * math.sin(y) + math.sin(x) * math.sin(z),
                    math.cos(x) * math.sin(y) * math.sin(z) - math.sin(x) * math.cos(z),
                    math.cos(x) * math.cos(y))
            places.append((system, str(entries["nickname"][0][0]), position, axis,
                           layouts[target.lower()][0], where[target.lower(), exit_object.lower()],
                           str(entries["archetype"][0][0]).lower().startswith("jumphole")))
    return places


def docking_places():
    """{base, lowercase: (system, the object to dock with, where to start in space, that object's place)} of
    every base a player's ship can dock with: a planet's docking ring, or else the station itself. A mining
    station only moors large ships, so it is not one."""
    dockable = {str(entries["nickname"][0][0]).lower()
                for section, entries in read_ini(f"{DATA}/SOLAR/solararch.ini")
                if section == "solar" and any(str(sphere[0]).lower() in ("ring", "berth")
                                              for sphere in entries.get("docking_sphere", []))}
    sizes = solar_sizes()
    places = {}
    for system, path in systems().items():
        objects, spheres = system_layout(path, sizes)
        docks = {}
        for entries, position in objects:
            if "dock_with" not in entries:
                continue
            base = str(entries["dock_with"][0][0]).lower()
            archetype = str(entries.get("archetype", [[""]])[0][0]).lower()
            if archetype not in dockable or base in CLOSED_BASES:
                continue
            rank = 0 if archetype.startswith("dock_ring") else 1 if "base" in entries else 2
            if base not in docks or rank < docks[base][0]:
                docks[base] = (rank, str(entries["nickname"][0][0]), position)
        for base, (_, nickname, position) in docks.items():
            center = next((where for entries, where in objects
                           if str(entries.get("base", [[""]])[0][0]).lower() == base and "dock_with" not in entries),
                          position)
            places[base] = (system, nickname, spawn_point(position, center, spheres), position)
    return places


def dock_environment(place):
    """The variables that tell a route the base to fly to, from its entry of docking_places()."""
    system, dock, _, position = place
    return {"LIBERTY_TEST_DOCK": dock, "LIBERTY_TEST_DOCK_SYSTEM": system,
            "LIBERTY_TEST_DOCK_POSITION": ",".join(f"{value:.0f}" for value in position)}


def _id_table():
    table = []
    for index in range(256):
        value = index
        for _ in range(8):
            value = value >> 1 ^ 0xA001 << 14 if value & 1 else value >> 1
        table.append(value)
    return table


_ID_TABLE = _id_table()


def create_id(nickname):
    """The game's id of a nickname (CreateID), as saves write it."""
    value = 0
    for byte in nickname.lower().encode("latin-1"):
        value = value >> 8 ^ _ID_TABLE[(value ^ byte) & 0xFF]
    value = int.from_bytes(value.to_bytes(4, "little"), "big")
    return value >> 2 | 0x80000000


def read_package(nickname):
    """(ship archetype, the save's equip lines) of the ship dealer's package: a ship as it is bought."""
    goods = {str(entries["nickname"][0][0]): entries
             for section, entries in read_ini(f"{DATA}/EQUIPMENT/goods.ini") if section == "good"}
    package = goods[nickname]
    lines = [f"equip = {addon[0]}" + ("" if str(addon[1]) == "internal" else f", {addon[1]}")
             for addon in package["addon"]]
    return str(goods[str(package["hull"][0][0])]["ship"][0][0]), lines


def system_objects(system):
    """{nickname, lowercase: (entries, position)} of the system's objects and zones."""
    path = {name.lower(): path for name, path in systems().items()}[system.lower()]
    return {str(entries["nickname"][0][0]).lower(): (entries, [float(part) for part in entries["pos"][0]])
            for section, entries in read_ini(path) if section in ("object", "zone") and "pos" in entries}


def point(position):
    return ",".join(f"{value:.0f}" for value in position)


def read_loadout(nickname):
    """(ship archetype, the save's equip and cargo lines) of the loadout."""
    for section, entries in read_ini(f"{DATA}/SHIPS/loadouts.ini"):
        if section == "loadout" and str(entries["nickname"][0][0]) == nickname:
            lines = [f"equip = {', '.join(str(part) for part in equip)}" for equip in entries["equip"]]
            lines += [f"cargo = {', '.join(str(part) for part in cargo)}" for cargo in entries.get("cargo", [])]
            return str(entries["archetype"][0][0]), lines
    raise ValueError(f"no loadout {nickname}")


def initial_world():
    """The initial world's [Group] blocks, as text."""
    with open(os.path.join(DATA, "initialworld.ini"), "rb") as file:
        world = file.read().decode("latin-1")
    return world[world.index("[Group]"):]


def group_names(world):
    """The nicknames of the world's groups."""
    return [value.strip() for key, _, value in (line.partition("=") for line in world.splitlines())
            if key.strip().lower() == "nickname"]


def make_save(values, groups, world, equipment=None, reputation=0):
    """A test save: the template (template.fl) with these [Player] values (None drops the template's
    line), the player's reputation towards every group (0 is neutral; a dict gives it per group, 0 for the
    rest), the equipment lines instead of its own if given, and the world appended."""
    with open(os.path.join(TESTS, "template.fl"), "rb") as file:
        template = file.read().decode("latin-1")
    lines = []
    houses_written = False
    keys = {line.partition("=")[0].strip().lower() for line in template.splitlines()}
    for line in template.splitlines():
        key = line.partition("=")[0].strip().lower()
        if key == "house":
            if not houses_written:
                lines.extend(f"house = {reputation.get(group.lower(), 0) if isinstance(reputation, dict) else reputation}, {group}"
                             for group in groups)
                houses_written = True
            continue
        if equipment is not None and key in ("equip", "cargo"):
            continue
        if key in values:
            if values[key] is None:
                continue
            line = f"{line.partition('=')[0].rstrip()} = {values[key]}"
        lines.append(line)
        if key == "system":
            lines.extend(f"{added} = {value}" for added, value in values.items() if added not in keys)
        if equipment is not None and key == "ship_archetype":
            lines.extend(equipment)
    return ("\r\n".join(lines) + "\r\n\r\n" + world + "\r\n").encode("latin-1")


def run_client(case, exe_folder, run_folder, options, windows, say, server=None):
    """Runs a case's client until it exits; returns (status, why, seconds, speed): status is passed,
    failed or unavailable, speed the game seconds per real second its route reported, or None. say is
    called with each of the client's reports. A client that crashes leaves <run_folder>-crash-<pid>.dmp,
    kept when the case runs again, and fails its case, even one that had passed. With the run's server
    (server.py), the client plays the case's account there instead of the save, on the real clock."""
    shutil.rmtree(run_folder, ignore_errors=True)
    user_data = os.path.join(run_folder, "UserData")
    saves = os.path.join(user_data, "Accts", "SinglePlayer")
    os.makedirs(saves)
    with open(os.path.join(saves, SAVE_NAME), "wb") as file:
        file.write(case.save())

    environment = dict(os.environ, **case.environment)
    environment.update(LIBERTY_DATA=DATA, LIBERTY_USER_DATA=user_data, LIBERTY_TEST=case.route,
                       LIBERTY_TEST_NAME=case.name, LIBERTY_TEST_SAVE=SAVE_NAME,
                       LIBERTY_TEST_TIME=str(int(case.timeout)),
                       # The runtime's own dumps (with the heap), which it writes for native faults too: the
                       # game's handler sees only .NET exceptions.
                       DOTNET_DbgEnableMiniDump="1", DOTNET_DbgMiniDumpType="2",
                       DOTNET_DbgMiniDumpName=run_folder + "-crash-%p.dmp")
    if server is not None:
        environment.update(server.client_environment(case))
        if getattr(options, "streaming", False):
            environment["LIBERTY_TEST_STREAM"] = os.path.join(run_folder, streaming.STREAM)
        if getattr(options, "network_quality", None):
            environment["LIBERTY_TEST_NETWORK_QUALITY"] = options.network_quality
    elif getattr(options, "census", False):
        environment["LIBERTY_TEST_CENSUS"] = os.path.join(run_folder, census.FILE)
    settings = [setting for setting in case.environment.get("LIBERTY_SETTINGS", "").split(";") if setting]
    if options.tick_rate > 0 and server is None:
        settings.append(f"Game.FixedFrameRate={options.tick_rate:g}")
    if options.draw_every > 1:
        settings.append(f"Graphics.DrawEvery={options.draw_every}")
    if settings:
        environment["LIBERTY_SETTINGS"] = ";".join(settings)

    slot = None if windows is None else windows.take()
    client = None
    passed, why, speed, last = False, None, None, "no report"
    held = game_slots.take()
    start = time.time()
    try:
        sound = [] if options.use_sound else ["--no-sound"]
        client = subprocess.Popen([os.path.join(exe_folder, "Lancer.exe"), "-w", "-q", "+M800", *sound],
                                  cwd=exe_folder, env=environment, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                                  text=True, encoding="utf-8", errors="replace",
                                  creationflags=subprocess.CREATE_NO_WINDOW, startupinfo=background_window(getattr(options, "show", False)))
        with _lock:
            _running.add(client)
        if windows is not None:
            windows.place(client, slot)
        timed_out = threading.Event()

        def give_up():
            timed_out.set()
            client.kill()

        watchdog = threading.Timer(case.timeout + 30, give_up)
        watchdog.start()
        try:
            with open(os.path.join(run_folder, "client.log"), "w", encoding="utf-8", errors="replace") as log:
                for line in client.stdout:
                    log.write(line)
                    log.flush()
                    if "Unhandled exception" in line:
                        why = line.strip()
                    if not line.startswith("LIBERTY_TEST ") or " frames:" in line:
                        continue
                    last = line[len("LIBERTY_TEST "):].rstrip()
                    say(last)
                    flight = re.search(r"flight ([0-9.]+) game seconds in ([0-9.]+) real", last)
                    if flight and float(flight[2]) > 0:
                        speed = float(flight[1]) / float(flight[2])
                    if last.startswith(f"PASS {case.route}"):
                        passed = True
                    elif last.startswith(f"FAIL {case.route}: "):
                        why = last[len(f"FAIL {case.route}: "):]
            client.wait()
        finally:
            watchdog.cancel()
        if not passed and why is None:
            why = "the client did not finish in time" if timed_out.is_set() \
                else f"exit code {client.returncode:#x} after '{last}'"
    finally:
        if client is not None:
            if client.poll() is None:
                client.kill()
                client.wait()
            with _lock:
                _running.discard(client)
        if slot is not None:
            windows.release(slot)
        game_slots.give_back(held)

    dump = f"{run_folder}-crash-{client.pid}.dmp"
    if os.path.exists(dump):
        passed, why = False, f"crashed, dump {dump}: {why or last}"

    status = "passed" if passed else "unavailable" if why.startswith(UNAVAILABLE) else "failed"
    return status, "" if passed else why, time.time() - start, speed


def stop_clients():
    """Kills every client still running (the suite being interrupted)."""
    with _lock:
        running = list(_running)
    for client in running:
        client.kill()
