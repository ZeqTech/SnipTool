# Contributing to SnipTool

SnipTool is MIT licensed, and issues, ideas and pull requests are welcome.

## Setting up

You need Windows and nothing else. The build uses the C# compiler that ships with Windows, so there is no SDK or Visual Studio to install.

```bat
git clone https://github.com/zeqtech/SnipTool.git
cd SnipTool
build.cmd
```

That produces `SnipTool.exe` in the same folder. [Node.js](https://nodejs.org) is only needed if you change the icon design (`node make-icon.js`).

## How the code is laid out

Everything is in one file, `SnipTool.cs`, on purpose: it keeps the app easy to build and easy to read top to bottom. The main pieces, roughly in file order:

- `Settings` reads and writes the user's preferences in the registry.
- `Native` holds the Win32 calls (hotkeys, window capture, dark title bars).
- `CaptureOverlay` is the full-screen overlay where you pick what to capture.
- `Theme` is the light and dark palette and the code that restyles open windows.
- The custom controls (`RoundButton`, `Switch`, `DropDown`, `Stepper`) paint themselves from `Theme`.
- `EditorForm` and `Canvas` are the editor. Annotations (`Stroke`, `Shape`, `TextAnn`) live in one list and are drawn by the same code for the screen and for the saved image.
- `MainForm` and `Program` are the main window, the tray icon and startup.

## Making a change

1. Open an issue first for anything big so we can agree on the approach.
2. Make your change in small commits with clear messages.
3. Run `build.cmd` and try your change in the app.
4. Open a pull request and fill in the template.

A few things we care about:

- Dark and light mode both have to work. Use `Theme` colors, never fixed ones, in anything the user sees.
- Nothing destructive happens without the user asking for it. Settings that change the system (like starting with Windows) are off by default and easy to undo.
- Keep it a single file with no third-party dependencies unless there is a very good reason.

## Reporting bugs

Use the bug report template and say which Windows version you are on and what you did. If a capture looks wrong, a screenshot of the result helps.

## Security

Please do not open a public issue for a security problem. See [SECURITY.md](SECURITY.md).

## License

By contributing you agree that your work is released under the [MIT License](LICENSE).
