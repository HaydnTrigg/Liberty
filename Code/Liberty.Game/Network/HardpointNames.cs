using System.Collections.Immutable;

namespace Liberty.Game.Network;

public static class HardpointNames
{
    public static uint IdOf(string? name)
    {
        for (uint nameIndex = 0; nameIndex < s_count; nameIndex++)
        {
            if (s_names[(int)nameIndex] == name)
            {
                return nameIndex + 1;
            }
        }
        return 0;
    }

    public static string? NameOf(uint id)
    {
        if (id == 0 || id > s_count)
        {
            return null;
        }
        return s_names[(int)(id - 1)];
    }

    internal static readonly ImmutableArray<string?> s_names =
    [
        "HpCM01",
        "HpCargo01",
        "HpCargo02",
        "HpContrail01",
        "HpContrail02",
        "HpDockLight01",
        "HpDockLight02",
        "HpDockLight03",
        "HpHeadlight",
        "HpMine01",
        "HpRunningLight01",
        "HpRunningLight02",
        "HpRunningLight03",
        "HpRunningLight04",
        "HpRunningLight05",
        "HpRunningLight06",
        "HpRunningLight07",
        "HpRunningLight10",
        "HpRunningLight11",
        "HpRunningLight12",
        "HpRunningLight13",
        "HpShield01",
        "HpThruster01",
        "HpTurret01",
        "HpTurret02",
        "HpTurret03",
        "HpTurret04",
        "HpTurret05",
        "HpTurret06",
        "HpTurret07",
        "HpTurret08",
        "HpTurret09",
        "HpTurret_U1_01",
        "HpTurret_U1_02",
        "HpTurret_U1_03",
        "HpTurret_U1_04",
        "HpTurret_U1_05",
        "HpTurret_U3_01",
        "HpWeapon01",
        "HpWeapon02",
        "HpWeapon03",
        "HpWeapon04",
    ];

    internal static readonly uint s_count = (uint)s_names.Length;
}
