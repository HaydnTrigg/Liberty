use crate::common::IdString;
use crate::content::messages::EncounterLaunchedMessage;
use crate::content::messages::JumpgateActivatedMessage;
use crate::content::messages::NpcCreatedMessage;
use crate::content::messages::NpcSystemExitMessage;
use crate::content::messages::RumorHeardMessage;
use crate::content::messages::ShipSystemEnterMessage;
use crate::content::messages::ShipTetherMessage;
use crate::content::mission_scripts::ActionType;
use crate::content::mission_scripts::ActivateTriggerAction;
use crate::content::mission_scripts::AddAmbientAction;
use crate::content::mission_scripts::AddCutsceneAction;
use crate::content::mission_scripts::AdjustAccountAction;
use crate::content::mission_scripts::AdjustHealthAction;
use crate::content::mission_scripts::BaseEnterCondition;
use crate::content::mission_scripts::BaseExitCondition;
use crate::content::mission_scripts::CallThornAction;
use crate::content::mission_scripts::CargoScannedCondition;
use crate::content::mission_scripts::ChangeStateAction;
use crate::content::mission_scripts::CharacterSelectCondition;
use crate::content::mission_scripts::CloakAction;
use crate::content::mission_scripts::CommCompleteCondition;
use crate::content::mission_scripts::CompareToPlaneCondition;
use crate::content::mission_scripts::ConditionType;
use crate::content::mission_scripts::CutsceneDoneCondition;
use crate::content::mission_scripts::DeactivateTriggerAction;
use crate::content::mission_scripts::DebugMessageAction;
use crate::content::mission_scripts::DestroyAction;
use crate::content::mission_scripts::DestroyedCondition;
use crate::content::mission_scripts::DisableEncounterAction;
use crate::content::mission_scripts::DisableFriendlyFireAction;
use crate::content::mission_scripts::DisableTradelaneAction;
use crate::content::mission_scripts::DistanceCircleCondition;
use crate::content::mission_scripts::DistanceToPositionCondition;
use crate::content::mission_scripts::DistanceToPositionLabelCondition;
use crate::content::mission_scripts::DistanceToShipCondition;
use crate::content::mission_scripts::DockRequestAction;
use crate::content::mission_scripts::EnableEncounterAction;
use crate::content::mission_scripts::EnableManeuverAction;
use crate::content::mission_scripts::EncounterLaunchedCondition;
use crate::content::mission_scripts::EtherCommAction;
use crate::content::mission_scripts::ForceLandAction;
use crate::content::mission_scripts::GcsClampAction;
use crate::content::mission_scripts::GiveMetaBehaviorAction;
use crate::content::mission_scripts::GiveNeuroNetObjectivesAction;
use crate::content::mission_scripts::GiveObjectiveListAction;
use crate::content::mission_scripts::HasMissionCondition;
use crate::content::mission_scripts::HealthDecreasedCondition;
use crate::content::mission_scripts::HostileClampAction;
use crate::content::mission_scripts::InSpaceCondition;
use crate::content::mission_scripts::InTradelaneCondition;
use crate::content::mission_scripts::InZoneCondition;
use crate::content::mission_scripts::InvulnerableAction;
use crate::content::mission_scripts::JumpInCompleteCondition;
use crate::content::mission_scripts::JumperAction;
use crate::content::mission_scripts::JumpgateActivatedCondition;
use crate::content::mission_scripts::LaunchCompleteCondition;
use crate::content::mission_scripts::LightFuseAction;
use crate::content::mission_scripts::LocationEnterCondition;
use crate::content::mission_scripts::LocationExitCondition;
use crate::content::mission_scripts::LockDockAction;
use crate::content::mission_scripts::LockManeuversAction;
use crate::content::mission_scripts::LootAcquiredCondition;
use crate::content::mission_scripts::MarkObjectAction;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::MissionResponseCondition;
use crate::content::mission_scripts::MissionTriggerState;
use crate::content::mission_scripts::MovePlayerAction;
use crate::content::mission_scripts::NagClampAction;
use crate::content::mission_scripts::NagDistanceLeavingAction;
use crate::content::mission_scripts::NagDistanceTowardsAction;
use crate::content::mission_scripts::NagGreetAction;
use crate::content::mission_scripts::NagOffAction;
use crate::content::mission_scripts::NeuroNetIdsAction;
use crate::content::mission_scripts::NeuroNetPathAction;
use crate::content::mission_scripts::NpcSystemEnterCondition;
use crate::content::mission_scripts::NpcSystemExitCondition;
use crate::content::mission_scripts::PilotParametersAction;
use crate::content::mission_scripts::PlayMusicAction;
use crate::content::mission_scripts::PlayNeuroNetAction;
use crate::content::mission_scripts::PlaySoundEffectAction;
use crate::content::mission_scripts::PlayerCanDockAction;
use crate::content::mission_scripts::PlayerCanTradelaneAction;
use crate::content::mission_scripts::PlayerEnemyClampAction;
use crate::content::mission_scripts::PlayerFormationAction;
use crate::content::mission_scripts::PlayerLaunchCondition;
use crate::content::mission_scripts::PlayerManeuverCondition;
use crate::content::mission_scripts::PlayerObjectIdleAction;
use crate::content::mission_scripts::PopUpDialogAction;
use crate::content::mission_scripts::PopUpDialogCondition;
use crate::content::mission_scripts::ProjectileHitCondition;
use crate::content::mission_scripts::ProjectileHitShipToLabelCondition;
use crate::content::mission_scripts::RandomPopulationAction;
use crate::content::mission_scripts::RandomPopulationAttackClampAction;
use crate::content::mission_scripts::RandomPopulationSphereAction;
use crate::content::mission_scripts::RandomPopulationTradelaneAttacksAction;
use crate::content::mission_scripts::RelocateFormationAction;
use crate::content::mission_scripts::RelocateShipAction;
use crate::content::mission_scripts::RemoveAmbientAction;
use crate::content::mission_scripts::RemoveCargoAction;
use crate::content::mission_scripts::RemoveCutsceneAction;
use crate::content::mission_scripts::ReputationChangeRequestAction;
use crate::content::mission_scripts::RevertCameraAction;
use crate::content::mission_scripts::RumorHeardCondition;
use crate::content::mission_scripts::SaveAction;
use crate::content::mission_scripts::SendCommAction;
use crate::content::mission_scripts::SetFleeAction;
use crate::content::mission_scripts::SetInitialPlayerPositionAction;
use crate::content::mission_scripts::SetLifetimeAction;
use crate::content::mission_scripts::SetNeuroNetHiddenAction;
use crate::content::mission_scripts::SetNeuroNetObjectiveAction;
use crate::content::mission_scripts::SetNeuroNetStateAction;
use crate::content::mission_scripts::SetOfferAction;
use crate::content::mission_scripts::SetOrientationAction;
use crate::content::mission_scripts::SetPriorityAction;
use crate::content::mission_scripts::SetReputationAction;
use crate::content::mission_scripts::SetShipAndLoadoutAction;
use crate::content::mission_scripts::SetTitleAction;
use crate::content::mission_scripts::SetVibeAction;
use crate::content::mission_scripts::SetVibeLabelAction;
use crate::content::mission_scripts::SetVibeLabelToShipAction;
use crate::content::mission_scripts::SetVibeOfferBaseHackAction;
use crate::content::mission_scripts::SetVibeShipToLabelAction;
use crate::content::mission_scripts::SpaceEnterCondition;
use crate::content::mission_scripts::SpaceExitCondition;
use crate::content::mission_scripts::SpawnFormationAction;
use crate::content::mission_scripts::SpawnLootAction;
use crate::content::mission_scripts::SpawnShipAction;
use crate::content::mission_scripts::SpawnShipRelativeAction;
use crate::content::mission_scripts::SpawnSolarAction;
use crate::content::mission_scripts::StartDialogAction;
use crate::content::mission_scripts::StaticCameraAction;
use crate::content::mission_scripts::SystemEnterCondition;
use crate::content::mission_scripts::SystemExitCondition;
use crate::content::mission_scripts::TetherBrokeCondition;
use crate::content::mission_scripts::TimerCondition;
use crate::content::mission_scripts::TradelaneEnteredCondition;
use crate::content::mission_scripts::TradelaneExitedCondition;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerCondition;
use crate::content::mission_scripts::TrueCondition;
use crate::content::mission_scripts::WatchTriggerCondition;
use crate::content::mission_scripts::WatchVibeCondition;
use crate::server::ControllerMessage;
use crate::server::messages::BaseEnterMessage;
use crate::server::messages::BaseExitMessage;
use crate::server::messages::CommCompleteMessage;
use crate::server::messages::DamageMessage;
use crate::server::messages::GameflowObjectSelectedMessage;
use crate::server::messages::HeartbeatMessage;
use crate::server::messages::JumpInCompleteMessage;
use crate::server::messages::LaunchCompleteMessage;
use crate::server::messages::LocationEnterMessage;
use crate::server::messages::LocationExitMessage;
use crate::server::messages::ManeuverMessage;
use crate::server::messages::MissionResponseMessage;
use crate::server::messages::ObjectDestroyedMessage;
use crate::server::messages::PlayerLaunchMessage;
use crate::server::messages::PlayerLaunchedMessage;
use crate::server::messages::PopUpDialogMessage;
use crate::server::messages::RtcDoneMessage;
use crate::server::messages::ScanCargoMessage;
use crate::server::messages::ShipDestroyedMessage;
use crate::server::messages::SystemEnterMessage;
use crate::server::messages::SystemExitMessage;
use crate::server::messages::TractoredMessage;
use crate::server::messages::TradelaneEnterMessage;
use crate::server::messages::TradelaneLeaveMessage;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::any::TypeId;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static MISSION_TRIGGER_CONDITION_TYPES: RefCell<Vec<Rc<ConditionType>>> = RefCell::new(initial_condition_types());
    static MISSION_TRIGGER_ACTION_TYPES: RefCell<Vec<Rc<ActionType>>> = RefCell::new(initial_action_types());
}

#[derive(Default)]
pub struct MissionTrigger {
    pub this: Weak<Self>,
    pub state: Cell<MissionTriggerState>,
    pub condition: RefCell<Option<Rc<dyn TriggerCondition>>>,
    pub actions: RefCell<Vec<Rc<dyn TriggerAction>>>,
    pub mission: Option<Weak<dyn MissionBase>>,
    pub events: RefCell<Vec<TypeId>>,
    pub repeatable: Cell<bool>,
    pub id: IdString,
}

impl MissionTrigger {
    pub fn with_condition_types<R>(f: impl FnOnce(&RefCell<Vec<Rc<ConditionType>>>) -> R) -> R {
        MISSION_TRIGGER_CONDITION_TYPES.with(f)
    }
    pub fn with_action_types<R>(f: impl FnOnce(&RefCell<Vec<Rc<ActionType>>>) -> R) -> R {
        MISSION_TRIGGER_ACTION_TYPES.with(f)
    }
    pub fn new(mission: Rc<dyn MissionBase>, id: IdString) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            state: Cell::new(MissionTriggerState::Inactive),
            condition: RefCell::new(None),
            actions: RefCell::new(Vec::new()),
            mission: Some(Rc::downgrade(&mission)),
            events: RefCell::new(Vec::new()),
            repeatable: Cell::new(false),
            id,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn mission(&self) -> Rc<dyn MissionBase> {
        self.mission
            .as_ref()
            .and_then(Weak::upgrade)
            .expect("The trigger's mission is gone.")
    }
    pub fn required_condition(&self) -> Rc<dyn TriggerCondition> {
        self.condition
            .borrow()
            .clone()
            .expect("The trigger has no condition.")
    }
    pub fn read(&self, ini: &mut IniReader) {
        let condition_types = Self::with_condition_types(|types| types.borrow().clone());
        let action_types = Self::with_action_types(|types| types.borrow().clone());
        while ini.read_value() {
            let mut known = false;
            for r#type in &condition_types {
                if ini.is_value(&r#type.name) {
                    let old = self.condition.borrow().clone();
                    if let Some(old) = old {
                        old.delete();
                    }
                    self.events.borrow_mut().clear();
                    let condition = (r#type.create)(&self.mission());
                    *self.condition.borrow_mut() = Some(condition.clone());
                    condition.read(ini);
                    self.events
                        .borrow_mut()
                        .extend(r#type.events.iter().copied());
                    known = true;
                    break;
                }
            }
            if known {
                continue;
            }
            for r#type in &action_types {
                if ini.is_value(&r#type.name) {
                    let action = (r#type.create)(&self.mission());
                    action.read(ini);
                    self.actions.borrow_mut().push(action.clone());
                    action.set_trigger(self.id);
                    known = true;
                    break;
                }
            }
            if known {
                continue;
            }
            if ini.is_value("InitState") {
                let value = ini.get_string(0);
                if eq_ignore_case("ACTIVE", &value) {
                    self.state.set(MissionTriggerState::Active);
                } else if eq_ignore_case("INACTIVE", &value) {
                    self.state.set(MissionTriggerState::Inactive);
                } else if eq_ignore_case("COMPLETE", &value) {
                    self.state.set(MissionTriggerState::Complete);
                }
            } else if ini.is_value("repeatable") && ini.get_bool(0) {
                self.repeatable.set(true);
            }
        }
    }
    pub fn fire(&self, message: &Rc<dyn ControllerMessage>) {
        if self.state.get() == MissionTriggerState::Active
            && self.required_condition().test(Some(message))
        {
            self.state.set(MissionTriggerState::Complete);
            let actions = self.actions.borrow().clone();
            for action in actions {
                action.execute();
            }
            if self.repeatable.get() {
                self.activate();
            }
        }
    }
    pub fn save(&self, file: &mut String) {
        self.required_condition().save(file);
    }
    pub fn delete_parts(&self) {
        let condition = self.condition.borrow().clone();
        if let Some(condition) = condition {
            condition.delete();
        }
        let actions = self.actions.borrow().clone();
        for action in actions {
            action.delete();
        }
    }
    pub fn activate(&self) {
        self.state.set(MissionTriggerState::Active);
        let condition = self.condition.borrow().clone();
        if let Some(condition) = condition {
            condition.activate();
        }
    }
}

fn initial_condition_types() -> Vec<Rc<ConditionType>> {
    vec![
        ConditionType::new_type(
            "Cnd_BaseEnter",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    BaseEnterCondition::new(mission)
                },
            ),
            vec![TypeId::of::<BaseEnterMessage>()],
        ),
        ConditionType::new_type(
            "Cnd_BaseExit",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    BaseExitCondition::new(mission)
                },
            ),
            vec![TypeId::of::<BaseExitMessage>()],
        ),
        ConditionType::new_type(
            "Cnd_CargoScanned",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    CargoScannedCondition::new(mission)
                },
            ),
            vec![TypeId::of::<ScanCargoMessage>()],
        ),
        ConditionType::new_type(
            "Cnd_CharSelect",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    CharacterSelectCondition::new(mission)
                },
            ),
            vec![TypeId::of::<GameflowObjectSelectedMessage>()],
        ),
        ConditionType::new_type(
            "Cnd_CommComplete",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    CommCompleteCondition::new(mission)
                },
            ),
            vec![TypeId::of::<CommCompleteMessage>()],
        ),
        ConditionType::new_type(
            "Cnd_CmpToPlane",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    CompareToPlaneCondition::new(mission)
                },
            ),
            vec![TypeId::of::<HeartbeatMessage>()],
        ),
        ConditionType::new_type(
            "Cnd_Destroyed",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    DestroyedCondition::new(mission)
                },
            ),
            vec![TypeId::of::<ObjectDestroyedMessage>()],
        ),
        ConditionType::new_type(
            "Cnd_DistCircle",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    DistanceCircleCondition::new(mission)
                },
            ),
            vec![TypeId::of::<HeartbeatMessage>()],
        ),
        ConditionType::new_type(
            "Cnd_DistShip",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    DistanceToShipCondition::new(mission)
                },
            ),
            vec![TypeId::of::<HeartbeatMessage>()],
        ),
        ConditionType::new_type(
            "Cnd_DistVec",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    DistanceToPositionCondition::new(mission)
                },
            ),
            vec![TypeId::of::<HeartbeatMessage>()],
        ),
        ConditionType::new_type(
            "Cnd_DistVecLbl",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    DistanceToPositionLabelCondition::new(mission)
                },
            ),
            vec![TypeId::of::<HeartbeatMessage>()],
        ),
        ConditionType::new_type(
            "Cnd_EncLaunched",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    EncounterLaunchedCondition::new(mission)
                },
            ),
            vec![TypeId::of::<EncounterLaunchedMessage>()],
        ),
        ConditionType::new_type(
            "Cnd_HasMsn",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    HasMissionCondition::new(mission)
                },
            ),
            vec![TypeId::of::<HeartbeatMessage>()],
        ),
        ConditionType::new_type(
            "Cnd_HealthDec",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    HealthDecreasedCondition::new(mission)
                },
            ),
            vec![TypeId::of::<DamageMessage>()],
        ),
        ConditionType::new_type(
            "Cnd_InSpace",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    InSpaceCondition::new(mission)
                },
            ),
            vec![TypeId::of::<HeartbeatMessage>()],
        ),
        ConditionType::new_type(
            "Cnd_InTradelane",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    InTradelaneCondition::new(mission)
                },
            ),
            vec![TypeId::of::<HeartbeatMessage>()],
        ),
        ConditionType::new_type(
            "Cnd_InZone",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    InZoneCondition::new(mission)
                },
            ),
            vec![TypeId::of::<HeartbeatMessage>()],
        ),
        ConditionType::new_type(
            "Cnd_JumpgateAct",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    JumpgateActivatedCondition::new(mission)
                },
            ),
            vec![TypeId::of::<JumpgateActivatedMessage>()],
        ),
        ConditionType::new_type(
            "Cnd_JumpInComplete",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    JumpInCompleteCondition::new(mission)
                },
            ),
            vec![TypeId::of::<JumpInCompleteMessage>()],
        ),
        ConditionType::new_type(
            "Cnd_LaunchComplete",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    LaunchCompleteCondition::new(mission)
                },
            ),
            vec![TypeId::of::<LaunchCompleteMessage>()],
        ),
        ConditionType::new_type(
            "Cnd_LocEnter",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    LocationEnterCondition::new(mission)
                },
            ),
            vec![TypeId::of::<LocationEnterMessage>()],
        ),
        ConditionType::new_type(
            "Cnd_LocExit",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    LocationExitCondition::new(mission)
                },
            ),
            vec![TypeId::of::<LocationExitMessage>()],
        ),
        ConditionType::new_type(
            "Cnd_LootAcquired",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    LootAcquiredCondition::new(mission)
                },
            ),
            vec![TypeId::of::<TractoredMessage>()],
        ),
        ConditionType::new_type(
            "Cnd_MsnResponse",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    MissionResponseCondition::new(mission)
                },
            ),
            vec![TypeId::of::<MissionResponseMessage>()],
        ),
        ConditionType::new_type(
            "Cnd_NPCSystemEnter",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    NpcSystemEnterCondition::new(mission)
                },
            ),
            vec![
                TypeId::of::<ShipSystemEnterMessage>(),
                TypeId::of::<HeartbeatMessage>(),
                TypeId::of::<NpcCreatedMessage>(),
            ],
        ),
        ConditionType::new_type(
            "Cnd_NPCSystemExit",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    NpcSystemExitCondition::new(mission)
                },
            ),
            vec![TypeId::of::<NpcSystemExitMessage>()],
        ),
        ConditionType::new_type(
            "Cnd_PlayerLaunch",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    PlayerLaunchCondition::new(mission)
                },
            ),
            vec![TypeId::of::<PlayerLaunchMessage>()],
        ),
        ConditionType::new_type(
            "Cnd_PlayerManeuver",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    PlayerManeuverCondition::new(mission)
                },
            ),
            vec![TypeId::of::<ManeuverMessage>()],
        ),
        ConditionType::new_type(
            "Cnd_PopUpDialog",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    PopUpDialogCondition::new(mission)
                },
            ),
            vec![TypeId::of::<PopUpDialogMessage>()],
        ),
        ConditionType::new_type(
            "Cnd_ProjHit",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    ProjectileHitCondition::new(mission)
                },
            ),
            vec![TypeId::of::<DamageMessage>()],
        ),
        ConditionType::new_type(
            "Cnd_ProjHitShipToLbl",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    ProjectileHitShipToLabelCondition::new(mission)
                },
            ),
            vec![TypeId::of::<DamageMessage>()],
        ),
        ConditionType::new_type(
            "Cnd_RTCDone",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    CutsceneDoneCondition::new(mission)
                },
            ),
            vec![TypeId::of::<RtcDoneMessage>()],
        ),
        ConditionType::new_type(
            "Cnd_RumorHeard",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    RumorHeardCondition::new(mission)
                },
            ),
            vec![TypeId::of::<RumorHeardMessage>()],
        ),
        ConditionType::new_type(
            "Cnd_SpaceEnter",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    SpaceEnterCondition::new(mission)
                },
            ),
            vec![TypeId::of::<PlayerLaunchedMessage>()],
        ),
        ConditionType::new_type(
            "Cnd_SpaceExit",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    SpaceExitCondition::new(mission)
                },
            ),
            vec![TypeId::of::<ShipDestroyedMessage>()],
        ),
        ConditionType::new_type(
            "Cnd_SystemEnter",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    SystemEnterCondition::new(mission)
                },
            ),
            vec![TypeId::of::<SystemEnterMessage>()],
        ),
        ConditionType::new_type(
            "Cnd_SystemExit",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    SystemExitCondition::new(mission)
                },
            ),
            vec![TypeId::of::<SystemExitMessage>()],
        ),
        ConditionType::new_type(
            "Cnd_TetherBroke",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    TetherBrokeCondition::new(mission)
                },
            ),
            vec![TypeId::of::<ShipTetherMessage>()],
        ),
        ConditionType::new_type(
            "Cnd_Timer",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    TimerCondition::new(mission)
                },
            ),
            vec![TypeId::of::<HeartbeatMessage>()],
        ),
        ConditionType::new_type(
            "Cnd_TLEntered",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    TradelaneEnteredCondition::new(mission)
                },
            ),
            vec![TypeId::of::<TradelaneEnterMessage>()],
        ),
        ConditionType::new_type(
            "Cnd_TLExited",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    TradelaneExitedCondition::new(mission)
                },
            ),
            vec![TypeId::of::<TradelaneLeaveMessage>()],
        ),
        ConditionType::new_type(
            "Cnd_True",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    TrueCondition::new(mission)
                },
            ),
            vec![TypeId::of::<HeartbeatMessage>()],
        ),
        ConditionType::new_type(
            "Cnd_WatchTrigger",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    WatchTriggerCondition::new(mission)
                },
            ),
            vec![TypeId::of::<HeartbeatMessage>()],
        ),
        ConditionType::new_type(
            "Cnd_WatchVibe",
            Rc::new(
                |mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerCondition> {
                    WatchVibeCondition::new(mission)
                },
            ),
            vec![TypeId::of::<HeartbeatMessage>()],
        ),
    ]
}

fn initial_action_types() -> Vec<Rc<ActionType>> {
    vec![
        ActionType::new_type(
            "Act_ActTrig",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                ActivateTriggerAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_AddAmbient",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                AddAmbientAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_AddRTC",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                AddCutsceneAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_AdjAcct",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                AdjustAccountAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_AdjHealth",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                AdjustHealthAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_CallThorn",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                CallThornAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_ChangeState",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                ChangeStateAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_Cloak",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                CloakAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_DeactTrig",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                DeactivateTriggerAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_DebugMsg",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                DebugMessageAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_Destroy",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                DestroyAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_DisableEnc",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                DisableEncounterAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_DisableFriendlyFire",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                DisableFriendlyFireAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_DisableTradelane",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                DisableTradelaneAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_DockRequest",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                DockRequestAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_EnableEnc",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                EnableEncounterAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_EnableManeuver",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                EnableManeuverAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_EtherComm",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                EtherCommAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_ForceLand",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                ForceLandAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_GCSClamp",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                GcsClampAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_GiveMB",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                GiveMetaBehaviorAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_GiveNNObjs",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                GiveNeuroNetObjectivesAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_GiveObjList",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                GiveObjectiveListAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_HostileClamp",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                HostileClampAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_Invulnerable",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                InvulnerableAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_Jumper",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                JumperAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_LightFuse",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                LightFuseAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_LockDock",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                LockDockAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_LockManeuvers",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                LockManeuversAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_MarkObj",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                MarkObjectAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_MovePlayer",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                MovePlayerAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_NagClamp",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                NagClampAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_NagDistLeaving",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                NagDistanceLeavingAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_NagDistTowards",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                NagDistanceTowardsAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_NagGreet",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                NagGreetAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_NagOff",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                NagOffAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_NNPath",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                NeuroNetPathAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_NNIds",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                NeuroNetIdsAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_PlayerCanDock",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                PlayerCanDockAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_PlayerCanTradelane",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                PlayerCanTradelaneAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_PlayerEnemyClamp",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                PlayerEnemyClampAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_PlayerForm",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                PlayerFormationAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_PlayMusic",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                PlayMusicAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_PlayNN",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                PlayNeuroNetAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_PlaySoundEffect",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                PlaySoundEffectAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_PilotParams",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                PilotParametersAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_PobjIdle",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                PlayerObjectIdleAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_PopUpDialog",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                PopUpDialogAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_SetPriority",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                SetPriorityAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_RandomPop",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                RandomPopulationAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_RandomPopSphere",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                RandomPopulationSphereAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_RelocateForm",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                RelocateFormationAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_RelocateShip",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                RelocateShipAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_RemoveAmbient",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                RemoveAmbientAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_RemoveCargo",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                RemoveCargoAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_RemoveRTC",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                RemoveCutsceneAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_RepChangeRequest",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                ReputationChangeRequestAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_RevertCam",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                RevertCameraAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_RpopAttClamp",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                RandomPopulationAttackClampAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_RpopTLAttacksEnabled",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                RandomPopulationTradelaneAttacksAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_Save",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                SaveAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_SendComm",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                SendCommAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_SetFlee",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                SetFleeAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_SetInitialPlayerPos",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                SetInitialPlayerPositionAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_SetLifeTime",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                SetLifetimeAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_SetNNHidden",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                SetNeuroNetHiddenAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_SetNNObj",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                SetNeuroNetObjectiveAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_SetNNState",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                SetNeuroNetStateAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_SetOffer",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                SetOfferAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_SetOrient",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                SetOrientationAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_SetRep",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                SetReputationAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_SetShipAndLoadout",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                SetShipAndLoadoutAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_SetTitle",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                SetTitleAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_SetVibe",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                SetVibeAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_SetVibeLbl",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                SetVibeLabelAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_SetVibeLblToShip",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                SetVibeLabelToShipAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_SetVibeShipToLbl",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                SetVibeShipToLabelAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_SetVibeOfferBaseHack",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                SetVibeOfferBaseHackAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_SpawnFormation",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                SpawnFormationAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_SpawnLoot",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                SpawnLootAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_SpawnShip",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                SpawnShipAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_SpawnShipRel",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                SpawnShipRelativeAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_SpawnSolar",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                SpawnSolarAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_StartDialog",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                StartDialogAction::new(mission)
            }),
        ),
        ActionType::new_type(
            "Act_StaticCam",
            Rc::new(|mission: &Rc<dyn MissionBase>| -> Rc<dyn TriggerAction> {
                StaticCameraAction::new(mission)
            }),
        ),
    ]
}
