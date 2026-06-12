# ExplorerBridge Future Roadmap

## Implemented In The Current Feature Pass

- Editable hotkeys in Settings.
- Unified quick palette for drives, projects, favorites, recent paths, clipboard paths, and captured folders.
- Named project workspaces.
- Friendly drive aliases.
- Network path favorites.
- Individual recent/favorite path management and missing-path cleanup.
- Folder actions for terminal and code editor launches.
- Opt-in standard Open/Save dialog navigation.
- Drive connect/remove and low-space notifications.
- Diagnostics window.

## Blender, Resolve, And Adobe Workflow Support

Explore application-specific workflow helpers after file dialog support exists. The safety model should remain read-only for folder discovery and navigation unless the user explicitly enables a future write-capable feature.

Standard dialog navigation has now been exercised successfully with generic Windows dialogs, Chrome, Edge, and Photoshop. Blender appears close enough to benefit from light app-specific tuning, while DaVinci Resolve still looks like a true unsupported surface and should be treated as a workflow-profile candidate rather than pushed through broader generic automation.

## Workflow Profiles

Add optional app-aware presets for creative tools once standard dialog navigation has been exercised in real use. Presets should stay navigation-only unless a future setting explicitly enables write-capable actions.

Likely profile responsibilities:

- app-specific startup timing and foreground-window detection
- dialog title and control heuristics for creative-tool pickers
- per-app safety messaging when ExplorerBridge can navigate but cannot strongly verify the result
