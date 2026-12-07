#!/usr/bin/env python3
"""Release gate: every release asset's versionCode is the formula applied to /VERSION (#864).

**Why this exists.** Google Play refuses any upload whose versionCode is not
higher than every earlier upload. Releases used to carry the commit count
(`git rev-list --count HEAD`) — the shipped v0.14.0 manifest says 279 — which
has no link to the release number and only rises while `main`'s history is
never rewritten. Since #864 a release's versionCode is
`major * 10000 + minor * 100 + patch` of `/VERSION` (0.18.0 -> 1800), set by
`ReleaseVersionCodeBuildProcessor` from Core's `AndroidVersionCode`.

**The invariants this enforces.** *A release build's versionCode is exactly the
formula applied to `/VERSION`; a version whose minor or patch is 100 or more is
rejected, never encoded.* With that, *every release's versionCode is strictly
greater than the one before it.* Run against the two APKs and the app bundle
*before* anything is uploaded.

The versionCode is read without any SDK tool:

* an APK's `AndroidManifest.xml` is binary XML, read with the same AXML string
  pool parser the emulator gate uses (imported, not copied);
* an app bundle's `base/manifest/AndroidManifest.xml` is aapt2's protobuf
  `XmlNode`, decoded here with a minimal protobuf reader.

`expected_version_code`, the two readers and `assess` are pure; `main` wires
them to the filesystem. `--print-expected VERSION` prints the formula value, so
the release workflows hand game-ci the same number this gate checks.
"""

import argparse
import os
import re
import struct
import sys
import zipfile
from collections import namedtuple

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

from verify_emulator_build_variant import (  # noqa: E402
    ATTRIBUTE_SIZE,
    CHUNK_HEADER_SIZE,
    MANIFEST_ELEMENT,
    MANIFEST_ENTRY,
    RES_STRING_POOL_TYPE,
    RES_XML_START_ELEMENT_TYPE,
    RES_XML_TYPE,
    _parse_string_pool,
    _resolve,
)

# --- The formula (mirrors Assets/Scripts/Core/Versioning/AndroidVersionCode.cs) ---

PLAY_MAXIMUM = 2100000000
MAJOR_WEIGHT = 10000
MINOR_WEIGHT = 100
COMPONENT_LIMIT = 100
VERSION_MARKER = "#"
BARE_SEMVER = re.compile(r"^(\d+)\.(\d+)\.(\d+)$")

# --- Where the versionCode lives --------------------------------------------

VERSION_CODE_ATTRIBUTE = "versionCode"
ANDROID_NAMESPACE = "http://schemas.android.com/apk/res/android"
BUNDLE_MANIFEST_ENTRY = "base/manifest/AndroidManifest.xml"
BUNDLE_SUFFIX = ".aab"

# Res_value.dataType for a decimal / hexadecimal integer.
TYPE_INT_DEC = 0x10
TYPE_INT_HEX = 0x11

# aapt2 Resources.proto field numbers.
XML_NODE_ELEMENT = 1
XML_ELEMENT_NAME = 3
XML_ELEMENT_ATTRIBUTE = 4
XML_ATTRIBUTE_NAMESPACE = 1
XML_ATTRIBUTE_NAME = 2
XML_ATTRIBUTE_VALUE = 3
XML_ATTRIBUTE_COMPILED_ITEM = 6
ITEM_PRIM = 7
PRIMITIVE_INT_DECIMAL = 6
PRIMITIVE_INT_HEXADECIMAL = 7

WIRE_VARINT = 0
WIRE_FIXED64 = 1
WIRE_LENGTH_DELIMITED = 2
WIRE_FIXED32 = 5
FIXED64_SIZE = 8
FIXED32_SIZE = 4
INT32_SIGN_BIT = 1 << 31
UINT32_RANGE = 1 << 32

ERROR_TITLE = "::error title=Release versionCode check::"

Verdict = namedtuple("Verdict", ("ok", "reasons"))


class UnreadableVersionCode(Exception):
    """Raised when an artifact's versionCode can't be read with certainty."""


# --- Formula ----------------------------------------------------------------


def expected_version_code(version_file_text):
    """The release versionCode for VERSION's text (marker stripped).

    Raises `ValueError` exactly where Core's `AndroidVersionCode` throws: a
    malformed or prerelease version, a minor or patch of 100 or more, or a
    result above Play's ceiling.
    """
    bare = version_file_text.split(VERSION_MARKER, 1)[0].strip()
    match = BARE_SEMVER.match(bare)
    if not match:
        raise ValueError("'{0}' is not a bare major.minor.patch version".format(bare))

    major, minor, patch = (int(group) for group in match.groups())
    if minor >= COMPONENT_LIMIT or patch >= COMPONENT_LIMIT:
        raise ValueError(
            "'{0}' has a minor or patch of {1} or more, which the versionCode formula "
            "cannot encode without colliding with a later version".format(bare, COMPONENT_LIMIT))

    code = major * MAJOR_WEIGHT + minor * MINOR_WEIGHT + patch
    if code > PLAY_MAXIMUM:
        raise ValueError("'{0}' encodes to {1}, above Google Play's ceiling of {2}".format(
            bare, code, PLAY_MAXIMUM))
    return code


# --- APK: binary AndroidManifest.xml ----------------------------------------


def _version_code_from_start_element(data, offset, strings):
    header_size = struct.unpack_from("<H", data, offset + 2)[0]
    ext = offset + header_size

    _ns, name_index = struct.unpack_from("<II", data, ext)
    if _resolve(strings, name_index) != MANIFEST_ELEMENT:
        return None

    attribute_start, attribute_size, attribute_count = struct.unpack_from("<HHH", data, ext + 8)
    attribute_size = attribute_size or ATTRIBUTE_SIZE

    for i in range(attribute_count):
        attribute = ext + attribute_start + i * attribute_size
        _attr_ns, attr_name, _raw = struct.unpack_from("<III", data, attribute)
        if _resolve(strings, attr_name) != VERSION_CODE_ATTRIBUTE:
            continue
        _size, _res0, data_type, value = struct.unpack_from("<HBBI", data, attribute + 12)
        if data_type not in (TYPE_INT_DEC, TYPE_INT_HEX):
            raise UnreadableVersionCode(
                "versionCode is not an integer (Res_value type 0x{0:02x})".format(data_type))
        return value

    raise UnreadableVersionCode("<manifest> carries no versionCode attribute")


def read_manifest_version_code(axml):
    """The versionCode of a binary (APK) AndroidManifest.xml."""
    try:
        if len(axml) < CHUNK_HEADER_SIZE:
            raise UnreadableVersionCode("AndroidManifest.xml is too short to be binary XML")
        magic = struct.unpack_from("<H", axml, 0)[0]
        if magic != RES_XML_TYPE:
            raise UnreadableVersionCode(
                "AndroidManifest.xml is not binary XML (chunk type 0x{0:04x})".format(magic))

        strings = []
        offset = CHUNK_HEADER_SIZE
        while offset + CHUNK_HEADER_SIZE <= len(axml):
            chunk_type, _header, chunk_size = struct.unpack_from("<HHI", axml, offset)
            if chunk_size <= 0:
                break
            if chunk_type == RES_STRING_POOL_TYPE:
                strings = _parse_string_pool(axml, offset)
            elif chunk_type == RES_XML_START_ELEMENT_TYPE:
                code = _version_code_from_start_element(axml, offset, strings)
                if code is not None:
                    return code
            offset += chunk_size
    except UnreadableVersionCode:
        raise
    except (struct.error, IndexError, ValueError) as exc:
        raise UnreadableVersionCode("AndroidManifest.xml is malformed: {0}".format(exc))

    raise UnreadableVersionCode("no <manifest> element found in AndroidManifest.xml")


# --- App bundle: aapt2 protobuf XmlNode -------------------------------------


def _read_varint(data, position):
    result = 0
    shift = 0
    while True:
        if position >= len(data):
            raise UnreadableVersionCode("protobuf varint runs past the end of the manifest")
        byte = data[position]
        position += 1
        result |= (byte & 0x7F) << shift
        if not byte & 0x80:
            return result, position
        shift += 7


def _proto_fields(data):
    """Yield (field number, wire type, value) for one protobuf message."""
    position = 0
    while position < len(data):
        key, position = _read_varint(data, position)
        number, wire_type = key >> 3, key & 0x7
        if wire_type == WIRE_VARINT:
            value, position = _read_varint(data, position)
        elif wire_type == WIRE_LENGTH_DELIMITED:
            length, position = _read_varint(data, position)
            if position + length > len(data):
                raise UnreadableVersionCode("protobuf field runs past the end of the manifest")
            value = data[position:position + length]
            position += length
        elif wire_type == WIRE_FIXED64:
            value = data[position:position + FIXED64_SIZE]
            position += FIXED64_SIZE
        elif wire_type == WIRE_FIXED32:
            value = data[position:position + FIXED32_SIZE]
            position += FIXED32_SIZE
        else:
            raise UnreadableVersionCode("unsupported protobuf wire type {0}".format(wire_type))
        yield number, wire_type, value


def _first(data, number, wire_type):
    for field_number, field_wire, value in _proto_fields(data):
        if field_number == number and field_wire == wire_type:
            return value
    return None


def _compiled_integer(compiled_item):
    primitive = _first(compiled_item, ITEM_PRIM, WIRE_LENGTH_DELIMITED)
    if primitive is None:
        return None
    for number, wire_type, value in _proto_fields(primitive):
        if wire_type == WIRE_VARINT and number in (PRIMITIVE_INT_DECIMAL, PRIMITIVE_INT_HEXADECIMAL):
            value %= UINT32_RANGE
            return value - UINT32_RANGE if value & INT32_SIGN_BIT else value
    return None


def read_bundle_manifest_version_code(proto):
    """The versionCode of an app bundle's protobuf AndroidManifest.xml."""
    element = _first(proto, XML_NODE_ELEMENT, WIRE_LENGTH_DELIMITED)
    if element is None:
        raise UnreadableVersionCode("bundle manifest has no root element")

    name = _first(element, XML_ELEMENT_NAME, WIRE_LENGTH_DELIMITED)
    if name is None or name.decode("utf-8", "replace") != MANIFEST_ELEMENT:
        raise UnreadableVersionCode("bundle manifest's root element is not <manifest>")

    for number, wire_type, attribute in _proto_fields(element):
        if number != XML_ELEMENT_ATTRIBUTE or wire_type != WIRE_LENGTH_DELIMITED:
            continue
        attr_name = _first(attribute, XML_ATTRIBUTE_NAME, WIRE_LENGTH_DELIMITED) or b""
        attr_ns = _first(attribute, XML_ATTRIBUTE_NAMESPACE, WIRE_LENGTH_DELIMITED) or b""
        if attr_name.decode("utf-8", "replace") != VERSION_CODE_ATTRIBUTE \
                or attr_ns.decode("utf-8", "replace") != ANDROID_NAMESPACE:
            continue

        raw = _first(attribute, XML_ATTRIBUTE_VALUE, WIRE_LENGTH_DELIMITED)
        compiled_item = _first(attribute, XML_ATTRIBUTE_COMPILED_ITEM, WIRE_LENGTH_DELIMITED)
        compiled = _compiled_integer(compiled_item) if compiled_item is not None else None
        raw_code = _parse_raw_integer(raw)

        if compiled is not None and raw_code is not None and compiled != raw_code:
            raise UnreadableVersionCode(
                "bundle manifest's versionCode is ambiguous: compiled {0}, raw '{1}'".format(
                    compiled, raw.decode("utf-8", "replace")))
        if compiled is not None:
            return compiled
        if raw_code is not None:
            return raw_code
        raise UnreadableVersionCode("bundle manifest's versionCode carries no integer value")

    raise UnreadableVersionCode("bundle manifest's <manifest> carries no android:versionCode")


def _parse_raw_integer(raw):
    if raw is None:
        return None
    text = raw.decode("utf-8", "replace").strip()
    try:
        return int(text, 0)
    except ValueError:
        raise UnreadableVersionCode("bundle manifest's versionCode '{0}' is not an integer".format(text))


# --- Artifact -> versionCode ------------------------------------------------


def read_version_code(path):
    """Read the versionCode of an APK, or of an app bundle (`.aab`)."""
    is_bundle = path.endswith(BUNDLE_SUFFIX)
    entry = BUNDLE_MANIFEST_ENTRY if is_bundle else MANIFEST_ENTRY
    try:
        with zipfile.ZipFile(path) as archive:
            if entry not in archive.namelist():
                raise UnreadableVersionCode("{0} contains no {1}".format(path, entry))
            data = archive.read(entry)
    except (zipfile.BadZipFile, OSError) as exc:
        raise UnreadableVersionCode("{0} is not a readable archive: {1}".format(path, exc))

    try:
        if is_bundle:
            return read_bundle_manifest_version_code(data)
        return read_manifest_version_code(data)
    except UnreadableVersionCode as exc:
        raise UnreadableVersionCode("{0}: {1}".format(path, exc))


# --- The verdict ------------------------------------------------------------


def assess(version_codes, expected):
    """Every artifact's versionCode must equal `expected`.

    `version_codes` maps artifact name -> versionCode. Every mismatch is
    reported, so one run surfaces all of them.
    """
    reasons = [
        "{0} carries versionCode {1}, expected {2} (the formula applied to /VERSION)".format(
            name, code, expected)
        for name, code in version_codes.items()
        if code != expected
    ]
    return Verdict(ok=not reasons, reasons=reasons)


# --- Wiring -----------------------------------------------------------------


def _read_expected(version_file):
    with open(version_file) as handle:
        return expected_version_code(handle.read())


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    mode = parser.add_mutually_exclusive_group(required=True)
    mode.add_argument("--print-expected", metavar="VERSION_FILE",
                      help="print the formula versionCode for this VERSION file and exit")
    mode.add_argument("--version-file", metavar="VERSION_FILE",
                      help="the VERSION file the release assets must match")
    parser.add_argument("artifact", nargs="*", help="release APK(s) and app bundle(s) (.aab)")
    args = parser.parse_args(argv)

    try:
        expected = _read_expected(args.print_expected or args.version_file)
    except (ValueError, OSError) as exc:
        print("{0}{1}".format(ERROR_TITLE, exc))
        return 1

    if args.print_expected:
        print(expected)
        return 0

    if not args.artifact:
        print("{0}no release artifacts were given to check".format(ERROR_TITLE))
        return 1

    codes = {}
    for path in args.artifact:
        try:
            codes[os.path.basename(path)] = read_version_code(path)
        except UnreadableVersionCode as exc:
            print("{0}{1}".format(ERROR_TITLE, exc))
            return 1
        print("{0}: versionCode {1}".format(os.path.basename(path), codes[os.path.basename(path)]))

    verdict = assess(codes, expected)
    if verdict.ok:
        print("\nOK: every release asset carries versionCode {0}.".format(expected))
        return 0

    for reason in verdict.reasons:
        print("{0}{1}".format(ERROR_TITLE, reason))
    print("\nRefusing to publish release assets whose versionCode does not match /VERSION. "
          "See issue #864 and docs/engineering/versioning.md.")
    return 1


if __name__ == "__main__":
    sys.exit(main())
