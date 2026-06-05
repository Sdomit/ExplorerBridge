# ExplorerBridge Future Roadmap

## Standard Open/Save Dialog Support

Add safe support for common Windows Open and Save dialogs after the Explorer-only MVP is stable. Keep this separate from Explorer path sync so dialog automation can be tested and disabled independently.

## Safe Eject Support

Add explicit safe-eject actions only after strong device identity checks, clear confirmation UI, and robust failure handling. This is intentionally excluded from the MVP.

## Favorite Drives

Allow users to pin trusted external drives by stable metadata such as model, volume label, and drive letter, while handling letter changes gracefully.

## Favorite Paths

Add user-managed favorite folders separate from recent captured paths.

## Project-Aware Shortcuts

Support named project path groups for workflows where users jump between source, renders, assets, caches, and delivery folders.

## Blender, Resolve, And Adobe Workflow Support

Explore application-specific workflow helpers after file dialog support exists. The safety model should remain read-only for folder discovery and navigation unless the user explicitly enables a future write-capable feature.
