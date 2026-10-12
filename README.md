<div align="center">

<img src="docs/icon.png" width="96" alt="SnipTool icon">

# SnipTool

**A fast, friendly screenshot tool for Windows: snip any part of your screen, mark it up, and share it.**

[![Build](https://github.com/zeqtech/SnipTool/actions/workflows/build.yml/badge.svg)](https://github.com/zeqtech/SnipTool/actions/workflows/build.yml)
![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011-0078d4)
![One file](https://img.shields.io/badge/download-one%20.exe-brightgreen)
![No install](https://img.shields.io/badge/installer-none%20needed-blueviolet)

[**⬇ Download the latest SnipTool.exe**](../../releases/latest)

</div>

<p align="center">
  <img src="docs/main-dark.png" width="46%" alt="SnipTool in dark mode">
  &nbsp;
  <img src="docs/main-light.png" width="46%" alt="SnipTool in light mode">
</p>

SnipTool is a small, single-file rebuild of the Windows Snipping Tool. There is nothing to install: download one `.exe`, run it, press **Ctrl+Shift+S**.

## ✨ Features

| | |
|---|---|
| ✂️ **Four capture modes** | **Rectangle**, **Free-form**, **Window** and **Full-screen** |
| 🪟 **Clean window snips** | Window mode captures just the window you click, even if other windows are covering part of it |
| ⏱️ **Delay timer** | None, 1, 2, 3, 5 or 10 seconds, to capture menus and tooltips |
| 🖍️ **Built-in editor** | Pen, highlighter, text (font, size, bold, italic, color) and eraser, with undo |
| 🔍 **Zoom** | Zoom in and out, or fit the snip to the window |
| 💾 **Save anywhere** | PNG, GIF, JPG or a self-contained HTML file |
| 📋 **Copy to clipboard** | Every snip is copied automatically (you can turn it off) |
| 🔁 **Keep snipping** | Stay in capture mode and take several snips in a row until you press Esc |
| 🌗 **Dark mode** | Follows your Windows light/dark setting, live, or pick Light/Dark yourself |
| ⚙️ **Your workflow** | Open the editor, open it minimized, copy only, or auto-save straight to a folder |
| 🪶 **Tiny** | One file, no installer, no background service |

<p align="center">
  <img src="docs/editor-dark.png" width="70%" alt="The editor in dark mode">
</p>

## 🚀 Getting started

1. Download **`SnipTool.exe`** from the [latest release](../../releases/latest).
2. Double-click it. Keep it running (minimized is fine) to use the hotkey.
3. Press **Ctrl+Shift+S**, or click **New Snip**.

Works on Windows 10 and 11. It uses the .NET Framework 4 that already comes with Windows, so there is nothing else to install.

> **"Windows protected your PC"?** SnipTool is not code-signed yet, so SmartScreen may warn the first time you run it. Click **More info → Run anyway**. Each release includes a `SnipTool.exe.sha256` checksum if you want to verify the download.

## ⌨️ Shortcuts

| Where | Keys | Action |
| --- | --- | --- |
| Anywhere (app running) | `Ctrl+Shift+S` | Start a new snip |
| Capture overlay | `Esc` | Cancel |
| Editor | `Ctrl+N` | New snip |
| Editor | `Ctrl+S` | Save as… |
| Editor | `Ctrl+C` | Copy the snip |
| Editor | `Ctrl+Z` | Undo |

## ⚙️ Settings

Open **Settings** from the main window.

- **After a snip:** open the editor, open it minimized, copy only, or auto-save.
- **Editor window position:** center of the tool's screen, where you snipped, or remember the last position.
- **Auto-save format and folder:** PNG or JPG, saved to a folder you choose (default: `Pictures\Snips`).
- **Keep snipping until I press Esc**, **show a notification** after copy/auto-save, **copy every snip** to the clipboard.
- **Appearance:** follow Windows, Light, or Dark.

Settings are stored for your user only, in `HKEY_CURRENT_USER\Software\SnipToolRebuild`.

## 🛠️ Build from source

You only need Windows. The build uses the C# compiler that ships with it (no SDK, no Visual Studio).

```bat
git clone https://github.com/zeqtech/SnipTool.git
cd SnipTool
build.cmd
```

That produces `SnipTool.exe` next to the source.

| File | What it is |
| --- | --- |
| `SnipTool.cs` | The whole app: a single-file Windows Forms program |
| `build.cmd` | Compiles it and embeds the icon |
| `SnipTool.ico` | The app icon (16–256 px) |
| `make-icon.js` | Draws `SnipTool.ico`; run `node make-icon.js` if you change the design (needs [Node.js](https://nodejs.org)) |

For testing, `SnipTool.exe --theme=dark` (or `light` / `system`) overrides the theme for that run without changing your saved setting.

## 📦 Releases

[`.github/workflows/build.yml`](.github/workflows/build.yml) builds `SnipTool.exe` on GitHub for every push and pull request, so you can download the latest build from the **Actions** tab (open a run, then **Artifacts**).

To publish a downloadable release, push a version tag:

```bash
git tag v1.0.0 && git push origin v1.0.0
```

The workflow builds the exe, stamps `1.0.0` into its file properties, and attaches `SnipTool.exe` and its checksum to a new GitHub Release.

## 🧱 Known limitations

- The overlay highlight in **Window** mode shows the window's full rectangle, including anything covering it; the saved snip is clean.
- If Windows cannot draw a window on its own (some protected video or special GPU windows), Window mode falls back to the pixels on screen.
- The Windows color picker, Save dialog and folder browser stay light in dark mode.
- Windows only.

## 📄 License

No license has been chosen yet. Add a `LICENSE` file before accepting contributions or redistributing.
