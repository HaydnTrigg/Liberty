use crate::GameRandom;
#[cfg(feature = "testing")]
use crate::TestHooks;
use crate::common::Archetype;
use crate::common::ArchetypeCommodity;
use crate::common::ArchetypeRoot;
use crate::common::EquipmentItem;
use crate::common::GoodId;
use crate::common::GoodList;
use crate::common::ObjectId;
use crate::common::ObjectTypeSet;
use crate::common::ai::CombatState;
use crate::content::BehaviorTask;
use crate::content::BehaviorTaskBase;
use crate::content::BehaviorTaskStatus;
use crate::content::ContentModule;
use crate::content::ControlledObject;
use crate::content::DirectiveList;
use crate::content::NpcDirectives;
use crate::content::NpcShip;
use crate::content::ReputationScale;
use crate::content::VectorSet;
use crate::content::behavior_task_destruct;
use crate::content::comms::GcsEvent;
use crate::content::comms::GcsEventKind;
use crate::content::comms::GcsScanEvent;
use crate::content::directives::NpcDirectiveBase;
use crate::content::directives::NpcDirectiveType;
use crate::content::messages::CombatStateMessage;
use crate::content::meta_behaviors::ScanState;
use crate::content::players::ContentPlayer;
use crate::content::random_missions::FactionLegality;
use crate::content::random_missions::FactionProperties;
use crate::content::space::NpcGroups;
use crate::content::space::ShipAttitudes;
use crate::server::ControllerMessage;
use crate::server::DestroyType;
use crate::server::GameApi;
use crate::server::Reputations;
use crate::server::ShipAi;
use crate::server::ShipAiDirectivePriority;
use crate::server::ShipAiPersonality;
use crate::server::ShipAiScanResponse;
use crate::server::messages::CommCompleteMessage;
use crate::server::messages::HeartbeatMessage;
use crate::server::messages::JettisonMessage;
use crate::server::messages::LootCreatedMessage;
use crate::server::messages::ObjectDestroyedMessage;
use crate::server::messages::SystemExitMessage;
use crate::server::messages::TractoredMessage;
use crate::server::space::EquipmentRequest;
use crate::server::space::SpaceObjects;
use crate::server::space::SpaceObjectsEquipmentInfo;
use crate::server::space::SpaceObjectsEquipmentScanInfo;
use crate::server::space::StarSystems;
use indexmap::IndexMap;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_platform::FloatConversion;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ScanTask {
    pub this: Weak<Self>,
    pub base: BehaviorTaskBase,
    pub directives: Rc<DirectiveList>,
    pub state: Cell<ScanState>,
    pub scan_range: Cell<i32>,
    pub cargo_count: Cell<i32>,
    pub target: Cell<ObjectId>,
    pub scanner: Cell<ObjectId>,
    pub good: Cell<GoodId>,
    pub cargo: RefCell<Option<Rc<EquipmentItem>>>,
    pub checked_ships: Rc<VectorSet<ObjectId>>,
    pub loot: Rc<VectorSet<ObjectId>>,
    pub loot_units: RefCell<IndexMap<ObjectId, u32>>,
    pub received: Cell<i32>,
    pub demand_age: Cell<f32>,
    pub progress_at: Cell<f32>,
    pub elapsed: Cell<f32>,
    pub scan_chance: Cell<f32>,
    pub loot_timer: Cell<f32>,
    pub enabled: Cell<bool>,
    pub announce: Cell<bool>,
}

impl ScanTask {
    pub const MAX_SCAN_RANGE: i32 = 500;
    pub const SCAN_LOOT_DELAY: f32 = 3.1;
    pub const SCAN_RESPONSE_TIME: f32 = 20.0;
    pub const SCAN_CARGO_FULL: f32 = 0.7;
    pub const SCAN_STALL_TIME: f32 = 120.0;
    pub const ATTACK_RANGE: f32 = -1.0;
    pub fn new(owner: Option<&Rc<NpcShip>>) -> Rc<Self> {
        let task = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: BehaviorTaskBase::new(owner.cloned()),
            directives: DirectiveList::new(),
            state: Cell::new(ScanState::Off),
            scan_range: Cell::new(-1),
            cargo_count: Cell::new(-1),
            target: Cell::new(ObjectId::default()),
            scanner: Cell::new(ObjectId::default()),
            good: Cell::new(GoodId::default()),
            cargo: RefCell::new(None),
            checked_ships: VectorSet::new(),
            loot: VectorSet::new(),
            loot_units: RefCell::new(IndexMap::new()),
            received: Cell::new(0),
            demand_age: Cell::new(0.0),
            progress_at: Cell::new(0.0),
            elapsed: Cell::new(0.0),
            scan_chance: Cell::new(0.0),
            loot_timer: Cell::new(-1.0),
            enabled: Cell::new(true),
            announce: Cell::new(true),
        });
        task.set_owner_own(owner.cloned());
        task
    }
    pub fn new_scan_task(other: &Rc<ScanTask>) -> Rc<Self> {
        let task = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: BehaviorTaskBase::new(other.base.owner()),
            directives: DirectiveList::new(),
            state: Cell::new(other.state.get()),
            scan_range: Cell::new(other.scan_range.get()),
            cargo_count: Cell::new(other.cargo_count.get()),
            target: Cell::new(other.target.get()),
            scanner: Cell::new(other.scanner.get()),
            good: Cell::new(other.good.get()),
            cargo: RefCell::new(other.cargo.borrow().clone()),
            checked_ships: VectorSet::new(),
            loot: VectorSet::new(),
            loot_units: RefCell::new(IndexMap::new()),
            received: Cell::new(other.received.get()),
            demand_age: Cell::new(other.demand_age.get()),
            progress_at: Cell::new(other.progress_at.get()),
            elapsed: Cell::new(other.elapsed.get()),
            scan_chance: Cell::new(other.scan_chance.get()),
            loot_timer: Cell::new(-1.0),
            enabled: Cell::new(other.enabled.get()),
            announce: Cell::new(other.announce.get()),
        });
        task.directives.copy_from(&other.directives);
        task
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn release_target(&self) {
        if self.target.get() != ObjectId::none() {
            if let Some(ship) = self
                .required_owner()
                .required_system()
                .find_ship(self.target.get())
            {
                ship.npc_directives_base().being_scanned.set(false);
            }
            self.target.set(ObjectId::none());
        }
    }
    pub fn send_scan_event(&self, kind: GcsEventKind, other: ObjectId) {
        let owner = self.required_owner();
        let event: Rc<dyn GcsEvent> = GcsScanEvent::new_target_loot_taker(
            owner.get_system().as_ref(),
            kind,
            owner.get_id(),
            self.target.get(),
            other,
        );
        self.scanner.set(owner.get_id());
        ContentModule::current().gcs_manager.handle(&event);
    }
    fn send_cargo_found(&self) {
        let owner = self.required_owner();
        let found = GcsScanEvent::new(
            owner.get_system().as_ref(),
            GcsEventKind::ScanCargoFound,
            owner.get_id(),
        );
        found.target.set(self.target.get());
        self.scanner.set(owner.get_id());
        let found: Rc<dyn GcsEvent> = found;
        ContentModule::current().gcs_manager.handle(&found);
    }
    pub fn duplicate(&self) -> Rc<ScanTask> {
        ScanTask::new_scan_task(&self.rc())
    }
    pub fn get_status(&self) -> BehaviorTaskStatus {
        match self.state.get() {
            ScanState::Off => BehaviorTaskStatus::Unavailable,
            ScanState::Searching => BehaviorTaskStatus::Idle,
            _ => BehaviorTaskStatus::Running,
        }
    }
    pub fn set_enabled(&self, enabled: bool) {
        self.enabled.set(enabled);
    }
    pub fn cancel(&self) {
        self.release_target();
        if self.state.get() == ScanState::CargoHoldFull
            && let Some(owner) = self.base.owner()
        {
            ShipAi::clear_forced_targets(owner.get_id());
        }
        self.loot.base.borrow_mut().clear();
        self.loot_units.borrow_mut().clear();
        self.received.set(0);
        self.demand_age.set(0.0);
        self.progress_at.set(0.0);
        self.directives.base.borrow_mut().clear();
        if self.state.get() != ScanState::Off {
            self.state.set(ScanState::Searching);
        }
        self.loot_timer.set(-1.0);
    }
    pub fn check_target_lost(&self) -> bool {
        let ship = self
            .required_owner()
            .required_system()
            .find_ship(self.target.get());
        if ship.is_none_or(|ship| ship.in_trade_lane()) {
            self.cancel();
            return true;
        }
        false
    }
    fn set_owner_own(&self, owner: Option<Rc<NpcShip>>) {
        if owner.is_none() {
            self.cancel();
        }

        *self.base.owner.borrow_mut() = owner.as_ref().map(Rc::downgrade);
        let Some(owner) = owner else {
            self.state.set(ScanState::Off);
            return;
        };

        let properties = FactionProperties::require(owner.required_reputation().get_affiliation());
        let has_cargo = !properties.scan.cargo.base.borrow().is_empty();
        let in_range = has_cargo
            && {
                let mut scan_range = self.scan_range.get();
                let found = SpaceObjects::get_scanner_range(owner.get_id(), &mut scan_range);
                self.scan_range.set(scan_range);
                found
            }
            && self.scan_range.get() > Self::MAX_SCAN_RANGE;
        if in_range {
            self.scan_range.set(Self::MAX_SCAN_RANGE);
            self.announce.set(properties.scan.announce.get());

            let personality = owner.get_personality();
            if personality.job.scan_chance.get() != ShipAiPersonality::SCAN_CHANCE_DEFAULT {
                self.scan_chance.set(personality.job.scan_chance.get());
            } else {
                self.scan_chance.set(properties.scan.chance.get());
            }

            if self.state.get() == ScanState::Off {
                self.state.set(ScanState::Searching);
            }
        } else {
            if self.state.get() != ScanState::Off {
                self.cancel();
            }
            self.state.set(ScanState::Off);
        }
    }
    pub fn find_target(&self) -> bool {
        if ContentModule::current().scan_clamp.get() {
            return false;
        }

        let mut count = 0u32;
        let owner = self.required_owner();
        let system = owner.required_system();
        const MAX_OBJECTS: u32 = 16;
        let mut ships = [ObjectId::default(); MAX_OBJECTS as usize];

        StarSystems::scan_objects(
            system.get_id(),
            &mut ships,
            MAX_OBJECTS,
            owner.get_position(),
            2500.0,
            ObjectTypeSet::ships(),
            &mut count,
        );
        for ship_index in 0..count {
            let mut ship = ships[ship_index as usize];
            if self.checked_ships.base.borrow().contains(&ship) || owner.get_id() == ship {
                continue;
            }

            let Some(npc) = system.find_ship(ship) else {
                continue;
            };

            let mut group = NpcGroups::collect_followers(npc.npc_directives_base().leader.get());
            if group.is_empty() {
                group.push(npc.clone());
            }

            let npc = group[0].clone();
            if npc.npc_directives_base().being_scanned.get() || npc.in_trade_lane() {
                continue;
            }

            ship = npc.controlled_object_base().id.get();
            for member in &group {
                self.checked_ships
                    .add_unique(&member.controlled_object_base().id.get());
            }

            let mut reputation = 0;
            if !SpaceObjects::get_reputation(ship, &mut reputation) {
                continue;
            }

            let mut attitude = 0.0f32;
            Reputations::get_attitude(
                owner.required_reputation().get_reputation(),
                reputation,
                &mut attitude,
            );

            let minimum_attitude = ReputationScale::HOSTILE;
            let mut maximum_attitude = ReputationScale::FRIENDLY;
            if ContentPlayer::find_by_ship(ship).is_some() {
                maximum_attitude =
                    if FactionProperties::require(owner.required_reputation().get_affiliation())
                        .legality
                        .get()
                        == FactionLegality::Unlawful
                    {
                        ReputationScale::NEUTRAL_MAXIMUM
                    } else {
                        ReputationScale::FRIENDLY_MAXIMUM
                    };
            }

            if attitude >= minimum_attitude
                && attitude <= maximum_attitude
                && GameRandom::chance(self.scan_chance.get())
            {
                npc.npc_directives_base().being_scanned.set(true);
                self.target.set(npc.get_id());
                break;
            }
        }

        self.target.get() != ObjectId::none()
    }
    pub fn follow(&self, ship: ObjectId, directives: &Rc<DirectiveList>) {
        let tractor = NpcDirectiveBase::create_with_priority_npc_directive_type_npc_tractor_beam_directive_directive_priority(NpcDirectiveType::TractorBeam, ShipAiDirectivePriority::HoldFire);
        tractor.set_target(ship);
        directives.base.borrow_mut().push(tractor);
    }
    pub fn attack(&self, ship: ObjectId, directives: &Rc<DirectiveList>) {
        let goto_directive = NpcDirectiveBase::create_with_priority_npc_directive_type_npc_goto_directive_directive_priority(NpcDirectiveType::GotoShip, ShipAiDirectivePriority::HoldFire);
        goto_directive.set_target(ship, 50.0, Self::ATTACK_RANGE);
        directives
            .base
            .borrow_mut()
            .push(goto_directive.npc_directive_rc());
        ShipAi::submit_forced_target(self.required_owner().get_id(), ship);
    }
    pub fn handle_event(&self, message: &Rc<dyn ControllerMessage>) -> BehaviorTaskStatus {
        let any = message.clone() as Rc<dyn Any>;
        if let Ok(comm) = any.clone().downcast::<CommCompleteMessage>() {
            if comm.sender.get() == self.scanner.get() && comm.receiver.get() == self.target.get() {
                if self.state.get() == ScanState::ReportingCargo {
                    ShipAi::get_scan_response(
                        self.required_owner().get_id(),
                        self.target.get(),
                        self.good.get(),
                    );
                    self.state.set(ScanState::AwaitingResponse);
                } else if self.state.get() == ScanState::Announcing {
                    self.state.set(ScanState::Reapproaching);
                }
            }
        } else if let Ok(heartbeat) = any.clone().downcast::<HeartbeatMessage>() {
            self.handle_heartbeat(heartbeat.seconds);
        } else if let Ok(jettison) = any.clone().downcast::<JettisonMessage>() {
            let state = self.state.get();
            if !(state < ScanState::ReportingCargo
                || state > ScanState::CargoHoldFull
                || self.check_target_lost())
            {
                let state = self.state.get();
                if self.target.get() != ObjectId::none()
                    && jettison.ship.get() == self.target.get()
                    && ContentPlayer::find_by_ship(self.target.get()).is_some()
                    && self.good.get() == jettison.good.get()
                    && (state == ScanState::ReportingCargo || state == ScanState::AwaitingResponse)
                {
                    self.state.set(ScanState::CargoDropped);
                    let heartbeat: Rc<dyn ControllerMessage> = HeartbeatMessage::new();
                    self.handle_event(&heartbeat);
                }
            }
        } else if let Ok(combat) = any.clone().downcast::<CombatStateMessage>() {
            let state = self.state.get();
            if combat.sender.get() == self.required_owner().get_id()
                && combat.r#type.get() == CombatState::Attacking
                && state >= ScanState::Approaching
                && state <= ScanState::ReportingCargo
            {
                self.cancel();
            }
        } else if let Ok(exit) = any.clone().downcast::<SystemExitMessage>() {
            if self.state.get() != ScanState::Searching
                && self.state.get() != ScanState::Off
                && let Some(player) = ContentPlayer::find(exit.client.get())
            {
                let has_ship = player.ship.borrow().is_some();
                if has_ship && player.get_ship_id() == self.target.get() {
                    self.cancel();
                }
            }
        } else if let Ok(destroyed) = any.clone().downcast::<ObjectDestroyedMessage>() {
            self.handle_destroyed(&destroyed);
        } else if let Ok(tractored) = any.clone().downcast::<TractoredMessage>() {
            self.handle_tractored(&tractored);
        } else if let Ok(created) = any.downcast::<LootCreatedMessage>() {
            let state = self.state.get();
            if (state == ScanState::Collecting || state == ScanState::CargoHoldFull)
                && created.owner.get() == self.target.get()
                && created.good.get() == self.good.get()
                && !self.response_expired()
            {
                self.loot.add_unique(&created.id.get());
                self.loot_units
                    .borrow_mut()
                    .insert(created.id.get(), created.units.get());
                if self.state.get() == ScanState::Collecting {
                    let owner = self.required_owner();
                    let occupied = owner.get_cargo_occupied() as f32;
                    if occupied / owner.get_cargo_hold_size() as f32 > Self::SCAN_CARGO_FULL {
                        self.state.set(ScanState::CargoHoldFull);
                    } else if self.loot.base.borrow().len() == 1 && self.loot_timer.get() < 0.0 {
                        self.loot_timer.set(Self::SCAN_LOOT_DELAY);
                    }
                }
                if self.state.get() == ScanState::CargoHoldFull && self.loot_timer.get() < 0.0 {
                    self.loot_timer.set(Self::SCAN_LOOT_DELAY);
                }
                if self.satisfied() {
                    self.resolve(true);
                }
            }
        }

        self.get_status()
    }
    fn handle_heartbeat(&self, seconds: f32) {
        if self.state.get() >= ScanState::ReportingCargo
            && self.state.get() <= ScanState::CargoHoldFull
        {
            self.demand_age.set(self.demand_age.get() + seconds);
        }
        let mut stop = true;
        loop {
            match self.state.get() {
                ScanState::Searching => {
                    if self.enabled.get() {
                        if self.checked_ships.base.borrow().is_empty() {
                            let group = NpcGroups::collect_followers(
                                self.required_owner().npc_directives_base().leader.get(),
                            );
                            for member in &group {
                                self.checked_ships
                                    .add_unique(&member.controlled_object_base().id.get());
                            }
                        }

                        if self.find_target() {
                            self.state.set(ScanState::Approaching);
                            stop = false;

                            let trail = NpcDirectiveBase::create_with_priority_npc_directive_type_npc_trail_directive_directive_priority(NpcDirectiveType::Trail, ShipAiDirectivePriority::MayFight);
                            trail.set_target(self.target.get(), self.scan_range.get() as f32);
                            self.directives.base.borrow_mut().push(trail);
                            continue;
                        }
                        stop = true;
                    }
                }
                ScanState::Approaching | ScanState::Reapproaching => {
                    let mut position = Vector::default();
                    let mut orientation = Matrix3::default();
                    SpaceObjects::get_location_orientation(
                        self.target.get(),
                        &mut position,
                        &mut orientation,
                    );

                    let delta = self.required_owner().get_position() - position;
                    let distance = ((delta.y * delta.y + delta.z * delta.z + delta.x * delta.x)
                        as f64)
                        .sqrt() as f32;
                    if distance < self.scan_range.get() as f32 {
                        self.state
                            .set(if self.state.get() == ScanState::Approaching {
                                ScanState::InRange
                            } else {
                                ScanState::Scanning
                            });
                        stop = false;
                        continue;
                    }
                    stop = true;
                }
                ScanState::InRange => {
                    if !self.announce.get() {
                        self.state.set(ScanState::Reapproaching);
                        stop = false;
                        continue;
                    }
                    #[cfg(feature = "testing")]
                    TestHooks::raise_ship_hailed(self.target.get());
                    self.send_scan_event(GcsEventKind::ScanAnnounced, ObjectId::none());
                    self.state.set(ScanState::Announcing);
                    stop = true;
                }
                ScanState::Scanning => {
                    stop = self.scan_target(stop);
                }
                ScanState::AwaitingResponse => {
                    self.elapsed.set(self.elapsed.get() + seconds);
                    if self.response_expired() {
                        self.state.set(ScanState::Angry);
                        stop = false;
                        continue;
                    }
                    stop = true;
                }
                ScanState::CargoDropped => {
                    if !self.check_target_lost() {
                        self.send_scan_event(GcsEventKind::ScanCargoDropped, ObjectId::none());
                        self.state.set(ScanState::Collecting);
                    }
                    stop = true;
                }
                ScanState::Collecting | ScanState::CargoHoldFull => {
                    self.elapsed.set(self.elapsed.get() + seconds);
                    let loot_empty = self.loot.base.borrow().is_empty();
                    if self.response_expired()
                        && ((self.loot_timer.get() < 0.0 && loot_empty)
                            || self.elapsed.get() - self.progress_at.get() >= Self::SCAN_STALL_TIME)
                    {
                        if self.satisfied() {
                            self.resolve(true);
                        } else {
                            self.state.set(ScanState::Angry);
                            stop = false;
                            continue;
                        }
                        stop = true;
                    } else if self.loot_timer.get() > 0.0 {
                        self.loot_timer.set(self.loot_timer.get() - seconds);
                        if self.loot_timer.get() <= 0.0 {
                            self.loot_timer.set(-1.0);
                            let first = self.loot.base.borrow().first().copied();
                            if let Some(first) = first {
                                if self.state.get() == ScanState::Collecting {
                                    self.follow(first, &self.directives);
                                } else {
                                    self.attack(first, &self.directives);
                                }
                            }
                        }
                    }
                }
                ScanState::Angry => {
                    if !self.check_target_lost() {
                        self.send_scan_event(GcsEventKind::ScanAngry, ObjectId::none());
                        let owner = self.required_owner();
                        ShipAttitudes::set_ship_attitude(
                            &owner.required_system(),
                            owner.get_id(),
                            self.target.get(),
                            true,
                            true,
                            ReputationScale::HOSTILE_MAXIMUM,
                        );
                        self.resolve(false);
                    }
                    stop = true;
                }
                _ => {}
            }

            if stop {
                break;
            }
        }
    }
    fn scan_target(&self, stop: bool) -> bool {
        if self.check_target_lost() {
            return true;
        }

        let owner = self.required_owner();
        let info = SpaceObjectsEquipmentScanInfo::new();
        info.target.set(self.target.get());
        info.base.r#type.set(EquipmentRequest::EquipmentScan);
        info.base.activate.set(true);
        let equipment_info: Rc<dyn SpaceObjectsEquipmentInfo> = info.clone();
        SpaceObjects::activate_equipment(owner.get_id(), &equipment_info);

        let properties = FactionProperties::require(owner.required_reputation().get_affiliation());
        *self.cargo.borrow_mut() = None;
        let mut level = 0;
        let mut space = -1.0f32;
        let wanted_cargo = properties.scan.cargo.base.borrow().clone();
        for wanted in &wanted_cargo {
            if let Some(description) = info.cargo.next_of_archetype(wanted.archetype.get(), None) {
                let occupied = description.get_cargo_space_occupied();
                if wanted.level.get() > level || (wanted.level.get() == level && occupied > space) {
                    space = occupied;
                    level = wanted.level.get();
                    *self.cargo.borrow_mut() = Some(description);
                }
            }
        }

        let cargo = self.cargo.borrow().clone();
        let Some(cargo) = cargo else {
            if self.announce.get() {
                self.send_scan_event(GcsEventKind::ScanNothingFound, ObjectId::none());
            }
            self.cancel();
            info.delete();
            return true;
        };

        let mut good = self.good.get();
        GameApi::translate_archetype_to_good(cargo.get_archetype_id(), &mut good);
        self.good.set(good);
        self.cargo_count.set(cargo.get_count());

        let mut stop = stop;
        if ContentPlayer::find_by_ship(self.target.get()).is_none() {
            let mut response = ShipAiScanResponse::PlayerTold;
            if !cargo.temporary.get() {
                self.send_cargo_found();
                response =
                    ShipAi::get_scan_response(owner.get_id(), self.target.get(), self.good.get());
            }

            stop = false;

            if response == ShipAiScanResponse::Comply {
                SpaceObjects::jettison_equipment(
                    self.target.get(),
                    cargo.get_id(),
                    self.cargo_count.get(),
                );
                self.state.set(ScanState::CargoDropped);
            } else if response > ShipAiScanResponse::Comply
                && response < ShipAiScanResponse::PlayerTold
            {
                self.send_scan_event(GcsEventKind::ScanRefused, ObjectId::none());
                self.state.set(ScanState::Angry);
            } else {
                if self.announce.get() {
                    self.send_scan_event(GcsEventKind::ScanNothingFound, ObjectId::none());
                }
                self.cancel();
                stop = true;
            }
        } else if cargo.temporary.get() {
            self.state.set(ScanState::Angry);
        } else {
            self.elapsed.set(0.0);
            self.demand_age.set(0.0);
            self.progress_at.set(0.0);
            self.received.set(0);
            self.send_cargo_found();
            self.state.set(ScanState::ReportingCargo);
            stop = true;
        }
        info.delete();
        stop
    }
    fn handle_destroyed(&self, destroyed: &Rc<ObjectDestroyedMessage>) {
        if self.state.get() == ScanState::Searching || self.state.get() == ScanState::Off {
            return;
        }

        let object = destroyed.object.get();
        let in_loot = self.loot.base.borrow().contains(&object);
        if object == self.target.get() {
            self.cancel();
        } else if in_loot {
            remove_first(&self.loot, object);
            let units = self
                .loot_units
                .borrow_mut()
                .shift_remove(&object)
                .unwrap_or(0);
            self.progress_at.set(self.elapsed.get());
            let killer = destroyed.killer.get();
            let by_group = killer != ObjectId::none()
                && ShipAttitudes::is_in_group(&self.required_owner().npc_directives_rc(), killer);
            if killer != self.target.get() {
                self.received
                    .set(self.received.get().wrapping_add(units as i32));
            }
            if self.satisfied() {
                self.resolve(true);
                return;
            }
            let state = self.state.get();
            let loot_empty = self.loot.base.borrow().is_empty();
            if (state == ScanState::Collecting || state == ScanState::CargoHoldFull)
                && !loot_empty
                && self.loot_timer.get() < 0.0
            {
                self.loot_timer.set(Self::SCAN_LOOT_DELAY);
            }

            if killer != ObjectId::none() && !by_group {
                let r#type = destroyed.r#type.get();
                if r#type >= DestroyType::Vanish && r#type <= DestroyType::Tractored {
                    self.send_scan_event(GcsEventKind::ScanCargoLost, killer);
                }
            }
        }
    }
    fn handle_tractored(&self, tractored: &Rc<TractoredMessage>) {
        let state = self.state.get();
        let in_loot = self.loot.base.borrow().contains(&tractored.loot.get());
        if (state != ScanState::Collecting && state != ScanState::CargoHoldFull) || !in_loot {
            return;
        }

        let owner = self.required_owner();
        if tractored.ship.get() == owner.get_id() {
            self.progress_at.set(self.elapsed.get());
            if tractored.good.get() == self.good.get() {
                self.received.set(
                    self.received
                        .get()
                        .wrapping_add(tractored.count.get() as i32),
                );
                let mut loot_units = self.loot_units.borrow_mut();
                if let Some(left) = loot_units.get(&tractored.loot.get()).copied() {
                    loot_units.insert(
                        tractored.loot.get(),
                        if left > tractored.count.get() {
                            left - tractored.count.get()
                        } else {
                            0
                        },
                    );
                }
            }
            if self.state.get() == ScanState::Collecting
                && owner.get_cargo_occupied() as f32 / owner.get_cargo_hold_size() as f32
                    > Self::SCAN_CARGO_FULL
            {
                self.state.set(ScanState::CargoHoldFull);
            }
            let loot_empty = self.loot.base.borrow().is_empty();
            if self.satisfied() {
                self.resolve(true);
            } else if self.state.get() == ScanState::CargoHoldFull
                && !loot_empty
                && self.loot_timer.get() < 0.0
            {
                self.loot_timer.set(Self::SCAN_LOOT_DELAY);
            }
            return;
        }

        if !ShipAttitudes::is_in_group(&owner.npc_directives_rc(), tractored.ship.get()) {
            self.send_scan_event(GcsEventKind::ScanCargoLost, tractored.ship.get());
        }
    }
    fn response_expired(&self) -> bool {
        FloatConversion::float_to_int(self.elapsed.get()) as f32 >= Self::SCAN_RESPONSE_TIME
    }
    fn decay_allowance(&self) -> i32 {
        let commodity = Archetype::get_equipment(GoodList::get_archetype_id(self.good.get()))
            .and_then(|equipment| {
                (equipment as Rc<dyn Any>)
                    .downcast::<ArchetypeCommodity>()
                    .ok()
            });
        let Some(commodity) = commodity.filter(|commodity| commodity.get_decay_per_second() > 0.0)
        else {
            return 0;
        };
        let decay = self.demand_age.get() * commodity.get_decay_per_second()
            / commodity.archetype_root_base().hit_points.get();
        FloatConversion::double_to_int((decay as f64).ceil()).wrapping_add(1)
    }
    fn satisfied(&self) -> bool {
        let state = self.state.get();
        state >= ScanState::ReportingCargo
            && state <= ScanState::CargoHoldFull
            && self.received.get()
                >= 1.max(self.cargo_count.get().wrapping_sub(self.decay_allowance()))
    }
    #[cfg_attr(not(feature = "testing"), allow(unused_variables))]
    fn resolve(&self, satisfied: bool) {
        #[cfg(feature = "testing")]
        TestHooks::raise_scan_resolved(self.target.get(), satisfied);
        self.cancel();
    }
}

fn remove_first(set: &Rc<VectorSet<ObjectId>>, value: ObjectId) {
    let mut values = set.base.borrow_mut();
    if let Some(index) = values.iter().position(|entry| *entry == value) {
        values.remove(index);
    }
}

impl BehaviorTask for ScanTask {
    fn behavior_task_base(&self) -> &BehaviorTaskBase {
        &self.base
    }
    fn behavior_task_rc(&self) -> Rc<dyn BehaviorTask> {
        self.rc()
    }
    fn clone_task(&self) -> Rc<dyn BehaviorTask> {
        ScanTask::duplicate(self)
    }
    fn update(&self, directives: &Rc<DirectiveList>) -> BehaviorTaskStatus {
        directives.copy_from(&self.directives);
        self.directives.base.borrow_mut().clear();
        self.get_status()
    }
    fn set_owner(&self, owner: Option<Rc<NpcShip>>) {
        self.set_owner_own(owner);
    }
    fn destruct(&self) {
        self.release_target();
        self.directives.base.borrow_mut().clear();
        behavior_task_destruct(self);
    }
}
