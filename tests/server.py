"""The suite's dedicated server (run_tests.py --server): one LibertyServer for the run, holding the machine's one
server slot, with an account per case whose only character is the case's save, so that each client starts
from the same state as in single player."""

import os
import socket
import subprocess
import sys
import threading

import game_slots

ACCOUNTS = "accounts.tsv"    # in the runs folder: each case's account
START_TIME = 60.0
STOP_TIME = 30.0
NAME_KEY = "AKL!8167fGBA0712"    # PlayerFiles::NAME_KEY
CRC_MASK = 0x7FFFFFFF


def _reflect(value, count):
    bits = value
    for index in range(count):
        bit = 1 << (count - 1 - index)
        value = value | bit if bits & 1 else value & ~bit
        bits >>= 1
    return value


def _crc_table():
    table = []
    for index in range(256):
        value = _reflect(index, 8) << 23
        for _ in range(8):
            value = (value << 1 ^ 32773 if value & 0x40000000 else value << 1) & 0xFFFFFFFF
        table.append(_reflect(value, 31) & CRC_MASK)
    return table


_CRC_TABLE = _crc_table()


def name_checksum(data):
    """PlayerFiles::name_checksum."""
    crc = 0
    for byte in data:
        crc = crc >> 8 ^ _CRC_TABLE[(crc & 0xFF) ^ byte]
    return int.from_bytes((crc & CRC_MASK).to_bytes(4, "little"), "big")


def encode_name(name):
    """PlayerFiles::encode_name: an account's folder or a character's file name."""
    units = "".join(character.lower() if character.isascii() else character for character in name).encode("utf-16-le")
    return f"{len(units) // 2:02x}-{name_checksum(units):08x}"


def unique_name(prefix, number, taken):
    """prefix and the number, with a letter after it if needed for a file name no other name in taken has
    (encode_name's checksum is the same for names whose digits are swapped); its file name goes in taken."""
    for suffix in ("",) + tuple("abcdefghijklmnopqrstuvwxyz"):
        name = f"{prefix}{number:04d}{suffix}"
        if encode_name(name) not in taken:
            taken.add(encode_name(name))
            return name
    raise ValueError(f"no unique name for {prefix}{number:04d}")


def text_to_hex(text):
    """PlayerFiles::text_to_hex: each UTF-16 unit in four hex digits."""
    return text.encode("utf-16-be").hex()


def character_save(save, name):
    """A case's save as a multiplayer character: its [Player] section, named name."""
    lines = []
    for line in save.decode("latin-1").splitlines():
        if line.strip().startswith("[") and lines:
            break
        key = line.partition("=")[0].strip().lower()
        if key in ("name", "description"):
            line = f"{key} = {text_to_hex(name)}"
        lines.append(line)
    return ("\r\n".join(lines) + "\r\n").encode("latin-1")


def free_port():
    """A port free for both TCP and UDP on each of the machine's addresses (the server binds UDP on each)."""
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
    """Ctrl+Break to a server started in its own process group, through its own (hidden) console."""
    script = ("import ctypes, sys; k = ctypes.windll.kernel32; k.FreeConsole(); "
              "k.AttachConsole(int(sys.argv[1])) or sys.exit(1); k.SetConsoleCtrlHandler(None, True); "
              "sys.exit(0 if k.GenerateConsoleCtrlEvent(1, int(sys.argv[1])) else 1)")
    return subprocess.run([sys.executable, "-I", "-c", script, str(process.pid)],
                          creationflags=subprocess.CREATE_NO_WINDOW).returncode == 0


class Server:
    """The run's dedicated server; start() waits for the server slot, writes the accounts and starts it."""

    def __init__(self, exe_folder, folder, max_players, environment):
        self.exe_folder = exe_folder
        self.folder = folder
        self.max_players = max_players
        self.environment = environment
        self.accounts = {}
        self.process = None
        self.held = None
        self.stopped = threading.Event()
        self.port = 0
        self.name = ""

    def account(self, case):
        """(account, its character's file) of the case."""
        return self.accounts[case.name]

    def start(self, cases):
        self.held = game_slots.take(0, server=True)
        user_data = os.path.join(self.folder, "ServerData")
        accounts = os.path.join(user_data, "Accts", "MultiPlayer")
        os.makedirs(accounts)
        mask = name_checksum(NAME_KEY.encode("utf-16-le")) & 0xFFFF
        names = set()
        for index, case in enumerate(cases):
            account, character = (unique_name(prefix, index, names) for prefix in ("libertysuite", "Suite"))
            folder = os.path.join(accounts, encode_name(account))
            os.makedirs(folder)
            with open(os.path.join(folder, "name"), "wb") as file:
                file.write(b"".join((ord(character) ^ mask).to_bytes(2, "little") for character in account))
            file_name = encode_name(character) + ".fl"
            with open(os.path.join(folder, file_name), "wb") as file:
                file.write(character_save(case.save(), character))
            self.accounts[case.name] = (account, file_name)
        with open(os.path.join(self.folder, ACCOUNTS), "w", encoding="utf-8") as file:
            file.writelines(f"{account}\t{name}\n" for name, (account, _) in self.accounts.items())

        self.port = free_port()
        self.name = f"LibertySuite {self.port}"
        with open(os.path.join(accounts, "LibertyServer.ini"), "w", encoding="utf-8", newline="\r\n") as config:
            config.write(f"[Server]\nname = {self.name}\ndescription = Liberty test routes\npassword = \n"
                         f"new_players = true\ninternet = false\nmax_players = {self.max_players}\npvp = true\n"
                         "multiple_characters = true\n")
        log = open(os.path.join(self.folder, "server.log"), "w", encoding="utf-8", errors="replace")
        self.process = subprocess.Popen([os.path.join(self.exe_folder, "LibertyServer.exe"), f"-p{self.port}"],
                                        cwd=self.exe_folder, env=dict(self.environment, LIBERTY_USER_DATA=user_data),
                                        stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, encoding="utf-8",
                                        errors="replace",
                                        creationflags=subprocess.CREATE_NO_WINDOW | subprocess.CREATE_NEW_PROCESS_GROUP)
        ready = threading.Event()

        def read():
            for line in self.process.stdout:
                log.write(line)
                log.flush()
                if "ready for log in" in line:
                    ready.set()
                if "Server stopped." in line:
                    self.stopped.set()
            log.close()

        threading.Thread(target=read, daemon=True).start()
        if not ready.wait(START_TIME) or self.process.poll() is not None:
            self.stop()
            sys.exit(f"the server did not start (log in {self.folder})")

    def client_environment(self, case):
        account, file_name = self.account(case)
        return {"LIBERTY_TEST_PORT": str(self.port), "LIBERTY_TEST_SERVER": self.name,
                "LIBERTY_TEST_ACCOUNT": account, "LIBERTY_TEST_SAVE": file_name}

    def running(self):
        return self.process is not None and self.process.poll() is None

    def stop(self):
        """Stops the server, by Ctrl+Break if it still runs, and gives the server slot back; whether it stopped
        on its own."""
        stopped = False
        if self.running():
            stopped = send_ctrl_break(self.process) and self.stopped.wait(STOP_TIME)
            if self.process.poll() is None:
                self.process.kill()
                self.process.wait()
        if self.held is not None:
            game_slots.give_back(self.held)
            self.held = None
        return stopped
