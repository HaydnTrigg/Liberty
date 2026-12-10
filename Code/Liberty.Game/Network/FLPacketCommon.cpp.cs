using static Liberty.Game.Network.FLPacketCommon_cpp;

namespace Liberty.Game.Network;

public partial class CDAPValuePacket
{
    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown20))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref unknown20))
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
            !Write<uint>(unknown20) ||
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
            !Read<uint>(ref unknown24))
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
            !Write<uint>(unknown20) ||
            !Write<uint>(unknown24) ||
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
            !Read<uint>(ref unknown24) ||
            !Read<uint>(ref unknown28))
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
            !Write<float>(unknown20))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<float>(ref unknown20))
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
            !Write<ushort>((ushort)groups.size()))
        {
            return PACKET_E_WRITE;
        }
        foreach (CollisionGroupDesc group in groups)
        {
            if (!Write<ushort>(group.id) ||
                !Write<float>(group.health))
            {
                return PACKET_E_WRITE;
            }
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        groups.clear();

        ushort count = 0;
        if (!Read<ushort>(ref count))
        {
            return stream.error;
        }
        for (ushort i = 0; i < count; i++)
        {
            CollisionGroupDesc group = default;
            if (!Read<ushort>(ref group.id) ||
                !Read<float>(ref group.health))
            {
                return stream.error;
            }
            groups.push_back(group);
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
            !Write<sbyte>(data.state) ||
            !Write<uint>(data.objID) ||
            !Write<PacketVector>(data.pos) ||
            !Write<sbyte>(PackUnit(data.dir.x)) ||
            !Write<sbyte>(PackUnit(data.dir.y)) ||
            !Write<sbyte>(PackUnit(data.dir.z)) ||
            !Write<sbyte>(PackUnit(data.dir.w)) ||
            !Write<sbyte>(PackUnit(data.throttle)) ||
            !Write<float>(data.timestamp))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        sbyte x = 0, y = 0, z = 0, w = 0, throttle = 0;
        if (!Read<sbyte>(ref data.state) ||
            !Read<uint>(ref data.objID) ||
            !Read<PacketVector>(ref data.pos) ||
            !Read<sbyte>(ref x) ||
            !Read<sbyte>(ref y) ||
            !Read<sbyte>(ref z) ||
            !Read<sbyte>(ref w))
        {
            return stream.error;
        }
        data.dir.x = UnpackUnit(x);
        data.dir.y = UnpackUnit(y);
        data.dir.z = UnpackUnit(z);
        data.dir.w = UnpackUnit(w);

        if (!Read<sbyte>(ref throttle))
        {
            return stream.error;
        }
        data.throttle = UnpackUnit(throttle);

        if (!Read<float>(ref data.timestamp))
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
            !Write<uint>(@object))
        {
            return PACKET_E_WRITE;
        }

        if (SinglePlayer())
        {
            if (!Write<PacketVector>(target) ||
                !Write<byte>((byte)hpIds.size()))
            {
                return PACKET_E_WRITE;
            }
        }
        else
        {
            byte flags = 0;
            float x = (float)global::System.Math.Abs((double)target.x);
            if (x < 64.0)
            {
                flags = FIREWEAPON_X_BYTE;
            }
            else if (x < 8192.0)
            {
                flags = FIREWEAPON_X_SHORT;
            }
            float y = (float)global::System.Math.Abs((double)target.y);
            if (y < 64.0)
            {
                flags |= FIREWEAPON_Y_BYTE;
            }
            else if (y < 8192.0)
            {
                flags |= FIREWEAPON_Y_SHORT;
            }
            if (global::System.Math.Abs((double)target.z) < 64.0)
            {
                flags |= FIREWEAPON_Z_BYTE;
            }
            if (hpIds.size() == 1)
            {
                flags |= FIREWEAPON_ONE;
            }

            bool writeCoordinate(float value, byte byteFlag, byte shortFlag)
            {
                if ((flags & byteFlag) != 0)
                {
                    return Write<sbyte>((sbyte)PacketTruncate(value * (1.0f / 64.0f) * 127.0));
                }
                if ((flags & shortFlag) != 0)
                {
                    return Write<short>((short)PacketTruncate(value * (1.0f / 8192.0f) * 32767.0));
                }
                return Write<float>(value);
            }

            if (!Write<byte>(flags) ||
                !writeCoordinate(target.x, FIREWEAPON_X_BYTE, FIREWEAPON_X_SHORT) ||
                !writeCoordinate(target.y, FIREWEAPON_Y_BYTE, FIREWEAPON_Y_SHORT) ||
                !writeCoordinate(target.z, FIREWEAPON_Z_BYTE, FIREWEAPON_Z_SHORT))
            {
                return PACKET_E_WRITE;
            }

            byte count = (byte)hpIds.size();
            if (count != 1 && !Write<byte>(count))
            {
                return PACKET_E_WRITE;
            }
        }

        foreach (ushort id in hpIds)
        {
            if (!Write<ushort>(id))
            {
                return PACKET_E_WRITE;
            }
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref @object))
        {
            return stream.error;
        }

        byte count = 0;
        if (SinglePlayer())
        {
            if (!Read<PacketVector>(ref target) ||
                !Read<byte>(ref count))
            {
                return stream.error;
            }
        }
        else
        {
            byte flags = 0;
            if (!Read<byte>(ref flags))
            {
                return stream.error;
            }

            bool readCoordinate(ref float value, byte byteFlag, byte shortFlag)
            {
                if ((flags & byteFlag) != 0)
                {
                    sbyte packed = 0;
                    if (!Read<sbyte>(ref packed))
                    {
                        return false;
                    }
                    value = (float)(packed * (64.0 / 127.0));
                    return true;
                }
                if ((flags & shortFlag) != 0)
                {
                    short packed = 0;
                    if (!Read<short>(ref packed))
                    {
                        return false;
                    }
                    value = (float)(packed * (8192.0 / 32767.0));
                    return true;
                }
                return Read<float>(ref value);
            }

            if (!readCoordinate(ref target.x, FIREWEAPON_X_BYTE, FIREWEAPON_X_SHORT) ||
                !readCoordinate(ref target.y, FIREWEAPON_Y_BYTE, FIREWEAPON_Y_SHORT) ||
                !readCoordinate(ref target.z, FIREWEAPON_Z_BYTE, FIREWEAPON_Z_SHORT))
            {
                return stream.error;
            }

            if ((flags & FIREWEAPON_ONE) != 0)
            {
                count = 1;
            }
            else if (!Read<byte>(ref count))
            {
                return stream.error;
            }
        }

        for (byte i = 0; i < count; i++)
        {
            ushort id = 0;
            if (!Read<ushort>(ref id))
            {
                return stream.error;
            }
            hpIds.push_back(id);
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
            !Write<uint>(ship) ||
            !Write<uint>(target) ||
            !Write<ushort>(slot) ||
            !Write<ushort>(subObjID))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref ship) ||
            !Read<uint>(ref target) ||
            !Read<ushort>(ref slot) ||
            !Read<ushort>(ref subObjID))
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

    protected override void Destruct()
    {
        base.Destruct();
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
            !Write<uint>(dataSize) ||
            !WriteBytes(data, dataSize) ||
            !Write<uint>(to.value()) ||
            !Write<uint>(from.value()))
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
        if (!Read<uint>(ref dataSize) ||
            !ReadArray(ref data, dataSize) ||
            !Read<uint>(ref toValue) ||
            !Read<uint>(ref fromValue))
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
            !Write<uint>(ship) ||
            !Write<ushort>(id) ||
            !Write<bool>(activate))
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
            !Read<bool>(ref activate))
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
            !Write<uint>(ship) ||
            !Write<bool>(activate) ||
            !Write<bool>(unknown25))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref ship) ||
            !Read<bool>(ref activate) ||
            !Read<bool>(ref unknown25))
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
            !Write<uint>(ship) ||
            !Write<bool>(activate))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref ship) ||
            !Read<bool>(ref activate))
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
            !Write<uint>(ship) ||
            !Write<uint>(ring1) ||
            !Write<uint>(ring2) ||
            !Write<bool>(instant))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref ship) ||
            !Read<uint>(ref ring1) ||
            !Read<uint>(ref ring2) ||
            !Read<bool>(ref instant))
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
            !Write<uint>(ship) ||
            !Write<uint>(ring1) ||
            !Write<uint>(ring2))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref ship) ||
            !Read<uint>(ref ring1) ||
            !Read<uint>(ref ring2))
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
            !Write<byte>((byte)unknown20))
        {
            return PACKET_E_WRITE;
        }

        bool server = IsMPServer();
        bool done = true;
        switch (unknown20)
        {
            case PLAYERTRADE_INITIATE:
            case PLAYERTRADE_REQUEST:
            case PLAYERTRADE_STOP_REQUEST:
                done = Write<uint>(unknown28);
                break;

            case PLAYERTRADE_TERMINATE:
                done = Write<sbyte>((sbyte)unknown24);
                break;

            case PLAYERTRADE_SET_MONEY:
                done = Write<uint>(unknown2C) &&
                    (!server || Write<uint>(unknown28));
                break;

            case PLAYERTRADE_ADD_EQUIP:
                done = Write<uint>(unknown34) &&
                    Write<uint>(unknown38) &&
                    Write<float>(unknown3C) &&
                    Write<ushort>(unknown40) &&
                    (!server || Write<uint>(unknown28));
                break;

            case PLAYERTRADE_DEL_EQUIP:
                done = Write<uint>(unknown34) &&
                    Write<uint>(unknown38) &&
                    Write<ushort>(unknown40) &&
                    (!server || Write<uint>(unknown28));
                break;

            case PLAYERTRADE_ACCEPT:
                done = Write<bool>(unknown30) &&
                    (!server || Write<uint>(unknown28));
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
        if (!Read<byte, uint>(ref unknown20))
        {
            return stream.error;
        }

        bool client = !IsMPServer();
        bool done = true;
        switch (unknown20)
        {
            case PLAYERTRADE_INITIATE:
            case PLAYERTRADE_REQUEST:
            case PLAYERTRADE_STOP_REQUEST:
                done = Read<uint>(ref unknown28);
                break;

            case PLAYERTRADE_TERMINATE:
                done = Read<sbyte, uint>(ref unknown24);
                break;

            case PLAYERTRADE_SET_MONEY:
                done = Read<uint>(ref unknown2C) &&
                    (!client || Read<uint>(ref unknown28));
                break;

            case PLAYERTRADE_ADD_EQUIP:
                done = Read<uint>(ref unknown34) &&
                    Read<uint>(ref unknown38) &&
                    Read<float>(ref unknown3C) &&
                    Read<ushort>(ref unknown40) &&
                    (!client || Read<uint>(ref unknown28));
                break;

            case PLAYERTRADE_DEL_EQUIP:
                done = Read<uint>(ref unknown34) &&
                    Read<uint>(ref unknown38) &&
                    Read<ushort>(ref unknown40) &&
                    (!client || Read<uint>(ref unknown28));
                break;

            case PLAYERTRADE_ACCEPT:
                done = Read<bool>(ref unknown30) &&
                    (!client || Skip(sizeof(uint), PACKET_E_READ));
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
            !Write<uint>(ship) ||
            !Write<ushort>(slot) ||
            !Write<uint>(count))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref ship) ||
            !Read<ushort>(ref slot) ||
            !Read<uint>(ref count))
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
            !Write<uint>(ship) ||
            !Write<ushort>(unknown24) ||
            !Write<ushort>((ushort)objects.size()))
        {
            return PACKET_E_WRITE;
        }
        foreach (uint @object in objects)
        {
            if (!Write<uint>(@object))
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
        if (!Read<uint>(ref ship) ||
            !Read<ushort>(ref unknown24) ||
            !Read<ushort>(ref count))
        {
            return stream.error;
        }
        for (ushort i = 0; i < count; i++)
        {
            uint @object = 0;
            if (!Read<uint>(ref @object))
            {
                return stream.error;
            }
            objects.push_back(@object);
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
            !Write<uint>(button))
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
            !Read<uint>(ref button))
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
            !Write<uint>(size) ||
            !WriteBytes(TextBytes<sbyte>(groups), size))
        {
            return PACKET_E_WRITE;
        }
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
        byte[] bytes = new byte[size];
        bool result = ReadBytes(bytes, size);
        groups = TextOf<sbyte>(bytes);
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
        uint count = (uint)visits.size();
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(sizeof(int) + count * VISIT_ENTRY_SIZE) ||
            !Write<int>((int)count))
        {
            return PACKET_E_WRITE;
        }
        foreach (VisitEntry visit in visits)
        {
            if (!Write<uint>(visit.id) ||
                !Write<byte>(visit.flags))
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
        if (!Read<uint>(ref size) ||
            !Read<int>(ref count))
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

        visits.resize(count);
        foreach (ref VisitEntry visit in visits)
        {
            if (!Read<uint>(ref visit.id) ||
                !Read<byte>(ref visit.flags))
            {
                return stream.error;
            }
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
        uint count = (uint)path.waypoints.size();
        global::System.Span<byte> padding = stackalloc byte[(int)BEST_PATH_PADDING];
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(BEST_PATH_HEADER_SIZE + count * BEST_PATH_WAYPOINT_SIZE) ||
            !Write<uint>(path.id) ||
            !Write<int>((int)count) ||
            !Write<bool>(path.failed) ||
            !WriteBytes(padding, BEST_PATH_PADDING))
        {
            return PACKET_E_WRITE;
        }
        foreach (BestPathWaypoint waypoint in path.waypoints)
        {
            if (!Write<float>(waypoint.position.X) ||
                !Write<float>(waypoint.position.Y) ||
                !Write<float>(waypoint.position.Z) ||
                !Write<uint>(waypoint.@object) ||
                !Write<uint>(waypoint.system))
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
        if (!Read<uint>(ref size) ||
            !Read<uint>(ref path.id) ||
            !Read<int>(ref count) ||
            !Read<bool>(ref path.failed) ||
            !Skip(BEST_PATH_PADDING, PACKET_E_READ))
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

        path.waypoints.resize(count);
        foreach (ref BestPathWaypoint waypoint in path.waypoints)
        {
            if (!Read<float>(ref waypoint.position.X) ||
                !Read<float>(ref waypoint.position.Y) ||
                !Read<float>(ref waypoint.position.Z) ||
                !Read<uint>(ref waypoint.@object) ||
                !Read<uint>(ref waypoint.system))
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
            if (!Write<uint>(PLAYER_STATS_REQUEST_SIZE) ||
                !Write<int>(0))
            {
                return PACKET_E_WRITE;
            }
            return EndWrite(ref written);
        }

        uint kills = (uint)stats.kills.size();
        uint feelings = (uint)stats.feelings.size();
        if (!Write<uint>(PLAYER_STATS_HEADER_SIZE + (kills + feelings) * PLAYER_STATS_ENTRY_SIZE) ||
            !Write<int>(stats.missionsCompleted) ||
            !Write<int>(stats.missionsAborted) ||
            !Write<int>(stats.missionsFailed) ||
            !Write<float>(stats.cashEarned) ||
            !Write<float>(stats.timePlayed) ||
            !Write<int>(stats.systemsVisited) ||
            !Write<int>(stats.basesVisited) ||
            !Write<int>(stats.holesVisited) ||
            !Write<int>((int)kills) ||
            !Write<int>(stats.rank) ||
            !Write<int>(stats.worth) ||
            !Write<int>(stats.moneyToNextRank) ||
            !Write<int>((int)feelings))
        {
            return PACKET_E_WRITE;
        }
        foreach (ShipTypeKills kill in stats.kills)
        {
            if (!Write<uint>(kill.type) ||
                !Write<int>(kill.count))
            {
                return PACKET_E_WRITE;
            }
        }
        foreach (FLPACKET_REPRELATION feeling in stats.feelings)
        {
            if (!Write<uint>(feeling.group) ||
                !Write<float>(feeling.feeling))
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
        if (!Read<uint>(ref size))
        {
            return stream.error;
        }
        answer = size != PLAYER_STATS_REQUEST_SIZE;
        if (!answer)
        {
            if (!Skip(PLAYER_STATS_REQUEST_SIZE, PACKET_E_READ))
            {
                return stream.error;
            }
            return EndRead(ref read);
        }

        int kills = 0;
        int feelings = 0;
        if (!Read<int>(ref stats.missionsCompleted) ||
            !Read<int>(ref stats.missionsAborted) ||
            !Read<int>(ref stats.missionsFailed) ||
            !Read<float>(ref stats.cashEarned) ||
            !Read<float>(ref stats.timePlayed) ||
            !Read<int>(ref stats.systemsVisited) ||
            !Read<int>(ref stats.basesVisited) ||
            !Read<int>(ref stats.holesVisited) ||
            !Read<int>(ref kills) ||
            !Read<int>(ref stats.rank) ||
            !Read<int>(ref stats.worth) ||
            !Read<int>(ref stats.moneyToNextRank) ||
            !Read<int>(ref feelings))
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

        stats.kills.resize(kills);
        foreach (ref ShipTypeKills kill in stats.kills)
        {
            if (!Read<uint>(ref kill.type) ||
                !Read<int>(ref kill.count))
            {
                return stream.error;
            }
        }
        stats.feelings.resize(feelings);
        foreach (ref FLPACKET_REPRELATION feeling in stats.feelings)
        {
            if (!Read<uint>(ref feeling.group) ||
                !Read<float>(ref feeling.feeling))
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
        uint count = (uint)positions.size();
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(sizeof(int) + count * GROUP_POSITION_SIZE) ||
            !Write<int>((int)count))
        {
            return PACKET_E_WRITE;
        }
        foreach (GroupPosition position in positions)
        {
            if (!Write<float>(position.position.X) ||
                !Write<float>(position.position.Y) ||
                !Write<float>(position.position.Z) ||
                !Write<uint>(position.@base) ||
                !Write<uint>(position.system) ||
                !Write<int>(position.reputation))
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
        if (!Read<uint>(ref size) ||
            !Read<int>(ref count))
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

        positions.resize(count);
        foreach (ref GroupPosition position in positions)
        {
            if (!Read<float>(ref position.position.X) ||
                !Read<float>(ref position.position.Y) ||
                !Read<float>(ref position.position.Z) ||
                !Read<uint>(ref position.@base) ||
                !Read<uint>(ref position.system) ||
                !Read<int>(ref position.reputation))
            {
                return stream.error;
            }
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
            !Write<uint>(size) ||
            !Write<int>(log.type) ||
            !Write<int>(log.entries.size()))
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
        if (!Read<uint>(ref size))
        {
            return stream.error;
        }
        if (size < MISSION_LOG_HEADER_SIZE)
        {
            return PACKET_E_INVALID_ARG;
        }
        if (!CanRead(size) ||
            !Read<int>(ref log.type) ||
            !Read<int>(ref count))
        {
            return stream.error;
        }
        if (count < 0 || (uint)count > (size - MISSION_LOG_HEADER_SIZE) / MISSION_LOG_TEXT_MIN_SIZE)
        {
            return PACKET_E_INVALID_ARG;
        }

        uint end = stream.size + size - MISSION_LOG_HEADER_SIZE;
        log.entries.resize(count);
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
            !Write<uint>(sizeof(int)) ||
            !Write<int>(state))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint size = 0;
        if (!Read<uint>(ref size))
        {
            return stream.error;
        }
        if (size != sizeof(int))
        {
            return PACKET_E_INVALID_ARG;
        }
        if (!Read<int>(ref state))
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
            !Write<uint>(sizeof(int)) ||
            !Write<int>(level))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint size = 0;
        if (!Read<uint>(ref size))
        {
            return stream.error;
        }
        if (size != sizeof(int))
        {
            return PACKET_E_INVALID_ARG;
        }
        if (!Read<int>(ref level))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public static partial class Globals
{
    public static int RegisterCommonPackets(CDAPacketFactory? factory)
    {
        if (factory == null)
        {
            return PACKET_E_INVALID_ARG;
        }

        factory.Register(FLPACKET_COMMON_FIREWEAPON, "FLPACKET_COMMON_FIREWEAPON", CreatePacketOf<CDAPFireWeapon>);
        factory.Register(FLPACKET_COMMON_UPDATEOBJECT, "FLPACKET_COMMON_UPDATEOBJECT", CreatePacketOf<CDAPUpdateObject>);
        factory.Register(FLPACKET_COMMON_CHATMSG, "FLPACKET_COMMON_CHATMSG", CreatePacketOf<CDAPChatMsg>);
        factory.Register(FLPACKET_COMMON_ACTIVATEEQUIP, "FLPACKET_COMMON_ACTIVATEEQUIP", CreatePacketOf<CDAPActivateEquip>);
        factory.Register(FLPACKET_COMMON_SETTARGET, "FLPACKET_COMMON_SETTARGET", CreatePacketOf<CDAPSetTarget>);
        factory.Register(FLPACKET_COMMON_ACTIVATECRUISE, "FLPACKET_COMMON_ACTIVATECRUISE", CreatePacketOf<CDAPActivateCruise>);
        factory.Register(FLPACKET_COMMON_ACTIVATETHRUSTERS, "FLPACKET_COMMON_ACTIVATETHRUSTERS", CreatePacketOf<CDAPActivateThrusters>);
        factory.Register(FLPACKET_COMMON_GOTRADELANE, "FLPACKET_COMMON_GOTRADELANE", CreatePacketOf<CDAPGoTradelane>);
        factory.Register(FLPACKET_COMMON_STOPTRADELANE, "FLPACKET_COMMON_STOPTRADELANE", CreatePacketOf<CDAPStopTradelane>);
        factory.Register(FLPACKET_COMMON_SET_WEAPON_GROUP, "FLPACKET_COMMON_SET_WEAPON_GROUP", CreatePacketOf<CDAPSetWeaponGroup>);
        factory.Register(FLPACKET_COMMON_PLAYER_TRADE, "FLPACKET_COMMON_PLAYER_TRADE", CreatePacketOf<CDAPPlayerTrade>);
        factory.Register(FLPACKET_COMMON_SET_VISITED_STATE, "FLPACKET_COMMON_SET_VISITED_STATE", CreatePacketOf<CDAPSetVisitedState>);
        factory.Register(FLPACKET_COMMON_JETTISONCARGO, "FLPACKET_COMMON_JETTISONCARGO", CreatePacketOf<CDAPJettisonCargo>);
        factory.Register(FLPACKET_COMMON_REQUEST_BEST_PATH, "FLPACKET_COMMON_REQUEST_BEST_PATH", CreatePacketOf<CDAPRequestBestPath>);
        factory.Register(FLPACKET_COMMON_REQUEST_PLAYER_STATS, "FLPACKET_COMMON_REQUEST_PLAYER_STATS", CreatePacketOf<CDAPRequestPlayerStats>);
        factory.Register(FLPACKET_COMMON_POP_UP_DIALOG, "FLPACKET_COMMON_POP_UP_DIALOG", CreatePacketOf<CDAPPopUpDialog>);
        factory.Register(FLPACKET_COMMON_REQUEST_GROUP_POSITIONS, "FLPACKET_COMMON_REQUEST_GROUP_POSITIONS", CreatePacketOf<CDAPRequestGroupPositions>);
        factory.Register(FLPACKET_COMMON_SET_MISSION_LOG, "FLPACKET_COMMON_SET_MISSION_LOG", CreatePacketOf<CDAPSetMissionLog>);
        factory.Register(FLPACKET_COMMON_REQUEST_RANK_LEVEL, "FLPACKET_COMMON_REQUEST_RANK_LEVEL", CreatePacketOf<CDAPRequestRankLevel>);
        factory.Register(FLPACKET_COMMON_SET_INTERFACE_STATE, "FLPACKET_COMMON_SET_INTERFACE_STATE", CreatePacketOf<CDAPSetInterfaceState>);
        factory.Register(FLPACKET_COMMON_TRACTOROBJECTS, "FLPACKET_COMMON_TRACTOROBJECTS", CreatePacketOf<CDAPTractorObjects>);
        return PACKET_OK;
    }
}

internal static partial class FLPacketCommon_cpp
{
    public const int FIREWEAPON_X_BYTE = 0x01;
    public const int FIREWEAPON_X_SHORT = 0x02;
    public const int FIREWEAPON_Y_BYTE = 0x04;
    public const int FIREWEAPON_Y_SHORT = 0x08;
    public const int FIREWEAPON_Z_BYTE = 0x10;
    public const int FIREWEAPON_Z_SHORT = 0x20;
    public const int FIREWEAPON_ONE = 0x40;

    internal static CHAT_ID ChatIdFromValue(uint value)
    {
        CHAT_ID id = new CHAT_ID((ushort)value, ((value >> 16) & 0xFF) != 0);
        id.unknown03 = (byte)(value >> 24);
        return id;
    }

    internal const uint VISIT_ENTRY_SIZE = 4 + 1;

    internal const uint BEST_PATH_PADDING = 3;
    internal const uint BEST_PATH_HEADER_SIZE = 4 + 4 + 1 + BEST_PATH_PADDING;
    internal const uint BEST_PATH_WAYPOINT_SIZE = 5 * 4;

    internal const uint PLAYER_STATS_REQUEST_SIZE = 4;
    internal const uint PLAYER_STATS_HEADER_SIZE = 13 * 4;
    internal const uint PLAYER_STATS_ENTRY_SIZE = 2 * 4;

    internal const uint GROUP_POSITION_SIZE = 6 * 4;

    internal const uint MISSION_LOG_HEADER_SIZE = 2 * 4;
    internal const uint MISSION_LOG_TEXT_MIN_SIZE = 6;
}
