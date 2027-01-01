#!/usr/bin/env python3
"""Extract Freelancer game data from a CD-ROM into a DATA/ folder.

The CABs (Cab1.CAB and Cab2.CAB) are extracted with the first available
of 7z, 7zz, 7za, cabextract, bsdtar (or, on Windows, tar then expand),
the fonts that only ship on the CD-ROM root (Fonts/*.TTF) are copied
into DATA/Fonts/. Lookups into the CD-ROM and the extracted CABs are
case-insensitive, like the game's file system, so cab1.cab, FONTS/,
DATA/ and Animations/ are all accepted on case-sensitive file systems.
and the text resource DLLs from Cab1 are converted into DATA/Text/, so
the game uses the CD-ROM's language instead of the English tables
compiled into the executable.

Usage: extract_data.py [--no-text] [CDROM_DIR] [LIBERTY_DATA]
       CDROM_DIR (required) is the mounted CD-ROM contents; pass it as the
       first argument or set the CDROM_DIR environment variable.
       LIBERTY_DATA defaults to <repo>/DATA and can also be set via the
       LIBERTY_DATA environment variable.
Requires: Python 3 and one CAB extractor on PATH (7-Zip's 7z/7zz/7za,
cabextract, or libarchive's bsdtar). On Windows the built-in tar and
expand are tried as well. Pure standard library otherwise;
no pefile needed.

The text extraction part: the DLLs are PE resources: RT_STRING (type 6)
blocks of 16 length-prefixed UTF-16 strings, and RT_RCDATA (type 23)
infocards, one per resource id. The repo text folder
(Rust/liberty-text/text) provides fallback entries: Liberty-added strings
such as "S 2467 2X MSAA" exist in the repo tables but not in the CD-ROM
DLLs, so any repo entry whose (kind, id) the DLL does not provide is
copied verbatim into the output. DLL entries always win, except for
OVERRIDES: S 1271 (IDS_VERSION_FORMAT) used to be "VER. %d.%d" with
callers passing the major and minor version, but they now pass only
the release number and the repo table says "VER. %d", so a DLL copy
would make ResourceFormat panic on the second %d. Each DLL must
contain exactly one text language (RT_STRING / RT_RCDATA resources);
a DLL with several text languages is an error, so mixed-language output
is never written silently.
"""

import locale
import os
import shutil
import struct
import subprocess
import sys
import tempfile
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parents[1]

CABS = ("Cab1.CAB", "Cab2.CAB")

# (output file, canonical DLL name shown in the file header)
TABLES = [
    ("Resources.txt", "Resources.dll"),
    ("InfoCards.txt", "InfoCards.dll"),
    ("MiscText.txt", "MiscText.dll"),
    ("MiscTextInfo2.txt", "MiscTextInfo2.dll"),
    ("NameResources.txt", "NameResources.dll"),
    ("EquipResources.txt", "EquipResources.dll"),
    ("OfferBribeResources.txt", "OfferBribeResources.dll"),
]

RT_STRING = 6
RT_RCDATA = 23
TEXT_TYPES = (RT_STRING, RT_RCDATA)

# (output file, kind, id) whose DLL entry is replaced by the repo
# table entry, because the code no longer uses the DLL's wording.
# S 1271 is "VER. %d" in the repo tables but "VER. %d.%d" in the
# CD-ROM DLLs; type_select.rs and page_server_select.rs pass a
# single argument (the release number), so the DLL's second %d
# would read a missing argument.
OVERRIDES = {("Resources.txt", "S", 1271)}


def fail(message):
    print(f"error: {message}", file=sys.stderr)
    return 1


def _child_matching(directory, name):
    """The entry in *directory* named *name* case-insensitively, or None."""
    try:
        entries = list(directory.iterdir())
    except OSError:
        return None
    wanted = name.casefold()
    for entry in entries:
        if entry.name.casefold() == wanted:
            return entry
    return None


def resolve_case_insensitive(root, *parts):
    """*root* joined with *parts*, matching each component case-insensitively.

    The game resolves DATA paths case-insensitively (see liberty-files'
    native file system), and CD-ROM/CAB entries do not always use the
    canonical casing, so on a case-sensitive file system the exact
    spelling cannot be relied on. *root* itself is used as given; it
    is a caller-supplied base (the CD-ROM or staging directory), not a
    game-data path. Returns None when any component has no
    case-insensitive match.
    """
    current = Path(root)
    for part in parts:
        match = _child_matching(current, part)
        if match is None:
            return None
        current = match
    return current


def _remove_case_insensitive_child(parent, name):
    """Remove the entry in *parent* named *name* case-insensitively, if any."""
    match = _child_matching(parent, name)
    if match is None:
        return
    if match.is_dir() and not match.is_symlink():
        shutil.rmtree(match, ignore_errors=True)
    else:
        match.unlink(missing_ok=True)


def language_label(lcid):
    """Label for an LCID, e.g. '1036 (fr_FR)'."""
    code = locale.windows_locale.get(lcid)
    return f"{lcid} ({code})" if code else f"{lcid} (unknown language)"


def rva_to_offset(sections, rva):
    for virtual_address, virtual_size, raw_pointer, raw_size in sections:
        span = max(virtual_size, raw_size)
        if virtual_address <= rva < virtual_address + span:
            return raw_pointer + (rva - virtual_address)
    raise ValueError(f"RVA {rva:#x} is not in any section")


def read_resources(data):
    """Return {(type_id, name_id, language): data bytes} for all leaves."""
    pe_offset = struct.unpack_from("<I", data, 0x3C)[0]
    if data[pe_offset : pe_offset + 4] != b"PE\x00\x00":
        raise ValueError("not a PE file")
    coff = pe_offset + 4
    number_of_sections = struct.unpack_from("<H", data, coff + 2)[0]
    size_of_optional_header = struct.unpack_from("<H", data, coff + 16)[0]
    optional = coff + 20
    magic = struct.unpack_from("<H", data, optional)[0]
    directory_offset = optional + (112 if magic == 0x20B else 96)
    resource_rva, _resource_size = struct.unpack_from(
        "<II", data, directory_offset + 2 * 8
    )
    if resource_rva == 0:
        raise ValueError("no resource section")

    sections = []
    section_table = optional + size_of_optional_header
    for index in range(number_of_sections):
        base = section_table + index * 40
        virtual_size, virtual_address, raw_size, raw_pointer = struct.unpack_from(
            "<IIII", data, base + 8
        )
        sections.append((virtual_address, virtual_size, raw_pointer, raw_size))

    resource_base = rva_to_offset(sections, resource_rva)
    resources = {}
    path = []

    def walk_with_path(offset, depth):
        named, ids = struct.unpack_from("<HH", data, offset + 12)
        for index in range(named + ids):
            entry = offset + 16 + index * 8
            name, target = struct.unpack_from("<II", data, entry)
            if target & 0x80000000:
                path.append(name)
                walk_with_path(resource_base + (target & 0x7FFFFFFF), depth + 1)
                path.pop()
            elif depth == 2:
                data_rva, size = struct.unpack_from("<II", data, resource_base + target)
                start = rva_to_offset(sections, data_rva)
                resources[(path[0], path[1], name)] = data[start : start + size]

    walk_with_path(resource_base, 0)
    return resources


def parse_string_block(data, block_id):
    """RT_STRING block: length-prefixed UTF-16 strings, 16 per block."""
    units = struct.unpack(f"<{len(data) // 2}H", data)
    entries = []
    index = 0
    while index < len(units):
        length = units[index]
        index += 1
        entries.append(
            (
                (block_id - 1) * 16 + len(entries),
                "".join(chr(unit) for unit in units[index : index + length]),
            )
        )
        index += length
    if index != len(units):
        raise ValueError(f"RT_STRING block {block_id} has trailing data")
    return entries


def parse_infocard(data, resource_id):
    text = data.decode("utf-16le").removeprefix("\ufeff")
    # Infocards are single-line RDL: the DLL text only uses \r\n as
    # framing, which the English tables drop, ending with "\n\n".
    text = text.replace("\r", "").replace("\n", "")
    return (resource_id, text + "\n\n") if text else None


def escape(text):
    out = []
    for char in text:
        if char == "\\":
            out.append("\\\\")
        elif char == "\n":
            out.append("\\n")
        elif char == "\r":
            out.append("\\r")
        elif char == "\t":
            out.append("\\t")
        elif char == "\0":
            out.append("\\0")
        elif ord(char) < 0x20 or ord(char) == 0x7F:
            out.append(f"\\u{ord(char):04X}")
        else:
            out.append(char)
    return "".join(out)


def select_language(resources):
    """The single text language in *resources*.

    Raises ValueError when there is no text resource or when text
    resources use more than one language.
    """
    languages = sorted(
        {
            language
            for (type_id, _name_id, language) in resources
            if type_id in TEXT_TYPES
        }
    )
    if not languages:
        raise ValueError("no text resources")
    if len(languages) > 1:
        listed = ", ".join(language_label(lcid) for lcid in languages)
        raise ValueError(
            f"multiple text languages present ({listed}); "
            "extracting only one of them would be a guess"
        )
    return languages[0]


def extract_dll(path):
    with open(path, "rb") as file:
        resources = read_resources(file.read())
    language = select_language(resources)
    strings, infocards = [], []
    for (type_id, name_id, resource_language), data in resources.items():
        if resource_language != language:
            continue
        if type_id == RT_STRING:
            strings.extend(
                entry for entry in parse_string_block(data, name_id) if entry[1]
            )
        elif type_id == RT_RCDATA:
            entry = parse_infocard(data, name_id)
            if entry:
                infocards.append(entry)
    strings.sort()
    infocards.sort()
    return strings, infocards, language


def parse_table_file(path):
    """{(kind, id): raw escaped text} from a repo Text/*.txt file."""
    entries = {}
    with open(path, encoding="utf-8") as file:
        for line in file:
            parts = line.rstrip("\r\n").split(" ", 2)
            if len(parts) != 3 or parts[0] not in ("S", "H") or not parts[1].isdigit():
                continue
            ident = int(parts[1])
            if ident > 0xFFFF:  # TextModule::read uses u16 ids
                continue
            entries[(parts[0], ident)] = parts[2]
    return entries


def merge_fallback(strings, infocards, fallback_path, dll_name):
    """Repo entries whose (kind, id) the DLL does not provide.

    Returns (extra_strings, extra_infocards) as (id, already-escaped
    text); DLL entries always win over the repo copy.
    """
    try:
        entries = parse_table_file(fallback_path)
    except FileNotFoundError:
        print(
            f"warning: {fallback_path} not found; "
            f"no fallback entries for {dll_name}",
            file=sys.stderr,
        )
        return [], []
    string_ids = {ident for ident, _ in strings}
    infocard_ids = {ident for ident, _ in infocards}
    extra_strings = [
        (ident, text)
        for (kind, ident), text in entries.items()
        if kind == "S" and ident not in string_ids
    ]
    extra_infocards = [
        (ident, text)
        for (kind, ident), text in entries.items()
        if kind == "H" and ident not in infocard_ids
    ]
    for ident, _text in extra_strings:
        print(
            f"fallback: {dll_name} does not contain S {ident}; "
            f"taking it from {fallback_path}",
            file=sys.stderr,
        )
    for ident, _text in extra_infocards:
        print(
            f"fallback: {dll_name} does not contain H {ident}; "
            f"taking it from {fallback_path}",
            file=sys.stderr,
        )
    return extra_strings, extra_infocards


def apply_overrides(strings, fallback_path, dll_name, output_name):
    """Replace OVERRIDES entries in *strings* with the repo table text.

    Returns the (possibly replaced) strings list, still sorted by id;
    ids the DLL does not provide are left for merge_fallback. The
    repo entry is already escaped, like merge_fallback's results.
    """
    try:
        entries = parse_table_file(fallback_path)
    except FileNotFoundError:
        print(
            f"warning: {fallback_path} not found; " f"no overrides for {dll_name}",
            file=sys.stderr,
        )
        return strings
    for kind, ident in [
        (kind, ident) for (name, kind, ident) in OVERRIDES if name == output_name
    ]:
        if kind != "S" or not any(entry_id == ident for entry_id, _ in strings):
            continue
        if (kind, ident) not in entries:
            print(
                f"warning: {fallback_path} does not contain {kind} {ident}; "
                f"keeping the {dll_name} entry",
                file=sys.stderr,
            )
            continue
        strings = [
            (entry_id, entries[(kind, ident)] if entry_id == ident else text)
            for entry_id, text in strings
        ]
        print(
            f"override: {dll_name} {kind} {ident} replaced by the "
            f"{fallback_path} entry",
            file=sys.stderr,
        )
    return strings


def extract_text(exe_dir, output_dir, repo_text_dir):
    """Extract the text DLLs in exe_dir into output_dir/*.txt."""
    if not exe_dir.is_dir():
        return fail(f"{exe_dir} not found")
    by_lower_name = {
        path.name.lower(): path for path in exe_dir.iterdir() if path.is_file()
    }
    extracted = []
    for output_name, dll_name in TABLES:
        path = by_lower_name.get(dll_name.lower())
        if path is None:
            return fail(f"{dll_name} not found in {exe_dir}")
        try:
            strings, infocards, language = extract_dll(path)
        except (OSError, ValueError) as error:
            return fail(f"{dll_name}: {error}")
        if not strings and not infocards:
            return fail(f"no text entries in {dll_name}")
        extra_strings, extra_infocards = merge_fallback(
            strings, infocards, repo_text_dir / output_name, dll_name
        )
        # After escaping: override entries are already escaped repo text.
        escaped_strings = [(ident, escape(text)) for ident, text in strings]
        escaped_strings = apply_overrides(
            escaped_strings, repo_text_dir / output_name, dll_name, output_name
        )
        out_strings = sorted(escaped_strings + extra_strings)
        out_infocards = sorted(
            [(ident, escape(text)) for ident, text in infocards] + extra_infocards
        )
        extracted.append(
            (
                output_name,
                dll_name,
                out_strings,
                out_infocards,
                language,
                len(extra_strings),
                len(extra_infocards),
            )
        )

    output_dir.mkdir(parents=True, exist_ok=True)
    for (
        output_name,
        dll_name,
        strings,
        infocards,
        language,
        extra_string_count,
        extra_infocard_count,
    ) in extracted:
        stem = dll_name[:-4]
        lines = [
            f"# {stem}: the text of {dll_name}. S <id> <text>: a string table entry; H <id> <text>: an infocard",
            "# (its byte order mark not written). Escapes: \\\\ \\n \\r \\t \\0 \\uXXXX.",
        ]
        lines += [f"S {ident} {text}" for ident, text in strings]
        lines += [f"H {ident} {text}" for ident, text in infocards]
        with open(
            output_dir / output_name, "w", encoding="utf-8", newline="\n"
        ) as file:
            file.write("\n".join(lines) + "\n")
        message = (
            f"{output_name}: language {language_label(language)} - "
            f"{len(strings)} strings, {len(infocards)} infocards"
        )
        if extra_string_count or extra_infocard_count:
            message += (
                f" ({extra_string_count} strings, "
                f"{extra_infocard_count} infocards "
                "from the repo table)"
            )
        print(message)
    return 0


def find_fonts(cdrom_dir):
    fonts_dir = resolve_case_insensitive(cdrom_dir, "Fonts")
    if fonts_dir is None or not fonts_dir.is_dir():
        return []
    return sorted(
        path
        for path in fonts_dir.iterdir()
        if path.is_file() and path.suffix.lower() == ".ttf"
    )


class CabExtractor:
    """A CAB extractor: a resolved executable plus how to invoke it."""

    def __init__(self, name, program):
        self.name = name
        self.program = program

    def decompress(self, cab_path, output_dir):
        raise NotImplementedError

    def _run_shell(self, command):
        subprocess.run(
            command, check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL
        )


class SevenZipExtractor(CabExtractor):
    def decompress(self, cab_path, output_dir):
        self._run_shell([self.program, "x", "-y", f"-o{output_dir}", str(cab_path)])


class CabextractExtractor(CabExtractor):
    def decompress(self, cab_path, output_dir):
        self._run_shell([self.program, "-q", "-d", str(output_dir), str(cab_path)])


class LibarchiveExtractor(CabExtractor):
    """bsdtar, or tar on Windows (where tar is bsdtar)."""

    def decompress(self, cab_path, output_dir):
        self._run_shell([self.program, "-xf", str(cab_path), "-C", str(output_dir)])


class ExpandExtractor(CabExtractor):
    def decompress(self, cab_path, output_dir):
        dest = output_dir / Path(cab_path).stem
        # expand needs its destination directory to exist.
        dest.mkdir(parents=True, exist_ok=True)
        # -F:* selects every entry, preserving stored directories.
        self._run_shell([self.program, str(cab_path), "-F:*", str(dest)])


def _expand_exe_path():
    """Path to expand.exe, even if System32 is not on PATH."""
    if path := shutil.which("expand"):
        return path
    candidate = (
        Path(os.environ.get("SystemRoot", r"C:\Windows")) / "System32" / "expand.exe"
    )
    return str(candidate) if candidate.is_file() else None


def available_cab_extractors():
    """CabExtractor instances for tools present, best first."""
    extractors = []
    for program in ("7z", "7zz", "7za"):
        if path := shutil.which(program):
            extractors.append(SevenZipExtractor(program, path))
    if path := shutil.which("cabextract"):
        extractors.append(CabextractExtractor("cabextract", path))
    for program in ("bsdtar", "tar"):
        # tar is only libarchive (CAB-capable) on Windows; GNU tar
        # cannot read CABs.
        if program == "tar" and sys.platform != "win32":
            continue
        if path := shutil.which(program):
            extractors.append(LibarchiveExtractor(program, path))
    if sys.platform == "win32":
        # expand.exe is in %SystemRoot%\System32, on the default PATH,
        # and version 6+ (Windows 7+) handles LZX and preserves paths.
        if path := _expand_exe_path():
            extractors.append(ExpandExtractor("expand", path))
    return extractors


def extract_cabs(staging, cdrom_dir):
    extractors = available_cab_extractors()
    if not extractors:
        return fail(
            "no CAB extractor found; install 7-Zip, cabextract, "
            "or libarchive-tools (bsdtar) (Windows ships tar "
            "and expand built in)"
        )
    for cab in CABS:
        cab_path = resolve_case_insensitive(cdrom_dir, cab)
        if cab_path is None:
            return fail(f"{cdrom_dir / cab} not found")
        stem = Path(cab).stem
        extracted = False
        for extractor in extractors:
            _remove_case_insensitive_child(staging, stem)
            try:
                extractor.decompress(cab_path, staging)
            except (subprocess.CalledProcessError, OSError):
                print(
                    f"warning: {extractor.name} failed extracting {cab}",
                    file=sys.stderr,
                )
                continue
            data_dir = resolve_case_insensitive(staging, stem, "data")
            if data_dir is not None and data_dir.is_dir():
                extracted = True
                break
            print(
                f"warning: {extractor.name} did not extract " f"{stem}/data from {cab}",
                file=sys.stderr,
            )
        if not extracted:
            tried = ", ".join(extractor.name for extractor in extractors)
            return fail(
                f"all CAB extractors failed extracting {cab} " f"(tried: {tried})"
            )
    return 0


def copy_data(staging, liberty_data, fonts):
    try:
        liberty_data.mkdir(parents=True, exist_ok=True)
        for cab in ("Cab1", "Cab2"):
            data_dir = resolve_case_insensitive(staging, cab, "data")
            if data_dir is None:
                raise FileNotFoundError(f"{staging / cab / 'data'} not found")
            shutil.copytree(data_dir, liberty_data, dirs_exist_ok=True)
        fonts_dir = liberty_data / "Fonts"
        fonts_dir.mkdir(parents=True, exist_ok=True)
        for font in fonts:
            shutil.copy2(font, fonts_dir / font.name)
    except OSError as error:
        return fail(str(error))
    return 0


def usage():
    print(
        "usage: extract_data.py [--no-text] [CDROM_DIR] [LIBERTY_DATA]", file=sys.stderr
    )
    print(
        "  CDROM_DIR: directory containing Cab1.CAB, Cab2.CAB and Fonts/",
        file=sys.stderr,
    )
    return 1


def main():
    args = sys.argv[1:]
    want_text = True
    if args and args[0] == "--no-text":
        want_text = False
        args = args[1:]
    if len(args) > 2:
        return usage()

    cdrom_dir_name = os.environ.get("CDROM_DIR") or (args[0] if args else "")
    if not cdrom_dir_name:
        return usage()
    cdrom_dir = Path(cdrom_dir_name)
    liberty_data = Path(
        os.environ.get("LIBERTY_DATA")
        or (args[1] if len(args) > 1 else REPO_ROOT / "DATA")
    )

    for cab in CABS:
        resolved = resolve_case_insensitive(cdrom_dir, cab)
        if resolved is None or not resolved.is_file():
            return fail(f"{cdrom_dir / cab} not found")
    fonts = find_fonts(cdrom_dir)
    if not fonts:
        return fail(f"no Fonts/*.TTF in {cdrom_dir}")

    with tempfile.TemporaryDirectory() as staging_name:
        staging = Path(staging_name)
        result = extract_cabs(staging, cdrom_dir)
        if result:
            return result
        result = copy_data(staging, liberty_data, fonts)
        if result:
            return result
        if want_text:
            exe_dir = resolve_case_insensitive(staging, "Cab1", "exe")
            if exe_dir is None:
                return fail(f"{staging / 'Cab1' / 'exe'} not found")
            result = extract_text(
                exe_dir,
                liberty_data / "Text",
                REPO_ROOT / "Rust" / "liberty-text" / "text",
            )
            if result:
                return result
            for output_name, _dll_name in TABLES:
                table = liberty_data / "Text" / output_name
                if not table.is_file() or table.stat().st_size == 0:
                    return fail(f"{table} missing or empty after extraction")

    sentinel = resolve_case_insensitive(
        liberty_data, "Characters", "Animations", "FacialMale.anm"
    )
    if sentinel is None or not sentinel.is_file():
        return fail(
            f"{liberty_data / 'Characters' / 'Animations' / 'FacialMale.anm'} "
            "missing after extraction"
        )
    print(f"Extracted game data to {liberty_data}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
