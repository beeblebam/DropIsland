#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
app=build/DropIsland.app
mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"
cp Info.plist "$app/Contents/"
cp -R Resources/*.lproj "$app/Contents/Resources/"
swiftc -swift-version 5 -O -target "$(uname -m)-apple-macosx14.0" -module-cache-path build/cache Sources/DropIsland.swift -o "$app/Contents/MacOS/DropIsland"
codesign --force --sign - "$app"
codesign --verify --strict "$app"
echo "Built $app"
