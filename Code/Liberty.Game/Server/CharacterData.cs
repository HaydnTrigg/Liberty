using System.Collections.Generic;

namespace Liberty.Game.Server;

public class CharacterData
{
    public string FileName = "";
    public string Name = "";
    public string Description = "";
    public StringId DescriptionStringId;
    public ulong TimeStamp;
    public ArchetypeId ShipArchetype;
    public int Money;
    public float HullStatus;
    public EquipmentItemList Equipment = new();
    public List<CollisionGroupState> CollisionGroups = new();
    public float BaseHullStatus;
    public EquipmentItemList BaseEquipment = new();
    public List<CollisionGroupState> BaseCollisionGroups = new();
    public BaseId Base;
    public BaseId LastBase;
    public RoomId Room;
    public SystemId System;
    public Vector Position;
    public Matrix3 Orientation;
    public IdString StartingRing = new();
    public int Rank;
    public List<Reputation.Relation> Relations = new();
    public ReputationGroupId Affiliation;
    public Costume CommCostume = new();
    public string Voice = "";
    public Costume BaseCostume = new();
    public SubObjectIds.EquipmentIdMaker EquipmentIdMaker = new();
    public string WeaponGroups = "";
    public List<FormattedText> MissionLog = new();
    public InterfaceState InterfaceState;
    public SortedDictionary<uint, VisitState> Visits = new();

    public void CopyFrom(CharacterData other)
    {
        FileName = other.FileName;
        Name = other.Name;
        Description = other.Description;
        DescriptionStringId = other.DescriptionStringId;
        TimeStamp = other.TimeStamp;
        ShipArchetype = other.ShipArchetype;
        Money = other.Money;
        HullStatus = other.HullStatus;
        Equipment.CopyFrom(other.Equipment);
        CollisionGroups.Clear();
        CollisionGroups.AddRange(other.CollisionGroups);
        BaseHullStatus = other.BaseHullStatus;
        BaseEquipment.CopyFrom(other.BaseEquipment);
        BaseCollisionGroups.Clear();
        BaseCollisionGroups.AddRange(other.BaseCollisionGroups);
        Base = other.Base;
        LastBase = other.LastBase;
        Room = other.Room;
        System = other.System;
        Position = other.Position;
        Orientation = other.Orientation;
        StartingRing = other.StartingRing;
        Rank = other.Rank;
        Relations.Clear();
        Relations.AddRange(other.Relations);
        Affiliation = other.Affiliation;
        CommCostume = other.CommCostume;
        Voice = other.Voice;
        BaseCostume = other.BaseCostume;
        EquipmentIdMaker.CopyFrom(other.EquipmentIdMaker);
        WeaponGroups = other.WeaponGroups;
        CopyFormattedTextList(MissionLog, other.MissionLog);
        InterfaceState = other.InterfaceState;
        CopyVisits(Visits, other.Visits);
    }

    public CharacterData()
    {
        DescriptionStringId = StringId.None;
        ShipArchetype = ArchetypeId.None;
        Money = 0;
        HullStatus = 1.0f;
        BaseHullStatus = 1.0f;
        Base = BaseId.None;
        LastBase = BaseId.None;
        Room = RoomId.None;
        System = SystemId.None;
        Rank = 0;
        Affiliation = ReputationGroupId.None;
        InterfaceState = default;
        FileName = "";
        TimeStamp = 0;
        Position = default;
        Orientation = Matrix3.Identity;
    }

    internal static void CopyFormattedTextList(List<FormattedText> destination, List<FormattedText> source)
    {
        if (!object.ReferenceEquals(destination, source))
        {
            destination.Clear();
            foreach (FormattedText text in source)
            {
                destination.Add(text.Clone());
            }
        }
    }

    internal static void CopyVisits(SortedDictionary<uint, VisitState> destination, SortedDictionary<uint, VisitState> source)
    {
        if (!object.ReferenceEquals(destination, source))
        {
            destination.Clear();
            foreach ((uint id, VisitState visit) in source)
            {
                destination.Add(id, visit);
            }
        }
    }
}
