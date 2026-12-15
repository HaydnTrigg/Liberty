using System.Collections.Generic;

namespace Liberty.Game.Server;

public struct CharacterSet
{
    public class CharacterInfo
    {
        public CharacterInfo()
        {
            IsRestart = false;
            IsAutoSave = false;
            InUse = false;
            DescriptionIds = StringId.None;
            FileTimeLow = 0;
            FileTimeHigh = 0;
            ShipArchetype = ArchetypeId.None;
            Money = 0;
            HullStatus = 0;
            System = SystemId.None;
            Base = BaseId.None;
            Room = RoomId.None;
            Voice = 0;
            Rank = 0;
        }

        public CharacterId Id = new();
        public bool IsRestart;
        public bool IsAutoSave;
        public bool InUse;
        public string Name = "";
        public string Description = "";
        public StringId DescriptionIds;
        public uint FileTimeLow;
        public uint FileTimeHigh;
        public ArchetypeId ShipArchetype;
        public uint Money;
        public float HullStatus;
        public EquipmentItemList Equipment = new();
        public List<CollisionGroupState> CollisionGroups = new();
        public SystemId System;
        public BaseId Base;
        public RoomId Room;
        public uint Voice;
        public uint Rank;
        public Costume CommCostume = new();
        public Costume BaseCostume = new();

        public void CopyFrom(CharacterInfo other)
        {
            Id = other.Id;
            IsRestart = other.IsRestart;
            IsAutoSave = other.IsAutoSave;
            InUse = other.InUse;
            Name = other.Name;
            Description = other.Description;
            DescriptionIds = other.DescriptionIds;
            FileTimeLow = other.FileTimeLow;
            FileTimeHigh = other.FileTimeHigh;
            ShipArchetype = other.ShipArchetype;
            Money = other.Money;
            HullStatus = other.HullStatus;
            Equipment.CopyFrom(other.Equipment);
            CollisionGroups.Clear();
            CollisionGroups.AddRange(other.CollisionGroups);
            System = other.System;
            Base = other.Base;
            Room = other.Room;
            Voice = other.Voice;
            Rank = other.Rank;
            CommCostume = other.CommCostume;
            BaseCostume = other.BaseCostume;
        }
    }
}
