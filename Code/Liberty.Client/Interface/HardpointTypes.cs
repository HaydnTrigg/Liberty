namespace Liberty.Client.Interface;

public static class HardpointTypes
{
    public static int OfEquipment(uint archetypeId, ref Archetype.Gun? gun, ref Archetype.ShieldGenerator? shield)
    {
        gun = null;
        shield = null;

        Archetype.Equipment? equipment = Archetype.GetEquipment(archetypeId);
        if (equipment == null)
            return 0;

        int type = (int)equipment.GetHardpointType();
        if (type == (int)HardpointType.None)
            return (int)HardpointType.Cargo;
        if (type == (int)HardpointType.Gun || type == (int)HardpointType.Turret || type == (int)HardpointType.Torpedo)
            type = (int)HardpointType.Gun;
        if (type == (int)HardpointType.Gun)
            gun = (Archetype.Gun)equipment;
        else if (IsShieldGenerator(type) && equipment.GetClassType() == Archetype.ClassType.ShieldGenerator)
            shield = (Archetype.ShieldGenerator)equipment;
        return type;
    }

    public static int GetCount()
    {
        return s_names.Length;
    }

    public static int Get(int index)
    {
        if (index >= 0 && index < GetCount())
            return s_names[index].Type;
        return 0;
    }

    public static int GetGroup(int type)
    {
        switch ((HardpointType)type)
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

    public static bool Fits(Archetype.Gun? gun, int type)
    {
        int count = gun!.GetHardpointTypeCount();
        for (int typeIndex = 0; typeIndex < count; typeIndex++)
        {
            if (type == (int)gun.GetHardpointTypeByIndex(typeIndex))
                return true;
        }
        return false;
    }

    public static bool Fits(Archetype.ShieldGenerator? shieldGenerator, int type)
    {
        int count = shieldGenerator!.GetHardpointTypeCount();
        for (int typeIndex = 0; typeIndex < count; typeIndex++)
        {
            if (type == (int)shieldGenerator.GetHardpointTypeByIndex(typeIndex))
                return true;
        }
        return false;
    }

    internal static readonly HardpointTypeName[] s_names =
    {
        new() { Type = (int)HardpointType.GunSpecial1, Ids = 1525 },
        new() { Type = (int)HardpointType.GunSpecial2, Ids = 1526 },
        new() { Type = (int)HardpointType.GunSpecial3, Ids = 1527 },
        new() { Type = (int)HardpointType.GunSpecial4, Ids = 1528 },
        new() { Type = (int)HardpointType.GunSpecial5, Ids = 1529 },
        new() { Type = (int)HardpointType.GunSpecial6, Ids = 1530 },
        new() { Type = (int)HardpointType.GunSpecial7, Ids = 1531 },
        new() { Type = (int)HardpointType.GunSpecial8, Ids = 1532 },
        new() { Type = (int)HardpointType.GunSpecial9, Ids = 1533 },
        new() { Type = (int)HardpointType.GunSpecial10, Ids = 1534 },
        new() { Type = (int)HardpointType.Turret, Ids = 1524 },
        new() { Type = (int)HardpointType.TurretSpecial1, Ids = 1731 },
        new() { Type = (int)HardpointType.TurretSpecial2, Ids = 1732 },
        new() { Type = (int)HardpointType.TurretSpecial3, Ids = 1733 },
        new() { Type = (int)HardpointType.TurretSpecial4, Ids = 1734 },
        new() { Type = (int)HardpointType.TurretSpecial5, Ids = 1735 },
        new() { Type = (int)HardpointType.TurretSpecial6, Ids = 1736 },
        new() { Type = (int)HardpointType.TurretSpecial7, Ids = 1737 },
        new() { Type = (int)HardpointType.TurretSpecial8, Ids = 1738 },
        new() { Type = (int)HardpointType.TurretSpecial9, Ids = 1739 },
        new() { Type = (int)HardpointType.TurretSpecial10, Ids = 1740 },
        new() { Type = (int)HardpointType.Torpedo, Ids = 1521 },
        new() { Type = (int)HardpointType.TorpedoSpecial1, Ids = 1741 },
        new() { Type = (int)HardpointType.TorpedoSpecial2, Ids = 1742 },
        new() { Type = (int)HardpointType.MineDropper, Ids = 1522 },
        new() { Type = (int)HardpointType.CountermeasureDropper, Ids = 1523 },
        new() { Type = (int)HardpointType.FighterShieldSpecial1, Ids = 1700 },
        new() { Type = (int)HardpointType.FighterShieldSpecial2, Ids = 1701 },
        new() { Type = (int)HardpointType.FighterShieldSpecial3, Ids = 1702 },
        new() { Type = (int)HardpointType.FighterShieldSpecial4, Ids = 1704 },
        new() { Type = (int)HardpointType.FighterShieldSpecial5, Ids = 1705 },
        new() { Type = (int)HardpointType.FighterShieldSpecial6, Ids = 1706 },
        new() { Type = (int)HardpointType.FighterShieldSpecial7, Ids = 1707 },
        new() { Type = (int)HardpointType.FighterShieldSpecial8, Ids = 1708 },
        new() { Type = (int)HardpointType.FighterShieldSpecial9, Ids = 1709 },
        new() { Type = (int)HardpointType.FighterShieldSpecial10, Ids = 1710 },
        new() { Type = (int)HardpointType.FighterShieldGenerator, Ids = 1517 },
        new() { Type = (int)HardpointType.EliteShieldSpecial1, Ids = 1711 },
        new() { Type = (int)HardpointType.EliteShieldSpecial2, Ids = 1712 },
        new() { Type = (int)HardpointType.EliteShieldSpecial3, Ids = 1713 },
        new() { Type = (int)HardpointType.EliteShieldSpecial4, Ids = 1714 },
        new() { Type = (int)HardpointType.EliteShieldSpecial5, Ids = 1715 },
        new() { Type = (int)HardpointType.EliteShieldSpecial6, Ids = 1716 },
        new() { Type = (int)HardpointType.EliteShieldSpecial7, Ids = 1717 },
        new() { Type = (int)HardpointType.EliteShieldSpecial8, Ids = 1718 },
        new() { Type = (int)HardpointType.EliteShieldSpecial9, Ids = 1719 },
        new() { Type = (int)HardpointType.EliteShieldSpecial10, Ids = 1720 },
        new() { Type = (int)HardpointType.EliteShieldGenerator, Ids = 1518 },
        new() { Type = (int)HardpointType.FreighterShieldSpecial1, Ids = 1721 },
        new() { Type = (int)HardpointType.FreighterShieldSpecial2, Ids = 1722 },
        new() { Type = (int)HardpointType.FreighterShieldSpecial3, Ids = 1723 },
        new() { Type = (int)HardpointType.FreighterShieldSpecial4, Ids = 1724 },
        new() { Type = (int)HardpointType.FreighterShieldSpecial5, Ids = 1725 },
        new() { Type = (int)HardpointType.FreighterShieldSpecial6, Ids = 1726 },
        new() { Type = (int)HardpointType.FreighterShieldSpecial7, Ids = 1727 },
        new() { Type = (int)HardpointType.FreighterShieldSpecial8, Ids = 1728 },
        new() { Type = (int)HardpointType.FreighterShieldSpecial9, Ids = 1729 },
        new() { Type = (int)HardpointType.FreighterShieldSpecial10, Ids = 1730 },
        new() { Type = (int)HardpointType.FreighterShieldGenerator, Ids = 1519 },
        new() { Type = (int)HardpointType.Thruster, Ids = 1520 }
    };

    internal static bool IsShieldGenerator(int type)
    {
        return type == (int)HardpointType.ShieldGenerator || type == (int)HardpointType.FighterShieldGenerator || type == (int)HardpointType.EliteShieldGenerator ||
            type == (int)HardpointType.FreighterShieldGenerator;
    }

    internal static int OfGood(uint good, ref Archetype.Gun? gun, ref Archetype.ShieldGenerator? shield)
    {
        GoodInfo? goodInfo = GoodList.FindById(good);
        if (goodInfo != null)
            return OfEquipment(goodInfo.ArchetypeId, ref gun, ref shield);
        return 0;
    }

    internal static int GetKind(int type)
    {
        switch ((HardpointType)type)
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
                return KindWeapon;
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
                return KindEquipment;
            default:
                return KindOther;
        }
    }

    public const int KindWeapon = 0;

    public const int KindEquipment = 1;

    public const int KindOther = 2;
}
