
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
        if (!BeginWrite(buffer, maxSize) ||
            !Write<bool>(data.newAccount) ||
            !Write<byte>(accountLength))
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

        if (!WriteBytes((global::System.ReadOnlySpan<ushort>)data.account, WideBytes(accountLength)))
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
        if (!Read<bool>(ref data.newAccount) ||
            !Read<byte>(ref accountLength) ||
            !ReadBytes((global::System.Span<ushort>)data.account, WideBytes(accountLength)))
        {
            return stream.error;
        }
        data.account[accountLength] = 0;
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
            !Write<uint>(id) ||
            !Write<bool>(enter))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref id) ||
            !Read<bool>(ref enter))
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

public partial class CDAPGFSelectObject
{
    public CDAPGFSelectObject()
    {
        SetType(FLPACKET_CLIENT_GFSELECTOBJECT);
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

public partial class CDAPReqAddItem
{
    public CDAPReqAddItem()
    {
        SetType(FLPACKET_CLIENT_REQADDITEM);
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
        second = 0xFFFFFFFF;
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
        subObj = SUBOBJ_ID_NONE;
        SetType(FLPACKET_CLIENT_MUNCOLLISION);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !Write<uint>(munition) ||
            !Write<uint>(attacker) ||
            !Write<uint>(target) ||
            !Write<ushort>(subObj))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref munition) ||
            !Read<uint>(ref attacker) ||
            !Read<uint>(ref target) ||
            !Read<ushort>(ref subObj))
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
            !Write<uint>(target) ||
            !Write<ushort>(subObj) ||
            !Write<uint>(attacker) ||
            !Write<float>(damage))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref target) ||
            !Read<ushort>(ref subObj) ||
            !Read<uint>(ref attacker) ||
            !Read<float>(ref damage))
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
            !Write<uint>(@object) ||
            !Write<uint>(killer))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref @object) ||
            !Read<uint>(ref killer))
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
            !Write<uint>(ship) ||
            !Write<byte>(reason) ||
            !Write<bool>(enable))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref ship) ||
            !Read<byte>(ref reason) ||
            !Read<bool>(ref enable))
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
        value = 1.0f;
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
            !Write<uint>(id) ||
            !Write<uint>(kind) ||
            !Write<bool>(accepted))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<uint>(ref id) ||
            !Read<uint>(ref kind) ||
            !Read<bool>(ref accepted))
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
            !Write<byte>(requestType) ||
            !Write<uint>(ship) ||
            !Write<uint>(target) ||
            !Write<uint>(param) ||
            !Write<sbyte>(noTimeout))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<byte>(ref requestType) ||
            !Read<uint>(ref ship) ||
            !Read<uint>(ref target) ||
            !Read<uint>(ref param) ||
            !Read<sbyte>(ref noTimeout))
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
            !Write<byte>(requestType) ||
            !Write<uint>(ship) ||
            !Write<uint>(target) ||
            !Write<sbyte>(param))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!Read<byte>(ref requestType) ||
            !Read<uint>(ref ship) ||
            !Read<uint>(ref target) ||
            !Read<sbyte>(ref param))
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
            !Write<uint>(sender) ||
            !Write<uint>(receiver) ||
            !Write<uint>(line) ||
            !Write<uint>(result))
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
            !Read<uint>(ref line) ||
            !Read<uint>(ref result))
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

public static partial class Globals
{
    public static void RegisterClientPackets(CDAPacketFactory factory)
    {
        factory.Register(FLPACKET_CLIENT_REQCHANGECASH, CreatePacketOf<CDAPReqChangeCash>);
        factory.Register(FLPACKET_CLIENT_REQSETCASH, CreatePacketOf<CDAPReqSetCash>);
        factory.Register(FLPACKET_CLIENT_REQREMOVEITEM, CreatePacketOf<CDAPReqRemoveItem>);
        factory.Register(FLPACKET_CLIENT_REQMODIFYITEM, CreatePacketOf<CDAPReqModifyItem>);
        factory.Register(FLPACKET_CLIENT_REQADDITEM, CreatePacketOf<CDAPReqAddItem>);
        factory.Register(FLPACKET_CLIENT_REQSHIPARCH, CreatePacketOf<CDAPReqShipArch>);
        factory.Register(FLPACKET_CLIENT_REQEQUIPMENT, CreatePacketOf<CDAPReqEquipment>);
        factory.Register(FLPACKET_CLIENT_MUNCOLLISION, CreatePacketOf<CDAPMunCollision>);
        factory.Register(FLPACKET_CLIENT_BADLANDSOBJCOLLISION, CreatePacketOf<CDAPBadLandsObjCollision>);
        factory.Register(FLPACKET_CLIENT_OBJCOLLISION, CreatePacketOf<CDAPObjCollision>);
        factory.Register(FLPACKET_CLIENT_REQUEST_EVENT, CreatePacketOf<CDAPRequestEvent>);
        factory.Register(FLPACKET_CLIENT_REQUEST_CANCEL, CreatePacketOf<CDAPRequestCancel>);
        factory.Register(FLPACKET_CLIENT_CARGOSCAN, CreatePacketOf<CDAPCargoScan>);
        factory.Register(FLPACKET_CLIENT_REQUESTLAUNCH, CreatePacketOf<CDAPRequestLaunch>);
        factory.Register(FLPACKET_CLIENT_REQUESTCHARINFO, CreatePacketOf<CDAPRequestCharInfo>);
        factory.Register(FLPACKET_CLIENT_SKIP_AUTOSAVE, CreatePacketOf<CDAPSkipAutosave>);
        factory.Register(FLPACKET_CLIENT_SELECTCHARACTER, CreatePacketOf<CDAPSelectCharacter>);
        factory.Register(FLPACKET_CLIENT_COMMCOMPLETE, CreatePacketOf<CDAPCommComplete>);
        factory.Register(FLPACKET_CLIENT_CREATENEWCHAR, CreatePacketOf<CDAPCreateNewChar>);
        factory.Register(FLPACKET_CLIENT_DESTROYCHAR, CreatePacketOf<CDAPDestroyChar>);
        factory.Register(FLPACKET_CLIENT_LOGIN, CreatePacketOf<CDAPLogin>);
        factory.Register(FLPACKET_CLIENT_ENTERBASE, CreatePacketOf<CDAPEnterBase>);
        factory.Register(FLPACKET_CLIENT_REQUESTBASEINFO, CreatePacketOf<CDAPRequestBaseInfo>);
        factory.Register(FLPACKET_CLIENT_REQUESTLOCATIONINFO, CreatePacketOf<CDAPRequestLocationInfo>);
        factory.Register(FLPACKET_CLIENT_SYSTEM_SWITCH_OUT_COMPLETE, CreatePacketOf<CDAPSystemSwitchOutComplete>);
        factory.Register(FLPACKET_CLIENT_EXITBASE, CreatePacketOf<CDAPExitBase>);
        factory.Register(FLPACKET_CLIENT_ENTERLOCATION, CreatePacketOf<CDAPEnterLocation>);
        factory.Register(FLPACKET_CLIENT_EXITLOCATION, CreatePacketOf<CDAPExitLocation>);
        factory.Register(FLPACKET_CLIENT_REQUESTCREATESHIP, CreatePacketOf<CDAPRequestCreateShip>);
        factory.Register(FLPACKET_CLIENT_RTCDONE, CreatePacketOf<CDAPRTCDone>);
        factory.Register(FLPACKET_CLIENT_ABORT_MISSION, CreatePacketOf<CDAPAbortMission>);
        factory.Register(FLPACKET_CLIENT_LAUNCHCOMPLETE, CreatePacketOf<CDAPLaunchComplete>);
        factory.Register(FLPACKET_CLIENT_JUMPINCOMPLETE, CreatePacketOf<CDAPJumpInComplete>);
        factory.Register(FLPACKET_CLIENT_HAIL, CreatePacketOf<CDAPHail>);
        factory.Register(FLPACKET_CLIENT_GFSELECTOBJECT, CreatePacketOf<CDAPGFSelectObject>);
        factory.Register(FLPACKET_CLIENT_SAVEGAME, CreatePacketOf<CDAPSaveGame>);
        factory.Register(FLPACKET_CLIENT_MINEASTEROID, CreatePacketOf<CDAPMineAsteroid>);
        factory.Register(FLPACKET_CLIENT_MISSIONRESPONSE, CreatePacketOf<CDAPMissionResponse>);
        factory.Register(FLPACKET_CLIENT_DOCK, CreatePacketOf<CDAPDock>);
        factory.Register(FLPACKET_CLIENT_SETMANEUVER, CreatePacketOf<CDAPSetManeuver>);
        factory.Register(FLPACKET_CLIENT_REQCOLLISIONGROUPS, CreatePacketOf<CDAPReqCollisionGroups>);
        factory.Register(FLPACKET_CLIENT_REQHULLSTATUS, CreatePacketOf<CDAPReqHullStatus>);
        factory.Register(FLPACKET_CLIENT_REQUEST_USE_ITEM, CreatePacketOf<CDAPRequestUseItem>);
        factory.Register(FLPACKET_CLIENT_REQINVINCIBILITY, CreatePacketOf<CDAPReqInvincibility>);
        factory.Register(FLPACKET_CLIENT_MISSIONSAVEB, CreatePacketOf<CDAPMissionSaveB>);
        factory.Register(FLPACKET_CLIENT_REQDIFFICULTYSCALE, CreatePacketOf<CDAPReqDifficultyScale>);
    }
}
