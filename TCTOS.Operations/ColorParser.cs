using KnownColor = System.Drawing.KnownColor;
using TCTOS.Abstractions.Data;

namespace TCTOS.Operations;

public sealed record ColorParseResult(Color? Color, IReadOnlyList<string> Errors);

public static class ColorParser
{
    public static ColorParseResult Parse(string value)
    {
        if (Enum.TryParse<KnownColor>(value, true, out var knownColor))
        {
            var drawingColor = System.Drawing.Color.FromKnownColor(knownColor);
            return new ColorParseResult(new Color
            {
                Red = drawingColor.R,
                Green = drawingColor.G,
                Blue = drawingColor.B
            }, []);
        }

        var parts = value.Split(",", StringSplitOptions.TrimEntries);
        if (parts.Length != 3)
            return new ColorParseResult(null, [$"Got {parts.Length} color components, expected 3"]);

        var errors = new List<string>();
        if (!byte.TryParse(parts[0], out var redValue))
            errors.Add("Red has to be a number between 0 and 255");
        if (!byte.TryParse(parts[1], out var greenValue))
            errors.Add("Green has to be a number between 0 and 255");
        if (!byte.TryParse(parts[2], out var blueValue))
            errors.Add("Blue has to be a number between 0 and 255");

        return new ColorParseResult(new Color
        {
            Red = redValue,
            Green = greenValue,
            Blue = blueValue
        }, errors);
    }
}
