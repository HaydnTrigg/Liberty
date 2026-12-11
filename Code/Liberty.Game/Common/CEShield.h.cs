using System.Collections.Generic;

namespace Liberty.Game.Common;

public partial class CEShield : CAttachedEquip
{
    public override bool GetEquipDesc(EquipDesc desc)
    {
        return false;
    }

    public override float GetHitPoints()
    {
        return hitPoints;
    }

    public override float GetMaxHitPoints()
    {
        return maxHitPoints;
    }

    public float GetOfflineThreshold()
    {
        return offlineThreshold;
    }

    public float GetOfflineRebuildTime()
    {
        return offlineRebuildTime;
    }

    public override bool IsLootable()
    {
        return false;
    }

    public Archetype.ShieldGenerator? ShieldGenArch()
    {
        return shieldGenArch;
    }

    public bool online;
    public float hitPoints;
    public double rebuildTime;
    public List<CEShieldGenerator> generators = [];
    public Archetype.ShieldGenerator? shieldGenArch;
    public float offlineThreshold;
    public float offlineRebuildTime;
    public float maxHitPoints;
    public CEShieldIntruderChecker? intruderChecker;
}
