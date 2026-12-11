using static Liberty.Game.Network.FLPacketCommon_cpp;

namespace Liberty.Game.Network;

public partial class CDAPValuePacket
{
    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(value))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref value))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPValuePairPacket
{
    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(first) ||
            !WriteUInt32(second))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref first) ||
            !ReadUInt32(ref second))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPValueTripletPacket
{
    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(first) ||
            !WriteUInt32(second) ||
            !WriteUInt32(third))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref first) ||
            !ReadUInt32(ref second) ||
            !ReadUInt32(ref third))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPFloatPacket
{
    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteSingle(value))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadSingle(ref value))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPCollisionGroupList
{
    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt16((ushort)groups.Count))
        {
            return PACKET_E_WRITE;
        }
        foreach (CollisionGroupDesc group in groups)
        {
            if (!WriteUInt16(group.id) ||
                !WriteSingle(group.health))
            {
                return PACKET_E_WRITE;
            }
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        groups.Clear();

        ushort count = 0;
        if (!ReadUInt16(ref count))
        {
            return stream.error;
        }
        for (ushort i = 0; i < count; i++)
        {
            CollisionGroupDesc group = default;
            if (!ReadUInt16(ref group.id) ||
                !ReadSingle(ref group.health))
            {
                return stream.error;
            }
            groups.Add(group);
        }
        return EndRead(ref read);
    }
}

public partial class CDAPUpdateObject
{
    public CDAPUpdateObject()
    {
        SetType(FLPACKET_COMMON_UPDATEOBJECT);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteSByte(data.state) ||
            !WriteUInt32(data.objID) ||
            !WriteVector(data.pos) ||
            !WriteSByte(PackUnit(data.dir.x)) ||
            !WriteSByte(PackUnit(data.dir.y)) ||
            !WriteSByte(PackUnit(data.dir.z)) ||
            !WriteSByte(PackUnit(data.dir.w)) ||
            !WriteSByte(PackUnit(data.throttle)) ||
            !WriteSingle(data.timestamp))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        sbyte x = 0, y = 0, z = 0, w = 0, throttle = 0;
        if (!ReadSByte(ref data.state) ||
            !ReadUInt32(ref data.objID) ||
            !ReadVector(ref data.pos) ||
            !ReadSByte(ref x) ||
            !ReadSByte(ref y) ||
            !ReadSByte(ref z) ||
            !ReadSByte(ref w))
        {
            return stream.error;
        }
        data.dir.x = UnpackUnit(x);
        data.dir.y = UnpackUnit(y);
        data.dir.z = UnpackUnit(z);
        data.dir.w = UnpackUnit(w);

        if (!ReadSByte(ref throttle))
        {
            return stream.error;
        }
        data.throttle = UnpackUnit(throttle);

        if (!ReadSingle(ref data.timestamp))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPFireWeapon
{
    public CDAPFireWeapon()
    {
        target = new PacketVector(float.MaxValue, float.MaxValue, float.MaxValue);
        SetType(FLPACKET_COMMON_FIREWEAPON);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(@object))
        {
            return PACKET_E_WRITE;
        }

        FireWeaponFlags flags = 0;
        float x = (float)global::System.Math.Abs((double)target.x);
        if (x < 64.0)
        {
            flags = FireWeaponFlags.XByte;
        }
        else if (x < 8192.0)
        {
            flags = FireWeaponFlags.XShort;
        }
        float y = (float)global::System.Math.Abs((double)target.y);
        if (y < 64.0)
        {
            flags |= FireWeaponFlags.YByte;
        }
        else if (y < 8192.0)
        {
            flags |= FireWeaponFlags.YShort;
        }
        if (global::System.Math.Abs((double)target.z) < 64.0)
        {
            flags |= FireWeaponFlags.ZByte;
        }
        if (hpIds.Count == 1)
        {
            flags |= FireWeaponFlags.OneHardpoint;
        }

        bool writeCoordinate(float value, FireWeaponFlags byteFlag, FireWeaponFlags shortFlag)
        {
            if (flags.HasFlag(byteFlag))
            {
                return WriteSByte((sbyte)PacketTruncate(value * (1.0f / 64.0f) * 127.0));
            }
            if (flags.HasFlag(shortFlag))
            {
                return WriteInt16((short)PacketTruncate(value * (1.0f / 8192.0f) * 32767.0));
            }
            return WriteSingle(value);
        }

        if (!WriteByte((byte)flags) ||
            !writeCoordinate(target.x, FireWeaponFlags.XByte, FireWeaponFlags.XShort) ||
            !writeCoordinate(target.y, FireWeaponFlags.YByte, FireWeaponFlags.YShort) ||
            !writeCoordinate(target.z, FireWeaponFlags.ZByte, FireWeaponFlags.ZShort))
        {
            return PACKET_E_WRITE;
        }

        byte count = (byte)hpIds.Count;
        if (count != 1 && !WriteByte(count))
        {
            return PACKET_E_WRITE;
        }

        foreach (ushort id in hpIds)
        {
            if (!WriteUInt16(id))
            {
                return PACKET_E_WRITE;
            }
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref @object))
        {
            return stream.error;
        }

        byte bits = 0;
        if (!ReadByte(ref bits))
        {
            return stream.error;
        }
        FireWeaponFlags flags = (FireWeaponFlags)bits;

        bool readCoordinate(ref float value, FireWeaponFlags byteFlag, FireWeaponFlags shortFlag)
        {
            if (flags.HasFlag(byteFlag))
            {
                sbyte packed = 0;
                if (!ReadSByte(ref packed))
                {
                    return false;
                }
                value = (float)(packed * (64.0 / 127.0));
                return true;
            }
            if (flags.HasFlag(shortFlag))
            {
                short packed = 0;
                if (!ReadInt16(ref packed))
                {
                    return false;
                }
                value = (float)(packed * (8192.0 / 32767.0));
                return true;
            }
            return ReadSingle(ref value);
        }

        if (!readCoordinate(ref target.x, FireWeaponFlags.XByte, FireWeaponFlags.XShort) ||
            !readCoordinate(ref target.y, FireWeaponFlags.YByte, FireWeaponFlags.YShort) ||
            !readCoordinate(ref target.z, FireWeaponFlags.ZByte, FireWeaponFlags.ZShort))
        {
            return stream.error;
        }

        byte count = 0;
        if (flags.HasFlag(FireWeaponFlags.OneHardpoint))
        {
            count = 1;
        }
        else if (!ReadByte(ref count))
        {
            return stream.error;
        }

        for (byte i = 0; i < count; i++)
        {
            ushort id = 0;
            if (!ReadUInt16(ref id))
            {
                return stream.error;
            }
            hpIds.Add(id);
        }
        return EndRead(ref read);
    }
}

public partial class CDAPSetTarget
{
    public CDAPSetTarget()
    {
        SetType(FLPACKET_COMMON_SETTARGET);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(ship) ||
            !WriteUInt32(target) ||
            !WriteUInt16(slot) ||
            !WriteUInt16(subObjID))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref ship) ||
            !ReadUInt32(ref target) ||
            !ReadUInt16(ref slot) ||
            !ReadUInt16(ref subObjID))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPChatMsg
{
    public CDAPChatMsg()
    {
        SetType(FLPACKET_COMMON_CHATMSG);
    }

    public void SetData(byte[]? bytes, uint size)
    {
        if (bytes != null && size != 0)
        {
            dataSize = size;
            data = new byte[size];
            new global::System.Span<byte>(bytes, 0, (int)size).CopyTo(data);
        }
        else
        {
            dataSize = 0;
            data = null;
        }
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(dataSize) ||
            !WriteBytes(data, dataSize) ||
            !WriteUInt32(to.value()) ||
            !WriteUInt32(from.value()))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        data = null;
        uint toValue = 0, fromValue = 0;
        if (!ReadUInt32(ref dataSize) ||
            !ReadByteArray(ref data, dataSize) ||
            !ReadUInt32(ref toValue) ||
            !ReadUInt32(ref fromValue))
        {
            return stream.error;
        }
        to = ChatIdFromValue(toValue);
        from = ChatIdFromValue(fromValue);
        return EndRead(ref read);
    }
}

public partial class CDAPActivateEquip
{
    public CDAPActivateEquip()
    {
        SetType(FLPACKET_COMMON_ACTIVATEEQUIP);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(ship) ||
            !WriteUInt16(id) ||
            !WriteBool(activate))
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
            !ReadBool(ref activate))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPActivateCruise
{
    public CDAPActivateCruise()
    {
        SetType(FLPACKET_COMMON_ACTIVATECRUISE);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(ship) ||
            !WriteBool(activate) ||
            !WriteBool(disrupted))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref ship) ||
            !ReadBool(ref activate) ||
            !ReadBool(ref disrupted))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPActivateThrusters
{
    public CDAPActivateThrusters()
    {
        SetType(FLPACKET_COMMON_ACTIVATETHRUSTERS);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(ship) ||
            !WriteBool(activate))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref ship) ||
            !ReadBool(ref activate))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPGoTradelane
{
    public CDAPGoTradelane()
    {
        SetType(FLPACKET_COMMON_GOTRADELANE);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(ship) ||
            !WriteUInt32(ring1) ||
            !WriteUInt32(ring2) ||
            !WriteBool(instant))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref ship) ||
            !ReadUInt32(ref ring1) ||
            !ReadUInt32(ref ring2) ||
            !ReadBool(ref instant))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPStopTradelane
{
    public CDAPStopTradelane()
    {
        SetType(FLPACKET_COMMON_STOPTRADELANE);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(ship) ||
            !WriteUInt32(ring1) ||
            !WriteUInt32(ring2))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref ship) ||
            !ReadUInt32(ref ring1) ||
            !ReadUInt32(ref ring2))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPPlayerTrade
{
    public CDAPPlayerTrade()
    {
        SetType(FLPACKET_COMMON_PLAYER_TRADE);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteByte((byte)kind))
        {
            return PACKET_E_WRITE;
        }

        bool server = IsMPServer();
        bool done = true;
        switch (kind)
        {
            case PlayerTradeEvent.Initiate:
            case PlayerTradeEvent.Request:
            case PlayerTradeEvent.StopRequest:
                done = WriteUInt32(target);
                break;

            case PlayerTradeEvent.Terminate:
                done = WriteSByte((sbyte)reason);
                break;

            case PlayerTradeEvent.SetMoney:
                done = WriteUInt32(money) &&
                    (!server || WriteUInt32(target));
                break;

            case PlayerTradeEvent.AddEquip:
                done = WriteUInt32(archID) &&
                    WriteUInt32(count) &&
                    WriteSingle(status) &&
                    WriteUInt16(id) &&
                    (!server || WriteUInt32(target));
                break;

            case PlayerTradeEvent.DelEquip:
                done = WriteUInt32(archID) &&
                    WriteUInt32(count) &&
                    WriteUInt16(id) &&
                    (!server || WriteUInt32(target));
                break;

            case PlayerTradeEvent.Accept:
                done = WriteBool(accept);
                break;
        }

        if (!done)
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        byte kindByte = 0;
        if (!ReadByte(ref kindByte))
        {
            return stream.error;
        }
        kind = (PlayerTradeEvent)kindByte;

        bool client = !IsMPServer();
        bool done = true;
        switch (kind)
        {
            case PlayerTradeEvent.Initiate:
            case PlayerTradeEvent.Request:
            case PlayerTradeEvent.StopRequest:
                done = ReadUInt32(ref target);
                break;

            case PlayerTradeEvent.Terminate:
                done = ReadSByte(ref reason);
                break;

            case PlayerTradeEvent.SetMoney:
                done = ReadUInt32(ref money) &&
                    (!client || ReadUInt32(ref target));
                break;

            case PlayerTradeEvent.AddEquip:
                done = ReadUInt32(ref archID) &&
                    ReadUInt32(ref count) &&
                    ReadSingle(ref status) &&
                    ReadUInt16(ref id) &&
                    (!client || ReadUInt32(ref target));
                break;

            case PlayerTradeEvent.DelEquip:
                done = ReadUInt32(ref archID) &&
                    ReadUInt32(ref count) &&
                    ReadUInt16(ref id) &&
                    (!client || ReadUInt32(ref target));
                break;

            case PlayerTradeEvent.Accept:
                done = ReadBool(ref accept);
                break;
        }

        if (!done)
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPJettisonCargo
{
    public CDAPJettisonCargo()
    {
        SetType(FLPACKET_COMMON_JETTISONCARGO);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(ship) ||
            !WriteUInt16(slot) ||
            !WriteUInt32(count))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref ship) ||
            !ReadUInt16(ref slot) ||
            !ReadUInt32(ref count))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPTractorObjects
{
    public CDAPTractorObjects()
    {
        SetType(FLPACKET_COMMON_TRACTOROBJECTS);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(ship) ||
            !WriteUInt16(tractor) ||
            !WriteUInt16((ushort)objects.Count))
        {
            return PACKET_E_WRITE;
        }
        foreach (uint @object in objects)
        {
            if (!WriteUInt32(@object))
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
        if (!ReadUInt32(ref ship) ||
            !ReadUInt16(ref tractor) ||
            !ReadUInt16(ref count))
        {
            return stream.error;
        }
        for (ushort i = 0; i < count; i++)
        {
            uint @object = 0;
            if (!ReadUInt32(ref @object))
            {
                return stream.error;
            }
            objects.Add(@object);
        }
        return EndRead(ref read);
    }
}

public partial class CDAPPopUpDialog
{
    public CDAPPopUpDialog()
    {
        SetType(FLPACKET_COMMON_POP_UP_DIALOG);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteFmtStr(title) ||
            !WriteFmtStr(text) ||
            !WriteUInt32(button))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadFmtStr(title) ||
            !ReadFmtStr(text) ||
            !ReadUInt32(ref button))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPSetWeaponGroup
{
    public CDAPSetWeaponGroup()
    {
        SetType(FLPACKET_COMMON_SET_WEAPON_GROUP);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        uint size = (uint)groups.Length;
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(size) ||
            !WriteBytes(AnsiBytes(groups), size))
        {
            return PACKET_E_WRITE;
        }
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
        byte[] bytes = new byte[size];
        bool result = ReadBytes(bytes, size);
        groups = global::System.Text.Encoding.Latin1.GetString(bytes);
        if (!result)
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPSetVisitedState
{
    public CDAPSetVisitedState()
    {
        SetType(FLPACKET_COMMON_SET_VISITED_STATE);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        uint count = (uint)visits.Count;
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(sizeof(int) + count * VISIT_ENTRY_SIZE) ||
            !WriteInt32((int)count))
        {
            return PACKET_E_WRITE;
        }
        foreach (VisitEntry visit in visits)
        {
            if (!WriteUInt32(visit.id) ||
                !WriteByte((byte)visit.flags))
            {
                return PACKET_E_WRITE;
            }
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint size = 0;
        int count = 0;
        if (!ReadUInt32(ref size) ||
            !ReadInt32(ref count))
        {
            return stream.error;
        }
        if (count < 0 || size != sizeof(int) + (ulong)count * VISIT_ENTRY_SIZE)
        {
            return PACKET_E_INVALID_ARG;
        }
        if (!CanRead((ulong)count * VISIT_ENTRY_SIZE))
        {
            return stream.error;
        }

        for (int i = 0; i < count; i++)
        {
            VisitEntry visit = default;
            byte flags = 0;
            if (!ReadUInt32(ref visit.id) ||
                !ReadByte(ref flags))
            {
                return stream.error;
            }
            visit.flags = (VisitFlags)flags;
            visits.Add(visit);
        }
        return EndRead(ref read);
    }
}

public partial class CDAPRequestBestPath
{
    public CDAPRequestBestPath()
    {
        SetType(FLPACKET_COMMON_REQUEST_BEST_PATH);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        uint count = (uint)path.waypoints.Count;
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(BEST_PATH_HEADER_SIZE + count * BEST_PATH_WAYPOINT_SIZE) ||
            !WriteUInt32(path.id) ||
            !WriteInt32((int)count) ||
            !WriteBool(path.failed))
        {
            return PACKET_E_WRITE;
        }
        foreach (BestPathWaypoint waypoint in path.waypoints)
        {
            if (!WriteSingle(waypoint.position.X) ||
                !WriteSingle(waypoint.position.Y) ||
                !WriteSingle(waypoint.position.Z) ||
                !WriteUInt32(waypoint.@object) ||
                !WriteUInt32(waypoint.system))
            {
                return PACKET_E_WRITE;
            }
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint size = 0;
        int count = 0;
        if (!ReadUInt32(ref size) ||
            !ReadUInt32(ref path.id) ||
            !ReadInt32(ref count) ||
            !ReadBool(ref path.failed))
        {
            return stream.error;
        }
        if (count < 0 || size != BEST_PATH_HEADER_SIZE + (ulong)count * BEST_PATH_WAYPOINT_SIZE)
        {
            return PACKET_E_INVALID_ARG;
        }
        if (!CanRead((ulong)count * BEST_PATH_WAYPOINT_SIZE))
        {
            return stream.error;
        }

        global::System.Runtime.InteropServices.CollectionsMarshal.SetCount(path.waypoints, (int)count);
        foreach (ref BestPathWaypoint waypoint in global::System.Runtime.InteropServices.CollectionsMarshal.AsSpan(path.waypoints))
        {
            if (!ReadSingle(ref waypoint.position.X) ||
                !ReadSingle(ref waypoint.position.Y) ||
                !ReadSingle(ref waypoint.position.Z) ||
                !ReadUInt32(ref waypoint.@object) ||
                !ReadUInt32(ref waypoint.system))
            {
                return stream.error;
            }
        }
        return EndRead(ref read);
    }
}

public partial class CDAPRequestPlayerStats
{
    public CDAPRequestPlayerStats()
    {
        SetType(FLPACKET_COMMON_REQUEST_PLAYER_STATS);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize))
        {
            return PACKET_E_WRITE;
        }
        if (!answer)
        {
            if (!WriteUInt32(0))
            {
                return PACKET_E_WRITE;
            }
            return EndWrite(ref written);
        }

        uint kills = (uint)stats.kills.Count;
        uint feelings = (uint)stats.feelings.Count;
        if (!WriteUInt32(PLAYER_STATS_HEADER_SIZE + (kills + feelings) * PLAYER_STATS_ENTRY_SIZE) ||
            !WriteInt32(stats.missionsCompleted) ||
            !WriteSingle(stats.timePlayed) ||
            !WriteInt32(stats.systemsVisited) ||
            !WriteInt32(stats.basesVisited) ||
            !WriteInt32(stats.holesVisited) ||
            !WriteInt32((int)kills) ||
            !WriteInt32(stats.rank) ||
            !WriteInt32(stats.worth) ||
            !WriteInt32(stats.moneyToNextRank) ||
            !WriteInt32((int)feelings))
        {
            return PACKET_E_WRITE;
        }
        foreach (ShipTypeKills kill in stats.kills)
        {
            if (!WriteUInt32(kill.type) ||
                !WriteInt32(kill.count))
            {
                return PACKET_E_WRITE;
            }
        }
        foreach (FLPACKET_REPRELATION feeling in stats.feelings)
        {
            if (!WriteUInt32(feeling.group) ||
                !WriteSingle(feeling.feeling))
            {
                return PACKET_E_WRITE;
            }
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint size = 0;
        if (!ReadUInt32(ref size))
        {
            return stream.error;
        }
        answer = size != 0;
        if (!answer)
        {
            return EndRead(ref read);
        }

        int kills = 0;
        int feelings = 0;
        if (!ReadInt32(ref stats.missionsCompleted) ||
            !ReadSingle(ref stats.timePlayed) ||
            !ReadInt32(ref stats.systemsVisited) ||
            !ReadInt32(ref stats.basesVisited) ||
            !ReadInt32(ref stats.holesVisited) ||
            !ReadInt32(ref kills) ||
            !ReadInt32(ref stats.rank) ||
            !ReadInt32(ref stats.worth) ||
            !ReadInt32(ref stats.moneyToNextRank) ||
            !ReadInt32(ref feelings))
        {
            return stream.error;
        }
        if (kills < 0 || feelings < 0 ||
            size != PLAYER_STATS_HEADER_SIZE + ((ulong)kills + (ulong)feelings) * PLAYER_STATS_ENTRY_SIZE)
        {
            return PACKET_E_INVALID_ARG;
        }
        if (!CanRead(size - PLAYER_STATS_HEADER_SIZE))
        {
            return stream.error;
        }

        global::System.Runtime.InteropServices.CollectionsMarshal.SetCount(stats.kills, (int)kills);
        foreach (ref ShipTypeKills kill in global::System.Runtime.InteropServices.CollectionsMarshal.AsSpan(stats.kills))
        {
            if (!ReadUInt32(ref kill.type) ||
                !ReadInt32(ref kill.count))
            {
                return stream.error;
            }
        }
        global::System.Runtime.InteropServices.CollectionsMarshal.SetCount(stats.feelings, (int)feelings);
        foreach (ref FLPACKET_REPRELATION feeling in global::System.Runtime.InteropServices.CollectionsMarshal.AsSpan(stats.feelings))
        {
            if (!ReadUInt32(ref feeling.group) ||
                !ReadSingle(ref feeling.feeling))
            {
                return stream.error;
            }
        }
        return EndRead(ref read);
    }
}

public partial class CDAPRequestGroupPositions
{
    public CDAPRequestGroupPositions()
    {
        SetType(FLPACKET_COMMON_REQUEST_GROUP_POSITIONS);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        uint count = (uint)positions.Count;
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(sizeof(int) + count * GROUP_POSITION_SIZE) ||
            !WriteInt32((int)count))
        {
            return PACKET_E_WRITE;
        }
        foreach (GroupPosition position in positions)
        {
            if (!WriteSingle(position.position.X) ||
                !WriteSingle(position.position.Y) ||
                !WriteSingle(position.position.Z) ||
                !WriteUInt32(position.@base) ||
                !WriteUInt32(position.system) ||
                !WriteInt32(position.reputation))
            {
                return PACKET_E_WRITE;
            }
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint size = 0;
        int count = 0;
        if (!ReadUInt32(ref size) ||
            !ReadInt32(ref count))
        {
            return stream.error;
        }
        if (count < 0 || size != sizeof(int) + (ulong)count * GROUP_POSITION_SIZE)
        {
            return PACKET_E_INVALID_ARG;
        }
        if (!CanRead((ulong)count * GROUP_POSITION_SIZE))
        {
            return stream.error;
        }

        for (int i = 0; i < count; i++)
        {
            GroupPosition position = default;
            if (!ReadSingle(ref position.position.X) ||
                !ReadSingle(ref position.position.Y) ||
                !ReadSingle(ref position.position.Z) ||
                !ReadUInt32(ref position.@base) ||
                !ReadUInt32(ref position.system) ||
                !ReadInt32(ref position.reputation))
            {
                return stream.error;
            }
            positions.Add(position);
        }
        return EndRead(ref read);
    }
}

public partial class CDAPSetMissionLog
{
    public CDAPSetMissionLog()
    {
        SetType(FLPACKET_COMMON_SET_MISSION_LOG);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        uint size = MISSION_LOG_HEADER_SIZE;
        foreach (FmtStr entry in log.entries)
        {
            size += entry.get_flattened_size();
        }
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(size) ||
            !WriteInt32(log.type) ||
            !WriteInt32(log.entries.Count))
        {
            return PACKET_E_WRITE;
        }
        foreach (FmtStr entry in log.entries)
        {
            if (!WriteFmtStr(entry))
            {
                return PACKET_E_WRITE;
            }
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint size = 0;
        int count = 0;
        if (!ReadUInt32(ref size))
        {
            return stream.error;
        }
        if (size < MISSION_LOG_HEADER_SIZE)
        {
            return PACKET_E_INVALID_ARG;
        }
        if (!CanRead(size) ||
            !ReadInt32(ref log.type) ||
            !ReadInt32(ref count))
        {
            return stream.error;
        }
        if (count < 0 || (uint)count > (size - MISSION_LOG_HEADER_SIZE) / MISSION_LOG_TEXT_MIN_SIZE)
        {
            return PACKET_E_INVALID_ARG;
        }

        uint end = stream.size + size - MISSION_LOG_HEADER_SIZE;
        if (log.entries.Count > count)
        {
            log.entries.RemoveRange(count, log.entries.Count - count);
        }
        while (log.entries.Count < count)
        {
            log.entries.Add(new FmtStr());
        }
        foreach (FmtStr entry in log.entries)
        {
            if (!ReadFmtStr(entry))
            {
                return stream.error;
            }
        }
        if (stream.size != end)
        {
            return PACKET_E_INVALID_ARG;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPSetInterfaceState
{
    public CDAPSetInterfaceState()
    {
        SetType(FLPACKET_COMMON_SET_INTERFACE_STATE);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(sizeof(int)) ||
            !WriteInt32(state))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint size = 0;
        if (!ReadUInt32(ref size))
        {
            return stream.error;
        }
        if (size != sizeof(int))
        {
            return PACKET_E_INVALID_ARG;
        }
        if (!ReadInt32(ref state))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPRequestRankLevel
{
    public CDAPRequestRankLevel()
    {
        SetType(FLPACKET_COMMON_REQUEST_RANK_LEVEL);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(sizeof(int)) ||
            !WriteInt32(level))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint size = 0;
        if (!ReadUInt32(ref size))
        {
            return stream.error;
        }
        if (size != sizeof(int))
        {
            return PACKET_E_INVALID_ARG;
        }
        if (!ReadInt32(ref level))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public static partial class Globals
{
    public static void RegisterCommonPackets(CDAPacketFactory factory)
    {
        factory.Register(FLPACKET_COMMON_FIREWEAPON, CreatePacketOf<CDAPFireWeapon>);
        factory.Register(FLPACKET_COMMON_UPDATEOBJECT, CreatePacketOf<CDAPUpdateObject>);
        factory.Register(FLPACKET_COMMON_CHATMSG, CreatePacketOf<CDAPChatMsg>);
        factory.Register(FLPACKET_COMMON_ACTIVATEEQUIP, CreatePacketOf<CDAPActivateEquip>);
        factory.Register(FLPACKET_COMMON_SETTARGET, CreatePacketOf<CDAPSetTarget>);
        factory.Register(FLPACKET_COMMON_ACTIVATECRUISE, CreatePacketOf<CDAPActivateCruise>);
        factory.Register(FLPACKET_COMMON_ACTIVATETHRUSTERS, CreatePacketOf<CDAPActivateThrusters>);
        factory.Register(FLPACKET_COMMON_GOTRADELANE, CreatePacketOf<CDAPGoTradelane>);
        factory.Register(FLPACKET_COMMON_STOPTRADELANE, CreatePacketOf<CDAPStopTradelane>);
        factory.Register(FLPACKET_COMMON_SET_WEAPON_GROUP, CreatePacketOf<CDAPSetWeaponGroup>);
        factory.Register(FLPACKET_COMMON_PLAYER_TRADE, CreatePacketOf<CDAPPlayerTrade>);
        factory.Register(FLPACKET_COMMON_SET_VISITED_STATE, CreatePacketOf<CDAPSetVisitedState>);
        factory.Register(FLPACKET_COMMON_JETTISONCARGO, CreatePacketOf<CDAPJettisonCargo>);
        factory.Register(FLPACKET_COMMON_REQUEST_BEST_PATH, CreatePacketOf<CDAPRequestBestPath>);
        factory.Register(FLPACKET_COMMON_REQUEST_PLAYER_STATS, CreatePacketOf<CDAPRequestPlayerStats>);
        factory.Register(FLPACKET_COMMON_POP_UP_DIALOG, CreatePacketOf<CDAPPopUpDialog>);
        factory.Register(FLPACKET_COMMON_REQUEST_GROUP_POSITIONS, CreatePacketOf<CDAPRequestGroupPositions>);
        factory.Register(FLPACKET_COMMON_SET_MISSION_LOG, CreatePacketOf<CDAPSetMissionLog>);
        factory.Register(FLPACKET_COMMON_REQUEST_RANK_LEVEL, CreatePacketOf<CDAPRequestRankLevel>);
        factory.Register(FLPACKET_COMMON_SET_INTERFACE_STATE, CreatePacketOf<CDAPSetInterfaceState>);
        factory.Register(FLPACKET_COMMON_TRACTOROBJECTS, CreatePacketOf<CDAPTractorObjects>);
    }
}

internal static partial class FLPacketCommon_cpp
{
    internal static CHAT_ID ChatIdFromValue(uint value)
    {
        return new CHAT_ID((ushort)value, ((value >> 16) & 0xFF) != 0);
    }

    internal const uint VISIT_ENTRY_SIZE = 4 + 1;

    internal const uint BEST_PATH_HEADER_SIZE = 4 + 4 + 1;
    internal const uint BEST_PATH_WAYPOINT_SIZE = 5 * 4;

    internal const uint PLAYER_STATS_HEADER_SIZE = 10 * 4;
    internal const uint PLAYER_STATS_ENTRY_SIZE = 2 * 4;

    internal const uint GROUP_POSITION_SIZE = 6 * 4;

    internal const uint MISSION_LOG_HEADER_SIZE = 2 * 4;
    internal const uint MISSION_LOG_TEXT_MIN_SIZE = 6;
}

[global::System.Flags]
internal enum FireWeaponFlags : byte
{
    XByte = 0x01,
    XShort = 0x02,
    YByte = 0x04,
    YShort = 0x08,
    ZByte = 0x10,
    ZShort = 0x20,
    OneHardpoint = 0x40,
}
