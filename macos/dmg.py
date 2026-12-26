"""Lay out the two real Finder items, without scripting a user's Finder."""
import sys
from pathlib import Path

from dmgbuild import build_dmg
from ds_store import DSStore
from mac_alias import Alias

SIZE = (660, 454)
ICONS = {"DiskLens.app": (159, 212), "Applications": (501, 212)}


def package(app, artwork, output):
    # dmgbuild combines Installer.png and Installer@2x.png into one HiDPI TIFF.
    # Hiding .app via SetFile writes FinderInfo on the signed bundle, which
    # breaks the updater’s strict code signature check. Keep Finder defaults.
    build_dmg(str(output), "DiskLens", settings={
        "format": "UDZO",
        "filesystem": "HFS+",
        "files": [str(app)],
        "symlinks": {"Applications": "/Applications"},
        "icon": str(app / "Contents/Resources/DiskLens.icns"),
        "background": str(artwork),
        "window_rect": ((220, 260), SIZE),
        "icon_size": 120,
        "text_size": 14,
        "icon_locations": ICONS,
    })


def verify(volume):
    # Check the mounted, compressed image rather than the staging directory.
    with DSStore.open(str(volume / ".DS_Store"), "r") as store:
        window = store["."]["bwsp"]
        view = store["."]["icvp"]
        alias = Alias.from_bytes(view["backgroundImageAlias"])
        if (store["."]["icvl"] != (b"type", b"icnv")
                or not window["WindowBounds"].endswith("{%d, %d}}" % SIZE)
                or window["ShowToolbar"] or window["ShowSidebar"]
                or view["arrangeBy"] != "none" or view["iconSize"] != 120
                or view["backgroundType"] != 2 or alias.target.posix_path != "/.background.tiff"
                or any(store[name]["Iloc"] != xy for name, xy in ICONS.items())
                or not (volume / ".VolumeIcon.icns").is_file()):
            raise SystemExit("Unexpected Finder layout in the packaged disk image")
    print("PASS: Installer window, drop target, icon positions and background alias")


if __name__ == "__main__":
    if sys.argv[1] == "--verify":
        verify(Path(sys.argv[2]))
    else:
        package(*map(Path, sys.argv[1:]))
