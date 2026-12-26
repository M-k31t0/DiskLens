#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
mkdir -p build
work=$(mktemp -d "$PWD/build/mac.XXXXXXXX")
app="$work/DiskLens.app"
resources="$app/Contents/Resources"
bin="$app/Contents/MacOS/DiskLens"
mkdir -p "$resources" "$app/Contents/MacOS" "$work/DiskLens.iconset"
cp macos/Info.plist "$app/Contents/Info.plist"
plutil -lint "$app/Contents/Info.plist"
python3 -c 'import sys; sys.version_info >= (3, 11) or sys.exit("Python 3.11 or newer is required for DMG packaging")'
python3 -m venv "$work/venv"
python="$work/venv/bin/python"
"$python" -m pip install --disable-pip-version-check --quiet --only-binary=:all: --require-hashes -r macos/dmg-requirements.txt
"$python" macos/resources.py "$resources"
xcrun swift macos/icon.swift "$work/DiskLens.iconset"
iconutil -c icns "$work/DiskLens.iconset" -o "$resources/DiskLens.icns"
flags=(-swift-version 5 -parse-as-library -framework AppKit -framework WebKit -framework CoreServices -framework Security -framework LocalAuthentication)
for arch in arm64 x86_64; do
  xcrun swiftc "${flags[@]}" -target "$arch-apple-macos13.0" -O -whole-module-optimization macos/Sources/*.swift -o "$work/DiskLens-$arch"
done
lipo -create "$work/DiskLens-arm64" "$work/DiskLens-x86_64" -output "$bin"
verify_universal() {
  lipo "$1" -verify_arch arm64
  lipo "$1" -verify_arch x86_64
}
verify_universal "$bin"
lipo -info "$bin"
# Local/CI builds use ad-hoc signing. A distribution build requires both
# credentials and must fail rather than silently falling back to ad-hoc.
identity=${DISKLENS_DEVELOPER_ID:-}
profile=${DISKLENS_NOTARY_PROFILE:-}
if [[ -n "$identity" || -n "$profile" ]]; then
  if [[ "$identity" != "Developer ID Application: "* || -z "$profile" ]]; then
    echo "Set DISKLENS_DEVELOPER_ID and DISKLENS_NOTARY_PROFILE together." >&2
    exit 1
  fi
  codesign --force --sign "$identity" --timestamp --options runtime --entitlements macos/Bookmarks.entitlements "$app"
else
  codesign --force --sign - --timestamp=none --options runtime --entitlements macos/Bookmarks.entitlements "$app"
fi
codesign --verify --deep --strict --verbose=2 "$app"
dmg="$PWD/build/DiskLens-macOS-universal.dmg"
xcrun swift macos/Installer.swift "$work"
"$python" macos/dmg.py "$app" "$work/Installer.png" "$work/DiskLens.dmg"
mv "$work/DiskLens.dmg" "$dmg"
if [[ -n "$identity" ]]; then
  codesign --sign "$identity" --timestamp "$dmg"
  xcrun notarytool submit "$dmg" --keychain-profile "$profile" --wait
  xcrun stapler staple "$dmg"
  xcrun stapler validate "$dmg"
fi
hdiutil verify "$dmg"
if [[ "${1:-}" == "--test" ]]; then
  checks="$work/Checks.app"
  ditto "$app" "$checks"
  xcrun swiftc "${flags[@]}" -D TESTING -O -whole-module-optimization macos/Sources/*.swift macos/Tests.swift -o "$checks/Contents/MacOS/DiskLens"
  codesign --force --sign - --timestamp=none --entitlements macos/Bookmarks.entitlements "$checks"
  "$checks/Contents/MacOS/DiskLens"
fi
mkdir "$work/mount"
hdiutil attach -readonly -nobrowse -mountpoint "$work/mount" "$dmg"
trap 'hdiutil detach "$work/mount" -quiet' EXIT
codesign --verify --deep --strict "$work/mount/DiskLens.app"
if [[ -n "$identity" ]]; then
  # Check the app inside the final, notarized image using the updater's policy.
  /usr/sbin/spctl --assess --type execute --verbose "$work/mount/DiskLens.app"
fi
test "$(readlink "$work/mount/Applications")" = "/Applications"
verify_universal "$work/mount/DiskLens.app/Contents/MacOS/DiskLens"
"$python" macos/dmg.py --verify "$work/mount"
xcrun swift macos/Installer.swift "$work/mount" "$PWD/build/mac-installer.png"
cd build
shasum -a 256 DiskLens-macOS-universal.dmg | tee DiskLens-macOS-universal.dmg.sha256
