global using static Liberty.Game.Server.CommResult;
global using static Liberty.Game.Server.EFLConnection;
global using static Liberty.Game.Server.InvincibilityReason;

namespace Liberty.Game.Server;

public enum EFLConnection
{
}

public enum InvincibilityReason
{
    INVINCIBILITY_DOCKING = 2,
    INVINCIBILITY_CUT_SCENE = 5,
}

public enum CommResult
{
}

public partial class SStartupInfo : IClone<SStartupInfo>
{
    public string clientDll { get; set => field = Text.Fit(value, 259); } = "";
    public string iniPath { get; set => field = Text.Fit(value, 259); } = "";
    public int maxPlayers;
    public int port;
    public bool allowPvp;
    public bool allowNewPlayers;
    public bool multipleCharacters;

    public SStartupInfo Clone()
    {
        SStartupInfo copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(SStartupInfo other)
    {
        clientDll = other.clientDll;
        iniPath = other.iniPath;
        maxPlayers = other.maxPlayers;
        port = other.port;
        allowPvp = other.allowPvp;
        allowNewPlayers = other.allowNewPlayers;
        multipleCharacters = other.multipleCharacters;
    }

    public void Zero()
    {
        clientDll = "";
        iniPath = "";
        maxPlayers = 0;
        port = 0;
        allowPvp = false;
        allowNewPlayers = false;
        multipleCharacters = false;
    }
}

public partial class ServerStats : IClone<ServerStats>
{
    public uint players;
    public uint logins;
    public uint logouts;
    public uint failedLogins;
    public uint deaths;
    public uint unknown14;
    public uint unknown18;
    public uint abortedMissions;
    public uint unknown20;
    public uint unknown24;
    public uint unknown28;

    public ServerStats Clone()
    {
        ServerStats copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(ServerStats other)
    {
        players = other.players;
        logins = other.logins;
        logouts = other.logouts;
        failedLogins = other.failedLogins;
        deaths = other.deaths;
        unknown14 = other.unknown14;
        unknown18 = other.unknown18;
        abortedMissions = other.abortedMissions;
        unknown20 = other.unknown20;
        unknown24 = other.unknown24;
        unknown28 = other.unknown28;
    }

    public void Zero()
    {
        players = 0;
        logins = 0;
        logouts = 0;
        failedLogins = 0;
        deaths = 0;
        unknown14 = 0;
        unknown18 = 0;
        abortedMissions = 0;
        unknown20 = 0;
        unknown24 = 0;
        unknown28 = 0;
    }
}

public abstract partial class IServer : IClone<IServer>
{
    public abstract void FireWeapon(uint client, XFireWeaponInfo info);

    public abstract void ActivateEquip(uint client, XActivateEquip info);

    public abstract void ActivateCruise(uint client, XActivateCruise info);

    public abstract void ActivateThrusters(uint client, XActivateThrusters info);

    public abstract void SetTarget(uint client, XSetTarget info);

    public abstract void TractorObjects(uint client, XTractorObjects info);

    public abstract void GoTradelane(uint client, XGoTradelane info);

    public abstract void StopTradelane(uint client, uint ship, uint ring1, uint ring2);

    public abstract void JettisonCargo(uint client, XJettisonCargo info);

    public abstract bool Startup(SStartupInfo info);

    public abstract void Shutdown();

    public abstract int Update();

    public abstract void ElapseTime(float seconds);

    public abstract void SetActiveConnection(EFLConnection connection);

    public abstract bool SwapConnections(EFLConnection a, EFLConnection b);

    public abstract void Connect(string? address, ref string password);

    public abstract void DisConnect(uint client, EFLConnection connection);

    public abstract void OnConnect(uint client);

    public abstract void Login(SLoginInfo info, uint client);

    public abstract void CharacterInfoReq(uint client, bool arg1);

    public abstract void CharacterSelect(in CHARACTER_ID id, uint client);

    public abstract void NewCharacterInfoReq(uint client);

    public abstract void CreateNewCharacter(in SCreateCharacterInfo info, uint client);

    public abstract void DestroyCharacter(in CHARACTER_ID id, uint client);

    public abstract void CharacterSkipAutosave(uint client);

    public abstract void ReqShipArch(uint arch_id, uint client);

    public abstract void ReqHullStatus(float status, uint client);

    public abstract void ReqCollisionGroups(StdList<CollisionGroupDesc> groups, uint client);

    public abstract void ReqEquipment(EquipDescList equipment, uint client);

    public abstract void ReqCargo(EquipDescList cargo, uint client);

    public abstract void ReqAddItem(uint good_id, string? hardpoint, int count, float status, bool mounted, uint client);

    public abstract void ReqRemoveItem(ushort slot_id, int count, uint client);

    public abstract void ReqModifyItem(ushort slot_id, string? hardpoint, int count, float status, bool mounted, uint client);

    public abstract void ReqSetCash(int cash, uint client);

    public abstract void ReqChangeCash(int delta, uint client);

    public abstract void BaseEnter(uint base_id, uint client);

    public abstract void BaseExit(uint base_id, uint client);

    public abstract void LocationEnter(uint location_id, uint client);

    public abstract void LocationExit(uint location_id, uint client);

    public abstract void BaseInfoRequest(uint arg0, uint arg1, bool arg2);

    public abstract void LocationInfoRequest(uint arg0, uint arg1, bool arg2);

    public abstract void GFObjSelect(uint arg0, uint arg1);

    public abstract void GFGoodVaporized(in SGFGoodVaporizedInfo info, uint client);

    public abstract void MissionResponse(uint arg0, uint arg1, bool arg2, uint client);

    public abstract void GFGoodBuy(in SGFGoodBuyInfo info, uint client);

    public abstract void GFGoodSell(in SGFGoodSellInfo info, uint client);

    public abstract void SystemSwitchOutComplete(uint ship, uint client);

    public abstract void PlayerLaunch(uint ship, uint client);

    public abstract void LaunchComplete(uint base_id, uint ship);

    public abstract void JumpInComplete(uint system_id, uint ship);

    public abstract void Hail(uint arg0, uint arg1, uint arg2);

    public abstract void SPObjUpdate(SSPObjUpdateInfo info, uint client);

    public abstract void SPMunitionCollision(SSPMunitionCollisionInfo info, uint client);

    public abstract void SPBadLandsObjCollision(in SSPBadLandsObjCollisionInfo info, uint client);

    public abstract void SPObjCollision(in SSPObjCollisionInfo info, uint client);

    public abstract void SPRequestUseItem(in SSPUseItem info, uint client);

    public abstract void SPRequestInvincibility(uint ship, bool enable, InvincibilityReason reason, uint client);

    public abstract void SaveGame(in CHARACTER_ID id, string? description, uint client);

    public abstract void MissionSaveB(uint client, uint arg1);

    public abstract void RequestEvent(int type, uint ship, uint target, uint arg3, uint arg4, uint client);

    public abstract void RequestCancel(int type, uint ship, uint arg2, uint arg3, uint client);

    public abstract void MineAsteroid(uint system_id, in Vector pos, uint crate_id, uint loot_id, uint count, uint client);

    public abstract void CommComplete(uint arg0, uint arg1, uint arg2, CommResult result);

    public abstract void RequestCreateShip(uint client);

    public abstract void SPScanCargo(uint arg0, uint arg1, uint client);

    public abstract void SetManeuver(uint client, in XSetManeuver info);

    public abstract void InterfaceItemUsed(uint arg0, uint arg1);

    public abstract void AbortMission(uint client, uint arg1);

    public abstract void RTCDone(uint arg0, uint arg1);

    public abstract void SetWeaponGroup(uint client, string groups);

    public abstract void SetVisitedState(uint client, StdVector<VisitEntry> visits);

    public abstract void RequestBestPath(uint client, BestPath request);

    public abstract void RequestPlayerStats(uint client);

    public abstract void PopUpDialog(uint client, uint button);

    public abstract void RequestGroupPositions(uint client);

    public abstract void SetMissionLog(uint client, MissionLogData log);

    public abstract void SetInterfaceState(uint client, int state);

    public abstract void RequestRankLevel(uint client);

    public abstract void InitiateTrade(uint client, uint target);

    public abstract void TerminateTrade(uint client, int accepted);

    public abstract void AcceptTrade(uint client, bool accept);

    public abstract void SetTradeMoney(uint client, uint money);

    public abstract void AddTradeEquip(uint client, EquipDesc item);

    public abstract void DelTradeEquip(uint client, EquipDesc item);

    public abstract void RequestTrade(uint client, uint target);

    public abstract void StopTradeRequest(uint client);

    public abstract void ReqDifficultyScale(float scale, uint client);

    public abstract uint GetServerID();

    public abstract string? GetServerSig();

    public abstract void DumpPacketStats(string? file_name);

    public abstract void Dock(uint arg0, uint arg1);

    public IServer Clone()
    {
        return (IServer)MemberwiseClone();
    }

    public void CopyFrom(IServer other)
    {
    }
}

public partial interface IChatServer
{
    void SubmitChat(CHAT_ID from, uint size, object? rdl, CHAT_ID to, int arg4);
}

public partial class IServerImpl : IServer, IChatServer
{
    public IServerImpl()
    {
        factory = null;
    }

    public CDAPacketFactory? factory;
}

public delegate IServer? GetServerInterfaceProc();

public delegate IChatServer? GetChatServerInterfaceProc();
