"""The machine-wide pool of game clients shared by every test script, repository, worktree and agent: a client
holds one of LIBERTY_GAME_CLIENTS (32) slots, each a lock on a file in %LOCALAPPDATA%\\LibertyGameClients that
Windows gives back if the holder dies. A run that needs several clients takes them together, so two runs
never wait on each other's half. A run with a server takes the one server slot instead, so only one
multiplayer run is ever going and its clients don't count against the pool."""

import msvcrt
import os
import time

LIMIT = max(1, int(os.environ.get("LIBERTY_GAME_CLIENTS", "32")))
FOLDER = os.path.join(os.environ.get("LOCALAPPDATA") or os.path.expanduser("~"), "LibertyGameClients")


def _lock(name):
    file = open(os.path.join(FOLDER, name), "a+b")
    try:
        file.seek(0)
        msvcrt.locking(file.fileno(), msvcrt.LK_NBLCK, 1)
        return file
    except OSError:
        file.close()
        return None


def _unlock(file):
    file.seek(0)
    msvcrt.locking(file.fileno(), msvcrt.LK_UNLCK, 1)
    file.close()


def _wait(name):
    while (file := _lock(name)) is None:
        time.sleep(0.5)
    return file


def take(count=1, server=False):
    """Waits until count slots (at most the pool), and the server slot if asked, are free and returns them for
    give_back."""
    os.makedirs(FOLDER, exist_ok=True)
    count = min(count, LIMIT)
    held = [_wait("server")] if server else []
    wanted = len(held) + count
    allocator = _wait("allocate")
    try:
        while len(held) < wanted:
            for index in range(LIMIT):
                if len(held) < wanted and (slot := _lock(f"slot{index}")) is not None:
                    held.append(slot)
            if len(held) < wanted:
                time.sleep(0.5)
    finally:
        _unlock(allocator)
    return held


def give_back(held):
    for slot in held:
        _unlock(slot)
