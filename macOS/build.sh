#!/bin/bash
set -euo pipefail
cd -- "$(dirname -- "$0")"
bundle="build/Clash Mate.app"
mkdir -p "$bundle/Contents/MacOS"
mkdir -p "$bundle/Contents/Resources"
cp Guard.icns "$bundle/Contents/Resources/Guard.icns"
cp ../NOTICE "$bundle/Contents/Resources/NOTICE"
cp ../LICENSE "$bundle/Contents/Resources/"
cp Info.plist "$bundle/Contents/Info.plist"
compiler_flags=()
clt_maps=/Library/Developer/CommandLineTools/usr/include/swift
if [[ "$(xcode-select -p)" == /Library/Developer/CommandLineTools ]] &&
    diff -q -I '^//' "$clt_maps/module.modulemap" "$clt_maps/bridging.modulemap" >/dev/null 2>&1; then
    compiler_flags+=(-vfsoverlay "$PWD/clt-overlay.yaml" -Xcc -ivfsoverlay -Xcc "$PWD/clt-overlay.yaml")
fi
xcrun swiftc ${compiler_flags[@]+"${compiler_flags[@]}"} -sdk "$(xcrun --show-sdk-path)" \
    -target "$(uname -m)-apple-macos13.0" -O main.swift -o "$bundle/Contents/MacOS/WiFiClashGuard"
codesign --force --sign - "$bundle"
