using ExplorerBridge.Models;

namespace ExplorerBridge.ViewModels;

public sealed class QuickPaletteItemViewModel
{
    public string Kind { get; init; } = string.Empty;

    public string Title { get; init; } = string.Empty;

    public string Subtitle { get; init; } = string.Empty;

    public string Path { get; init; } = string.Empty;

    public string Source { get; init; } = RecentPathSources.Manual;

    public string? ProjectId { get; init; }

    public bool IsFavoritePath { get; init; }

    public ExternalDriveInfo? Drive { get; init; }

    public bool IsDriveItem => Drive is not null;

    public string FavoriteActionText => Drive?.IsFavorite == true ? "Unpin" : "Pin";

    public string Badge => IsDriveItem ? Drive!.CategoryBadgeText : Kind;

    public string SearchText =>
        IsDriveItem
            ? $"{Kind} {Badge} {Title} {Subtitle} {Path} {Drive!.DetectedType} {Drive.Model} {Drive.FileSystem}"
            : $"{Kind} {Title} {Subtitle} {Path}";
}
