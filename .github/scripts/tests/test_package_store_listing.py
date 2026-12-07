"""Unit tests for the store listing packager (issue #989).

Every GitHub Release carries `store-listing-<tag>.zip`: the committed
`fastlane/metadata/android/` folder exactly as it is at the tag
(docs/specs/store-listing.md, "Release packaging", STORE-LIST-001..004).

**Invariant — the release never generates or edits listing content.** It
packages exactly what is committed at the tag, or fails. These tests pin it:
the zip holds exactly the folder's files, with their paths relative to the
folder and their bytes unchanged, and nothing from outside it; the same input
always gives the same zip bytes; and a folder that differs from what git has
committed is refused rather than packaged.
"""

import io
import os
import subprocess
import sys
import tempfile
import time
import unittest
import zipfile
from contextlib import redirect_stderr

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

import package_store_listing  # noqa: E402
from package_store_listing import (  # noqa: E402
    LISTING_DIR,
    ListingError,
    build_zip,
    listing_files,
    zip_name,
)

FILES = {
    "en-US/title.txt": b"Doggiehood\n",
    "en-US/short_description.txt": b"Help the dogs of your neighborhood.\n",
    "en-US/images/icon.png": bytes(range(256)) * 4,
    "en-US/images/phoneScreenshots/1_STORE-SHOT-001.png": b"\x89PNG fake one",
    "en-US/images/tenInchScreenshots/1_STORE-SHOT-001.png": b"\x89PNG fake one",
}


def _write(root, relative, data):
    path = os.path.join(root, relative)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "wb") as handle:
        handle.write(data)


def _repo(directory):
    """A checkout with the fixture listing plus files that must never be packaged."""
    for relative, data in FILES.items():
        _write(directory, os.path.join(LISTING_DIR, relative), data)
    _write(directory, "docs/store/listing.md", b"## Title\nNot packaged\n")
    _write(directory, "fastlane/metadata/README.md", b"outside the android folder\n")
    _write(directory, "fastlane/Fastfile", b"lane :nothing do end\n")
    return directory


def _zip_contents(path):
    with zipfile.ZipFile(path) as archive:
        return {info.filename: archive.read(info) for info in archive.infolist()}


def _git(directory, *args):
    subprocess.run(["git", "-C", directory, *args], check=True,
                   stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)


def _committed_repo(directory):
    _repo(directory)
    _git(directory, "init", "-q")
    _git(directory, "-c", "user.name=t", "-c", "user.email=t@example.invalid",
         "add", "-A")
    _git(directory, "-c", "user.name=t", "-c", "user.email=t@example.invalid",
         "commit", "-q", "-m", "fixture")
    return directory


class ZipNameTests(unittest.TestCase):
    def test_the_zip_is_named_after_the_tag(self):
        self.assertEqual(zip_name("v0.19.0"), "store-listing-v0.19.0.zip")


class ListingFilesTests(unittest.TestCase):
    def test_lists_every_file_under_the_folder_relative_to_it_in_sorted_order(self):
        with tempfile.TemporaryDirectory() as directory:
            _repo(directory)
            self.assertEqual(listing_files(os.path.join(directory, LISTING_DIR)),
                             sorted(FILES))

    def test_a_missing_folder_fails(self):
        with tempfile.TemporaryDirectory() as directory:
            with self.assertRaises(ListingError):
                listing_files(os.path.join(directory, LISTING_DIR))

    def test_an_empty_folder_fails(self):
        with tempfile.TemporaryDirectory() as directory:
            os.makedirs(os.path.join(directory, LISTING_DIR))
            with self.assertRaises(ListingError):
                listing_files(os.path.join(directory, LISTING_DIR))


class BuildZipTests(unittest.TestCase):
    def test_the_zip_holds_exactly_the_folders_files_byte_for_byte(self):
        """The invariant: exactly the committed folder, unchanged, and nothing else."""
        with tempfile.TemporaryDirectory() as directory, \
                tempfile.TemporaryDirectory() as out:
            _repo(directory)
            target = os.path.join(out, "listing.zip")
            build_zip(os.path.join(directory, LISTING_DIR), target)
            self.assertEqual(_zip_contents(target), FILES)

    def test_two_runs_give_byte_identical_zips(self):
        with tempfile.TemporaryDirectory() as directory, \
                tempfile.TemporaryDirectory() as out:
            _repo(directory)
            source = os.path.join(directory, LISTING_DIR)
            first = os.path.join(out, "first.zip")
            second = os.path.join(out, "second.zip")
            build_zip(source, first)
            # A later modification time must not change the bytes.
            later = time.time() + 3600
            for relative in FILES:
                os.utime(os.path.join(source, relative), (later, later))
            build_zip(source, second)
            with open(first, "rb") as a, open(second, "rb") as b:
                self.assertEqual(a.read(), b.read())

    def test_entries_are_in_sorted_order_with_fixed_timestamps(self):
        with tempfile.TemporaryDirectory() as directory, \
                tempfile.TemporaryDirectory() as out:
            _repo(directory)
            target = os.path.join(out, "listing.zip")
            build_zip(os.path.join(directory, LISTING_DIR), target)
            with zipfile.ZipFile(target) as archive:
                infos = archive.infolist()
            self.assertEqual([info.filename for info in infos], sorted(FILES))
            self.assertEqual({info.date_time for info in infos},
                             {package_store_listing.FIXED_TIMESTAMP})

    def test_refuses_to_write_the_zip_inside_the_listing_folder(self):
        with tempfile.TemporaryDirectory() as directory:
            _repo(directory)
            source = os.path.join(directory, LISTING_DIR)
            with self.assertRaises(ListingError):
                build_zip(source, os.path.join(source, "en-US", "listing.zip"))
            self.assertEqual(listing_files(source), sorted(FILES))


class MainTests(unittest.TestCase):
    def _run(self, *args):
        with redirect_stderr(io.StringIO()) as err:
            code = package_store_listing.main(list(args))
        return code, err.getvalue()

    def test_packages_a_clean_checkout(self):
        with tempfile.TemporaryDirectory() as directory, \
                tempfile.TemporaryDirectory() as out:
            _committed_repo(directory)
            target = os.path.join(out, zip_name("v1.2.3"))
            code, _ = self._run("--root", directory, "--output", target)
            self.assertEqual(code, 0)
            self.assertEqual(_zip_contents(target), FILES)

    def test_refuses_a_listing_file_edited_after_the_commit(self):
        with tempfile.TemporaryDirectory() as directory, \
                tempfile.TemporaryDirectory() as out:
            _committed_repo(directory)
            _write(directory, os.path.join(LISTING_DIR, "en-US/title.txt"), b"Changed\n")
            target = os.path.join(out, "listing.zip")
            code, err = self._run("--root", directory, "--output", target)
            self.assertEqual(code, 1)
            self.assertIn("en-US/title.txt", err)
            self.assertFalse(os.path.exists(target))

    def test_refuses_an_untracked_file_in_the_listing_folder(self):
        with tempfile.TemporaryDirectory() as directory, \
                tempfile.TemporaryDirectory() as out:
            _committed_repo(directory)
            _write(directory, os.path.join(LISTING_DIR, "en-US/changelogs/1.txt"), b"new\n")
            target = os.path.join(out, "listing.zip")
            code, err = self._run("--root", directory, "--output", target)
            self.assertEqual(code, 1)
            self.assertIn("changelogs", err)
            self.assertFalse(os.path.exists(target))

    def test_a_change_outside_the_listing_folder_does_not_block_packaging(self):
        with tempfile.TemporaryDirectory() as directory, \
                tempfile.TemporaryDirectory() as out:
            _committed_repo(directory)
            _write(directory, "Library/Bee/cache.bin", b"build output\n")
            target = os.path.join(out, "listing.zip")
            code, _ = self._run("--root", directory, "--output", target)
            self.assertEqual(code, 0)
            self.assertEqual(_zip_contents(target), FILES)


class CommittedListingTests(unittest.TestCase):
    def test_the_repositorys_own_listing_packages(self):
        root = os.path.dirname(os.path.dirname(os.path.dirname(
            os.path.dirname(os.path.abspath(__file__)))))
        files = listing_files(os.path.join(root, LISTING_DIR))
        self.assertIn("en-US/title.txt", files)
        self.assertIn("en-US/images/featureGraphic.png", files)


if __name__ == "__main__":
    unittest.main()
