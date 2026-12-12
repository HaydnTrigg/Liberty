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

    public MissionNavPath NavPath = new();

    public IMissionOwner? Story;

    public int StateNumber;

    public int NewStateNumber;

    public int StoryState;

    public int SaveTextId;

    public MissionReputationChangeRequest ReputationRequest = new();

    public IdString SaveTrigger = new();

    public int ResultText;

    public bool StateLoaded;

    public List<MissionRtc> Rtcs = new();

    public List<string> FriendlyFireExcused = new();

    public uint RoomId;

    public float ScriptTime;

    public List<MissionAmbientScene> AmbientScenes = new();

    public VectorSet<Costume> PlayerCostumes = new();

    public void StartRtc(MissionRtc rtc)
    {
        SceneInfo? scene = new SceneInfo();
        BaseInfo? @base;

        if (ContentPlayer.Find(OwnerClient) != null && (@base = OwnerPlayer!.GetBase()) != null && scene.Load(rtc.File) &&
            @base.Base == scene.Base)
        {
            if (scene.Text != 0 && NicknameId.IsNull(OwnerPlayer.GetMission()))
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
            @base = OwnerPlayer!.GetBase();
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

    public void BaseEnter(ControllerArguments arguments)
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
            if (script.Base == arguments.Id)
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

        FireEvent((int)ControllerMessage.BaseEnter, arguments);
    }

    public void BaseExit(ControllerArguments arguments)
    {
        BaseInfo? @base = BaseInfo.Find(arguments.Id);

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

        FireEvent((int)ControllerMessage.BaseExit, arguments);
    }

    public void SelectObject(ControllerArguments arguments)
    {
        foreach (MissionRtc rtc in Rtcs)
        {
            if (!rtc.Played && !rtc.Repeatable && ContentPlayer.Find(OwnerClient) != null && rtc.Info != null && rtc.Info.Actors.Count != 0)
            {
                BaseInfo? @base = OwnerPlayer!.GetBase();

                if (@base != null)
                {
                    RoomInfo? room = @base.FindRoom(RoomId);
                    Character? character = default;

                    if (room != null && room.FindCharacter(rtc.Info.Actors[0].Fixture, OwnerClient, ref character) &&
                        character.Handle == arguments.Id)
                    {
                        character.SetBehavior(unchecked((uint)-1));
                        rtc.Played = true;
                    }
                }
            }
        }

        FireEvent((int)ControllerMessage.GameflowObjectSelected, arguments);
    }

    public void EndRtc(string file)
    {
        foreach (MissionRtc rtc in Rtcs)
        {
            if (rtc.File == file && ContentPlayer.Find(OwnerClient) != null)
            {
                BaseInfo? @base = OwnerPlayer!.GetBase();

                if (@base != null)
                {
                    RoomInfo? room = @base.FindRoom(RoomId);
                    Character? character = default;

                    if (room != null && rtc.Info != null && rtc.Info.Actors.Count != 0 && ContentPlayer.Find(OwnerClient) != null &&
                        room.FindCharacter(rtc.Info.Actors[0].Fixture, OwnerClient, ref character))
                    {
                        character.SetBehavior(unchecked((uint)-1));
                    }
                }
                rtc.Played = true;
            }
        }
    }

    public void LocationExit(ControllerArguments arguments)
    {
        if (ContentPlayer.Find(OwnerClient) == null)
        {
            return;
        }

        BaseInfo? @base = OwnerPlayer!.GetBase();

        if (@base != null)
        {
            List<SceneActor> keep = new();

            foreach (MissionRtc rtc in Rtcs)
            {
                if (!rtc.Played && rtc.Info != null && rtc.Info.Location == arguments.Id)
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

        FireEvent((int)ControllerMessage.LocationExit, arguments);
    }

    public void OnPlayerLaunched(object? data)
    {
        if (((PlayerLaunchedMessage)data!).Client != OwnerClient)
        {
            return;
        }

        foreach (Costume costume in PlayerCostumes)
        {
            CostumeHint hint = new();

            hint.Costume = costume;
            Player.LoadHint(OwnerClient, hint);
        }

        FireEvent((int)ControllerMessage.PlayerLaunched, data);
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

    public void OnMissionStarted(object? data)
    {
        uint mission = ((ControllerArguments)data!).Id;

        if (ContentPlayer.Find(OwnerClient) != null && OwnerPlayer!.Ship != null && mission != Id)
        {
            MissionRtc replay = new();

            for (int rtcIndex = 0; rtcIndex < Rtcs.Count; ++rtcIndex)
            {
                BaseInfo? @base;

                if (Rtcs[rtcIndex].Info != null && Rtcs[rtcIndex].Info.Text != 0 && !Rtcs[rtcIndex].Played && (@base = OwnerPlayer.GetBase()) != null)
                {
                    replay.File = Rtcs[rtcIndex].File;
                    replay.Repeatable = Rtcs[rtcIndex].Repeatable;
                    @base.EndScene(Rtcs[rtcIndex].Scene, null);
                    Rtcs[rtcIndex].Scene = -1;
                    Rtcs[rtcIndex].Info = null;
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
                MissionObjective? objective = player.Objectives.Front();
                Player.ObjectiveKind kind = objective!.Objective.Kind;
                Player.ObjectiveChanges changes = objective.Objective.Changes;

                objective.Objective.Changes |= Player.ObjectiveChanges.Queued | Player.ObjectiveChanges.Logged;
                player.SetResending(true);
                player.SendObjectives();
                player.SetResending(false);
                objective.Objective.Kind = kind;
                objective.Objective.Changes = changes;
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
                            if (trigger.State == MissionTrigger.Active)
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

    public new void Save(TextWriter? file)
    {
        file!.WriteLine(Invariant($"mission_accepted = {(OwnerPlayer!.GetMission() == Id ? 1 : 0)}"));
        file!.WriteLine(ContentModule.Current._attackClamp ? "att_clamp = true" : "att_clamp = false");
        file!.WriteLine(SpacePop.GetTradelaneAttacks() ? "tradelane_attacks = true" : "tradelane_attacks = false");
        file!.WriteLine(ContentModule.Current._scanClamp ? "scan_clamp = true" : "scan_clamp = false");
        file!.WriteLine(GcsSettings.IsDisabled() ? "gcs_clamp = true" : "gcs_clamp = false");
        file!.WriteLine(SpacePop.GetHostileClamp() ? "hostile_clamp = true" : "hostile_clamp = false ");
        file!.WriteLine(SpacePop.GetRandomPopulation() ? "random_pop = true" : "random_pop = false");
        file!.WriteLine(Invariant($"msn_offer = {(int)MissionOffer.StringId}"));
        file!.WriteLine(Invariant($"msn_title = {(int)MissionTitle.StringId}"));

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
                    file!.WriteLine(Invariant($"rtc = {rtc.File}, {(rtc.Repeatable ? "true" : "false")}"));
                }
            }

            foreach (MissionAmbientScene script in AmbientScenes)
            {
                file!.WriteLine(Invariant($"ambi_scene = {script.Script}, {script.Room}, {script.Base}"));
            }

            foreach (string name in FriendlyFireExcused)
            {
                file!.WriteLine(Invariant($"friendly_fire_excused = {name}"));
            }

            foreach (KeyValuePair<uint, MissionTrigger> trigger in ActiveTriggers)
            {
                file!.WriteLine();
                file!.WriteLine("[TriggerSave]");
                file!.WriteLine(Invariant($"trigger = {trigger.Key}"));
                trigger.Value.Save(file);
            }
        }
        else
        {
            file!.WriteLine();
            file!.WriteLine("[TriggerSave]");
            file!.WriteLine(Invariant($"trigger = {SaveTrigger.Id}"));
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
                        script.Room = (uint)ini.GetValueInt(1);
                        script.Base = (uint)ini.GetValueInt(2);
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

                            OwnerPlayer!.StartMission(Id, 0, in npc, false, 0);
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
                        NavPath.LoadPath(ini, this);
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
                        trigger.Condition!.Load(ini);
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
                MissionObjective.Read(ini, this, FirstPlayer()!.Objectives);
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
        text.BeginMadLib((uint)ini.GetValueInt(0));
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

    public void SetVibe(uint first, uint second, float min, float max)
    {
        float attitude = ShipAttitudes.SetRandomAttitude(first, second, min, max);

        NpcShip? ship = FindShip(first);
        if (ship != null && (ship.FormationPosition == 0 || ship.Leader == -1))
        {
            List<NpcDirectives?> followers = NpcGroups.CollectFollowers(ship.GetLeaderId());
            foreach (NpcDirectives? follower in followers)
            {
                ShipAttitudes.SetRandomAttitude(follower!.GetId(), second, attitude, attitude);
            }
        }

        TriggerAction.AddSolarReputation(this, first);
        TriggerAction.AddSolarReputation(this, second);
    }

    public MissionBase(uint id, Controllers.CreateParameters? parameters) : base(id)
    {
        MissionCreateParameters? create = (MissionCreateParameters?)parameters;

        StateNumber = 2;
        NewStateNumber = 2;
        StateLoaded = false;
        base.SetClient(create!.Client);
        Story = create.Owner;
        base.GetPlayer(OwnerClient);
        ScriptTime = 0.0f;
        ResultText = 1;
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

        if (!NicknameId.IsNull(OwnerPlayer!.GetShipId()))
        {
            ShipAi.LockManeuvers(OwnerPlayer.GetShipId(), false);
        }

        foreach (KeyValuePair<uint, MissionTrigger> trigger in ActiveTriggers)
        {
            trigger.Value.Condition!.Deactivate();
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
            OwnerPlayer.SetDock(true, null);
            OwnerPlayer.SetTradeLanes(true, null);
            ClientAudio.CancelMusic(OwnerClient);
        }

        Invulnerables.Clear();
        DecloakedObjects.Clear();
        MarkedObjects.Clear();
        base.EndMission();
    }

    public int ParseState(string? state)
    {
        if (string.Equals(state, "FAIL", StringComparison.OrdinalIgnoreCase))
        {
            return 0;
        }
        if (string.Equals(state, "SUCCEED", StringComparison.OrdinalIgnoreCase))
        {
            return 1;
        }
        if (string.Equals(state, "NO_STATE", StringComparison.OrdinalIgnoreCase))
        {
            return 2;
        }
        return -1;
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

        if (value.State == MissionTrigger.Active && value.Condition!.Test(-1, null))
        {
            value.State = MissionTrigger.Complete;
            foreach (TriggerAction? action in value.Actions)
            {
                action!.Execute();
            }

            if (value.Repeatable)
            {
                value.Activate();
            }
        }

        if (value.State != MissionTrigger.Complete)
        {
            ActiveTriggers.AddLast(new KeyValuePair<uint, MissionTrigger>(id, value));
        }
    }

    public void DeactivateTrigger(uint id)
    {
        for (LinkedListNode<KeyValuePair<uint, MissionTrigger>>? node = ActiveTriggers.First; node != null; node = node.Next)
        {
            if (node.Value.Key == id && node.Value.Value.State != MissionTrigger.Complete)
            {
                node.Value.Value.State = MissionTrigger.Inactive;
                ActiveTriggers.Remove(node);
                break;
            }
        }

        PendingTriggers.Remove(id);
    }

    public override void OnMessage(int message, object? data)
    {
        if (ContentPlayer.Find(OwnerClient) == null)
        {
            return;
        }

        switch (message)
        {
        case (int)ControllerMessage.Heartbeat:
        {
            float time = (float)data!;

            ScriptTime += time;
            UpdateTimers(time);
            FireEvent((int)ControllerMessage.Heartbeat, time);
            FireEvent(ContentMessage.ShipTether, null);
            base.OnMessage(message, data);
            break;
        }

        case (int)ControllerMessage.Logout:
            ResetTriggers();
            OwnerPlayer = ContentPlayer.Find(OwnerClient);
            if (OwnerPlayer == null)
            {
                Ended = true;
                SetClient(0);
            }
            else
            {
                base.OnMessage(message, data);
            }
            break;

        case (int)ControllerMessage.BaseEnter:
        {
            ControllerArguments arguments = (ControllerArguments)data!;
            if (arguments.Client == OwnerClient)
            {
                BaseEnter(arguments);
            }
            base.OnMessage(message, data);
            break;
        }

        case (int)ControllerMessage.BaseExit:
        {
            ControllerArguments arguments = (ControllerArguments)data!;
            if (arguments.Client == OwnerClient)
            {
                BaseExit(arguments);
            }
            base.OnMessage(message, data);
            break;
        }

        case (int)ControllerMessage.Login:
        case (int)ControllerMessage.SystemLoaded:
        case (int)ControllerMessage.LoadGame:
            break;

        case (int)ControllerMessage.ScanCargo:
        case (int)ControllerMessage.CommComplete:
        case (int)ControllerMessage.Damage:
        case (int)ControllerMessage.TradelaneEnter:
        case (int)ControllerMessage.TradelaneLeave:
        case (int)ControllerMessage.RtcDone:
        case (int)ControllerMessage.JumpInComplete:
        case (int)ControllerMessage.LaunchComplete:
        case (int)ControllerMessage.Maneuver:
        case ContentMessage.JumpgateActivated:
        case ContentMessage.NpcSystemExit:
        case ContentMessage.EncounterLaunched:
        case ContentMessage.RumorHeard:
        case ContentMessage.ShipTether:
            FireEvent(message, data);
            base.OnMessage(message, data);
            break;

        case (int)ControllerMessage.MissionResponse:
        {
            MissionResponseMessage response = (MissionResponseMessage)data!;
            if (response.Client == OwnerClient && response.Id == Id)
            {
                OnMissionResponse(data);
            }
            base.OnMessage(message, data);
            break;
        }

        case (int)ControllerMessage.PopupDialog:
        {
            PopUpDialogMessage values = (PopUpDialogMessage)data!;
            if (values.Client == OwnerClient)
            {
                if (ReputationRequest.Offered)
                {
                    if ((values.Button & 1) != 0)
                    {
                        int reputation = -1;

                        Player.GetReputation(OwnerClient, ref reputation);
                        foreach (uint group in ReputationRequest.Groups)
                        {
                            Reputations.SetReputation(reputation, group, ReputationScale.Friendly);
                        }
                        ReputationRequest.Pending = false;
                    }
                    ReputationRequest.Offered = false;
                }
                FireEvent((int)ControllerMessage.PopupDialog, data);
            }
            base.OnMessage(message, data);
            break;
        }

        case (int)ControllerMessage.ObjectDestroyed:
            ObjectDestroyed(data);
            base.OnMessage(message, data);
            break;

        case (int)ControllerMessage.Tractored:
        {
            FireEvent((int)ControllerMessage.Tractored, data);

            base.OnMessage(message, data);
            break;
        }

        case (int)ControllerMessage.SystemExit:
            if (((SystemExitMessage)data!).Client == OwnerClient)
            {
                FireEvent((int)ControllerMessage.SystemExit, data);
            }
            base.OnMessage(message, data);
            break;

        case (int)ControllerMessage.PlayerLaunch:
            if (((PlayerLaunchMessage)data!).Client == OwnerClient)
            {
                FireEvent((int)ControllerMessage.PlayerLaunch, data);
            }
            base.OnMessage(message, data);
            break;

        case (int)ControllerMessage.LocationEnter:
        {
            ControllerArguments arguments = (ControllerArguments)data!;
            if (OwnerClient == arguments.Client && ContentPlayer.Find(OwnerClient) != null)
            {
                if (OwnerPlayer!.GetBase() != null)
                {
                    RoomId = arguments.Id;
                }
                FireEvent((int)ControllerMessage.LocationEnter, data);
            }
            base.OnMessage(message, data);
            break;
        }

        case (int)ControllerMessage.LocationExit:
        {
            ControllerArguments arguments = (ControllerArguments)data!;
            if (OwnerClient == arguments.Client)
            {
                LocationExit(arguments);
            }
            base.OnMessage(message, data);
            break;
        }

        case (int)ControllerMessage.GameflowObjectSelected:
        {
            ControllerArguments arguments = (ControllerArguments)data!;
            if (OwnerClient == arguments.Client)
            {
                SelectObject(arguments);
            }
            base.OnMessage(message, data);
            break;
        }

        case (int)ControllerMessage.SystemEnter:
            base.OnMessage(message, data);
            OnSystemEnter(data);
            ShowReputationOffer(data);
            break;

        case (int)ControllerMessage.WriteSave:
        {
            ContentSaveData saveData = (ContentSaveData)data!;

            if (saveData.Client == OwnerClient && GameApi.SinglePlayer())
            {
                saveData.File!.WriteLine();
                saveData.File!.WriteLine("[MissionState]");
                Save(saveData.File);
                base.OnMessage(message, data);
                saveData.File!.WriteLine();
                saveData.File!.WriteLine("[BStoryMissionDone]");
                AtSavePoint = false;
            }
            break;
        }

        case (int)ControllerMessage.CharacterLoaded:
        {
            ContentLoadData loadData = (ContentLoadData)data!;

            OwnerPlayer = ContentPlayer.Find(OwnerClient);
            if (OwnerPlayer == null)
            {
                Ended = true;
                SetClient(0);
            }
            else if (loadData.Client == OwnerClient)
            {
                IniFileReader.State state = new();

                loadData.Ini!.GetState(state);
                loadData.Ini.Reset();
                Load(loadData.Ini);
                loadData.Ini.SetState(state);
            }

            if (ContentPlayer.Find(OwnerClient) != null)
            {
                base.OnMessage(message, data);
            }
            break;
        }

        case (int)ControllerMessage.PlayerLaunched:
            base.OnMessage(message, data);
            if (((PlayerLaunchedMessage)data!).Client == OwnerClient)
            {
                OnPlayerLaunched(data);
            }
            break;

        case (int)ControllerMessage.PlayerShipDestroyed:
            base.OnMessage(message, data);
            if (((ShipDestroyedMessage)data!).Client == OwnerClient)
            {
                FireEvent((int)ControllerMessage.PlayerShipDestroyed, data);
            }
            break;

        case (int)ControllerMessage.AbortMission:
            base.OnMessage(message, data);
            OnAbortMission(data);
            break;

        case ContentMessage.MissionStart:
            ActivateStartTriggers();
            break;

        case ContentMessage.MissionStarted:
            OnMissionStarted(data);
            base.OnMessage(message, data);
            break;

        case ContentMessage.NpcCreated:
        {
            NpcShip? ship = (NpcShip?)data;

            if (ship!.GetController() == Id)
            {
                AddShip(ship);
                SetPilotParameters(ship, 0);
                FireEvent(ContentMessage.NpcCreated, data);
            }
            base.OnMessage(message, data);
            break;
        }

        case ContentMessage.ShipTarget:
        {
            ShipTargetMessage target = (ShipTargetMessage)data!;

            if (target.Target == 1)
            {
                ResultText = 21602;
            }
            else
            {
                ResultText = (int)target.Target;
            }
            base.OnMessage(message, data);
            break;
        }

        case ContentMessage.FriendlyFire:
            if (ContentPlayer.Find(OwnerClient) != null && OwnerPlayer!.GetMission() == Id)
            {
                OnFriendlyFire((AngerMessage?)data);
            }
            break;

        default:
            base.OnMessage(message, data);
            break;
        }

        if (!Ended)
        {
            if (!StateLoaded && NavPath.Active &&
                (OwnerPlayer!.GetMission() == Id || NicknameId.IsNull(OwnerPlayer.GetMission())))
            {
                NavPath.HandleMessage(message, data);
            }
            Nags.HandleMessage(message, data);
        }

        UpdateResult();
    }

    public virtual void SetResult(int state, int text)
    {
        NewStateNumber = state;
        ResultText = text;
    }

    public override void Succeed()
    {
        if (ResultText != 0 && ContentPlayer.Find(OwnerClient) != null)
        {
            if (ResultText == 1)
            {
                ResultText = 1231;
            }

            FormattedText text = new();

            text.BeginMadLib((uint)ResultText);
            Player.DisplayMissionMessage(OwnerClient, text, MissionMessageType.Succeeded, true);
            OwnerPlayer!.AddRmCompleted(7);
            ResetSolars();
        }

        base.Succeed();
    }

    public override void Fail()
    {
        if (ResultText == 1)
        {
            ResultText = 1042;
        }

        FormattedText text = new();

        text.BeginMadLib((uint)ResultText);
        Player.DisplayMissionMessage(OwnerClient, text, MissionMessageType.Failed, true);

        foreach (KeyValuePair<uint, NpcShip?> ship in NpcShips)
        {
            ship.Value!.SetQuiet(true);
        }

        ResetSolars();
        base.Fail();
    }

    public void OnFriendlyFire(AngerMessage? anger)
    {
        if (ContentPlayer.Find(OwnerClient) != null && OwnerPlayer!.Ship != null && anger!.PlayerShip == OwnerPlayer.Ship.GetId() && anger.Hostile)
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
                SetResult(0, 21600);
            }
            else if (attitude >= ReputationScale.NeutralMinimum)
            {
                SetResult(0, 21603);
            }
        }
    }

    public virtual void UpdateResult()
    {
        if (NewStateNumber == StateNumber)
        {
            return;
        }

        StateNumber = NewStateNumber;
        if (StateNumber == 0)
        {
            Fail();
        }
        else if (StateNumber == 1)
        {
            Succeed();
            if (Story != null)
            {
                Story.MissionEvent(MissionOwnerEvent.End, StoryState, Id);
            }
        }
    }

    public void FireEvent(int @event, object? data)
    {
        LinkedListNode<KeyValuePair<uint, MissionTrigger>>? node = ActiveTriggers.First;

        while (node != null)
        {
            MissionTrigger trigger = node.Value.Value;
            bool completed = false;

            foreach (int listened in trigger.Events)
            {
                if (listened == @event)
                {
                    if (trigger.State == MissionTrigger.Active)
                    {
                        trigger.Fire(@event, data);
                        completed = trigger.State == MissionTrigger.Complete;
                    }
                    break;
                }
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
            Timers[timerIndex].TimeLeft -= time;
            if (Timers[timerIndex].TimeLeft <= 0.0f)
            {
                if (Timers[timerIndex].Action != null)
                {
                    Timers[timerIndex].Action.Execute();
                }
                Timers.RemoveAt(timerIndex);
            }
            else
            {
                ++timerIndex;
            }
        }
    }

    public void OnAbortMission(object? data)
    {
        if (ContentPlayer.Find(OwnerClient) != null && (uint)data! == OwnerClient && OwnerPlayer!.GetMission() == Id)
        {
            FormattedText text = new();

            text.BeginMadLib((uint)ResultText);
            Player.DisplayMissionMessage(OwnerClient, text, MissionMessageType.Failed, true);
            Ended = true;
        }
    }

    public override void UpdateObjectiveResend(int message, object? data)
    {
        if (NavPath.Active)
        {
            return;
        }
        base.UpdateObjectiveResend(message, data);
    }

    public void OnMissionResponse(object? data)
    {
        MissionResponseMessage response = (MissionResponseMessage)data!;

        if (response.Accepted && ContentPlayer.Find(OwnerClient) != null)
        {
            {
                FormattedText text = new();

                Player.DisplayMissionMessage(OwnerClient, text, MissionMessageType.Start, true);
            }

            FireEvent((int)ControllerMessage.MissionResponse, response);
            if (Story != null)
            {
                Story.MissionEvent(MissionOwnerEvent.State, StoryState, Id);
            }

            uint mission = OwnerPlayer!.GetMission();
            if (!NicknameId.IsNull(mission) && mission != Id)
            {
                Controllers.Destroy(mission);
                OwnerPlayer.EndMission(VisitedNpc.MissionAborted, true);
            }

            ReputationRequest.Offered = false;
            ReputationRequest.Pending = false;
            ReputationRequest.System = 0;
            ReputationRequest.Groups.Clear();

            ContentModule.Current._attackClamp = true;
            SpacePop.SetTradelaneAttacks(false);
            ContentModule.Current._scanClamp = true;

            IdString npc = new();
            OwnerPlayer.StartMission(Id, 0, in npc, true, (uint)SaveTextId);
        }
        else
        {
            FireEvent((int)ControllerMessage.MissionResponse, response);
        }
    }

    public void ShowReputationOffer(object? data)
    {
        SystemEnterMessage enter = (SystemEnterMessage)data!;

        if (ReputationRequest.Pending && enter.System == ReputationRequest.System && enter.Client == OwnerClient)
        {
            FormattedText title = new();

            title.BeginMadLib(21700);

            FormattedText text = new();

            text.BeginMadLib(21701);
            Player.PopUpDialog(OwnerClient, title, text, 5);
            ReputationRequest.Offered = true;
        }
    }

    public void OnSystemEnter(object? data)
    {
        SystemEnterMessage enter = (SystemEnterMessage)data!;

        if (enter.Client == OwnerClient && ContentPlayer.Find(OwnerClient) != null)
        {
            FireEvent((int)ControllerMessage.SystemEnter, data);

            PlayerShip? ship = OwnerPlayer!.Ship;
            if (ship != null)
            {
                ShipSystemEnterEvent @event = new();

                @event.Ship = ship.GetId();
                if (!NicknameId.IsNull(enter.FromSystem))
                {
                    @event.Gate = enter.Gate;
                }
                else
                {
                    @event.Gate = 0;
                }
                @event.System = enter.System;
                FireEvent(ContentMessage.ShipSystemEnter, @event);
            }
        }
    }

    public void ObjectDestroyed(object? data)
    {
        FireEvent((int)ControllerMessage.ObjectDestroyed, data);

        for (int nameIndex = 0; nameIndex < FriendlyFireExcused.Count; ++nameIndex)
        {
            if (FindObjectId(FriendlyFireExcused[nameIndex]) == ((ObjectDestroyedMessage)data!).Object)
            {
                FriendlyFireExcused.RemoveAt(nameIndex);
                break;
            }
        }

        if (!IsDockedClient(OwnerClient) && ContentPlayer.Find(OwnerClient) != null && OwnerPlayer!.Ship == null)
        {
            Ended = true;
        }
    }

    public override void OnShipSystemEnter(object? data)
    {
        FireEvent(ContentMessage.ShipSystemEnter, data);
    }

    public void MovePlayer(in Vector position, float range)
    {
        if (ContentPlayer.Find(OwnerClient) == null || OwnerPlayer!.Ship == null)
        {
            return;
        }

        Vector distance = OwnerPlayer.GetShip()!.GetPosition() - position;

        if (distance.MagnitudeSquared() > range)
        {
            Vector location = default;
            Matrix3 orientation = default;

            SpaceObjects.GetLocation(OwnerPlayer.GetShip()!.GetId(), ref location, ref orientation);

            uint system = OwnerPlayer.GetSystem()!.GetId();
            uint ship = OwnerPlayer.GetShip()!.GetId();

            NpcGroups.RelocateShip(ship, system, position, orientation);
        }
    }

    public void SetPilotParameters(NpcShip? ship, int mode)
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

        switch (mode)
        {
        case 1:
        {
            ShipAi.Personality pilot = new();
            bool loaded;

            if (ship.Pilot.IsEmpty())
            {
                NpcShipArchetype? archetype = NpcShipArchetype.FindByShip(ship.ShipArchetype, ContentModule.Current._npcShipArchetypes);
                if (archetype == null)
                {
                    break;
                }
                loaded = Pilots.LoadPersonality(archetype.Pilot.Id, pilot);
            }
            else
            {
                loaded = Pilots.LoadPersonality(ship.Pilot.Id, pilot);
            }

            if (loaded == true)
            {
                personality.Job.FleeSceneThreatStyle = pilot.Job.FleeSceneThreatStyle;
                personality.Job.FleeWhenHullDamagedPercent = pilot.Job.FleeWhenHullDamagedPercent;
                personality.Job.FleeWhenLeaderFleesStyle = pilot.Job.FleeWhenLeaderFleesStyle;
                personality.Job.FleeNoWeaponsStyle = pilot.Job.FleeNoWeaponsStyle;
                personality.Job.SceneToughnessThreshold = pilot.Job.SceneToughnessThreshold;
                personality.Job.RangeThreshold = pilot.Job.RangeThreshold;
                personality.Job.LootPreference = pilot.Job.LootPreference;
            }
            break;
        }

        case 0:
            personality.Job.FleeSceneThreatStyle = ShipAi.Personality.ToughnessType.Hardest;
            personality.Job.FleeWhenHullDamagedPercent = 0.0f;
            personality.Job.FleeWhenLeaderFleesStyle = false;
            personality.Job.FleeNoWeaponsStyle = false;
            personality.Job.SceneToughnessThreshold = ShipAi.Personality.ToughnessType.Hardest;
            personality.Job.RangeThreshold = 0;
            personality.Job.LootPreference = LootPreference.None;
            break;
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
            uint ship = OwnerPlayer!.GetShipId();
            if (!NicknameId.IsNull(ship))
            {
                SpaceObjects.SetInvincible(ship, true, false, 0.0f);
            }

            Nags.Quiet = true;
            foreach (KeyValuePair<uint, NpcShip?> npc in NpcShips)
            {
                npc.Value!.SetQuiet(true);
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

        SpaceObjects.SetInvincible(OwnerPlayer!.GetShipId(), false, true, 0.0f);
        Nags.Quiet = false;

        foreach (KeyValuePair<uint, NpcShip?> npc in NpcShips)
        {
            npc.Value!.SetQuiet(false);
        }

        NpcDirectives? ship = OwnerPlayer.Ship;
        if (ship != null)
        {
            DirectiveList directives = new();
            NpcDirective? directive = NpcDirective.Create(NpcDirectiveType.Avoidance);
            ((NpcAvoidanceDirective)directive).Set(true);
            directives.Add(directive);
            ship.SetDirectives(directives, (ShipAi.DirectivePriority)0);
        }

        GcsSettings.SetDisabled(false);
    }
}
