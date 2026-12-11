
namespace Liberty.Game.Network;

public partial class CDAPLogin
{
    public CDAPLogin()
    {
        SetType(FLPACKET_CLIENT_LOGIN);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        char[] account = data.account.ToCharArray();
        for (int c = 0; c < account.Length; c++)
        {
            if (account[c] >= 'A' && account[c] <= 'Z')
            {
                account[c] = (char)(account[c] + ('a' - 'A'));
            }
        }

        byte accountLength = (byte)account.Length;
        if (!BeginWrite(buffer, maxSize) ||
            !WriteBool(data.newAccount) ||
            !WriteByte(accountLength) ||
            !WriteChars(account, accountLength))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        data = new SLoginInfo();

        byte accountLength = 0;
        if (!ReadBool(ref data.newAccount) ||
            !ReadByte(ref accountLength) ||
            !ReadChars(ref data.account, accountLength))
        {
            return stream.error;
        }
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
        byte[] file = id.GetBytes();
        ushort length = (ushort)file.Length;
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt16(length) ||
            !WriteBytes(file, length))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        ushort length = 0;
        if (!ReadUInt16(ref length))
        {
            return stream.error;
        }
        if (length > CHARACTER_ID.MAX_FILE_NAME_LENGTH)
        {
            return PACKET_E_TOO_LONG;
        }
        byte[] file = new byte[length];
        if (!ReadBytes(file, length))
        {
            return stream.error;
        }
        id = CHARACTER_ID.FromBytes(file);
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
            !WriteString(data.name) ||
            !WriteUInt32(data.nickName) ||
            !WriteUInt32(data.@base) ||
            !WriteUInt32(data.package) ||
            !WriteUInt32(data.pilot))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        string? name = null;
        if (!ReadString(ref name))
        {
            return stream.error;
        }
        if (name != null)
        {
            data.name = FieldText(name, SCreateCharacterInfo.NAME_CHARS);
        }

        if (!ReadUInt32(ref data.nickName) ||
            !ReadUInt32(ref data.@base) ||
            !ReadUInt32(ref data.package) ||
            !ReadUInt32(ref data.pilot))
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

    public void SetDescription(string? text)
    {
        if (text != null)
        {
            description = Text.BeforeNul(text);
        }
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        string terminated = description != null ? description + '\0' : "";
        uint length = (uint)terminated.Length;
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(length) ||
            !WriteChars(terminated, length))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint length = 0;
        if (!ReadUInt32(ref length))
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
            description = Text.BeforeNul(text);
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
            !WriteUInt32(id) ||
            !WriteBool(enter))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref id) ||
            !ReadBool(ref enter))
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

    public void SetHardpoint(string @string)
    {
        hardpoint = AnsiText(@string);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        byte[] terminated = TerminatedAnsi(hardpoint);
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(goodID) ||
            !WriteInt32(count) ||
            !WriteSingle(status) ||
            !WriteBool(mounted) ||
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
        if (!ReadUInt32(ref goodID) ||
            !ReadInt32(ref count) ||
            !ReadSingle(ref status) ||
            !ReadBool(ref mounted) ||
            !ReadUInt32(ref hardpointLength) ||
            !ReadTerminatedAnsi(ref hardpoint, hardpointLength))
        {
            return stream.error;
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

    public void SetHardpoint(string @string)
    {
        hardpoint = AnsiText(@string);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        byte[] terminated = TerminatedAnsi(hardpoint);
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(slotID) ||
            !WriteInt32(count) ||
            !WriteSingle(status) ||
            !WriteBool(mounted) ||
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
        if (!ReadUInt32(ref slotID) ||
            !ReadInt32(ref count) ||
            !ReadSingle(ref status) ||
            !ReadBool(ref mounted) ||
            !ReadUInt32(ref hardpointLength) ||
            !ReadTerminatedAnsi(ref hardpoint, hardpointLength))
        {
            return stream.error;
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
            !WriteUInt32(munition) ||
            !WriteUInt32(attacker) ||
            !WriteUInt32(target) ||
            !WriteUInt16(subObj))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref munition) ||
            !ReadUInt32(ref attacker) ||
            !ReadUInt32(ref target) ||
            !ReadUInt16(ref subObj))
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
            !WriteUInt32(target) ||
            !WriteUInt16(subObj) ||
            !WriteUInt32(attacker) ||
            !WriteSingle(damage))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref target) ||
            !ReadUInt16(ref subObj) ||
            !ReadUInt32(ref attacker) ||
            !ReadSingle(ref damage))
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
            !WriteUInt32(@object) ||
            !WriteUInt32(killer))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref @object) ||
            !ReadUInt32(ref killer))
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
            !WriteUInt32(systemID) ||
            !WriteVector(pos) ||
            !WriteUInt32(crateID) ||
            !WriteUInt32(lootID) ||
            !WriteUInt32(count))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref systemID) ||
            !ReadVector(ref pos) ||
            !ReadUInt32(ref crateID) ||
            !ReadUInt32(ref lootID) ||
            !ReadUInt32(ref count))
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
            !WriteUInt32(ship) ||
            !WriteByte(reason) ||
            !WriteBool(enable))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref ship) ||
            !ReadByte(ref reason) ||
            !ReadBool(ref enable))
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
            !WriteUInt32(id) ||
            !WriteUInt32(kind) ||
            !WriteBool(accepted))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref id) ||
            !ReadUInt32(ref kind) ||
            !ReadBool(ref accepted))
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
            !WriteByte(requestType) ||
            !WriteUInt32(ship) ||
            !WriteUInt32(target) ||
            !WriteUInt32(param) ||
            !WriteBool(noTimeout))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadByte(ref requestType) ||
            !ReadUInt32(ref ship) ||
            !ReadUInt32(ref target) ||
            !ReadUInt32(ref param) ||
            !ReadBool(ref noTimeout))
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
            !WriteByte(requestType) ||
            !WriteUInt32(ship) ||
            !WriteUInt32(target) ||
            !WriteSByte(param))
        {
            return PACKET_E_WRITE;
        }
        return EndWrite(ref written);
    }

    public override int UnSerialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadByte(ref requestType) ||
            !ReadUInt32(ref ship) ||
            !ReadUInt32(ref target) ||
            !ReadSByte(ref param))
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
            !WriteUInt32(sender) ||
            !WriteUInt32(receiver) ||
            !WriteUInt32(line) ||
            !WriteUInt32(result))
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
            !ReadUInt32(ref line) ||
            !ReadUInt32(ref result))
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
