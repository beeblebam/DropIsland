![DropIsland](docs/banner-macos-windows.svg)

**English** · [Русский](README.ru.md) · [Website](https://beeblebam.github.io/DropIsland/)

# DropIsland for macOS and Windows

Find something you copied earlier on the left or drag a screenshot into a chat from the right. Move the pointer away and the island folds back up.

[![Download for Mac](docs/download-mac.svg)](https://github.com/beeblebam/DropIsland/releases/download/v1.0.0/DropIsland-1.0.0-universal.dmg)  [![Download for Windows](docs/download-windows.svg)](https://github.com/beeblebam/DropIsland/releases/download/windows-v1.2.0/DropIsland-Setup.exe)

**macOS 14+ · [1.0.0](https://github.com/beeblebam/DropIsland/releases/tag/v1.0.0) · Apple Silicon and Intel**<br>
Open the DMG and drag DropIsland into Applications. The build is locally signed and has not been notarized by Apple.

**Windows 10 and 11 · [1.2.0 Preview](https://github.com/beeblebam/DropIsland/releases/tag/windows-v1.2.0) · [Download the portable app](https://github.com/beeblebam/DropIsland/releases/download/windows-v1.2.0/DropIsland.exe)**<br>
Run `DropIsland-Setup.exe`. If you’re updating, quit DropIsland from the “…” menu first. This unsigned preview has been tested on Windows 10.

## Version history

| Platform | Version | Release date (MSK) | What’s new | Download |
| --- | --- | --- | --- | --- |
| Windows | [1.2.0 Preview](https://github.com/beeblebam/DropIsland/releases/tag/windows-v1.2.0) | 2026-12-23 | File shelf, bulk return, width, click to open and improved Radio3S playback. | [Installer](https://github.com/beeblebam/DropIsland/releases/download/windows-v1.2.0/DropIsland-Setup.exe) · [Portable](https://github.com/beeblebam/DropIsland/releases/download/windows-v1.2.0/DropIsland.exe) |
| Windows | [1.1.0 Preview](https://github.com/beeblebam/DropIsland/releases/tag/windows-v1.1.0) | 2026-12-23 | Radio3S, music waveform, smooth scaling, position and accent controls, Lucide icons. | [Installer](https://github.com/beeblebam/DropIsland/releases/download/windows-v1.1.0/DropIsland-Setup.exe) · [Portable](https://github.com/beeblebam/DropIsland/releases/download/windows-v1.1.0/DropIsland.exe) |
| Windows | [1.0.2 Preview](https://github.com/beeblebam/DropIsland/releases/tag/windows-v1.0.2) | 2026-12-21 | Clipboard history, screenshot gallery, settings and Windows installer. | [Installer](https://github.com/beeblebam/DropIsland/releases/download/windows-v1.0.2/DropIsland-Setup.exe) · [Portable](https://github.com/beeblebam/DropIsland/releases/download/windows-v1.0.2/DropIsland.exe) |
| macOS | [1.0.0](https://github.com/beeblebam/DropIsland/releases/tag/v1.0.0) | 2026-12-18 | First macOS release: clipboard history, pins and screenshot gallery. | [DMG](https://github.com/beeblebam/DropIsland/releases/download/v1.0.0/DropIsland-1.0.0-universal.dmg) |

[All releases](https://github.com/beeblebam/DropIsland/releases) · [Changelog](CHANGELOG.md)

## Screenshots

| macOS | Windows |
| :---: | :---: |
| ![DropIsland clipboard history on macOS](docs/previews/mac-en.png) | ![DropIsland clipboard history on Windows](docs/previews/windows-en.png) |

### Windows 1.2.0 Preview

Release build with sample files. A test signal drives the waveform.

| File shelf with thumbnails, group selection and bulk return | Width, opening behavior and feature switches |
| :---: | :---: |
| <img src="windows/screenshots/1.2.0/shelf-en.png" alt="File shelf with thumbnails, group selection and bulk return" width="440"> | <img src="windows/screenshots/1.2.0/settings-en.png" alt="Width, opening behavior and feature switches" width="220"> |

| | Silence | 100% | 200% |
| --- | :---: | :---: | :---: |
| Shelf icon shown | <img src="windows/screenshots/1.2.0/files-quiet.png" alt="Silence" width="156"> | <img src="windows/screenshots/1.2.0/files-100.png" alt="Shelf icon shown 100%" width="156"> | <img src="windows/screenshots/1.2.0/files-200.png" alt="Shelf icon shown 200%" width="288"> |
| Shelf icon hidden | <img src="windows/screenshots/1.2.0/hidden-quiet.png" alt="Silence" width="156"> | <img src="windows/screenshots/1.2.0/hidden-100.png" alt="Shelf icon hidden 100%" width="156"> | <img src="windows/screenshots/1.2.0/hidden-200.png" alt="Shelf icon hidden 200%" width="288"> |

| Radio off | Radio3S live |
| :---: | :---: |
| <img src="windows/screenshots/1.2.0/radio-idle.png" alt="Radio off" width="304"> | <img src="windows/screenshots/1.2.0/radio-live.png" alt="Radio3S live" width="304"> |

## Features

- Browse up to 40 recent clipboard items, including up to six images. Pin an item to keep it across restarts.
- Browse up to 60 recent screenshots or choose a different folder. Right-click a file to reveal it in Finder or File Explorer.
- On macOS, pick one of three sizes or drag the center handle to move the island. On Windows, adjust the size and position in Settings. The interface supports English and Russian.

## On Windows

The native C# and WPF app sits near the top of your desktop. Open Settings to change the language or launch DropIsland when you sign in.

- **File shelf.** Drop local files or shortcuts onto the island to **move the originals** into `%LOCALAPPDATA%\DropIsland\Shelf`. The shelf survives restarts and uninstall. Folders, network paths and cloud placeholders are unsupported.
- **Browse and move groups.** See image thumbnails, system icons and full names on hover. Select with Ctrl, Shift, Ctrl+A or a selection rectangle. Drag the selection out or hold Ctrl to copy to a target that supports copying. The grid scrolls when full.
- **Return files.** Use the arrow on a tile or confirm **Return all to original locations**. Existing files are never overwritten. Conflicts stay on the shelf. Transfers between local NTFS drives verify the copied data before removing the source. Interrupted transfers are flagged for review.
- **Opening and layout.** Switch between hover and click. Tabs now read Clipboard, Shelf, Screenshots. Adjust width independently of scale. The outer icons stay fixed, with matching highlights and a centered waveform. Text follows Windows sizing.
- **Shelf controls.** Hide the Files icon and counter, or disable the shelf after returning its contents. With the icon hidden and files on the shelf, hover in the center in hover mode. In click mode, right-click the center for the shelf when radio is enabled.
- **Audio.** Radio3S and the WASAPI visualizer have separate switches. In silence, the center stays clear. Click it for radio, then press Play. New Lucide controls, a slimmer volume slider, about ten seconds of buffering and delayed retries help keep playback steady when the panel closes or the island changes size.

Press **PrtSc**. If Snipping Tool opens, select an area to capture. DropIsland keeps recognized screenshots in the gallery and out of its clipboard history. You can still paste them with **Ctrl+V**. Images copied with **Ctrl+C** appear in history.

**Clear** in the gallery hides older screenshots and leaves the files on disk. [Windows guide in Russian](windows/README.md)

## Local data

Regular history disappears when you quit. **Clear clipboard** clears the system clipboard and unpinned DropIsland history. To delete a pin, right-click it and select **Remove from history**.

- **macOS** stores pins **unencrypted** in `~/Library/Application Support/DropIsland/Pins.plist`.
- **Windows** protects pins in `%LOCALAPPDATA%\DropIsland\pins.bin` with DPAPI for the current user.

File pins store paths. Moving a file can break its pin. Avoid pinning passwords and pause recording before copying sensitive data.

## Build from source

Download **Code → Download ZIP**, extract the archive and run the commands from the project root.

**macOS 14+** with Xcode Command Line Tools

```sh
bash build.sh
open build/DropIsland.app
```

**Windows PowerShell** · .NET Framework 4.8

```powershell
cd windows
.\build.ps1
.\test.ps1
.\build\DropIsland.exe
```
