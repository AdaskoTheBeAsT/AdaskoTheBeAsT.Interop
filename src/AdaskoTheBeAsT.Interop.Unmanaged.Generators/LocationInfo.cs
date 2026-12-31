using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Generators;

internal sealed record LocationInfo(
    string FilePath,
    TextSpan TextSpan,
    LinePositionSpan LineSpan)
{
    public static LocationInfo FromLocation(Location? location)
    {
        if (location is null || !location.IsInSource)
        {
            return new LocationInfo(string.Empty, default, default);
        }

        var mapped = location.GetLineSpan();
        return new LocationInfo(
            location.SourceTree?.FilePath ?? mapped.Path ?? string.Empty,
            location.SourceSpan,
            mapped.Span);
    }

    public Location ToLocation()
    {
        if (string.IsNullOrEmpty(FilePath) && TextSpan.IsEmpty && LineSpan == default)
        {
            return Location.None;
        }

        return Location.Create(FilePath, TextSpan, LineSpan);
    }
}
