global using static Liberty.Game.Server.CommResult;
global using static Liberty.Game.Server.InvincibilityReason;
using System.Collections.Generic;

namespace Liberty.Game.Server;

public enum InvincibilityReason
{
    INVINCIBILITY_DOCKING = 2,
    INVINCIBILITY_CUT_SCENE = 5,
}

public enum CommResult
{
}

public partial class SStartupInfo
{
    public IClient? client;
    public IChatClient? chatClient;
    public string iniPath = "";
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
        client = other.client;
        chatClient = other.chatClient;
        iniPath = other.iniPath;
        maxPlayers = other.maxPlayers;
        port = other.port;
        allowPvp = other.allowPvp;
        allowNewPlayers = other.allowNewPlayers;
        multipleCharacters = other.multipleCharacters;
    }

    public void Zero()
    {
        client = null;
        chatClient = null;
        iniPath = "";
        maxPlayers = 0;
        port = 0;
        allowPvp = false;
        allowNewPlayers = false;
        multipleCharacters = false;
    }
}

public partial class ServerStats
{
    public uint players;

    public void CopyFrom(ServerStats other)
    {
        players = other.players;
    }

    public void Zero()
    {
        players = 0;
    }
}

public abstract partial class IServer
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

    public abstract void Update();

    public abstract void ElapseTime(float seconds);

    public abstract void Connect(string? address, string? password);

    public abstract void DisConnect(uint client);

    public abstract void OnConnect(uint client);

    public abstract void Login(SLoginInfo info, uint client);

    public abstract void CharacterInfoReq(uint client, bool noCharacters);

    public abstract void CharacterSelect(in CHARACTER_ID id, uint client);

    public abstract void CreateNewCharacter(SCreateCharacterInfo info, uint client);

    public abstract void DestroyCharacter(in CHARACTER_ID id, uint client);

    public abstract void CharacterSkipAutosave(uint client);

    public abstract void ReqShipArch(uint arch_id, uint client);

    public abstract void ReqHullStatus(float status, uint client);

    public abstract void ReqCollisionGroups(List<CollisionGroupDesc> groups, uint client);

    public abstract void ReqEquipment(EquipDescList equipment, uint client);

    public abstract void ReqAddItem(uint good_id, string? hardpoint, int count, float status, bool mounted, uint client);

    public abstract void ReqRemoveItem(ushort slot_id, int count, uint client);

    public abstract void ReqModifyItem(ushort slot_id, string? hardpoint, int count, float status, bool mounted, uint client);

    public abstract void ReqSetCash(int cash, uint client);

    public abstract void ReqChangeCash(int delta, uint client);

    public abstract void BaseEnter(uint base_id, uint client);

    public abstract void BaseExit(uint base_id, uint client);

    public abstract void LocationEnter(uint location_id, uint client);

    public abstract void LocationExit(uint location_id, uint client);

    public abstract void BaseInfoRequest(uint base_id, uint client, bool enter);

    public abstract void LocationInfoRequest(uint location_id, uint client, bool enter);

    public abstract void GFObjSelect(uint @object, uint client);

    public abstract void MissionResponse(uint id, uint type, bool accepted, uint client);

    public abstract void SystemSwitchOutComplete(uint ship, uint client);

    public abstract void PlayerLaunch(uint ship, uint client);

    public abstract void LaunchComplete(uint base_id, uint ship);

    public abstract void JumpInComplete(uint system_id, uint ship);

    public abstract void Hail(uint ship, uint target, uint system);

    public abstract void SPObjUpdate(SSPObjUpdateInfo info, uint client);

    public abstract void SPMunitionCollision(SSPMunitionCollisionInfo info, uint client);

    public abstract void SPBadLandsObjCollision(in SSPBadLandsObjCollisionInfo info);

    public abstract void SPObjCollision(in SSPObjCollisionInfo info);

    public abstract void SPRequestUseItem(in SSPUseItem info, uint client);

    public abstract void SPRequestInvincibility(uint ship, bool enable, InvincibilityReason reason, uint client);

    public abstract void SaveGame(in CHARACTER_ID id, string? description, uint client);

    public abstract void MissionSaveB(uint client, uint slot);

    public abstract void RequestEvent(int type, uint ship, uint target, uint param, bool noTimeout);

    public abstract void RequestCancel(int type, uint ship, uint target, uint param);

    public abstract void MineAsteroid(uint system_id, in Vector pos, uint crate_id, uint loot_id, uint count);

    public abstract void CommComplete(uint sender, uint receiver, uint line, CommResult result);

    public abstract void RequestCreateShip(uint client);

    public abstract void SPScanCargo(uint scanner, uint target);

    public abstract void SetManeuver(uint client, in XSetManeuver info);

    public abstract void AbortMission(uint client);

    public abstract void RTCDone(uint scene);

    public abstract void SetWeaponGroup(uint client, string groups);

    public abstract void SetVisitedState(uint client, global::System.Collections.Generic.List<VisitEntry> visits);

    public abstract void RequestBestPath(uint client, BestPath request);

    public abstract void RequestPlayerStats(uint client);

    public abstract void PopUpDialog(uint client, uint button);

    public abstract void RequestGroupPositions(uint client);

    public abstract void SetMissionLog(uint client, MissionLogData log);

    public abstract void SetInterfaceState(uint client, int state);

    public abstract void RequestRankLevel(uint client);

    public abstract void InitiateTrade(uint client, uint target);

    public abstract void TerminateTrade(uint client, TradeResult result);

    public abstract void AcceptTrade(uint client, bool accept);

    public abstract void SetTradeMoney(uint client, uint money);

    public abstract void AddTradeEquip(uint client, EquipDesc item);

    public abstract void DelTradeEquip(uint client, EquipDesc item);

    public abstract void RequestTrade(uint client, uint target);

    public abstract void StopTradeRequest(uint client);

    public abstract void ReqDifficultyScale(float scale, uint client);

    public abstract uint GetServerID();

    public abstract string? GetServerSig();

    public abstract void Dock(uint @base, uint client);
}

public partial interface IChatServer
{
    void SubmitChat(CHAT_ID from, uint size, byte[]? rdl, CHAT_ID to, int system);
}

public partial class IServerImpl : IServer, IChatServer
{
    public IServerImpl()
    {
    }
}
