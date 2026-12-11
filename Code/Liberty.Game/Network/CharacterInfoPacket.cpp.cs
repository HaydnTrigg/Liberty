using System.Collections.Generic;
using static Liberty.Game.Network.CharacterInfoPacket_cpp;

namespace Liberty.Game.Network;

public partial class CDAPCharacterInfo
{
    public partial class Character
    {
    }
}

public partial class CDAPCharacterInfo
{
    public CDAPCharacterInfo()
    {
        SetType(FLPACKET_SERVER_CHARACTERINFO);
    }

    public void SetCharacters(List<CDAPCharacterInfo.Character?> list)
    {
        foreach (CDAPCharacterInfo.Character? character in list)
        {
            if (character != null)
            {
                characters.Add(CopyCharacter(character));
            }
        }
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        byte count = (byte)characters.Count;
        if (!BeginWrite(buffer, maxSize) ||
            !WriteByte(count))
        {
            return PACKET_E_WRITE;
        }

        if (count > 0)
        {
            foreach (CDAPCharacterInfo.Character? character in characters)
            {
                if (character == null)
                {
                    continue;
                }

                byte[] file = character.id.GetBytes();
                ushort fileLength = (ushort)file.Length;
                ushort nameLength = (ushort)character.name.Length;
                ushort descriptionLength = (ushort)character.description.Length;
                if (!WriteUInt16(fileLength) ||
                    !WriteBytes(file, fileLength) ||
                    !WriteBool(character.isNewGame) ||
                    !WriteBool(character.isAutoSave) ||
                    !WriteBool(character.inUse) ||
                    !WriteUInt16(nameLength) ||
                    !WriteChars(character.name, nameLength) ||
                    !WriteUInt16(descriptionLength) ||
                    !WriteChars(character.description, descriptionLength) ||
                    !WriteUInt32(character.descriptionStrID) ||
                    !WriteUInt32(character.timeHigh) ||
                    !WriteUInt32(character.timeLow) ||
                    !WriteUInt32(character.ship) ||
                    !WriteUInt32(character.money) ||
                    !WriteUInt32(character.system) ||
                    !WriteUInt32(character.@base) ||
                    !WriteUInt32(character.room) ||
                    !WriteUInt32(character.voice) ||
                    !WriteUInt32(character.rank) ||
                    !WriteSingle(character.hullStatus))
                {
                    return PACKET_E_WRITE;
                }

                foreach (PacketCostume? costume in new PacketCostume?[] { character.costume, character.commCostume })
                {
                    if (costume == null)
                    {
                        if (!WriteBool(false))
                        {
                            return PACKET_E_WRITE;
                        }
                    }
                    else if (!WriteBool(true) ||
                        !WriteUInt32(costume.body) ||
                        !WriteUInt32(costume.head) ||
                        !WriteUInt32(costume.leftHand) ||
                        !WriteUInt32(costume.rightHand) ||
                        !WriteUInt32(costume.accessories) ||
                        !WriteUInt32s(costume.accessory, costume.accessories))
                    {
                        return PACKET_E_WRITE;
                    }
                }

                if (!WriteByte((byte)character.equipment.GetItems().Count))
                {
                    return PACKET_E_WRITE;
                }
                foreach (PacketEquipItem? item in character.equipment.GetItems())
                {
                    if (!WriteItem(item!))
                    {
                        return PACKET_E_WRITE;
                    }
                }

                if (!WriteUInt32((uint)character.collisionGroups.Count))
                {
                    return PACKET_E_WRITE;
                }
                foreach (CollisionGroupDesc group in character.collisionGroups)
                {
                    if (!WriteUInt16(group.id) ||
                        !WriteSingle(group.health))
                    {
                        return PACKET_E_WRITE;
                    }
                }
            }
        }

        if (!WriteUInt32(failedSaves))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        byte count = 0;
        if (!ReadByte(ref count))
        {
            return stream.error;
        }

        for (uint i = 0; i < count; i++)
        {
            CDAPCharacterInfo.Character character = new CDAPCharacterInfo.Character();

            ushort fileLength = 0;
            if (!ReadUInt16(ref fileLength))
            {
                return stream.error;
            }
            if (fileLength > CHARACTER_ID.MAX_FILE_NAME_LENGTH)
            {
                return PACKET_E_TOO_LONG;
            }
            byte[] file = new byte[fileLength];
            if (!ReadBytes(file, fileLength))
            {
                return stream.error;
            }
            character.id = CHARACTER_ID.FromBytes(file);

            ushort nameLength = 0;
            ushort descriptionLength = 0;
            if (!ReadBool(ref character.isNewGame) ||
                !ReadBool(ref character.isAutoSave) ||
                !ReadBool(ref character.inUse) ||
                !ReadUInt16(ref nameLength) ||
                !ReadChars(ref character.name, nameLength) ||
                !ReadUInt16(ref descriptionLength) ||
                !ReadChars(ref character.description, descriptionLength) ||
                !ReadUInt32(ref character.descriptionStrID) ||
                !ReadUInt32(ref character.timeHigh) ||
                !ReadUInt32(ref character.timeLow) ||
                !ReadUInt32(ref character.ship) ||
                !ReadUInt32(ref character.money) ||
                !ReadUInt32(ref character.system) ||
                !ReadUInt32(ref character.@base) ||
                !ReadUInt32(ref character.room) ||
                !ReadUInt32(ref character.voice) ||
                !ReadUInt32(ref character.rank) ||
                !ReadSingle(ref character.hullStatus))
            {
                return stream.error;
            }

            for (int c = 0; c < 2; c++)
            {
                ref PacketCostume? costume = ref (c == 0 ? ref character.costume : ref character.commCostume);
                bool present = false;
                if (!ReadBool(ref present))
                {
                    return stream.error;
                }
                if (present)
                {
                    costume = new PacketCostume();
                    if (!ReadUInt32(ref costume.body) ||
                        !ReadUInt32(ref costume.head) ||
                        !ReadUInt32(ref costume.leftHand) ||
                        !ReadUInt32(ref costume.rightHand) ||
                        !ReadUInt32(ref costume.accessories))
                    {
                        return stream.error;
                    }
                    if (costume.accessories > 0 && !ReadUInt32Array(ref costume.accessory, costume.accessories))
                    {
                        return stream.error;
                    }
                }
            }

            byte equipmentCount = 0;
            if (!ReadByte(ref equipmentCount))
            {
                return stream.error;
            }
            for (uint e = 0; e < equipmentCount; e++)
            {
                PacketEquipItem item = new PacketEquipItem();
                if (!ReadItem(item))
                {
                    return stream.error;
                }
                character.equipment.Add(item);
            }

            uint groupCount = 0;
            if (!ReadUInt32(ref groupCount))
            {
                return stream.error;
            }
            for (uint g = 0; g < groupCount; g++)
            {
                CollisionGroupDesc group = default;
                if (!ReadUInt16(ref group.id) ||
                    !ReadSingle(ref group.health))
                {
                    return stream.error;
                }
                character.collisionGroups.Add(group);
            }

            characters.Add(character);
        }

        if (!ReadUInt32(ref failedSaves))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

internal static partial class CharacterInfoPacket_cpp
{
    internal static PacketCostume? CopyCostume(PacketCostume? from)
    {
        if (from == null)
        {
            return null;
        }

        PacketCostume to = new PacketCostume();
        to.body = from.body;
        to.head = from.head;
        to.rightHand = from.rightHand;
        to.leftHand = from.leftHand;
        to.accessories = from.accessories;
        if (to.accessories > 0)
        {
            to.accessory = new uint[to.accessories];
            for (uint i = 0; i < to.accessories; i++)
            {
                to.accessory[i] = from.accessory[i];
            }
        }
        return to;
    }

    internal static CDAPCharacterInfo.Character? CopyCharacter(CDAPCharacterInfo.Character from)
    {
        CDAPCharacterInfo.Character to = new CDAPCharacterInfo.Character();
        to.id = from.id;
        to.isNewGame = from.isNewGame;
        to.isAutoSave = from.isAutoSave;
        to.inUse = from.inUse;
        to.name = from.name;
        to.description = from.description;
        to.descriptionStrID = from.descriptionStrID;
        to.timeLow = from.timeLow;
        to.timeHigh = from.timeHigh;
        to.ship = from.ship;
        to.money = from.money;
        to.system = from.system;
        to.@base = from.@base;
        to.room = from.room;
        to.voice = from.voice;
        to.rank = from.rank;
        to.hullStatus = from.hullStatus;
        to.costume = CopyCostume(from.costume);
        to.commCostume = CopyCostume(from.commCostume);
        to.equipment.Copy(from.equipment);
        to.collisionGroups.AddRange(from.collisionGroups);
        return to;
    }
}
