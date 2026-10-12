<div align="center">

<img src="docs/icon.png" width="96" alt="SnipTool icon">

# SnipTool

A screenshot tool for Windows. Capture a region, a window or the whole screen, mark it up, then save or copy it.

[![Build](https://github.com/zeqtech/SnipTool/actions/workflows/build.yml/badge.svg)](https://github.com/zeqtech/SnipTool/actions/workflows/build.yml)
![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011-0078d4)
![License](https://img.shields.io/badge/license-MIT-green)

[Download the latest SnipTool.exe](../../releases/latest)

</div>

<p align="center">
  <img src="docs/main-dark.png" width="46%" alt="SnipTool in dark mode">
  &nbsp;
  <img src="docs/main-light.png" width="46%" alt="SnipTool in light mode">
</p>

SnipTool is a rebuild of the Windows Snipping Tool, written as a single C# file. It is one `.exe` with no installer and no background service. Download it, run it, and press Ctrl+Shift+S.

## What it does

There are four capture modes: rectangle, free-form, window and full-screen. Window mode captures only the window you click, even when other windows cover part of it. A delay timer (none, 1, 2, 3, 5 or 10 seconds) gives you time to open a menu or tooltip before the capture.

The editor has a pen, a highlighter, arrows, rectangles, blur, text and an eraser. Arrows and rectangles use the pen color. Hold Shift while dragging to snap an arrow to 45 degree steps or to draw a square. Blur is a mosaic over the area you drag, which hides text more reliably than a soft blur, and it covers anything drawn underneath it. The eraser removes a whole arrow, rectangle, stroke or text box with one click (a rectangle only by its outline). Text can use any font, size and color, with bold and italic. The Crop tool trims the snip to the area you drag, and you can crop again inside it. Undo and redo cover everything, crops included, so undoing a crop brings back the whole image. You can also zoom in, out, or fit the snip to the window. Snips save as PNG, GIF, JPG or a self-contained HTML file. Every snip is also copied to the clipboard unless you turn that off.

With "Keep snipping" on, you can take several snips in a row until you press Esc. After a snip the app can open the editor, open it minimized, copy only, or save straight to a folder. It follows the Windows light or dark setting, or you can pick one yourself.

<p align="center">
  <img src="docs/editor-dark.png" width="70%" alt="The editor in dark mode">
</p>

## Getting started

1. Download `SnipTool.exe` from the [latest release](../../releases/latest).
2. Double-click it.
3. Press Ctrl+Shift+S, or click New Snip.

It runs on Windows 10 and 11 and uses the .NET Framework 4 that already ships with Windows.

SnipTool stays in the notification area. Closing its window hides it there, so the hotkey keeps working, and only one copy ever runs: starting it again just brings the window back. Right-click the tray icon to start a snip, open the window, turn on starting with Windows, or exit. You can turn the tray behavior off in Settings, in which case closing the window quits the app.

To start with Windows, switch on "Start SnipTool when I sign in to Windows" in Settings or in the tray menu. It then launches hidden in the tray (it runs `SnipTool.exe --background`) instead of opening a window at sign-in.

> If Windows says it protected your PC: SnipTool is not code-signed yet, so SmartScreen may warn the first time you run it. Click "More info", then "Run anyway". Each release includes a `SnipTool.exe.sha256` file if you want to check the download.

## Shortcuts

| Where | Keys | Action |
| --- | --- | --- |
| Anywhere (app running) | `Ctrl+Shift+S` | Start a new snip |
| Capture overlay | `Esc` | Cancel |
| Editor | `Ctrl+N` | New snip |
| Editor | `Ctrl+S` | Save as |
| Editor | `Ctrl+C` | Copy the snip |
| Editor | `Ctrl+Z` | Undo |
| Editor | `Ctrl+Y` or `Ctrl+Shift+Z` | Redo |
| Editor, while cropping | `Esc` | Cancel the crop |

## Settings

Open Settings from the main window. You can choose what happens after a snip (open the editor, open it minimized, copy only, or auto-save) and where the editor window appears: the center of the tool's screen, where you snipped, or its last position.

Auto-save writes PNG or JPG files to a folder you pick, `Pictures\Snips` by default. Five switches control whether the app keeps snipping until you press Esc, shows a notification after a copy or auto-save, copies every snip to the clipboard, keeps running in the tray when you close the window, and starts when you sign in to Windows. The Appearance setting is Follow system, Light or Dark.

Settings are stored per user in `HKEY_CURRENT_USER\Software\SnipToolRebuild`.

## Building from source

You only need Windows. The build uses the C# compiler that comes with it, so there is no SDK or Visual Studio to install.

```bat
git clone https://github.com/zeqtech/SnipTool.git
cd SnipTool
build.cmd
```

That produces `SnipTool.exe` next to the source.

| File | What it is |
| --- | --- |
| `SnipTool.cs` | The whole app, a single-file Windows Forms program |
| `build.cmd` | Compiles it and embeds the icon |
| `SnipTool.ico` | The app icon, 16 to 256 px |
| `make-icon.js` | Draws `SnipTool.ico`. Run `node make-icon.js` after changing the design (needs [Node.js](https://nodejs.org)) |

`SnipTool.exe --theme=dark` (or `light` or `system`) overrides the theme for that run without changing your saved setting, which is handy for testing.

## Releases

[`.github/workflows/build.yml`](.github/workflows/build.yml) builds `SnipTool.exe` on GitHub for every push and pull request. To get the latest build, open the Actions tab, pick a run, and download the artifact.

To publish a release, push a version tag:

```bash
git tag v1.0.0 && git push origin v1.0.0
```

The workflow builds the exe, writes `1.0.0` into its file properties, and attaches `SnipTool.exe` and its checksum to a new GitHub Release.

## Limitations

- In window mode the highlight shows the window's full rectangle, including anything covering it. The saved snip does not include the covering windows.
- Some protected video and special GPU windows cannot be drawn on their own. For those, window mode falls back to the pixels on screen.
- The Windows color picker, Save dialog and folder browser stay light in dark mode.
- It only runs on Windows.

## Contributing

Contributions are welcome. [CONTRIBUTING.md](CONTRIBUTING.md) explains how the code is laid out and how to build it, and the [Code of Conduct](CODE_OF_CONDUCT.md) applies to everyone. For security problems, see [SECURITY.md](SECURITY.md).

## License

[MIT](LICENSE) © SnipTool contributors.
