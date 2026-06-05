# ExplorerBridge Architecture

## Drive Detection Logic

`ExternalDriveService` combines WMI and `DriveInfo`.

The WMI path is:

1. `Win32_DiskDrive`
2. related `Win32_DiskPartition`
3. related `Win32_LogicalDisk`

The service treats a disk as external when metadata indicates USB or SD attachment through fields such as `InterfaceType`, `PNPDeviceID`, `MediaType`, and `Model`. This catches external SSDs and HDDs that Windows reports as `DriveType.Fixed`.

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
- `Ctrl + Alt + C`
- `Ctrl + Alt + V`
- `Ctrl + G`

Hotkeys are unregistered on exit and re-registered after settings are saved. Registration failures are logged and surfaced as non-blocking notifications.

## Tray App

`TrayService` uses `System.Windows.Forms.NotifyIcon` inside the WPF app. The tray menu exposes the MVP workflows:

- show external drives
- capture current Explorer path
- open last captured path
- recent paths
- settings
- exit

The app sets WPF shutdown mode to explicit shutdown so it can run without showing a main window.

## Settings And Recent Paths

`SettingsService` stores JSON at `%AppData%\ExplorerBridge\settings.json`. If the settings file is corrupt, it is copied to a timestamped `.bad` file and replaced with defaults.

`RecentPathService` stores recent path metadata in the settings file. It stores paths, last-used timestamps, source labels, and checks existence dynamically when displaying the tray menu.

## Safety Model

ExplorerBridge only performs metadata reads and folder-opening operations.

It does not:

- scan folder contents
- index files
- move files
- copy files
- delete files
- rename drives
- eject drives
- format drives
- write to external drives

The app runs as a normal user and treats missing drives, disconnected paths, inaccessible shell locations, and hotkey conflicts as recoverable conditions.

## Future Dialog Support

The MVP intentionally avoids full Listary-style Open/Save dialog handling. Future support should live behind a small interface that can detect a standard dialog, validate a target folder, and navigate only when the dialog exposes a safe Windows-supported path control.
