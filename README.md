# ExplorerBridge

ExplorerBridge is a Windows-only productivity tray app for quickly opening external drives and moving between File Explorer folders.

## What It Does

- Shows connected external drives with `Ctrl + Alt + D`.
- Detects USB-connected fixed disks, so external SSDs and HDDs can appear even when Windows reports them as `Fixed`.
- Captures the active File Explorer folder with `Ctrl + Alt + C`.
- Opens or navigates to the last captured folder with `Ctrl + Alt + V` or `Ctrl + G`.
- Stores settings and recent paths locally under `%AppData%\ExplorerBridge`.
- Runs as a normal user and avoids destructive drive or file operations.

## Build

Requirements:

- Windows
- .NET SDK 8 or newer
- .NET 8 Windows Desktop runtime

Build:

```powershell
dotnet build ExplorerBridge.sln
```

`System.Management` is the only NuGet dependency. It is used because .NET 8 does not include WMI APIs in the base WPF template, and WMI is needed to map USB physical disks to mounted drive letters.

## Run

```powershell
dotnet run --project ExplorerBridge\ExplorerBridge.csproj
```

The app starts in the system tray and does not open a main window on startup.

## Default Shortcuts

- `Ctrl + Alt + D`: show external drives
- `Ctrl + Alt + C`: capture active File Explorer folder
- `Ctrl + Alt + V`: open captured path
- `Ctrl + G`: quick jump to captured path

## Known Limitations

- Hotkey editing is modeled in settings but read-only in the MVP UI.
- Standard Open/Save file dialog support is intentionally not implemented yet.
- Safe eject is not implemented.
- Drive type labels are best-effort based on WMI metadata and Windows drive information.
- Explorer path sync focuses on normal File Explorer windows; special shell locations such as This PC, Recycle Bin, Control Panel, and search results are rejected when they do not resolve to real folder paths.

## Local Data

- Settings: `%AppData%\ExplorerBridge\settings.json`
- Logs: `%AppData%\ExplorerBridge\logs`

ExplorerBridge does not index files, scan folder contents, move files, rename drives, eject drives, format drives, or write to external drives.
