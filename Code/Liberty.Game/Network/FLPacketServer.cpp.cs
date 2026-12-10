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
            !Write<byte>(response))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<byte>(ref response))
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
            !Write<uint>(reputation) ||
            !Write<bool>(accepted))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref reputation) ||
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
        if (usingTradelane)
        {
            flags |= CREATESHIP_USING_TRADELANE;
        }
        if (ownerPlayer != 0)
        {
            flags |= CREATESHIP_PLAYER;
        }
        if (flagged)
        {
            flags |= CREATESHIP_FLAGGED;
        }

        if (!BeginWrite(buffer, maxSize) ||
            !SerializeObject() ||
            !Write<byte>(flags) ||
            !Write<PacketVector>(velocity) ||
            !Write<byte>(rank))
        {
            return PACKET_E_WRITE;
        }

        if ((flags & CREATESHIP_PLAYER) != 0)
        {
            if (!Write<byte>((byte)ownerPlayer) ||
                !Write<ushort>(groupID) ||
                !Write<byte>((byte)nameLength) || !WriteBytes<ushort>(name, WideBytes(nameLength)))
            {
                return PACKET_E_WRITE;
            }
        }
        else if (!WriteFmtStr(firstName) || !WriteFmtStr(secondName))
        {
            return PACKET_E_WRITE;
        }

        if (!Write<uint>(affiliation) || !Write<sbyte>(PackUnit(attitude)))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        byte flags = 0;
        if (!UnSerializeObject() ||
            !Read<byte>(ref flags))
        {
            return stream.error;
        }
        if ((flags & CREATESHIP_USING_TRADELANE) != 0)
        {
            usingTradelane = true;
        }
        if ((flags & CREATESHIP_FLAGGED) != 0)
        {
            flagged = true;
        }
        if (!Read<PacketVector>(ref velocity) ||
            !Read<byte>(ref rank))
        {
            return stream.error;
        }

        if ((flags & CREATESHIP_PLAYER) != 0)
        {
            if (!Read<byte, uint>(ref ownerPlayer) ||
                !Read<ushort>(ref groupID))
            {
                return stream.error;
            }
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
        else if (!ReadFmtStr(firstName) || !ReadFmtStr(secondName))
        {
            return stream.error;
        }

        sbyte packedAttitude = 0;
        if (!Read<uint>(ref affiliation) ||
            !Read<sbyte>(ref packedAttitude))
        {
            return stream.error;
        }
        attitude = UnpackUnit(packedAttitude);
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
            !Write<byte>((byte)(flagged ? 1 : 0)))
        {
            return PACKET_E_WRITE;
        }
        if (!Write<uint>(affiliation) ||
            !Write<sbyte>(PackUnit(attitude)) ||
            !WriteFmtStr(firstName) ||
            !WriteFmtStr(secondName))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!UnSerializeObject() ||
            !Read<bool>(ref flagged))
        {
            return stream.error;
        }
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
            !Write<ushort>(Archetype.LargeIDToSmallID(archID)) ||
            !Write<uint>(ownerID) ||
            !Write<ushort>(launcherID) ||
            !Write<uint>(targetID) ||
            !Write<ushort>(targetSubObj) ||
            !Write<uint>(id) ||
            !Write<PacketVector>(position) ||
            !Write<sbyte>(PackUnit(orientation.x)) ||
            !Write<sbyte>(PackUnit(orientation.y)) ||
            !Write<sbyte>(PackUnit(orientation.z)) ||
            !Write<sbyte>(PackUnit(orientation.w)))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        ushort smallID = 0;
        if (!Read<ushort>(ref smallID))
        {
            return stream.error;
        }
        archID = Archetype.SmallIDToLargeID(smallID);

        sbyte x = 0;
        sbyte y = 0;
        sbyte z = 0;
        sbyte w = 0;
        if (!Read<uint>(ref ownerID) ||
            !Read<ushort>(ref launcherID) ||
            !Read<uint>(ref targetID) ||
            !Read<ushort>(ref targetSubObj) ||
            !Read<uint>(ref id) ||
            !Read<PacketVector>(ref position) ||
            !Read<sbyte>(ref x) ||
            !Read<sbyte>(ref y) ||
            !Read<sbyte>(ref z) ||
            !Read<sbyte>(ref w))
        {
            return stream.error;
        }
        orientation.x = UnpackUnit(x);
        orientation.y = UnpackUnit(y);
        orientation.z = UnpackUnit(z);
        orientation.w = UnpackUnit(w);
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
            !Write<uint>(id) ||
            !Write<ushort>(Archetype.LargeIDToSmallID(archID)) ||
            !Write<uint>(ownerID) ||
            !Write<ushort>(launcherID) ||
            !Write<PacketVector>(position))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        ushort smallID = 0;
        if (!Read<uint>(ref id) ||
            !Read<ushort>(ref smallID))
        {
            return stream.error;
        }
        archID = Archetype.SmallIDToLargeID(smallID);

        if (!Read<uint>(ref ownerID) ||
            !Read<ushort>(ref launcherID) ||
            !Read<PacketVector>(ref position))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPCreateCounter
{
    public CDAPCreateCounter()
    {
        launcherID = SUBOBJ_ID_NONE;
        SetType(FLPACKET_SERVER_CREATECOUNTER);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(archID) ||
            !Write<uint>(id) ||
            !Write<uint>(ownerID) ||
            !Write<ushort>(launcherID) ||
            !Write<PacketQuaternion>(orientation) ||
            !Write<PacketVector>(position) ||
            !Write<PacketVector>(velocity) ||
            !Write<PacketVector>(angularVelocity))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref archID) ||
            !Read<uint>(ref id) ||
            !Read<uint>(ref ownerID) ||
            !Read<ushort>(ref launcherID) ||
            !Read<PacketQuaternion>(ref orientation) ||
            !Read<PacketVector>(ref position) ||
            !Read<PacketVector>(ref velocity) ||
            !Read<PacketVector>(ref angularVelocity))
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
            !Write<uint>(ownerID) ||
            !Write<byte>(reason) ||
            !Write<byte>(count))
        {
            return PACKET_E_WRITE;
        }

        if (count > 0)
        {
            foreach (ref CDAPCreateLoot.Item item in items)
            {
                if (!Write<uint>(item.id) ||
                    !Write<ushort>(Archetype.LargeIDToSmallID(item.contentsArchID)) ||
                    !Write<float>(item.contentsHitPts) ||
                    !Write<ushort>(item.units) ||
                    !Write<ushort>(Archetype.LargeIDToSmallID(item.archID)) ||
                    !Write<float>(item.hitPts) ||
                    !Write<uint>(item.name) ||
                    !Write<PacketVector>(item.position) ||
                    !Write<byte>((byte)(item.flagged ? 1 : 0)) ||
                    !Write<byte>((byte)(item.temporary ? 1 : 0)))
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
        if (!Read<uint>(ref ownerID) ||
            !Read<byte>(ref reason) ||
            !Read<byte>(ref count))
        {
            return stream.error;
        }

        for (uint i = 0; i < count; i++)
        {
            CDAPCreateLoot.Item item = new CDAPCreateLoot.Item();
            ushort smallID04 = 0;
            ushort smallID10 = 0;
            if (!Read<uint>(ref item.id) ||
                !Read<ushort>(ref smallID04) ||
                !Read<float>(ref item.contentsHitPts) ||
                !Read<ushort>(ref item.units) ||
                !Read<ushort>(ref smallID10) ||
                !Read<float>(ref item.hitPts) ||
                !Read<uint>(ref item.name) ||
                !Read<PacketVector>(ref item.position) ||
                !Read<bool>(ref item.flagged) ||
                !Read<bool>(ref item.temporary))
            {
                return stream.error;
            }
            item.contentsArchID = Archetype.SmallIDToLargeID(smallID04);
            item.archID = Archetype.SmallIDToLargeID(smallID10);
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
            !Write<uint>(asteroid) ||
            !Write<PacketVector>(position))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref asteroid) ||
            !Read<PacketVector>(ref position))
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
            !Write<uint>(@object) ||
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
        if (!Read<uint>(ref @object) ||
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
            !Write<uint>(@object) ||
            !Write<byte>(destroyType))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref @object) ||
            !Read<byte>(ref destroyType))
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
            !Write<uint>(id) ||
            !Write<byte>(active) ||
            !Write<uint>(index))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref id) ||
            !Read<byte>(ref active) ||
            !Read<uint>(ref index))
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
            !Write<uint>(loot) ||
            !Write<uint>(ship) ||
            !Write<ushort>(tractor) ||
            !Write<ushort>(count))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref loot) ||
            !Read<uint>(ref ship) ||
            !Read<ushort>(ref tractor) ||
            !Read<ushort>(ref count))
        {
            return stream.error;
        }
        return EndRead(ref read);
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

public partial class CDAPBurnFuse
{
    public CDAPBurnFuse()
    {
        subObj = SUBOBJ_ID_NONE;
        SetType(FLPACKET_SERVER_BURNFUSE);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(inflictor) ||
            !Write<uint>(@object) ||
            !Write<uint>(fuse) ||
            !Write<ushort>(subObj) ||
            !Write<float>(fuseTime) ||
            !Write<float>(lifetime) ||
            !Write<byte>(lit))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref inflictor) ||
            !Read<uint>(ref @object) ||
            !Read<uint>(ref fuse) ||
            !Read<ushort>(ref subObj) ||
            !Read<float>(ref fuseTime) ||
            !Read<float>(ref lifetime) ||
            !Read<byte>(ref lit))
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
            !Write<uint>(ship) ||
            !Write<PacketVector>(offset))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref ship) ||
            !Read<PacketVector>(ref offset))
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
            !Write<uint>(ship) ||
            !Write<ushort>(id) ||
            !Write<ushort>(count))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref ship) ||
            !Read<ushort>(ref id) ||
            !Read<ushort>(ref count))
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
            !Write<uint>(@object) ||
            !Write<byte>(mark))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref @object) ||
            !Read<byte>(ref mark))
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

    public void SetShip(uint ship)
    {
        flags |= MISCOBJ_SHIP;
        this.ship = ship;
    }

    public void SetPlayer(uint player)
    {
        flags |= MISCOBJ_PLAYER;
        this.player = player;
    }

    public void SetAffiliation(uint affiliation)
    {
        flags |= MISCOBJ_AFFILIATION;
        this.affiliation = affiliation;
    }

    public void SetGroup(uint group)
    {
        flags |= MISCOBJ_GROUP;
        this.group = group;
    }

    public void SetMission(uint mission, uint setBy)
    {
        flags |= MISCOBJ_MISSION;
        this.mission = mission;
        this.setBy = setBy;
    }

    public void SetMotd(string motd)
    {
        flags |= MISCOBJ_MOTD;
        this.motd = motd;
    }

    public void SetSystem(uint system)
    {
        flags |= MISCOBJ_SYSTEM;
        this.system = system;
    }

    public void SetRank(ushort rank)
    {
        flags |= MISCOBJ_RANK;
        this.rank = rank;
    }

    public void AddFormationShip(uint formationShip)
    {
        flags |= MISCOBJ_FORMATION;
        formation.push_back(formationShip);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<ushort>(flags) ||
            ((flags & MISCOBJ_SHIP) != 0 && !Write<uint>(ship)) ||
            ((flags & MISCOBJ_PLAYER) != 0 && !Write<uint>(player)) ||
            ((flags & MISCOBJ_GROUP) != 0 && !Write<uint>(group)) ||
            ((flags & MISCOBJ_MISSION) != 0 && (!Write<uint>(mission) || !Write<uint>(setBy))))
        {
            return PACKET_E_WRITE;
        }

        if ((flags & MISCOBJ_MOTD) != 0)
        {
            ushort length = (ushort)motd.Length;
            if (!Write<ushort>(length) ||
                !WriteBytes(global::System.Runtime.InteropServices.MemoryMarshal.AsBytes((global::System.ReadOnlySpan<char>)motd), WideBytes(length)))
            {
                return PACKET_E_WRITE;
            }
        }

        if (((flags & MISCOBJ_AFFILIATION) != 0 && !Write<uint>(affiliation)) ||
            ((flags & MISCOBJ_RANK) != 0 && !Write<ushort>(rank)) ||
            ((flags & MISCOBJ_SYSTEM) != 0 && !Write<uint>(system)))
        {
            return PACKET_E_WRITE;
        }

        if ((flags & MISCOBJ_FORMATION) != 0)
        {
            if (!Write<byte>((byte)formation.size()))
            {
                return PACKET_E_WRITE;
            }
            foreach (uint formationShip in formation)
            {
                if (!Write<uint>(formationShip))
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
            ((flags & MISCOBJ_SHIP) != 0 && !Read<uint>(ref ship)) ||
            ((flags & MISCOBJ_PLAYER) != 0 && !Read<uint>(ref player)) ||
            ((flags & MISCOBJ_GROUP) != 0 && !Read<uint>(ref group)) ||
            ((flags & MISCOBJ_MISSION) != 0 && (!Read<uint>(ref mission) || !Read<uint>(ref setBy))))
        {
            return stream.error;
        }

        if ((flags & MISCOBJ_MOTD) != 0)
        {
            ushort length = 0;
            ushort[]? text = null;
            if (!Read<ushort>(ref length) ||
                !ReadArray(ref text, length))
            {
                return stream.error;
            }
            motd = new string(global::System.Runtime.InteropServices.MemoryMarshal.Cast<ushort, char>(
                new global::System.Span<ushort>(text, 0, TextLength<ushort>(text))));
        }

        if (((flags & MISCOBJ_AFFILIATION) != 0 && !Read<uint>(ref affiliation)) ||
            ((flags & MISCOBJ_RANK) != 0 && !Read<ushort>(ref rank)) ||
            ((flags & MISCOBJ_SYSTEM) != 0 && !Read<uint>(ref system)))
        {
            return stream.error;
        }

        if ((flags & MISCOBJ_FORMATION) != 0)
        {
            byte count = 0;
            if (!Read<byte>(ref count))
            {
                return stream.error;
            }
            for (uint i = 0; i < count; i++)
            {
                uint formationShip = 0;
                if (!Read<uint>(ref formationShip))
                {
                    return stream.error;
                }
                formation.push_back(formationShip);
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
            !Write<uint>(@object) ||
            !Write<uint>(archID) ||
            !Write<ushort>(id) ||
            !Write<ushort>(count) ||
            !Write<float>(status) ||
            !Write<byte>(temporary))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref @object) ||
            !Read<uint>(ref archID) ||
            !Read<ushort>(ref id) ||
            !Read<ushort>(ref count) ||
            !Read<float>(ref status) ||
            !Read<byte>(ref temporary))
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
            !Write<uint>(ship) ||
            !SerializeList())
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref ship) ||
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
            !Write<uint>(ship) ||
            !Write<uint>(from) ||
            !Write<uint>(dock) ||
            !Write<PacketVector>(position) ||
            !Write<PacketQuaternion>(orientation))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref ship) ||
            !Read<uint>(ref from) ||
            !Read<uint>(ref dock) ||
            !Read<PacketVector>(ref position) ||
            !Read<PacketQuaternion>(ref orientation))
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
            !Write<uint>(ship) ||
            !Write<uint>(gateType) ||
            !Write<PacketVector>(position) ||
            !Write<PacketQuaternion>(orientation))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref ship) ||
            !Read<uint>(ref gateType) ||
            !Read<PacketVector>(ref position) ||
            !Read<PacketQuaternion>(ref orientation))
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
            !Write<bool>(response) ||
            !Write<uint>(ship))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<bool>(ref response) ||
            !Read<uint>(ref ship))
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

public partial class CDAPSetAddItem
{
    public CDAPSetAddItem()
    {
        SetType(FLPACKET_SERVER_SETADDITEM);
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
            !Write<uint>(archID) ||
            !Write<uint>(id) ||
            !Write<uint>(count) ||
            !Write<float>(status) ||
            !Write<bool>(equipped) ||
            !Write<bool>(temporary) ||
            !Write<uint>(combined) ||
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
        if (!Read<uint>(ref archID) ||
            !Read<uint>(ref id) ||
            !Read<uint>(ref count) ||
            !Read<float>(ref status) ||
            !Read<bool>(ref equipped) ||
            !Read<bool>(ref temporary) ||
            !Read<uint>(ref combined) ||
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
        second = 0xFFFFFFFF;
        third = 0xFFFFFFFF;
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

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        byte flags = 0;
        if (affiliation != 0xFFFFFFFF)
        {
            flags = SETREPUTATION_AFFILIATION;
        }

        if (!BeginWrite(buffer, maxSize) ||
            !Write<byte>(flags) ||
            !Write<uint>(target) ||
            ((flags & SETREPUTATION_AFFILIATION) != 0 && !Write<uint>(affiliation)) ||
            !Write<float>(attitude))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        byte flags = 0;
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

        if (!Read<float>(ref attitude))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPRequestSpaceScript
{
    public CDAPRequestSpaceScript()
    {
        offset = new Vector(0.0f, 0.0f, 0.0f);
        SetType(FLPACKET_SERVER_REQUESTSPACESCRIPT);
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
            !Write<uint>(@object) ||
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
        if (!Read<uint>(ref @object) ||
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
            !Write<uint>(mission) ||
            !Write<uint>(index) ||
            !Write<ushort>(state))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref mission) ||
            !Read<uint>(ref index) ||
            !Read<ushort>(ref state))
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

    public void AddObjective(CDAPSetMissionObjectives.Objective? objective)
    {
        if (objective != null)
        {
            objectives.push_back(objective);
        }
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(mission) ||
            !Write<uint>((uint)objectives.size()) ||
            !Write<uint>(missionType) ||
            !WriteFmtStr(title) ||
            !WriteFmtStr(text))
        {
            return PACKET_E_WRITE;
        }

        foreach (CDAPSetMissionObjectives.Objective? objective in objectives)
        {
            if (!Write<byte>(objective!.state) ||
                !WriteFmtStr(objective.text))
            {
                return PACKET_E_WRITE;
            }
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint count = 0;
        if (!Read<uint>(ref mission) ||
            !Read<uint>(ref count) ||
            !Read<uint>(ref missionType) ||
            !ReadFmtStr(title) ||
            !ReadFmtStr(text))
        {
            return stream.error;
        }
        for (uint i = 0; i < count; i++)
        {
            CDAPSetMissionObjectives.Objective objective = new CDAPSetMissionObjectives.Objective();
            if (!Read<byte>(ref objective.state) ||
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
            !Write<uint>(kind) ||
            !WriteFmtStr(text))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref kind) ||
            !ReadFmtStr(text))
        {
            return stream.error;
        }
        return EndRead(ref read);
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
            !Write<uint>(ship) ||
            !Write<byte>(requestType) ||
            !Write<sbyte>(response) ||
            !Write<sbyte>(param))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref ship) ||
            !Read<byte>(ref requestType) ||
            !Read<sbyte>(ref response) ||
            !Read<sbyte>(ref param))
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
            !Write<PacketVector>(position) ||
            !Write<PacketQuaternion>(orientation))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<PacketVector>(ref position) ||
            !Read<PacketQuaternion>(ref orientation))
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
            !Write<uint>(sender) ||
            !Write<uint>(receiver) ||
            !Write<uint>(voice) ||
            !Write<bool>(hasCostume))
        {
            return PACKET_E_WRITE;
        }

        if (hasCostume)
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

        if (!Write<uint>(name) ||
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

        byte packedRadioSilence = (byte)PacketTruncate((double)radioSilence * (double)0.1f * 255.0);
        if (!Write<ushort>((ushort)kind) ||
            !Write<byte>(packedRadioSilence))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref sender) ||
            !Read<uint>(ref receiver) ||
            !Read<uint>(ref voice) ||
            !Read<bool>(ref hasCostume))
        {
            return stream.error;
        }

        costume.leftHand = 0;
        costume.rightHand = 0;
        if (hasCostume)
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
        ushort packedKind = 0;
        byte packedRadioSilence = 0;
        if (!Read<uint>(ref name) ||
            !Read<sbyte>(ref lineCount) ||
            !ReadArray(ref lines, (uint)(int)lineCount) ||
            !Read<ushort>(ref packedKind) ||
            !Read<byte>(ref packedRadioSilence))
        {
            return stream.error;
        }
        kind = packedKind;
        radioSilence = (float)(packedRadioSilence * (10.0 / 255.0));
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
            !Write<uint>(spaceMusic) ||
            !Write<uint>(dangerMusic) ||
            !Write<uint>(battleMusic) ||
            !Write<uint>(overrideMusic) ||
            !Write<bool>(playOnce) ||
            !Write<float>(crossFadeDuration))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref spaceMusic) ||
            !Read<uint>(ref dangerMusic) ||
            !Read<uint>(ref battleMusic) ||
            !Read<uint>(ref overrideMusic) ||
            !Read<bool>(ref playOnce) ||
            !Read<float>(ref crossFadeDuration))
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

    public void SetName(string? @string, uint player)
    {
        this.player = player;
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
            !Write<uint>(action) ||
            !Write<uint>(player) ||
            !Write<byte>(quiet) ||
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
        if (!Read<uint>(ref action) ||
            !Read<uint>(ref player) ||
            !Read<byte>(ref quiet) ||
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
            !Write<byte>(reason))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<byte>(ref reason))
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
    public static void RegisterServerPackets(CDAPacketFactory factory)
    {
        factory.Register(FLPACKET_SERVER_CONNECTRESPONSE, CreatePacketOf<CDAPConnectResponse>);
        factory.Register(FLPACKET_SERVER_LOGINRESPONSE, CreatePacketOf<CDAPLoginResponse>);
        factory.Register(FLPACKET_SERVER_DAMAGEOBJECT, CreatePacketOf<CDAPDamageSpaceObj>);
        factory.Register(FLPACKET_SERVER_DESTROYOBJECT, CreatePacketOf<CDAPDestroyObject>);
        factory.Register(FLPACKET_SERVER_CREATESHIP, CreatePacketOf<CDAPCreateShip>);
        factory.Register(FLPACKET_SERVER_REQUEST_RETURNED, CreatePacketOf<CDAPRequestReturned>);
        factory.Register(FLPACKET_SERVER_CHARACTERINFO, CreatePacketOf<CDAPCharacterInfo>);
        factory.Register(FLPACKET_SERVER_LAUNCH, CreatePacketOf<CDAPLaunch>);
        factory.Register(FLPACKET_SERVER_CHARSELECTVERIFIED, CreatePacketOf<CDAPCharSelectVerified>);
        factory.Register(FLPACKET_SERVER_ACTIVATEOBJECT, CreatePacketOf<CDAPActivateObject>);
        factory.Register(FLPACKET_SERVER_LAND, CreatePacketOf<CDAPLand>);
        factory.Register(FLPACKET_SERVER_GFCOMPLETENEWSBROADCASTLIST, CreatePacketOf<CDAPGFCompleteNewsBroadcastList>);
        factory.Register(FLPACKET_SERVER_GFCOMPLETEMISSIONCOMPUTERLIST, CreatePacketOf<CDAPGFCompleteMissionComputerList>);
        factory.Register(FLPACKET_SERVER_GFCOMPLETECHARLIST, CreatePacketOf<CDAPGFCompleteCharList>);
        factory.Register(FLPACKET_SERVER_GFCOMPLETESCRIPTBEHAVIORLIST, CreatePacketOf<CDAPGFCompleteScriptBehaviorList>);
        factory.Register(FLPACKET_SERVER_GFCOMPLETEAMBIENTSCRIPTLIST, CreatePacketOf<CDAPGFCompleteAmbientScriptList>);
        factory.Register(FLPACKET_SERVER_SYSTEM_SWITCH_OUT, CreatePacketOf<CDAPSystemSwitchOut>);
        factory.Register(FLPACKET_SERVER_SYSTEM_SWITCH_IN, CreatePacketOf<CDAPSystemSwitchIn>);
        factory.Register(FLPACKET_SERVER_SETSHIPARCH, CreatePacketOf<CDAPSetShipArch>);
        factory.Register(FLPACKET_SERVER_SETEQUIPMENT, CreatePacketOf<CDAPSetEquipment>);
        factory.Register(FLPACKET_SERVER_REQUESTCREATESHIPRESP, CreatePacketOf<CDAPRequestCreateShipResp>);
        factory.Register(FLPACKET_SERVER_SETSTARTROOM, CreatePacketOf<CDAPSetStartRoom>);
        factory.Register(FLPACKET_SERVER_GFDESTROYCHARACTER, CreatePacketOf<CDAPGFDestroyCharacter>);
        factory.Register(FLPACKET_SERVER_GFDESTROYNEWSBROADCAST, CreatePacketOf<CDAPGFDestroyNewsBroadcast>);
        factory.Register(FLPACKET_SERVER_GFDESTROYMISSIONCOMPUTER, CreatePacketOf<CDAPGFDestroyMissionComputer>);
        factory.Register(FLPACKET_SERVER_GFDESTROYSCRIPTBEHAVIOR, CreatePacketOf<CDAPGFDestroyScriptBehavior>);
        factory.Register(FLPACKET_SERVER_GFDESTROYAMBIENTSCRIPT, CreatePacketOf<CDAPGFDestroyAmbientScript>);
        factory.Register(FLPACKET_SERVER_GFSCRIPTBEHAVIOR, CreatePacketOf<CDAPGFScriptBehavior>);
        factory.Register(FLPACKET_SERVER_GFUPDATEAMBIENTSCRIPT, CreatePacketOf<CDAPGFUpdateAmbientScript>);
        factory.Register(FLPACKET_SERVER_MISSIONSAVEA, CreatePacketOf<CDAPMissionSaveA>);
        factory.Register(FLPACKET_SERVER_GFUPDATEMISSIONCOMPUTER, CreatePacketOf<CDAPGFUpdateMissionComputer>);
        factory.Register(FLPACKET_SERVER_GFUPDATENEWSBROADCAST, CreatePacketOf<CDAPGFUpdateNewsBroadcast>);
        factory.Register(FLPACKET_SERVER_GFMISSIONVENDORACCEPTANCE, CreatePacketOf<CDAPGFMissionVendorAcceptance>);
        factory.Register(FLPACKET_SERVER_GFMISSIONVENDORWHYEMPTY, CreatePacketOf<CDAPGFMissionVendorWhyEmpty>);
        factory.Register(FLPACKET_SERVER_GFUPDATECHAR, CreatePacketOf<CDAPGFUpdateChar>);
        factory.Register(FLPACKET_SERVER_CREATELOOT, CreatePacketOf<CDAPCreateLoot>);
        factory.Register(FLPACKET_SERVER_SETREPUTATION, CreatePacketOf<CDAPSetReputation>);
        factory.Register(FLPACKET_SERVER_CREATEMINE, CreatePacketOf<CDAPCreateMine>);
        factory.Register(FLPACKET_SERVER_CREATECOUNTER, CreatePacketOf<CDAPCreateCounter>);
        factory.Register(FLPACKET_SERVER_EXPLODEASTEROIDMINE, CreatePacketOf<CDAPExplodeAsteroidMine>);
        factory.Register(FLPACKET_SERVER_LOADHINT, CreatePacketOf<CDAPLoadHint>);
        factory.Register(FLPACKET_SERVER_SETDIRECTIVE, CreatePacketOf<CDAPSetDirective>);
        factory.Register(FLPACKET_SERVER_CREATEGUIDED, CreatePacketOf<CDAPCreateGuided>);
        factory.Register(FLPACKET_SERVER_ITEMTRACTORED, CreatePacketOf<CDAPItemTractored>);
        factory.Register(FLPACKET_SERVER_SETREMOVEITEM, CreatePacketOf<CDAPSetRemoveItem>);
        factory.Register(FLPACKET_SERVER_SETADDITEM, CreatePacketOf<CDAPSetAddItem>);
        factory.Register(FLPACKET_SERVER_SETCASH, CreatePacketOf<CDAPSetCash>);
        factory.Register(FLPACKET_SERVER_REQUESTSPACESCRIPT, CreatePacketOf<CDAPRequestSpaceScript>);
        factory.Register(FLPACKET_SERVER_SETMISSIONOBJECTIVESTATE, CreatePacketOf<CDAPSetMissionObjectiveState>);
        factory.Register(FLPACKET_SERVER_MARKOBJ, CreatePacketOf<CDAPMarkObj>);
        factory.Register(FLPACKET_SERVER_SETMISSIONOBJECTIVES, CreatePacketOf<CDAPSetMissionObjectives>);
        factory.Register(FLPACKET_SERVER_SET_CAMERA, CreatePacketOf<CDAPSetCamera>);
        factory.Register(FLPACKET_SERVER_REVERT_CAMERA, CreatePacketOf<CDAPRevertCamera>);
        factory.Register(FLPACKET_SERVER_SET_MISSION_MESSAGE, CreatePacketOf<CDAPSetMissionMessage>);
        factory.Register(FLPACKET_SERVER_BURNFUSE, CreatePacketOf<CDAPBurnFuse>);
        factory.Register(FLPACKET_SERVER_CREATESOLAR, CreatePacketOf<CDAPCreateSolar>);
        factory.Register(FLPACKET_SERVER_SETCOLLISIONGROUPS, CreatePacketOf<CDAPSetCollisionGroups>);
        factory.Register(FLPACKET_SERVER_SETHULLSTATUS, CreatePacketOf<CDAPSetHullStatus>);
        factory.Register(FLPACKET_SERVER_SENDCOMM, CreatePacketOf<CDAPSendComm>);
        factory.Register(FLPACKET_SERVER_USE_ITEM, CreatePacketOf<CDAPUseItem>);
        factory.Register(FLPACKET_SERVER_SCANNOTIFY, CreatePacketOf<CDAPScanNotify>);
        factory.Register(FLPACKET_SERVER_PLAYERLIST, CreatePacketOf<CDAPPlayerList>);
        factory.Register(FLPACKET_SERVER_REMOTEOBJECTCARGOUPDATE, CreatePacketOf<CDAPRemoteObjectCargoUpdate>);
        factory.Register(FLPACKET_SERVER_MISCOBJUPDATE, CreatePacketOf<CDAPMiscObjUpdate>);
        factory.Register(FLPACKET_SERVER_FORMATION_UPDATE, CreatePacketOf<CDAPFormationUpdate>);
        factory.Register(FLPACKET_SERVER_OBJECTCARGOUPDATE, CreatePacketOf<CDAPObjectCargoUpdate>);
        factory.Register(FLPACKET_SERVER_SENDNNMESSAGE, CreatePacketOf<CDAPSendNNMessage>);
        factory.Register(FLPACKET_SERVER_SET_MUSIC, CreatePacketOf<CDAPSetMusic>);
        factory.Register(FLPACKET_SERVER_CANCEL_MUSIC, CreatePacketOf<CDAPCancelMusic>);
        factory.Register(FLPACKET_SERVER_PLAY_SOUND_EFFECT, CreatePacketOf<CDAPPlaySoundEffect>);
    }
}

internal static partial class FLPacketServer_cpp
{
    public const int CREATESHIP_USING_TRADELANE = 0x01;
    public const int CREATESHIP_FLAGGED = 0x02;
    public const int CREATESHIP_PLAYER = 0x04;
    public const int SETREPUTATION_AFFILIATION = 0x01;
}
