using static Liberty.Game.Network.FLPacketClient_cpp;

namespace Liberty.Game.Network;

public partial class CDAPLogin
{
    public CDAPLogin()
    {
        SetType(FLPACKET_CLIENT_LOGIN);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        byte accountLength = (byte)TextLength<ushort>(data.account);
        byte unknownLength = (byte)TextLength<ushort>(data.unknown200);
        if (!BeginWrite(buffer, maxSize) ||
            !Write<bool>(data.unknown400) ||
            !Write<byte>(accountLength) ||
            !Write<byte>(unknownLength))
        {
            return PACKET_E_WRITE;
        }

        if (accountLength != 0)
        {
            for (int c = 0; data.account[c] != 0; c++)
            {
                if (data.account[c] >= 'A' && data.account[c] <= 'Z')
                {
                    data.account[c] = (ushort)(data.account[c] + ('a' - 'A'));
                }
            }
        }

        if (!WriteBytes((global::System.ReadOnlySpan<ushort>)data.account, WideBytes(accountLength)) ||
            !WriteBytes((global::System.ReadOnlySpan<ushort>)data.unknown200, WideBytes(unknownLength)))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        data.Zero();

        byte accountLength = 0;
        byte unknownLength = 0;
        if (!Read<bool>(ref data.unknown400) ||
            !Read<byte>(ref accountLength) ||
            !Read<byte>(ref unknownLength) ||
            !ReadBytes((global::System.Span<ushort>)data.account, WideBytes(accountLength)) ||
            !ReadBytes((global::System.Span<ushort>)data.unknown200, WideBytes(unknownLength)))
        {
            return stream.error;
        }
        data.account[accountLength] = 0;
        data.unknown200[unknownLength] = 0;
        return EndRead(ref read);
    }
}

public partial class CDAPRequestCharInfo
{
    public CDAPRequestCharInfo()
    {
        SetType(FLPACKET_CLIENT_REQUESTCHARINFO);
    }
}

public partial class CDAPCharacterIdPacket
{
    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        ushort length = (ushort)TextLength<sbyte>(id.charFilename);
        if (!BeginWrite(buffer, maxSize) ||
            !Write<ushort>(length) ||
            !WriteBytes((global::System.ReadOnlySpan<sbyte>)id.charFilename, length))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        ushort length = 0;
        if (!Read<ushort>(ref length))
        {
            return stream.error;
        }
        if (length >= global::System.Runtime.CompilerServices.Unsafe.SizeOf<Array512<sbyte>>())
        {
            return PACKET_E_TOO_LONG;
        }
        if (!ReadBytes((global::System.Span<sbyte>)id.charFilename, length))
        {
            return stream.error;
        }
        id.charFilename[length] = 0;
        return EndRead(ref read);
    }
}

public partial class CDAPSelectCharacter
{
    public CDAPSelectCharacter()
    {
        SetType(FLPACKET_CLIENT_SELECTCHARACTER);
    }
}

public partial class CDAPDestroyChar
{
    public CDAPDestroyChar()
    {
        SetType(FLPACKET_CLIENT_DESTROYCHAR);
    }
}

public partial class CDAPRequestNewCharInfo
{
    public CDAPRequestNewCharInfo()
    {
        SetType(FLPACKET_CLIENT_REQUESTNEWCHARINFO);
    }
}

public partial class CDAPCreateNewChar
{
    public CDAPCreateNewChar()
    {
        SetType(FLPACKET_CLIENT_CREATENEWCHAR);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteString(((global::System.ReadOnlySpan<ushort>)data.name).ToArray()) ||
            !Write<uint>(data.nickName) ||
            !Write<uint>(data.@base) ||
            !Write<uint>(data.package) ||
            !Write<uint>(data.pilot))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        ushort[]? name = null;
        if (!ReadString(ref name))
        {
            return stream.error;
        }
        if (name != null)
        {
            int capacity = global::System.Runtime.CompilerServices.Unsafe.SizeOf<Array24<ushort>>() / sizeof(ushort);
            global::System.Span<ushort> target = data.name;
            int copied = 0;
            while (copied < capacity && name[copied] != 0)
            {
                target[copied] = name[copied];
                copied++;
            }
            target.Slice(copied, capacity - copied).Clear();
            data.name[capacity - 1] = 0;
        }

        if (!Read<uint>(ref data.nickName) ||
            !Read<uint>(ref data.@base) ||
            !Read<uint>(ref data.package) ||
            !Read<uint>(ref data.pilot))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPSaveGame
{
    public CDAPSaveGame()
    {
        SetType(FLPACKET_CLIENT_SAVEGAME);
    }

    protected override void Destruct()
    {
        base.Destruct();
    }

    public void SetDescription(string? @string, uint length)
    {
        if (length > 0 && @string != null)
        {
            description = new ushort[length];
            global::System.ReadOnlySpan<char> text = @string;
            int count = (int)global::System.Math.Min(length, (uint)text.Length);
            global::System.Runtime.InteropServices.MemoryMarshal.Cast<char, ushort>(text.Slice(0, count)).CopyTo(description);
            descriptionLength = length;
        }
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(descriptionLength) ||
            !WriteBytes<ushort>(description, WideBytes(descriptionLength)))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref descriptionLength))
        {
            return stream.error;
        }
        if (descriptionLength > 0)
        {
            if (!ReadArray(ref description, descriptionLength))
            {
                return stream.error;
            }
        }
        return EndRead(ref read);
    }
}

public partial class CDAPSkipAutosave
{
    public CDAPSkipAutosave()
    {
        SetType(FLPACKET_CLIENT_SKIP_AUTOSAVE);
    }
}

public partial class CDAPMissionSaveB
{
    public CDAPMissionSaveB()
    {
        SetType(FLPACKET_CLIENT_MISSIONSAVEB);
    }
}

public partial class CDAPEnterBase
{
    public CDAPEnterBase()
    {
        SetType(FLPACKET_CLIENT_ENTERBASE);
    }
}

public partial class CDAPExitBase
{
    public CDAPExitBase()
    {
        SetType(FLPACKET_CLIENT_EXITBASE);
    }
}

public partial class CDAPEnterLocation
{
    public CDAPEnterLocation()
    {
        SetType(FLPACKET_CLIENT_ENTERLOCATION);
    }
}

public partial class CDAPExitLocation
{
    public CDAPExitLocation()
    {
        SetType(FLPACKET_CLIENT_EXITLOCATION);
    }
}

public partial class CDAPInfoRequestPacket
{
    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown20) ||
            !Write<bool>(unknown24))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref unknown20) ||
            !Read<bool>(ref unknown24))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPRequestBaseInfo
{
    public CDAPRequestBaseInfo()
    {
        SetType(FLPACKET_CLIENT_REQUESTBASEINFO);
    }
}

public partial class CDAPRequestLocationInfo
{
    public CDAPRequestLocationInfo()
    {
        SetType(FLPACKET_CLIENT_REQUESTLOCATIONINFO);
    }
}

public partial class CDAPRequestLaunch
{
    public CDAPRequestLaunch()
    {
        SetType(FLPACKET_CLIENT_REQUESTLAUNCH);
    }
}

public partial class CDAPLaunchComplete
{
    public CDAPLaunchComplete()
    {
        SetType(FLPACKET_CLIENT_LAUNCHCOMPLETE);
    }
}

public partial class CDAPJumpInComplete
{
    public CDAPJumpInComplete()
    {
        SetType(FLPACKET_CLIENT_JUMPINCOMPLETE);
    }
}

public partial class CDAPSystemSwitchOutComplete
{
    public CDAPSystemSwitchOutComplete()
    {
        SetType(FLPACKET_CLIENT_SYSTEM_SWITCH_OUT_COMPLETE);
    }
}

public partial class CDAPRequestCreateShip
{
    public CDAPRequestCreateShip()
    {
        SetType(FLPACKET_CLIENT_REQUESTCREATESHIP);
    }
}

public partial class CDAPDock
{
    public CDAPDock()
    {
        SetType(FLPACKET_CLIENT_DOCK);
    }
}

public partial class CDAPGFRequestShipInfo
{
    public CDAPGFRequestShipInfo()
    {
        SetType(FLPACKET_CLIENT_GFREQUESTSHIPINFO);
    }
}

public partial class CDAPGFSelectObject
{
    public CDAPGFSelectObject()
    {
        SetType(FLPACKET_CLIENT_GFSELECTOBJECT);
    }
}

public partial class CDAPGFGoodBuy
{
    public CDAPGFGoodBuy()
    {
        SetType(FLPACKET_CLIENT_GFGOODBUY);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown20) ||
            !Write<uint>(unknown24) ||
            !Write<uint>(unknown28) ||
            !Write<uint>(unknown2C))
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
            !Read<uint>(ref unknown2C))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPGFGoodSell
{
    public CDAPGFGoodSell()
    {
        SetType(FLPACKET_CLIENT_GFGOODSELL);
    }
}

public partial class CDAPGFGoodVaporized
{
    public CDAPGFGoodVaporized()
    {
        SetType(FLPACKET_CLIENT_GFGOODVAPORIZED);
    }
}

public partial class CDAPReqShipArch
{
    public CDAPReqShipArch()
    {
        SetType(FLPACKET_CLIENT_REQSHIPARCH);
    }
}

public partial class CDAPReqEquipment
{
    public CDAPReqEquipment()
    {
        SetType(FLPACKET_CLIENT_REQEQUIPMENT);
    }
}

public partial class CDAPReqCargo
{
    public CDAPReqCargo()
    {
        SetType(FLPACKET_CLIENT_REQCARGO);
    }
}

public partial class CDAPReqAddItem
{
    public CDAPReqAddItem()
    {
        SetType(FLPACKET_CLIENT_REQADDITEM);
    }

    protected override void Destruct()
    {
        base.Destruct();
    }

    public void SetHardpoint(string? @string, uint length)
    {
        if (length > 0 && @string != null)
        {
            hardpoint = new byte[length];
            CopyAnsi(@string, hardpoint);
            hardpointLength = length;
        }
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(goodID) ||
            !Write<int>(count) ||
            !Write<float>(status) ||
            !Write<bool>(mounted) ||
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
        if (!Read<uint>(ref goodID) ||
            !Read<int>(ref count) ||
            !Read<float>(ref status) ||
            !Read<bool>(ref mounted) ||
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

public partial class CDAPReqModifyItem
{
    public CDAPReqModifyItem()
    {
        SetType(FLPACKET_CLIENT_REQMODIFYITEM);
    }

    protected override void Destruct()
    {
        base.Destruct();
    }

    public void SetHardpoint(string? @string, uint length)
    {
        if (length > 0 && @string != null)
        {
            hardpoint = new byte[length];
            CopyAnsi(@string, hardpoint);
            hardpointLength = length;
        }
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(slotID) ||
            !Write<int>(count) ||
            !Write<float>(status) ||
            !Write<bool>(mounted) ||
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
        if (!Read<uint>(ref slotID) ||
            !Read<int>(ref count) ||
            !Read<float>(ref status) ||
            !Read<bool>(ref mounted) ||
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

public partial class CDAPReqRemoveItem
{
    public CDAPReqRemoveItem()
    {
        SetType(FLPACKET_CLIENT_REQREMOVEITEM);
        unknown24 = 0xFFFFFFFF;
    }
}

public partial class CDAPReqSetCash
{
    public CDAPReqSetCash()
    {
        SetType(FLPACKET_CLIENT_REQSETCASH);
    }
}

public partial class CDAPReqChangeCash
{
    public CDAPReqChangeCash()
    {
        SetType(FLPACKET_CLIENT_REQCHANGECASH);
    }
}

public partial class CDAPCargoScan
{
    public CDAPCargoScan()
    {
        SetType(FLPACKET_CLIENT_CARGOSCAN);
    }
}

public partial class CDAPMunCollision
{
    public CDAPMunCollision()
    {
        unknown2C = SUBOBJ_ID_NONE;
        SetType(FLPACKET_CLIENT_MUNCOLLISION);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown20) ||
            !Write<uint>(unknown24) ||
            !Write<uint>(unknown28) ||
            !Write<ushort>(unknown2C) ||
            !Write<PacketVector>(pos))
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
            !Read<PacketVector>(ref pos))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPObjCollision
{
    public CDAPObjCollision()
    {
        SetType(FLPACKET_CLIENT_OBJCOLLISION);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown20) ||
            !Write<ushort>(unknown24) ||
            !Write<uint>(unknown28) ||
            !Write<ushort>(unknown2C) ||
            !Write<float>(unknown30))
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
            !Read<uint>(ref unknown28) ||
            !Read<ushort>(ref unknown2C) ||
            !Read<float>(ref unknown30))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPBadLandsObjCollision
{
    public CDAPBadLandsObjCollision()
    {
        SetType(FLPACKET_CLIENT_BADLANDSOBJCOLLISION);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown20) ||
            !Write<ushort>(unknown24) ||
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
            !Read<ushort>(ref unknown24) ||
            !Read<uint>(ref unknown28))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPMineAsteroid
{
    public CDAPMineAsteroid()
    {
        SetType(FLPACKET_CLIENT_MINEASTEROID);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(systemID) ||
            !Write<PacketVector>(pos) ||
            !Write<uint>(crateID) ||
            !Write<uint>(lootID) ||
            !Write<uint>(count))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref systemID) ||
            !Read<PacketVector>(ref pos) ||
            !Read<uint>(ref crateID) ||
            !Read<uint>(ref lootID) ||
            !Read<uint>(ref count))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPRequestUseItem
{
    public CDAPRequestUseItem()
    {
        SetType(FLPACKET_CLIENT_REQUEST_USE_ITEM);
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

public partial class CDAPReqCollisionGroups
{
    public CDAPReqCollisionGroups()
    {
        SetType(FLPACKET_CLIENT_REQCOLLISIONGROUPS);
    }
}

public partial class CDAPReqHullStatus
{
    public CDAPReqHullStatus()
    {
        SetType(FLPACKET_CLIENT_REQHULLSTATUS);
    }
}

public partial class CDAPReqInvincibility
{
    public CDAPReqInvincibility()
    {
        SetType(FLPACKET_CLIENT_REQINVINCIBILITY);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown20) ||
            !Write<byte>(unknown24) ||
            !Write<bool>(unknown25))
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
            !Read<bool>(ref unknown25))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPReqDifficultyScale
{
    public CDAPReqDifficultyScale()
    {
        SetType(FLPACKET_CLIENT_REQDIFFICULTYSCALE);
        unknown20 = 1.0f;
    }
}

public partial class CDAPSetManeuver
{
    public CDAPSetManeuver()
    {
        SetType(FLPACKET_CLIENT_SETMANEUVER);
    }
}

public partial class CDAPMissionResponse
{
    public CDAPMissionResponse()
    {
        SetType(FLPACKET_CLIENT_MISSIONRESPONSE);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown20) ||
            !Write<uint>(unknown24) ||
            !Write<bool>(unknown28))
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
            !Read<bool>(ref unknown28))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPRequestEvent
{
    public CDAPRequestEvent()
    {
        SetType(FLPACKET_CLIENT_REQUEST_EVENT);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<byte>(unknown20) ||
            !Write<uint>(unknown24) ||
            !Write<uint>(unknown28) ||
            !Write<uint>(unknown2C) ||
            !Write<sbyte>(unknown30))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<byte>(ref unknown20) ||
            !Read<uint>(ref unknown24) ||
            !Read<uint>(ref unknown28) ||
            !Read<uint>(ref unknown2C) ||
            !Read<sbyte>(ref unknown30))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPRequestCancel
{
    public CDAPRequestCancel()
    {
        SetType(FLPACKET_CLIENT_REQUEST_CANCEL);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<byte>(unknown20) ||
            !Write<uint>(unknown24) ||
            !Write<uint>(unknown28) ||
            !Write<sbyte>(unknown2C))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<byte>(ref unknown20) ||
            !Read<uint>(ref unknown24) ||
            !Read<uint>(ref unknown28) ||
            !Read<sbyte>(ref unknown2C))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPCommComplete
{
    public CDAPCommComplete()
    {
        SetType(FLPACKET_CLIENT_COMMCOMPLETE);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown20) ||
            !Write<uint>(unknown24) ||
            !Write<uint>(unknown28) ||
            !Write<uint>(unknown2C))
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
            !Read<uint>(ref unknown2C))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPHail
{
    public CDAPHail()
    {
        SetType(FLPACKET_CLIENT_HAIL);
    }
}

public partial class CDAPInterfaceItemUsed
{
    public CDAPInterfaceItemUsed()
    {
        SetType(FLPACKET_CLIENT_INTERFACEITEMUSED);
    }
}

public partial class CDAPAbortMission
{
    public CDAPAbortMission()
    {
        SetType(FLPACKET_CLIENT_ABORT_MISSION);
    }
}

public partial class CDAPRTCDone
{
    public CDAPRTCDone()
    {
        SetType(FLPACKET_CLIENT_RTCDONE);
    }
}

public partial class CDAPDbgCreateShip
{
    public CDAPDbgCreateShip()
    {
        SetType(FLPACKET_CLIENT_DBGCREATESHIP);
    }

    protected override void Destruct()
    {
        base.Destruct();
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown20) ||
            !Write<uint>(unknown24) ||
            !Write<uint>(unknown28) ||
            !Write<uint>(unknown2C) ||
            !Write<uint>(unknown30) ||
            !Write<PacketVector>(unknown34) ||
            !Write<PacketVector>(unknown40) ||
            !Write<PacketQuaternion>(unknown4C) ||
            !Write<uint>(unknown5C) ||
            !Write<uint>(unknown64) ||
            !WriteBytes<ushort>(unknown60, WideBytes(unknown64)) ||
            !Write<uint>(unknown68) ||
            !WriteBytes(unknown88, unknown68) ||
            !Write<uint>(unknown6C) ||
            !WriteBytes(unknown8C, unknown6C) ||
            !Write<uint>(unknown70) ||
            !Write<uint>(unknown74) ||
            !Write<uint>(unknown78) ||
            !Write<uint>(unknown7C) ||
            !Write<uint>(unknown80) ||
            !WriteBytes<uint>(unknown84, unknown80 * sizeof(uint)))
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
            !Read<uint>(ref unknown30) ||
            !Read<PacketVector>(ref unknown34) ||
            !Read<PacketVector>(ref unknown40) ||
            !Read<PacketQuaternion>(ref unknown4C) ||
            !Read<uint>(ref unknown5C) ||
            !Read<uint>(ref unknown64))
        {
            return stream.error;
        }
        if (unknown64 > 0)
        {
            if (!ReadArray(ref unknown60, unknown64))
            {
                return stream.error;
            }
        }

        if (!Read<uint>(ref unknown68))
        {
            return stream.error;
        }
        if (unknown68 > 0)
        {
            if (!ReadArray(ref unknown88, unknown68))
            {
                return stream.error;
            }
        }

        if (!Read<uint>(ref unknown6C))
        {
            return stream.error;
        }
        if (unknown6C > 0)
        {
            if (!ReadArray(ref unknown8C, unknown6C))
            {
                return stream.error;
            }
        }

        if (!Read<uint>(ref unknown70) ||
            !Read<uint>(ref unknown74) ||
            !Read<uint>(ref unknown78) ||
            !Read<uint>(ref unknown7C) ||
            !Read<uint>(ref unknown80))
        {
            return stream.error;
        }
        if (unknown80 > 0)
        {
            if (!ReadArray(ref unknown84, unknown80))
            {
                return stream.error;
            }
        }
        return EndRead(ref read);
    }
}

public partial class CDAPDbgLoadSystem
{
    public CDAPDbgLoadSystem()
    {
        SetType(FLPACKET_CLIENT_DBGLOADSYSTEM);
    }

    protected override void Destruct()
    {
        base.Destruct();
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown24) ||
            !WriteBytes(unknown20, unknown24))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref unknown24))
        {
            return stream.error;
        }
        if (unknown24 > 0)
        {
            if (!ReadArray(ref unknown20, unknown24))
            {
                return stream.error;
            }
        }
        return EndRead(ref read);
    }
}

public partial class CDAPDbgFreeSystem
{
    public CDAPDbgFreeSystem()
    {
        SetType(FLPACKET_CLIENT_DBGFREESYSTEM);
    }
}

public partial class CDAPDbgDestroyObject
{
    public CDAPDbgDestroyObject()
    {
        SetType(FLPACKET_CLIENT_DBGDESTROYOBJECT);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown20) ||
            !Write<ushort>(unknown24))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref unknown20) ||
            !Read<ushort>(ref unknown24))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public partial class CDAPDbgRelocateShip
{
    public CDAPDbgRelocateShip()
    {
        SetType(FLPACKET_CLIENT_DBGRELOCATE_SHIP);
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

public partial class CDAPDbgConsole
{
    public CDAPDbgConsole()
    {
        SetType(FLPACKET_CLIENT_DBGCONSOLE);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(unknown20) ||
            !WriteBytes(text, (uint)text.Length))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref unknown20) ||
            !ReadBytes(text, (uint)text.Length))
        {
            return stream.error;
        }
        return EndRead(ref read);
    }
}

public static partial class Globals
{
    public static int RegisterClientPackets(CDAPacketFactory? factory)
    {
        if (factory == null)
        {
            return PACKET_E_INVALID_ARG;
        }

        factory.Register(FLPACKET_CLIENT_REQCHANGECASH, "FLPACKET_CLIENT_REQCHANGECASH", CreatePacketOf<CDAPReqChangeCash>);
        factory.Register(FLPACKET_CLIENT_REQSETCASH, "FLPACKET_CLIENT_REQSETCASH", CreatePacketOf<CDAPReqSetCash>);
        factory.Register(FLPACKET_CLIENT_REQREMOVEITEM, "FLPACKET_CLIENT_REQREMOVEITEM", CreatePacketOf<CDAPReqRemoveItem>);
        factory.Register(FLPACKET_CLIENT_REQMODIFYITEM, "FLPACKET_CLIENT_REQMODIFYITEM", CreatePacketOf<CDAPReqModifyItem>);
        factory.Register(FLPACKET_CLIENT_REQCARGO, "FLPACKET_CLIENT_REQCARGO", CreatePacketOf<CDAPReqCargo>);
        factory.Register(FLPACKET_CLIENT_REQADDITEM, "FLPACKET_CLIENT_REQADDITEM", CreatePacketOf<CDAPReqAddItem>);
        factory.Register(FLPACKET_CLIENT_REQSHIPARCH, "FLPACKET_CLIENT_REQSHIPARCH", CreatePacketOf<CDAPReqShipArch>);
        factory.Register(FLPACKET_CLIENT_REQEQUIPMENT, "FLPACKET_CLIENT_REQEQUIPMENT", CreatePacketOf<CDAPReqEquipment>);
        factory.Register(FLPACKET_CLIENT_MUNCOLLISION, "FLPACKET_CLIENT_MUNCOLLISION", CreatePacketOf<CDAPMunCollision>);
        factory.Register(FLPACKET_CLIENT_BADLANDSOBJCOLLISION, "FLPACKET_CLIENT_BADLANDSOBJCOLLISION", CreatePacketOf<CDAPBadLandsObjCollision>);
        factory.Register(FLPACKET_CLIENT_OBJCOLLISION, "FLPACKET_CLIENT_OBJCOLLISION", CreatePacketOf<CDAPObjCollision>);
        factory.Register(FLPACKET_CLIENT_REQUEST_EVENT, "FLPACKET_CLIENT_REQUEST_EVENT", CreatePacketOf<CDAPRequestEvent>);
        factory.Register(FLPACKET_CLIENT_REQUEST_CANCEL, "FLPACKET_CLIENT_REQUEST_CANCEL", CreatePacketOf<CDAPRequestCancel>);
        factory.Register(FLPACKET_CLIENT_CARGOSCAN, "FLPACKET_CLIENT_CARGOSCAN", CreatePacketOf<CDAPCargoScan>);
        factory.Register(FLPACKET_CLIENT_REQUESTLAUNCH, "FLPACKET_CLIENT_REQUESTLAUNCH", CreatePacketOf<CDAPRequestLaunch>);
        factory.Register(FLPACKET_CLIENT_REQUESTCHARINFO, "FLPACKET_CLIENT_REQUESTCHARINFO", CreatePacketOf<CDAPRequestCharInfo>);
        factory.Register(FLPACKET_CLIENT_SKIP_AUTOSAVE, "FLPACKET_CLIENT_SKIP_AUTOSAVE", CreatePacketOf<CDAPSkipAutosave>);
        factory.Register(FLPACKET_CLIENT_SELECTCHARACTER, "FLPACKET_CLIENT_SELECTCHARACTER", CreatePacketOf<CDAPSelectCharacter>);
        factory.Register(FLPACKET_CLIENT_COMMCOMPLETE, "FLPACKET_CLIENT_COMMCOMPLETE", CreatePacketOf<CDAPCommComplete>);
        factory.Register(FLPACKET_CLIENT_REQUESTNEWCHARINFO, "FLPACKET_CLIENT_REQUESTNEWCHARINFO", CreatePacketOf<CDAPRequestNewCharInfo>);
        factory.Register(FLPACKET_CLIENT_CREATENEWCHAR, "FLPACKET_CLIENT_CREATENEWCHAR", CreatePacketOf<CDAPCreateNewChar>);
        factory.Register(FLPACKET_CLIENT_DESTROYCHAR, "FLPACKET_CLIENT_DESTROYCHAR", CreatePacketOf<CDAPDestroyChar>);
        factory.Register(FLPACKET_CLIENT_LOGIN, "FLPACKET_CLIENT_LOGIN", CreatePacketOf<CDAPLogin>);
        factory.Register(FLPACKET_CLIENT_ENTERBASE, "FLPACKET_CLIENT_ENTERBASE", CreatePacketOf<CDAPEnterBase>);
        factory.Register(FLPACKET_CLIENT_REQUESTBASEINFO, "FLPACKET_CLIENT_REQUESTBASEINFO", CreatePacketOf<CDAPRequestBaseInfo>);
        factory.Register(FLPACKET_CLIENT_REQUESTLOCATIONINFO, "FLPACKET_CLIENT_REQUESTLOCATIONINFO", CreatePacketOf<CDAPRequestLocationInfo>);
        factory.Register(FLPACKET_CLIENT_GFREQUESTSHIPINFO, "FLPACKET_CLIENT_GFREQUESTSHIPINFO", CreatePacketOf<CDAPGFRequestShipInfo>);
        factory.Register(FLPACKET_CLIENT_SYSTEM_SWITCH_OUT_COMPLETE, "FLPACKET_CLIENT_SYSTEM_SWITCH_OUT_COMPLETE", CreatePacketOf<CDAPSystemSwitchOutComplete>);
        factory.Register(FLPACKET_CLIENT_EXITBASE, "FLPACKET_CLIENT_EXITBASE", CreatePacketOf<CDAPExitBase>);
        factory.Register(FLPACKET_CLIENT_ENTERLOCATION, "FLPACKET_CLIENT_ENTERLOCATION", CreatePacketOf<CDAPEnterLocation>);
        factory.Register(FLPACKET_CLIENT_EXITLOCATION, "FLPACKET_CLIENT_EXITLOCATION", CreatePacketOf<CDAPExitLocation>);
        factory.Register(FLPACKET_CLIENT_REQUESTCREATESHIP, "FLPACKET_CLIENT_REQUESTCREATESHIP", CreatePacketOf<CDAPRequestCreateShip>);
        factory.Register(FLPACKET_CLIENT_INTERFACEITEMUSED, "FLPACKET_CLIENT_INTERFACEITEMUSED", CreatePacketOf<CDAPInterfaceItemUsed>);
        factory.Register(FLPACKET_CLIENT_RTCDONE, "FLPACKET_CLIENT_RTCDONE", CreatePacketOf<CDAPRTCDone>);
        factory.Register(FLPACKET_CLIENT_ABORT_MISSION, "FLPACKET_CLIENT_ABORT_MISSION", CreatePacketOf<CDAPAbortMission>);
        factory.Register(FLPACKET_CLIENT_LAUNCHCOMPLETE, "FLPACKET_CLIENT_LAUNCHCOMPLETE", CreatePacketOf<CDAPLaunchComplete>);
        factory.Register(FLPACKET_CLIENT_JUMPINCOMPLETE, "FLPACKET_CLIENT_JUMPINCOMPLETE", CreatePacketOf<CDAPJumpInComplete>);
        factory.Register(FLPACKET_CLIENT_HAIL, "FLPACKET_CLIENT_HAIL", CreatePacketOf<CDAPHail>);
        factory.Register(FLPACKET_CLIENT_GFGOODBUY, "FLPACKET_CLIENT_GFGOODBUY", CreatePacketOf<CDAPGFGoodBuy>);
        factory.Register(FLPACKET_CLIENT_GFGOODSELL, "FLPACKET_CLIENT_GFGOODSELL", CreatePacketOf<CDAPGFGoodSell>);
        factory.Register(FLPACKET_CLIENT_GFGOODVAPORIZED, "FLPACKET_CLIENT_GFGOODVAPORIZED", CreatePacketOf<CDAPGFGoodVaporized>);
        factory.Register(FLPACKET_CLIENT_GFSELECTOBJECT, "FLPACKET_CLIENT_GFSELECTOBJECT", CreatePacketOf<CDAPGFSelectObject>);
        factory.Register(FLPACKET_CLIENT_SAVEGAME, "FLPACKET_CLIENT_SAVEGAME", CreatePacketOf<CDAPSaveGame>);
        factory.Register(FLPACKET_CLIENT_MINEASTEROID, "FLPACKET_CLIENT_MINEASTEROID", CreatePacketOf<CDAPMineAsteroid>);
        factory.Register(FLPACKET_CLIENT_MISSIONRESPONSE, "FLPACKET_CLIENT_MISSIONRESPONSE", CreatePacketOf<CDAPMissionResponse>);
        factory.Register(FLPACKET_CLIENT_DBGCREATESHIP, "FLPACKET_CLIENT_DBGCREATESHIP", CreatePacketOf<CDAPDbgCreateShip>);
        factory.Register(FLPACKET_CLIENT_DBGLOADSYSTEM, "FLPACKET_CLIENT_DBGLOADSYSTEM", CreatePacketOf<CDAPDbgLoadSystem>);
        factory.Register(FLPACKET_CLIENT_DBGFREESYSTEM, "FLPACKET_CLIENT_DBGFREESYSTEM", CreatePacketOf<CDAPDbgFreeSystem>);
        factory.Register(FLPACKET_CLIENT_DOCK, "FLPACKET_CLIENT_DOCK", CreatePacketOf<CDAPDock>);
        factory.Register(FLPACKET_CLIENT_DBGCONSOLE, "FLPACKET_CLIENT_DBGCONSOLE", CreatePacketOf<CDAPDbgConsole>);
        factory.Register(FLPACKET_CLIENT_DBGDESTROYOBJECT, "FLPACKET_CLIENT_DBGDESTROYOBJECT", CreatePacketOf<CDAPDbgDestroyObject>);
        factory.Register(FLPACKET_CLIENT_DBGRELOCATE_SHIP, "FLPACKET_CLIENT_DBGRELOCATE_SHIP", CreatePacketOf<CDAPDbgRelocateShip>);
        factory.Register(FLPACKET_CLIENT_SETMANEUVER, "FLPACKET_CLIENT_SETMANEUVER", CreatePacketOf<CDAPSetManeuver>);
        factory.Register(FLPACKET_CLIENT_REQCOLLISIONGROUPS, "FLPACKET_CLIENT_REQCOLLISIONGROUPS", CreatePacketOf<CDAPReqCollisionGroups>);
        factory.Register(FLPACKET_CLIENT_REQHULLSTATUS, "FLPACKET_CLIENT_REQHULLSTATUS", CreatePacketOf<CDAPReqHullStatus>);
        factory.Register(FLPACKET_CLIENT_REQUEST_USE_ITEM, "FLPACKET_CLIENT_REQUEST_USE_ITEM", CreatePacketOf<CDAPRequestUseItem>);
        factory.Register(FLPACKET_CLIENT_REQINVINCIBILITY, "FLPACKET_CLIENT_REQINVINCIBILITY", CreatePacketOf<CDAPReqInvincibility>);
        factory.Register(FLPACKET_CLIENT_MISSIONSAVEB, "FLPACKET_CLIENT_MISSIONSAVEB", CreatePacketOf<CDAPMissionSaveB>);
        factory.Register(FLPACKET_CLIENT_REQDIFFICULTYSCALE, "FLPACKET_CLIENT_REQDIFFICULTYSCALE", CreatePacketOf<CDAPReqDifficultyScale>);
        return PACKET_OK;
    }
}

internal static partial class FLPacketClient_cpp
{
}
