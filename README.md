# ExplorerBridge

ExplorerBridge is a Windows-only productivity tray app for quickly opening external drives and moving between File Explorer folders.

## What It Does

- Shows connected external drives with `Ctrl + Alt + D`.
- Opens a unified quick palette with `Ctrl + Alt + Space` for drives, projects, favorites, recent paths, clipboard paths, and the last captured folder.
- Detects USB-connected fixed disks, so external SSDs and HDDs can appear even when Windows reports them as `Fixed`.
- Lets docked fixed drives be explicitly included when Windows reports a USB/SATA dock as an internal SATA disk.
- Captures the active File Explorer folder with `Ctrl + Alt + C`.
- Opens or navigates to the last captured folder with `Ctrl + Alt + V` or `Ctrl + G`.
- Pins favorite folders from the active File Explorer window.
- Pins favorite external drives in the drive launcher, sorts them first, and supports friendly drive aliases.
- Manages named project workspaces for groups of folders such as source, renders, assets, caches, and delivery.
- Optionally shows network path favorites and marks unavailable paths as missing/offline.
- Offers folder actions for copy path, open terminal here, and open in a configured code editor.
- Optionally navigates supported standard Windows Open/Save dialogs to a known folder.
- Shows diagnostics for hotkeys, settings/log paths, and live drive detection.
- Notifies when external drives are connected, removed, or below the configured free-space threshold.
- Includes an emergency force mode that asks Windows to force-dismount a volume before ejecting or unmounting it.
- Ejects external drives through the Windows shell eject flow.
- Unmounts and remounts drive-letter mount points through Windows `mountvol`.
- Lets shortcuts be edited, enabled, or disabled in Settings.
- Can register itself to start with Windows for the current user.
- Stores settings, favorites, recent paths, drive aliases, and project workspaces locally under `%AppData%\ExplorerBridge`.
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

Run automated tests:

```powershell
dotnet test ExplorerBridge.sln
```

`System.Management` is the only NuGet dependency. It is used because .NET 8 does not include WMI APIs in the base WPF template, and WMI is needed to map USB physical disks to mounted drive letters.

## Run

```powershell
dotnet run --project ExplorerBridge\ExplorerBridge.csproj
```

The app starts in the system tray and does not open a main window on startup.

## Publish

Create a portable Release build:

```powershell
.\publish-explorerbridge.ps1
```

The published app is written to `artifacts\ExplorerBridge-Release-win-x64`. Pass `-SelfContained` to include the .NET runtime in the output folder. The Settings window includes a Start with Windows option that registers or removes ExplorerBridge under the current user's Windows startup apps.

## Default Shortcuts

- `Ctrl + Alt + D`: show external drives
- `Ctrl + Alt + Space`: show quick palette
- `Ctrl + Alt + C`: capture active File Explorer folder
- `Ctrl + Alt + V`: open captured path
- `Ctrl + G`: quick jump to captured path

## Known Limitations

- Open/Save dialog support is opt-in and conservative. It targets standard Windows dialogs with writable path fields and reports unsupported dialogs instead of forcing automation. Generic Windows dialogs plus Chrome, Edge, and Photoshop have been exercised successfully; apps with heavily customized pickers such as DaVinci Resolve may still require future app-aware profiles.
- Emergency force mode can corrupt files if writes are still in progress, and Windows may still refuse force dismount/eject without administrator rights.
- Eject relies on the Windows shell. If Windows reports that the drive is busy, close open files and try again.
- Normal Unmount removes the drive-letter mount point and keeps a local record so ExplorerBridge can offer a Mount action later. Emergency force mode can ask Windows to force-dismount before unmount/eject, but that path is riskier and may require elevation.
- Drive type labels are best-effort based on WMI metadata and Windows drive information.
- Favorite external drives are matched by best-effort metadata such as model, volume label, drive letter, and root path.
- Some HDD docks expose inserted disks as SATA/internal instead of USB/external. Add those drive letters under Settings > Included fixed drives.
- Explorer path sync focuses on normal File Explorer windows; special shell locations such as This PC, Recycle Bin, Control Panel, and search results are rejected when they do not resolve to real folder paths.

## Local Data

- Settings: `%AppData%\ExplorerBridge\settings.json`
- Logs: `%AppData%\ExplorerBridge\logs`

Manual release checks live in [`docs/smoke-test-checklist.md`](docs/smoke-test-checklist.md).

ExplorerBridge does not index files, scan folder contents, move files, rename drives in Windows, format drives, or write to external drives. Drive actions are limited to Windows shell eject requests and reversible drive-letter mount point changes. Friendly drive aliases are local ExplorerBridge labels only.
