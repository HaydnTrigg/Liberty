using System;
using System.IO;
using Liberty.Game.Content.Players;
using Liberty.Game.Server.Players;
using static System.FormattableString;

namespace Liberty.Game.Content;

public class Story : ContentObject, IMissionOwner
{
    public const string Name = "Story";

    public uint Id;
    public ClientId Client;
    public StoryState State;
    public float NextWorth;
    public bool ShipBought;
    public string Mission { get; set => field = NameLimits.Cut(value, NameLimits.ShortName); } = "";

    public Story(uint id, Controllers.CreateParameters parameters)
    {
        this.Id = id;
        Client = ((MissionCreateParameters)parameters).Client;
        SetState(StoryState.Base0Rank, false);
        NextWorth = NoWorth;
        ShipBought = false;
        Mission = NoMission;
        Player.SetMoneyNeededToNextRank(Client, 0);
        Controllers.SetHeartbeatInterval(this.Id, 5.0f);
    }

    public void CheckNextMission()
    {
        ContentPlayer? player = ContentPlayer.Find(Client);
        if (player == null || player.GetWorth() < NextWorth || !NicknameId.IsNull(player.GetMission()))
        {
            return;
        }

        switch (State)
        {
            case StoryState.Freetime0102:
                StartMission(StoryState.Mission02Loaded, "Mission_02");
                break;
            case StoryState.Freetime0203:
                StartMission(StoryState.Mission03Loaded, "Mission_03");
                break;
            case StoryState.Freetime0304:
                StartMission(StoryState.Mission04Loaded, "Mission_04");
                break;
            case StoryState.Freetime0405:
                StartMission(StoryState.Mission05Loaded, "Mission_05");
                break;
            case StoryState.Freetime0506:
                StartMission(StoryState.Mission06Loaded, "Mission_06");
                break;
            case StoryState.Freetime0607:
                StartMission(StoryState.Mission07Loaded, "Mission_07");
                break;
            case StoryState.Freetime0708:
                StartMission(StoryState.Mission08Loaded, "Mission_08");
                break;
            case StoryState.Freetime0809:
                StartMission(StoryState.Mission09Loaded, "Mission_09");
                break;
            case StoryState.Freetime0910:
                StartMission(StoryState.Mission10Loaded, "Mission_10");
                break;
            case StoryState.Freetime1011:
                StartMission(StoryState.Mission11Loaded, "Mission_11");
                break;
            case StoryState.Freetime1112:
                StartMission(StoryState.Mission12Loaded, "Mission_12");
                break;
            case StoryState.Freetime1213:
                StartMission(StoryState.Mission13Loaded, "Mission_13");
                break;
        }
    }

    public override void HandleMessage(ControllerMessage message)
    {
        switch (message)
        {
            case PlayerChangedMessage changed:
                if (NextWorth != NoWorth && State != StoryState.End && Client == changed.Client)
                {
                    CheckNextMission();
                }
                break;

            case WriteSaveMessage saveData:
            {
                if (saveData.Client == Client)
                {
                    Save(saveData.File);
                }
                break;
            }

            case CharacterLoadedMessage loadData:
            {
                if (loadData.Client == Client)
                {
                    Load(loadData.Ini);
                }
                break;
            }

            case ShipChangedMessage ship:
                if (ContentPlayer.Find(Client) != null && State >= StoryState.Freetime0405 && State < StoryState.Mission07Accepted && Client == ship.Client
                    && !ShipBought)
                {
                    SetShipBought();
                }
                break;

            case MissionStartedMessage arguments:
            {
                if (NextWorth != NoWorth && State != StoryState.End && arguments.Client == Client && NicknameId.IsNull(arguments.Mission))
                {
                    CheckNextMission();
                }
                break;
            }
        }
    }

    public virtual void MissionEvent(MissionOwnerEvent @event, StoryState state, uint mission)
    {
        switch (@event)
        {
            case MissionOwnerEvent.State:
                SetState(state, true);
                if (state == StoryState.Mission07Accepted)
                {
                    SetShipBought();
                }
                break;

            case MissionOwnerEvent.End:
                switch (state)
                {
                    case StoryState.Mission01aAccepted:
                    {
                        Controllers.Destroy(mission);
                        SetState(StoryState.Mission01bLoaded, true);
                        SetState(StoryState.Mission01bAccepted, true);
                        this.Mission = "Mission_01b";

                        MissionCreateParameters parameters = new();
                        parameters.Owner = this;
                        parameters.Client = Client;
                        ContentModule.Current._mission = CreateMission(this.Mission, parameters, Controllers.Priority.PriorityAboveNormal);
                        Controllers.SendMessage(ContentModule.Current._mission, new MissionStartMessage());
                        break;
                    }
                    case StoryState.Mission01bAccepted:
                        EndMission(mission, StoryState.Freetime0102);
                        break;
                    case StoryState.Mission02Accepted:
                        EndMission(mission, StoryState.Freetime0203);
                        break;
                    case StoryState.Mission03Accepted:
                        EndMission(mission, StoryState.Freetime0304);
                        break;
                    case StoryState.Mission04Accepted:
                        EndMission(mission, StoryState.Freetime0405);
                        break;
                    case StoryState.Mission05Accepted:
                        EndMission(mission, StoryState.Freetime0506);
                        break;
                    case StoryState.Mission06Accepted:
                        EndMission(mission, StoryState.Freetime0607);
                        StartMission(StoryState.Mission07Loaded, "Mission_07");
                        break;
                    case StoryState.Mission07Accepted:
                        EndMission(mission, StoryState.Freetime0708);
                        break;
                    case StoryState.Mission08Accepted:
                        EndMission(mission, StoryState.Freetime0809);
                        break;
                    case StoryState.Mission09Accepted:
                        EndMission(mission, StoryState.Freetime0910);
                        StartMission(StoryState.Mission10Loaded, "Mission_10");
                        break;
                    case StoryState.Mission10Accepted:
                        EndMission(mission, StoryState.Freetime1011);
                        StartMission(StoryState.Mission11Loaded, "Mission_11");
                        break;
                    case StoryState.Mission11Accepted:
                        EndMission(mission, StoryState.Freetime1112);
                        StartMission(StoryState.Mission12Loaded, "Mission_12");
                        break;
                    case StoryState.Mission12Accepted:
                        EndMission(mission, StoryState.Freetime1213);
                        StartMission(StoryState.Mission13Loaded, "Mission_13");
                        break;
                    case StoryState.Mission13Accepted:
                        EndMission(mission, StoryState.End);
                        break;
                }
                break;
        }
    }

    public void Save(TextWriter file)
    {
        file.WriteLine(Invariant($"[{Story.KeyStoryInfo}]"));
        file.WriteLine(Invariant($"{Story.KeyShipBought} = {(ShipBought ? "true" : "false")}"));

        if (State != StoryState.Base0Rank || !string.Equals(Mission, NoMission, StringComparison.OrdinalIgnoreCase))
        {
            file.WriteLine(Invariant($"{Story.KeyMission} = {Mission}"));
            file.WriteLine(Invariant($"{Story.KeyMissionNumber} = {(int)State}"));
            file.WriteLine(Invariant($"{Story.KeyDeltaWorth} = {NextWorth:F6}"));
        }
    }

    public void Load(IniFileReader ini)
    {
        IniFileReader.State position = new();
        ini.GetState(position);
        ini.Reset();

        SetState(StoryState.Base0Rank, false);

        while (ini.ReadHeader())
        {
            if (!ini.IsHeader(KeyStoryInfo))
            {
                continue;
            }

            while (ini.ReadValue())
            {
                if (ini.IsValue(KeyMission))
                {
                    Mission = ini.GetValueString(0);
                    if (!string.Equals(Mission, NoMission, StringComparison.OrdinalIgnoreCase))
                    {
                        GenericMissionCreateParameters parameters = new();
                        if (string.Equals(Mission, GenericMission.Name, StringComparison.OrdinalIgnoreCase))
                        {
                            parameters.File = ini.GetValueString(1);
                        }
                        parameters.Owner = this;
                        parameters.Client = Client;
                        ContentModule.Current._mission = CreateMission(Mission, parameters, Controllers.Priority.PriorityNormal);
                    }
                }
                else if (ini.IsValue(KeyMissionNumber))
                {
                    SetState((StoryState)ini.GetValueInt(0), false);

                    if (!NicknameId.IsNull(ContentModule.Current._mission))
                    {
                        CharacterLoadedMessage message = new() { Client = Client, Ini = ini };
                        Controllers.SendMessage(ContentModule.Current._mission, message);
                        Controllers.SendMessage(ContentModule.Current._mission, new MissionStartMessage());
                    }
                }
                else if (ini.IsValue(KeyDeltaWorth))
                {
                    NextWorth = ini.GetValueFloat(0);
                    Player.SetMoneyNeededToNextRank(Client, FloatToInt(NextWorth));
                }
                else if (ini.IsValue(KeyShipBought))
                {
                    ShipBought = ini.GetValueBool(0);
                }
            }
        }

        ini.SetState(position);
    }

    public void StartMission(StoryState state, string name)
    {
        Mission = name;
        NextWorth = NoWorth;
        Player.SetMoneyNeededToNextRank(Client, 0);
        SetState(state, true);

        MissionCreateParameters parameters = new();
        parameters.Owner = this;
        parameters.Client = Client;
        ContentModule.Current._mission = CreateMission(Mission, parameters, Controllers.Priority.PriorityAboveNormal);
        Controllers.SendMessage(ContentModule.Current._mission, new MissionStartMessage());
    }

    public void EndMission(uint mission, StoryState state)
    {
        this.Mission = NoMission;
        Controllers.Destroy(mission);
        SetState(state, true);

        ContentPlayer? player = ContentPlayer.Find(Client);
        if (player == null)
        {
            return;
        }

        if (state != StoryState.End)
        {
            NextWorth = player.GetWorth() + GetWorthDelta(state);
            Player.SetMoneyNeededToNextRank(Client, FloatToInt(NextWorth));
        }
        else
        {
            player.UpdateRank();
        }
    }

    public void SetState(StoryState state, bool advance)
    {
        this.State = state;

        ContentPlayer? player = ContentPlayer.Find(Client);
        if (player != null)
        {
            player.SetMissionState(state, advance);
        }
    }

    public void SetShipBought()
    {
        ShipBought = true;

        int reputation = -1;
        Player.GetReputation(Client, ref reputation);
        ReputationGroupId group = ReputationGroupId.None;
        Reputations.GetReputationGroup(ref group, "gd_bh_grp");
        Reputations.SetReputation(reputation, group, BountyHunterPenalty);
    }

    private const string KeyStoryInfo = "StoryInfo";
    private const string KeyShipBought = "ship_bought";
    private const string KeyMission = "Mission";
    private const string KeyMissionNumber = "MissionNum";
    private const string KeyDeltaWorth = "delta_worth";
    private const string NoMission = "No_Mission";
    private const float NoWorth = -1.0f;
    private const float BountyHunterPenalty = -0.2f;

    private static float GetWorthDelta(StoryState state)
    {
        switch (state)
        {
            case StoryState.Freetime0102:
                return 3500.0f;
            case StoryState.Freetime0203:
                return 5200.0f;
            case StoryState.Freetime0304:
                return 7000.0f;
            case StoryState.Freetime0405:
                return 10000.0f;
            case StoryState.Freetime0506:
                return 16000.0f;
            case StoryState.Freetime0708:
                return 36000.0f;
            case StoryState.Freetime0809:
                return 30000.0f;
            default:
                return 0.0f;
        }
    }

    private static uint CreateMission(string name, MissionCreateParameters parameters, Controllers.Priority priority)
    {
        return Controllers.Create("Content.dll", name, parameters, priority);
    }
}
