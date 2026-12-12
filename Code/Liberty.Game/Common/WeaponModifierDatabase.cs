using System.Collections.Generic;

namespace Liberty.Game.Common;

public static class WeaponModifierDatabase
{
    public static void Load(string? fileName)
    {
        IniFileReader ini = new IniFileReader();
        if (!ini.Open(fileName))
        {
            GameLog.Error($"Failed to open WeaponMod file {fileName}.");
            return;
        }

        while (ini.ReadHeader())
        {
            if (!ini.IsHeader("WeaponType"))
            {
                continue;
            }
            SortedDictionary<uint, float>? modifiers = null;
            while (ini.ReadValue())
            {
                if (ini.IsValue("nickname"))
                {
                    uint weapon = NicknameId.Create(ini.GetValueString());
                    if (!s_weaponModifiers.TryGetValue(weapon, out modifiers))
                    {
                        modifiers = [];
                        s_weaponModifiers.Add(weapon, modifiers);
                    }
                }
                else if (ini.IsValue("shield_mod") && modifiers != null)
                {
                    uint shield = NicknameId.Create(ini.GetValueString(0));
                    modifiers.TryAdd(shield, ini.GetValueFloat(1));
                }
            }
        }
    }

    public static void Destroy()
    {
        s_weaponModifiers.Clear();
    }

    public static float GetModifier(in IdString weaponType, in IdString shieldType)
    {
        if (s_weaponModifiers.TryGetValue(weaponType.Id, out SortedDictionary<uint, float>? modifiers) && modifiers.TryGetValue(shieldType.Id, out float modifier))
        {
            return modifier;
        }
        return 1.0f;
    }

    public static SortedDictionary<uint, SortedDictionary<uint, float>> CensusWeaponModifiers()
    {
        return s_weaponModifiers;
    }

    internal static SortedDictionary<uint, SortedDictionary<uint, float>> s_weaponModifiers = [];
}
