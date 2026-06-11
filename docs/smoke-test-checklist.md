# ExplorerBridge Smoke Test Checklist

Use this checklist before tagging a build or handing the app to a daily user. Run tests first:

```powershell
dotnet test ExplorerBridge.sln
```

## Launch And Tray

- Start the app with `run-explorerbridge.bat` or `dotnet run --project ExplorerBridge\ExplorerBridge.csproj`.
- Confirm no main window opens on startup.
- Start the app a second time and confirm ExplorerBridge keeps a single tray instance and re-activates the existing app instead of opening a duplicate process.
- Confirm the ExplorerBridge tray icon appears.
- Right-click the tray icon and confirm these menu items appear:
  - Show External Drives
  - Capture Current Explorer Path
  - Open Last Captured Path
  - Recent Paths
  - Settings
  - Exit
- Double-click the tray icon and confirm the drive launcher opens.
- Click Exit and confirm the tray icon disappears and the process exits.

## Hotkeys

- Press `Ctrl + Alt + D` and confirm the drive launcher opens.
- Press `Esc` in the launcher and confirm it closes.
- Open File Explorer to a normal folder such as `%USERPROFILE%\Documents`.
- Press `Ctrl + Alt + C` and confirm a captured-path toast appears.
- Press `Ctrl + Alt + V` and confirm Explorer opens or navigates to that folder.
- Press `Ctrl + G` and confirm quick jump opens the same folder.
- Start another app that owns one of the default hotkeys, then restart ExplorerBridge and confirm the conflict appears as a non-blocking notification.

## Drive Launcher

- Connect a USB flash drive, SD card, or external SSD/HDD.
- Open the launcher and confirm the drive appears with letter, label, type, file system, total size, and free space.
- Type part of the drive letter, label, or model into search and confirm filtering works.
- Select the drive and press `Enter`; confirm it opens.
- Reopen the launcher and click New; confirm a new Explorer window opens.
- Reopen the launcher and click Copy; confirm the root path is copied to the clipboard.
- Disconnect the drive and confirm the launcher refreshes after the Windows device-change notification.

## Drive Actions

- Connect a test external drive with no active file copy in progress.
- Open the launcher and click Unmount for that drive.
- Confirm the warning prompt appears and choose No; confirm no drive letter is removed.
- Click Unmount again, choose Yes, and confirm the drive letter disappears from File Explorer.
- Confirm the drive appears in the launcher's Unmounted Volumes section.
- Click Mount and confirm the drive letter returns, preferably with the original letter.
- Open a file from the external drive, then try Eject and confirm Windows refuses or reports the drive is busy.
- Close the open file, try Eject again, and confirm Windows safe-removal behavior is triggered.

## Force Drive Actions

- Turn on Settings > Emergency force drive actions.
- If ExplorerBridge is not already elevated, click Force Unmount or Force Eject and confirm Windows shows an administrator approval prompt.
- Deny the administrator prompt once and confirm ExplorerBridge reports that the action was canceled.
- Accept the administrator prompt and confirm Force Unmount removes the drive letter and adds the drive to Unmounted Volumes.
- Mount the drive again and confirm the letter returns.
- Accept the administrator prompt for Force Eject and confirm Windows receives the forced eject request.
- Turn force mode back off and confirm the normal Unmount and Eject button labels return.

## Recent Paths

- Capture at least two Explorer folders.
- Open the tray menu and confirm Recent Paths lists the newest folder first.
- Disconnect or delete a captured folder, then choose it from Recent Paths and confirm ExplorerBridge offers to remove the missing entry.
- Use Settings > Clear Recent Paths and confirm the tray Recent Paths menu becomes empty.

## Favorites

- Open File Explorer to a normal folder.
- Choose Add Active Folder to Favorites from the tray menu and confirm a pinned-folder toast appears.
- Open the tray menu and confirm the folder appears under Favorite Paths.
- Choose the favorite path and confirm it opens in Explorer.
- Delete or rename the folder, choose the favorite path again, and confirm ExplorerBridge offers to remove the missing favorite.
- Connect an external drive, open the drive launcher, click Pin, and confirm the drive moves ahead of non-favorite drives.
- Close and reopen the launcher and confirm the drive is still pinned.
- Click Unpin and confirm the drive returns to normal sorting after refresh/filtering.
- Use Settings > Clear Favorite Paths and Settings > Clear Favorite Drives and confirm the counts reset.

## Settings

- Toggle Enable drive launcher off, save, and confirm `Ctrl + Alt + D` shows a disabled notification instead of the launcher.
- Toggle Enable path sync off, save, and confirm capture/open hotkeys show disabled notifications.
- Toggle Show toast notifications off, save, perform an action, and confirm no toast appears.
- Toggle Open paths in a new Explorer window, save, and confirm path opening uses a new Explorer window.
- Toggle Start with Windows, save, sign out and back in or inspect the current-user Run registry key.

## Settings Recovery

- Exit ExplorerBridge.
- Back up `%AppData%\ExplorerBridge\settings.json`.
- Replace `settings.json` with invalid JSON.
- Start ExplorerBridge.
- Confirm defaults are restored and a timestamped `settings.bad-*.json` backup exists.
- Restore the original settings file if needed.

## Safety Checks

- Confirm ExplorerBridge never writes to, renames, deletes, formats, or scans contents of external drives.
- Confirm normal Unmount removes only a drive-letter mount point and does not use force dismount/offline behavior.
- Confirm force mode clearly warns about possible corruption and requires administrator approval when ExplorerBridge is not already elevated.
- Confirm special Explorer locations such as This PC, Recycle Bin, Control Panel, and search results are rejected when they do not resolve to a real folder path.
