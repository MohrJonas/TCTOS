using Avalonia.Media;

namespace TCTOS.GUI.ViewModels;

public sealed class FeatureChipItem
{
    public FeatureChipItem(string name)
    {
        Name = name;

        var (r, g, b) = HslToRgb(StableHue(name), 0.55, 0.55);
        Background = new SolidColorBrush(Color.FromRgb(r, g, b));
        Foreground = RelativeLuminance(r, g, b) > 0.179 ? Brushes.Black : Brushes.White;
    }

    public string Name { get; }
    public IBrush Background { get; }
    public IBrush Foreground { get; }

    // FNV-1a rather than string.GetHashCode, which changes between processes.
    private static double StableHue(string name)
    {
        uint hash = 2166136261;
        foreach (var c in name)
        {
            hash ^= c;
            hash *= 16777619;
        }

        return hash % 360;
    }

    private static (byte R, byte G, byte B) HslToRgb(double hue, double saturation, double lightness)
    {
        var chroma = (1 - Math.Abs(2 * lightness - 1)) * saturation;
        var x = chroma * (1 - Math.Abs(hue / 60 % 2 - 1));
        var m = lightness - chroma / 2;

        var (r, g, b) = (hue / 60) switch
        {
            < 1 => (chroma, x, 0.0),
            < 2 => (x, chroma, 0.0),
            < 3 => (0.0, chroma, x),
            < 4 => (0.0, x, chroma),
            < 5 => (x, 0.0, chroma),
            _ => (chroma, 0.0, x),
        };

        return (ToByte(r + m), ToByte(g + m), ToByte(b + m));
    }

    private static byte ToByte(double value) =>
        (byte)Math.Round(Math.Clamp(value, 0, 1) * 255);

    private static double RelativeLuminance(byte r, byte g, byte b)
    {
        static double Linear(byte channel)
        {
            var c = channel / 255.0;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Linear(r) + 0.7152 * Linear(g) + 0.0722 * Linear(b);
    }
}
