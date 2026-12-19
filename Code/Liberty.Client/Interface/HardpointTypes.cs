namespace Liberty.Client.Interface;

public static class HardpointTypes
{
    public static HardpointType OfEquipment(ArchetypeId archetypeId, ref Archetype.Gun? gun, ref Archetype.ShieldGenerator? shield)
    {
        gun = null;
        shield = null;

        if (Archetype.GetEquipment(archetypeId) is not { } equipment)
            return HardpointType.None;

        HardpointType type = equipment.GetHardpointType();
        if (type == HardpointType.None)
            return HardpointType.Cargo;
        if (type == HardpointType.Gun || type == HardpointType.Turret || type == HardpointType.Torpedo)
            type = HardpointType.Gun;
        if (type == HardpointType.Gun)
            gun = (Archetype.Gun)equipment;
        else if (IsShieldGenerator(type) && equipment.GetClassType() == Archetype.ClassType.ShieldGenerator)
            shield = (Archetype.ShieldGenerator)equipment;
        return type;
    }

    public static int GetCount() => s_names.Length;

    public static HardpointType Get(int index)
    {
        if (index >= 0 && index < GetCount())
            return s_names[index].Type;
        return HardpointType.None;
    }

    public static int GetGroup(HardpointType type) => type switch
    {
        HardpointType.Torpedo or HardpointType.TorpedoSpecial1 => 1,
        HardpointType.TorpedoSpecial2 => 2,
        HardpointType.MineDropper => 3,
        HardpointType.Turret or HardpointType.TurretSpecial1 or HardpointType.TurretSpecial2 or HardpointType.TurretSpecial3 or HardpointType.TurretSpecial4 or HardpointType.TurretSpecial5 or HardpointType.TurretSpecial6 or HardpointType.TurretSpecial7 or HardpointType.TurretSpecial8 or HardpointType.TurretSpecial9 or HardpointType.TurretSpecial10 => 4,
        HardpointType.CountermeasureDropper => 5,
        HardpointType.ShieldGenerator or HardpointType.FighterShieldGenerator or HardpointType.FighterShieldSpecial1 or HardpointType.FighterShieldSpecial2 or HardpointType.FighterShieldSpecial3 or HardpointType.FighterShieldSpecial4 or HardpointType.FighterShieldSpecial5 or HardpointType.FighterShieldSpecial6 or HardpointType.FighterShieldSpecial7 or HardpointType.FighterShieldSpecial8 or HardpointType.FighterShieldSpecial9 or HardpointType.FighterShieldSpecial10 => 6,
        HardpointType.EliteShieldGenerator or HardpointType.EliteShieldSpecial1 or HardpointType.EliteShieldSpecial2 or HardpointType.EliteShieldSpecial3 or HardpointType.EliteShieldSpecial4 or HardpointType.EliteShieldSpecial5 or HardpointType.EliteShieldSpecial6 or HardpointType.EliteShieldSpecial7 or HardpointType.EliteShieldSpecial8 or HardpointType.EliteShieldSpecial9 or HardpointType.EliteShieldSpecial10 => 7,
        HardpointType.FreighterShieldGenerator or HardpointType.FreighterShieldSpecial1 or HardpointType.FreighterShieldSpecial2 or HardpointType.FreighterShieldSpecial3 or HardpointType.FreighterShieldSpecial4 or HardpointType.FreighterShieldSpecial5 or HardpointType.FreighterShieldSpecial6 or HardpointType.FreighterShieldSpecial7 or HardpointType.FreighterShieldSpecial8 or HardpointType.FreighterShieldSpecial9 or HardpointType.FreighterShieldSpecial10 => 8,
        HardpointType.Thruster => 9,
        _ => 0,
    };

    public static bool Fits(Archetype.Gun gun, HardpointType type)
    {
        int count = gun.GetHardpointTypeCount();
        for (int typeIndex = 0; typeIndex < count; typeIndex++)
        {
            if (type == gun.GetHardpointTypeByIndex(typeIndex))
                return true;
        }
        return false;
    }

    public static bool Fits(Archetype.ShieldGenerator shieldGenerator, HardpointType type)
    {
        int count = shieldGenerator.GetHardpointTypeCount();
        for (int typeIndex = 0; typeIndex < count; typeIndex++)
        {
            if (type == shieldGenerator.GetHardpointTypeByIndex(typeIndex))
                return true;
        }
        return false;
    }

    internal static readonly HardpointTypeName[] s_names =
    {
        new() { Type = HardpointType.GunSpecial1, Ids = (StringId)1525 },
        new() { Type = HardpointType.GunSpecial2, Ids = (StringId)1526 },
        new() { Type = HardpointType.GunSpecial3, Ids = (StringId)1527 },
        new() { Type = HardpointType.GunSpecial4, Ids = (StringId)1528 },
        new() { Type = HardpointType.GunSpecial5, Ids = (StringId)1529 },
        new() { Type = HardpointType.GunSpecial6, Ids = (StringId)1530 },
        new() { Type = HardpointType.GunSpecial7, Ids = (StringId)1531 },
        new() { Type = HardpointType.GunSpecial8, Ids = (StringId)1532 },
        new() { Type = HardpointType.GunSpecial9, Ids = (StringId)1533 },
        new() { Type = HardpointType.GunSpecial10, Ids = (StringId)1534 },
        new() { Type = HardpointType.Turret, Ids = (StringId)1524 },
        new() { Type = HardpointType.TurretSpecial1, Ids = (StringId)1731 },
        new() { Type = HardpointType.TurretSpecial2, Ids = (StringId)1732 },
        new() { Type = HardpointType.TurretSpecial3, Ids = (StringId)1733 },
        new() { Type = HardpointType.TurretSpecial4, Ids = (StringId)1734 },
        new() { Type = HardpointType.TurretSpecial5, Ids = (StringId)1735 },
        new() { Type = HardpointType.TurretSpecial6, Ids = (StringId)1736 },
        new() { Type = HardpointType.TurretSpecial7, Ids = (StringId)1737 },
        new() { Type = HardpointType.TurretSpecial8, Ids = (StringId)1738 },
        new() { Type = HardpointType.TurretSpecial9, Ids = (StringId)1739 },
        new() { Type = HardpointType.TurretSpecial10, Ids = (StringId)1740 },
        new() { Type = HardpointType.Torpedo, Ids = (StringId)1521 },
        new() { Type = HardpointType.TorpedoSpecial1, Ids = (StringId)1741 },
        new() { Type = HardpointType.TorpedoSpecial2, Ids = (StringId)1742 },
        new() { Type = HardpointType.MineDropper, Ids = (StringId)1522 },
        new() { Type = HardpointType.CountermeasureDropper, Ids = (StringId)1523 },
        new() { Type = HardpointType.FighterShieldSpecial1, Ids = (StringId)1700 },
        new() { Type = HardpointType.FighterShieldSpecial2, Ids = (StringId)1701 },
        new() { Type = HardpointType.FighterShieldSpecial3, Ids = (StringId)1702 },
        new() { Type = HardpointType.FighterShieldSpecial4, Ids = (StringId)1704 },
        new() { Type = HardpointType.FighterShieldSpecial5, Ids = (StringId)1705 },
        new() { Type = HardpointType.FighterShieldSpecial6, Ids = (StringId)1706 },
        new() { Type = HardpointType.FighterShieldSpecial7, Ids = (StringId)1707 },
        new() { Type = HardpointType.FighterShieldSpecial8, Ids = (StringId)1708 },
        new() { Type = HardpointType.FighterShieldSpecial9, Ids = (StringId)1709 },
        new() { Type = HardpointType.FighterShieldSpecial10, Ids = (StringId)1710 },
        new() { Type = HardpointType.FighterShieldGenerator, Ids = (StringId)1517 },
        new() { Type = HardpointType.EliteShieldSpecial1, Ids = (StringId)1711 },
        new() { Type = HardpointType.EliteShieldSpecial2, Ids = (StringId)1712 },
        new() { Type = HardpointType.EliteShieldSpecial3, Ids = (StringId)1713 },
        new() { Type = HardpointType.EliteShieldSpecial4, Ids = (StringId)1714 },
        new() { Type = HardpointType.EliteShieldSpecial5, Ids = (StringId)1715 },
        new() { Type = HardpointType.EliteShieldSpecial6, Ids = (StringId)1716 },
        new() { Type = HardpointType.EliteShieldSpecial7, Ids = (StringId)1717 },
        new() { Type = HardpointType.EliteShieldSpecial8, Ids = (StringId)1718 },
        new() { Type = HardpointType.EliteShieldSpecial9, Ids = (StringId)1719 },
        new() { Type = HardpointType.EliteShieldSpecial10, Ids = (StringId)1720 },
        new() { Type = HardpointType.EliteShieldGenerator, Ids = (StringId)1518 },
        new() { Type = HardpointType.FreighterShieldSpecial1, Ids = (StringId)1721 },
        new() { Type = HardpointType.FreighterShieldSpecial2, Ids = (StringId)1722 },
        new() { Type = HardpointType.FreighterShieldSpecial3, Ids = (StringId)1723 },
        new() { Type = HardpointType.FreighterShieldSpecial4, Ids = (StringId)1724 },
        new() { Type = HardpointType.FreighterShieldSpecial5, Ids = (StringId)1725 },
        new() { Type = HardpointType.FreighterShieldSpecial6, Ids = (StringId)1726 },
        new() { Type = HardpointType.FreighterShieldSpecial7, Ids = (StringId)1727 },
        new() { Type = HardpointType.FreighterShieldSpecial8, Ids = (StringId)1728 },
        new() { Type = HardpointType.FreighterShieldSpecial9, Ids = (StringId)1729 },
        new() { Type = HardpointType.FreighterShieldSpecial10, Ids = (StringId)1730 },
        new() { Type = HardpointType.FreighterShieldGenerator, Ids = (StringId)1519 },
        new() { Type = HardpointType.Thruster, Ids = (StringId)1520 }
    };

    internal static bool IsShieldGenerator(HardpointType type) =>
        type == HardpointType.ShieldGenerator || type == HardpointType.FighterShieldGenerator || type == HardpointType.EliteShieldGenerator ||
            type == HardpointType.FreighterShieldGenerator;

    internal static HardpointType OfGood(GoodId good, ref Archetype.Gun? gun, ref Archetype.ShieldGenerator? shield)
    {
        if (GoodList.FindById(good) is { } goodInfo)
            return OfEquipment(goodInfo.ArchetypeId, ref gun, ref shield);
        return HardpointType.None;
    }

    internal static HardpointKind GetKind(HardpointType type) => type switch
    {
        HardpointType.Gun or HardpointType.Torpedo or HardpointType.MineDropper or HardpointType.CountermeasureDropper or HardpointType.Turret or HardpointType.GunSpecial1 or HardpointType.GunSpecial2 or HardpointType.GunSpecial3 or HardpointType.GunSpecial4 or HardpointType.GunSpecial5 or HardpointType.GunSpecial6 or HardpointType.GunSpecial7 or HardpointType.GunSpecial8 or HardpointType.GunSpecial9 or HardpointType.GunSpecial10 or HardpointType.TurretSpecial1 or HardpointType.TurretSpecial2 or HardpointType.TurretSpecial3 or HardpointType.TurretSpecial4 or HardpointType.TurretSpecial5 or HardpointType.TurretSpecial6 or HardpointType.TurretSpecial7 or HardpointType.TurretSpecial8 or HardpointType.TurretSpecial9 or HardpointType.TurretSpecial10 or HardpointType.TorpedoSpecial2 or HardpointType.TorpedoSpecial1 => HardpointKind.Weapon,
        HardpointType.ShieldGenerator or HardpointType.FighterShieldGenerator or HardpointType.EliteShieldGenerator or HardpointType.FreighterShieldGenerator or HardpointType.Thruster or HardpointType.FighterShieldSpecial1 or HardpointType.FighterShieldSpecial2 or HardpointType.FighterShieldSpecial3 or HardpointType.FighterShieldSpecial4 or HardpointType.FighterShieldSpecial5 or HardpointType.FighterShieldSpecial6 or HardpointType.FighterShieldSpecial7 or HardpointType.FighterShieldSpecial8 or HardpointType.FighterShieldSpecial9 or HardpointType.FighterShieldSpecial10 or HardpointType.EliteShieldSpecial1 or HardpointType.EliteShieldSpecial2 or HardpointType.EliteShieldSpecial3 or HardpointType.EliteShieldSpecial4 or HardpointType.EliteShieldSpecial5 or HardpointType.EliteShieldSpecial6 or HardpointType.EliteShieldSpecial7 or HardpointType.EliteShieldSpecial8 or HardpointType.EliteShieldSpecial9 or HardpointType.EliteShieldSpecial10 or HardpointType.FreighterShieldSpecial1 or HardpointType.FreighterShieldSpecial2 or HardpointType.FreighterShieldSpecial3 or HardpointType.FreighterShieldSpecial4 or HardpointType.FreighterShieldSpecial5 or HardpointType.FreighterShieldSpecial6 or HardpointType.FreighterShieldSpecial7 or HardpointType.FreighterShieldSpecial8 or HardpointType.FreighterShieldSpecial9 or HardpointType.FreighterShieldSpecial10 => HardpointKind.Equipment,
        _ => HardpointKind.Other,
    };
}
