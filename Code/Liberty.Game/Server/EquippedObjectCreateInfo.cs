using System.Collections.Generic;

namespace Liberty.Game.Server;

public class EquippedObjectCreateInfo
{
    public EquippedObjectCreateInfo()
    {
        Id = 0;
        ArchetypeId = 0;
        Base = 0;
        Vibe = -1;
        VoiceId = 0;
        HitPoints = -1;
        Loadout = 0;
        Flagged = false;
    }

    public virtual void Clear()
    {
        Id = 0;
        ArchetypeId = 0;
        Base = 0;
        Vibe = -1;
        VoiceId = 0;
        Loadout = 0;
        Flagged = false;
        Equipment.Equip.Clear();
        CollisionGroups.Clear();
    }

    public uint Id;
    public uint ArchetypeId;
    public uint Base;
    public int Vibe;
    public Costume Costume = new();
    public uint VoiceId;
    public Vector Position;
    public Quaternion Orientation;
    public int HitPoints;
    public uint Loadout;
    public EquipmentItemVector Equipment = new();
    public List<CollisionGroupState> CollisionGroups = new();
    public bool Flagged;
}
