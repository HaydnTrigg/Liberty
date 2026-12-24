"""Places the windows of test clients in a grid on the primary monitor. Each running client holds a slot;
a slot is free again when its client is gone, so the next client appears where that one was. A new client's
window goes behind the windows of the clients started before it (but no further back)."""

import ctypes
import ctypes.wintypes as wintypes
import queue
import threading
import time

MINIMUM_SIZE = (200, 150)    # a client opens a tiny window before its game window; smaller ones are not placed
SETTLE_TIME = 5.0    # how long after its first placing a window is put back if it moves itself or comes forward
# SWP_NOSIZE | SWP_NOACTIVATE | SWP_ASYNCWINDOWPOS
MOVE_FLAGS = 0x0001 | 0x0010 | 0x4000
KEEP_DEPTH = 0x0004    # SWP_NOZORDER

user32 = ctypes.WinDLL("user32", use_last_error=True)
WINDOW_CALLBACK = ctypes.WINFUNCTYPE(wintypes.BOOL, wintypes.HWND, wintypes.LPARAM)
user32.SetWindowPos.argtypes = [wintypes.HWND, wintypes.HWND, ctypes.c_int, ctypes.c_int, ctypes.c_int,
                                ctypes.c_int, wintypes.UINT]


def work_area():
    """(left, top, width, height) of the primary monitor's work area."""
    area = wintypes.RECT()
    user32.SystemParametersInfoW(0x0030, 0, ctypes.byref(area), 0)    # SPI_GETWORKAREA
    return area.left, area.top, area.right - area.left, area.bottom - area.top


def grid(area, count, width, height):
    """count window positions spread evenly over a work area, edge to edge, overlapping as little as
    they can."""
    left, top, area_width, area_height = area

    def step(free, cells, size):
        return free / (cells - 1) / size if cells > 1 else 1.0

    def visible(columns):
        rows = -(-count // columns)
        return (min(1.0, step(area_width - width, columns, width), step(area_height - height, rows, height)),
                -columns * rows)

    columns = max(range(1, count + 1), key=visible)
    rows = -(-count // columns)

    def place(start, free, cells, index):
        return start + (round(free * index / (cells - 1)) if cells > 1 else free // 2)

    return [(place(left, max(0, area_width - width), columns, index % columns),
             place(top, max(0, area_height - height), rows, index // columns)) for index in range(count)]


def client_windows():
    """{process id: (window, rectangle, depth)} of each process's largest visible top-level window; a
    greater depth is further back."""
    found = {}
    depth = [0]

    def add(window, _):
        if user32.IsWindowVisible(window):
            depth[0] += 1    # the windows are listed from the front
            process = wintypes.DWORD()
            user32.GetWindowThreadProcessId(window, ctypes.byref(process))
            rectangle = wintypes.RECT()
            user32.GetWindowRect(window, ctypes.byref(rectangle))
            area = (rectangle.right - rectangle.left) * (rectangle.bottom - rectangle.top)
            if area > found.get(process.value, (0,))[0]:
                found[process.value] = (area, window, rectangle, depth[0])
        return True

    user32.EnumWindows(WINDOW_CALLBACK(add), 0)
    return {process: entry[1:] for process, entry in found.items()}


class WindowGrid:
    """A grid of `slots` places. Take a slot, start the client, call place(); release the slot when the
    client has exited."""

    def __init__(self, slots):
        ctypes.WinDLL("user32").SetProcessDPIAware()    # positions in real pixels
        self.area = work_area()
        self.slots = slots
        self.free = queue.Queue()
        for slot in range(slots):
            self.free.put(slot)
        self.clients = {}       # process id -> [process, slot, when first placed, start number]
        self.started = 0
        self.positions = None   # by slot, once a window's size is known
        self.lock = threading.Lock()
        threading.Thread(target=self.run, daemon=True).start()

    def take(self):
        return self.free.get()

    def release(self, slot):
        self.free.put(slot)

    def place(self, process, slot):
        with self.lock:
            self.started += 1
            self.clients[process.pid] = [process, slot, None, self.started]

    def run(self):
        while True:
            time.sleep(0.1)
            with self.lock:
                clients = dict(self.clients)
            if not clients:
                continue
            windows = client_windows()
            for process_id, client in clients.items():
                process, slot, placed, number = client
                if process.poll() is not None:
                    with self.lock:
                        self.clients.pop(process_id, None)
                    continue
                if process_id not in windows or (placed is not None and time.time() - placed > SETTLE_TIME):
                    continue
                window, rectangle, depth = windows[process_id]
                width, height = rectangle.right - rectangle.left, rectangle.bottom - rectangle.top
                if width < MINIMUM_SIZE[0] or height < MINIMUM_SIZE[1]:
                    continue
                if self.positions is None:
                    self.positions = grid(self.area, self.slots, width, height)
                left, top = self.positions[slot]
                # The rearmost window of the clients started before this one, when it is behind this one.
                older = [windows[other] for other, entry in clients.items() if entry[3] < number and other in windows]
                rearmost = max(older, key=lambda entry: entry[2], default=None)
                behind = rearmost[0] if rearmost is not None and rearmost[2] > depth else None
                if behind is not None or (rectangle.left, rectangle.top) != (left, top):
                    user32.SetWindowPos(window, behind, left, top, 0, 0,
                                        MOVE_FLAGS if behind is not None else MOVE_FLAGS | KEEP_DEPTH)
                if placed is None:
                    client[2] = time.time()
