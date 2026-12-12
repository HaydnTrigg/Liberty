using System.Collections.Generic;

namespace Liberty.Game.Network;

public class ServerCharacterInfoPacket : Packet
{
    public class Character
    {
        public CharacterId Id = new();
        public bool IsNewGame = false;
        public bool IsAutoSave = false;
        public bool InUse = false;
        public string Name = "";
        public string Description = "";
        public uint DescriptionStringId = 0;
        public uint TimeLow = 0;
        public uint TimeHigh = 0;
        public uint Ship = 0;
        public uint Money = 0;
        public uint System = 0;
        public uint Base = 0;
        public uint Room = 0;
        public uint Voice = 0;
        public uint Rank = 0;
        public float HullStatus = 0.0f;
        public PacketEquipList Equipment = new();
        public List<CollisionGroupState> CollisionGroups = new();
        public PacketCostume? CommCostume;
        public PacketCostume? BaseCostume;
    }

    public uint FailedSaves = 0;
    public List<ServerCharacterInfoPacket.Character?> Characters = new();

    internal static ServerCharacterInfoPacket.Character? CopyCharacter(ServerCharacterInfoPacket.Character from)
    {
        ServerCharacterInfoPacket.Character copy = new ServerCharacterInfoPacket.Character();
        copy.Id = from.Id;
        copy.IsNewGame = from.IsNewGame;
        copy.IsAutoSave = from.IsAutoSave;
        copy.InUse = from.InUse;
        copy.Name = from.Name;
        copy.Description = from.Description;
        copy.DescriptionStringId = from.DescriptionStringId;
        copy.TimeLow = from.TimeLow;
        copy.TimeHigh = from.TimeHigh;
        copy.Ship = from.Ship;
        copy.Money = from.Money;
        copy.System = from.System;
        copy.Base = from.Base;
        copy.Room = from.Room;
        copy.Voice = from.Voice;
        copy.Rank = from.Rank;
        copy.HullStatus = from.HullStatus;
        copy.CommCostume = PacketCostume.CopyOf(from.CommCostume);
        copy.BaseCostume = PacketCostume.CopyOf(from.BaseCostume);
        copy.Equipment.AppendCopies(from.Equipment);
        copy.CollisionGroups.AddRange(from.CollisionGroups);
        return copy;
    }

    public ServerCharacterInfoPacket()
    {
        SetType(ServerPacketType.CharacterInfo);
    }

    public void SetCharacters(List<ServerCharacterInfoPacket.Character?> list)
    {
        foreach (ServerCharacterInfoPacket.Character? character in list)
        {
            if (character != null)
            {
                Characters.Add(CopyCharacter(character));
            }
        }
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        byte count = (byte)Characters.Count;
        if (!BeginWrite(buffer, maxSize) ||
            !WriteByte(count))
        {
            return PacketResult.WriteFailed;
        }

        if (count > 0)
        {
            foreach (ServerCharacterInfoPacket.Character? character in Characters)
            {
                if (character == null)
                {
                    continue;
                }

                byte[] fileName = character.Id.GetBytes();
                ushort fileNameLength = (ushort)fileName.Length;
                ushort nameLength = (ushort)character.Name.Length;
                ushort descriptionLength = (ushort)character.Description.Length;
                if (!WriteUInt16(fileNameLength) ||
                    !WriteBytes(fileName, fileNameLength) ||
                    !WriteBool(character.IsNewGame) ||
                    !WriteBool(character.IsAutoSave) ||
                    !WriteBool(character.InUse) ||
                    !WriteUInt16(nameLength) ||
                    !WriteChars(character.Name, nameLength) ||
                    !WriteUInt16(descriptionLength) ||
                    !WriteChars(character.Description, descriptionLength) ||
                    !WriteUInt32(character.DescriptionStringId) ||
                    !WriteUInt32(character.TimeHigh) ||
                    !WriteUInt32(character.TimeLow) ||
                    !WriteUInt32(character.Ship) ||
                    !WriteUInt32(character.Money) ||
                    !WriteUInt32(character.System) ||
                    !WriteUInt32(character.Base) ||
                    !WriteUInt32(character.Room) ||
                    !WriteUInt32(character.Voice) ||
                    !WriteUInt32(character.Rank) ||
                    !WriteSingle(character.HullStatus))
                {
                    return PacketResult.WriteFailed;
                }

                foreach (PacketCostume? costume in new PacketCostume?[] { character.CommCostume, character.BaseCostume })
                {
                    if (costume == null)
                    {
                        if (!WriteBool(false))
                        {
                            return PacketResult.WriteFailed;
                        }
                    }
                    else if (!WriteBool(true) ||
                        !WriteUInt32(costume.Body) ||
                        !WriteUInt32(costume.Head) ||
                        !WriteUInt32(costume.LeftHand) ||
                        !WriteUInt32(costume.RightHand) ||
                        !WriteUInt32(costume.AccessoryCount) ||
                        !WriteUInt32s(costume.Accessories, costume.AccessoryCount))
                    {
                        return PacketResult.WriteFailed;
                    }
                }

                if (!WriteByte((byte)character.Equipment.GetItems().Count))
                {
                    return PacketResult.WriteFailed;
                }
                foreach (PacketEquipItem? item in character.Equipment.GetItems())
                {
                    if (!WriteEquipItem(item!))
                    {
                        return PacketResult.WriteFailed;
                    }
                }

                if (!WriteUInt32((uint)character.CollisionGroups.Count))
                {
                    return PacketResult.WriteFailed;
                }
                foreach (CollisionGroupState group in character.CollisionGroups)
                {
                    if (!WriteUInt16(group.Id) ||
                        !WriteSingle(group.Health))
                    {
                        return PacketResult.WriteFailed;
                    }
                }
            }
        }

        if (!WriteUInt32(FailedSaves))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        byte count = 0;
        if (!ReadByte(ref count))
        {
            return Cursor.Error;
        }

        for (uint characterIndex = 0; characterIndex < count; characterIndex++)
        {
            ServerCharacterInfoPacket.Character character = new ServerCharacterInfoPacket.Character();

            ushort fileNameLength = 0;
            if (!ReadUInt16(ref fileNameLength))
            {
                return Cursor.Error;
            }
            if (fileNameLength > CharacterId.MaxFileNameLength)
            {
                return PacketResult.TooLong;
            }
            byte[] fileName = new byte[fileNameLength];
            if (!ReadBytes(fileName, fileNameLength))
            {
                return Cursor.Error;
            }
            character.Id = CharacterId.FromBytes(fileName);

            ushort nameLength = 0;
            ushort descriptionLength = 0;
            if (!ReadBool(ref character.IsNewGame) ||
                !ReadBool(ref character.IsAutoSave) ||
                !ReadBool(ref character.InUse) ||
                !ReadUInt16(ref nameLength) ||
                !ReadChars(ref character.Name, nameLength) ||
                !ReadUInt16(ref descriptionLength) ||
                !ReadChars(ref character.Description, descriptionLength) ||
                !ReadUInt32(ref character.DescriptionStringId) ||
                !ReadUInt32(ref character.TimeHigh) ||
                !ReadUInt32(ref character.TimeLow) ||
                !ReadUInt32(ref character.Ship) ||
                !ReadUInt32(ref character.Money) ||
                !ReadUInt32(ref character.System) ||
                !ReadUInt32(ref character.Base) ||
                !ReadUInt32(ref character.Room) ||
                !ReadUInt32(ref character.Voice) ||
                !ReadUInt32(ref character.Rank) ||
                !ReadSingle(ref character.HullStatus))
            {
                return Cursor.Error;
            }

            for (int costumeIndex = 0; costumeIndex < 2; costumeIndex++)
            {
                ref PacketCostume? costume = ref (costumeIndex == 0 ? ref character.CommCostume : ref character.BaseCostume);
                bool hasCostume = false;
                if (!ReadBool(ref hasCostume))
                {
                    return Cursor.Error;
                }
                if (hasCostume)
                {
                    costume = new PacketCostume();
                    if (!ReadUInt32(ref costume.Body) ||
                        !ReadUInt32(ref costume.Head) ||
                        !ReadUInt32(ref costume.LeftHand) ||
                        !ReadUInt32(ref costume.RightHand) ||
                        !ReadUInt32(ref costume.AccessoryCount))
                    {
                        return Cursor.Error;
                    }
                    if (costume.AccessoryCount > 0 && !ReadUInt32Array(ref costume.Accessories, costume.AccessoryCount))
                    {
                        return Cursor.Error;
                    }
                }
            }

            byte equipmentCount = 0;
            if (!ReadByte(ref equipmentCount))
            {
                return Cursor.Error;
            }
            for (uint itemIndex = 0; itemIndex < equipmentCount; itemIndex++)
            {
                PacketEquipItem item = new PacketEquipItem();
                if (!ReadEquipItem(item))
                {
                    return Cursor.Error;
                }
                character.Equipment.Add(item);
            }

            uint groupCount = 0;
            if (!ReadUInt32(ref groupCount))
            {
                return Cursor.Error;
            }
            for (uint groupIndex = 0; groupIndex < groupCount; groupIndex++)
            {
                CollisionGroupState group = default;
                if (!ReadUInt16(ref group.Id) ||
                    !ReadSingle(ref group.Health))
                {
                    return Cursor.Error;
                }
                character.CollisionGroups.Add(group);
            }

            Characters.Add(character);
        }

        if (!ReadUInt32(ref FailedSaves))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
