using System.Windows.Media;
using Nebo.Client.Core;
using SkiaSharp;

namespace Nebo.Client.Map;

/// <summary>Each package's colour as the controller picked it (<see cref="Package.Color"/>, from
/// <see cref="PackagePalette"/>): for maps (Skia) and panels (WPF).</summary>
public static class PackageColors
{
    private static readonly Dictionary<string, Brush> Brushes = PackagePalette.Colors.ToDictionary(c => c, c =>
    {
        var (r, g, b) = PackagePalette.Rgb(c);
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return (Brush)brush;
    }, StringComparer.OrdinalIgnoreCase);

    private static string HexOf(int number) =>
        number >= 1 && number <= PackageBook.Count ? AppState.Packages[number].Color : PackagePalette.Default(number);

    public static SKColor Sk(int number) => SkOf(HexOf(number));
    public static Brush Brush(int number) => BrushOf(HexOf(number));

    public static SKColor SkOf(string hex)
    {
        var (r, g, b) = PackagePalette.Rgb(PackagePalette.Normal(hex) ?? PackagePalette.Colors[0]);
        return new SKColor(r, g, b);
    }

    public static Brush BrushOf(string hex) => Brushes.TryGetValue(hex, out var b) ? b : Brushes[PackagePalette.Colors[0]];
}
