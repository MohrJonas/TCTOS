using Avalonia.Media;

namespace TCTOS.GUI.ViewModels;

public sealed class ColorItem
{
    private ColorItem(byte red, byte green, byte blue)
    {
        Red = red;
        Green = green;
        Blue = blue;
        Brush = new SolidColorBrush(Avalonia.Media.Color.FromRgb(red, green, blue));
    }

    public byte Red { get; }
    public byte Green { get; }
    public byte Blue { get; }
    public IBrush Brush { get; }
    public string Text => $"#{Red:X2}{Green:X2}{Blue:X2}";

    public static ColorItem FromRgb(byte red, byte green, byte blue) => new(red, green, blue);
}
