# ExplorerBridge Architecture

## Drive Detection Logic

`ExternalDriveService` combines WMI, Windows Storage disk metadata, and `DriveInfo`.

The WMI path is:

1. `Win32_DiskDrive`
2. related `Win32_DiskPartition`
3. related `Win32_LogicalDisk`

The service treats a disk as external when metadata indicates USB or SD attachment through fields such as `InterfaceType`, `PNPDeviceID`, `MediaType`, `Model`, `MSFT_Disk.BusType`, or WMI media type. This catches external SSDs and HDDs that Windows reports as `DriveType.Fixed`.

Some drive docks expose the inserted disk as SATA/internal even though the enclosure is physically external. ExplorerBridge keeps those hidden by default, but Settings can store explicit fixed-drive letter includes such as `E:`. Included fixed drives are normalized to `D:` through `Z:` and are still validated as live folders before opening.

After WMI mapping, `DriveInfo` supplies mounted-drive details:

- drive letter
- volume label
- file system
- total size
- free space
- readiness
- Windows drive type

Network drives, drives without letters, disconnected drives, empty card reader slots, and non-ready drives are skipped. Removable ready drives are included as a fallback for USB keys and mounted SD cards.

## Explorer Path Detection Logic

`ExplorerPathService` uses Shell COM automation through `Shell.Application`.

The service compares the foreground window handle to entries returned by `Shell.Application.Windows()`. For the active Explorer window, it tries:

1. `Document.Folder.Self.Path`
2. `LocationURL` converted from a `file:` URI

Only real folders accepted by `Directory.Exists` are captured. Special shell namespaces such as This PC, Recycle Bin, Control Panel, libraries without a filesystem path, and search results are rejected with a clear warning.

Opening a path first tries to navigate the active Explorer window when the setting allows it. If there is no active Explorer window, or navigation fails, ExplorerBridge opens a new Explorer window.

## Hotkey System

`HotkeyService` creates a hidden WPF message sink and uses `RegisterHotKey` from `user32.dll`.

Registered defaults:

- `Ctrl + Alt + D`
- `Ctrl + Alt + Space`
- `Ctrl + Alt + C`
- `Ctrl + Alt + V`
- `Ctrl + G`

Hotkeys are editable in Settings. They are unregistered on exit and re-registered after settings are saved. Registration results are logged, surfaced as non-blocking notifications, and exposed in Diagnostics.

## Tray App

`TrayService` uses `System.Windows.Forms.NotifyIcon` inside the WPF app. The tray menu exposes the MVP workflows:

- show external drives
- quick palette
- capture current Explorer path
- open last captured path
- project workspaces
- diagnostics
- recent paths
- settings
- exit

The app sets WPF shutdown mode to explicit shutdown so it can run without showing a main window.

## Settings And Recent Paths

`SettingsService` stores JSON at `%AppData%\ExplorerBridge\settings.json`. If the settings file is corrupt, it is copied to a timestamped `.bad` file and replaced with defaults.

`RecentPathService` stores recent path metadata in the settings file. It stores paths, last-used timestamps, source labels, and checks existence dynamically when displaying the tray menu. Network paths are hidden unless the Show network paths setting is enabled.

`FavoriteService` stores user-pinned folder paths and external drive identities in the same settings file. Favorite paths are opened from the tray menu and can be added from the active File Explorer folder. Favorite drives are pinned from the drive launcher, sorted before other drives, can have local aliases, and are matched by best-effort metadata: model and volume label first, then root path or drive letter fallback.

## Quick Palette And Projects

`QuickPaletteViewModel` builds a searchable in-memory list from:

- connected external drives
- favorite paths
- recent paths
- project workspace paths
- the last captured path
- a valid folder path on the clipboard

Palette actions route through the existing Explorer path service for opening/navigation, `PathActionService` for terminal and code editor launches, and `RecentPathService` for history updates.

`ProjectWorkspaceService` stores named folder groups in settings. It supports adding/removing workspaces, adding/removing paths, cleaning missing paths, and marking a workspace as used when its paths are launched.

## Dialog Path Support

`DialogPathService` is opt-in and separate from Explorer path sync. It validates that the foreground window looks like a standard Windows Open/Save/select dialog, finds a writable UI Automation edit field, sets the target folder path, and presses Enter. Unsupported dialogs return a recoverable message instead of falling back to broad keystroke automation.

Real-world smoke coverage has been strongest with generic Windows dialogs plus Chrome, Edge, and Photoshop. Blender accepted navigation in testing but exposed weaker post-navigation evidence, while DaVinci Resolve still appears to use an unsupported dialog surface that will likely need app-aware workflow profiles instead of broader generic automation.

## Diagnostics

`DiagnosticsViewModel` gathers settings/log locations, feature toggles, hotkey registration results, and a live external-drive scan. It can open the log folder or copy a plain-text summary.

## Startup Registration

`StartupService` writes or removes a current-user `ExplorerBridge` value under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`. It stores the quoted `ExplorerBridge.exe` path and does not require administrator privileges.

## Drive Actions

`DriveActionService` handles user-confirmed Eject, Unmount, and Mount actions from the drive launcher.

Eject uses the Windows shell `Eject` verb for the selected drive. This delegates safety checks to Windows and returns a request result rather than forcefully removing a device.

Unmount resolves the selected drive-letter mount point to its volume GUID with `GetVolumeNameForVolumeMountPoint`, then runs `mountvol <drive>:\ /d` to remove only the drive-letter mount point. ExplorerBridge stores the volume GUID, preferred drive letter, label, file system, and model in settings so the launcher can show an Unmounted Volumes section.

Emergency force mode is opt-in. When enabled, eject and unmount first run PowerShell `Dismount-Volume -Force` for the selected drive letter, then continue through the normal shell eject or `mountvol /d` path. This is logged and still user-confirmed because force dismount can corrupt files if writes are active. Windows may require elevated rights or still refuse removal.

Mount runs `mountvol <drive>:\ <volume-guid>` for a stored unmounted volume. It prefers the original drive letter and falls back to the first available letter from `D:` through `Z:`. Mounted records are removed after a successful mount and are pruned if the volume is already mounted during a refresh.

## Safety Model

ExplorerBridge performs metadata reads, folder-opening operations, Windows shell eject requests, and reversible drive-letter mount point changes.

It does not:

- scan folder contents
- index files
- move files
- copy files
- delete files
- rename drives
- format drives
- write to external drives

Drive actions are opt-in and confirmed in the UI. Eject is delegated to Windows shell safe-removal behavior. Unmount/mount changes only drive-letter mount points and does not use `mountvol /p` or take disks offline. Force mode is disabled by default and uses Windows force dismount only after explicit user confirmation. Friendly drive aliases are local labels and do not rename volumes in Windows.

The app runs as a normal user and treats missing drives, disconnected paths, inaccessible shell locations, and hotkey conflicts as recoverable conditions.
