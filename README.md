# DeskTask

Windows desktop todo panel built with WPF and SQLite. It starts in the system tray, can stay on the desktop after Win+D, and keeps task data locally.

## Features

- Quick task entry, completion history, recurring tasks, deadlines, and scheduled reminders
- Cross-device task backup using JSON import/export
- Tray-only startup and optional startup shortcut in the installer
- Adjustable panel transparency and window locking/resizing

Task data is stored at `%LOCALAPPDATA%\DeskTask\desktask.db`.

## Build

Requires the .NET 10 SDK and Windows Desktop targeting pack.

```powershell
dotnet publish DeskTask\DeskTask.csproj -c Release -r win-x64 --self-contained true -o Installer\Payload
```

To build the Windows installer, compile `Installer\DeskTask.iss` with Inno Setup 6. The installer has an optional per-user startup task.
