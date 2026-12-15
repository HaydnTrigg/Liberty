using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Liberty.Game.Content.Bases;
using Liberty.Game.Content.Comms;
using Liberty.Game.Content.Directives;
using Liberty.Game.Content.Missions;
using Liberty.Game.Content.Personalities;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.Space;
using Liberty.Game.Server.Bases;
using Liberty.Game.Server.Players;
using Liberty.Game.Server.Space;
using static System.FormattableString;

namespace Liberty.Game.Content.MissionScripts;

public class MissionBase : Mission
{
    public void ActivateStartTriggers()
    {
        foreach (uint trigger in StartTriggers.Keys)
        {
            ActivateTrigger(trigger);
        }
    }

    public void ActivatePendingTrigger(uint id)
    {
        PendingTriggers.Remove(id);
        ActivateTrigger(id);
    }

    public void ResetTriggers()
    {
        ActiveTriggers.Clear();
        foreach (MissionTrigger trigger in Triggers.Values)
        {
            trigger.DeleteParts();
        }
        Triggers.Clear();
    }

    public SortedDictionary<uint, MissionTrigger> Triggers = new();

    public LinkedList<KeyValuePair<uint, MissionTrigger>> ActiveTriggers = new();

    public SortedDictionary<uint, uint> PendingTriggers = new();

    public SortedDictionary<uint, uint> StartTriggers = new();

    public List<MissionTimer> Timers = new();

    public MissionNagList Nags = new();

    public MissionNavPath NavPath;

    public IMissionOwner? Story;

    protected IMissionOwner RequiredStory => Story ?? throw new InvalidOperationException("The mission has no story.");

    public MissionState State;

    public MissionState NewState;

    public StoryState StoryState;

    public StringId SaveTextId;

    public MissionReputationChangeRequest ReputationRequest = new();

    public IdString SaveTrigger = new();

    public StringId ResultText;

    public bool StateLoaded;

    public List<MissionRtc> Rtcs = new();

    public List<string> FriendlyFireExcused = new();

    public RoomId RoomId;

    public float ScriptTime;

    public List<MissionAmbientScene> AmbientScenes = new();

    public VectorSet<Costume> PlayerCostumes = new();

    public void StartRtc(MissionRtc rtc)
    {
        SceneInfo scene = new SceneInfo();
        BaseInfo? @base;

        if (ContentPlayer.Find(OwnerClient) != null && (@base = RequiredOwnerPlayer.GetBase()) != null && scene.Load(rtc.File) &&
            @base.Base == scene.Base)
        {
            if (scene.Text != StringId.None && NicknameId.IsNull(RequiredOwnerPlayer.GetMission()))
            {
                scene.Text = scene.MissionText;
            }
            scene.Rtc = GameSupport.NextSerialNumber();
            rtc.Scene = @base.StartScene(scene, OwnerClient, Id);
            rtc.Info = scene;
        }
    }

    public void EndRtcs()
    {
        BaseInfo? @base = null;

        if (ContentPlayer.Find(OwnerClient) != null)
        {
            @base = RequiredOwnerPlayer.GetBase();
        }

        foreach (MissionRtc rtc in Rtcs)
        {
            if (rtc.Info != null)
            {
                if (@base != null && rtc.Scene != -1)
                {
                    @base.EndScene(rtc.Scene, null);
                    rtc.Scene = -1;
                }
                rtc.Info = null;
            }
        }

        Rtcs.Clear();
    }

    public void BaseEnter(BaseEnterMessage arguments)
    {
        foreach (MissionRtc rtc in Rtcs)
        {
            if (rtc.Scene == -1)
            {
                StartRtc(rtc);
            }
        }

        foreach (MissionAmbientScene script in AmbientScenes)
        {
            if (script.Base == arguments.Base)
            {
                AmbientScriptDescription description = new();

                description.Room = script.Room;
                description.Name = script.Script;
                description.Client = OwnerClient;
                script.AmbientScript = Gameflow.AmbientScriptCreate(description);
            }
        }

        if (!StateLoaded && NavPath.Active)
        {
            NavPath.PlanPath();
            NavPath.SendPathObjectives(false, false);
        }
        else if (StateLoaded)
        {
            UpdateObjectives();
            StateLoaded = false;
        }

        FireEvent(arguments);
    }

    public void BaseExit(BaseExitMessage arguments)
    {
        BaseInfo? @base = BaseInfo.Find(arguments.Base);

        if (@base != null)
        {
            for (int rtcIndex = 0; rtcIndex < Rtcs.Count;)
            {
                if (Rtcs[rtcIndex].Info != null)
                {
                    @base.EndScene(Rtcs[rtcIndex].Scene, null);
                    Rtcs[rtcIndex].Scene = -1;
                    Rtcs[rtcIndex].Info = null;
                }

                if (Rtcs[rtcIndex].Played)
                {
                    Rtcs.RemoveAt(rtcIndex);
                }
                else
                {
                    ++rtcIndex;
                }
            }
        }

        foreach (MissionAmbientScene script in AmbientScenes)
        {
            script.EndAmbientScript();
        }

        FireEvent(arguments);
    }

    public void SelectObject(GameflowObjectSelectedMessage arguments)
    {
        foreach (MissionRtc rtc in Rtcs)
        {
            if (!rtc.Played && !rtc.Repeatable && ContentPlayer.Find(OwnerClient) != null && rtc.Info != null && rtc.Info.Actors.Count != 0)
            {
                BaseInfo? @base = RequiredOwnerPlayer.GetBase();

                if (@base != null)
                {
                    RoomInfo? room = @base.FindRoom(RoomId);
                    Character? character = default;

                    if (room != null && room.FindCharacter(rtc.Info.Actors[0].Fixture, OwnerClient, ref character) &&
                        character.Handle == arguments.Object)
                    {
                        character.SetBehavior(Character.NoBehavior);
                        rtc.Played = true;
                    }
                }
            }
        }

        FireEvent(arguments);
    }

    public void EndRtc(string file)
    {
        foreach (MissionRtc rtc in Rtcs)
        {
            if (rtc.File == file && ContentPlayer.Find(OwnerClient) != null)
            {
                BaseInfo? @base = RequiredOwnerPlayer.GetBase();

                if (@base != null)
                {
                    RoomInfo? room = @base.FindRoom(RoomId);
                    Character? character = default;

                    if (room != null && rtc.Info != null && rtc.Info.Actors.Count != 0 && ContentPlayer.Find(OwnerClient) != null &&
                        room.FindCharacter(rtc.Info.Actors[0].Fixture, OwnerClient, ref character))
                    {
                        character.SetBehavior(Character.NoBehavior);
                    }
                }
                rtc.Played = true;
            }
        }
    }

    public void LocationExit(LocationExitMessage arguments)
    {
        if (ContentPlayer.Find(OwnerClient) == null)
        {
            return;
        }

        BaseInfo? @base = RequiredOwnerPlayer.GetBase();

        if (@base != null)
        {
            List<SceneActor> keep = new();

            foreach (MissionRtc rtc in Rtcs)
            {
                if (!rtc.Played && rtc.Info != null && rtc.Info.Location == arguments.Location)
                {
                    keep.AddRange(rtc.Info.Actors);
                }
            }

            for (int rtcIndex = 0; rtcIndex < Rtcs.Count;)
            {
                if (Rtcs[rtcIndex].Played == true && Rtcs[rtcIndex].Info != null)
                {
                    @base.EndScene(Rtcs[rtcIndex].Scene, keep);
                    Rtcs[rtcIndex].Scene = -1;
                    Rtcs[rtcIndex].Info = null;
                    Rtcs.RemoveAt(rtcIndex);
                }
                else
                {
                    ++rtcIndex;
                }
            }
        }

        FireEvent(arguments);
    }

    public void OnPlayerLaunched(PlayerLaunchedMessage launched)
    {
        if (launched.Client != OwnerClient)
        {
            return;
        }

        foreach (Costume costume in PlayerCostumes)
        {
            Player.LoadHint(OwnerClient, costume);
        }

        FireEvent(launched);
        if (!NavPath.Active)
        {
            UpdateObjectives();
        }
        else
        {
            NavPath.PlanPath();
            HideObjectives();
            NavPath.SendPathObjectives(false, false);
        }
        StateLoaded = false;
    }

    public void OnMissionStarted(MissionStartedMessage started)
    {
        uint mission = started.Mission;

        if (ContentPlayer.Find(OwnerClient) != null && RequiredOwnerPlayer.Ship != null && mission != Id)
        {
            MissionRtc replay = new();

            for (int rtcIndex = 0; rtcIndex < Rtcs.Count; ++rtcIndex)
            {
                MissionRtc rtc = Rtcs[rtcIndex];
                BaseInfo? @base;

                if (rtc.Info != null && rtc.Info.Text != StringId.None && !rtc.Played && (@base = RequiredOwnerPlayer.GetBase()) != null)
                {
                    replay.File = rtc.File;
                    replay.Repeatable = rtc.Repeatable;
                    @base.EndScene(rtc.Scene, null);
                    rtc.Scene = -1;
                    rtc.Info = null;
                    Rtcs.RemoveAt(rtcIndex);
                    break;
                }
            }

            if (!string.IsNullOrEmpty(replay.File))
            {
                StartRtc(replay);
                Rtcs.Add(replay);
            }
        }

        if (mission == 0)
        {
            MissionPlayer? player = FindPlayer(OwnerClient);

            if (player != null && player.Objectives.Count > 0)
            {
                MissionObjective objective = player.Objectives[0];
                ObjectiveState state = objective.Objective.State;

                objective.Objective.State = state with { Queued = true, Logged = true };
                player.SetResending(true);
                player.SendObjectives();
                player.SetResending(false);
                objective.Objective.State = state;
            }
        }
    }

    public override void ReadIni(IniFileReader ini)
    {
        base.ReadIni(ini);
        ini.Reset();

        while (ini.ReadHeader())
        {
            if (ini.IsHeader("Trigger"))
            {
                IdString nickname = new();

                while (ini.ReadValue())
                {
                    if (ini.IsValue("nickname"))
                    {
                        nickname.Id = NicknameId.Create(ini.GetValueString());
                        if (!Triggers.ContainsKey(nickname.Id))
                        {
                            MissionTrigger trigger = new(this, nickname);

                            trigger.Read(ini);
                            Triggers.Add(nickname.Id, trigger);
                            if (trigger.State == MissionTriggerState.Active)
                            {
                                StartTriggers.TryAdd(nickname.Id, nickname.Id);
                            }
                        }
                    }
                    else if (ini.IsValue("State"))
                    {
                        ParseState(ini.GetValueString(0));
                    }
                }
            }
            else if (ini.IsHeader("NPC"))
            {
                SpaceNpc npc = new();
                IdString nickname = new();

                SpaceNpc.Read(ref nickname, npc, ini);
                Npcs.TryAdd(nickname.Id, npc);
            }
            else if (ini.IsHeader("Dialog") && ini.ReadValue())
            {
                do
                {
                    if (ini.IsValue("line") && string.Equals(ini.GetValueString(1), PlayerShip.ScriptNickname, StringComparison.OrdinalIgnoreCase))
                    {
                        string speaker = NameLimits.Cut(ini.GetValueString(0), NameLimits.Nickname);
                        if (FindCostume(speaker) is Costume costume)
                        {
                            PlayerCostumes.AddUnique(costume);
                        }
                    }
                }
                while (ini.ReadValue());
            }
        }
    }

    public new void Save(TextWriter file)
    {
        file.WriteLine(Invariant($"mission_accepted = {(RequiredOwnerPlayer.GetMission() == Id ? 1 : 0)}"));
        file.WriteLine(ContentModule.Current._attackClamp ? "att_clamp = true" : "att_clamp = false");
        file.WriteLine(SpacePop.GetTradelaneAttacks() ? "tradelane_attacks = true" : "tradelane_attacks = false");
        file.WriteLine(ContentModule.Current._scanClamp ? "scan_clamp = true" : "scan_clamp = false");
        file.WriteLine(GcsSettings.IsDisabled() ? "gcs_clamp = true" : "gcs_clamp = false");
        file.WriteLine(SpacePop.GetHostileClamp() ? "hostile_clamp = true" : "hostile_clamp = false ");
        file.WriteLine(SpacePop.GetRandomPopulation() ? "random_pop = true" : "random_pop = false");
        file.WriteLine(Invariant($"msn_offer = {(int)MissionOffer.StringId}"));
        file.WriteLine(Invariant($"msn_title = {(int)MissionTitle.StringId}"));

        if (NavPath.Active)
        {
            NavPath.Save(file);
        }

        if (!AtSavePoint)
        {
            foreach (MissionRtc rtc in Rtcs)
            {
                if (!rtc.Played)
                {
                    file.WriteLine(Invariant($"rtc = {rtc.File}, {(rtc.Repeatable ? "true" : "false")}"));
                }
            }

            foreach (MissionAmbientScene script in AmbientScenes)
            {
                file.WriteLine(Invariant($"ambi_scene = {script.Script}, {script.Room}, {script.Base}"));
            }

            foreach (string name in FriendlyFireExcused)
            {
                file.WriteLine(Invariant($"friendly_fire_excused = {name}"));
            }

            foreach (KeyValuePair<uint, MissionTrigger> trigger in ActiveTriggers)
            {
                file.WriteLine();
                file.WriteLine("[TriggerSave]");
                file.WriteLine(Invariant($"trigger = {trigger.Key}"));
                trigger.Value.Save(file);
            }
        }
        else
        {
            file.WriteLine();
            file.WriteLine("[TriggerSave]");
            file.WriteLine(Invariant($"trigger = {SaveTrigger.Id}"));
        }
    }

    public new void Load(IniFileReader ini)
    {
        bool triggersRead = false;
        bool rtcsRead = false;
        bool objectivesRead = false;
        bool stateRead = false;

        while (ini.ReadHeader())
        {
            if (ini.IsHeader("MissionState"))
            {
                StateLoaded = true;
                stateRead = true;
                while (ini.ReadValue())
                {
                    if (ini.IsValue("rtc"))
                    {
                        if (!rtcsRead)
                        {
                            EndRtcs();
                        }

                        MissionRtc rtc = new();

                        rtc.File = NameLimits.Cut(ini.GetValueString(0), NameLimits.FileName);
                        rtc.Repeatable = ini.GetValueBool(1);
                        Rtcs.Add(rtc);
                        rtcsRead = true;
                    }
                    else if (ini.IsValue("ambi_scene"))
                    {
                        MissionAmbientScene script = new();

                        script.Script = NameLimits.Cut(ini.GetValueString(0), NameLimits.FileName);
                        script.Room = new RoomId((uint)ini.GetValueInt(1));
                        script.Base = new BaseId((uint)ini.GetValueInt(2));
                        AmbientScenes.Add(script);
                    }
                    else if (ini.IsValue("friendly_fire_excused"))
                    {
                        FriendlyFireExcused.Add(NameLimits.Cut(ini.GetValueString(0), NameLimits.Nickname));
                    }
                    else if (ini.IsValue("mission_accepted"))
                    {
                        if (ini.GetValueBool(0) == true && ContentPlayer.Find(OwnerClient) != null)
                        {
                            IdString npc = new();

                            RequiredOwnerPlayer.StartMission(Id, BaseId.None, in npc, false, StringId.None);
                            if (Story != null)
                            {
                                Story.MissionEvent(MissionOwnerEvent.State, StoryState, Id);
                            }
                        }
                    }
                    else if (ini.IsValue("att_clamp"))
                    {
                        ContentModule.Current._attackClamp = ini.GetValueBool(0);
                    }
                    else if (ini.IsValue("tradelane_attacks"))
                    {
                        SpacePop.SetTradelaneAttacks(ini.GetValueBool(0));
                    }
                    else if (ini.IsValue("scan_clamp"))
                    {
                        ContentModule.Current._scanClamp = ini.GetValueBool(0);
                    }
                    else if (ini.IsValue("gcs_clamp"))
                    {
                        GcsSettings.SetDisabled(ini.GetValueBool(0));
                    }
                    else if (ini.IsValue("random_pop"))
                    {
                        SpacePop.SetRandomPopulation(ini.GetValueBool(0));
                    }
                    else if (ini.IsValue("hostile_clamp"))
                    {
                        SpacePop.SetHostileClamp(ini.GetValueBool(0));
                    }
                    else if (ini.IsValue("msn_offer"))
                    {
                        if (ini.GetValueInt(0) != 0)
                        {
                            SetMadLib(MissionOffer, ini);
                        }
                    }
                    else if (ini.IsValue("msn_title"))
                    {
                        if (ini.GetValueInt(0) != 0)
                        {
                            SetMadLib(MissionTitle, ini);
                        }
                    }
                    else if (ini.IsValue("nnpath"))
                    {
                        HideObjectives();
                        NavPath.LoadPath(ini);
                    }
                }
            }
            else if (ini.IsHeader("TriggerSave"))
            {
                while (ini.ReadValue())
                {
                    if (!ini.IsValue("trigger"))
                    {
                        continue;
                    }

                    if (!triggersRead)
                    {
                        ActiveTriggers.Clear();
                        StartTriggers.Clear();
                        PendingTriggers.Clear();
                    }

                    uint triggerId = (uint)ini.GetValueInt(0);

                    StartTriggers.TryAdd(triggerId, triggerId);

                    if (Triggers.TryGetValue(triggerId, out MissionTrigger? trigger))
                    {
                        trigger.RequiredCondition.Load(ini);
                    }
                    triggersRead = true;
                }
            }
            else if (ini.IsHeader("NNObjective") && stateRead)
            {
                if (!objectivesRead)
                {
                    ClearObjectives();
                    objectivesRead = true;
                }
                MissionObjective.Read(ini, this, RequiredFirstPlayer.Objectives);
            }
            else if (ini.IsHeader("BStoryMissionDone"))
            {
                return;
            }
        }
    }

    internal static void SetMadLib(FormattedText text, IniFileReader ini)
    {
        text.Destroy();
        text.Zero();
        text.BeginMadLib((StringId)ini.GetValueInt(0));
    }

    public float GetReputationValue(string name)
    {
        if (string.Equals(name, "REP_HOSTILE_MAXIMUM", StringComparison.OrdinalIgnoreCase))
        {
            return ReputationScale.HostileMaximum;
        }
        if (string.Equals(name, "REP_HOSTILE_THRESHOLD", StringComparison.OrdinalIgnoreCase))
        {
            return ReputationScale.Hostile;
        }
        if (string.Equals(name, "REP_NEUTRAL_HOSTILE", StringComparison.OrdinalIgnoreCase))
        {
            return ReputationScale.NeutralMinimum;
        }
        if (string.Equals(name, "REP_NEUTRAL", StringComparison.OrdinalIgnoreCase))
        {
            return ReputationScale.Neutral;
        }
        if (string.Equals(name, "REP_NEUTRAL_FRIENDLY", StringComparison.OrdinalIgnoreCase))
        {
            return ReputationScale.NeutralMaximum;
        }
        if (string.Equals(name, "REP_FRIEND_THRESHOLD", StringComparison.OrdinalIgnoreCase))
        {
            return ReputationScale.Friendly;
        }
        if (string.Equals(name, "REP_FRIEND_MAXIMUM", StringComparison.OrdinalIgnoreCase))
        {
            return ReputationScale.FriendlyMaximum;
        }
        return -2.0f;
    }

    public void SetVibe(ObjectId first, ObjectId second, float min, float max)
    {
        float attitude = ShipAttitudes.SetRandomAttitude(first, second, min, max);

        NpcShip? ship = FindShip(first);
        if (ship != null && (ship.FormationPosition == 0 || ship.Leader == -1))
        {
            List<NpcDirectives> followers = NpcGroups.CollectFollowers(ship.GetLeaderId());
            foreach (NpcDirectives follower in followers)
            {
                ShipAttitudes.SetRandomAttitude(follower.GetId(), second, attitude, attitude);
            }
        }

        TriggerAction.AddSolarReputation(this, first);
        TriggerAction.AddSolarReputation(this, second);
    }

    public MissionBase(uint id, Controllers.CreateParameters? parameters) : base(id)
    {
        MissionCreateParameters create = (MissionCreateParameters)(parameters ?? throw new InvalidOperationException("A mission script needs creation parameters."));

        NavPath = new(this);
        State = MissionState.Running;
        NewState = MissionState.Running;
        StateLoaded = false;
        base.SetClient(create.Client);
        Story = create.Owner;
        base.GetPlayer(OwnerClient);
        ScriptTime = 0.0f;
        ResultText = DefaultResultText;
    }

    protected override void Destruct()
    {
        ResetTriggers();
        EndRtcs();
        Nags.DeleteObjects();
        FriendlyFireExcused.Clear();

        foreach (MissionAmbientScene script in AmbientScenes)
        {
            script.EndAmbientScript();
        }
        AmbientScenes.Clear();

        NavPath.Delete();
        base.Destruct();
    }

    public override void EndMission()
    {
        Nags.DeleteObjects();
        Timers.Clear();

        if (RequiredOwnerPlayer.GetShipId().IsValid)
        {
            ShipAi.LockManeuvers(RequiredOwnerPlayer.GetShipId(), false);
        }

        foreach (KeyValuePair<uint, MissionTrigger> trigger in ActiveTriggers)
        {
            trigger.Value.RequiredCondition.Deactivate();
        }

        EndRtcs();
        FriendlyFireExcused.Clear();
        RandomEncounters.Clear();
        ContentModule.Current._dialogs.Clear();
        ContentModule.Current._attackClamp = false;
        ContentModule.Current._scanClamp = false;

        SpacePop.SetTradelaneAttacks(true);
        SpacePop.SetRandomPopulation(true);
        SpacePop.ClearEncounterZones();
        SpacePop.SetHostileClamp(true);

        if (ContentPlayer.Find(OwnerClient) != null)
        {
            RequiredOwnerPlayer.SetDock(true, null);
            RequiredOwnerPlayer.SetTradeLanes(true, null);
            ClientAudio.CancelMusic(OwnerClient);
        }

        Invulnerables.Clear();
        DecloakedObjects.Clear();
        MarkedObjects.Clear();
        base.EndMission();
    }

    public MissionState ParseState(string state)
    {
        if (string.Equals(state, "FAIL", StringComparison.OrdinalIgnoreCase))
        {
            return MissionState.Failed;
        }
        if (string.Equals(state, "SUCCEED", StringComparison.OrdinalIgnoreCase))
        {
            return MissionState.Succeeded;
        }
        if (string.Equals(state, "NO_STATE", StringComparison.OrdinalIgnoreCase))
        {
            return MissionState.Running;
        }
        return MissionState.Unknown;
    }

    public void ActivateTrigger(uint id)
    {
        if (!Triggers.TryGetValue(id, out MissionTrigger? value))
        {
            return;
        }

        foreach (KeyValuePair<uint, MissionTrigger> active in ActiveTriggers)
        {
            if (active.Key == id)
            {
                return;
            }
        }

        value.Activate();

        if (value.State == MissionTriggerState.Active && value.RequiredCondition.Test(null))
        {
            value.State = MissionTriggerState.Complete;
            foreach (TriggerAction action in value.Actions)
            {
                action.Execute();
            }

            if (value.Repeatable)
            {
                value.Activate();
            }
        }

        if (value.State != MissionTriggerState.Complete)
        {
            ActiveTriggers.AddLast(new KeyValuePair<uint, MissionTrigger>(id, value));
        }
    }

    public void DeactivateTrigger(uint id)
    {
        for (LinkedListNode<KeyValuePair<uint, MissionTrigger>>? node = ActiveTriggers.First; node != null; node = node.Next)
        {
            if (node.Value.Key == id && node.Value.Value.State != MissionTriggerState.Complete)
            {
                node.Value.Value.State = MissionTriggerState.Inactive;
                ActiveTriggers.Remove(node);
                break;
            }
        }

        PendingTriggers.Remove(id);
    }

    public override void OnMessage(ControllerMessage message)
    {
        if (ContentPlayer.Find(OwnerClient) == null)
        {
            return;
        }

        switch (message)
        {
        case HeartbeatMessage heartbeat:
        {
            ScriptTime += heartbeat.Seconds;
            UpdateTimers(heartbeat.Seconds);
            FireEvent(heartbeat);
            FireEvent(new ShipTetherMessage());
            base.OnMessage(message);
            break;
        }

        case LogoutMessage:
            ResetTriggers();
            OwnerPlayer = ContentPlayer.Find(OwnerClient);
            if (OwnerPlayer == null)
            {
                Ended = true;
                SetClient(ClientId.None);
            }
            else
            {
                base.OnMessage(message);
            }
            break;

        case BaseEnterMessage arguments:
        {
            if (arguments.Client == OwnerClient)
            {
                BaseEnter(arguments);
            }
            base.OnMessage(message);
            break;
        }

        case BaseExitMessage arguments:
        {
            if (arguments.Client == OwnerClient)
            {
                BaseExit(arguments);
            }
            base.OnMessage(message);
            break;
        }

        case LoginMessage:
        case SystemLoadedMessage:
        case LoadGameMessage:
            break;

        case ScanCargoMessage:
        case CommCompleteMessage:
        case DamageMessage:
        case TradelaneMessage:
        case RtcDoneMessage:
        case ShipEventMessage:
        case ManeuverMessage:
        case JumpgateActivatedMessage:
        case NpcSystemExitMessage:
        case EncounterLaunchedMessage:
        case RumorHeardMessage:
        case ShipTetherMessage:
            FireEvent(message);
            base.OnMessage(message);
            break;

        case MissionResponseMessage response:
        {
            if (response.Client == OwnerClient && response.Id == Id)
            {
                OnMissionResponse(response);
            }
            base.OnMessage(message);
            break;
        }

        case PopUpDialogMessage values:
        {
            if (values.Client == OwnerClient)
            {
                if (ReputationRequest.Offered)
                {
                    if (values.Button == DialogButton.Yes)
                    {
                        int reputation = -1;

                        Player.GetReputation(OwnerClient, ref reputation);
                        foreach (ReputationGroupId group in ReputationRequest.Groups)
                        {
                            Reputations.SetReputation(reputation, group, ReputationScale.Friendly);
                        }
                        ReputationRequest.Pending = false;
                    }
                    ReputationRequest.Offered = false;
                }
                FireEvent(values);
            }
            base.OnMessage(message);
            break;
        }

        case ObjectDestroyedMessage destroyed:
            ObjectDestroyed(destroyed);
            base.OnMessage(message);
            break;

        case TractoredMessage:
        {
            FireEvent(message);

            base.OnMessage(message);
            break;
        }

        case SystemExitMessage exit:
            if (exit.Client == OwnerClient)
            {
                FireEvent(exit);
            }
            base.OnMessage(message);
            break;

        case PlayerLaunchMessage launch:
            if (launch.Client == OwnerClient)
            {
                FireEvent(launch);
            }
            base.OnMessage(message);
            break;

        case LocationEnterMessage arguments:
        {
            if (OwnerClient == arguments.Client && ContentPlayer.Find(OwnerClient) != null)
            {
                if (RequiredOwnerPlayer.GetBase() != null)
                {
                    RoomId = arguments.Location;
                }
                FireEvent(arguments);
            }
            base.OnMessage(message);
            break;
        }

        case LocationExitMessage arguments:
        {
            if (OwnerClient == arguments.Client)
            {
                LocationExit(arguments);
            }
            base.OnMessage(message);
            break;
        }

        case GameflowObjectSelectedMessage arguments:
        {
            if (OwnerClient == arguments.Client)
            {
                SelectObject(arguments);
            }
            base.OnMessage(message);
            break;
        }

        case SystemEnterMessage enter:
            base.OnMessage(message);
            OnSystemEnter(enter);
            ShowReputationOffer(enter);
            break;

        case WriteSaveMessage saveData:
        {
            if (saveData.Client == OwnerClient && GameApi.SinglePlayer())
            {
                saveData.File.WriteLine();
                saveData.File.WriteLine("[MissionState]");
                Save(saveData.File);
                base.OnMessage(message);
                saveData.File.WriteLine();
                saveData.File.WriteLine("[BStoryMissionDone]");
                AtSavePoint = false;
            }
            break;
        }

        case CharacterLoadedMessage loadData:
        {
            OwnerPlayer = ContentPlayer.Find(OwnerClient);
            if (OwnerPlayer == null)
            {
                Ended = true;
                SetClient(ClientId.None);
            }
            else if (loadData.Client == OwnerClient)
            {
                IniFileReader.State state = new();

                loadData.Ini.GetState(state);
                loadData.Ini.Reset();
                Load(loadData.Ini);
                loadData.Ini.SetState(state);
            }

            if (ContentPlayer.Find(OwnerClient) != null)
            {
                base.OnMessage(message);
            }
            break;
        }

        case PlayerLaunchedMessage launched:
            base.OnMessage(message);
            if (launched.Client == OwnerClient)
            {
                OnPlayerLaunched(launched);
            }
            break;

        case ShipDestroyedMessage destroyed:
            base.OnMessage(message);
            if (destroyed.Client == OwnerClient)
            {
                FireEvent(destroyed);
            }
            break;

        case AbortMissionMessage abort:
            base.OnMessage(message);
            OnAbortMission(abort);
            break;

        case MissionStartMessage:
            ActivateStartTriggers();
            break;

        case MissionStartedMessage started:
            OnMissionStarted(started);
            base.OnMessage(message);
            break;

        case NpcCreatedMessage created:
        {
            NpcShip ship = created.Ship;

            if (ship.GetController() == Id)
            {
                AddShip(ship);
                SetPilotParameters(ship, false);
                FireEvent(created);
            }
            base.OnMessage(message);
            break;
        }

        case ShipTargetMessage target:
        {
            if (target.Target == FormattedStringIds.IdsSpace)
            {
                ResultText = IdsGuideLost;
            }
            else
            {
                ResultText = target.Target;
            }
            base.OnMessage(message);
            break;
        }

        case AngerMessage anger:
            if (ContentPlayer.Find(OwnerClient) != null && RequiredOwnerPlayer.GetMission() == Id)
            {
                OnFriendlyFire(anger);
            }
            break;

        default:
            base.OnMessage(message);
            break;
        }

        if (!Ended)
        {
            if (!StateLoaded && NavPath.Active &&
                (RequiredOwnerPlayer.GetMission() == Id || NicknameId.IsNull(RequiredOwnerPlayer.GetMission())))
            {
                NavPath.HandleMessage(message);
            }
            Nags.HandleMessage(message);
        }

        UpdateResult();
    }

    public virtual void SetResult(MissionState state, StringId text)
    {
        NewState = state;
        ResultText = text;
    }

    public override void Succeed()
    {
        if (ResultText != StringId.None && ContentPlayer.Find(OwnerClient) != null)
        {
            if (ResultText == DefaultResultText)
            {
                ResultText = IdsMissionSucceeded;
            }

            FormattedText text = new();

            text.BeginMadLib(ResultText);
            Player.DisplayMissionMessage(OwnerClient, text, MissionMessageType.Succeeded, true);
            RequiredOwnerPlayer.AddRmCompleted(MissionKind.Story);
            ResetSolars();
        }

        base.Succeed();
    }

    public override void Fail()
    {
        if (ResultText == DefaultResultText)
        {
            ResultText = IdsMissionFailed;
        }

        FormattedText text = new();

        text.BeginMadLib(ResultText);
        Player.DisplayMissionMessage(OwnerClient, text, MissionMessageType.Failed, true);

        foreach (KeyValuePair<ObjectId, NpcShip> ship in NpcShips)
        {
            ship.Value.SetQuiet(true);
        }

        ResetSolars();
        base.Fail();
    }

    public void OnFriendlyFire(AngerMessage anger)
    {
        if (ContentPlayer.Find(OwnerClient) != null && RequiredOwnerPlayer.Ship != null && anger.PlayerShip == RequiredOwnerPlayer.Ship.GetId() && anger.Hostile)
        {
            foreach (string name in FriendlyFireExcused)
            {
                if (FindObjectId(name) == anger.Object)
                {
                    return;
                }
            }

            int targetReputation = 0;
            int attackerReputation = 0;
            float attitude = 0.0f;

            SpaceObjects.GetReputation(anger.Object, ref targetReputation);
            SpaceObjects.GetReputation(anger.PlayerShip, ref attackerReputation);
            Reputations.GetAttitude(targetReputation, attackerReputation, ref attitude);
            if (attitude > ReputationScale.NeutralMaximum)
            {
                SetResult(MissionState.Failed, IdsAttackedFriend);
            }
            else if (attitude >= ReputationScale.NeutralMinimum)
            {
                SetResult(MissionState.Failed, IdsAttackedNeutral);
            }
        }
    }

    public virtual void UpdateResult()
    {
        if (NewState == State)
        {
            return;
        }

        State = NewState;
        if (State == MissionState.Failed)
        {
            Fail();
        }
        else if (State == MissionState.Succeeded)
        {
            Succeed();
            if (Story != null)
            {
                Story.MissionEvent(MissionOwnerEvent.End, StoryState, Id);
            }
        }
    }

    public void FireEvent(ControllerMessage message)
    {
        LinkedListNode<KeyValuePair<uint, MissionTrigger>>? node = ActiveTriggers.First;

        while (node != null)
        {
            MissionTrigger trigger = node.Value.Value;
            bool completed = false;

            if (trigger.Events.Contains(message.GetType()) && trigger.State == MissionTriggerState.Active)
            {
                trigger.Fire(message);
                completed = trigger.State == MissionTriggerState.Complete;
            }

            LinkedListNode<KeyValuePair<uint, MissionTrigger>>? next = node.Next;
            if (completed)
            {
                ActiveTriggers.Remove(node);
            }
            node = next;
        }

        while (PendingTriggers.Count != 0)
        {
            ActivatePendingTrigger(PendingTriggers.Keys.First());
        }

        PendingTriggers.Clear();
    }

    public void UpdateTimers(float time)
    {
        for (int timerIndex = 0; timerIndex < Timers.Count;)
        {
            MissionTimer timer = Timers[timerIndex];
            timer.TimeLeft -= time;
            if (timer.TimeLeft <= 0.0f)
            {
                if (timer.Action != null)
                {
                    timer.Action.Execute();
                }
                Timers.RemoveAt(timerIndex);
            }
            else
            {
                ++timerIndex;
            }
        }
    }

    public void OnAbortMission(AbortMissionMessage abort)
    {
        if (ContentPlayer.Find(OwnerClient) != null && abort.Client == OwnerClient && RequiredOwnerPlayer.GetMission() == Id)
        {
            FormattedText text = new();

            text.BeginMadLib(ResultText);
            Player.DisplayMissionMessage(OwnerClient, text, MissionMessageType.Failed, true);
            Ended = true;
        }
    }

    public override void UpdateObjectiveResend(ControllerMessage message)
    {
        if (NavPath.Active)
        {
            return;
        }
        base.UpdateObjectiveResend(message);
    }

    public void OnMissionResponse(MissionResponseMessage response)
    {
        if (response.Accepted && ContentPlayer.Find(OwnerClient) != null)
        {
            {
                FormattedText text = new();

                Player.DisplayMissionMessage(OwnerClient, text, MissionMessageType.Start, true);
            }

            FireEvent(response);
            if (Story != null)
            {
                Story.MissionEvent(MissionOwnerEvent.State, StoryState, Id);
            }

            uint mission = RequiredOwnerPlayer.GetMission();
            if (!NicknameId.IsNull(mission) && mission != Id)
            {
                Controllers.Destroy(mission);
                RequiredOwnerPlayer.EndMission(VisitedMissionState.Aborted, true);
            }

            ReputationRequest.Offered = false;
            ReputationRequest.Pending = false;
            ReputationRequest.System = SystemId.None;
            ReputationRequest.Groups.Clear();

            ContentModule.Current._attackClamp = true;
            SpacePop.SetTradelaneAttacks(false);
            ContentModule.Current._scanClamp = true;

            IdString npc = new();
            RequiredOwnerPlayer.StartMission(Id, BaseId.None, in npc, true, SaveTextId);
        }
        else
        {
            FireEvent(response);
        }
    }

    public void ShowReputationOffer(SystemEnterMessage enter)
    {
        if (ReputationRequest.Pending && enter.System == ReputationRequest.System && enter.Client == OwnerClient)
        {
            FormattedText title = new();

            title.BeginMadLib(IdsReputationOfferTitle);

            FormattedText text = new();

            text.BeginMadLib(IdsReputationOfferText);
            Player.PopUpDialog(OwnerClient, title, text, new() { Yes = true, Later = true });
            ReputationRequest.Offered = true;
        }
    }

    public void OnSystemEnter(SystemEnterMessage enter)
    {
        if (enter.Client == OwnerClient && ContentPlayer.Find(OwnerClient) != null)
        {
            FireEvent(enter);

            PlayerShip? ship = RequiredOwnerPlayer.Ship;
            if (ship != null)
            {
                ShipSystemEnterMessage @event = new();

                @event.Ship = ship.GetId();
                if (enter.FromSystem.IsValid)
                {
                    @event.Gate = enter.Gate;
                }
                else
                {
                    @event.Gate = ObjectId.None;
                }
                @event.System = enter.System;
                FireEvent(@event);
            }
        }
    }

    public void ObjectDestroyed(ObjectDestroyedMessage destroyed)
    {
        FireEvent(destroyed);

        for (int nameIndex = 0; nameIndex < FriendlyFireExcused.Count; ++nameIndex)
        {
            if (FindObjectId(FriendlyFireExcused[nameIndex]) == destroyed.Object)
            {
                FriendlyFireExcused.RemoveAt(nameIndex);
                break;
            }
        }

        if (!IsDockedClient(OwnerClient) && ContentPlayer.Find(OwnerClient) != null && RequiredOwnerPlayer.Ship == null)
        {
            Ended = true;
        }
    }

    public override void OnShipSystemEnter(ShipSystemEnterMessage message)
    {
        FireEvent(message);
    }

    public void MovePlayer(in Vector position, float range)
    {
        if (ContentPlayer.Find(OwnerClient) == null || RequiredOwnerPlayer.Ship == null)
        {
            return;
        }

        Vector distance = OwnerShip.GetPosition() - position;

        if (distance.MagnitudeSquared() > range)
        {
            Vector location = default;
            Matrix3 orientation = default;

            SpaceObjects.GetLocation(OwnerShip.GetId(), ref location, ref orientation);

            SystemId system = OwnerSystem.GetId();
            ObjectId ship = OwnerShip.GetId();

            NpcGroups.RelocateShip(ship, system, position, orientation);
        }
    }

    public void SetPilotParameters(NpcShip ship, bool flees)
    {
        if (ship == null)
        {
            return;
        }

        ShipAi.Personality personality = new();

        if (!ShipAi.GetPersonality(ship.GetId(), personality))
        {
            return;
        }

        if (flees)
        {
            ShipAi.Personality pilot = new();
            bool loaded;

            if (ship.Pilot.IsEmpty())
            {
                NpcShipArchetype? archetype = NpcShipArchetype.FindByShip(ship.ShipArchetype, ContentModule.Current._npcShipArchetypes);
                loaded = archetype != null && Pilots.LoadPersonality(archetype.Pilot.Id, pilot);
            }
            else
            {
                loaded = Pilots.LoadPersonality(ship.Pilot.Id, pilot);
            }

            if (loaded)
            {
                personality.Job.FleeSceneThreatStyle = pilot.Job.FleeSceneThreatStyle;
                personality.Job.FleeWhenHullDamagedPercent = pilot.Job.FleeWhenHullDamagedPercent;
                personality.Job.FleeWhenLeaderFleesStyle = pilot.Job.FleeWhenLeaderFleesStyle;
                personality.Job.FleeNoWeaponsStyle = pilot.Job.FleeNoWeaponsStyle;
                personality.Job.SceneToughnessThreshold = pilot.Job.SceneToughnessThreshold;
                personality.Job.RangeThreshold = pilot.Job.RangeThreshold;
                personality.Job.LootPreference = pilot.Job.LootPreference;
            }
        }
        else
        {
            personality.Job.FleeSceneThreatStyle = ShipAi.Personality.ToughnessType.Hardest;
            personality.Job.FleeWhenHullDamagedPercent = 0.0f;
            personality.Job.FleeWhenLeaderFleesStyle = false;
            personality.Job.FleeNoWeaponsStyle = false;
            personality.Job.SceneToughnessThreshold = ShipAi.Personality.ToughnessType.Hardest;
            personality.Job.RangeThreshold = 0;
            personality.Job.LootPreference = LootPreference.None;
        }

        ShipAi.SetPersonalityParameters parameters = new();

        parameters.PersonalityValid = true;
        parameters.Personality.CopyFrom(personality);
        parameters.StateGraph = ShipAi.GetStateGraphId(ship.GetId());
        parameters.ContentCallback = ship;
        parameters.DirectiveCallback = ship;
        ShipAi.SubmitState(ship.GetId(), parameters);
    }

    public void HoldPlayer()
    {
        if (ContentPlayer.Find(OwnerClient) != null)
        {
            ObjectId ship = RequiredOwnerPlayer.GetShipId();
            if (ship.IsValid)
            {
                SpaceObjects.SetInvincible(ship, true, false, 0.0f);
            }

            Nags.Quiet = true;
            foreach (KeyValuePair<ObjectId, NpcShip> npc in NpcShips)
            {
                npc.Value.SetQuiet(true);
            }

            GcsSettings.SetDisabled(true);
        }
    }

    public void ReleasePlayer()
    {
        if (ContentPlayer.Find(OwnerClient) == null)
        {
            return;
        }

        SpaceObjects.SetInvincible(RequiredOwnerPlayer.GetShipId(), false, true, 0.0f);
        Nags.Quiet = false;

        foreach (KeyValuePair<ObjectId, NpcShip> npc in NpcShips)
        {
            npc.Value.SetQuiet(false);
        }

        NpcDirectives? ship = RequiredOwnerPlayer.Ship;
        if (ship != null)
        {
            DirectiveList directives = new();
            NpcAvoidanceDirective directive = new();
            directive.Set(true);
            directives.Add(directive);
            ship.SetDirectives(directives, ShipAi.DirectivePriority.HoldFire);
        }

        GcsSettings.SetDisabled(false);
    }

    internal const int MaxLineValues = 50;

    internal const StringId DefaultResultText = FormattedStringIds.IdsSpace;

    public const StringId IdsMissionSucceeded = (StringId)1231;

    public const StringId IdsMissionFailed = (StringId)1042;

    private const StringId IdsAttackedFriend = (StringId)21600;

    private const StringId IdsGuideLost = (StringId)21602;

    private const StringId IdsAttackedNeutral = (StringId)21603;

    private const StringId IdsReputationOfferTitle = (StringId)21700;

    private const StringId IdsReputationOfferText = (StringId)21701;
}
