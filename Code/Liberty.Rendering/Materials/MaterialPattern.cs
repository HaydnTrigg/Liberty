using System;
using System.Text.RegularExpressions;

namespace Liberty.Rendering.Materials;

internal sealed class MaterialPattern
{
    private readonly Regex? _regex;

    public MaterialPattern(string pattern)
    {
        try
        {
            _regex = new Regex(pattern, RegexOptions.ECMAScript | RegexOptions.CultureInvariant);
        }
        catch (ArgumentException)
        {
            _regex = null;
        }
    }

    public bool Match(string? subject) => _regex != null && subject != null && _regex.IsMatch(subject);
}
