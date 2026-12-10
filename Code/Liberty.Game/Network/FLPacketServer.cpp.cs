using static Liberty.Game.Network.FLPacketServer_cpp;

namespace Liberty.Game.Network;

public partial class CDAPConnectResponse
{
    public CDAPConnectResponse()
    {
        SetType(FLPACKET_SERVER_CONNECTRESPONSE);
    }
}

public partial class CDAPLoginResponse
{
    public CDAPLoginResponse()
    {
        SetType(FLPACKET_SERVER_LOGINRESPONSE);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<byte>(unknown20))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<byte>(ref unknown20))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPCharSelectVerified
{
    public CDAPCharSelectVerified()
    {
        SetType(FLPACKET_SERVER_CHARSELECTVERIFIED);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown20) ||
            !Write<double>(unknown28) ||
            !Write<bool>(accepted))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref unknown20) ||
            !Read<double>(ref unknown28) ||
            !Read<bool>(ref accepted))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPGFUpdateChar
{
    public CDAPGFUpdateChar()
    {
        SetType(FLPACKET_SERVER_GFUPDATECHAR);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize))
        {
            return PACKET_E_WRITE;
        }

        int sizeAt = stream.pos;
        ref Costume costume = ref character.costume;
        if (!Write<uint>(0) ||
            !Write<uint>(character.id) ||
            !Write<uint>(character.client) ||
            !Write<uint>(character.room) ||
            !Write<uint>(character.individualName) ||
            !Write<int>(character.affiliation) ||
            !WriteText<char>(character.name) ||
            !Write<uint>(costume.head) ||
            !Write<uint>(costume.body) ||
            !Write<uint>(costume.leftHand) ||
            !Write<uint>(costume.rightHand) ||
            !Write<int>(costume.accessories) ||
            !WriteBytes<uint>((global::System.ReadOnlySpan<uint>)costume.accessory, (uint)(costume.accessories * sizeof(uint))) ||
            !WriteText<sbyte>(character.script) ||
            !Write<int>(character.behavior) ||
            !WriteText<sbyte>(character.placement) ||
            !Write<int>(character.occupancy) ||
            !Write<int>(character.posture) ||
            !Write<uint>(character.voice))
        {
            return PACKET_E_WRITE;
        }
        uint size = (uint)(stream.pos - sizeAt) - sizeof(uint);
        global::System.Runtime.InteropServices.MemoryMarshal.Write(stream.buffer.Span.Slice(sizeAt), in size);
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint size = 0;
        if (!Read<uint>(ref size) ||
            !CanRead(size))
        {
            return stream.error;
        }

        uint end = stream.size + size;
        ref Costume costume = ref character.costume;
        uint accessories = 0;
        if (!Read<uint>(ref character.id) ||
            !Read<uint>(ref character.client) ||
            !Read<uint>(ref character.room) ||
            !Read<uint>(ref character.individualName) ||
            !Read<int>(ref character.affiliation) ||
            !ReadText<char>(ref character.name) ||
            !Read<uint>(ref costume.head) ||
            !Read<uint>(ref costume.body) ||
            !Read<uint>(ref costume.leftHand) ||
            !Read<uint>(ref costume.rightHand) ||
            !Read<uint>(ref accessories))
        {
            return stream.error;
        }
        if (accessories > ((global::System.Span<uint>)costume.accessory).Length)
        {
            return PACKET_E_TOO_LONG;
        }
        costume.accessories = (int)accessories;
        if (!ReadBytes((global::System.Span<uint>)costume.accessory, accessories * sizeof(uint)) ||
            !ReadText<sbyte>(ref character.script) ||
            !Read<int>(ref character.behavior) ||
            !ReadText<sbyte>(ref character.placement) ||
            !Read<int>(ref character.occupancy) ||
            !Read<int>(ref character.posture) ||
            !Read<uint>(ref character.voice))
        {
            return stream.error;
        }
        if (stream.size != end)
        {
            return PACKET_E_INVALID_ARG;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPGFCompleteCharList
{
    public CDAPGFCompleteCharList()
    {
        SetType(FLPACKET_SERVER_GFCOMPLETECHARLIST);
    }
}

public partial class CDAPGFDestroyCharacter
{
    public CDAPGFDestroyCharacter()
    {
        SetType(FLPACKET_SERVER_GFDESTROYCHARACTER);
    }
}

public partial class CDAPSetStartRoom
{
    public CDAPSetStartRoom()
    {
        SetType(FLPACKET_SERVER_SETSTARTROOM);
    }
}

public partial class CDAPCreateShip
{
    public CDAPCreateShip()
    {
        SetType(FLPACKET_SERVER_CREATESHIP);
    }

    protected override void Destruct()
    {
        secondName.Delete();
        firstName.Delete();
        base.Destruct();
    }

    public void SetName(string? @string)
    {
        if (@string != null)
        {
            nameLength = (uint)@string.Length;
            name = new ushort[nameLength + 1];
            global::System.Runtime.InteropServices.MemoryMarshal.Cast<char, ushort>((global::System.ReadOnlySpan<char>)@string).CopyTo(name);
        }
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        byte flags = 0;
        if (unknown9C)
        {
            flags |= CREATESHIP_UNKNOWN9C;
        }
        if (unknownBC != 0)
        {
            flags |= CREATESHIP_PLAYER;
        }
        if (unknownE8)
        {
            flags |= CREATESHIP_UNKNOWNE8;
        }

        if (!BeginWrite(buffer, maxSize) ||
            !SerializeObject() ||
            !Write<byte>(flags) ||
            !Write<PacketVector>(unknownA0) ||
            !Write<sbyte>(PackUnit(unknownB8)) ||
            !Write<ushort>(unknownC0) ||
            !Write<byte>(unknownC2))
        {
            return PACKET_E_WRITE;
        }

        bool multiplayer = !SinglePlayer();
        if ((flags & CREATESHIP_PLAYER) != 0)
        {
            if (!Write<byte>((byte)unknownBC) ||
                !Write<ushort>(unknownC4) ||
                (multiplayer && (!Write<byte>((byte)nameLength) || !WriteBytes<ushort>(name, WideBytes(nameLength)))))
            {
                return PACKET_E_WRITE;
            }
        }
        else if (multiplayer && (!WriteFmtStr(firstName) || !WriteFmtStr(secondName)))
        {
            return PACKET_E_WRITE;
        }

        if (multiplayer && (!Write<uint>(affiliation) || !Write<sbyte>(PackUnit(attitude))))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        byte flags = 0;
        sbyte packedB8 = 0;
        if (!UnSerializeObject() ||
            !Read<byte>(ref flags))
        {
            return stream.error;
        }
        if ((flags & CREATESHIP_UNKNOWN9C) != 0)
        {
            unknown9C = true;
        }
        if ((flags & CREATESHIP_UNKNOWNE8) != 0)
        {
            unknownE8 = true;
        }
        if (!Read<PacketVector>(ref unknownA0) ||
            !Read<sbyte>(ref packedB8) ||
            !Read<ushort>(ref unknownC0) ||
            !Read<byte>(ref unknownC2))
        {
            return stream.error;
        }
        unknownB8 = UnpackUnit(packedB8);

        bool multiplayer = !SinglePlayer();
        if ((flags & CREATESHIP_PLAYER) != 0)
        {
            if (!Read<byte, uint>(ref unknownBC) ||
                !Read<ushort>(ref unknownC4))
            {
                return stream.error;
            }
            if (multiplayer)
            {
                sbyte length = 0;
                if (!Read<sbyte>(ref length))
                {
                    return stream.error;
                }
                nameLength = (uint)(int)length;
                if (!ReadArray(ref name, nameLength))
                {
                    return stream.error;
                }
            }
        }
        else if (multiplayer && (!ReadFmtStr(firstName) || !ReadFmtStr(secondName)))
        {
            return stream.error;
        }

        if (multiplayer)
        {
            sbyte packedAttitude = 0;
            if (!Read<uint>(ref affiliation) ||
                !Read<sbyte>(ref packedAttitude))
            {
                return stream.error;
            }
            attitude = UnpackUnit(packedAttitude);
        }
        return EndRead(ref read);
    }
}

public partial class CDAPCreateSolar
{
    public CDAPCreateSolar()
    {
        SetType(FLPACKET_SERVER_CREATESOLAR);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !SerializeObject() ||
            !Write<byte>((byte)(unknown9C ? 1 : 0)) ||
            !Write<byte>((byte)(unknown9D ? 1 : 0)))
        {
            return PACKET_E_WRITE;
        }
        if (!SinglePlayer() &&
            (!Write<uint>(affiliation) ||
            !Write<sbyte>(PackUnit(attitude)) ||
            !WriteFmtStr(firstName) ||
            !WriteFmtStr(secondName)))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!UnSerializeObject() ||
            !Read<bool>(ref unknown9C) ||
            !Read<bool>(ref unknown9D))
        {
            return stream.error;
        }
        if (!SinglePlayer())
        {
            sbyte packedAttitude = 0;
            if (!Read<uint>(ref affiliation) ||
                !Read<sbyte>(ref packedAttitude))
            {
                return stream.error;
            }
            attitude = UnpackUnit(packedAttitude);
            if (!ReadFmtStr(firstName) ||
                !ReadFmtStr(secondName))
            {
                return stream.error;
            }
        }
        return EndRead(ref read);
    }
}

public partial class CDAPCreateGuided
{
    public CDAPCreateGuided()
    {
        SetType(FLPACKET_SERVER_CREATEGUIDED);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<ushort>(Archetype.LargeIDToSmallID(unknown24)) ||
            !Write<uint>(unknown28) ||
            !Write<ushort>(unknown2C) ||
            !Write<uint>(unknown30) ||
            !Write<ushort>(unknown34) ||
            !Write<uint>(unknown38) ||
            !Write<PacketVector>(unknown3C) ||
            !Write<sbyte>(PackUnit(unknown48.x)) ||
            !Write<sbyte>(PackUnit(unknown48.y)) ||
            !Write<sbyte>(PackUnit(unknown48.z)) ||
            !Write<sbyte>(PackUnit(unknown48.w)))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        unknown20 = 0;

        ushort smallID = 0;
        if (!Read<ushort>(ref smallID))
        {
            return stream.error;
        }
        unknown24 = Archetype.SmallIDToLargeID(smallID);

        sbyte x = 0;
        sbyte y = 0;
        sbyte z = 0;
        sbyte w = 0;
        if (!Read<uint>(ref unknown28) ||
            !Read<ushort>(ref unknown2C) ||
            !Read<uint>(ref unknown30) ||
            !Read<ushort>(ref unknown34) ||
            !Read<uint>(ref unknown38) ||
            !Read<PacketVector>(ref unknown3C) ||
            !Read<sbyte>(ref x) ||
            !Read<sbyte>(ref y) ||
            !Read<sbyte>(ref z) ||
            !Read<sbyte>(ref w))
        {
            return stream.error;
        }
        unknown48.x = UnpackUnit(x);
        unknown48.y = UnpackUnit(y);
        unknown48.z = UnpackUnit(z);
        unknown48.w = UnpackUnit(w);
        return EndRead(ref read);
    }
}

public partial class CDAPCreateMine
{
    public CDAPCreateMine()
    {
        SetType(FLPACKET_SERVER_CREATEMINE);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown20) ||
            !Write<ushort>(Archetype.LargeIDToSmallID(unknown24)) ||
            !Write<uint>(unknown28) ||
            !Write<ushort>(unknown2C) ||
            !Write<PacketVector>(unknown40))
        {
            return PACKET_E_WRITE;
        }
        if (SinglePlayer() &&
            (!Write<PacketQuaternion>(unknown30) ||
            !Write<PacketVector>(unknown4C) ||
            !Write<PacketVector>(unknown58)))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        ushort smallID = 0;
        if (!Read<uint>(ref unknown20) ||
            !Read<ushort>(ref smallID))
        {
            return stream.error;
        }
        unknown24 = Archetype.SmallIDToLargeID(smallID);

        if (!Read<uint>(ref unknown28) ||
            !Read<ushort>(ref unknown2C) ||
            !Read<PacketVector>(ref unknown40))
        {
            return stream.error;
        }
        if (SinglePlayer() &&
            (!Read<PacketQuaternion>(ref unknown30) ||
            !Read<PacketVector>(ref unknown4C) ||
            !Read<PacketVector>(ref unknown58)))
        {
            return stream.error;
        }
        unknown64 = 0;
        return EndRead(ref read);
    }
}

public partial class CDAPCreateCounter
{
    public CDAPCreateCounter()
    {
        unknown30 = SUBOBJ_ID_NONE;
        SetType(FLPACKET_SERVER_CREATECOUNTER);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown20) ||
            !Write<uint>(unknown24) ||
            !Write<uint>(unknown28) ||
            !Write<uint>(unknown2C) ||
            !Write<ushort>(unknown30) ||
            !Write<PacketQuaternion>(unknown34) ||
            !Write<PacketVector>(unknown44) ||
            !Write<PacketVector>(unknown50) ||
            !Write<PacketVector>(unknown5C))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref unknown20) ||
            !Read<uint>(ref unknown24) ||
            !Read<uint>(ref unknown28) ||
            !Read<uint>(ref unknown2C) ||
            !Read<ushort>(ref unknown30) ||
            !Read<PacketQuaternion>(ref unknown34) ||
            !Read<PacketVector>(ref unknown44) ||
            !Read<PacketVector>(ref unknown50) ||
            !Read<PacketVector>(ref unknown5C))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPCreateLoot
{
    public CDAPCreateLoot()
    {
        SetType(FLPACKET_SERVER_CREATELOOT);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        byte count = (byte)items.size();
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown20) ||
            !Write<byte>(unknown24) ||
            !Write<byte>(count))
        {
            return PACKET_E_WRITE;
        }

        if (count > 0)
        {
            bool singlePlayer = SinglePlayer();
            foreach (ref CDAPCreateLoot.Item item in items)
            {
                if (!Write<uint>(item.unknown00) ||
                    !Write<ushort>(Archetype.LargeIDToSmallID(item.unknown04)) ||
                    !Write<float>(item.unknown08) ||
                    !Write<ushort>(item.unknown0C) ||
                    !Write<ushort>(Archetype.LargeIDToSmallID(item.unknown10)) ||
                    !Write<float>(item.unknown14) ||
                    !Write<uint>(item.unknown18) ||
                    !Write<PacketVector>(item.unknown1C) ||
                    (singlePlayer && (!Write<PacketVector>(item.unknown28) || !Write<PacketQuaternion>(item.unknown34))) ||
                    !Write<byte>((byte)(item.unknown44 ? 1 : 0)) ||
                    !Write<byte>((byte)(item.unknown45 ? 1 : 0)))
                {
                    return PACKET_E_WRITE;
                }
            }
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        byte count = 0;
        if (!Read<uint>(ref unknown20) ||
            !Read<byte>(ref unknown24) ||
            !Read<byte>(ref count))
        {
            return stream.error;
        }

        bool singlePlayer = SinglePlayer();
        for (uint i = 0; i < count; i++)
        {
            CDAPCreateLoot.Item item = new CDAPCreateLoot.Item();
            ushort smallID04 = 0;
            ushort smallID10 = 0;
            if (!Read<uint>(ref item.unknown00) ||
                !Read<ushort>(ref smallID04) ||
                !Read<float>(ref item.unknown08) ||
                !Read<ushort>(ref item.unknown0C) ||
                !Read<ushort>(ref smallID10) ||
                !Read<float>(ref item.unknown14) ||
                !Read<uint>(ref item.unknown18) ||
                !Read<PacketVector>(ref item.unknown1C) ||
                (singlePlayer && (!Read<PacketVector>(ref item.unknown28) || !Read<PacketQuaternion>(ref item.unknown34))) ||
                !Read<bool>(ref item.unknown44) ||
                !Read<bool>(ref item.unknown45))
            {
                return stream.error;
            }
            item.unknown04 = Archetype.SmallIDToLargeID(smallID04);
            item.unknown10 = Archetype.SmallIDToLargeID(smallID10);
            items.push_back(item);
        }
        return EndRead(ref read);
    }
}

public partial class CDAPExplodeAsteroidMine
{
    public CDAPExplodeAsteroidMine()
    {
        SetType(FLPACKET_SERVER_EXPLODEASTEROIDMINE);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown20) ||
            !Write<PacketVector>(unknown24))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref unknown20) ||
            !Read<PacketVector>(ref unknown24))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPDamageSpaceObj
{
    public CDAPDamageSpaceObj()
    {
        SetType(FLPACKET_SERVER_DAMAGEOBJECT);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown20) ||
            !Write<bool>(damage.destroyed) ||
            !Write<int>((int)damage.cause) ||
            !Write<uint>(damage.inflictorID) ||
            !Write<ushort>((ushort)damage.damageEntries.size()))
        {
            return PACKET_E_WRITE;
        }
        foreach (ref DamageEntry entry in damage.damageEntries)
        {
            if (!Write<ushort>(entry.subObj) ||
                !Write<byte>((byte)entry.fate) ||
                !Write<float>(entry.health))
            {
                return PACKET_E_WRITE;
            }
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        ushort count = 0;
        int cause = 0;
        if (!Read<uint>(ref unknown20) ||
            !Read<bool>(ref damage.destroyed) ||
            !Read<int>(ref cause))
        {
            return stream.error;
        }
        damage.cause = (DamageCause)cause;
        if (!Read<uint>(ref damage.inflictorID) ||
            !Read<ushort>(ref count))
        {
            return stream.error;
        }
        for (uint i = 0; i < count; i++)
        {
            DamageEntry entry = new DamageEntry();
            byte fate = 0;
            if (!Read<ushort>(ref entry.subObj) ||
                !Read<byte>(ref fate) ||
                !Read<float>(ref entry.health))
            {
                return stream.error;
            }
            entry.fate = (DamageEntry.SubObjFate)fate;
            damage.damageEntries.push_back(entry);
        }
        return EndRead(ref read);
    }
}

public partial class CDAPDestroyObject
{
    public CDAPDestroyObject()
    {
        SetType(FLPACKET_SERVER_DESTROYOBJECT);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown20) ||
            !Write<byte>(unknown24))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref unknown20) ||
            !Read<byte>(ref unknown24))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPActivateObject
{
    public CDAPActivateObject()
    {
        SetType(FLPACKET_SERVER_ACTIVATEOBJECT);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown20) ||
            !Write<byte>(unknown24) ||
            !Write<uint>(unknown28))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref unknown20) ||
            !Read<byte>(ref unknown24) ||
            !Read<uint>(ref unknown28))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPItemTractored
{
    public CDAPItemTractored()
    {
        SetType(FLPACKET_SERVER_ITEMTRACTORED);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown20) ||
            !Write<uint>(unknown24) ||
            !Write<ushort>(unknown28) ||
            !Write<ushort>(unknown2A))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref unknown20) ||
            !Read<uint>(ref unknown24) ||
            !Read<ushort>(ref unknown28) ||
            !Read<ushort>(ref unknown2A))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPRepairObject
{
    public CDAPRepairObject()
    {
        SetType(FLPACKET_SERVER_REPAIROBJECT);
    }
}

public partial class CDAPSetHullStatus
{
    public CDAPSetHullStatus()
    {
        SetType(FLPACKET_SERVER_SETHULLSTATUS);
    }
}

public partial class CDAPSetCollisionGroups
{
    public CDAPSetCollisionGroups()
    {
        SetType(FLPACKET_SERVER_SETCOLLISIONGROUPS);
    }
}

public partial class CDAPSetGuidedTarget
{
    public CDAPSetGuidedTarget()
    {
        SetType(FLPACKET_SERVER_SETGUIDEDTARGET);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown20) ||
            !Write<uint>(unknown24) ||
            !Write<ushort>(unknown28))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref unknown20) ||
            !Read<uint>(ref unknown24) ||
            !Read<ushort>(ref unknown28))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPBurnFuse
{
    public CDAPBurnFuse()
    {
        unknown2C = SUBOBJ_ID_NONE;
        SetType(FLPACKET_SERVER_BURNFUSE);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown20) ||
            !Write<uint>(unknown24) ||
            !Write<uint>(unknown28) ||
            !Write<ushort>(unknown2C) ||
            !Write<float>(unknown30) ||
            !Write<float>(unknown34) ||
            !Write<byte>(unknown38))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref unknown20) ||
            !Read<uint>(ref unknown24) ||
            !Read<uint>(ref unknown28) ||
            !Read<ushort>(ref unknown2C) ||
            !Read<float>(ref unknown30) ||
            !Read<float>(ref unknown34) ||
            !Read<byte>(ref unknown38))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPFormationUpdate
{
    public CDAPFormationUpdate()
    {
        SetType(FLPACKET_SERVER_FORMATION_UPDATE);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown20) ||
            !Write<PacketVector>(unknown24))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref unknown20) ||
            !Read<PacketVector>(ref unknown24))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPSetDirective
{
    public CDAPSetDirective()
    {
        SetType(FLPACKET_SERVER_SETDIRECTIVE);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteBytes(global::System.Runtime.InteropServices.MemoryMarshal.AsBytes(new global::System.Span<FLPACKET_SETDIRECTIVE>(ref directive)),
                (uint)global::System.Runtime.CompilerServices.Unsafe.SizeOf<FLPACKET_SETDIRECTIVE>()))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadBytes(global::System.Runtime.InteropServices.MemoryMarshal.AsBytes(new global::System.Span<FLPACKET_SETDIRECTIVE>(ref directive)),
            (uint)global::System.Runtime.CompilerServices.Unsafe.SizeOf<FLPACKET_SETDIRECTIVE>()))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPUseItem
{
    public CDAPUseItem()
    {
        SetType(FLPACKET_SERVER_USE_ITEM);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown20) ||
            !Write<ushort>(unknown24) ||
            !Write<ushort>(unknown26))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref unknown20) ||
            !Read<ushort>(ref unknown24) ||
            !Read<ushort>(ref unknown26))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPMarkObj
{
    public CDAPMarkObj()
    {
        SetType(FLPACKET_SERVER_MARKOBJ);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown20) ||
            !Write<byte>(unknown24))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref unknown20) ||
            !Read<byte>(ref unknown24))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPMiscObjUpdate
{
    public CDAPMiscObjUpdate()
    {
        SetType(FLPACKET_SERVER_MISCOBJUPDATE);
    }

    public void SetUnknown28(uint value)
    {
        flags |= MISCOBJ_UNKNOWN28;
        unknown28 = value;
    }

    public void SetUnknown24(uint value)
    {
        flags |= MISCOBJ_UNKNOWN24;
        unknown24 = value;
    }

    public void SetUnknown54(uint value)
    {
        flags |= MISCOBJ_UNKNOWN54;
        unknown54 = value;
    }

    public void SetUnknown34(uint value)
    {
        flags |= MISCOBJ_UNKNOWN34;
        unknown34 = value;
    }

    public void SetUnknown38(uint value1, uint value2)
    {
        flags |= MISCOBJ_UNKNOWN38;
        unknown38 = value1;
        unknown3C = value2;
    }

    public void SetUnknown40(string value)
    {
        flags |= MISCOBJ_UNKNOWN40;
        unknown40 = value;
    }

    public void SetUnknown30(uint value)
    {
        flags |= MISCOBJ_UNKNOWN30;
        unknown30 = value;
    }

    public void SetUnknown2C(ushort value)
    {
        flags |= MISCOBJ_UNKNOWN2C;
        unknown2C = value;
    }

    public void AddUnknown5C(uint value)
    {
        flags |= MISCOBJ_UNKNOWN58;
        unknown58.push_back(value);
        unknown68 = (byte)unknown58.size();
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<ushort>(flags) ||
            ((flags & MISCOBJ_UNKNOWN28) != 0 && !Write<uint>(unknown28)) ||
            ((flags & MISCOBJ_UNKNOWN24) != 0 && !Write<uint>(unknown24)) ||
            ((flags & MISCOBJ_UNKNOWN34) != 0 && !Write<uint>(unknown34)) ||
            ((flags & MISCOBJ_UNKNOWN38) != 0 && (!Write<uint>(unknown38) || !Write<uint>(unknown3C))))
        {
            return PACKET_E_WRITE;
        }

        if ((flags & MISCOBJ_UNKNOWN40) != 0)
        {
            ushort length = (ushort)unknown40.Length;
            if (!Write<ushort>(length) ||
                !WriteBytes(global::System.Runtime.InteropServices.MemoryMarshal.AsBytes((global::System.ReadOnlySpan<char>)unknown40), WideBytes(length)))
            {
                return PACKET_E_WRITE;
            }
        }

        if (((flags & MISCOBJ_UNKNOWN54) != 0 && !Write<uint>(unknown54)) ||
            ((flags & MISCOBJ_UNKNOWN2C) != 0 && !Write<ushort>(unknown2C)) ||
            ((flags & MISCOBJ_UNKNOWN30) != 0 && !Write<uint>(unknown30)))
        {
            return PACKET_E_WRITE;
        }

        if ((flags & MISCOBJ_UNKNOWN58) != 0)
        {
            if (!Write<byte>(unknown68))
            {
                return PACKET_E_WRITE;
            }
            foreach (uint value in unknown58)
            {
                if (!Write<uint>(value))
                {
                    return PACKET_E_WRITE;
                }
            }
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<ushort>(ref flags) ||
            ((flags & MISCOBJ_UNKNOWN28) != 0 && !Read<uint>(ref unknown28)) ||
            ((flags & MISCOBJ_UNKNOWN24) != 0 && !Read<uint>(ref unknown24)) ||
            ((flags & MISCOBJ_UNKNOWN34) != 0 && !Read<uint>(ref unknown34)) ||
            ((flags & MISCOBJ_UNKNOWN38) != 0 && (!Read<uint>(ref unknown38) || !Read<uint>(ref unknown3C))))
        {
            return stream.error;
        }

        if ((flags & MISCOBJ_UNKNOWN40) != 0)
        {
            ushort length = 0;
            ushort[]? text = null;
            if (!Read<ushort>(ref length) ||
                !ReadArray(ref text, length))
            {
                return stream.error;
            }
            unknown40 = new string(global::System.Runtime.InteropServices.MemoryMarshal.Cast<ushort, char>(
                new global::System.Span<ushort>(text, 0, TextLength<ushort>(text))));
        }

        if (((flags & MISCOBJ_UNKNOWN54) != 0 && !Read<uint>(ref unknown54)) ||
            ((flags & MISCOBJ_UNKNOWN2C) != 0 && !Read<ushort>(ref unknown2C)) ||
            ((flags & MISCOBJ_UNKNOWN30) != 0 && !Read<uint>(ref unknown30)))
        {
            return stream.error;
        }

        if ((flags & MISCOBJ_UNKNOWN58) != 0)
        {
            if (!Read<byte>(ref unknown68))
            {
                return stream.error;
            }
            for (uint i = 0; i < unknown68; i++)
            {
                uint value = 0;
                if (!Read<uint>(ref value))
                {
                    return stream.error;
                }
                unknown58.push_back(value);
            }
        }
        return EndRead(ref read);
    }
}

public partial class CDAPObjectCargoUpdate
{
    public CDAPObjectCargoUpdate()
    {
        SetType(FLPACKET_SERVER_OBJECTCARGOUPDATE);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown20) ||
            !Write<uint>(unknown24) ||
            !Write<ushort>(unknown28) ||
            !Write<ushort>(unknown2A) ||
            !Write<float>(unknown2C) ||
            !Write<byte>(unknown30))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref unknown20) ||
            !Read<uint>(ref unknown24) ||
            !Read<ushort>(ref unknown28) ||
            !Read<ushort>(ref unknown2A) ||
            !Read<float>(ref unknown2C) ||
            !Read<byte>(ref unknown30))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPRemoteObjectCargoUpdate
{
    public CDAPRemoteObjectCargoUpdate()
    {
        SetType(FLPACKET_SERVER_REMOTEOBJECTCARGOUPDATE);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown28) ||
            !Write<byte>(unknown24) ||
            !SerializeList())
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref unknown28) ||
            !Read<byte>(ref unknown24) ||
            !UnSerializeList())
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPScanNotify
{
    public CDAPScanNotify()
    {
        SetType(FLPACKET_SERVER_SCANNOTIFY);
    }
}

public partial class CDAPLaunch
{
    public CDAPLaunch()
    {
        SetType(FLPACKET_SERVER_LAUNCH);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown20) ||
            !Write<uint>(unknown24) ||
            !Write<uint>(unknown28) ||
            !Write<PacketVector>(unknown2C) ||
            !Write<PacketQuaternion>(unknown38))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref unknown20) ||
            !Read<uint>(ref unknown24) ||
            !Read<uint>(ref unknown28) ||
            !Read<PacketVector>(ref unknown2C) ||
            !Read<PacketQuaternion>(ref unknown38))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPLand
{
    public CDAPLand()
    {
        SetType(FLPACKET_SERVER_LAND);
    }
}

public partial class CDAPSystemSwitchOut
{
    public CDAPSystemSwitchOut()
    {
        SetType(FLPACKET_SERVER_SYSTEM_SWITCH_OUT);
    }
}

public partial class CDAPSystemSwitchIn
{
    public CDAPSystemSwitchIn()
    {
        SetType(FLPACKET_SERVER_SYSTEM_SWITCH_IN);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown20) ||
            !Write<uint>(unknown24) ||
            !Write<PacketVector>(unknown28) ||
            !Write<PacketQuaternion>(unknown34))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref unknown20) ||
            !Read<uint>(ref unknown24) ||
            !Read<PacketVector>(ref unknown28) ||
            !Read<PacketQuaternion>(ref unknown34))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPRequestCreateShipResp
{
    public CDAPRequestCreateShipResp()
    {
        SetType(FLPACKET_SERVER_REQUESTCREATESHIPRESP);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<bool>(unknown20) ||
            !Write<uint>(unknown24))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<bool>(ref unknown20) ||
            !Read<uint>(ref unknown24))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPSetShipArch
{
    public CDAPSetShipArch()
    {
        SetType(FLPACKET_SERVER_SETSHIPARCH);
    }
}

public partial class CDAPSetEquipment
{
    public CDAPSetEquipment()
    {
        SetType(FLPACKET_SERVER_SETEQUIPMENT);
    }
}

public partial class CDAPSetCargo
{
    public CDAPSetCargo()
    {
        SetType(FLPACKET_SERVER_SETCARGO);
    }
}

public partial class CDAPSetAddItem
{
    public CDAPSetAddItem()
    {
        SetType(FLPACKET_SERVER_SETADDITEM);
    }

    protected override void Destruct()
    {
        base.Destruct();
    }

    public void SetHardpoint(string? @string, uint length)
    {
        if (length > 0 && @string != null)
        {
            hardpointLength = length + 1;
            hardpoint = new byte[hardpointLength];
            CopyAnsi(@string, hardpoint);
        }
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown20) ||
            !Write<uint>(unknown30) ||
            !Write<uint>(unknown24) ||
            !Write<float>(unknown34) ||
            !Write<bool>(unknown38) ||
            !Write<bool>(unknown39) ||
            !Write<uint>(unknown2C) ||
            !Write<uint>(hardpointLength) ||
            !WriteBytes(hardpoint, hardpointLength))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref unknown20) ||
            !Read<uint>(ref unknown30) ||
            !Read<uint>(ref unknown24) ||
            !Read<float>(ref unknown34) ||
            !Read<bool>(ref unknown38) ||
            !Read<bool>(ref unknown39) ||
            !Read<uint>(ref unknown2C) ||
            !Read<uint>(ref hardpointLength))
        {
            return stream.error;
        }
        if (hardpointLength > 0)
        {
            if (!ReadArray(ref hardpoint, hardpointLength))
            {
                return stream.error;
            }
        }
        return EndRead(ref read);
    }
}

public partial class CDAPSetRemoveItem
{
    public CDAPSetRemoveItem()
    {
        SetType(FLPACKET_SERVER_SETREMOVEITEM);
        unknown24 = 0xFFFFFFFF;
        unknown28 = 0xFFFFFFFF;
    }
}

public partial class CDAPSetCash
{
    public CDAPSetCash()
    {
        SetType(FLPACKET_SERVER_SETCASH);
    }
}

public partial class CDAPSetReputation
{
    public CDAPSetReputation()
    {
        SetType(FLPACKET_SERVER_SETREPUTATION);
    }

    protected override void Destruct()
    {
        secondName.Delete();
        firstName.Delete();
        base.Destruct();
    }

    public void SetName(string? @string, uint length)
    {
        if (@string != null && length > 0)
        {
            nameLength = length + 1;
            name = new ushort[nameLength];
            global::System.ReadOnlySpan<ushort> text = global::System.Runtime.InteropServices.MemoryMarshal.Cast<char, ushort>((global::System.ReadOnlySpan<char>)@string);
            text.Slice(0, global::System.Math.Min(text.Length, (int)nameLength)).CopyTo(name);
        }
    }

    public void SetRelations(StdList<FLPACKET_REPRELATION> list)
    {
        CopyRelations(relations, list);
    }

    public void GetRelations(StdList<FLPACKET_REPRELATION> list)
    {
        CopyRelations(list, relations);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        uint count = 0;
        flags = 0;
        if (affiliation != 0xFFFFFFFF)
        {
            flags = SETREPUTATION_AFFILIATION;
        }
        if (SinglePlayer())
        {
            if (nameLength != 0)
            {
                flags |= SETREPUTATION_NAME;
            }
            if (firstName.strid != 0 || secondName.strid != 0)
            {
                flags |= SETREPUTATION_NAMES;
            }
            count = (uint)relations.size();
            if (count != 0)
            {
                flags |= (byte)(count > 255 ? SETREPUTATION_COUNT_SHORT : SETREPUTATION_COUNT_BYTE);
            }
        }

        if (!BeginWrite(buffer, maxSize) ||
            !Write<byte>(flags) ||
            !Write<uint>(target) ||
            ((flags & SETREPUTATION_AFFILIATION) != 0 && !Write<uint>(affiliation)) ||
            ((flags & SETREPUTATION_NAME) != 0 && (!Write<byte>((byte)nameLength) || !WriteBytes<ushort>(name, WideBytes(nameLength)))) ||
            ((flags & SETREPUTATION_NAMES) != 0 && (!WriteFmtStr(firstName) || !WriteFmtStr(secondName))))
        {
            return PACKET_E_WRITE;
        }

        if (IsMPServer())
        {
            if (!Write<float>(unknown30))
            {
                return PACKET_E_WRITE;
            }
        }
        else if (count != 0)
        {
            bool countWritten = (flags & SETREPUTATION_COUNT_SHORT) != 0
                ? Write<ushort>((ushort)count)
                : Write<byte>((byte)count);
            if (!countWritten)
            {
                return PACKET_E_WRITE;
            }
            foreach (ref FLPACKET_REPRELATION relation in relations)
            {
                if (!Write<float>(relation.feeling) ||
                    !Write<uint>(relation.group))
                {
                    return PACKET_E_WRITE;
                }
            }
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<byte>(ref flags) ||
            !Read<uint>(ref target))
        {
            return stream.error;
        }
        if ((flags & SETREPUTATION_AFFILIATION) != 0)
        {
            if (!Read<uint>(ref affiliation))
            {
                return stream.error;
            }
        }
        else
        {
            affiliation = 0xFFFFFFFF;
        }

        if (!SinglePlayer())
        {
            if (!Read<float>(ref unknown30))
            {
                return stream.error;
            }
            return EndRead(ref read);
        }

        if ((flags & SETREPUTATION_NAME) != 0)
        {
            if (!Read<byte, uint>(ref nameLength))
            {
                return stream.error;
            }
            if (!ReadArray(ref name, nameLength))
            {
                return stream.error;
            }
        }
        else
        {
            nameLength = 0;
        }

        if ((flags & SETREPUTATION_NAMES) != 0 &&
            (!ReadFmtStr(firstName) || !ReadFmtStr(secondName)))
        {
            return stream.error;
        }

        if ((flags & (SETREPUTATION_COUNT_SHORT | SETREPUTATION_COUNT_BYTE)) != 0)
        {
            uint count = 0;
            bool countRead = (flags & SETREPUTATION_COUNT_SHORT) != 0
                ? Read<ushort, uint>(ref count)
                : Read<byte, uint>(ref count);
            if (!countRead)
            {
                return stream.error;
            }
            for (uint i = 0; i < count; i++)
            {
                FLPACKET_REPRELATION relation = default;
                if (!Read<float>(ref relation.feeling) ||
                    !Read<uint>(ref relation.group))
                {
                    return stream.error;
                }
                relations.push_back(relation);
            }
        }
        return EndRead(ref read);
    }
}

public partial class CDAPAdjustAttitude
{
    public CDAPAdjustAttitude()
    {
        SetType(FLPACKET_SERVER_ADJUSTATTITUDE);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown20) ||
            !Write<float>(unknown24))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref unknown20) ||
            !Read<float>(ref unknown24))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPSetGroupFeelings
{
    public CDAPSetGroupFeelings()
    {
        SetType(FLPACKET_SERVER_SETGROUPFEELINGS);
    }

    protected override void Destruct()
    {
        base.Destruct();
    }

    public void SetName(string? @string, uint length)
    {
        name = new byte[length + 1];
        CopyAnsi(@string!, new global::System.Span<byte>(name, 0, (int)length));
        nameLength = length;
    }

    public void SetRelations(StdList<FLPACKET_REPRELATION> list)
    {
        CopyRelations(relations, list);
    }

    public void GetRelations(StdList<FLPACKET_REPRELATION> list)
    {
        CopyRelations(list, relations);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(nameLength) ||
            !WriteBytes(name, nameLength) ||
            !Write<ushort>((ushort)relations.size()))
        {
            return PACKET_E_WRITE;
        }
        foreach (ref FLPACKET_REPRELATION relation in relations)
        {
            if (!Write<float>(relation.feeling) || !Write<uint>(relation.group))
            {
                return PACKET_E_WRITE;
            }
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref nameLength))
        {
            return stream.error;
        }
        if (nameLength > 0)
        {
            if (!ReadArray(ref name, nameLength))
            {
                return stream.error;
            }
        }

        ushort count = 0;
        if (!Read<ushort>(ref count))
        {
            return stream.error;
        }
        for (uint i = 0; i < count; i++)
        {
            FLPACKET_REPRELATION relation = default;
            if (!Read<float>(ref relation.feeling) ||
                !Read<uint>(ref relation.group))
            {
                return stream.error;
            }
            relations.push_back(relation);
        }
        return EndRead(ref read);
    }
}

public partial class CDAPRequestSpaceScript
{
    public CDAPRequestSpaceScript()
    {
        unknown28 = new Vector(0.0f, 0.0f, 0.0f);
        SetType(FLPACKET_SERVER_REQUESTSPACESCRIPT);
    }

    protected override void Destruct()
    {
        base.Destruct();
    }

    public void SetScript(string? @string, uint length)
    {
        if (length > 0 && @string != null)
        {
            scriptLength = length + 1;
            script = new byte[scriptLength];
            CopyAnsi(@string, script);
        }
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown20) ||
            !Write<uint>(scriptLength) ||
            !WriteBytes(script, scriptLength))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref unknown20) ||
            !Read<uint>(ref scriptLength))
        {
            return stream.error;
        }
        if (scriptLength > 0)
        {
            if (!ReadArray(ref script, scriptLength))
            {
                return stream.error;
            }
        }
        return EndRead(ref read);
    }
}

public partial class CDAPSetMissionObjectiveState
{
    public CDAPSetMissionObjectiveState()
    {
        SetType(FLPACKET_SERVER_SETMISSIONOBJECTIVESTATE);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown20) ||
            !Write<uint>(unknown24) ||
            !Write<ushort>(unknown28))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref unknown20) ||
            !Read<uint>(ref unknown24) ||
            !Read<ushort>(ref unknown28))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPReplaceMissionObjective
{
    public CDAPReplaceMissionObjective()
    {
        SetType(FLPACKET_SERVER_REPLACEMISSIONOBJECTIVE);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown20) ||
            !Write<uint>(unknown24) ||
            !WriteFmtStr(text))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref unknown20) ||
            !Read<uint>(ref unknown24) ||
            !ReadFmtStr(text))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPSetMissionObjectives
{
    public CDAPSetMissionObjectives()
    {
        SetType(FLPACKET_SERVER_SETMISSIONOBJECTIVES);
    }

    protected override void Destruct()
    {
        foreach (CDAPSetMissionObjectives.Objective? objective in objectives)
        {
            objective?.Delete();
        }
        unknown30.Delete();
        unknown28.Delete();
        base.Destruct();
    }

    public void AddObjective(CDAPSetMissionObjectives.Objective? objective)
    {
        if (objective != null)
        {
            objectives.push_back(objective);
            unknown38++;
        }
    }

    public CDAPSetMissionObjectives.Objective? GetObjective(uint index)
    {
        foreach (CDAPSetMissionObjectives.Objective? objective in objectives)
        {
            if (index-- == 0)
            {
                return objective;
            }
        }
        return null;
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown20) ||
            !Write<uint>(unknown38) ||
            !Write<uint>(unknown24) ||
            !WriteFmtStr(unknown28) ||
            !WriteFmtStr(unknown30))
        {
            return PACKET_E_WRITE;
        }

        if (unknown38 > 0)
        {
            foreach (CDAPSetMissionObjectives.Objective? objective in objectives)
            {
                if (!Write<byte>(objective!.unknown00) ||
                    !WriteFmtStr(objective.text))
                {
                    return PACKET_E_WRITE;
                }
            }
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref unknown20) ||
            !Read<uint>(ref unknown38) ||
            !Read<uint>(ref unknown24) ||
            !ReadFmtStr(unknown28) ||
            !ReadFmtStr(unknown30))
        {
            return stream.error;
        }
        for (uint i = 0; i < unknown38; i++)
        {
            CDAPSetMissionObjectives.Objective objective = new CDAPSetMissionObjectives.Objective();
            if (!Read<byte>(ref objective.unknown00) ||
                !ReadFmtStr(objective.text))
            {
                return stream.error;
            }
            objectives.push_back(objective);
        }
        return EndRead(ref read);
    }
}

public partial class CDAPSetMissionMessage
{
    public CDAPSetMissionMessage()
    {
        SetType(FLPACKET_SERVER_SET_MISSION_MESSAGE);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown28) ||
            !WriteFmtStr(text))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref unknown28) ||
            !ReadFmtStr(text))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPSetStoryCue
{
    public CDAPSetStoryCue()
    {
        SetType(FLPACKET_SERVER_SET_STORY_CUE);
    }
}

public partial class CDAPRequestReturned
{
    public CDAPRequestReturned()
    {
        SetType(FLPACKET_SERVER_REQUEST_RETURNED);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown20) ||
            !Write<byte>(unknown24) ||
            !Write<sbyte>(unknown25) ||
            !Write<sbyte>(unknown26))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref unknown20) ||
            !Read<byte>(ref unknown24) ||
            !Read<sbyte>(ref unknown25) ||
            !Read<sbyte>(ref unknown26))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPCfgInterfaceNotification
{
    public CDAPCfgInterfaceNotification()
    {
        SetType(FLPACKET_SERVER_CFGINTERFACENOTIFICATION);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown20) ||
            !Write<byte>(unknown28) ||
            !Write<uint>(unknown24))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref unknown20) ||
            !Read<byte>(ref unknown28) ||
            !Read<uint>(ref unknown24))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPSetCamera
{
    public CDAPSetCamera()
    {
        SetType(FLPACKET_SERVER_SET_CAMERA);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<PacketVector>(unknown20) ||
            !Write<PacketQuaternion>(unknown2C) ||
            !Write<float>(unknown3C) ||
            !Write<float>(unknown40))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<PacketVector>(ref unknown20) ||
            !Read<PacketQuaternion>(ref unknown2C) ||
            !Read<float>(ref unknown3C) ||
            !Read<float>(ref unknown40))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPRevertCamera
{
    public CDAPRevertCamera()
    {
        SetType(FLPACKET_SERVER_REVERT_CAMERA);
    }
}

public partial class CDAPLoadHint
{
    public CDAPLoadHint()
    {
        SetType(FLPACKET_SERVER_LOADHINT);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        ref Costume costume = ref hint.costume;
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(hint.type) ||
            !Write<uint>(costume.head) ||
            !Write<uint>(costume.body) ||
            !Write<uint>(costume.leftHand) ||
            !Write<uint>(costume.rightHand) ||
            !Write<int>(costume.accessories) ||
            !WriteBytes<uint>((global::System.ReadOnlySpan<uint>)costume.accessory, (uint)(costume.accessories * sizeof(uint))))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        ref Costume costume = ref hint.costume;
        uint accessories = 0;
        if (!Read<uint>(ref hint.type) ||
            !Read<uint>(ref costume.head) ||
            !Read<uint>(ref costume.body) ||
            !Read<uint>(ref costume.leftHand) ||
            !Read<uint>(ref costume.rightHand) ||
            !Read<uint>(ref accessories))
        {
            return stream.error;
        }

        if (hint.type != 1)
        {
            return PACKET_E_INVALID_ARG;
        }
        if (accessories > ((global::System.Span<uint>)costume.accessory).Length)
        {
            return PACKET_E_TOO_LONG;
        }
        costume.accessories = (int)accessories;
        if (!ReadBytes((global::System.Span<uint>)costume.accessory, accessories * sizeof(uint)))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPSendComm
{
    public CDAPSendComm()
    {
        SetType(FLPACKET_SERVER_SENDCOMM);
    }

    protected override void Destruct()
    {
        base.Destruct();
    }

    public void SetLines(global::System.ReadOnlySpan<uint> ids, int count)
    {
        lines = new uint[count];
        lineCount = (sbyte)count;
        for (int i = 0; i < count; i++)
        {
            lines[i] = ids[i];
        }
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown20) ||
            !Write<uint>(unknown24) ||
            !Write<uint>(unknown28) ||
            !Write<bool>(unknown74))
        {
            return PACKET_E_WRITE;
        }

        if (unknown74)
        {
            if (!Write<uint>(costume.head) ||
                !Write<uint>(costume.body) ||
                !Write<byte>((byte)costume.accessories))
            {
                return PACKET_E_WRITE;
            }
            for (int i = 0; i < costume.accessories; i++)
            {
                if (!Write<uint>(costume.accessory[i]))
                {
                    return PACKET_E_WRITE;
                }
            }
        }

        if (!Write<uint>(unknown60) ||
            !Write<sbyte>(lineCount))
        {
            return PACKET_E_WRITE;
        }
        for (int i = 0; i < lineCount; i++)
        {
            if (!Write<uint>(lines![i]))
            {
                return PACKET_E_WRITE;
            }
        }

        byte packed70 = (byte)PacketTruncate((double)unknown70 * (double)0.1f * 255.0);
        if (!Write<ushort>((ushort)unknown6C) ||
            !Write<byte>(packed70))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref unknown20) ||
            !Read<uint>(ref unknown24) ||
            !Read<uint>(ref unknown28) ||
            !Read<bool>(ref unknown74))
        {
            return stream.error;
        }

        costume.leftHand = 0;
        costume.rightHand = 0;
        if (unknown74)
        {
            byte accessories = 0;
            if (!Read<uint>(ref costume.head) ||
                !Read<uint>(ref costume.body) ||
                !Read<byte>(ref accessories))
            {
                return stream.error;
            }
            if (accessories > ((global::System.Span<uint>)costume.accessory).Length)
            {
                return PACKET_E_TOO_LONG;
            }
            costume.accessories = accessories;
            for (int i = 0; i < costume.accessories; i++)
            {
                if (!Read<uint>(ref costume.accessory[i]))
                {
                    return stream.error;
                }
            }
        }
        else
        {
            costume.head = 0;
            costume.body = 0;
            costume.accessories = 0;
        }

        lines = null;
        ushort packed6C = 0;
        byte packed70 = 0;
        if (!Read<uint>(ref unknown60) ||
            !Read<sbyte>(ref lineCount) ||
            !ReadArray(ref lines, (uint)(int)lineCount) ||
            !Read<ushort>(ref packed6C) ||
            !Read<byte>(ref packed70))
        {
            return stream.error;
        }
        unknown6C = packed6C;
        unknown70 = (float)(packed70 * (10.0 / 255.0));
        return EndRead(ref read);
    }
}

public partial class CDAPSendNNMessage
{
    public CDAPSendNNMessage()
    {
        SetType(FLPACKET_SERVER_SENDNNMESSAGE);
    }
}

public partial class CDAPSetMusic
{
    public CDAPSetMusic()
    {
        SetType(FLPACKET_SERVER_SET_MUSIC);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown20) ||
            !Write<uint>(unknown24) ||
            !Write<uint>(unknown28) ||
            !Write<uint>(unknown2C) ||
            !Write<bool>(unknown30) ||
            !Write<float>(unknown34))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref unknown20) ||
            !Read<uint>(ref unknown24) ||
            !Read<uint>(ref unknown28) ||
            !Read<uint>(ref unknown2C) ||
            !Read<bool>(ref unknown30) ||
            !Read<float>(ref unknown34))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPCancelMusic
{
    public CDAPCancelMusic()
    {
        SetType(FLPACKET_SERVER_CANCEL_MUSIC);
    }
}

public partial class CDAPPlaySoundEffect
{
    public CDAPPlaySoundEffect()
    {
        SetType(FLPACKET_SERVER_PLAY_SOUND_EFFECT);
    }
}

public partial class CDAPSetNumKills
{
    public CDAPSetNumKills()
    {
        SetType(FLPACKET_SERVER_SETNUMKILLS);
    }
}

public partial class CDAPSetMissionSuccesses
{
    public CDAPSetMissionSuccesses()
    {
        SetType(FLPACKET_SERVER_SETMISSIONSUCCESSES);
    }
}

public partial class CDAPSetMissionFailures
{
    public CDAPSetMissionFailures()
    {
        SetType(FLPACKET_SERVER_SETMISSIONFAILURES);
    }
}

public partial class CDAPMissionSaveA
{
    public CDAPMissionSaveA()
    {
        SetType(FLPACKET_SERVER_MISSIONSAVEA);
    }
}

public partial class CDAPPlayerList
{
    public CDAPPlayerList()
    {
        SetType(FLPACKET_SERVER_PLAYERLIST);
    }

    protected override void Destruct()
    {
        base.Destruct();
    }

    public void SetName(string? @string, uint value)
    {
        unknown28 = value;
        name = null;
        if (@string != null)
        {
            int length = @string.Length + 1;
            name = new ushort[length];
            global::System.Runtime.InteropServices.MemoryMarshal.Cast<char, ushort>((global::System.ReadOnlySpan<char>)@string).CopyTo(name);
        }
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        byte length = name != null ? (byte)(TextLength<ushort>(name) + 1) : (byte)0;
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown20) ||
            !Write<uint>(unknown28) ||
            !Write<byte>(unknown2C) ||
            !Write<byte>(length) ||
            !WriteBytes<ushort>(name, WideBytes(length)))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        byte length = 0;
        if (!Read<uint>(ref unknown20) ||
            !Read<uint>(ref unknown28) ||
            !Read<byte>(ref unknown2C) ||
            !Read<byte>(ref length))
        {
            return stream.error;
        }
        if (length > 0)
        {
            if (!ReadArray(ref name, length))
            {
                return stream.error;
            }
        }
        return EndRead(ref read);
    }
}

public partial class CDAPGFScriptBehavior
{
    public CDAPGFScriptBehavior()
    {
        SetType(FLPACKET_SERVER_GFSCRIPTBEHAVIOR);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize))
        {
            return PACKET_E_WRITE;
        }

        int sizeAt = stream.pos;
        if (!Write<uint>(0) ||
            !Write<uint>(behavior.id) ||
            !Write<uint>(behavior.room) ||
            !Write<bool>(behavior.placeEntities) ||
            !Write<bool>(behavior.autoplay) ||
            !Write<bool>(behavior.skippable) ||
            !Write<uint>(behavior.relocateLocation) ||
            !Write<uint>(behavior.startRoom) ||
            !Write<bool>(behavior.bindCharacter) ||
            !Write<int>(behavior.numCharacters))
        {
            return PACKET_E_WRITE;
        }
        for (int i = 0; i < behavior.numCharacters; i++)
        {
            if (!Write<uint>(behavior.characters[i]) ||
                !WriteText<sbyte>(behavior.fixtures[i]))
            {
                return PACKET_E_WRITE;
            }
        }
        if (!Write<int>(behavior.numStrings))
        {
            return PACKET_E_WRITE;
        }
        for (int i = 0; i < behavior.numStrings; i++)
        {
            if (!WriteText<sbyte>(behavior.strings[i]) ||
                !Write<int>(behavior.stringTypes[i]))
            {
                return PACKET_E_WRITE;
            }
        }
        if (!Write<int>(behavior.offerType) ||
            !Write<uint>(behavior.user) ||
            !Write<int>(behavior.responseType) ||
            !WriteFmtStr(behavior.text1) ||
            !WriteFmtStr(behavior.text2) ||
            !Write<uint>(behavior.rtc))
        {
            return PACKET_E_WRITE;
        }
        uint size = (uint)(stream.pos - sizeAt) - sizeof(uint);
        global::System.Runtime.InteropServices.MemoryMarshal.Write(stream.buffer.Span.Slice(sizeAt), in size);
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint size = 0;
        if (!Read<uint>(ref size) ||
            !CanRead(size))
        {
            return stream.error;
        }

        bool readFlag(ref bool flag)
        {
            byte value = 0;
            if (!Read<byte>(ref value))
            {
                return false;
            }
            flag = value == 1;
            return true;
        }

        uint end = stream.size + size;
        uint characters = 0;
        if (!Read<uint>(ref behavior.id) ||
            !Read<uint>(ref behavior.room) ||
            !readFlag(ref behavior.placeEntities) ||
            !readFlag(ref behavior.autoplay) ||
            !readFlag(ref behavior.skippable) ||
            !Read<uint>(ref behavior.relocateLocation) ||
            !Read<uint>(ref behavior.startRoom) ||
            !readFlag(ref behavior.bindCharacter) ||
            !Read<uint>(ref characters))
        {
            return stream.error;
        }
        if (characters > behavior.characters.Length)
        {
            return PACKET_E_TOO_LONG;
        }
        behavior.numCharacters = (int)characters;
        for (int i = 0; i < behavior.numCharacters; i++)
        {
            if (!Read<uint>(ref behavior.characters[i]) ||
                !ReadText<sbyte>(ref behavior.fixtures[i]))
            {
                return stream.error;
            }
        }
        uint strings = 0;
        if (!Read<uint>(ref strings))
        {
            return stream.error;
        }
        if (strings > behavior.strings.Length)
        {
            return PACKET_E_TOO_LONG;
        }
        behavior.numStrings = (int)strings;
        for (int i = 0; i < behavior.numStrings; i++)
        {
            if (!ReadText<sbyte>(ref behavior.strings[i]) ||
                !Read<int>(ref behavior.stringTypes[i]))
            {
                return stream.error;
            }
        }
        if (!Read<int>(ref behavior.offerType) ||
            !Read<uint>(ref behavior.user) ||
            !Read<int>(ref behavior.responseType) ||
            !ReadFmtStr(behavior.text1) ||
            !ReadFmtStr(behavior.text2) ||
            !Read<uint>(ref behavior.rtc))
        {
            return stream.error;
        }
        if (stream.size != end)
        {
            return PACKET_E_INVALID_ARG;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPGFUpdateMissionComputer
{
    public CDAPGFUpdateMissionComputer()
    {
        SetType(FLPACKET_SERVER_GFUPDATEMISSIONCOMPUTER);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize))
        {
            return PACKET_E_WRITE;
        }

        int sizeAt = stream.pos;
        if (!Write<uint>(0) ||
            !Write<uint>(mission.id) ||
            !Write<uint>(mission.@base) ||
            !Write<uint>(mission.offerID) ||
            !Write<uint>(mission.responseType) ||
            !Write<int>(mission.type) ||
            !WriteFmtStr(mission.text0) ||
            !WriteFmtStr(mission.text1) ||
            !WriteFmtStr(mission.text2) ||
            !Write<uint>(mission.reward))
        {
            return PACKET_E_WRITE;
        }
        uint size = (uint)(stream.pos - sizeAt) - sizeof(uint);
        global::System.Runtime.InteropServices.MemoryMarshal.Write(stream.buffer.Span.Slice(sizeAt), in size);
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint size = 0;
        if (!Read<uint>(ref size) ||
            !CanRead(size))
        {
            return stream.error;
        }

        uint end = stream.size + size;
        if (!Read<uint>(ref mission.id) ||
            !Read<uint>(ref mission.@base) ||
            !Read<uint>(ref mission.offerID) ||
            !Read<uint>(ref mission.responseType) ||
            !Read<int>(ref mission.type) ||
            !ReadFmtStr(mission.text0) ||
            !ReadFmtStr(mission.text1) ||
            !ReadFmtStr(mission.text2) ||
            !Read<uint>(ref mission.reward))
        {
            return stream.error;
        }
        if (stream.size != end)
        {
            return PACKET_E_INVALID_ARG;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPGFUpdateNewsBroadcast
{
    public CDAPGFUpdateNewsBroadcast()
    {
        SetType(FLPACKET_SERVER_GFUPDATENEWSBROADCAST);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize))
        {
            return PACKET_E_WRITE;
        }

        int sizeAt = stream.pos;
        if (!Write<uint>(0) ||
            !Write<uint>(news.id) ||
            !Write<uint>(news.@base) ||
            !Write<bool>(news.breaking) ||
            !Write<bool>(news.autoselect) ||
            !Write<int>(news.icon) ||
            !WriteFmtStr(news.category) ||
            !WriteFmtStr(news.headline) ||
            !WriteFmtStr(news.text) ||
            !WriteText<sbyte>(news.logo) ||
            !Write<uint>(news.audio))
        {
            return PACKET_E_WRITE;
        }
        uint size = (uint)(stream.pos - sizeAt) - sizeof(uint);
        global::System.Runtime.InteropServices.MemoryMarshal.Write(stream.buffer.Span.Slice(sizeAt), in size);
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint size = 0;
        if (!Read<uint>(ref size) ||
            !CanRead(size))
        {
            return stream.error;
        }

        uint end = stream.size + size;
        byte breaking = 0;
        byte autoselect = 0;
        if (!Read<uint>(ref news.id) ||
            !Read<uint>(ref news.@base) ||
            !Read<byte>(ref breaking) ||
            !Read<byte>(ref autoselect) ||
            !Read<int>(ref news.icon) ||
            !ReadFmtStr(news.category) ||
            !ReadFmtStr(news.headline) ||
            !ReadFmtStr(news.text) ||
            !ReadText<sbyte>(ref news.logo) ||
            !Read<uint>(ref news.audio))
        {
            return stream.error;
        }
        if (stream.size != end)
        {
            return PACKET_E_INVALID_ARG;
        }
        news.breaking = breaking == 1;
        news.autoselect = autoselect == 1;
        return EndRead(ref read);
    }
}

public partial class CDAPGFUpdateAmbientScript
{
    public CDAPGFUpdateAmbientScript()
    {
        SetType(FLPACKET_SERVER_GFUPDATEAMBIENTSCRIPT);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize))
        {
            return PACKET_E_WRITE;
        }

        int sizeAt = stream.pos;
        if (!Write<uint>(0) ||
            !Write<uint>(script.id) ||
            !Write<uint>(script.room) ||
            !Write<uint>(script.type) ||
            !Write<bool>(script.loop) ||
            !WriteText<sbyte>(script.name))
        {
            return PACKET_E_WRITE;
        }
        uint size = (uint)(stream.pos - sizeAt) - sizeof(uint);
        global::System.Runtime.InteropServices.MemoryMarshal.Write(stream.buffer.Span.Slice(sizeAt), in size);
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint size = 0;
        if (!Read<uint>(ref size) ||
            !CanRead(size))
        {
            return stream.error;
        }

        uint end = stream.size + size;
        byte loop = 0;
        if (!Read<uint>(ref script.id) ||
            !Read<uint>(ref script.room) ||
            !Read<uint>(ref script.type) ||
            !Read<byte>(ref loop) ||
            !ReadText<sbyte>(ref script.name))
        {
            return stream.error;
        }
        if (stream.size != end)
        {
            return PACKET_E_INVALID_ARG;
        }
        script.loop = loop == 1;
        return EndRead(ref read);
    }
}

public partial class CDAPGFMissionVendorAcceptance
{
    public CDAPGFMissionVendorAcceptance()
    {
        SetType(FLPACKET_SERVER_GFMISSIONVENDORACCEPTANCE);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize))
        {
            return PACKET_E_WRITE;
        }

        int sizeAt = stream.pos;
        if (!Write<uint>(0) ||
            !Write<uint>(acceptance.mission) ||
            !Write<uint>(acceptance.@base) ||
            !Write<bool>(acceptance.accepted) ||
            !WriteFmtStr(acceptance.text))
        {
            return PACKET_E_WRITE;
        }
        uint size = (uint)(stream.pos - sizeAt) - sizeof(uint);
        global::System.Runtime.InteropServices.MemoryMarshal.Write(stream.buffer.Span.Slice(sizeAt), in size);
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint size = 0;
        if (!Read<uint>(ref size) ||
            !CanRead(size))
        {
            return stream.error;
        }

        uint end = stream.size + size;
        byte accepted = 0;
        if (!Read<uint>(ref acceptance.mission) ||
            !Read<uint>(ref acceptance.@base) ||
            !Read<byte>(ref accepted) ||
            !ReadFmtStr(acceptance.text))
        {
            return stream.error;
        }
        if (stream.size != end)
        {
            return PACKET_E_INVALID_ARG;
        }
        acceptance.accepted = accepted == 1;
        return EndRead(ref read);
    }
}

public partial class CDAPGFMissionVendorWhyEmpty
{
    public CDAPGFMissionVendorWhyEmpty()
    {
        SetType(FLPACKET_SERVER_GFMISSIONVENDORWHYEMPTY);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<byte>(unknown20))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<byte>(ref unknown20))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPGFCompleteMissionComputerList
{
    public CDAPGFCompleteMissionComputerList()
    {
        SetType(FLPACKET_SERVER_GFCOMPLETEMISSIONCOMPUTERLIST);
    }
}

public partial class CDAPGFCompleteNewsBroadcastList
{
    public CDAPGFCompleteNewsBroadcastList()
    {
        SetType(FLPACKET_SERVER_GFCOMPLETENEWSBROADCASTLIST);
    }
}

public partial class CDAPGFCompleteScriptBehaviorList
{
    public CDAPGFCompleteScriptBehaviorList()
    {
        SetType(FLPACKET_SERVER_GFCOMPLETESCRIPTBEHAVIORLIST);
    }
}

public partial class CDAPGFCompleteAmbientScriptList
{
    public CDAPGFCompleteAmbientScriptList()
    {
        SetType(FLPACKET_SERVER_GFCOMPLETEAMBIENTSCRIPTLIST);
    }
}

public partial class CDAPGFDestroyMissionComputer
{
    public CDAPGFDestroyMissionComputer()
    {
        SetType(FLPACKET_SERVER_GFDESTROYMISSIONCOMPUTER);
    }
}

public partial class CDAPGFDestroyNewsBroadcast
{
    public CDAPGFDestroyNewsBroadcast()
    {
        SetType(FLPACKET_SERVER_GFDESTROYNEWSBROADCAST);
    }
}

public partial class CDAPGFDestroyScriptBehavior
{
    public CDAPGFDestroyScriptBehavior()
    {
        SetType(FLPACKET_SERVER_GFDESTROYSCRIPTBEHAVIOR);
    }
}

public partial class CDAPGFDestroyAmbientScript
{
    public CDAPGFDestroyAmbientScript()
    {
        SetType(FLPACKET_SERVER_GFDESTROYAMBIENTSCRIPT);
    }
}

public static partial class Globals
{
    public static int RegisterServerPackets(CDAPacketFactory? factory)
    {
        if (factory == null)
        {
            return PACKET_E_INVALID_ARG;
        }

        factory.Register(FLPACKET_SERVER_CONNECTRESPONSE, "FLPACKET_SERVER_CONNECTRESPONSE", CreatePacketOf<CDAPConnectResponse>);
        factory.Register(FLPACKET_SERVER_LOGINRESPONSE, "FLPACKET_SERVER_LOGINRESPONSE", CreatePacketOf<CDAPLoginResponse>);
        factory.Register(FLPACKET_SERVER_DAMAGEOBJECT, "FLPACKET_SERVER_DAMAGEOBJECT", CreatePacketOf<CDAPDamageSpaceObj>);
        factory.Register(FLPACKET_SERVER_DESTROYOBJECT, "FLPACKET_SERVER_DESTROYOBJECT", CreatePacketOf<CDAPDestroyObject>);
        factory.Register(FLPACKET_SERVER_CREATESHIP, "FLPACKET_SERVER_CREATESHIP", CreatePacketOf<CDAPCreateShip>);
        factory.Register(FLPACKET_SERVER_REQUEST_RETURNED, "FLPACKET_SERVER_REQUEST_RETURNED", CreatePacketOf<CDAPRequestReturned>);
        factory.Register(FLPACKET_SERVER_CHARACTERINFO, "FLPACKET_SERVER_CHARACTERINFO", CreatePacketOf<CDAPCharacterInfo>);
        factory.Register(FLPACKET_SERVER_LAUNCH, "FLPACKET_SERVER_LAUNCH", CreatePacketOf<CDAPLaunch>);
        factory.Register(FLPACKET_SERVER_CHARSELECTVERIFIED, "FLPACKET_SERVER_CHARSELECTVERIFIED", CreatePacketOf<CDAPCharSelectVerified>);
        factory.Register(FLPACKET_SERVER_ACTIVATEOBJECT, "FLPACKET_SERVER_ACTIVATEOBJECT", CreatePacketOf<CDAPActivateObject>);
        factory.Register(FLPACKET_SERVER_LAND, "FLPACKET_SERVER_LAND", CreatePacketOf<CDAPLand>);
        factory.Register(FLPACKET_SERVER_GFCOMPLETENEWSBROADCASTLIST, "FLPACKET_SERVER_GFCOMPLETENEWSBROADCASTLIST", CreatePacketOf<CDAPGFCompleteNewsBroadcastList>);
        factory.Register(FLPACKET_SERVER_GFCOMPLETEMISSIONCOMPUTERLIST, "FLPACKET_SERVER_GFCOMPLETEMISSIONCOMPUTERLIST", CreatePacketOf<CDAPGFCompleteMissionComputerList>);
        factory.Register(FLPACKET_SERVER_GFCOMPLETECHARLIST, "FLPACKET_SERVER_GFCOMPLETECHARLIST", CreatePacketOf<CDAPGFCompleteCharList>);
        factory.Register(FLPACKET_SERVER_GFCOMPLETESCRIPTBEHAVIORLIST, "FLPACKET_SERVER_GFCOMPLETESCRIPTBEHAVIORLIST", CreatePacketOf<CDAPGFCompleteScriptBehaviorList>);
        factory.Register(FLPACKET_SERVER_GFCOMPLETEAMBIENTSCRIPTLIST, "FLPACKET_SERVER_GFCOMPLETEAMBIENTSCRIPTLIST", CreatePacketOf<CDAPGFCompleteAmbientScriptList>);
        factory.Register(FLPACKET_SERVER_SYSTEM_SWITCH_OUT, "FLPACKET_SERVER_SYSTEM_SWITCH_OUT", CreatePacketOf<CDAPSystemSwitchOut>);
        factory.Register(FLPACKET_SERVER_SYSTEM_SWITCH_IN, "FLPACKET_SERVER_SYSTEM_SWITCH_IN", CreatePacketOf<CDAPSystemSwitchIn>);
        factory.Register(FLPACKET_SERVER_SETSHIPARCH, "FLPACKET_SERVER_SETSHIPARCH", CreatePacketOf<CDAPSetShipArch>);
        factory.Register(FLPACKET_SERVER_SETEQUIPMENT, "FLPACKET_SERVER_SETEQUIPMENT", CreatePacketOf<CDAPSetEquipment>);
        factory.Register(FLPACKET_SERVER_SETCARGO, "FLPACKET_SERVER_SETCARGO", CreatePacketOf<CDAPSetCargo>);
        factory.Register(FLPACKET_SERVER_REQUESTCREATESHIPRESP, "FLPACKET_SERVER_REQUESTCREATESHIPRESP", CreatePacketOf<CDAPRequestCreateShipResp>);
        factory.Register(FLPACKET_SERVER_SETSTARTROOM, "FLPACKET_SERVER_SETSTARTROOM", CreatePacketOf<CDAPSetStartRoom>);
        factory.Register(FLPACKET_SERVER_GFDESTROYCHARACTER, "FLPACKET_SERVER_GFDESTROYCHARACTER", CreatePacketOf<CDAPGFDestroyCharacter>);
        factory.Register(FLPACKET_SERVER_GFDESTROYNEWSBROADCAST, "FLPACKET_SERVER_GFDESTROYNEWSBROADCAST", CreatePacketOf<CDAPGFDestroyNewsBroadcast>);
        factory.Register(FLPACKET_SERVER_GFDESTROYMISSIONCOMPUTER, "FLPACKET_SERVER_GFDESTROYMISSIONCOMPUTER", CreatePacketOf<CDAPGFDestroyMissionComputer>);
        factory.Register(FLPACKET_SERVER_GFDESTROYSCRIPTBEHAVIOR, "FLPACKET_SERVER_GFDESTROYSCRIPTBEHAVIOR", CreatePacketOf<CDAPGFDestroyScriptBehavior>);
        factory.Register(FLPACKET_SERVER_GFDESTROYAMBIENTSCRIPT, "FLPACKET_SERVER_GFDESTROYAMBIENTSCRIPT", CreatePacketOf<CDAPGFDestroyAmbientScript>);
        factory.Register(FLPACKET_SERVER_GFSCRIPTBEHAVIOR, "FLPACKET_SERVER_GFSCRIPTBEHAVIOR", CreatePacketOf<CDAPGFScriptBehavior>);
        factory.Register(FLPACKET_SERVER_GFUPDATEAMBIENTSCRIPT, "FLPACKET_SERVER_GFUPDATEAMBIENTSCRIPT", CreatePacketOf<CDAPGFUpdateAmbientScript>);
        factory.Register(FLPACKET_SERVER_MISSIONSAVEA, "FLPACKET_SERVER_MISSIONSAVEA", CreatePacketOf<CDAPMissionSaveA>);
        factory.Register(FLPACKET_SERVER_GFUPDATEMISSIONCOMPUTER, "FLPACKET_SERVER_GFUPDATEMISSIONCOMPUTER", CreatePacketOf<CDAPGFUpdateMissionComputer>);
        factory.Register(FLPACKET_SERVER_GFUPDATENEWSBROADCAST, "FLPACKET_SERVER_GFUPDATENEWSBROADCAST", CreatePacketOf<CDAPGFUpdateNewsBroadcast>);
        factory.Register(FLPACKET_SERVER_GFMISSIONVENDORACCEPTANCE, "FLPACKET_SERVER_GFMISSIONVENDORACCEPTANCE", CreatePacketOf<CDAPGFMissionVendorAcceptance>);
        factory.Register(FLPACKET_SERVER_GFMISSIONVENDORWHYEMPTY, "FLPACKET_SERVER_GFMISSIONVENDORWHYEMPTY", CreatePacketOf<CDAPGFMissionVendorWhyEmpty>);
        factory.Register(FLPACKET_SERVER_GFUPDATECHAR, "FLPACKET_SERVER_GFUPDATECHAR", CreatePacketOf<CDAPGFUpdateChar>);
        factory.Register(FLPACKET_SERVER_CREATELOOT, "FLPACKET_SERVER_CREATELOOT", CreatePacketOf<CDAPCreateLoot>);
        factory.Register(FLPACKET_SERVER_SETREPUTATION, "FLPACKET_SERVER_SETREPUTATION", CreatePacketOf<CDAPSetReputation>);
        factory.Register(FLPACKET_SERVER_ADJUSTATTITUDE, "FLPACKET_SERVER_ADJUSTATTITUDE", CreatePacketOf<CDAPAdjustAttitude>);
        factory.Register(FLPACKET_SERVER_SETGROUPFEELINGS, "FLPACKET_SERVER_SETGROUPFEELINGS", CreatePacketOf<CDAPSetGroupFeelings>);
        factory.Register(FLPACKET_SERVER_CREATEMINE, "FLPACKET_SERVER_CREATEMINE", CreatePacketOf<CDAPCreateMine>);
        factory.Register(FLPACKET_SERVER_CREATECOUNTER, "FLPACKET_SERVER_CREATECOUNTER", CreatePacketOf<CDAPCreateCounter>);
        factory.Register(FLPACKET_SERVER_EXPLODEASTEROIDMINE, "FLPACKET_SERVER_EXPLODEASTEROIDMINE", CreatePacketOf<CDAPExplodeAsteroidMine>);
        factory.Register(FLPACKET_SERVER_LOADHINT, "FLPACKET_SERVER_LOADHINT", CreatePacketOf<CDAPLoadHint>);
        factory.Register(FLPACKET_SERVER_SETDIRECTIVE, "FLPACKET_SERVER_SETDIRECTIVE", CreatePacketOf<CDAPSetDirective>);
        factory.Register(FLPACKET_SERVER_CREATEGUIDED, "FLPACKET_SERVER_CREATEGUIDED", CreatePacketOf<CDAPCreateGuided>);
        factory.Register(FLPACKET_SERVER_ITEMTRACTORED, "FLPACKET_SERVER_ITEMTRACTORED", CreatePacketOf<CDAPItemTractored>);
        factory.Register(FLPACKET_SERVER_SETREMOVEITEM, "FLPACKET_SERVER_SETREMOVEITEM", CreatePacketOf<CDAPSetRemoveItem>);
        factory.Register(FLPACKET_SERVER_SETADDITEM, "FLPACKET_SERVER_SETADDITEM", CreatePacketOf<CDAPSetAddItem>);
        factory.Register(FLPACKET_SERVER_SETCASH, "FLPACKET_SERVER_SETCASH", CreatePacketOf<CDAPSetCash>);
        factory.Register(FLPACKET_SERVER_REQUESTSPACESCRIPT, "FLPACKET_SERVER_REQUESTSPACESCRIPT", CreatePacketOf<CDAPRequestSpaceScript>);
        factory.Register(FLPACKET_SERVER_SETMISSIONOBJECTIVESTATE, "FLPACKET_SERVER_SETMISSIONOBJECTIVESTATE", CreatePacketOf<CDAPSetMissionObjectiveState>);
        factory.Register(FLPACKET_SERVER_CFGINTERFACENOTIFICATION, "FLPACKET_SERVER_CFGINTERFACENOTIFICATION", CreatePacketOf<CDAPCfgInterfaceNotification>);
        factory.Register(FLPACKET_SERVER_MARKOBJ, "FLPACKET_SERVER_MARKOBJ", CreatePacketOf<CDAPMarkObj>);
        factory.Register(FLPACKET_SERVER_SETMISSIONOBJECTIVES, "FLPACKET_SERVER_SETMISSIONOBJECTIVES", CreatePacketOf<CDAPSetMissionObjectives>);
        factory.Register(FLPACKET_SERVER_REPLACEMISSIONOBJECTIVE, "FLPACKET_SERVER_REPLACEMISSIONOBJECTIVE", CreatePacketOf<CDAPReplaceMissionObjective>);
        factory.Register(FLPACKET_SERVER_SET_STORY_CUE, "FLPACKET_SERVER_SET_STORY_CUE", CreatePacketOf<CDAPSetStoryCue>);
        factory.Register(FLPACKET_SERVER_SET_CAMERA, "FLPACKET_SERVER_SET_CAMERA", CreatePacketOf<CDAPSetCamera>);
        factory.Register(FLPACKET_SERVER_REVERT_CAMERA, "FLPACKET_SERVER_REVERT_CAMERA", CreatePacketOf<CDAPRevertCamera>);
        factory.Register(FLPACKET_SERVER_SET_MISSION_MESSAGE, "FLPACKET_SERVER_SET_MISSION_MESSAGE", CreatePacketOf<CDAPSetMissionMessage>);
        factory.Register(FLPACKET_SERVER_REPAIROBJECT, "FLPACKET_SERVER_REPAIROBJECT", CreatePacketOf<CDAPRepairObject>);
        factory.Register(FLPACKET_SERVER_SETNUMKILLS, "FLPACKET_SERVER_SETNUMKILLS", CreatePacketOf<CDAPSetNumKills>);
        factory.Register(FLPACKET_SERVER_SETMISSIONSUCCESSES, "FLPACKET_SERVER_SETMISSIONSUCCESSES", CreatePacketOf<CDAPSetMissionSuccesses>);
        factory.Register(FLPACKET_SERVER_SETMISSIONFAILURES, "FLPACKET_SERVER_SETMISSIONFAILURES", CreatePacketOf<CDAPSetMissionFailures>);
        factory.Register(FLPACKET_SERVER_BURNFUSE, "FLPACKET_SERVER_BURNFUSE", CreatePacketOf<CDAPBurnFuse>);
        factory.Register(FLPACKET_SERVER_CREATESOLAR, "FLPACKET_SERVER_CREATESOLAR", CreatePacketOf<CDAPCreateSolar>);
        factory.Register(FLPACKET_SERVER_SETCOLLISIONGROUPS, "FLPACKET_SERVER_SETCOLLISIONGROUPS", CreatePacketOf<CDAPSetCollisionGroups>);
        factory.Register(FLPACKET_SERVER_SETHULLSTATUS, "FLPACKET_SERVER_SETHULLSTATUS", CreatePacketOf<CDAPSetHullStatus>);
        factory.Register(FLPACKET_SERVER_SETGUIDEDTARGET, "FLPACKET_SERVER_SETGUIDEDTARGET", CreatePacketOf<CDAPSetGuidedTarget>);
        factory.Register(FLPACKET_SERVER_SENDCOMM, "FLPACKET_SERVER_SENDCOMM", CreatePacketOf<CDAPSendComm>);
        factory.Register(FLPACKET_SERVER_USE_ITEM, "FLPACKET_SERVER_USE_ITEM", CreatePacketOf<CDAPUseItem>);
        factory.Register(FLPACKET_SERVER_SCANNOTIFY, "FLPACKET_SERVER_SCANNOTIFY", CreatePacketOf<CDAPScanNotify>);
        factory.Register(FLPACKET_SERVER_PLAYERLIST, "FLPACKET_SERVER_PLAYERLIST", CreatePacketOf<CDAPPlayerList>);
        factory.Register(FLPACKET_SERVER_REMOTEOBJECTCARGOUPDATE, "FLPACKET_SERVER_REMOTEOBJECTCARGOUPDATE", CreatePacketOf<CDAPRemoteObjectCargoUpdate>);
        factory.Register(FLPACKET_SERVER_MISCOBJUPDATE, "FLPACKET_SERVER_MISCOBJUPDATE", CreatePacketOf<CDAPMiscObjUpdate>);
        factory.Register(FLPACKET_SERVER_FORMATION_UPDATE, "FLPACKET_SERVER_FORMATION_UPDATE", CreatePacketOf<CDAPFormationUpdate>);
        factory.Register(FLPACKET_SERVER_OBJECTCARGOUPDATE, "FLPACKET_SERVER_OBJECTCARGOUPDATE", CreatePacketOf<CDAPObjectCargoUpdate>);
        factory.Register(FLPACKET_SERVER_SENDNNMESSAGE, "FLPACKET_SERVER_SENDNNMESSAGE", CreatePacketOf<CDAPSendNNMessage>);
        factory.Register(FLPACKET_SERVER_SET_MUSIC, "FLPACKET_SERVER_SET_MUSIC", CreatePacketOf<CDAPSetMusic>);
        factory.Register(FLPACKET_SERVER_CANCEL_MUSIC, "FLPACKET_SERVER_CANCEL_MUSIC", CreatePacketOf<CDAPCancelMusic>);
        factory.Register(FLPACKET_SERVER_PLAY_SOUND_EFFECT, "FLPACKET_SERVER_PLAY_SOUND_EFFECT", CreatePacketOf<CDAPPlaySoundEffect>);
        return PACKET_OK;
    }
}

internal static partial class FLPacketServer_cpp
{
    public const int CREATESHIP_UNKNOWN9C = 0x01;
    public const int CREATESHIP_UNKNOWNE8 = 0x02;
    public const int CREATESHIP_PLAYER = 0x04;
    public const int SETREPUTATION_AFFILIATION = 0x01;
    public const int SETREPUTATION_NAMES = 0x02;
    public const int SETREPUTATION_NAME = 0x04;
    public const int SETREPUTATION_COUNT_BYTE = 0x08;
    public const int SETREPUTATION_COUNT_SHORT = 0x10;

    internal static void CopyRelations(StdList<FLPACKET_REPRELATION> to, StdList<FLPACKET_REPRELATION> from)
    {
        foreach (ref FLPACKET_REPRELATION relation in from)
        {
            to.push_back(relation);
        }
    }
}
