use crate::common::ArchetypeId;
use crate::common::BaseId;
use crate::common::FormattedStringIds;
use crate::common::IdString;
use crate::common::NicknameId;
use crate::common::ObjectId;
use crate::common::ObjectType;
use crate::common::SystemId;
use crate::common::ai::CombatState;
use crate::common::ai::FleeDestinationType;
use crate::common::ai::NpcCreationType;
use crate::content::BehaviorLine;
use crate::content::ContentModule;
use crate::content::ControlledObject;
use crate::content::ControlledObjectBase;
use crate::content::CountedReference;
use crate::content::GameSupport;
use crate::content::NpcDirectives;
use crate::content::NpcDirectivesBase;
use crate::content::NpcDirectivesInfo;
use crate::content::NpcReputation;
use crate::content::NpcShipInfo;
use crate::content::ObjectIds;
use crate::content::comms::GcsLineParts;
use crate::content::directives::NpcDirectiveBase;
use crate::content::directives::NpcDirectiveType;
use crate::content::directives::NpcFollowObjectDirective;
use crate::content::directives::NpcGuideDirective;
use crate::content::directives::NpcGuideShipDirective;
use crate::content::directives::npc_goto_directive_of;
use crate::content::messages::CombatDriftMessage;
use crate::content::messages::CombatStateMessage;
use crate::content::messages::FleeMessage;
use crate::content::messages::InsightsMessage;
use crate::content::messages::NpcSystemExitMessage;
use crate::content::messages::ShipTargetMessage;
use crate::content::messages::ShipTetherMessage;
use crate::content::meta_behaviors::MetaBehavior;
use crate::content::meta_behaviors::MetaBehaviorBase;
use crate::content::meta_behaviors::MetaBehaviorInfo;
use crate::content::meta_behaviors::MetaBehaviorType;
use crate::content::players::ContentPlayer;
use crate::content::random_missions::FactionProperties;
use crate::content::space::NpcGroups;
use crate::content::systems::SystemInfo;
use crate::server::ControllerMessage;
use crate::server::Controllers;
use crate::server::DestroyType;
use crate::server::GameApi;
use crate::server::Reputations;
use crate::server::ShipAi;
use crate::server::ShipAiCancelDirective;
use crate::server::ShipAiDirectivePriority;
use crate::server::ShipAiIContentCallback;
use crate::server::ShipAiIContentCallbackFleeReason;
use crate::server::ShipAiIContentCallbackLeadProgressType;
use crate::server::ShipAiIContentCallbackTetherStatusType;
use crate::server::ShipAiIDirectiveCallback;
use crate::server::ShipAiOperation;
use crate::server::ShipAiPersonality;
use crate::server::ShipAiPersonalityJobSettings;
use crate::server::ShipAiSetPersonalityParameters;
use crate::server::StateGraphs;
use crate::server::StateGraphsGraphType;
use crate::server::space::CommSpeaker;
use crate::server::space::SpaceObjects;
use crate::server::space::SpaceObjectsCargoDescription;
use crate::server::space::SpaceObjectsShipInfo;
use glam::{Mat3, Vec3};
use liberty_platform::FloatConversion;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static NPC_SHIP_BEHAVIOR_LINES: RefCell<Vec<String>> = RefCell::new(
        [
            "bc_enter_dist_follow",
            "bc_exit_dist_follow",
            "bc_enter_near_teth",
            "bc_enter_far_teth",
            "bc_exit_far_teth",
            "bc_goto_pos",
            "bc_goto_flat",
            "bc_goto_neg",
            "bc_follow_pos_app_off",
            "bc_follow_flat",
            "bc_follow_neg",
            "bc_giving_up",
        ]
        .iter()
        .map(|line| line.to_string())
        .collect(),
    );
}

pub struct NpcShip {
    pub this: Weak<Self>,
    pub base: NpcDirectivesBase,
    pub behavior: Rc<CountedReference<dyn MetaBehavior>>,
    pub labels: RefCell<Vec<u32>>,
    pub flee_mode: Cell<FleeDestinationType>,
    pub flee_distance: Cell<f32>,
    pub flee_position: Cell<Vec3>,
    pub flee_object: Cell<ObjectId>,
    pub hailed_by: RefCell<Option<Rc<ContentPlayer>>>,
    pub hail_time: Cell<f64>,
    pub quiet: Cell<bool>,
    pub creation_type: NpcCreationType,
    pub report_countdown: Cell<i32>,
    pub despawn_time: Cell<f32>,
    pub despawn_timer: Cell<f32>,
    pub pilot: IdString,
    pub personality: Rc<ShipAiPersonality>,
}

impl NpcShip {
    pub const REPORT_COUNTDOWN_START: i32 = 5;
    fn with_behavior_lines<R>(f: impl FnOnce(&RefCell<Vec<String>>) -> R) -> R {
        NPC_SHIP_BEHAVIOR_LINES.with(f)
    }
    pub fn new(info: &Rc<NpcShipInfo>) -> Rc<Self> {
        let directives_info: Rc<dyn NpcDirectivesInfo> = info.clone();
        let this_ship = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: NpcDirectivesBase::new(&directives_info),
            behavior: CountedReference::new(),
            labels: RefCell::new(Vec::new()),
            flee_mode: Cell::new(FleeDestinationType::default()),
            flee_distance: Cell::new(0.0),
            flee_position: Cell::new(Vec3::default()),
            flee_object: Cell::new(ObjectId::default()),
            hailed_by: RefCell::new(None),
            hail_time: Cell::new(-1.0),
            quiet: Cell::new(false),
            creation_type: info.creation_type.get(),
            report_countdown: Cell::new(Self::REPORT_COUNTDOWN_START),
            despawn_time: Cell::new(info.despawn_time.get()),
            despawn_timer: Cell::new(info.despawn_timer.get()),
            pilot: IdString::new(),
            personality: ShipAiPersonality::new(),
        });
        this_ship.construct(info);
        this_ship
    }
    fn construct(&self, info: &Rc<NpcShipInfo>) {
        let info_object = &info.base.base;
        info_object.reputation.required().add_reference();

        let ship = SpaceObjectsShipInfo::new();
        ship.loadout.set(info.loadout.get());
        ship.archetype_id.set(self.base.ship_archetype);
        ship.hit_points.set(info_object.hit_points.get());
        ship.system.set(self.required_system().get_id());
        ship.position.set(info.position.get());
        ship.orientation.set(info.orientation.get());
        ship.velocity.set(Vec3::new(0.0, 0.0, 0.0));
        ship.angular_velocity.set(ship.velocity.get());
        ship.controller.set(self.base.controller);
        let base = info_object.base_2.borrow().clone();
        ship.base_2.set(match base {
            Some(base) => base.base_2,
            None => BaseId::none(),
        });

        let goods = info.cargo.borrow().clone();
        for good in goods {
            let cargo = SpaceObjectsCargoDescription::new();
            cargo.count.set(good.count);
            cargo.good.set(good.id);
            ship.cargo.borrow_mut().push(cargo);
        }

        *ship.costume.borrow_mut() = info.costume.borrow().clone();
        ship.vibe
            .set(info_object.reputation.required().get_reputation());
        ship.voice_id.set(info.voice.get());
        ship.rank.set(info.level.get() as u32);
        self.labels.borrow_mut().clear();
        self.labels
            .borrow_mut()
            .extend(info.labels.borrow().iter().copied());
        let mut id = self.get_id();
        SpaceObjects::create(&mut id, &ship);
        self.base.base.id.set(id);

        self.personality.copy_from(&info.personality);
        let wanted_cargo_count = {
            let mut wanted_cargo = self.personality.job.wanted_cargo.borrow_mut();
            self.get_faction_scan_cargo(
                &mut wanted_cargo,
                ShipAiPersonalityJobSettings::WANTED_CARGO_CAPACITY,
            )
        };
        self.personality
            .job
            .wanted_cargo_count
            .set(wanted_cargo_count);

        let parameters = ShipAiSetPersonalityParameters::new();
        parameters.personality_valid.set(true);
        parameters.personality.copy_from(&self.personality);

        let mut state_graph = info.state_graph.get();
        if state_graph == -1 {
            state_graph =
                StateGraphs::get_state_graph(Some("NOTHING"), StateGraphsGraphType::Leader);
        }
        parameters.state_graph.set(state_graph);
        *parameters.content_callback.borrow_mut() = Some(self.rc());
        *parameters.directive_callback.borrow_mut() = Some(self.rc());
        let operation: Rc<dyn ShipAiOperation> = parameters;
        ShipAi::submit_state(self.get_id(), &operation);

        self.set_priority(ShipAiDirectivePriority::HoldFire);
        self.set_directives(&info.base.directives, ShipAiDirectivePriority::HoldFire);

        let behavior = info.behavior.borrow().clone();
        if let Some(behavior) = behavior {
            if behavior.meta_behavior_info_base().r#type.get() == MetaBehaviorType::None {
                self.behavior.release();
            } else {
                *behavior.meta_behavior_info_base().owner.borrow_mut() = Some(self.rc());

                let mut start = true;
                if info.spawn_object.get() != ObjectId::none() {
                    let mut object_type = ObjectType::None;
                    SpaceObjects::get_type(info.spawn_object.get(), &mut object_type);
                    if !object_type.is_gate() {
                        start = false;
                    }
                }
                self.set_behavior(&behavior, start);
            }
        }

        self.clear_flee();
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn has_label(&self, label: u32) -> bool {
        self.labels.borrow().contains(&label)
    }
    pub fn get_rank(&self) -> i32 {
        let mut rank = 0.0f32;
        Reputations::get_rank(self.required_reputation().get_reputation(), &mut rank);
        FloatConversion::float_to_int(rank)
    }
    pub fn get_personality(&self) -> Rc<ShipAiPersonality> {
        self.personality.clone()
    }
    pub fn set_flee_position(&self, position: Vec3, distance: f32) {
        self.flee_mode.set(FleeDestinationType::Position);
        self.flee_position.set(position);
        self.flee_distance.set(distance);
    }
    pub fn set_flee_object(&self, object: ObjectId, distance: f32, dock: bool) {
        self.flee_object.set(object);
        self.flee_distance.set(distance);
        self.flee_mode.set(if dock {
            FleeDestinationType::Dock
        } else {
            FleeDestinationType::Object
        });
    }
    pub fn set_hailed_by(&self, player: Rc<ContentPlayer>) {
        self.hail_time.set(GameSupport::get_game_time());
        *self.hailed_by.borrow_mut() = Some(player);
    }
    pub fn clear_flee(&self) {
        self.flee_mode.set(FleeDestinationType::None);
        self.flee_position.set(Vec3::new(0.0, 0.0, 0.0));
        self.flee_object.set(ObjectId::none());
        self.flee_distance.set(0.0);
    }
    pub fn get_ship_reputation(&self) -> Rc<NpcReputation> {
        (self.required_reputation() as Rc<dyn Any>)
            .downcast::<NpcReputation>()
            .expect("Specified cast is not valid.")
    }
    pub fn set_quiet(&self, quiet: bool) {
        self.quiet.set(quiet);
        if quiet {
            ContentModule::current().npc_ship_events.cancel(&self.rc());
        }
    }
    pub fn is_quiet(&self) -> bool {
        self.quiet.get()
    }
    fn is_quiet_to(&self, receiver: ObjectId) -> bool {
        self.quiet.get()
            || ContentPlayer::find_by_ship(receiver).is_some_and(|player| {
                player
                    .ship
                    .borrow()
                    .as_ref()
                    .is_some_and(|ship| ship.is_in_combat())
            })
    }
    pub fn report_target(&self) {
        self.report_countdown
            .set(self.report_countdown.get().wrapping_sub(1));
        if self.report_countdown.get() > 0 {
            return;
        }

        let message = ShipTargetMessage::new();
        message.target.set(FormattedStringIds::IDS_SPACE);
        let first = self.base.directives.base.borrow().first().cloned();
        if let Some(directive) = first {
            match directive.get_directive_type() {
                NpcDirectiveType::GotoShip
                | NpcDirectiveType::GotoSpline
                | NpcDirectiveType::GotoPosition => {
                    let directive =
                        npc_goto_directive_of(&directive).expect("Specified cast is not valid.");
                    message
                        .target
                        .set(directive.npc_goto_directive_base().report.get());
                }
                NpcDirectiveType::Follow => {
                    let directive = (directive as Rc<dyn Any>)
                        .downcast::<NpcFollowObjectDirective>()
                        .expect("Specified cast is not valid.");
                    message.target.set(directive.report.get());
                }
                NpcDirectiveType::Guide => {
                    let directive = (directive as Rc<dyn Any>)
                        .downcast::<NpcGuideDirective>()
                        .expect("Specified cast is not valid.");
                    message.target.set(directive.report.get());
                }
                NpcDirectiveType::GuideShip => {
                    let directive = (directive as Rc<dyn Any>)
                        .downcast::<NpcGuideShipDirective>()
                        .expect("Specified cast is not valid.");
                    message.target.set(directive.report.get());
                }
                _ => {}
            }
        }
        let message: Rc<dyn ControllerMessage> = message;
        Controllers::send_message(self.base.controller, &message);
    }
    fn get_faction_scan_cargo(&self, cargo: &mut [ArchetypeId], max_count: i32) -> i32 {
        let Some(properties) =
            FactionProperties::find(self.required_reputation().get_affiliation())
        else {
            return 0;
        };
        let mut count = 0;
        let entries = properties.scan.cargo.base.borrow().clone();
        for entry in entries {
            if count >= max_count {
                break;
            }
            cargo[count as usize] = entry.archetype.get();
            count += 1;
        }
        count
    }
    pub fn destroy(&self) {
        SpaceObjects::destroy(self.get_id(), DestroyType::Vanish);
    }
    pub fn relocate(
        &self,
        system: Option<&Rc<SystemInfo>>,
        position: Option<Vec3>,
        orientation: Option<Mat3>,
    ) {
        let current = self.get_system();
        if let Some(current) = &current {
            current.remove_ship(self.get_id(), false);
        }

        let mut system_id = SystemId::none();
        if let Some(system) = system {
            system_id = system.get_id();
        } else {
            let current = self.get_system();
            if let Some(current) = current {
                let message = NpcSystemExitMessage::new();
                message.base.ship.set(self.get_id());
                message.base.system.set(current.get_id());
                let message: Rc<dyn ControllerMessage> = message;
                Controllers::send_message(self.base.controller, &message);
            }
        }

        let placed_position = position.unwrap_or(Vec3::new(0.0, 0.0, 0.0));
        let placed_orientation = orientation.unwrap_or_default();

        NpcGroups::relocate_ship(
            self.get_id(),
            system_id,
            placed_position,
            placed_orientation,
        );
        if let Some(system) = system {
            system.add_ship(&self.rc());
        } else {
            self.set_system(None);
        }
    }
    pub fn set_behavior(&self, info: &Rc<dyn MetaBehaviorInfo>, start: bool) {
        if self.behavior.object.borrow().is_some() {
            let cancel: Rc<dyn ShipAiOperation> = ShipAiCancelDirective::new();
            self.submit_directive(&cancel);
            self.behavior.release();
        }

        if info.meta_behavior_info_base().r#type.get() != MetaBehaviorType::None {
            MetaBehaviorBase::create(info, &self.behavior);
            if start && self.base.directives.base.borrow().is_empty() {
                self.behavior.required().apply();
            }
        }
    }
    pub fn set_behavior_new_behavior_reset(
        &self,
        new_behavior: Option<&Rc<dyn MetaBehavior>>,
        start: bool,
        reset: bool,
    ) {
        if let Some(new_behavior) = new_behavior {
            self.behavior.copy_from_other(Some(new_behavior.clone()));
            self.behavior.required().set_owner(Some(self.rc()));
            if reset {
                self.behavior.required().reset();
            }
            if start && self.base.directives.base.borrow().is_empty() {
                self.behavior.required().apply();
            }
        } else {
            if self.behavior.object.borrow().is_some() {
                let cancel: Rc<dyn ShipAiOperation> = ShipAiCancelDirective::new();
                self.submit_directive(&cancel);
            }
            self.behavior.release();
        }
    }
    pub fn update_behavior(&self, message: &Rc<dyn ControllerMessage>) {
        let behavior = self.behavior.object.borrow().clone();
        if let Some(behavior) = behavior {
            behavior.handle_event(message);
            let behavior = self.behavior.object.borrow().clone();
            if behavior
                .expect("The MetaBehavior reference is empty.")
                .is_done()
            {
                self.behavior.release();
            }
        }
    }
    pub fn get_behavior_type(&self) -> MetaBehaviorType {
        let behavior = self.behavior.object.borrow().clone();
        if let Some(behavior) = behavior {
            return behavior.get_behavior_type();
        }
        MetaBehaviorType::None
    }
    pub fn get_behavior(&self) -> Option<Rc<dyn MetaBehavior>> {
        self.behavior.object.borrow().clone()
    }
    fn get_behavior_line(behavior_line: BehaviorLine, voice: u32) -> u32 {
        let line =
            Self::with_behavior_lines(|lines| lines.borrow()[behavior_line as usize].clone());
        let (found, text) = GcsLineParts::get_line_variant_variant(&line, "", voice);
        if found {
            return GameApi::get_nickname_id(Some(&text));
        }
        0
    }
}

impl ControlledObject for NpcShip {
    fn controlled_object_base(&self) -> &ControlledObjectBase {
        &self.base.base
    }
    fn controlled_object_rc(&self) -> Rc<dyn ControlledObject> {
        self.rc()
    }
    fn destruct(&self) {
        self.required_reputation().release();
        self.behavior.dispose();
        crate::content::npc_directives_destruct(self);
    }
}

impl NpcDirectives for NpcShip {
    fn npc_directives_base(&self) -> &NpcDirectivesBase {
        &self.base
    }
    fn npc_directives_rc(&self) -> Rc<dyn NpcDirectives> {
        self.rc()
    }
    fn is_npc_ship(&self) -> bool {
        true
    }
}

impl ShipAiIDirectiveCallback for NpcShip {
    fn directive_event(&self) {
        crate::content::npc_directives_directive_event(self);
        let behavior = self.behavior.object.borrow().clone();
        if self.directives_done()
            && let Some(behavior) = behavior
        {
            behavior.directive_event();
        }
    }
}

impl ShipAiIContentCallback for NpcShip {
    fn tether_object_event(
        &self,
        ship: ObjectId,
        object_id: ObjectId,
        status: ShipAiIContentCallbackTetherStatusType,
        position: Vec3,
    ) {
        let events = ContentModule::current().npc_ship_events.clone();
        if self.is_quiet_to(object_id) || events.last_tether.get() == status {
            return;
        }
        let Some(system) = self.get_system() else {
            return;
        };

        let mut line = 0;
        let mut voice = 0;
        SpaceObjects::get_voice_id(self.get_id(), &mut voice);
        match status {
            ShipAiIContentCallbackTetherStatusType::EnterNear => {
                line = Self::get_behavior_line(BehaviorLine::EnterNearTether, voice);
                events.delay(&self.rc(), 1.0);
            }
            ShipAiIContentCallbackTetherStatusType::EnterFar => {
                line = Self::get_behavior_line(BehaviorLine::EnterFarTether, voice);
                events.delay(&self.rc(), 1.0);
            }
            ShipAiIContentCallbackTetherStatusType::ExitFar => {
                line = Self::get_behavior_line(BehaviorLine::ExitFarTether, voice);
                events.set_report_line(self.rc(), line as i32);
                events.delay_tether(&self.rc(), object_id, status, position);
            }
            _ => {}
        }

        if !NicknameId::is_null(line) {
            system.send_comm(self.get_id(), object_id, line, CommSpeaker::default(), 0.5);
        }

        let message = ShipTetherMessage::new();
        message.ship.set(ship);
        message.object.set(object_id);
        let message: Rc<dyn ControllerMessage> = message;
        Controllers::send_message(self.base.controller, &message);
    }
    fn lead_object_event(
        &self,
        object_id: ObjectId,
        status: ShipAiIContentCallbackLeadProgressType,
        distance: f32,
        position: Vec3,
    ) {
        let system = self.get_system();
        let events = ContentModule::current().npc_ship_events.clone();
        if !self.is_quiet_to(object_id)
            && events.last_lead.get() != status
            && let Some(system) = system
        {
            let mut line = 0;
            let mut voice = 0;
            SpaceObjects::get_voice_id(self.get_id(), &mut voice);

            let mut delayed_line = BehaviorLine::None;
            match status {
                ShipAiIContentCallbackLeadProgressType::FollowStartNear => {
                    line = Self::get_behavior_line(BehaviorLine::GoToPositive, voice);
                    events.delay(&self.rc(), 1.0);
                }
                ShipAiIContentCallbackLeadProgressType::FollowStartFar => {
                    if events.last_lead.get()
                        != ShipAiIContentCallbackLeadProgressType::FollowEndClose
                    {
                        line = Self::get_behavior_line(BehaviorLine::GoToFlat, voice);
                        events.delay(&self.rc(), 1.0);
                    }
                }
                ShipAiIContentCallbackLeadProgressType::NotClosing => {
                    delayed_line = BehaviorLine::GoToNegative;
                }
                ShipAiIContentCallbackLeadProgressType::KeepingUp
                | ShipAiIContentCallbackLeadProgressType::FollowOnCourse => {
                    events.delay(&self.rc(), 1.0);
                }
                ShipAiIContentCallbackLeadProgressType::FollowEndOffCourse => {
                    delayed_line = BehaviorLine::FollowPositiveApproachOff;
                }
                ShipAiIContentCallbackLeadProgressType::FollowEndClose => {
                    if events.last_lead.get()
                        != ShipAiIContentCallbackLeadProgressType::FollowStartFar
                    {
                        delayed_line = BehaviorLine::FollowFlat;
                    }
                }
                ShipAiIContentCallbackLeadProgressType::FollowEndStopped => {
                    delayed_line = BehaviorLine::FollowNegative;
                }
                _ => {}
            }

            if delayed_line != BehaviorLine::None {
                line = Self::get_behavior_line(delayed_line, voice);
                events.set_report_line(self.rc(), line as i32);
                events.delay_lead(&self.rc(), object_id, status, distance, position);
            }

            if !NicknameId::is_null(line) {
                system.send_comm(self.get_id(), object_id, line, CommSpeaker::default(), 0.5);
            }
        }
    }
    fn ship_in_sights_event(&self, object_id: ObjectId) {
        let message = InsightsMessage::new();
        message.base.ship.set(self.get_id());
        message.base.object.set(object_id);
        message.base.system.set(self.required_system().get_id());
        let message: Rc<dyn ControllerMessage> = message;
        Controllers::send_message(ContentModule::current().space_support_id.get(), &message);
    }
    fn request_flee_destination(
        &self,
        reason: ShipAiIContentCallbackFleeReason,
        destination_type: &mut FleeDestinationType,
        position: &mut Vec3,
        object_id: &mut ObjectId,
        distance: &mut f32,
    ) -> bool {
        let mut result = false;

        let behavior = self.behavior.object.borrow().clone();
        if self.flee_mode.get() != FleeDestinationType::None {
            *destination_type = self.flee_mode.get();
            if self.flee_mode.get() == FleeDestinationType::Position {
                *position = self.flee_position.get();
            } else {
                *object_id = self.flee_object.get();
            }
            *distance = self.flee_distance.get();
            result = true;
        } else if let Some(behavior) = behavior {
            let mut kind = *destination_type;
            result = behavior.get_destination(&mut kind, position, object_id, distance);
            *destination_type = kind;
            if result {
                let mut target = Vec3::new(0.0, 0.0, 0.0);
                match kind {
                    FleeDestinationType::Object | FleeDestinationType::Dock => {
                        let mut orientation = Mat3::default();
                        SpaceObjects::get_location_orientation(
                            *object_id,
                            &mut target,
                            &mut orientation,
                        );
                    }
                    FleeDestinationType::Position => {
                        target = *position;
                    }
                    _ => {}
                }

                let directive = NpcDirectiveBase::require(NpcDirectiveType::GotoPosition);
                let goto_directive =
                    npc_goto_directive_of(&directive).expect("Specified cast is not valid.");
                goto_directive.set_target_vector_f32_f32_object_id_bool_bool(
                    target,
                    *distance,
                    -1.0,
                    ObjectId::none(),
                    false,
                    false,
                );
                *self.base.current.borrow_mut() = Some(directive);
            }
        }

        let message = FleeMessage::new();
        message.ship.set(self.get_id());
        message.reason.set(reason);
        message.system.set(self.required_system().get_id());
        let message: Rc<dyn ControllerMessage> = message;
        Controllers::send_message(ContentModule::current().space_support_id.get(), &message);
        result
    }
    fn scan_state_change(&self, scanning: bool) {
        let behavior = self.behavior.object.borrow().clone();
        if let Some(behavior) = behavior {
            behavior.scan_state_change(scanning);
        }
    }
    fn combat_state_notification(&self, state: CombatState, sender: ObjectId, receiver: ObjectId) {
        let message = CombatStateMessage::new();
        message.r#type.set(state);
        message.sender.set(sender);
        message.receiver.set(receiver);
        message.system.set(self.required_system().get_id());

        self.base.in_combat.set(state == CombatState::Attacking);
        let message: Rc<dyn ControllerMessage> = message;
        Controllers::send_message(ObjectIds::ALL, &message);
    }
    fn combat_drift_event(&self) {
        let message = CombatDriftMessage::new();
        message.base.ship.set(self.get_id());
        message.base.system.set(self.required_system().get_id());
        let message: Rc<dyn ControllerMessage> = message;
        Controllers::send_message(ContentModule::current().space_support_id.get(), &message);
    }
    fn get_creation_type(&self) -> NpcCreationType {
        self.creation_type
    }
}
