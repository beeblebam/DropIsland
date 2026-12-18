![DropIsland](docs/banner.svg)

**English** · [Русский](README.ru.md)

# DropIsland for Mac

Copied a link three steps ago? Hover over the mint icon to get it back. Need to send a screenshot? Hover over the blue icon and drag the file straight into a chat.

DropIsland lives in the menu bar on your main display. Move the pointer away and it folds back into a small pill.

| Control | What it does |
| --- | --- |
| Clipboard | Browse up to 40 recent items, including up to six images. Copy an item with the button on its right. |
| Pin | Keep an item at the top across restarts. Click again to unpin. |
| Screenshots | Browse up to 60 recent screenshots. Right-click to open a file or reveal it in Finder. |
| Settings | Pick one of three sizes or drag the center handle to reposition the island. |

## Build and run

On macOS 14 or later with Xcode Command Line Tools installed, download **Code → Download ZIP**, unzip it and run these commands from the project directory.

```sh
bash build.sh
open build/DropIsland.app
```

The script builds for your Mac and signs the app locally. No package manager or external dependencies. Quit any previous copy first. The interface follows your preferred language, with English and Russian available.

If screenshots are missing, choose their folder in the Screenshots tab and allow access when macOS asks.

## What stays on your Mac

Regular history disappears when you quit. Pins are stored **unencrypted** in `~/Library/Application Support/DropIsland/Pins.plist`. File pins store paths. Moving a file can break its pin. Avoid pinning secrets and pause recording before copying sensitive data.

**Clear clipboard** clears the macOS clipboard and unpinned history. It keeps pins and screenshot files. To remove a pin permanently, right-click it and select **Remove from history**.
