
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
            !WriteByte(response))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadByte(ref response))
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
            !WriteUInt32(reputation) ||
            !WriteBool(accepted))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref reputation) ||
            !ReadBool(ref accepted))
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
        if (!WriteUInt32(0) ||
            !WriteUInt32(character.id) ||
            !WriteUInt32(character.client) ||
            !WriteUInt32(character.room) ||
            !WriteUInt32(character.individualName) ||
            !WriteInt32(character.affiliation) ||
            !WriteWideText(character.name) ||
            !WriteUInt32(costume.head) ||
            !WriteUInt32(costume.body) ||
            !WriteUInt32(costume.leftHand) ||
            !WriteUInt32(costume.rightHand) ||
            !WriteInt32(costume.accessories) ||
            !WriteUInt32s(costume.accessory, (uint)costume.accessories) ||
            !WriteAnsiText(character.script) ||
            !WriteInt32(character.behavior) ||
            !WriteAnsiText(character.placement) ||
            !WriteInt32(character.occupancy) ||
            !WriteInt32(character.posture) ||
            !WriteUInt32(character.voice))
        {
            return PACKET_E_WRITE;
        }
        WriteSizeAt(sizeAt);
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint size = 0;
        if (!ReadUInt32(ref size) ||
            !CanRead(size))
        {
            return stream.error;
        }

        uint end = stream.size + size;
        ref Costume costume = ref character.costume;
        uint accessories = 0;
        if (!ReadUInt32(ref character.id) ||
            !ReadUInt32(ref character.client) ||
            !ReadUInt32(ref character.room) ||
            !ReadUInt32(ref character.individualName) ||
            !ReadInt32(ref character.affiliation) ||
            !ReadWideText(ref character.name) ||
            !ReadUInt32(ref costume.head) ||
            !ReadUInt32(ref costume.body) ||
            !ReadUInt32(ref costume.leftHand) ||
            !ReadUInt32(ref costume.rightHand) ||
            !ReadUInt32(ref accessories))
        {
            return stream.error;
        }
        if (accessories > Costume.MAX_ACCESSORIES)
        {
            return PACKET_E_TOO_LONG;
        }
        uint[] accessoryIds = new uint[accessories];
        bool accessoriesRead = ReadUInt32s(accessoryIds, accessories);
        costume.set_accessories(accessoryIds);
        if (!accessoriesRead ||
            !ReadAnsiText(ref character.script) ||
            !ReadInt32(ref character.behavior) ||
            !ReadAnsiText(ref character.placement) ||
            !ReadInt32(ref character.occupancy) ||
            !ReadInt32(ref character.posture) ||
            !ReadUInt32(ref character.voice))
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
            name = Text.BeforeNul(@string);
        }
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        CreateShipFlags flags = 0;
        if (usingTradelane)
        {
            flags |= CreateShipFlags.UsingTradelane;
        }
        if (ownerPlayer != 0)
        {
            flags |= CreateShipFlags.Player;
        }
        if (flagged)
        {
            flags |= CreateShipFlags.Flagged;
        }

        if (!BeginWrite(buffer, maxSize) ||
            !SerializeObject() ||
            !WriteByte((byte)flags) ||
            !WriteVector(velocity) ||
            !WriteByte(rank))
        {
            return PACKET_E_WRITE;
        }

        if (flags.HasFlag(CreateShipFlags.Player))
        {
            string text = name ?? "";
            if (!WriteByte((byte)ownerPlayer) ||
                !WriteUInt16(groupID) ||
                !WriteByte((byte)text.Length) || !WriteChars(text, (uint)text.Length))
            {
                return PACKET_E_WRITE;
            }
        }
        else if (!WriteFmtStr(firstName) || !WriteFmtStr(secondName))
        {
            return PACKET_E_WRITE;
        }

        if (!WriteUInt32(affiliation) || !WriteSByte(PackUnit(attitude)))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        byte bits = 0;
        if (!UnSerializeObject() ||
            !ReadByte(ref bits))
        {
            return stream.error;
        }
        CreateShipFlags flags = (CreateShipFlags)bits;
        if (flags.HasFlag(CreateShipFlags.UsingTradelane))
        {
            usingTradelane = true;
        }
        if (flags.HasFlag(CreateShipFlags.Flagged))
        {
            flagged = true;
        }
        if (!ReadVector(ref velocity) ||
            !ReadByte(ref rank))
        {
            return stream.error;
        }

        if (flags.HasFlag(CreateShipFlags.Player))
        {
            if (!ReadByte(ref ownerPlayer) ||
                !ReadUInt16(ref groupID))
            {
                return stream.error;
            }
            sbyte length = 0;
            if (!ReadSByte(ref length))
            {
                return stream.error;
            }
            string text = "";
            if (!ReadChars(ref text, (uint)(int)length))
            {
                return stream.error;
            }
            name = Text.BeforeNul(text);
        }
        else if (!ReadFmtStr(firstName) || !ReadFmtStr(secondName))
        {
            return stream.error;
        }

        sbyte packedAttitude = 0;
        if (!ReadUInt32(ref affiliation) ||
            !ReadSByte(ref packedAttitude))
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
            !WriteBool(flagged))
        {
            return PACKET_E_WRITE;
        }
        if (!WriteUInt32(affiliation) ||
            !WriteSByte(PackUnit(attitude)) ||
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
            !ReadBool(ref flagged))
        {
            return stream.error;
        }
        sbyte packedAttitude = 0;
        if (!ReadUInt32(ref affiliation) ||
            !ReadSByte(ref packedAttitude))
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
            !WriteUInt16(Archetype.LargeIDToSmallID(archID)) ||
            !WriteUInt32(ownerID) ||
            !WriteUInt16(launcherID) ||
            !WriteUInt32(targetID) ||
            !WriteUInt16(targetSubObj) ||
            !WriteUInt32(id) ||
            !WriteVector(position) ||
            !WriteSByte(PackUnit(orientation.x)) ||
            !WriteSByte(PackUnit(orientation.y)) ||
            !WriteSByte(PackUnit(orientation.z)) ||
            !WriteSByte(PackUnit(orientation.w)))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        ushort smallID = 0;
        if (!ReadUInt16(ref smallID))
        {
            return stream.error;
        }
        archID = Archetype.SmallIDToLargeID(smallID);

        sbyte x = 0;
        sbyte y = 0;
        sbyte z = 0;
        sbyte w = 0;
        if (!ReadUInt32(ref ownerID) ||
            !ReadUInt16(ref launcherID) ||
            !ReadUInt32(ref targetID) ||
            !ReadUInt16(ref targetSubObj) ||
            !ReadUInt32(ref id) ||
            !ReadVector(ref position) ||
            !ReadSByte(ref x) ||
            !ReadSByte(ref y) ||
            !ReadSByte(ref z) ||
            !ReadSByte(ref w))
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
            !WriteUInt32(id) ||
            !WriteUInt16(Archetype.LargeIDToSmallID(archID)) ||
            !WriteUInt32(ownerID) ||
            !WriteUInt16(launcherID) ||
            !WriteVector(position))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        ushort smallID = 0;
        if (!ReadUInt32(ref id) ||
            !ReadUInt16(ref smallID))
        {
            return stream.error;
        }
        archID = Archetype.SmallIDToLargeID(smallID);

        if (!ReadUInt32(ref ownerID) ||
            !ReadUInt16(ref launcherID) ||
            !ReadVector(ref position))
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
            !WriteUInt32(archID) ||
            !WriteUInt32(id) ||
            !WriteUInt32(ownerID) ||
            !WriteUInt16(launcherID) ||
            !WriteQuaternion(orientation) ||
            !WriteVector(position) ||
            !WriteVector(velocity) ||
            !WriteVector(angularVelocity))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref archID) ||
            !ReadUInt32(ref id) ||
            !ReadUInt32(ref ownerID) ||
            !ReadUInt16(ref launcherID) ||
            !ReadQuaternion(ref orientation) ||
            !ReadVector(ref position) ||
            !ReadVector(ref velocity) ||
            !ReadVector(ref angularVelocity))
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
        byte count = (byte)items.Count;
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(ownerID) ||
            !WriteByte(reason) ||
            !WriteByte(count))
        {
            return PACKET_E_WRITE;
        }

        if (count > 0)
        {
            foreach (CDAPCreateLoot.Item item in items)
            {
                if (!WriteUInt32(item.id) ||
                    !WriteUInt16(Archetype.LargeIDToSmallID(item.contentsArchID)) ||
                    !WriteSingle(item.contentsHitPts) ||
                    !WriteUInt16(item.units) ||
                    !WriteUInt16(Archetype.LargeIDToSmallID(item.archID)) ||
                    !WriteSingle(item.hitPts) ||
                    !WriteUInt32(item.name) ||
                    !WriteVector(item.position) ||
                    !WriteBool(item.flagged) ||
                    !WriteBool(item.temporary))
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
        if (!ReadUInt32(ref ownerID) ||
            !ReadByte(ref reason) ||
            !ReadByte(ref count))
        {
            return stream.error;
        }

        for (uint i = 0; i < count; i++)
        {
            CDAPCreateLoot.Item item = new CDAPCreateLoot.Item();
            ushort smallID04 = 0;
            ushort smallID10 = 0;
            if (!ReadUInt32(ref item.id) ||
                !ReadUInt16(ref smallID04) ||
                !ReadSingle(ref item.contentsHitPts) ||
                !ReadUInt16(ref item.units) ||
                !ReadUInt16(ref smallID10) ||
                !ReadSingle(ref item.hitPts) ||
                !ReadUInt32(ref item.name) ||
                !ReadVector(ref item.position) ||
                !ReadBool(ref item.flagged) ||
                !ReadBool(ref item.temporary))
            {
                return stream.error;
            }
            item.contentsArchID = Archetype.SmallIDToLargeID(smallID04);
            item.archID = Archetype.SmallIDToLargeID(smallID10);
            items.Add(item);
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
            !WriteUInt32(asteroid) ||
            !WriteVector(position))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref asteroid) ||
            !ReadVector(ref position))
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
            !WriteUInt32(@object) ||
            !WriteBool(damage.destroyed) ||
            !WriteInt32((int)damage.cause) ||
            !WriteUInt32(damage.inflictorID) ||
            !WriteUInt16((ushort)damage.damageEntries.Count))
        {
            return PACKET_E_WRITE;
        }
        foreach (DamageEntry entry in damage.damageEntries)
        {
            if (!WriteUInt16(entry.subObj) ||
                !WriteByte((byte)entry.fate) ||
                !WriteSingle(entry.health))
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
        if (!ReadUInt32(ref @object) ||
            !ReadBool(ref damage.destroyed) ||
            !ReadInt32(ref cause))
        {
            return stream.error;
        }
        damage.cause = (DamageCause)cause;
        if (!ReadUInt32(ref damage.inflictorID) ||
            !ReadUInt16(ref count))
        {
            return stream.error;
        }
        for (uint i = 0; i < count; i++)
        {
            DamageEntry entry = new DamageEntry();
            byte fate = 0;
            if (!ReadUInt16(ref entry.subObj) ||
                !ReadByte(ref fate) ||
                !ReadSingle(ref entry.health))
            {
                return stream.error;
            }
            entry.fate = (DamageEntry.SubObjFate)fate;
            damage.damageEntries.Add(entry);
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
            !WriteUInt32(@object) ||
            !WriteByte(destroyType))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref @object) ||
            !ReadByte(ref destroyType))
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
            !WriteUInt32(id) ||
            !WriteBool(active) ||
            !WriteUInt32(index))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref id) ||
            !ReadBool(ref active) ||
            !ReadUInt32(ref index))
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
            !WriteUInt32(loot) ||
            !WriteUInt32(ship) ||
            !WriteUInt16(tractor) ||
            !WriteUInt16(count))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref loot) ||
            !ReadUInt32(ref ship) ||
            !ReadUInt16(ref tractor) ||
            !ReadUInt16(ref count))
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
            !WriteUInt32(inflictor) ||
            !WriteUInt32(@object) ||
            !WriteUInt32(fuse) ||
            !WriteUInt16(subObj) ||
            !WriteSingle(fuseTime) ||
            !WriteSingle(lifetime) ||
            !WriteBool(lit))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref inflictor) ||
            !ReadUInt32(ref @object) ||
            !ReadUInt32(ref fuse) ||
            !ReadUInt16(ref subObj) ||
            !ReadSingle(ref fuseTime) ||
            !ReadSingle(ref lifetime) ||
            !ReadBool(ref lit))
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
            !WriteUInt32(ship) ||
            !WriteVector(offset))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref ship) ||
            !ReadVector(ref offset))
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
            !WriteUInt32(directive.kind) ||
            !WriteBool(directive.dockUseIndex) ||
            !WriteSingle(directive.delayTime) ||
            !WriteUInt32(directive.dockTarget) ||
            !WriteUInt32(directive.dockDirectionRing) ||
            !WriteInt32(directive.dockIndex) ||
            !WriteUInt32(directive.paceObject) ||
            !WriteSingle(directive.paceNearDistance) ||
            !WriteSingle(directive.paceFarDistance) ||
            !WriteUInt32(directive.followTarget) ||
            !WriteSingle(directive.followDistance) ||
            !WriteVector(directive.followOffset) ||
            !WriteSingle(directive.followMaxRange) ||
            !WriteUInt32(directive.gotoType) ||
            !WriteVector(directive.gotoPosition) ||
            !WriteUInt32(directive.gotoTarget) ||
            !WriteVector(directive.gotoSpline0) ||
            !WriteVector(directive.gotoSpline1) ||
            !WriteVector(directive.gotoSpline2) ||
            !WriteVector(directive.gotoSpline3) ||
            !WriteSingle(directive.gotoRange) ||
            !WriteSingle(directive.gotoThrust) ||
            !WriteBool(directive.gotoKeepMoving) ||
            !WriteBool(directive.gotoForceCruise) ||
            !WriteBool(directive.gotoNoCruise) ||
            !WriteBool(directive.gotoNoAvoidance))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref directive.kind) ||
            !ReadBool(ref directive.dockUseIndex) ||
            !ReadSingle(ref directive.delayTime) ||
            !ReadUInt32(ref directive.dockTarget) ||
            !ReadUInt32(ref directive.dockDirectionRing) ||
            !ReadInt32(ref directive.dockIndex) ||
            !ReadUInt32(ref directive.paceObject) ||
            !ReadSingle(ref directive.paceNearDistance) ||
            !ReadSingle(ref directive.paceFarDistance) ||
            !ReadUInt32(ref directive.followTarget) ||
            !ReadSingle(ref directive.followDistance) ||
            !ReadVector(ref directive.followOffset) ||
            !ReadSingle(ref directive.followMaxRange) ||
            !ReadUInt32(ref directive.gotoType) ||
            !ReadVector(ref directive.gotoPosition) ||
            !ReadUInt32(ref directive.gotoTarget) ||
            !ReadVector(ref directive.gotoSpline0) ||
            !ReadVector(ref directive.gotoSpline1) ||
            !ReadVector(ref directive.gotoSpline2) ||
            !ReadVector(ref directive.gotoSpline3) ||
            !ReadSingle(ref directive.gotoRange) ||
            !ReadSingle(ref directive.gotoThrust) ||
            !ReadBool(ref directive.gotoKeepMoving) ||
            !ReadBool(ref directive.gotoForceCruise) ||
            !ReadBool(ref directive.gotoNoCruise) ||
            !ReadBool(ref directive.gotoNoAvoidance))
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
            !WriteUInt32(ship) ||
            !WriteUInt16(id) ||
            !WriteUInt16(count))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref ship) ||
            !ReadUInt16(ref id) ||
            !ReadUInt16(ref count))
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
            !WriteUInt32(@object) ||
            !WriteByte(mark))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref @object) ||
            !ReadByte(ref mark))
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
        flags |= MiscObjFields.Ship;
        this.ship = ship;
    }

    public void SetPlayer(uint player)
    {
        flags |= MiscObjFields.Player;
        this.player = player;
    }

    public void SetAffiliation(uint affiliation)
    {
        flags |= MiscObjFields.Affiliation;
        this.affiliation = affiliation;
    }

    public void SetGroup(uint group)
    {
        flags |= MiscObjFields.Group;
        this.group = group;
    }

    public void SetMission(uint mission, uint setBy)
    {
        flags |= MiscObjFields.Mission;
        this.mission = mission;
        this.setBy = setBy;
    }

    public void SetMotd(string motd)
    {
        flags |= MiscObjFields.Motd;
        this.motd = motd;
    }

    public void SetSystem(uint system)
    {
        flags |= MiscObjFields.System;
        this.system = system;
    }

    public void SetRank(ushort rank)
    {
        flags |= MiscObjFields.Rank;
        this.rank = rank;
    }

    public void AddFormationShip(uint formationShip)
    {
        flags |= MiscObjFields.Formation;
        formation.Add(formationShip);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt16((ushort)flags) ||
            (flags.HasFlag(MiscObjFields.Ship) && !WriteUInt32(ship)) ||
            (flags.HasFlag(MiscObjFields.Player) && !WriteUInt32(player)) ||
            (flags.HasFlag(MiscObjFields.Group) && !WriteUInt32(group)) ||
            (flags.HasFlag(MiscObjFields.Mission) && (!WriteUInt32(mission) || !WriteUInt32(setBy))))
        {
            return PACKET_E_WRITE;
        }

        if (flags.HasFlag(MiscObjFields.Motd))
        {
            ushort length = (ushort)motd.Length;
            if (!WriteUInt16(length) ||
                !WriteChars(motd, length))
            {
                return PACKET_E_WRITE;
            }
        }

        if ((flags.HasFlag(MiscObjFields.Affiliation) && !WriteUInt32(affiliation)) ||
            (flags.HasFlag(MiscObjFields.Rank) && !WriteUInt16(rank)) ||
            (flags.HasFlag(MiscObjFields.System) && !WriteUInt32(system)))
        {
            return PACKET_E_WRITE;
        }

        if (flags.HasFlag(MiscObjFields.Formation))
        {
            if (!WriteByte((byte)formation.Count))
            {
                return PACKET_E_WRITE;
            }
            foreach (uint formationShip in formation)
            {
                if (!WriteUInt32(formationShip))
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
        ushort bits = 0;
        if (!ReadUInt16(ref bits))
        {
            return stream.error;
        }
        flags = (MiscObjFields)bits;
        if ((flags.HasFlag(MiscObjFields.Ship) && !ReadUInt32(ref ship)) ||
            (flags.HasFlag(MiscObjFields.Player) && !ReadUInt32(ref player)) ||
            (flags.HasFlag(MiscObjFields.Group) && !ReadUInt32(ref group)) ||
            (flags.HasFlag(MiscObjFields.Mission) && (!ReadUInt32(ref mission) || !ReadUInt32(ref setBy))))
        {
            return stream.error;
        }

        if (flags.HasFlag(MiscObjFields.Motd))
        {
            ushort length = 0;
            string text = "";
            if (!ReadUInt16(ref length) ||
                !ReadChars(ref text, length))
            {
                return stream.error;
            }
            motd = Text.BeforeNul(text);
        }

        if ((flags.HasFlag(MiscObjFields.Affiliation) && !ReadUInt32(ref affiliation)) ||
            (flags.HasFlag(MiscObjFields.Rank) && !ReadUInt16(ref rank)) ||
            (flags.HasFlag(MiscObjFields.System) && !ReadUInt32(ref system)))
        {
            return stream.error;
        }

        if (flags.HasFlag(MiscObjFields.Formation))
        {
            byte count = 0;
            if (!ReadByte(ref count))
            {
                return stream.error;
            }
            for (uint i = 0; i < count; i++)
            {
                uint formationShip = 0;
                if (!ReadUInt32(ref formationShip))
                {
                    return stream.error;
                }
                formation.Add(formationShip);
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
            !WriteUInt32(@object) ||
            !WriteUInt32(archID) ||
            !WriteUInt16(id) ||
            !WriteUInt16(count) ||
            !WriteSingle(status) ||
            !WriteBool(temporary))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref @object) ||
            !ReadUInt32(ref archID) ||
            !ReadUInt16(ref id) ||
            !ReadUInt16(ref count) ||
            !ReadSingle(ref status) ||
            !ReadBool(ref temporary))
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
            !WriteUInt32(ship) ||
            !SerializeList())
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref ship) ||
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
            !WriteUInt32(ship) ||
            !WriteUInt32(from) ||
            !WriteUInt32(dock) ||
            !WriteVector(position) ||
            !WriteQuaternion(orientation))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref ship) ||
            !ReadUInt32(ref from) ||
            !ReadUInt32(ref dock) ||
            !ReadVector(ref position) ||
            !ReadQuaternion(ref orientation))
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
            !WriteUInt32(ship) ||
            !WriteUInt32(gateType) ||
            !WriteVector(position) ||
            !WriteQuaternion(orientation))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref ship) ||
            !ReadUInt32(ref gateType) ||
            !ReadVector(ref position) ||
            !ReadQuaternion(ref orientation))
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
            !WriteBool(response) ||
            !WriteUInt32(ship))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadBool(ref response) ||
            !ReadUInt32(ref ship))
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

    public void SetHardpoint(string @string)
    {
        if (@string.Length > 0)
        {
            hardpoint = AnsiText(@string);
        }
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        byte[] terminated = TerminatedAnsi(hardpoint);
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(archID) ||
            !WriteUInt32(id) ||
            !WriteUInt32(count) ||
            !WriteSingle(status) ||
            !WriteBool(equipped) ||
            !WriteBool(temporary) ||
            !WriteUInt32(combined) ||
            !WriteUInt32((uint)terminated.Length) ||
            !WriteBytes(terminated, (uint)terminated.Length))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint hardpointLength = 0;
        if (!ReadUInt32(ref archID) ||
            !ReadUInt32(ref id) ||
            !ReadUInt32(ref count) ||
            !ReadSingle(ref status) ||
            !ReadBool(ref equipped) ||
            !ReadBool(ref temporary) ||
            !ReadUInt32(ref combined) ||
            !ReadUInt32(ref hardpointLength) ||
            !ReadTerminatedAnsi(ref hardpoint, hardpointLength))
        {
            return stream.error;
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

    public void SetName(string @string)
    {
        if (@string.Length > 0)
        {
            name = @string;
        }
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        SetReputationFlags flags = 0;
        if (affiliation != 0xFFFFFFFF)
        {
            flags = SetReputationFlags.Affiliation;
        }

        if (!BeginWrite(buffer, maxSize) ||
            !WriteByte((byte)flags) ||
            !WriteUInt32(target) ||
            (flags.HasFlag(SetReputationFlags.Affiliation) && !WriteUInt32(affiliation)) ||
            !WriteSingle(attitude))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        byte bits = 0;
        if (!ReadByte(ref bits) ||
            !ReadUInt32(ref target))
        {
            return stream.error;
        }
        SetReputationFlags flags = (SetReputationFlags)bits;
        if (flags.HasFlag(SetReputationFlags.Affiliation))
        {
            if (!ReadUInt32(ref affiliation))
            {
                return stream.error;
            }
        }
        else
        {
            affiliation = 0xFFFFFFFF;
        }

        if (!ReadSingle(ref attitude))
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

    public void SetScript(string @string)
    {
        if (@string.Length > 0)
        {
            script = AnsiText(@string.Length > MAX_SCRIPT_LENGTH ? @string.Substring(0, MAX_SCRIPT_LENGTH) : @string);
        }
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        byte[] terminated = TerminatedAnsi(script);
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(@object) ||
            !WriteUInt32((uint)terminated.Length) ||
            !WriteBytes(terminated, (uint)terminated.Length))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint scriptLength = 0;
        if (!ReadUInt32(ref @object) ||
            !ReadUInt32(ref scriptLength) ||
            !ReadTerminatedAnsi(ref script, scriptLength))
        {
            return stream.error;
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
            !WriteUInt32(mission) ||
            !WriteUInt32(index) ||
            !WriteUInt16(state))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref mission) ||
            !ReadUInt32(ref index) ||
            !ReadUInt16(ref state))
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
            objectives.Add(objective);
        }
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(mission) ||
            !WriteUInt32((uint)objectives.Count) ||
            !WriteUInt32(missionType) ||
            !WriteFmtStr(title) ||
            !WriteFmtStr(text))
        {
            return PACKET_E_WRITE;
        }

        foreach (CDAPSetMissionObjectives.Objective? objective in objectives)
        {
            if (!WriteByte(objective!.state) ||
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
        if (!ReadUInt32(ref mission) ||
            !ReadUInt32(ref count) ||
            !ReadUInt32(ref missionType) ||
            !ReadFmtStr(title) ||
            !ReadFmtStr(text))
        {
            return stream.error;
        }
        for (uint i = 0; i < count; i++)
        {
            CDAPSetMissionObjectives.Objective objective = new CDAPSetMissionObjectives.Objective();
            if (!ReadByte(ref objective.state) ||
                !ReadFmtStr(objective.text))
            {
                return stream.error;
            }
            objectives.Add(objective);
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
            !WriteUInt32(kind) ||
            !WriteFmtStr(text))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref kind) ||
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
            !WriteUInt32(ship) ||
            !WriteByte(requestType) ||
            !WriteSByte(response) ||
            !WriteSByte(param))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref ship) ||
            !ReadByte(ref requestType) ||
            !ReadSByte(ref response) ||
            !ReadSByte(ref param))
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
            !WriteVector(position) ||
            !WriteQuaternion(orientation))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadVector(ref position) ||
            !ReadQuaternion(ref orientation))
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
            !WriteUInt32(hint.type) ||
            !WriteUInt32(costume.head) ||
            !WriteUInt32(costume.body) ||
            !WriteUInt32(costume.leftHand) ||
            !WriteUInt32(costume.rightHand) ||
            !WriteInt32(costume.accessories) ||
            !WriteUInt32s(costume.accessory, (uint)costume.accessories))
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
        if (!ReadUInt32(ref hint.type) ||
            !ReadUInt32(ref costume.head) ||
            !ReadUInt32(ref costume.body) ||
            !ReadUInt32(ref costume.leftHand) ||
            !ReadUInt32(ref costume.rightHand) ||
            !ReadUInt32(ref accessories))
        {
            return stream.error;
        }

        if (hint.type != 1)
        {
            return PACKET_E_INVALID_ARG;
        }
        if (accessories > Costume.MAX_ACCESSORIES)
        {
            return PACKET_E_TOO_LONG;
        }
        uint[] accessoryIds = new uint[accessories];
        bool accessoriesRead = ReadUInt32s(accessoryIds, accessories);
        costume.set_accessories(accessoryIds);
        if (!accessoriesRead)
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
            !WriteUInt32(sender) ||
            !WriteUInt32(receiver) ||
            !WriteUInt32(voice) ||
            !WriteBool(hasCostume))
        {
            return PACKET_E_WRITE;
        }

        if (hasCostume)
        {
            if (!WriteUInt32(costume.head) ||
                !WriteUInt32(costume.body) ||
                !WriteByte((byte)costume.accessories))
            {
                return PACKET_E_WRITE;
            }
            for (int i = 0; i < costume.accessories; i++)
            {
                if (!WriteUInt32(costume.accessory[i]))
                {
                    return PACKET_E_WRITE;
                }
            }
        }

        if (!WriteUInt32(name) ||
            !WriteSByte(lineCount))
        {
            return PACKET_E_WRITE;
        }
        for (int i = 0; i < lineCount; i++)
        {
            if (!WriteUInt32(lines![i]))
            {
                return PACKET_E_WRITE;
            }
        }

        byte packedRadioSilence = (byte)PacketTruncate((double)radioSilence * (double)0.1f * 255.0);
        if (!WriteUInt16((ushort)kind) ||
            !WriteByte(packedRadioSilence))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref sender) ||
            !ReadUInt32(ref receiver) ||
            !ReadUInt32(ref voice) ||
            !ReadBool(ref hasCostume))
        {
            return stream.error;
        }

        costume.leftHand = 0;
        costume.rightHand = 0;
        if (hasCostume)
        {
            byte accessories = 0;
            if (!ReadUInt32(ref costume.head) ||
                !ReadUInt32(ref costume.body) ||
                !ReadByte(ref accessories))
            {
                return stream.error;
            }
            if (accessories > Costume.MAX_ACCESSORIES)
            {
                return PACKET_E_TOO_LONG;
            }
            uint[] accessoryIds = new uint[accessories];
            for (int i = 0; i < accessoryIds.Length; i++)
            {
                if (!ReadUInt32(ref accessoryIds[i]))
                {
                    costume.set_accessories(accessoryIds);
                    return stream.error;
                }
            }
            costume.set_accessories(accessoryIds);
        }
        else
        {
            costume.head = 0;
            costume.body = 0;
            costume.set_accessories(default);
        }

        lines = null;
        ushort packedKind = 0;
        byte packedRadioSilence = 0;
        if (!ReadUInt32(ref name) ||
            !ReadSByte(ref lineCount) ||
            !ReadUInt32Array(ref lines, (uint)(int)lineCount) ||
            !ReadUInt16(ref packedKind) ||
            !ReadByte(ref packedRadioSilence))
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
            !WriteUInt32(spaceMusic) ||
            !WriteUInt32(dangerMusic) ||
            !WriteUInt32(battleMusic) ||
            !WriteUInt32(overrideMusic) ||
            !WriteBool(playOnce) ||
            !WriteSingle(crossFadeDuration))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref spaceMusic) ||
            !ReadUInt32(ref dangerMusic) ||
            !ReadUInt32(ref battleMusic) ||
            !ReadUInt32(ref overrideMusic) ||
            !ReadBool(ref playOnce) ||
            !ReadSingle(ref crossFadeDuration))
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
        name = @string != null ? Text.BeforeNul(@string) : null;
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        string terminated = name != null ? name + '\0' : "";
        byte length = (byte)terminated.Length;
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(action) ||
            !WriteUInt32(player) ||
            !WriteBool(quiet) ||
            !WriteByte(length) ||
            !WriteChars(terminated, length))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        byte length = 0;
        if (!ReadUInt32(ref action) ||
            !ReadUInt32(ref player) ||
            !ReadBool(ref quiet) ||
            !ReadByte(ref length))
        {
            return stream.error;
        }
        if (length > 0)
        {
            string text = "";
            if (!ReadChars(ref text, length))
            {
                return stream.error;
            }
            name = Text.BeforeNul(text);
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
        if (!WriteUInt32(0) ||
            !WriteUInt32(behavior.id) ||
            !WriteUInt32(behavior.room) ||
            !WriteBool(behavior.placeEntities) ||
            !WriteBool(behavior.autoplay) ||
            !WriteBool(behavior.skippable) ||
            !WriteUInt32(behavior.relocateLocation) ||
            !WriteUInt32(behavior.startRoom) ||
            !WriteBool(behavior.bindCharacter) ||
            !WriteInt32(behavior.numCharacters))
        {
            return PACKET_E_WRITE;
        }
        for (int i = 0; i < behavior.numCharacters; i++)
        {
            if (!WriteUInt32(behavior.characters[i]) ||
                !WriteAnsiText(behavior.fixtures[i]))
            {
                return PACKET_E_WRITE;
            }
        }
        if (!WriteInt32(behavior.numStrings))
        {
            return PACKET_E_WRITE;
        }
        for (int i = 0; i < behavior.numStrings; i++)
        {
            if (!WriteAnsiText(behavior.strings[i]) ||
                !WriteInt32(behavior.stringTypes[i]))
            {
                return PACKET_E_WRITE;
            }
        }
        if (!WriteInt32(behavior.offerType) ||
            !WriteUInt32(behavior.user) ||
            !WriteInt32(behavior.responseType) ||
            !WriteFmtStr(behavior.text1) ||
            !WriteFmtStr(behavior.text2) ||
            !WriteUInt32(behavior.rtc))
        {
            return PACKET_E_WRITE;
        }
        WriteSizeAt(sizeAt);
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint size = 0;
        if (!ReadUInt32(ref size) ||
            !CanRead(size))
        {
            return stream.error;
        }

        bool readFlag(ref bool flag)
        {
            byte value = 0;
            if (!ReadByte(ref value))
            {
                return false;
            }
            flag = value == 1;
            return true;
        }

        uint end = stream.size + size;
        uint characters = 0;
        if (!ReadUInt32(ref behavior.id) ||
            !ReadUInt32(ref behavior.room) ||
            !readFlag(ref behavior.placeEntities) ||
            !readFlag(ref behavior.autoplay) ||
            !readFlag(ref behavior.skippable) ||
            !ReadUInt32(ref behavior.relocateLocation) ||
            !ReadUInt32(ref behavior.startRoom) ||
            !readFlag(ref behavior.bindCharacter) ||
            !ReadUInt32(ref characters))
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
            if (!ReadUInt32(ref behavior.characters[i]) ||
                !ReadAnsiText(ref behavior.fixtures[i]))
            {
                return stream.error;
            }
        }
        uint strings = 0;
        if (!ReadUInt32(ref strings))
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
            if (!ReadAnsiText(ref behavior.strings[i]) ||
                !ReadInt32(ref behavior.stringTypes[i]))
            {
                return stream.error;
            }
        }
        if (!ReadInt32(ref behavior.offerType) ||
            !ReadUInt32(ref behavior.user) ||
            !ReadInt32(ref behavior.responseType) ||
            !ReadFmtStr(behavior.text1) ||
            !ReadFmtStr(behavior.text2) ||
            !ReadUInt32(ref behavior.rtc))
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
        if (!WriteUInt32(0) ||
            !WriteUInt32(mission.id) ||
            !WriteUInt32(mission.@base) ||
            !WriteUInt32(mission.offerID) ||
            !WriteUInt32(mission.responseType) ||
            !WriteInt32(mission.type) ||
            !WriteFmtStr(mission.text0) ||
            !WriteFmtStr(mission.text1) ||
            !WriteFmtStr(mission.text2) ||
            !WriteUInt32(mission.reward))
        {
            return PACKET_E_WRITE;
        }
        WriteSizeAt(sizeAt);
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint size = 0;
        if (!ReadUInt32(ref size) ||
            !CanRead(size))
        {
            return stream.error;
        }

        uint end = stream.size + size;
        if (!ReadUInt32(ref mission.id) ||
            !ReadUInt32(ref mission.@base) ||
            !ReadUInt32(ref mission.offerID) ||
            !ReadUInt32(ref mission.responseType) ||
            !ReadInt32(ref mission.type) ||
            !ReadFmtStr(mission.text0) ||
            !ReadFmtStr(mission.text1) ||
            !ReadFmtStr(mission.text2) ||
            !ReadUInt32(ref mission.reward))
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
        if (!WriteUInt32(0) ||
            !WriteUInt32(news.id) ||
            !WriteUInt32(news.@base) ||
            !WriteBool(news.breaking) ||
            !WriteBool(news.autoselect) ||
            !WriteInt32(news.icon) ||
            !WriteFmtStr(news.category) ||
            !WriteFmtStr(news.headline) ||
            !WriteFmtStr(news.text) ||
            !WriteAnsiText(news.logo) ||
            !WriteUInt32(news.audio))
        {
            return PACKET_E_WRITE;
        }
        WriteSizeAt(sizeAt);
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint size = 0;
        if (!ReadUInt32(ref size) ||
            !CanRead(size))
        {
            return stream.error;
        }

        uint end = stream.size + size;
        byte breaking = 0;
        byte autoselect = 0;
        if (!ReadUInt32(ref news.id) ||
            !ReadUInt32(ref news.@base) ||
            !ReadByte(ref breaking) ||
            !ReadByte(ref autoselect) ||
            !ReadInt32(ref news.icon) ||
            !ReadFmtStr(news.category) ||
            !ReadFmtStr(news.headline) ||
            !ReadFmtStr(news.text) ||
            !ReadAnsiText(ref news.logo) ||
            !ReadUInt32(ref news.audio))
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
        if (!WriteUInt32(0) ||
            !WriteUInt32(script.id) ||
            !WriteUInt32(script.room) ||
            !WriteUInt32(script.type) ||
            !WriteBool(script.loop) ||
            !WriteAnsiText(script.name))
        {
            return PACKET_E_WRITE;
        }
        WriteSizeAt(sizeAt);
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint size = 0;
        if (!ReadUInt32(ref size) ||
            !CanRead(size))
        {
            return stream.error;
        }

        uint end = stream.size + size;
        byte loop = 0;
        if (!ReadUInt32(ref script.id) ||
            !ReadUInt32(ref script.room) ||
            !ReadUInt32(ref script.type) ||
            !ReadByte(ref loop) ||
            !ReadAnsiText(ref script.name))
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
        if (!WriteUInt32(0) ||
            !WriteUInt32(acceptance.mission) ||
            !WriteUInt32(acceptance.@base) ||
            !WriteBool(acceptance.accepted) ||
            !WriteFmtStr(acceptance.text))
        {
            return PACKET_E_WRITE;
        }
        WriteSizeAt(sizeAt);
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint size = 0;
        if (!ReadUInt32(ref size) ||
            !CanRead(size))
        {
            return stream.error;
        }

        uint end = stream.size + size;
        byte accepted = 0;
        if (!ReadUInt32(ref acceptance.mission) ||
            !ReadUInt32(ref acceptance.@base) ||
            !ReadByte(ref accepted) ||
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
            !WriteByte(reason))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadByte(ref reason))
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

[global::System.Flags]
internal enum CreateShipFlags : byte
{
    UsingTradelane = 0x01,
    Flagged = 0x02,
    Player = 0x04,
}

[global::System.Flags]
internal enum SetReputationFlags : byte
{
    Affiliation = 0x01,
}
