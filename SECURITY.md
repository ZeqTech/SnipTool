# Security policy

SnipTool captures whatever is on your screen, so reports about leaks or unexpected behavior matter.

## Reporting a problem

Please do not open a public issue. On the repository, go to Security, then Report a vulnerability, and describe what you found, how to reproduce it, and your Windows version. A maintainer will reply as soon as they can.

## Supported versions

Only the latest release gets fixes.

## What the app does and does not do

- It does not use the network. It makes no connections of its own.
- It writes snips only where you tell it to: the clipboard, a file you save, or the auto-save folder you chose.
- Its settings are stored for the current user in `HKEY_CURRENT_USER\Software\SnipToolRebuild`. The only other registry entry it can create is the optional "Start with Windows" value under `HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run`, and only when you switch that on.
- Releases are not code-signed yet. Download only from the project's GitHub Releases page and compare the `.sha256` file if you want to verify it.
