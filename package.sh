#!/bin/bash
set -euo pipefail
cd -- "$(dirname -- "$0")"

bash build.sh
app="build/Clash Mate.app"
version="$(/usr/libexec/PlistBuddy -c 'Print CFBundleShortVersionString' "$app/Contents/Info.plist")"
archive="build/Clash-Mate-${version}-macOS-$(uname -m).zip"
codesign --verify --strict "$app"
ditto -c -k --norsrc --noextattr --noqtn --keepParent "$app" "$archive"
printf '%s\n' "$archive"
