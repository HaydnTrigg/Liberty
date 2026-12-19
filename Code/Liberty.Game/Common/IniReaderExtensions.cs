using Liberty.Files.Ini;

namespace Liberty.Game.Common;

public static class IniReaderExtensions
{
    public static Vector GetVector(this IniReader ini) => new(ini.GetFloat(0), ini.GetFloat(1), ini.GetFloat(2));

    public static double GetNumber(this IniReader ini, uint index) => ini.GetFloat(index);
}
