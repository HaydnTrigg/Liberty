using static Liberty.Game.Network.CharacterInfoPacket_cpp;

namespace Liberty.Game.Network;

public partial class CDAPCharacterInfo
{
    public partial class Character
    {
        protected virtual void Destruct()
        {
            costume?.Delete();
            commCostume?.Delete();
            equipment.Delete();
        }

        public void Delete() => Destruct();
    }
}

public partial class CDAPCharacterInfo
{
    public CDAPCharacterInfo()
    {
        SetType(FLPACKET_SERVER_CHARACTERINFO);
    }

    protected override void Destruct()
    {
        foreach (CDAPCharacterInfo.Character? character in characters)
        {
            character?.Delete();
        }
        base.Destruct();
    }

    public void GetCharacters(StdList<CDAPCharacterInfo.Character?> list)
    {
        foreach (CDAPCharacterInfo.Character? character in characters)
        {
            if (character != null)
            {
                list.push_back(CopyCharacter(character));
            }
        }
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
                    !Write<byte>(character.unknown200) ||
                    !Write<byte>(character.unknown201) ||
                    !Write<byte>(character.inUse) ||
                    !Write<ushort>(nameLength) ||
                    !WriteBytes(global::System.Runtime.InteropServices.MemoryMarshal.AsBytes((global::System.ReadOnlySpan<char>)character.name), WideBytes(nameLength)) ||
                    !Write<ushort>(descriptionLength) ||
                    !WriteBytes(global::System.Runtime.InteropServices.MemoryMarshal.AsBytes((global::System.ReadOnlySpan<char>)character.description), WideBytes(descriptionLength)) ||
                    !Write<uint>(character.unknown224) ||
                    !Write<uint>(character.unknown22C) ||
                    !Write<uint>(character.unknown228) ||
                    !Write<uint>(character.unknown230) ||
                    !Write<uint>(character.unknown234) ||
                    !Write<uint>(character.unknown238) ||
                    !Write<uint>(character.unknown23C) ||
                    !Write<uint>(character.unknown240) ||
                    !Write<uint>(character.unknown244) ||
                    !Write<uint>(character.unknown248) ||
                    !Write<uint>(character.unknown24C) ||
                    !Write<float>(character.unknown250) ||
                    !Write<uint>(character.unknown254) ||
                    !Write<uint>(character.unknown258) ||
                    !Write<uint>(character.unknown25C))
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

                if (!Write<byte>(character.unknown260))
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

        if (!Write<uint>(unknown20))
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
            if (!Read<byte>(ref character.unknown200) ||
                !Read<byte>(ref character.unknown201) ||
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

            if (!Read<uint>(ref character.unknown224) ||
                !Read<uint>(ref character.unknown22C) ||
                !Read<uint>(ref character.unknown228) ||
                !Read<uint>(ref character.unknown230) ||
                !Read<uint>(ref character.unknown234) ||
                !Read<uint>(ref character.unknown238) ||
                !Read<uint>(ref character.unknown23C) ||
                !Read<uint>(ref character.unknown240) ||
                !Read<uint>(ref character.unknown244) ||
                !Read<uint>(ref character.unknown248) ||
                !Read<uint>(ref character.unknown24C) ||
                !Read<float>(ref character.unknown250) ||
                !Read<uint>(ref character.unknown254) ||
                !Read<uint>(ref character.unknown258) ||
                !Read<uint>(ref character.unknown25C))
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

            if (!Read<byte>(ref character.unknown260))
            {
                return stream.error;
            }
            for (uint e = 0; e < character.unknown260; e++)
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

        if (!Read<uint>(ref unknown20))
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
        to.unknown200 = from.unknown200;
        to.unknown201 = from.unknown201;
        to.inUse = from.inUse;
        to.name = from.name;
        to.description = from.description;
        to.unknown224 = from.unknown224;
        to.unknown228 = from.unknown228;
        to.unknown22C = from.unknown22C;
        to.unknown230 = from.unknown230;
        to.unknown234 = from.unknown234;
        to.unknown238 = from.unknown238;
        to.unknown23C = from.unknown23C;
        to.unknown240 = from.unknown240;
        to.unknown244 = from.unknown244;
        to.unknown248 = from.unknown248;
        to.unknown24C = from.unknown24C;
        to.unknown250 = from.unknown250;
        to.unknown254 = from.unknown254;
        to.unknown258 = from.unknown258;
        to.unknown25C = from.unknown25C;
        to.costume = CopyCostume(from.costume);
        to.commCostume = CopyCostume(from.commCostume);
        to.equipment.Copy(from.equipment);
        to.unknown260 = (byte)to.equipment.GetItems().size();
        to.collisionGroups.CopyFrom(from.collisionGroups);
        return to;
    }
}
