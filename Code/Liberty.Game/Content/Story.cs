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
    public uint Client;
    public int State;
    public float NextWorth;
    public bool ShipBought;
    public string Mission { get; set => field = NameLimits.Cut(value, NameLimits.ShortName); } = "";

    public Story(uint id, Controllers.CreateParameters? parameters)
    {
        this.Id = id;
        Client = ((MissionCreateParameters)parameters!).Client;
        SetState(0, false);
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
            case 5:
                StartMission(7, "Mission_02");
                break;
            case 9:
                StartMission(10, "Mission_03");
                break;
            case 12:
                StartMission(13, "Mission_04");
                break;
            case 15:
                StartMission(16, "Mission_05");
                break;
            case 18:
                StartMission(19, "Mission_06");
                break;
            case 21:
                StartMission(22, "Mission_07");
                break;
            case 24:
                StartMission(25, "Mission_08");
                break;
            case 27:
                StartMission(28, "Mission_09");
                break;
            case 30:
                StartMission(31, "Mission_10");
                break;
            case 33:
                StartMission(34, "Mission_11");
                break;
            case 36:
                StartMission(37, "Mission_12");
                break;
            case 39:
                StartMission(40, "Mission_13");
                break;
        }
    }

    public override void HandleMessage(int message, object? data)
    {
        switch (message)
        {
            case (int)ControllerMessage.PlayerChanged:
                if (NextWorth != NoWorth && State != StoryStates.End && Client == (uint)data!)
                {
                    CheckNextMission();
                }
                break;

            case (int)ControllerMessage.WriteSave:
            {
                ContentSaveData saveData = (ContentSaveData)data!;
                if (saveData.Client == Client)
                {
                    Save(saveData.File);
                }
                break;
            }

            case (int)ControllerMessage.CharacterLoaded:
            {
                ContentLoadData loadData = (ContentLoadData)data!;
                if (loadData.Client == Client)
                {
                    Load(loadData.Ini!);
                }
                break;
            }

            case (int)ControllerMessage.ShipChanged:
                if (ContentPlayer.Find(Client) != null && State >= 15 && State < 23 && Client == (uint)data!
                    && !ShipBought)
                {
                    SetShipBought();
                }
                break;

            case ContentMessage.MissionStarted:
            {
                ControllerArguments arguments = (ControllerArguments)data!;
                if (NextWorth != NoWorth && State != StoryStates.End && arguments.Client == Client && NicknameId.IsNull(arguments.Id))
                {
                    CheckNextMission();
                }
                break;
            }
        }
    }

    public virtual void MissionEvent(int @event, int state, uint mission)
    {
        switch (@event)
        {
            case MissionOwnerEvent.State:
                SetState(state, true);
                if (state == 23)
                {
                    SetShipBought();
                }
                break;

            case MissionOwnerEvent.End:
                switch (state)
                {
                    case 2:
                    {
                        Controllers.Destroy(mission);
                        SetState(3, true);
                        SetState(4, true);
                        this.Mission = "Mission_01b";

                        MissionCreateParameters parameters = new();
                        parameters.Owner = this;
                        parameters.Client = Client;
                        ContentModule.Current._mission = CreateMission(this.Mission, parameters, Controllers.Priority.PriorityAboveNormal);
                        ContentMessage.Send(ContentModule.Current._mission, ContentMessage.MissionStart, null);
                        break;
                    }
                    case 4:
                        EndMission(mission, 5);
                        break;
                    case 8:
                        EndMission(mission, 9);
                        break;
                    case 11:
                        EndMission(mission, 12);
                        break;
                    case 14:
                        EndMission(mission, 15);
                        break;
                    case 17:
                        EndMission(mission, 18);
                        break;
                    case 20:
                        EndMission(mission, 21);
                        StartMission(22, "Mission_07");
                        break;
                    case 23:
                        EndMission(mission, 24);
                        break;
                    case 26:
                        EndMission(mission, 27);
                        break;
                    case 29:
                        EndMission(mission, 30);
                        StartMission(31, "Mission_10");
                        break;
                    case 32:
                        EndMission(mission, 33);
                        StartMission(34, "Mission_11");
                        break;
                    case 35:
                        EndMission(mission, 36);
                        StartMission(37, "Mission_12");
                        break;
                    case 38:
                        EndMission(mission, 39);
                        StartMission(40, "Mission_13");
                        break;
                    case 41:
                        EndMission(mission, StoryStates.End);
                        break;
                }
                break;
        }
    }

    public void Save(TextWriter? file)
    {
        file!.WriteLine(Invariant($"[{Story.KeyStoryInfo}]"));
        file!.WriteLine(Invariant($"{Story.KeyShipBought} = {(ShipBought ? "true" : "false")}"));

        if (State != 0 || !string.Equals(Mission, NoMission, StringComparison.OrdinalIgnoreCase))
        {
            file!.WriteLine(Invariant($"{Story.KeyMission} = {Mission}"));
            file!.WriteLine(Invariant($"{Story.KeyMissionNumber} = {State}"));
            file!.WriteLine(Invariant($"{Story.KeyDeltaWorth} = {NextWorth:F6}"));
        }
    }

    public void Load(IniFileReader ini)
    {
        IniFileReader.State position = new();
        ini.GetState(position);
        ini.Reset();

        SetState(0, false);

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
                    SetState(ini.GetValueInt(0), false);

                    if (!NicknameId.IsNull(ContentModule.Current._mission))
                    {
                        ContentLoadData message = new();
                        message.Client = Client;
                        message.Ini = ini;
                        Controllers.SendMessage(ContentModule.Current._mission, (int)ControllerMessage.CharacterLoaded, message);
                        ContentMessage.Send(ContentModule.Current._mission, ContentMessage.MissionStart, null);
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

    public void StartMission(int state, string? name)
    {
        Mission = name;
        NextWorth = NoWorth;
        Player.SetMoneyNeededToNextRank(Client, 0);
        SetState(state, true);

        MissionCreateParameters parameters = new();
        parameters.Owner = this;
        parameters.Client = Client;
        ContentModule.Current._mission = CreateMission(Mission, parameters, Controllers.Priority.PriorityAboveNormal);
        ContentMessage.Send(ContentModule.Current._mission, ContentMessage.MissionStart, null);
    }

    public void EndMission(uint mission, int state)
    {
        this.Mission = NoMission;
        Controllers.Destroy(mission);
        SetState(state, true);

        ContentPlayer? player = ContentPlayer.Find(Client);
        if (player == null)
        {
            return;
        }

        if (state != StoryStates.End)
        {
            NextWorth = player.GetWorth() + GetWorthDelta(state);
            Player.SetMoneyNeededToNextRank(Client, FloatToInt(NextWorth));
        }
        else
        {
            player.UpdateRank();
        }
    }

    public void SetState(int state, bool advance)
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
        uint group = unchecked((uint)-1);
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

    private static float GetWorthDelta(int state)
    {
        switch (state)
        {
            case 5:
                return 3500.0f;
            case 9:
                return 5200.0f;
            case 12:
                return 7000.0f;
            case 15:
                return 10000.0f;
            case 18:
                return 16000.0f;
            case 24:
                return 36000.0f;
            case 27:
                return 30000.0f;
            default:
                return 0.0f;
        }
    }

    private static uint CreateMission(string? name, MissionCreateParameters parameters, Controllers.Priority priority)
    {
        return Controllers.Create("Content.dll", name, parameters, priority);
    }
}
