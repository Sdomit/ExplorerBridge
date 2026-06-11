using System;
using System.Globalization;
using System.Windows.Data;
using FontAwesome.Sharp;

namespace ExplorerBridge.Utilities;

public sealed class QuickPaletteKindIconConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var kind = value as string ?? string.Empty;
        return kind switch
        {
            "Captured" => IconChar.FolderOpen,
            "Clipboard" => IconChar.Clipboard,
            "Favorite" => IconChar.Star,
            "Pinned Drive" => IconChar.Thumbtack,
            "Drive" => IconChar.HardDrive,
            "Project" => IconChar.FolderTree,
            "Recent" => IconChar.ClockRotateLeft,
            _ => IconChar.Folder
        };
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
