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

    public void SetCharacters(StdList<CDAPCharacterInfo.Character?> list)
    {
        foreach (CDAPCharacterInfo.Character? character in list)
        {
            if (character != null)
            {
                characters.push_back(CopyCharacter(character));
            }
        }
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        byte count = (byte)characters.size();
        if (!BeginWrite(buffer, maxSize) ||
            !Write<byte>(count))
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

                ushort fileLength = (ushort)TextLength<sbyte>(character.id.charFilename);
                ushort nameLength = (ushort)character.name.Length;
                ushort descriptionLength = (ushort)character.description.Length;
                if (!Write<ushort>(fileLength) ||
                    !WriteBytes<sbyte>((global::System.ReadOnlySpan<sbyte>)character.id.charFilename, fileLength) ||
                    !Write<byte>(character.isNewGame) ||
                    !Write<byte>(character.isAutoSave) ||
                    !Write<byte>(character.inUse) ||
                    !Write<ushort>(nameLength) ||
                    !WriteBytes(global::System.Runtime.InteropServices.MemoryMarshal.AsBytes((global::System.ReadOnlySpan<char>)character.name), WideBytes(nameLength)) ||
                    !Write<ushort>(descriptionLength) ||
                    !WriteBytes(global::System.Runtime.InteropServices.MemoryMarshal.AsBytes((global::System.ReadOnlySpan<char>)character.description), WideBytes(descriptionLength)) ||
                    !Write<uint>(character.descriptionStrID) ||
                    !Write<uint>(character.timeHigh) ||
                    !Write<uint>(character.timeLow) ||
                    !Write<uint>(character.ship) ||
                    !Write<uint>(character.money) ||
                    !Write<uint>(character.system) ||
                    !Write<uint>(character.@base) ||
                    !Write<uint>(character.room) ||
                    !Write<uint>(character.voice) ||
                    !Write<uint>(character.rank) ||
                    !Write<float>(character.hullStatus))
                {
                    return PACKET_E_WRITE;
                }

                foreach (PacketCostume? costume in new PacketCostume?[] { character.costume, character.commCostume })
                {
                    if (costume == null)
                    {
                        if (!Write<byte>(0))
                        {
                            return PACKET_E_WRITE;
                        }
                    }
                    else if (!Write<byte>(1) ||
                        !Write<uint>(costume.body) ||
                        !Write<uint>(costume.head) ||
                        !Write<uint>(costume.leftHand) ||
                        !Write<uint>(costume.rightHand) ||
                        !Write<uint>(costume.accessories) ||
                        !WriteBytes<uint>(costume.accessory, costume.accessories * sizeof(uint)))
                    {
                        return PACKET_E_WRITE;
                    }
                }

                if (!Write<byte>((byte)character.equipment.GetItems().size()))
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

                if (!Write<uint>((uint)character.collisionGroups.size()))
                {
                    return PACKET_E_WRITE;
                }
                foreach (ref CollisionGroupDesc group in character.collisionGroups)
                {
                    if (!Write<ushort>(group.id) ||
                        !Write<float>(group.health))
                    {
                        return PACKET_E_WRITE;
                    }
                }
            }
        }

        if (!Write<uint>(failedSaves))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        byte count = 0;
        if (!Read<byte>(ref count))
        {
            return stream.error;
        }

        for (uint i = 0; i < count; i++)
        {
            CDAPCharacterInfo.Character character = new CDAPCharacterInfo.Character();

            ushort fileLength = 0;
            if (!Read<ushort>(ref fileLength))
            {
                return stream.error;
            }
            if (fileLength >= global::System.Runtime.CompilerServices.Unsafe.SizeOf<Array512<sbyte>>())
            {
                return PACKET_E_TOO_LONG;
            }
            if (!ReadBytes((global::System.Span<sbyte>)character.id.charFilename, fileLength))
            {
                return stream.error;
            }
            character.id.charFilename[fileLength] = 0;

            ushort nameLength = 0;
            ushort descriptionLength = 0;
            ushort[]? text = null;
            if (!Read<byte>(ref character.isNewGame) ||
                !Read<byte>(ref character.isAutoSave) ||
                !Read<byte>(ref character.inUse) ||
                !Read<ushort>(ref nameLength) ||
                !ReadArray(ref text, nameLength))
            {
                return stream.error;
            }
            character.name = new string(global::System.Runtime.InteropServices.MemoryMarshal.Cast<ushort, char>(new global::System.Span<ushort>(text, 0, nameLength)));

            if (!Read<ushort>(ref descriptionLength) ||
                !ReadArray(ref text, descriptionLength))
            {
                return stream.error;
            }
            character.description = new string(global::System.Runtime.InteropServices.MemoryMarshal.Cast<ushort, char>(new global::System.Span<ushort>(text, 0, descriptionLength)));

            if (!Read<uint>(ref character.descriptionStrID) ||
                !Read<uint>(ref character.timeHigh) ||
                !Read<uint>(ref character.timeLow) ||
                !Read<uint>(ref character.ship) ||
                !Read<uint>(ref character.money) ||
                !Read<uint>(ref character.system) ||
                !Read<uint>(ref character.@base) ||
                !Read<uint>(ref character.room) ||
                !Read<uint>(ref character.voice) ||
                !Read<uint>(ref character.rank) ||
                !Read<float>(ref character.hullStatus))
            {
                return stream.error;
            }

            for (int c = 0; c < 2; c++)
            {
                ref PacketCostume? costume = ref (c == 0 ? ref character.costume : ref character.commCostume);
                byte present = 0;
                if (!Read<byte>(ref present))
                {
                    return stream.error;
                }
                if (present != 0)
                {
                    costume = new PacketCostume();
                    if (!Read<uint>(ref costume.body) ||
                        !Read<uint>(ref costume.head) ||
                        !Read<uint>(ref costume.leftHand) ||
                        !Read<uint>(ref costume.rightHand) ||
                        !Read<uint>(ref costume.accessories))
                    {
                        return stream.error;
                    }
                    if (costume.accessories > 0 && !ReadArray(ref costume.accessory, costume.accessories))
                    {
                        return stream.error;
                    }
                }
            }

            byte equipmentCount = 0;
            if (!Read<byte>(ref equipmentCount))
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
            if (!Read<uint>(ref groupCount))
            {
                return stream.error;
            }
            for (uint g = 0; g < groupCount; g++)
            {
                CollisionGroupDesc group = default;
                if (!Read<ushort>(ref group.id) ||
                    !Read<float>(ref group.health))
                {
                    return stream.error;
                }
                character.collisionGroups.push_back(group);
            }

            characters.push_back(character);
        }

        if (!Read<uint>(ref failedSaves))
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
        to.collisionGroups.CopyFrom(from.collisionGroups);
        return to;
    }
}
