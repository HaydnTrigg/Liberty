import argparse
import functools
import gzip
import http.server
import json
import mimetypes
import pathlib
import platform
import re
import shutil
import ssl
import subprocess
import tarfile
import urllib.parse
import urllib.request

ROOT = pathlib.Path(__file__).resolve().parents[2]
WWW = ROOT / "Rust" / "liberty-web" / "www"
EXE_FILES = [ROOT / "Rust" / "liberty-host" / name for name in ("Liberty.ini", "dacom.ini", "newplayer.fl")]
ICON_FILE = ROOT / "Rust" / "liberty-host" / "liberty.ico"
PAGE_FILES = ["index.html", "page.css", "page.js", "audio.js", "worker.js", "audio-worklet.js", "wireframe.bin"]
BUILDS = {"release": ("pkg", ["--profile", "web"], True), "debug": ("pkg-debug", ["--dev"], False)}
BINARYEN_VERSION = "version_134.a"
BINARYEN_PLATFORMS = {"x86_64-windows", "arm64-windows", "x86_64-linux", "aarch64-linux", "x86_64-macos", "arm64-macos"}
WASM_OPT_ARGUMENTS = ["-O3", "--enable-simd"]
PROGRAM_FILES = ["liberty_web.js", "liberty_web_bg.wasm"]
PROBE_FILES = ["probe.html"]
COMPRESSED = {".html", ".css", ".js", ".json", ".wasm", ".ini", ".fl", ".txt"}
TYPES = {".js": "text/javascript", ".wasm": "application/wasm", ".html": "text/html; charset=utf-8", ".css": "text/css"}


def list_server_lines(address):
    parts = urllib.parse.urlsplit(address)
    if parts.scheme not in ("http", "https") or not parts.hostname:
        raise SystemExit(f"--list-server: {address!r} is not http://host[:port] or https://host[:port]")
    port = parts.port or {"https": 443, "http": 80}[parts.scheme]
    return f"hostname = {parts.scheme}://{parts.hostname}", f"port = {port}"


def set_list_server(ini, address):
    hostname, port = list_server_lines(address)
    text = ini.read_text(encoding="utf-8")
    section = re.search(r"(?ms)^\[ListServer\][^\n]*\n(.*?)(?=^\[|\Z)", text)
    if not section:
        raise SystemExit(f"{ini} has no [ListServer] section")
    body = re.sub(r"(?m)^hostname\s*=.*$", hostname, section.group(1))
    body = re.sub(r"(?m)^port\s*=.*$", port, body)
    ini.write_text(text[:section.start(1)] + body + text[section.end(1):], encoding="utf-8", newline="")


def binaryen_platform():
    system = {"Windows": "windows", "Linux": "linux", "Darwin": "macos"}.get(platform.system())
    machine = platform.machine().lower()
    if machine in ("x86_64", "amd64"):
        machine = "x86_64"
    elif machine in ("arm64", "aarch64"):
        machine = "aarch64" if system == "linux" else "arm64"
    name = f"{machine}-{system}"
    if name not in BINARYEN_PLATFORMS:
        raise SystemExit(f"no binaryen {BINARYEN_VERSION} build for {platform.system()} {platform.machine()}")
    return name


def wasm_opt():
    folder = ROOT / "target" / "binaryen" / BINARYEN_VERSION
    program = folder / f"binaryen-{BINARYEN_VERSION}" / "bin" / ("wasm-opt.exe" if platform.system() == "Windows" else "wasm-opt")
    if not program.is_file():
        name = binaryen_platform()
        url = f"https://github.com/WebAssembly/binaryen/releases/download/{BINARYEN_VERSION}/binaryen-{BINARYEN_VERSION}-{name}.tar.gz"
        with urllib.request.urlopen(url) as response, tarfile.open(fileobj=response, mode="r|gz") as tar:
            tar.extractall(folder, filter="data")
    return program


def build(options):
    features = ["--features", "testing"] if options.testing else []
    output = pathlib.Path(options.folder).resolve()
    for folder, profile, optimize in (BUILDS[name] for name in options.builds):
        subprocess.run(["wasm-pack", "build", str(WWW.parent), "--target", "web", "--out-dir", f"www/{folder}", "--no-typescript", *profile, *features], check=True, cwd=ROOT)
        if optimize:
            program = WWW / folder / "liberty_web_bg.wasm"
            subprocess.run([wasm_opt(), *WASM_OPT_ARGUMENTS, program, "-o", program], check=True)
        (output / folder).mkdir(parents=True, exist_ok=True)
        for name in PROGRAM_FILES:
            shutil.copyfile(WWW / folder / name, output / folder / name)
    (output / "exe").mkdir(parents=True, exist_ok=True)
    for name in PAGE_FILES + (PROBE_FILES if options.testing else []):
        shutil.copyfile(WWW / name, output / name)
    shutil.copyfile(ICON_FILE, output / ICON_FILE.name)
    for path in EXE_FILES:
        shutil.copyfile(path, output / "exe" / path.name)
    if options.list_server:
        set_list_server(output / "exe" / "Liberty.ini", options.list_server)
    configuration = {"data": options.data_url} if options.data_url else {}
    (output / "config.json").write_text(json.dumps(configuration) + "\n", encoding="utf-8", newline="\n")
    print(f"The page is in {output}")


class Handler(http.server.BaseHTTPRequestHandler):
    protocol_version = "HTTP/1.1"
    disable_nagle_algorithm = True

    def __init__(self, folder, *arguments):
        self.folder = folder
        super().__init__(*arguments)

    def do_GET(self):
        name = urllib.parse.unquote(urllib.parse.urlsplit(self.path).path).lstrip("/") or "index.html"
        path = (self.folder / name).resolve()
        if not path.is_relative_to(self.folder) or not path.is_file():
            return self.answer(404, b"", "text/plain")
        kind = TYPES.get(path.suffix.lower()) or mimetypes.guess_type(path.name)[0] or "application/octet-stream"
        self.answer(200, path.read_bytes(), kind, path.suffix.lower() in COMPRESSED)

    do_HEAD = do_GET

    def answer(self, status, content, kind, compress=False):
        compress = compress and "gzip" in self.headers.get("Accept-Encoding", "")
        if compress:
            content = gzip.compress(content, 6)
        self.send_response(status)
        self.send_header("Content-Type", kind)
        self.send_header("Content-Length", str(len(content)))
        self.send_header("Cache-Control", "no-cache")
        self.send_header("Access-Control-Allow-Origin", "*")
        if compress:
            self.send_header("Content-Encoding", "gzip")
        self.end_headers()
        if self.command != "HEAD":
            self.wfile.write(content)

    def log_message(self, *arguments):
        pass


def serve(options):
    folder = pathlib.Path(options.folder).resolve()
    server = http.server.ThreadingHTTPServer((options.address, options.port), functools.partial(Handler, folder))
    if options.certificate:
        context = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
        context.load_cert_chain(options.certificate, options.key)
        server.socket = context.wrap_socket(server.socket, server_side=True)
    print(f"{'https' if options.certificate else 'http'}://{options.address}:{options.port}/", flush=True)
    server.serve_forever()


def main():
    parser = argparse.ArgumentParser(description="Build the browser client and serve it for testing.")
    commands = parser.add_subparsers(required=True)
    command = commands.add_parser("build", help="build the page into a folder a web server can publish")
    command.add_argument("folder")
    command.add_argument("--data-url", help="address of the folder with the game data archive's manifest.json")
    command.add_argument("--list-server", help="list server the page asks for servers, as http://host[:port] or https://host[:port]")
    command.add_argument("--builds", nargs="*", choices=BUILDS, default=list(BUILDS), help="page programs to build; with none, only the page itself")
    command.add_argument("--testing", action="store_true")
    command.set_defaults(run=build)
    command = commands.add_parser("serve", help="serve a built page, or a packed archive, on this computer")
    command.add_argument("folder")
    command.add_argument("--address", default="localhost")
    command.add_argument("--port", type=int, default=8080)
    command.add_argument("--certificate")
    command.add_argument("--key")
    command.set_defaults(run=serve)
    options = parser.parse_args()
    options.run(options)


if __name__ == "__main__":
    main()
