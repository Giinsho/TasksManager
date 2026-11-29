using TasksManager.Domain.Common;

namespace TasksManager.Domain.Rules;

public static class ColorValidationRules
{
    public static bool IsValidHexColor(string? color)
    {
        if (color is null || color.Length != 7 || color[0] != '#')
        {
            return false;
        }

        for (var i = 1; i < 7; i++)
        {
            if (!char.IsAsciiHexDigit(color[i]))
            {
                return false;
            }
        }

        return true;
    }

    public static string ValidateHexColor(string? color, string fieldName = "Color")
    {
        if (!IsValidHexColor(color))
        {
            throw new DomainValidationException($"{fieldName} '{color}' must be a valid #RRGGBB hex color.");
        }

        return color!;
    }
}
