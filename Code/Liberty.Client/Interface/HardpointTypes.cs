namespace Liberty.Client.Interface;

public static class HardpointTypes
{
    public static HardpointType OfEquipment(ArchetypeId archetypeId, ref Archetype.Gun? gun, ref Archetype.ShieldGenerator? shield)
    {
        gun = null;
        shield = null;

        Archetype.Equipment? equipment = Archetype.GetEquipment(archetypeId);
        if (equipment == null)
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

    public static int GetCount()
    {
        return s_names.Length;
    }

    public static HardpointType Get(int index)
    {
        if (index >= 0 && index < GetCount())
            return s_names[index].Type;
        return HardpointType.None;
    }

    public static int GetGroup(HardpointType type)
    {
        switch (type)
        {
            case HardpointType.Torpedo:
            case HardpointType.TorpedoSpecial1:
                return 1;
            case HardpointType.TorpedoSpecial2:
                return 2;
            case HardpointType.MineDropper:
                return 3;
            case HardpointType.Turret:
            case HardpointType.TurretSpecial1:
            case HardpointType.TurretSpecial2:
            case HardpointType.TurretSpecial3:
            case HardpointType.TurretSpecial4:
            case HardpointType.TurretSpecial5:
            case HardpointType.TurretSpecial6:
            case HardpointType.TurretSpecial7:
            case HardpointType.TurretSpecial8:
            case HardpointType.TurretSpecial9:
            case HardpointType.TurretSpecial10:
                return 4;
            case HardpointType.CountermeasureDropper:
                return 5;
            case HardpointType.ShieldGenerator:
            case HardpointType.FighterShieldGenerator:
            case HardpointType.FighterShieldSpecial1:
            case HardpointType.FighterShieldSpecial2:
            case HardpointType.FighterShieldSpecial3:
            case HardpointType.FighterShieldSpecial4:
            case HardpointType.FighterShieldSpecial5:
            case HardpointType.FighterShieldSpecial6:
            case HardpointType.FighterShieldSpecial7:
            case HardpointType.FighterShieldSpecial8:
            case HardpointType.FighterShieldSpecial9:
            case HardpointType.FighterShieldSpecial10:
                return 6;
            case HardpointType.EliteShieldGenerator:
            case HardpointType.EliteShieldSpecial1:
            case HardpointType.EliteShieldSpecial2:
            case HardpointType.EliteShieldSpecial3:
            case HardpointType.EliteShieldSpecial4:
            case HardpointType.EliteShieldSpecial5:
            case HardpointType.EliteShieldSpecial6:
            case HardpointType.EliteShieldSpecial7:
            case HardpointType.EliteShieldSpecial8:
            case HardpointType.EliteShieldSpecial9:
            case HardpointType.EliteShieldSpecial10:
                return 7;
            case HardpointType.FreighterShieldGenerator:
            case HardpointType.FreighterShieldSpecial1:
            case HardpointType.FreighterShieldSpecial2:
            case HardpointType.FreighterShieldSpecial3:
            case HardpointType.FreighterShieldSpecial4:
            case HardpointType.FreighterShieldSpecial5:
            case HardpointType.FreighterShieldSpecial6:
            case HardpointType.FreighterShieldSpecial7:
            case HardpointType.FreighterShieldSpecial8:
            case HardpointType.FreighterShieldSpecial9:
            case HardpointType.FreighterShieldSpecial10:
                return 8;
            case HardpointType.Thruster:
                return 9;
            default:
                return 0;
        }
    }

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

    internal static bool IsShieldGenerator(HardpointType type)
    {
        return type == HardpointType.ShieldGenerator || type == HardpointType.FighterShieldGenerator || type == HardpointType.EliteShieldGenerator ||
            type == HardpointType.FreighterShieldGenerator;
    }

    internal static HardpointType OfGood(GoodId good, ref Archetype.Gun? gun, ref Archetype.ShieldGenerator? shield)
    {
        GoodInfo? goodInfo = GoodList.FindById(good);
        if (goodInfo != null)
            return OfEquipment(goodInfo.ArchetypeId, ref gun, ref shield);
        return HardpointType.None;
    }

    internal static HardpointKind GetKind(HardpointType type)
    {
        switch (type)
        {
            case HardpointType.Gun:
            case HardpointType.Torpedo:
            case HardpointType.MineDropper:
            case HardpointType.CountermeasureDropper:
            case HardpointType.Turret:
            case HardpointType.GunSpecial1:
            case HardpointType.GunSpecial2:
            case HardpointType.GunSpecial3:
            case HardpointType.GunSpecial4:
            case HardpointType.GunSpecial5:
            case HardpointType.GunSpecial6:
            case HardpointType.GunSpecial7:
            case HardpointType.GunSpecial8:
            case HardpointType.GunSpecial9:
            case HardpointType.GunSpecial10:
            case HardpointType.TurretSpecial1:
            case HardpointType.TurretSpecial2:
            case HardpointType.TurretSpecial3:
            case HardpointType.TurretSpecial4:
            case HardpointType.TurretSpecial5:
            case HardpointType.TurretSpecial6:
            case HardpointType.TurretSpecial7:
            case HardpointType.TurretSpecial8:
            case HardpointType.TurretSpecial9:
            case HardpointType.TurretSpecial10:
            case HardpointType.TorpedoSpecial2:
            case HardpointType.TorpedoSpecial1:
                return HardpointKind.Weapon;
            case HardpointType.ShieldGenerator:
            case HardpointType.FighterShieldGenerator:
            case HardpointType.EliteShieldGenerator:
            case HardpointType.FreighterShieldGenerator:
            case HardpointType.Thruster:
            case HardpointType.FighterShieldSpecial1:
            case HardpointType.FighterShieldSpecial2:
            case HardpointType.FighterShieldSpecial3:
            case HardpointType.FighterShieldSpecial4:
            case HardpointType.FighterShieldSpecial5:
            case HardpointType.FighterShieldSpecial6:
            case HardpointType.FighterShieldSpecial7:
            case HardpointType.FighterShieldSpecial8:
            case HardpointType.FighterShieldSpecial9:
            case HardpointType.FighterShieldSpecial10:
            case HardpointType.EliteShieldSpecial1:
            case HardpointType.EliteShieldSpecial2:
            case HardpointType.EliteShieldSpecial3:
            case HardpointType.EliteShieldSpecial4:
            case HardpointType.EliteShieldSpecial5:
            case HardpointType.EliteShieldSpecial6:
            case HardpointType.EliteShieldSpecial7:
            case HardpointType.EliteShieldSpecial8:
            case HardpointType.EliteShieldSpecial9:
            case HardpointType.EliteShieldSpecial10:
            case HardpointType.FreighterShieldSpecial1:
            case HardpointType.FreighterShieldSpecial2:
            case HardpointType.FreighterShieldSpecial3:
            case HardpointType.FreighterShieldSpecial4:
            case HardpointType.FreighterShieldSpecial5:
            case HardpointType.FreighterShieldSpecial6:
            case HardpointType.FreighterShieldSpecial7:
            case HardpointType.FreighterShieldSpecial8:
            case HardpointType.FreighterShieldSpecial9:
            case HardpointType.FreighterShieldSpecial10:
                return HardpointKind.Equipment;
            default:
                return HardpointKind.Other;
        }
    }
}
