using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;

namespace Liberty.Game.Content.MissionScripts;

public class MissionTrigger
{
    public const int Active = 0;

    public const int Inactive = 1;

    public const int Complete = 2;

    public MissionTrigger(MissionBase? mission, in IdString id)
    {
        State = Inactive;
        Condition = null;
        this.Mission = mission;
        Repeatable = false;
        this.Id = id;
    }

    public int State;

    public TriggerCondition? Condition;

    public List<TriggerAction?> Actions = new();

    public MissionBase? Mission;

    public List<int> Events = new();

    public bool Repeatable;

    public IdString Id = new();

    public void Read(IniFileReader ini)
    {
        while (ini.ReadValue())
        {
            bool known = false;

            foreach (ConditionType type in s_conditionTypes)
            {
                if (ini.IsValue(type.Name))
                {
                    Condition?.Delete();
                    Events.Clear();
                    Condition = type.Create!(Mission);
                    Condition!.Read(ini);
                    foreach (int @event in type.Events)
                    {
                        if (@event != 0)
                        {
                            Events.Add(@event);
                        }
                    }
                    known = true;
                    break;
                }
            }
            if (known)
            {
                continue;
            }

            foreach (ActionType type in s_actionTypes)
            {
                if (ini.IsValue(type.Name))
                {
                    TriggerAction? action = type.Create!(Mission);

                    action!.Read(ini);
                    Actions.Add(action);
                    action.SetTrigger(Id);
                    known = true;
                    break;
                }
            }
            if (known)
            {
                continue;
            }

            if (ini.IsValue("InitState"))
            {
                string? value = ini.GetValueString(0);

                if (string.Equals("ACTIVE", value, StringComparison.OrdinalIgnoreCase))
                {
                    State = Active;
                }
                else if (string.Equals("INACTIVE", value, StringComparison.OrdinalIgnoreCase))
                {
                    State = Inactive;
                }
                else if (string.Equals("COMPLETE", value, StringComparison.OrdinalIgnoreCase))
                {
                    State = Complete;
                }
            }
            else if (ini.IsValue("repeatable"))
            {
                if (ini.GetValueBool(0))
                {
                    Repeatable = true;
                }
            }
        }
    }

    public void Fire(int @event, object? data)
    {
        if (State == Active && Condition!.Test(@event, data))
        {
            State = Complete;
            foreach (TriggerAction? action in Actions)
            {
                action!.Execute();
            }

            if (Repeatable)
            {
                Activate();
            }
        }
    }

    public void Save(TextWriter? file)
    {
        Condition!.Save(file);
    }

    public void DeleteParts()
    {
        Condition?.Delete();

        foreach (TriggerAction? action in Actions)
        {
            action?.Delete();
        }
    }

    public void Activate()
    {
        State = Active;
        if (Condition != null)
        {
            Condition.Activate();
        }
    }

    internal static readonly ImmutableArray<ConditionType> s_conditionTypes =
    [
        new() { Name = "Cnd_BaseEnter", Create = static mission => new BaseEnterCondition(mission), Events = [(int)ControllerMessage.BaseEnter, 0, 0] },
        new() { Name = "Cnd_BaseExit", Create = static mission => new BaseExitCondition(mission), Events = [(int)ControllerMessage.BaseExit, 0, 0] },
        new() { Name = "Cnd_CargoScanned", Create = static mission => new CargoScannedCondition(mission), Events = [(int)ControllerMessage.ScanCargo, 0, 0] },
        new() { Name = "Cnd_CharSelect", Create = static mission => new CharacterSelectCondition(mission), Events = [(int)ControllerMessage.GameflowObjectSelected, 0, 0] },
        new() { Name = "Cnd_CommComplete", Create = static mission => new CommCompleteCondition(mission), Events = [(int)ControllerMessage.CommComplete, 0, 0] },
        new() { Name = "Cnd_CmpToPlane", Create = static mission => new CompareToPlaneCondition(mission), Events = [(int)ControllerMessage.Heartbeat, 0, 0] },
        new() { Name = "Cnd_Destroyed", Create = static mission => new DestroyedCondition(mission), Events = [(int)ControllerMessage.ObjectDestroyed, 0, 0] },
        new() { Name = "Cnd_DistCircle", Create = static mission => new DistanceCircleCondition(mission), Events = [(int)ControllerMessage.Heartbeat, 0, 0] },
        new() { Name = "Cnd_DistShip", Create = static mission => new DistanceToShipCondition(mission), Events = [(int)ControllerMessage.Heartbeat, 0, 0] },
        new() { Name = "Cnd_DistVec", Create = static mission => new DistanceToPositionCondition(mission), Events = [(int)ControllerMessage.Heartbeat, 0, 0] },
        new() { Name = "Cnd_DistVecLbl", Create = static mission => new DistanceToPositionLabelCondition(mission), Events = [(int)ControllerMessage.Heartbeat, 0, 0] },
        new() { Name = "Cnd_EncLaunched", Create = static mission => new EncounterLaunchedCondition(mission), Events = [ContentMessage.EncounterLaunched, 0, 0] },
        new() { Name = "Cnd_HasMsn", Create = static mission => new HasMissionCondition(mission), Events = [(int)ControllerMessage.Heartbeat, 0, 0] },
        new() { Name = "Cnd_HealthDec", Create = static mission => new HealthDecreasedCondition(mission), Events = [(int)ControllerMessage.Damage, 0, 0] },
        new() { Name = "Cnd_InSpace", Create = static mission => new InSpaceCondition(mission), Events = [(int)ControllerMessage.Heartbeat, 0, 0] },
        new() { Name = "Cnd_InTradelane", Create = static mission => new InTradelaneCondition(mission), Events = [(int)ControllerMessage.Heartbeat, 0, 0] },
        new() { Name = "Cnd_InZone", Create = static mission => new InZoneCondition(mission), Events = [(int)ControllerMessage.Heartbeat, 0, 0] },
        new() { Name = "Cnd_JumpgateAct", Create = static mission => new JumpgateActivatedCondition(mission), Events = [ContentMessage.JumpgateActivated, 0, 0] },
        new() { Name = "Cnd_JumpInComplete", Create = static mission => new JumpInCompleteCondition(mission), Events = [(int)ControllerMessage.JumpInComplete, 0, 0] },
        new() { Name = "Cnd_LaunchComplete", Create = static mission => new LaunchCompleteCondition(mission), Events = [(int)ControllerMessage.LaunchComplete, 0, 0] },
        new() { Name = "Cnd_LocEnter", Create = static mission => new LocationEnterCondition(mission), Events = [(int)ControllerMessage.LocationEnter, 0, 0] },
        new() { Name = "Cnd_LocExit", Create = static mission => new LocationExitCondition(mission), Events = [(int)ControllerMessage.LocationExit, 0, 0] },
        new() { Name = "Cnd_LootAcquired", Create = static mission => new LootAcquiredCondition(mission), Events = [(int)ControllerMessage.Tractored, 0, 0] },
        new() { Name = "Cnd_MsnResponse", Create = static mission => new MissionResponseCondition(mission), Events = [(int)ControllerMessage.MissionResponse, 0, 0] },
        new() { Name = "Cnd_NPCSystemEnter", Create = static mission => new NpcSystemEnterCondition(mission), Events = [ContentMessage.ShipSystemEnter, (int)ControllerMessage.Heartbeat, ContentMessage.NpcCreated] },
        new() { Name = "Cnd_NPCSystemExit", Create = static mission => new NpcSystemExitCondition(mission), Events = [ContentMessage.NpcSystemExit, 0, 0] },
        new() { Name = "Cnd_PlayerLaunch", Create = static mission => new PlayerLaunchCondition(mission), Events = [(int)ControllerMessage.PlayerLaunch, 0, 0] },
        new() { Name = "Cnd_PlayerManeuver", Create = static mission => new PlayerManeuverCondition(mission), Events = [(int)ControllerMessage.Maneuver, 0, 0] },
        new() { Name = "Cnd_PopUpDialog", Create = static mission => new PopUpDialogCondition(mission), Events = [(int)ControllerMessage.PopupDialog, 0, 0] },
        new() { Name = "Cnd_ProjHit", Create = static mission => new ProjectileHitCondition(mission), Events = [(int)ControllerMessage.Damage, 0, 0] },
        new() { Name = "Cnd_ProjHitShipToLbl", Create = static mission => new ProjectileHitShipToLabelCondition(mission), Events = [(int)ControllerMessage.Damage, 0, 0] },
        new() { Name = "Cnd_RTCDone", Create = static mission => new CutsceneDoneCondition(mission), Events = [(int)ControllerMessage.RtcDone, 0, 0] },
        new() { Name = "Cnd_RumorHeard", Create = static mission => new RumorHeardCondition(mission), Events = [ContentMessage.RumorHeard, 0, 0] },
        new() { Name = "Cnd_SpaceEnter", Create = static mission => new SpaceEnterCondition(mission), Events = [(int)ControllerMessage.PlayerLaunched, 0, 0] },
        new() { Name = "Cnd_SpaceExit", Create = static mission => new SpaceExitCondition(mission), Events = [(int)ControllerMessage.PlayerShipDestroyed, 0, 0] },
        new() { Name = "Cnd_SystemEnter", Create = static mission => new SystemEnterCondition(mission), Events = [(int)ControllerMessage.SystemEnter, 0, 0] },
        new() { Name = "Cnd_SystemExit", Create = static mission => new SystemExitCondition(mission), Events = [(int)ControllerMessage.SystemExit, 0, 0] },
        new() { Name = "Cnd_TetherBroke", Create = static mission => new TetherBrokeCondition(mission), Events = [ContentMessage.ShipTether, 0, 0] },
        new() { Name = "Cnd_Timer", Create = static mission => new TimerCondition(mission), Events = [(int)ControllerMessage.Heartbeat, 0, 0] },
        new() { Name = "Cnd_TLEntered", Create = static mission => new TradelaneEnteredCondition(mission), Events = [(int)ControllerMessage.TradelaneEnter, 0, 0] },
        new() { Name = "Cnd_TLExited", Create = static mission => new TradelaneExitedCondition(mission), Events = [(int)ControllerMessage.TradelaneLeave, 0, 0] },
        new() { Name = "Cnd_True", Create = static mission => new TrueCondition(mission), Events = [(int)ControllerMessage.Heartbeat, 0, 0] },
        new() { Name = "Cnd_WatchTrigger", Create = static mission => new WatchTriggerCondition(mission), Events = [(int)ControllerMessage.Heartbeat, 0, 0] },
        new() { Name = "Cnd_WatchVibe", Create = static mission => new WatchVibeCondition(mission), Events = [(int)ControllerMessage.Heartbeat, 0, 0] },
    ];

    internal static readonly ImmutableArray<ActionType> s_actionTypes =
    [
        new() { Name = "Act_ActTrig", Create = static mission => new ActivateTriggerAction(mission) },
        new() { Name = "Act_AddAmbient", Create = static mission => new AddAmbientAction(mission) },
        new() { Name = "Act_AddRTC", Create = static mission => new AddCutsceneAction(mission) },
        new() { Name = "Act_AdjAcct", Create = static mission => new AdjustAccountAction(mission) },
        new() { Name = "Act_AdjHealth", Create = static mission => new AdjustHealthAction(mission) },
        new() { Name = "Act_CallThorn", Create = static mission => new CallThornAction(mission) },
        new() { Name = "Act_ChangeState", Create = static mission => new ChangeStateAction(mission) },
        new() { Name = "Act_Cloak", Create = static mission => new CloakAction(mission) },
        new() { Name = "Act_DeactTrig", Create = static mission => new DeactivateTriggerAction(mission) },
        new() { Name = "Act_DebugMsg", Create = static mission => new DebugMessageAction(mission) },
        new() { Name = "Act_Destroy", Create = static mission => new DestroyAction(mission) },
        new() { Name = "Act_DisableEnc", Create = static mission => new DisableEncounterAction(mission) },
        new() { Name = "Act_DisableFriendlyFire", Create = static mission => new DisableFriendlyFireAction(mission) },
        new() { Name = "Act_DisableTradelane", Create = static mission => new DisableTradelaneAction(mission) },
        new() { Name = "Act_DockRequest", Create = static mission => new DockRequestAction(mission) },
        new() { Name = "Act_EnableEnc", Create = static mission => new EnableEncounterAction(mission) },
        new() { Name = "Act_EnableManeuver", Create = static mission => new EnableManeuverAction(mission) },
        new() { Name = "Act_EtherComm", Create = static mission => new EtherCommAction(mission) },
        new() { Name = "Act_ForceLand", Create = static mission => new ForceLandAction(mission) },
        new() { Name = "Act_GCSClamp", Create = static mission => new GcsClampAction(mission) },
        new() { Name = "Act_GiveMB", Create = static mission => new GiveMetaBehaviorAction(mission) },
        new() { Name = "Act_GiveNNObjs", Create = static mission => new GiveNeuroNetObjectivesAction(mission) },
        new() { Name = "Act_GiveObjList", Create = static mission => new GiveObjectiveListAction(mission) },
        new() { Name = "Act_HostileClamp", Create = static mission => new HostileClampAction(mission) },
        new() { Name = "Act_Invulnerable", Create = static mission => new InvulnerableAction(mission) },
        new() { Name = "Act_Jumper", Create = static mission => new JumperAction(mission) },
        new() { Name = "Act_LightFuse", Create = static mission => new LightFuseAction(mission) },
        new() { Name = "Act_LockDock", Create = static mission => new LockDockAction(mission) },
        new() { Name = "Act_LockManeuvers", Create = static mission => new LockManeuversAction(mission) },
        new() { Name = "Act_MarkObj", Create = static mission => new MarkObjectAction(mission) },
        new() { Name = "Act_MovePlayer", Create = static mission => new MovePlayerAction(mission) },
        new() { Name = "Act_NagClamp", Create = static mission => new NagClampAction(mission) },
        new() { Name = "Act_NagDistLeaving", Create = static mission => new NagDistanceLeavingAction(mission) },
        new() { Name = "Act_NagDistTowards", Create = static mission => new NagDistanceTowardsAction(mission) },
        new() { Name = "Act_NagGreet", Create = static mission => new NagGreetAction(mission) },
        new() { Name = "Act_NagOff", Create = static mission => new NagOffAction(mission) },
        new() { Name = "Act_NNPath", Create = static mission => new NeuroNetPathAction(mission) },
        new() { Name = "Act_NNIds", Create = static mission => new NeuroNetIdsAction(mission) },
        new() { Name = "Act_PlayerCanDock", Create = static mission => new PlayerCanDockAction(mission) },
        new() { Name = "Act_PlayerCanTradelane", Create = static mission => new PlayerCanTradelaneAction(mission) },
        new() { Name = "Act_PlayerEnemyClamp", Create = static mission => new PlayerEnemyClampAction(mission) },
        new() { Name = "Act_PlayerForm", Create = static mission => new PlayerFormationAction(mission) },
        new() { Name = "Act_PlayMusic", Create = static mission => new PlayMusicAction(mission) },
        new() { Name = "Act_PlayNN", Create = static mission => new PlayNeuroNetAction(mission) },
        new() { Name = "Act_PlaySoundEffect", Create = static mission => new PlaySoundEffectAction(mission) },
        new() { Name = "Act_PilotParams", Create = static mission => new PilotParametersAction(mission) },
        new() { Name = "Act_PobjIdle", Create = static mission => new PlayerObjectIdleAction(mission) },
        new() { Name = "Act_PopUpDialog", Create = static mission => new PopUpDialogAction(mission) },
        new() { Name = "Act_SetPriority", Create = static mission => new SetPriorityAction(mission) },
        new() { Name = "Act_RandomPop", Create = static mission => new RandomPopulationAction(mission) },
        new() { Name = "Act_RandomPopSphere", Create = static mission => new RandomPopulationSphereAction(mission) },
        new() { Name = "Act_RelocateForm", Create = static mission => new RelocateFormationAction(mission) },
        new() { Name = "Act_RelocateShip", Create = static mission => new RelocateShipAction(mission) },
        new() { Name = "Act_RemoveAmbient", Create = static mission => new RemoveAmbientAction(mission) },
        new() { Name = "Act_RemoveCargo", Create = static mission => new RemoveCargoAction(mission) },
        new() { Name = "Act_RemoveRTC", Create = static mission => new RemoveCutsceneAction(mission) },
        new() { Name = "Act_RepChangeRequest", Create = static mission => new ReputationChangeRequestAction(mission) },
        new() { Name = "Act_RevertCam", Create = static mission => new RevertCameraAction(mission) },
        new() { Name = "Act_RpopAttClamp", Create = static mission => new RandomPopulationAttackClampAction(mission) },
        new() { Name = "Act_RpopTLAttacksEnabled", Create = static mission => new RandomPopulationTradelaneAttacksAction(mission) },
        new() { Name = "Act_Save", Create = static mission => new SaveAction(mission) },
        new() { Name = "Act_SendComm", Create = static mission => new SendCommAction(mission) },
        new() { Name = "Act_SetFlee", Create = static mission => new SetFleeAction(mission) },
        new() { Name = "Act_SetInitialPlayerPos", Create = static mission => new SetInitialPlayerPositionAction(mission) },
        new() { Name = "Act_SetLifeTime", Create = static mission => new SetLifetimeAction(mission) },
        new() { Name = "Act_SetNNHidden", Create = static mission => new SetNeuroNetHiddenAction(mission) },
        new() { Name = "Act_SetNNObj", Create = static mission => new SetNeuroNetObjectiveAction(mission) },
        new() { Name = "Act_SetNNState", Create = static mission => new SetNeuroNetStateAction(mission) },
        new() { Name = "Act_SetOffer", Create = static mission => new SetOfferAction(mission) },
        new() { Name = "Act_SetOrient", Create = static mission => new SetOrientationAction(mission) },
        new() { Name = "Act_SetRep", Create = static mission => new SetReputationAction(mission) },
        new() { Name = "Act_SetShipAndLoadout", Create = static mission => new SetShipAndLoadoutAction(mission) },
        new() { Name = "Act_SetTitle", Create = static mission => new SetTitleAction(mission) },
        new() { Name = "Act_SetVibe", Create = static mission => new SetVibeAction(mission) },
        new() { Name = "Act_SetVibeLbl", Create = static mission => new SetVibeLabelAction(mission) },
        new() { Name = "Act_SetVibeLblToShip", Create = static mission => new SetVibeLabelToShipAction(mission) },
        new() { Name = "Act_SetVibeShipToLbl", Create = static mission => new SetVibeShipToLabelAction(mission) },
        new() { Name = "Act_SetVibeOfferBaseHack", Create = static mission => new SetVibeOfferBaseHackAction(mission) },
        new() { Name = "Act_SpawnFormation", Create = static mission => new SpawnFormationAction(mission) },
        new() { Name = "Act_SpawnLoot", Create = static mission => new SpawnLootAction(mission) },
        new() { Name = "Act_SpawnShip", Create = static mission => new SpawnShipAction(mission) },
        new() { Name = "Act_SpawnShipRel", Create = static mission => new SpawnShipRelativeAction(mission) },
        new() { Name = "Act_SpawnSolar", Create = static mission => new SpawnSolarAction(mission) },
        new() { Name = "Act_StartDialog", Create = static mission => new StartDialogAction(mission) },
        new() { Name = "Act_StaticCam", Create = static mission => new StaticCameraAction(mission) },
    ];
}
