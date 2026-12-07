#!/usr/bin/env python3
"""Release gate: every native library in a release asset is 16 KB aligned (#866).

**Why this exists.** Google Play requires apps that target Android 15 or newer
to support devices with 16 KB memory pages, and rejects an upload carrying a
native library (`.so`) that is not laid out for them. Unity 6 builds its own
libraries with 16 KB alignment, but nothing checked it, so a plugin added later
could quietly break a Play upload.

**The invariant this enforces.** *No release ships a native library that is not
16 KB aligned.* For every `lib/<abi>/*.so` in an APK (`<module>/lib/<abi>/*.so`
in an app bundle) the gate checks:

* **ELF:** every `PT_LOAD` segment's `p_align` is at least 16384. The ELF64
  program headers are read directly, so the gate does not depend on which
  `readelf` the runner has.
* **Zip (APKs only):** a library stored uncompressed must start its data at a
  16384-byte file offset — the condition `zipalign -c -P 16` checks. A
  compressed library is extracted at install time and has no such requirement;
  neither does a bundle, from which Play builds the split APKs itself.

It prints one line per library so a failing release is diagnosable from the
log alone, and fails closed on anything it cannot read — including an asset
with no native libraries at all, which means the build went wrong, not that it
passed.
"""

import argparse
import os
import re
import struct
import sys
import zipfile
from collections import namedtuple

# 16 KB: the page size Play requires native libraries to support.
REQUIRED_ALIGNMENT = 0x4000

ERROR_TITLE = "::error title=Release 16 KB alignment check::"

APK_LIBRARY = re.compile(r"^lib/[^/]+/[^/]+\.so$")
BUNDLE_LIBRARY = re.compile(r"^[^/]+/lib/[^/]+/[^/]+\.so$")

COMPRESSED = "compressed"
NOT_APPLICABLE = "n/a"

# ELF64 layout (System V gABI).
ELF_MAGIC = b"\x7fELF"
EI_CLASS = 4
EI_DATA = 5
ELFCLASS64 = 2
ELFDATA2LSB = 1
ELF64_HEADER_SIZE = 64
E_PHOFF = struct.Struct("<Q")
E_PHOFF_OFFSET = 0x20
E_PHENTSIZE_PHNUM = struct.Struct("<HH")
E_PHENTSIZE_OFFSET = 0x36
ELF64_PROGRAM_HEADER_SIZE = 56
P_TYPE = struct.Struct("<I")
P_ALIGN = struct.Struct("<Q")
P_ALIGN_OFFSET = 48
PT_LOAD = 1

# Zip local file header: fixed part, then name and extra field.
ZIP_LOCAL_HEADER = struct.Struct("<4s2B4HL2L2H")
ZIP_LOCAL_SIGNATURE = b"PK\x03\x04"
ZIP_LOCAL_NAME_LENGTH = 10
ZIP_LOCAL_EXTRA_LENGTH = 11

LibraryReport = namedtuple(
    "LibraryReport", ("asset", "path", "align", "zip_offset", "ok", "reason"))

__all__ = [
    "AssetError",
    "LibraryReport",
    "MalformedElf",
    "REQUIRED_ALIGNMENT",
    "format_report",
    "inspect_asset",
    "main",
    "read_load_alignments",
]


class MalformedElf(Exception):
    """The bytes are not a readable ELF64 little-endian shared object."""


class AssetError(Exception):
    """The asset as a whole cannot be gated."""


def _program_header_table_end(header):
    phoff, = E_PHOFF.unpack_from(header, E_PHOFF_OFFSET)
    phentsize, phnum = E_PHENTSIZE_PHNUM.unpack_from(header, E_PHENTSIZE_OFFSET)
    return phoff, phentsize, phnum, phoff + phentsize * phnum


def _check_elf64_header(data):
    if len(data) < ELF64_HEADER_SIZE:
        raise MalformedElf("only {0} bytes, shorter than an ELF64 header".format(len(data)))
    if data[:len(ELF_MAGIC)] != ELF_MAGIC:
        raise MalformedElf("not an ELF file")
    if data[EI_CLASS] != ELFCLASS64:
        raise MalformedElf("not a 64-bit ELF (class {0})".format(data[EI_CLASS]))
    if data[EI_DATA] != ELFDATA2LSB:
        raise MalformedElf("not a little-endian ELF")


def read_load_alignments(data):
    """Every `PT_LOAD` segment's `p_align`, read from ELF64 program headers.

    `data` needs only the ELF header and the program-header table. Anything
    that is not a readable ELF64 little-endian file with at least one `PT_LOAD`
    segment raises `MalformedElf`.
    """
    _check_elf64_header(data)
    phoff, phentsize, phnum, end = _program_header_table_end(data)
    if phentsize < ELF64_PROGRAM_HEADER_SIZE:
        raise MalformedElf("program header entries are {0} bytes, too small".format(phentsize))
    if len(data) < end:
        raise MalformedElf("truncated: program headers end at {0}, data ends at {1}".format(
            end, len(data)))

    alignments = []
    for index in range(phnum):
        entry = phoff + index * phentsize
        kind, = P_TYPE.unpack_from(data, entry)
        if kind == PT_LOAD:
            align, = P_ALIGN.unpack_from(data, entry + P_ALIGN_OFFSET)
            alignments.append(align)
    if not alignments:
        raise MalformedElf("no PT_LOAD segment")
    return alignments


def _read_elf_headers(archive, info):
    """Just the ELF header and program-header table of one entry."""
    with archive.open(info) as handle:
        header = handle.read(ELF64_HEADER_SIZE)
        _check_elf64_header(header)
        end = _program_header_table_end(header)[3]
        return header + handle.read(max(0, end - len(header)))


def _stored_data_offset(asset_file, info):
    """File offset where a stored entry's data begins (after its local header)."""
    asset_file.seek(info.header_offset)
    fixed = asset_file.read(ZIP_LOCAL_HEADER.size)
    if len(fixed) != ZIP_LOCAL_HEADER.size:
        raise AssetError("truncated local header for {0}".format(info.filename))
    fields = ZIP_LOCAL_HEADER.unpack(fixed)
    if fields[0] != ZIP_LOCAL_SIGNATURE:
        raise AssetError("bad local header for {0}".format(info.filename))
    return (info.header_offset + ZIP_LOCAL_HEADER.size
            + fields[ZIP_LOCAL_NAME_LENGTH] + fields[ZIP_LOCAL_EXTRA_LENGTH])


def _inspect_library(asset_name, archive, asset_file, info, is_bundle):
    if is_bundle:
        zip_offset = NOT_APPLICABLE
    elif info.compress_type != zipfile.ZIP_STORED:
        zip_offset = COMPRESSED
    else:
        zip_offset = _stored_data_offset(asset_file, info)

    try:
        align = min(read_load_alignments(_read_elf_headers(archive, info)))
    except (MalformedElf, struct.error, zipfile.BadZipFile, OSError, EOFError) as exc:
        return LibraryReport(asset_name, info.filename, None, zip_offset, False,
                             "unreadable ELF: {0}".format(exc))

    reasons = []
    if align < REQUIRED_ALIGNMENT:
        reasons.append("PT_LOAD p_align 0x{0:x} is below 0x{1:x}".format(
            align, REQUIRED_ALIGNMENT))
    if isinstance(zip_offset, int) and zip_offset % REQUIRED_ALIGNMENT:
        reasons.append("stored data at zip offset {0} is not a multiple of {1}".format(
            zip_offset, REQUIRED_ALIGNMENT))
    return LibraryReport(asset_name, info.filename, align, zip_offset, not reasons,
                         "; ".join(reasons))


def inspect_asset(path):
    """One `LibraryReport` per native library in an `.apk` or `.aab`.

    Raises `AssetError` for an asset that cannot be gated: an unknown type, an
    unreadable zip, or one with no native libraries.
    """
    asset_name = os.path.basename(path)
    extension = os.path.splitext(path)[1].lower()
    if extension not in (".apk", ".aab"):
        raise AssetError("{0} is neither an .apk nor an .aab".format(asset_name))
    is_bundle = extension == ".aab"
    pattern = BUNDLE_LIBRARY if is_bundle else APK_LIBRARY

    try:
        with open(path, "rb") as asset_file, zipfile.ZipFile(asset_file) as archive:
            libraries = sorted((info for info in archive.infolist()
                                if pattern.match(info.filename)),
                               key=lambda info: info.filename)
            if not libraries:
                raise AssetError("{0} contains no native libraries".format(asset_name))
            return [_inspect_library(asset_name, archive, asset_file, info, is_bundle)
                    for info in libraries]
    except (zipfile.BadZipFile, OSError) as exc:
        raise AssetError("{0} is not a readable zip: {1}".format(asset_name, exc))


def format_report(report):
    """`<asset> <path> align=0x… zip-offset=… OK|FAIL[: reason]`."""
    align = "unreadable" if report.align is None else "0x{0:x}".format(report.align)
    line = "{0} {1} align={2} zip-offset={3}".format(
        report.asset, report.path, align, report.zip_offset)
    if report.ok:
        return line + " OK"
    return "{0} FAIL: {1} (required 0x{2:x})".format(line, report.reason, REQUIRED_ALIGNMENT)


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("assets", nargs="+", help="the just-built .apk / .aab files")
    args = parser.parse_args(argv)

    reports = []
    asset_errors = []
    for path in args.assets:
        try:
            reports.extend(inspect_asset(path))
        except AssetError as exc:
            asset_errors.append(str(exc))

    for report in reports:
        print(format_report(report))

    failures = [report for report in reports if not report.ok]
    if not failures and not asset_errors:
        print("\nOK: all {0} native libraries in {1} asset(s) are 16 KB aligned.".format(
            len(reports), len(args.assets)))
        return 0

    for message in asset_errors:
        print("{0}{1}".format(ERROR_TITLE, message))
    for report in failures:
        print("{0}{1} {2}: {3}".format(ERROR_TITLE, report.asset, report.path, report.reason))
    print(
        "\n{0} of {1} native libraries failed, {2} asset(s) could not be checked. "
        "Refusing to publish release assets that are not 16 KB aligned; fix the "
        "library at its source, never the threshold. See issue #866 and "
        "docs/engineering/ci-cd.md.".format(len(failures), len(reports), len(asset_errors)))
    return 1


if __name__ == "__main__":
    sys.exit(main())
