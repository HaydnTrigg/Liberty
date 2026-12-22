use crate::ClientConfig;
use crate::ClientMain;
use crate::ConfigOption;
use crate::bases::ClientObjectsTrait;
use crate::common::ArchetypeClientIniSound;
use crate::common::ArchetypeClientShip;
use crate::common::ArchetypeClientSoundArchetype;
use crate::common::EffectArchetype;
use crate::common::EngineLightBase;
use crate::common::FrameTiming;
use crate::common::ObjectHandle;
use crate::common::ObjectHandleBase;
use crate::common::ScreenFade;
use crate::common::Sound;
use crate::common::SoundSource;
use crate::flight::ActivateMode;
use crate::flight::ClientEquippedObject;
use crate::flight::ClientEquippedObjectBase;
use crate::flight::ClientGameObject;
use crate::flight::ClientGameObjectBase;
use crate::flight::ClientSimple;
use crate::flight::ClientSimpleBase;
use crate::flight::ClientSolar;
use crate::flight::CollisionContact;
use crate::flight::CreateEffectFactory;
use crate::flight::CurrentSystem;
use crate::flight::EffectInstance;
use crate::flight::EngineAppearance;
use crate::flight::HudDamageIndicator;
use crate::flight::JumpEffect;
use crate::flight::JumpState;
use crate::flight::LodLevel;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::flight::ObjectLod;
use crate::flight::PlayerTradelaneEvent;
use crate::flight::ShipKeyCommand;
use crate::flight::ShipLaneState;
use crate::flight::Space;
use crate::flight::ThrusterSound;
use crate::flight::TradeLane;
use crate::flight::client_game_object::ClientObjectCast;
use crate::flight::notification_as;
use crate::flight::same_client_object;
use crate::interface::KeyMap;
use crate::interface::UserCommand;
use crate::interface::WindowManager;
use crate::screens::Messaging;
use crate::screens::NeuroNetArrivalText;
use crate::screens::Player;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::cameras::Visibility;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Quaternion;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::HardpointInfo;
use liberty_game::GameRandom;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeId;
use liberty_game::common::ArchetypeRoot;
use liberty_game::common::ArchetypeShip;
use liberty_game::common::BaseId;
use liberty_game::common::BehaviorEvent;
use liberty_game::common::BehaviorEventBase;
use liberty_game::common::CargoEquip;
use liberty_game::common::ClientId;
use liberty_game::common::CommonObjectLink;
use liberty_game::common::ControlExclusion;
use liberty_game::common::DamageCause;
use liberty_game::common::DamageList;
use liberty_game::common::DockCancelReason;
use liberty_game::common::EngineEquip;
use liberty_game::common::Equip;
use liberty_game::common::EquipStatus;
use liberty_game::common::EquipType;
use liberty_game::common::EquipmentItemVector;
use liberty_game::common::EquipmentValue;
use liberty_game::common::EquipmentValueType;
use liberty_game::common::EquippedObject;
use liberty_game::common::EquippedObjectBase;
use liberty_game::common::FormationRequestResult;
use liberty_game::common::GameConstants;
use liberty_game::common::GameMode;
use liberty_game::common::GameObject;
use liberty_game::common::GameObjectBase;
use liberty_game::common::GameObjectClass;
use liberty_game::common::Hierarchy;
use liberty_game::common::ICommonObjectLink;
use liberty_game::common::INotify;
use liberty_game::common::IRemotePhysicsSimulation;
use liberty_game::common::IRequestCallback;
use liberty_game::common::IWatchable;
use liberty_game::common::IdString;
use liberty_game::common::LinkedSpaceObject;
use liberty_game::common::LinkedSpaceObjectBase;
use liberty_game::common::Loot;
use liberty_game::common::MotionEstimateThrustEquipType;
use liberty_game::common::NicknameId;
use liberty_game::common::ObjectAction;
use liberty_game::common::ObjectActionBase;
use liberty_game::common::ObjectId;
use liberty_game::common::ObjectResult;
use liberty_game::common::ObjectType;
use liberty_game::common::ObjectTypeSet;
use liberty_game::common::PhysicsSystem;
use liberty_game::common::PhysicsSystemControllerState;
use liberty_game::common::PhysicsSystemIController;
use liberty_game::common::ReadOnlySpaceObject;
use liberty_game::common::ReadOnlySpaceObjectBase;
use liberty_game::common::ReadOnlySpaceObjectCargoEnumerator;
use liberty_game::common::RemotePhysicsSimulationState;
use liberty_game::common::ScanList;
use liberty_game::common::ScannerEquip;
use liberty_game::common::Ship;
use liberty_game::common::SimpleObject;
use liberty_game::common::SimpleObjectBase;
use liberty_game::common::Solar;
use liberty_game::common::SpaceObject;
use liberty_game::common::SpaceObjectBase;
use liberty_game::common::StrafeDirection;
use liberty_game::common::SubObjectIds;
use liberty_game::common::SystemId;
use liberty_game::common::TerminalType;
use liberty_game::common::UpdateLevel;
use liberty_game::common::WatchableState;
use liberty_game::common::Watcher;
use liberty_game::common::ai::BehaviorType;
use liberty_game::common::ai::DyingEvent;
use liberty_game::common::notifications::BayDoorsNotification;
use liberty_game::common::notifications::CargoDecayedNotification;
use liberty_game::common::notifications::CollisionGroupDamagedNotification;
use liberty_game::common::notifications::EquipDecayedNotification;
use liberty_game::common::notifications::Notification;
use liberty_game::server::ActivateCruiseRequest;
use liberty_game::server::ActivateThrustersRequest;
use liberty_game::server::DestroyType;
use liberty_game::server::DockHostResponse;
use liberty_game::server::GoTradelaneRequest;
use liberty_game::server::JettisonCargoRequest;
use liberty_game::server::SetTargetRequest;
use liberty_game::server::StateGraphs;
use liberty_game::server::StateGraphsGraphType;
use liberty_game::server::space::ShipRequest;
use liberty_game::server::space::link_owner;
use liberty_physics::world::IPhysicsControllerUser;
use liberty_platform::Log;
use liberty_rendering::interop::RenderHost;
use liberty_rendering::materials::MaterialBase;
use liberty_rendering::materials::appearance::AppearanceMaterial;
use liberty_rendering::materials::appearance::AppearanceValue;
use liberty_rendering::meshes::LodMode;
use liberty_rendering::meshes::RenderOptions;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static CLIENT_SHIP_DISABLE_COLLIDE_OPTION: Cell<i32> = Cell::new(Default::default());
    static CLIENT_SHIP_DISABLE_COLLIDE_OPTION_READ: Cell<bool> = Cell::new(Default::default());
    static CLIENT_SHIP_CARGO_EXPIRED: u32 = NicknameId::create(Some("cargo_expired"));
    static CLIENT_SHIP_WEAPON_EXPIRED: u32 = NicknameId::create(Some("weapon_expired"));
    static CLIENT_SHIP_HULL_BREACH_IMMINENT: u32 = NicknameId::create(Some("hull_breach_imminent"));
    static CLIENT_SHIP_ENGINE_CRITICAL: u32 = NicknameId::create(Some("engine_critical"));
    static CLIENT_SHIP_DANGER: u32 = NicknameId::create(Some("danger"));
    static CLIENT_SHIP_ENTERING_SUN_CORONA: u32 = NicknameId::create(Some("entering_sun_corona"));
    static CLIENT_SHIP_ENTERING_ATMOSPHERE: u32 = NicknameId::create(Some("entering_atmosphere"));
    static CLIENT_SHIP_TRADE_LANE_DISRUPTED: u32 = NicknameId::create(Some("nnvoice_trade_lane_disrupted"));
    static CLIENT_SHIP_DOCK_GRANTED: u32 = NicknameId::create(Some("dock_granted"));
    static CLIENT_SHIP_DOCK_DENIED_HOSTILE: u32 = NicknameId::create(Some("dock_denied_hostile"));
    static CLIENT_SHIP_DOCK_DENIED_LOCKED: u32 = NicknameId::create(Some("dock_denied_locked"));
    static CLIENT_SHIP_CANNOT_DOCK: u32 = NicknameId::create(Some("cannot_dock"));
    static CLIENT_SHIP_WAITING_TO_DOCK: u32 = NicknameId::create(Some("waiting_to_dock"));
    static CLIENT_SHIP_DOCK_TOO_FAR: u32 = NicknameId::create(Some("nnv_dock_too_far"));
    static CLIENT_SHIP_FORMATION_LOST: u32 = NicknameId::create(Some("nnv_formation_lost"));
    static CLIENT_SHIP_JUMP_FADE_OUT_READY: Cell<bool> = const { Cell::new(true) };
}

pub struct ClientShip {
    pub this: Weak<Self>,
    pub base: ClientEquippedObjectBase,
    pub remote: RefCell<Option<Rc<ClientShipRemoteSync>>>,
    pub seconds_until_bays_close: Cell<f32>,
    pub open_bays: Cell<i32>,
    pub request_callback: RefCell<Option<Rc<dyn IRequestCallback>>>,
    pub thruster_sound: RefCell<Option<Rc<ThrusterSound>>>,
    pub atmosphere_burn_effect: Rc<EffectInstance>,
    pub pilot_archetype: RefCell<Option<Rc<dyn ArchetypeRoot>>>,
    pub pilot: Rc<dyn ObjectHandle>,
    pub pilot_transform: Cell<Transform>,
    pub fire_failed_sound_archetype: RefCell<Option<Rc<dyn ArchetypeClientSoundArchetype>>>,
    pub fire_failed_source: RefCell<Option<Rc<dyn SoundSource>>>,
    pub fire_failed_timer: Cell<f32>,
    pub hull_breach_warned: Cell<bool>,
    pub jump_state: Cell<JumpState>,
    pub arrival_point_set: Cell<bool>,
    pub lane_state: Rc<ShipLaneState>,
    pub jump_effect: RefCell<Option<Rc<JumpEffect>>>,
    pub hull_hit: Cell<bool>,
    pub shield_hit: Cell<bool>,
    pub trade_requested: Cell<bool>,
    pub landing: Cell<bool>,
}

impl ClientShip {
    fn disable_collide_option() -> i32 {
        CLIENT_SHIP_DISABLE_COLLIDE_OPTION.with(Cell::get)
    }
    fn set_disable_collide_option(value: i32) {
        CLIENT_SHIP_DISABLE_COLLIDE_OPTION.with(|cell| cell.set(value));
    }
    fn disable_collide_option_read() -> bool {
        CLIENT_SHIP_DISABLE_COLLIDE_OPTION_READ.with(Cell::get)
    }
    fn set_disable_collide_option_read(value: bool) {
        CLIENT_SHIP_DISABLE_COLLIDE_OPTION_READ.with(|cell| cell.set(value));
    }
    pub fn cargo_expired() -> u32 {
        CLIENT_SHIP_CARGO_EXPIRED.with(|id| *id)
    }
    pub fn weapon_expired() -> u32 {
        CLIENT_SHIP_WEAPON_EXPIRED.with(|id| *id)
    }
    pub fn hull_breach_imminent() -> u32 {
        CLIENT_SHIP_HULL_BREACH_IMMINENT.with(|id| *id)
    }
    pub fn engine_critical() -> u32 {
        CLIENT_SHIP_ENGINE_CRITICAL.with(|id| *id)
    }
    pub fn danger() -> u32 {
        CLIENT_SHIP_DANGER.with(|id| *id)
    }
    pub fn entering_sun_corona() -> u32 {
        CLIENT_SHIP_ENTERING_SUN_CORONA.with(|id| *id)
    }
    pub fn entering_atmosphere() -> u32 {
        CLIENT_SHIP_ENTERING_ATMOSPHERE.with(|id| *id)
    }
    pub fn trade_lane_disrupted() -> u32 {
        CLIENT_SHIP_TRADE_LANE_DISRUPTED.with(|id| *id)
    }
    pub fn dock_granted() -> u32 {
        CLIENT_SHIP_DOCK_GRANTED.with(|id| *id)
    }
    pub fn dock_denied_hostile() -> u32 {
        CLIENT_SHIP_DOCK_DENIED_HOSTILE.with(|id| *id)
    }
    pub fn dock_denied_locked() -> u32 {
        CLIENT_SHIP_DOCK_DENIED_LOCKED.with(|id| *id)
    }
    pub fn cannot_dock() -> u32 {
        CLIENT_SHIP_CANNOT_DOCK.with(|id| *id)
    }
    pub fn waiting_to_dock() -> u32 {
        CLIENT_SHIP_WAITING_TO_DOCK.with(|id| *id)
    }
    pub fn dock_too_far() -> u32 {
        CLIENT_SHIP_DOCK_TOO_FAR.with(|id| *id)
    }
    pub fn formation_lost() -> u32 {
        CLIENT_SHIP_FORMATION_LOST.with(|id| *id)
    }
    pub const LAND_TIME: f32 = 3.0;
    pub const HULL_BREACH_HEALTH: f32 = 0.2;
    pub const JUMP_FADE_OUT_TIME: f32 = 1.5;
    pub const JUMP_FADE_IN_TIME: f32 = 1.5;
    pub fn jump_fade_out_ready() -> bool {
        CLIENT_SHIP_JUMP_FADE_OUT_READY.with(Cell::get)
    }
    pub fn set_jump_fade_out_ready(value: bool) {
        CLIENT_SHIP_JUMP_FADE_OUT_READY.with(|cell| cell.set(value));
    }
    pub fn new() -> Rc<Self> {
        link_owner(Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: {
                let base = ClientEquippedObjectBase::new(ObjectKind::Ship);
                base.base.base.zone_timer.set(GameRandom::next_single());
                base
            },
            remote: RefCell::new(None),
            seconds_until_bays_close: Cell::new(0.0),
            open_bays: Cell::new(0),
            request_callback: RefCell::new(None),
            thruster_sound: RefCell::new(None),
            atmosphere_burn_effect: EffectInstance::new(),
            pilot_archetype: RefCell::new(None),
            pilot: ObjectHandleBase::new_rc(),
            pilot_transform: Cell::new(Transform::identity()),
            fire_failed_sound_archetype: RefCell::new(None),
            fire_failed_source: RefCell::new(None),
            fire_failed_timer: Cell::new(0.0),
            hull_breach_warned: Cell::new(false),
            jump_state: Cell::new(JumpState::None),
            arrival_point_set: Cell::new(false),
            lane_state: ShipLaneState::new(),
            jump_effect: RefCell::new(None),
            hull_hit: Cell::new(false),
            shield_hit: Cell::new(false),
            trade_requested: Cell::new(false),
            landing: Cell::new(false),
        }))
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn cast(game_object: &Rc<dyn ClientGameObject>) -> Option<Rc<ClientShip>> {
        if game_object.client_game_object_base().kind == ObjectKind::Ship {
            Some(game_object.require_client())
        } else {
            None
        }
    }
    fn is_player_ship(&self) -> bool {
        same_client_object(Some(&self.rc()), Space::get_player().as_ref())
    }
    fn set_control_exclusion(ship: &Rc<Ship>, exclusion: ControlExclusion) {
        ship.equipped_object_base().control_exclusion.set(exclusion);
    }
    fn exclude_all_control(ship: &Rc<Ship>) {
        if ship.equipped_object_base().control_exclusion.get().any() {
            Self::set_control_exclusion(ship, ControlExclusion::none());
        }
        Self::set_control_exclusion(ship, ControlExclusion::all());
    }
    fn delete_jump_effect(&self) {
        let jump_effect = self.jump_effect.borrow().clone();
        if let Some(jump_effect) = jump_effect {
            jump_effect.delete();
        }
        *self.jump_effect.borrow_mut() = None;
    }
    pub fn get_common_ship(&self) -> Option<Rc<Ship>> {
        Ship::cast_game_object_2(
            self.linked_space_object_base()
                .link
                .common_object()
                .as_ref(),
        )
    }
    pub fn get_ship_archetype(&self) -> Option<Rc<ArchetypeShip>> {
        Some(self.common_ship().ship_archetype())
    }
    pub fn required_jump_effect(&self) -> Rc<JumpEffect> {
        self.jump_effect
            .borrow()
            .clone()
            .expect("The ship has no jump effect.")
    }
    pub fn jump_out(&self, gate: Option<&Rc<dyn ClientGameObject>>) {
        self.delete_jump_effect();
        let jump_effect = JumpEffect::new_gate(
            &self.rc(),
            gate.map(|gate| gate.require_client::<ClientSolar>())
                .as_ref(),
        );
        *self.jump_effect.borrow_mut() = Some(jump_effect);

        let mut r#type = ObjectType::None;
        if let Some(gate) = gate {
            gate.query_object_type(&mut r#type);
        }
        self.set_jump_state(JumpState::JumpOut);
        self.client_game_object_base().actions.add(Some(
            &(ClientShipJumpOutAction::new(
                Some(self.rc()),
                self.required_jump_effect().jump_out_time.get(),
                r#type,
            ) as Rc<dyn ObjectAction>),
        ));
    }
    pub fn arrive_through_gate(&self, position: Vector, orientation: Matrix3) {
        self.arrival_point_set.set(true);
        if self.is_player_ship() {
            let jump_effect = self.required_jump_effect();
            jump_effect.arrival_position.set(position);
            jump_effect.arrival_orientation.set(orientation);
            Space::set_camera_cut();
            return;
        }

        self.delete_jump_effect();
        let jump_effect = JumpEffect::new(&self.rc());
        *self.jump_effect.borrow_mut() = Some(jump_effect.clone());
        jump_effect.arrival_position.set(position);
        jump_effect.arrival_orientation.set(orientation);
        self.set_jump_state(JumpState::JumpIn);
    }
    pub fn leave_through(&self, gate: &Rc<dyn ClientGameObject>) {
        let system = gate
            .required_common_object()
            .downcast::<Solar>()
            .expect("Specified cast is not valid.")
            .get_destination_system();
        Space::set_pending_system(system);
    }
    pub fn arrive_from_airlock(&self, position: Vector, orientation: Matrix3) {
        self.common_ship().airlock_in(position, orientation);
        if self.is_player_ship() {
            Space::end_docking();
            Self::set_control_exclusion(&self.common_ship(), ControlExclusion::none());
        }
    }
    pub fn set_jump_state(&self, state: JumpState) {
        let jump_effect = self.jump_effect.borrow().clone();
        match state {
            JumpState::None => {
                self.delete_jump_effect();
                if self.jump_state.get() == JumpState::Done && self.is_player_ship() {
                    Self::set_control_exclusion(&self.common_ship(), ControlExclusion::none());
                    WindowManager::set_neuro_net_dialog_open(false);
                }
            }
            JumpState::JumpOut => {
                if let Some(jump_effect) = jump_effect {
                    jump_effect.jump_out();
                }
                if self.is_player_ship() {
                    Space::set_view("player");
                    Self::exclude_all_control(&self.common_ship());
                    WindowManager::set_neuro_net_dialog_open(true);
                }
                self.common_ship().set_target(None);
            }
            JumpState::OutTunnel => {
                if let Some(jump_effect) = jump_effect {
                    jump_effect.tunnel_out();
                }
                let actions = &self.client_game_object_base().actions;
                if let Some(action) = actions.find(Some("JumpOut")) {
                    actions.remove(Some(&action));
                }
                if !self.is_player_ship() {
                    self.set_vanished(true);
                    if GameMode::is_single_player() {
                        let common_ship = self.common_ship();
                        common_ship.launch_clear.set(true);
                        common_ship.add_reference();
                        if common_ship.release() != 1 {
                            common_ship.set_owner_player(ClientId::none());
                            Self::set_control_exclusion(&common_ship, ControlExclusion::none());
                        }
                    }
                }
            }
            JumpState::InTunnel => {
                if let Some(jump_effect) = jump_effect {
                    Space::set_pending_system(jump_effect.destination_system);
                }
            }
            JumpState::JumpIn => {
                if let Some(jump_effect) = jump_effect {
                    if self.get_id() == Player::ship_id() {
                        self.common_ship().jump_in(
                            Some(&self.space_object_rc()),
                            jump_effect.arrival_position.get(),
                            jump_effect.arrival_orientation.get(),
                            jump_effect.jump_in_time.get(),
                        );
                        jump_effect.tunnel_in();
                    } else {
                        self.common_ship().beam_object(
                            jump_effect.arrival_position.get(),
                            jump_effect.arrival_orientation.get(),
                            false,
                        );
                    }
                }
                self.common_ship().set_target(None);
                self.arrival_point_set.set(false);
            }
            JumpState::Done => {
                self.required_jump_effect().jump_done();
                if self.get_id() == Player::ship_id() {
                    NeuroNetArrivalText::show_system();
                }
            }
        }

        let jump_effect = self.jump_effect.borrow().clone();
        if let Some(jump_effect) = jump_effect {
            jump_effect.time_in_state.set(0.0);
        }
        self.jump_state.set(state);
    }
    pub fn land(&self, target: Option<&Rc<dyn ClientGameObject>>, base: BaseId) {
        self.landing.set(true);
        if let Some(target) = target {
            let solar: Rc<dyn EquippedObject> = target
                .required_common_object()
                .downcast::<Solar>()
                .expect("Specified cast is not valid.");
            self.client_game_object_base().actions.add(Some(
                &(ClientShipLandAction::new(Some(self.rc()), &solar) as Rc<dyn ObjectAction>),
            ));
            self.set_axis_throttle(Vector::new(0.0, 0.0, 0.0));
            if self.is_player_ship() {
                if !Space::is_docking_view() {
                    let mut camera = Transform::identity();
                    if Self::find_dock_camera(target, Some("HPDockCam"), 0, &mut camera) {
                        Space::release_status_keys();
                        Space::set_docking_camera(camera);
                    }
                }
                Space::fade_out_docking_camera(Self::LAND_TIME);
            }
        } else if self.is_player_ship() {
            if base == BaseId::none() {
                Log::error("Cannot land: no base");
            }
            Space::set_pending_base(base);
            ScreenFade::set_alpha_f32(1.0);
        } else {
            self.set_vanished(true);
        }
    }
    pub fn launch(&self, from: Option<&Rc<dyn ClientGameObject>>, dock: u32) {
        if self.get_id() != Player::ship_id() {
            return;
        }

        let origin = from.expect("The ship is launched from no dock.");
        let origin_object = origin
            .required_common_object()
            .as_equipped_object()
            .expect("Specified cast is not valid.");
        self.common_ship()
            .launch(Some(&self.space_object_rc()), &origin_object, dock as i32);
        CurrentSystem::set_collision_delay(7.0);
        if self.is_player_ship() {
            let mut camera = Transform::identity();
            let found = Self::find_dock_camera(origin, Some("HPLaunchCam"), dock, &mut camera)
                || Self::find_dock_camera(origin, Some("HPDockCam"), dock, &mut camera);
            Space::release_status_keys();
            if found {
                Space::set_docking_camera(camera);
            } else {
                Space::set_view("player");
            }
        }
    }
    pub fn play_jettison_sound(&self) {
        let sound = GameConstants::cargo_jettisoned_sound();
        if sound.is_empty() {
            return;
        }
        Self::play_at_bay(&self.rc(), ArchetypeClientIniSound::find(sound));
    }
    pub fn load_pilot(&self, name: IdString) {
        if name.is_empty() {
            return;
        }

        let mut part = None;
        let mut seat = HardpointInfo::default();
        if !Hierarchy::find_hardpoint_in_parent_space(
            self.get_instance().as_ref(),
            Some("HpPilot"),
            &mut part,
            &mut seat,
        ) {
            return;
        }

        let pilot_archetype = Archetype::get_simple(ArchetypeId::new(name.id));
        *self.pilot_archetype.borrow_mut() = pilot_archetype.clone();
        let Some(pilot_archetype) = pilot_archetype else {
            return;
        };
        pilot_archetype.load();
        pilot_archetype.required_client_object().load();

        let Some(instance) = pilot_archetype.create_instance(None) else {
            return;
        };
        *self.pilot.object_handle_base().instance.borrow_mut() = Some(instance.clone());

        let mut connect = HardpointInfo::default();
        Hierarchy::find_hardpoint_in_parent_space(
            Some(&instance),
            Some("HpConnect"),
            &mut part,
            &mut connect,
        );
        self.pilot_transform
            .set(Transform::new(seat.orientation, seat.point - connect.point));
    }
    pub fn fire_failed(&self) {
        if self.fire_failed_timer.get() > 0.0 {
            return;
        }

        if self.fire_failed_sound_archetype.borrow().is_none() {
            let archetype = ArchetypeClientIniSound::find(GameConstants::fire_failed_sound());
            *self.fire_failed_sound_archetype.borrow_mut() = archetype.clone();
            if let Some(archetype) = archetype {
                archetype.add_ref();
            }
        }
        let archetype = self.fire_failed_sound_archetype.borrow().clone();
        if archetype.is_some() {
            let mut source = self.fire_failed_source.borrow().clone();
            match &source {
                None => {
                    Sound::play_instance(archetype.as_ref(), None, &mut source, false);
                    *self.fire_failed_source.borrow_mut() = source;
                }
                Some(source) if source.is_on() => {
                    source.set_offset(0);
                }
                Some(source) => {
                    source.play_from(archetype.as_ref(), 0);
                }
            }
        }
        self.fire_failed_timer
            .set(GameConstants::fire_failed_delay());
    }
    pub fn fire_all_forward(&self) {
        let mut direction = -self.get_orientation().get_k();
        direction.normalize();
        let mut lead = Vector::default();
        if Ship::get_target_lead_fire_position(&self.common_ship(), &mut lead) {
            direction *= (lead - self.get_position()).magnitude();
        } else {
            direction *= 1.0e10;
        }
        let target = self.get_position() + direction;
        self.fire_weapons(&[], 0, Some(target), Player::client_id());
    }
    pub fn find_nearest_enemy(&self) -> Option<Rc<dyn SpaceObject>> {
        let mut nearest = None;
        let mut nearest_distance = 1.0e9f32;
        let mut nearest_listed = None;
        let mut nearest_listed_distance = 1.0e9f32;

        let ship = self.common_ship();
        let scanner = ship
            .equipped_object_base()
            .equip_manager
            .find_first(EquipType::Scanner)?
            .downcast::<ScannerEquip>()
            .expect("Specified cast is not valid.");

        let list = scanner.scan_list.clone();
        for entry in &list.objects[..list.count.get() as usize] {
            let Some(object) = entry.get() else {
                continue;
            };
            let read_only: Rc<dyn ReadOnlySpaceObject> = object.clone();
            if !ship.is_enemy(&read_only) || object.is_dying() {
                continue;
            }
            let mut listed = false;
            if let Some(simple) = SimpleObjectBase::cast(object.get_common_object().as_ref()) {
                if let Some(client_object) =
                    ObjectDatabase::find_object_kind(Some(&read_only), ObjectKind::Any)
                {
                    listed = client_object
                        .require_client_simple()
                        .client_simple_base()
                        .listed
                        .get();
                }
                if !simple.simple_object_base().r#type.get().is_ship() && !listed {
                    continue;
                }
            }
            let distance = (object.get_position() - self.get_position()).magnitude();
            if distance < nearest_distance {
                nearest_distance = distance;
                nearest = Some(object.clone());
            }
            if listed && distance < nearest_listed_distance {
                nearest_listed_distance = distance;
                nearest_listed = Some(object);
            }
        }
        nearest_listed.or(nearest)
    }
    pub fn target_object(&self, target: Option<&Rc<dyn SpaceObject>>, target_sub_object: u16) {
        self.set_target(target, target_sub_object, Player::client_id());
        for gun in self
            .common_ship()
            .equipped_object_base()
            .equip_manager
            .equipment(EquipType::Gun, false)
        {
            crate::flight::client_equipped_object_set_gun_target(
                self,
                gun.get_id(),
                target,
                target_sub_object,
                Player::client_id(),
            );
        }
    }
    pub fn tractor_object(&self, object: Option<&Rc<dyn SpaceObject>>) {
        let Some(tractor) = self
            .common_ship()
            .equipped_object_base()
            .equip_manager
            .find_first(EquipType::Tractor)
        else {
            return;
        };
        if let Some(object) = object.filter(|_| !tractor.is_active()) {
            if Loot::cast_game_object(object.get_common_object().as_ref()).is_some() {
                self.tractor_single(tractor.get_id(), Some(object), Player::client_id());
            }
        } else {
            self.toggle_item(tractor.get_id(), false, Player::client_id());
        }
    }
    pub fn tractor_all(&self, objects: &[Rc<dyn SpaceObject>]) {
        let Some(tractor) = self
            .common_ship()
            .equipped_object_base()
            .equip_manager
            .find_first(EquipType::Tractor)
        else {
            return;
        };
        self.tractor_objects(tractor.get_id(), objects, Player::client_id());
    }
    pub fn prepare_key_command(&self, command: &Rc<ShipKeyCommand>) {
        let Some(common_ship) = self.get_common_ship() else {
            return;
        };

        let previous = match command.event.get() {
            UserCommand::PreviousItem => true,
            UserCommand::NextItem => false,
            _ => return,
        };
        let mut items: Vec<Rc<dyn Equip>> = common_ship
            .equipped_object_base()
            .equip_manager
            .equipment(EquipType::Attached, false)
            .collect();
        if previous {
            items.reverse();
        }
        command.event.set(UserCommand::ActivateItem);
        command.equipment.set(Self::next_launcher(&items));
        command.mode.set(ActivateMode::Alone);
    }
    pub fn formation_returned(&self, response: FormationRequestResult) {
        let request_callback = self.request_callback.borrow().clone();
        let Some(request_callback) = request_callback else {
            Log::warning("stale request detected");
            return;
        };

        if !request_callback.formation_response(response) {
            *self.request_callback.borrow_mut() = None;
        }
    }
    pub fn dock_returned(&self, r#type: ShipRequest, response: DockHostResponse, port: i32) {
        let request_callback = self.request_callback.borrow().clone();
        let Some(request_callback) = request_callback else {
            Log::warning("stale request detected");
            return;
        };

        if !request_callback.dock_response(r#type, response, port) {
            *self.request_callback.borrow_mut() = None;
        }

        if !self.is_player_ship() {
            return;
        }

        let mut line = 0;
        if r#type == ShipRequest::Lane {
            match response {
                DockHostResponse::ProceedDock => line = Self::dock_granted(),
                DockHostResponse::Hostile
                | DockHostResponse::AccessDenied
                | DockHostResponse::DockDenied
                | DockHostResponse::Dock => line = Self::cannot_dock(),
                _ => {}
            }
        } else if r#type == ShipRequest::Dock {
            match response {
                DockHostResponse::Hostile => line = Self::dock_denied_hostile(),
                DockHostResponse::AccessDenied => line = Self::dock_denied_locked(),
                DockHostResponse::DockDenied | DockHostResponse::Dock => line = Self::cannot_dock(),
                DockHostResponse::DockInUse => line = Self::waiting_to_dock(),
                DockHostResponse::ProceedDock => line = Self::dock_granted(),
                _ => {}
            }
        }
        if line != 0 {
            Self::say(line);
        }
    }
    pub fn get_dock_camera(
        object: &Rc<dyn ClientGameObject>,
        dock: u32,
        camera: &mut Transform,
    ) -> bool {
        Self::find_dock_camera(object, Some("HPDockCam"), dock, camera)
    }
    pub fn say(line: u32) {
        Messaging::say(line);
    }
    pub fn find_bay(ship: &Rc<ClientShip>, bay: &mut HardpointInfo) {
        let mut part = None;
        let hardpoint = ship
            .common_ship()
            .ship_archetype()
            .bay_surface_hardpoint
            .borrow()
            .value();
        if hardpoint.is_empty()
            || !Hierarchy::find_hardpoint_in_parent_space(
                ship.get_instance().as_ref(),
                Some(&hardpoint),
                &mut part,
                bay,
            )
        {
            bay.point = Vector::new(0.0, 0.0, 0.0);
            bay.orientation = Matrix3::identity();
        }
    }
    pub fn play_at_bay(
        ship: &Rc<ClientShip>,
        sound: Option<Rc<dyn ArchetypeClientSoundArchetype>>,
    ) {
        let mut bay = HardpointInfo::default();
        Self::find_bay(ship, &mut bay);
        let effect = EffectArchetype::new();
        *effect.sound_effect.borrow_mut() = sound;
        let transform = Transform::new(bay.orientation, bay.point);
        CreateEffectFactory::basic().create_archetype_owner_engine_instance(
            Some(&effect),
            Some(&ship.space_object_rc()),
            ship.get_instance().as_ref(),
            transform,
            None,
        );
        effect.delete();
    }
    pub fn get_appearance_value(
        instance: Option<&Rc<EngineInstance>>,
        value: &mut AppearanceValue,
    ) {
        *value = RenderHost::appearance()
            .get_value(instance)
            .unwrap_or_default();
    }
    pub fn find_dock_camera(
        object: &Rc<dyn ClientGameObject>,
        kind: Option<&str>,
        dock: u32,
        camera: &mut Transform,
    ) -> bool {
        let letter = char::from_u32(u32::from('A').wrapping_add(dock) & 0xffff)
            .unwrap_or(char::REPLACEMENT_CHARACTER);
        let name = format!("{}{letter}", kind.unwrap_or(""));
        object.get_hardpoint_orientation(
            Some(&name),
            &mut camera.translation,
            &mut camera.orientation,
        ) == ObjectResult::Ok
    }
    pub fn lerp(start: f32, end: f32, fraction: f32) -> f32 {
        (end - start) * fraction + start
    }
    pub fn tell_dying(watcher: &Rc<Watcher<Rc<dyn SpaceObject>>>, ship: ObjectId) {
        let Some(object) = watcher
            .get()
            .filter(|object| Space::is_player_ship(object.get_id()))
        else {
            return;
        };
        if let Some(behavior) = object
            .required_common_object()
            .downcast::<Ship>()
            .expect("Specified cast is not valid.")
            .get_behavior_interface()
        {
            let dying = Rc::new_cyclic(|this| DyingEvent {
                this: this.clone(),
                base: BehaviorEventBase::new(),
                ship,
            });
            behavior.receive(&(dying as Rc<dyn BehaviorEvent>));
        }
    }
    pub fn next_launcher(items: &[Rc<dyn Equip>]) -> u16 {
        if items.is_empty() {
            return SubObjectIds::NONE;
        }
        let Some(index) = items
            .iter()
            .position(|item| item.as_launcher_equip().is_some() && item.is_active())
        else {
            return items[0].get_id();
        };
        let next = &items[(index + 1) % items.len()];
        if Rc::ptr_eq(next, &items[index]) {
            SubObjectIds::NONE
        } else {
            next.get_id()
        }
    }
    pub fn common_ship(&self) -> Rc<Ship> {
        self.get_common_ship()
            .expect("The client object is linked to no ship.")
    }
}

impl ReadOnlySpaceObject for ClientShip {
    fn read_only_space_object_base(&self) -> &ReadOnlySpaceObjectBase {
        &self.base.base.base.base.base.base
    }
    fn read_only_space_object_rc(&self) -> Rc<dyn ReadOnlySpaceObject> {
        self.rc()
    }
    fn get_position(&self) -> Vector {
        liberty_game::common::linked_space_object_get_position(self)
    }
    fn get_velocity(&self) -> Vector {
        liberty_game::common::linked_space_object_get_velocity(self)
    }
    fn get_angular_velocity(&self) -> Vector {
        liberty_game::common::linked_space_object_get_angular_velocity(self)
    }
    fn get_orientation(&self) -> Matrix3 {
        liberty_game::common::linked_space_object_get_orientation(self)
    }
    fn get_transform(&self) -> Transform {
        liberty_game::common::linked_space_object_get_transform(self)
    }
    fn get_center_of_mass(&self) -> Vector {
        liberty_game::common::linked_space_object_get_center_of_mass(self)
    }
    fn get_sub_object_center_of_mass(
        &self,
        sub_object_id: u16,
        center: &mut Vector,
    ) -> ObjectResult {
        liberty_game::common::linked_space_object_get_sub_object_center_of_mass(
            self,
            sub_object_id,
            center,
        )
    }
    fn get_instance(&self) -> Option<Rc<EngineInstance>> {
        liberty_game::common::linked_space_object_get_instance(self)
    }
    fn get_id(&self) -> ObjectId {
        crate::flight::client_game_object_get_id(self)
    }
    fn get_archetype_extents(&self, minimum: &mut Vector, maximum: &mut Vector) -> ObjectResult {
        liberty_game::common::linked_space_object_get_archetype_extents(self, minimum, maximum)
    }
    fn get_physical_radius(&self, radius: &mut f32, center: &mut Vector) -> ObjectResult {
        liberty_game::common::linked_space_object_get_physical_radius(self, radius, center)
    }
    fn get_mass(&self) -> f32 {
        liberty_game::common::linked_space_object_get_mass(self)
    }
    fn is_targetable(&self) -> bool {
        liberty_game::common::linked_space_object_is_targetable(self)
    }
    fn is_dying(&self) -> bool {
        crate::flight::client_equipped_object_is_dying(self)
    }
    fn get_status(&self, hit_points: &mut f32) {
        liberty_game::common::linked_space_object_get_status(self, hit_points)
    }
    fn get_status_max_hit_points(&self, hit_points: &mut f32, max_hit_points: &mut f32) {
        liberty_game::common::linked_space_object_get_status_max_hit_points(
            self,
            hit_points,
            max_hit_points,
        )
    }
    fn get_shield_status(&self, health: &mut f32) {
        liberty_game::common::linked_space_object_get_shield_status(self, health)
    }
    fn get_shield_status_max_health(&self, health: &mut f32, max_health: &mut f32) -> ObjectResult {
        liberty_game::common::linked_space_object_get_shield_status_max_health(
            self, health, max_health,
        )
    }
    fn get_throttle(&self, throttle: &mut f32) {
        liberty_game::common::linked_space_object_get_throttle(self, throttle)
    }
    fn get_axis_throttle(&self, throttle: &mut Vector) -> ObjectResult {
        liberty_game::common::linked_space_object_get_axis_throttle(self, throttle)
    }
    fn get_nudge_vector(&self, nudge: &mut Vector) -> ObjectResult {
        liberty_game::common::linked_space_object_get_nudge_vector(self, nudge)
    }
    fn get_strafe_direction(&self, direction: &mut StrafeDirection) -> ObjectResult {
        liberty_game::common::linked_space_object_get_strafe_direction(self, direction)
    }
    fn is_cruise_active(&self, active: &mut bool) -> ObjectResult {
        liberty_game::common::linked_space_object_is_cruise_active(self, active)
    }
    fn is_cruise_active_charging(&self, active: &mut bool, charging: &mut bool) {
        liberty_game::common::linked_space_object_is_cruise_active_charging(self, active, charging)
    }
    fn are_thrusters_active(&self, active: &mut bool) {
        liberty_game::common::linked_space_object_are_thrusters_active(self, active)
    }
    fn get_attitude_towards(
        &self,
        attitude: &mut f32,
        other: Option<&Rc<dyn ReadOnlySpaceObject>>,
    ) -> ObjectResult {
        liberty_game::common::linked_space_object_get_attitude_towards(self, attitude, other)
    }
    fn get_attitude_towards_symmetrical(
        &self,
        attitude: &mut f32,
        other: Option<&Rc<dyn ReadOnlySpaceObject>>,
        other_attitude: &mut f32,
    ) -> ObjectResult {
        liberty_game::common::linked_space_object_get_attitude_towards_symmetrical(
            self,
            attitude,
            other,
            other_attitude,
        )
    }
    fn get_target(&self, target: &mut Option<Rc<dyn SpaceObject>>) -> ObjectResult {
        liberty_game::common::linked_space_object_get_target(self, target)
    }
    fn get_subtarget(&self, sub_object_id: &mut u16) {
        liberty_game::common::linked_space_object_get_subtarget(self, sub_object_id)
    }
    fn query_object_type(&self, r#type: &mut ObjectType) -> ObjectResult {
        liberty_game::common::linked_space_object_query_object_type(self, r#type)
    }
    fn get_base(&self, base: &mut BaseId) {
        liberty_game::common::linked_space_object_get_base(self, base)
    }
    fn get_dock_target(&self, target: &mut BaseId) {
        liberty_game::common::linked_space_object_get_dock_target(self, target)
    }
    fn get_scanner_interference(&self) -> f32 {
        liberty_game::common::linked_space_object_get_scanner_interference(self)
    }
    fn enumerate_cargo(&self, enumerator: &Rc<dyn ReadOnlySpaceObjectCargoEnumerator>) {
        liberty_game::common::linked_space_object_enumerate_cargo(self, enumerator)
    }
    fn get_formation_offset(&self, offset: &mut Vector) {
        liberty_game::common::linked_space_object_get_formation_offset(self, offset)
    }
    fn get_formation_leader(&self, leader: &mut Option<Rc<dyn SpaceObject>>) {
        liberty_game::common::linked_space_object_get_formation_leader(self, leader)
    }
    fn get_follow_offset(&self, offset: &mut Vector) {
        liberty_game::common::linked_space_object_get_follow_offset(self, offset)
    }
    fn get_follow_leader(&self, leader: &mut Option<Rc<dyn SpaceObject>>) {
        liberty_game::common::linked_space_object_get_follow_leader(self, leader)
    }
    fn is_player(&self) -> bool {
        liberty_game::common::linked_space_object_is_player(self)
    }
    fn get_hardpoint_orientation(
        &self,
        name: Option<&str>,
        position: &mut Vector,
        orientation: &mut Matrix3,
    ) -> ObjectResult {
        liberty_game::common::linked_space_object_get_hardpoint_orientation(
            self,
            name,
            position,
            orientation,
        )
    }
    fn has_dock_hardpoints(&self) -> bool {
        liberty_game::common::linked_space_object_has_dock_hardpoints(self)
    }
    fn get_dock_hardpoints(
        &self,
        index: i32,
        r#type: &mut TerminalType,
        dock: &mut Transform,
        first_approach: &mut Transform,
        second_approach: &mut Transform,
        radius: &mut f32,
    ) {
        liberty_game::common::linked_space_object_get_dock_hardpoints(
            self,
            index,
            r#type,
            dock,
            first_approach,
            second_approach,
            radius,
        )
    }
    fn get_time_to_accelerate(
        &self,
        throttle: f32,
        start_speed: f32,
        end_speed: f32,
        thrust: MotionEstimateThrustEquipType,
    ) -> f32 {
        liberty_game::common::linked_space_object_get_time_to_accelerate(
            self,
            throttle,
            start_speed,
            end_speed,
            thrust,
        )
    }
    fn get_distance_traveled(
        &self,
        throttle: f32,
        start_speed: f32,
        time: f32,
        thrust: MotionEstimateThrustEquipType,
    ) -> f32 {
        liberty_game::common::linked_space_object_get_distance_traveled(
            self,
            throttle,
            start_speed,
            time,
            thrust,
        )
    }
    fn get_projected_throttle(&self, speed: f32, thrust: MotionEstimateThrustEquipType) -> f32 {
        liberty_game::common::linked_space_object_get_projected_throttle(self, speed, thrust)
    }
    fn get_speed(&self, throttle: f32, thrust: MotionEstimateThrustEquipType) -> f32 {
        liberty_game::common::linked_space_object_get_speed(self, throttle, thrust)
    }
    fn get_initial_speed_to_coast_distance(&self, distance: f32, cruise: bool) -> f32 {
        liberty_game::common::linked_space_object_get_initial_speed_to_coast_distance(
            self, distance, cruise,
        )
    }
    fn get_time_to_accelerate_angularly(
        &self,
        throttle_x: f32,
        throttle_y: f32,
        start_speed: f32,
        end_speed: f32,
    ) -> f32 {
        liberty_game::common::linked_space_object_get_time_to_accelerate_angularly(
            self,
            throttle_x,
            throttle_y,
            start_speed,
            end_speed,
        )
    }
    fn get_angular_distance_traveled_throttle_x_throttle_y(
        &self,
        throttle_x: f32,
        throttle_y: f32,
        start_speed: f32,
        time: f32,
    ) -> f32 {
        liberty_game::common::linked_space_object_get_angular_distance_traveled_throttle_x_throttle_y(self, throttle_x, throttle_y, start_speed, time)
    }
    fn get_angular_distance_traveled(&self, throttle_z: f32, start_speed: f32, time: f32) -> f32 {
        liberty_game::common::linked_space_object_get_angular_distance_traveled(
            self,
            throttle_z,
            start_speed,
            time,
        )
    }
    fn get_angular_speed_xy(&self, throttle_x: f32, throttle_y: f32) -> f32 {
        liberty_game::common::linked_space_object_get_angular_speed_xy(self, throttle_x, throttle_y)
    }
    fn get_angular_speed_z(&self, throttle_z: f32) -> f32 {
        liberty_game::common::linked_space_object_get_angular_speed_z(self, throttle_z)
    }
    fn get_projected_axis_throttle_xy(&self, speed: f32) -> f32 {
        liberty_game::common::linked_space_object_get_projected_axis_throttle_xy(self, speed)
    }
    fn get_max_bank_angle(&self) -> f32 {
        liberty_game::common::linked_space_object_get_max_bank_angle(self)
    }
    fn get_scanlist(
        &self,
        list: &mut Option<Rc<ScanList>>,
        types: ObjectTypeSet,
        all: bool,
    ) -> ObjectResult {
        liberty_game::common::linked_space_object_get_scanlist(self, list, types, all)
    }
    fn get_target_lead_fire_position(&self, gun: u16, position: &mut Vector) {
        liberty_game::common::linked_space_object_get_target_lead_fire_position(self, gun, position)
    }
    fn is_pointing_at(&self, pointing: &mut bool, gun: u16, tolerance: f32) {
        liberty_game::common::linked_space_object_is_pointing_at(self, pointing, gun, tolerance)
    }
    fn can_point_at(&self, can: &mut bool, gun: u16, position: Vector, tolerance: f32) {
        liberty_game::common::linked_space_object_can_point_at(self, can, gun, position, tolerance)
    }
    fn find_equipment(&self, ids: &mut [u16], max_ids: u32, types: EquipType) -> ObjectResult {
        liberty_game::common::linked_space_object_find_equipment(self, ids, max_ids, types)
    }
    fn get_equipment_status(&self, status: &mut EquipStatus, id: u16) -> ObjectResult {
        liberty_game::common::linked_space_object_get_equipment_status(self, status, id)
    }
    fn get_equipment_value(
        &self,
        value: &mut EquipmentValue,
        id: u16,
        r#type: EquipmentValueType,
        time: f32,
    ) -> ObjectResult {
        liberty_game::common::linked_space_object_get_equipment_value(self, value, id, r#type, time)
    }
    fn scan_cargo(
        &self,
        scanner: &Rc<dyn SpaceObject>,
        cargo: &Rc<EquipmentItemVector>,
    ) -> ObjectResult {
        crate::flight::client_equipped_object_scan_cargo(self, scanner, cargo)
    }
    fn get_lane_direction(&self, transform: Transform, forward: &mut bool) -> ObjectResult {
        liberty_game::common::linked_space_object_get_lane_direction(self, transform, forward)
    }
    fn get_ring_side(&self, transform: Transform, side: &mut bool) {
        liberty_game::common::linked_space_object_get_ring_side(self, transform, side)
    }
    fn traverse_rings(&self, ring: &mut ObjectId, forward: bool) -> ObjectResult {
        liberty_game::common::linked_space_object_traverse_rings(self, ring, forward)
    }
    fn is_using_tradelane(&self, using_lane: &mut bool) {
        liberty_game::common::linked_space_object_is_using_tradelane(self, using_lane)
    }
    fn get_lane_start(
        &self,
        lane: Option<&Rc<dyn ReadOnlySpaceObject>>,
        start: &mut Option<Rc<dyn ReadOnlySpaceObject>>,
        position: &mut Vector,
        direction: &mut Vector,
    ) -> ObjectResult {
        liberty_game::common::linked_space_object_get_lane_start(
            self, lane, start, position, direction,
        )
    }
    fn generate_follow_offset(
        &self,
        leader: Option<&Rc<dyn ReadOnlySpaceObject>>,
        offset: &mut Transform,
    ) -> bool {
        liberty_game::common::linked_space_object_generate_follow_offset(self, leader, offset)
    }
    fn get_atmosphere_range(&self, range: &mut f32) {
        liberty_game::common::linked_space_object_get_atmosphere_range(self, range)
    }
    fn get_toughness(&self) -> i32 {
        liberty_game::common::linked_space_object_get_toughness(self)
    }
    fn get_behavior_id(&self) -> BehaviorType {
        liberty_game::common::linked_space_object_get_behavior_id(self)
    }
    fn get_formation_followers(
        &self,
        followers: &mut [Option<Rc<dyn SpaceObject>>],
        max_followers: u32,
    ) -> i32 {
        liberty_game::common::linked_space_object_get_formation_followers(
            self,
            followers,
            max_followers,
        )
    }
    fn get_common_object(&self) -> Option<Rc<dyn GameObject>> {
        liberty_game::common::linked_space_object_get_common_object(self)
    }
    fn as_space_object(&self) -> Option<Rc<dyn SpaceObject>> {
        Some(self.rc())
    }
}

impl SpaceObject for ClientShip {
    fn space_object_base(&self) -> &SpaceObjectBase {
        &self.base.base.base.base.base
    }
    fn space_object_rc(&self) -> Rc<dyn SpaceObject> {
        self.rc()
    }
    fn set_throttle(&self, throttle: f32) {
        self.common_ship().set_throttle(throttle);
    }
    fn set_axis_throttle(&self, throttle: Vector) {
        self.common_ship().steering.set_axis_throttle(throttle);
    }
    fn set_nudge_vector(&self, nudge: Vector) {
        self.common_ship().set_nudge_vector(nudge);
    }
    fn set_strafe_direction(&self, direction: StrafeDirection) {
        if self.common_ship().get_strafe_direction() != direction {
            for engine in self
                .common_ship()
                .equipped_object_base()
                .equip_manager
                .equipment(EquipType::Engine, false)
            {
                if !engine.is_active() {
                    self.toggle_item(engine.get_id(), true, Space::get_client_id());
                }
            }
            self.common_ship().set_strafe_direction(direction);
        }
    }
    fn set_formation_leader(&self, leader: Option<&Rc<dyn SpaceObject>>) {
        self.common_ship().formation_leader.set_t(leader);
    }
    fn set_formation_offset(&self, offset: Vector) {
        self.common_ship().formation_offset.set(offset);
    }
    fn add_formation_follower(&self, follower: Option<&Rc<dyn SpaceObject>>) {
        self.common_ship().add_formation_follower(follower);
    }
    fn remove_formation_follower(&self, follower: Option<&Rc<dyn SpaceObject>>) {
        self.common_ship().remove_formation_follower(follower);
    }
    fn get_formation_follower_count(&self) -> i32 {
        crate::flight::client_game_object_get_formation_follower_count(self)
    }
    fn set_follow_leader(&self, leader: Option<&Rc<dyn SpaceObject>>) {
        crate::flight::client_game_object_set_follow_leader(self, leader)
    }
    fn set_follow_offset(&self, offset: Vector) {
        crate::flight::client_game_object_set_follow_offset(self, offset)
    }
    fn add_follow_follower(&self, follower: &Rc<dyn SpaceObject>) {
        crate::flight::client_game_object_add_follow_follower(self, follower)
    }
    fn remove_follow_follower(&self, follower: Option<&Rc<dyn SpaceObject>>) {
        crate::flight::client_game_object_remove_follow_follower(self, follower)
    }
    fn fire_weapons(&self, guns: &[u16], count: u32, target: Option<Vector>, client: ClientId) {
        crate::flight::client_equipped_object_fire_weapons(self, guns, count, target, client)
    }
    fn jettison_cargo(&self, id: u16, count: u32, client: ClientId) {
        if client == ClientId::local() || client == Space::get_client_id() {
            let packet = JettisonCargoRequest::new();
            packet.ship.set(self.get_id());
            packet.slot.set(id);
            packet.count.set(count);
            ClientMain::server().jettison_cargo(Player::client_id(), &packet);
            return;
        }

        if let Some(cargo) = CargoEquip::cast(
            self.common_ship()
                .equipped_object_base()
                .equip_manager
                .find_by_id(id)
                .as_ref(),
        ) {
            cargo.remove_from_stack(count);
            let open = self.common_ship().open_bay();
            self.open_bays.set(self.open_bays.get() + 1);
            self.seconds_until_bays_close
                .set(self.seconds_until_bays_close.get() + (open + Ship::JETTISON_CLEARANCE_TIME));
        }
    }
    fn tractor_objects(&self, tractor: u16, objects: &[Rc<dyn SpaceObject>], client: ClientId) {
        crate::flight::client_equipped_object_tractor_objects(self, tractor, objects, client)
    }
    fn tractor_single(
        &self,
        tractor: u16,
        object: Option<&Rc<dyn SpaceObject>>,
        client: ClientId,
    ) -> ObjectResult {
        crate::flight::client_equipped_object_tractor_single(self, tractor, object, client)
    }
    fn set_gun_target(
        &self,
        gun: u16,
        target: Option<&Rc<dyn SpaceObject>>,
        sub_object_id: u16,
        client: ClientId,
    ) {
        crate::flight::client_equipped_object_set_gun_target(
            self,
            gun,
            target,
            sub_object_id,
            client,
        )
    }
    fn set_target(
        &self,
        target: Option<&Rc<dyn SpaceObject>>,
        sub_object_id: u16,
        client: ClientId,
    ) {
        let mut sub_object_id = sub_object_id;
        let local = client == ClientId::local() || client == Space::get_client_id();
        let ship = self.common_ship();
        if local {
            if target.is_some() {
                KeyMap::send_event(UserCommand::TargetChanged, false);
            }
            if !same_client_object(ship.get_target().as_ref(), target) {
                sub_object_id = SubObjectIds::NONE;
            }
        }

        if GameMode::is_single_player() && !local {
            return;
        }

        if !same_client_object(ship.get_target().as_ref(), target)
            || ship.sub_target.get() != sub_object_id
        {
            ship.set_target(target);
            ship.set_sub_target(sub_object_id);
            if local {
                let packet = SetTargetRequest::new();
                packet.ship.set(self.get_id());
                packet.slot.set(SubObjectIds::NONE);
                packet
                    .target
                    .set(target.map_or(ObjectId::none(), |target| target.get_id()));
                packet.sub_object_id.set(sub_object_id);
                ClientMain::server().set_target(Player::client_id(), &packet);
            }
        }
    }
    fn toggle_item(&self, id: u16, activate: bool, client: ClientId) {
        crate::flight::client_equipped_object_toggle_item(self, id, activate, client)
    }
    fn toggle_cruise(&self, activate: bool, disrupted: bool, client: ClientId) {
        let local = client == ClientId::local() || client == Space::get_client_id();
        if GameMode::is_single_player() && !local {
            return;
        }

        let mut has_engine = false;
        let mut changed = false;
        for engine in self
            .common_ship()
            .equipped_object_base()
            .equip_manager
            .equipment(EquipType::Engine, false)
        {
            let engine = engine
                .downcast::<EngineEquip>()
                .expect("Specified cast is not valid.");
            has_engine = true;

            if engine.cruise_engaged.get() != activate {
                changed = true;
                if activate && local {
                    self.toggle_thrusters(false, Space::get_client_id());
                }

                engine.engage_cruise(activate, disrupted);
            }
        }

        if !has_engine {
            return;
        }

        if changed && local {
            let packet = ActivateCruiseRequest::new();
            packet.ship.set(self.get_id());
            packet.activate.set(activate);
            packet.disrupted.set(disrupted);
            ClientMain::server().activate_cruise(Player::client_id(), &packet);
        }
    }
    fn toggle_thrusters(&self, activate: bool, client: ClientId) {
        let local = client == ClientId::local() || client == Space::get_client_id();
        if GameMode::is_single_player() && !local {
            return;
        }

        let equip_manager = self
            .common_ship()
            .equipped_object_base()
            .equip_manager
            .clone();
        let mut has_engine = false;
        for engine in equip_manager.equipment(EquipType::Engine, false) {
            let engine = engine
                .downcast::<EngineEquip>()
                .expect("Specified cast is not valid.");
            has_engine = true;
            if local && activate && engine.cruise_engaged.get() {
                return;
            }
        }
        if !has_engine {
            return;
        }
        if local && activate {
            for engine in equip_manager.equipment(EquipType::Engine, false) {
                if !engine.is_active() {
                    self.toggle_item(engine.get_id(), true, client);
                }
            }
        }

        let mut changed = false;
        for thruster in equip_manager.equipment(EquipType::Thruster, false) {
            if thruster.is_active() != activate {
                changed = true;
                thruster.activate(activate);
            }
        }

        if changed && local {
            let packet = ActivateThrustersRequest::new();
            packet.ship.set(self.get_id());
            packet.activate.set(activate);
            ClientMain::server().activate_thrusters(Player::client_id(), &packet);
        }
    }
    fn use_item(&self, id: u16, count: u32, client: ClientId) -> ObjectResult {
        crate::flight::client_equipped_object_use_item(self, id, count, client)
    }
    fn request_event(
        &self,
        r#type: ShipRequest,
        target: ObjectId,
        next_ring: ObjectId,
        no_timeout: bool,
        callback: Option<Rc<dyn IRequestCallback>>,
    ) {
        *self.request_callback.borrow_mut() = callback;
        ClientMain::server().request_event(
            r#type,
            self.get_id(),
            target,
            next_ring,
            no_timeout,
            Player::client_id(),
        );
    }
    fn request_cancel(&self, r#type: ShipRequest, target: ObjectId) {
        *self.request_callback.borrow_mut() = None;
        ClientMain::server().request_cancel(r#type, self.get_id(), target, Player::client_id());
    }
    fn go_tradelane(
        &self,
        entrance: Option<&Rc<dyn ReadOnlySpaceObject>>,
        exit: Option<&Rc<dyn ReadOnlySpaceObject>>,
        instant: bool,
    ) -> ObjectResult {
        let Some(exit) = exit else {
            return ObjectResult::Invalid;
        };
        let first_ring = entrance.expect("The trade lane has no entrance ring.");
        if self
            .common_ship()
            .go_tradelane(first_ring, exit, Some(&self.space_object_rc()), instant)
            != ObjectResult::Ok
        {
            return ObjectResult::Failed;
        }

        let packet = GoTradelaneRequest::new();
        packet.ship.set(self.get_id());
        packet.first_ring.set(first_ring.get_id());
        packet.second_ring.set(exit.get_id());
        packet.instant.set(instant);
        ClientMain::server().go_tradelane(Player::client_id(), &packet);
        let entrance_ring = ObjectDatabase::find_object_kind(Some(first_ring), ObjectKind::Solar);
        let exit_ring = ObjectDatabase::find_object_kind(Some(exit), ObjectKind::Solar);
        TradeLane::start_travel(
            entrance_ring.as_ref(),
            exit_ring.as_ref(),
            &self.client_game_object_rc(),
            false,
        );
        ObjectResult::Ok
    }
    fn stop_tradelane(&self) {
        self.common_ship().stop_tradelane();
        if let Some(behavior) = self.common_ship().get_behavior_interface() {
            let lane_event = PlayerTradelaneEvent::new();
            lane_event.ship.set(self.get_id());
            lane_event
                .entry_ring
                .set(self.common_ship().get_tradelane_entrance_ring());

            behavior.receive(&(lane_event as Rc<dyn BehaviorEvent>));
        }

        let exit_ring = self.common_ship().get_tradelane_exit_ring();
        let entrance_ring = self.common_ship().get_tradelane_entrance_ring();
        ClientMain::server().stop_tradelane(
            Player::client_id(),
            self.get_id(),
            entrance_ring,
            exit_ring,
        );
        TradeLane::stop_travel(&self.client_game_object_rc());
    }
    fn request_dock_cancel(&self, reason: DockCancelReason) {
        if !self.is_player_ship() {
            return;
        }

        let line = match reason {
            DockCancelReason::TooFar => Self::dock_too_far(),
            DockCancelReason::LaneDisrupted => Self::trade_lane_disrupted(),
            DockCancelReason::FormationLost => Self::formation_lost(),
            DockCancelReason::GaveUp => Self::cannot_dock(),
            _ => 0,
        };
        if line != 0 {
            Self::say(line);
        }
    }
    fn report_launch_complete(&self, from: ObjectId) {
        ClientMain::server().launch_complete(from, self.get_id(), Player::client_id());
    }
    fn report_jump_in_complete(&self, _system_id: SystemId) {
        ClientMain::server().jump_in_complete(self.get_id(), Player::client_id());
    }
}

impl LinkedSpaceObject for ClientShip {
    fn linked_space_object_base(&self) -> &LinkedSpaceObjectBase {
        &self.base.base.base.base
    }
    fn linked_space_object_rc(&self) -> Rc<dyn LinkedSpaceObject> {
        self.rc()
    }
    fn destruct_default(&self) {
        self.pilot.unload();
        let pilot_archetype = self.pilot_archetype.borrow_mut().take();
        if let Some(pilot_archetype) = pilot_archetype {
            pilot_archetype.release();
        }
        let fire_failed_sound_archetype = self.fire_failed_sound_archetype.borrow().clone();
        if let Some(fire_failed_sound_archetype) = fire_failed_sound_archetype {
            fire_failed_sound_archetype.release();
        }
        let fire_failed_source = self.fire_failed_source.borrow_mut().take();
        if let Some(fire_failed_source) = fire_failed_source {
            fire_failed_source.stop();
            fire_failed_source.release();
        }
        let thruster_sound = self.thruster_sound.borrow_mut().take();
        if let Some(thruster_sound) = thruster_sound {
            thruster_sound.stop();
            thruster_sound.release();
        }
        self.delete_jump_effect();

        if self
            .linked_space_object_base()
            .link
            .common_object()
            .is_some()
        {
            if !GameMode::is_single_player() || self.owner_player() == Space::get_client_id() {
                self.common_ship()
                    .disconnect(Some(&ObjectDatabase::instance()));
            }
            self.common_ship().disconnect_default();
        }

        self.lane_state.delete();
        self.pilot.delete();
        self.atmosphere_burn_effect.delete();
        crate::flight::client_equipped_object_destruct_default(self);
    }
    fn wrapper_of<'a>(
        &self,
        common: &'a Rc<dyn GameObject>,
    ) -> &'a RefCell<Option<Weak<dyn LinkedSpaceObject>>> {
        crate::flight::client_game_object_wrapper_of(self, common)
    }
}

impl ClientGameObject for ClientShip {
    fn client_game_object_base(&self) -> &ClientGameObjectBase {
        &self.base.base.base
    }
    fn client_game_object_rc(&self) -> Rc<dyn ClientGameObject> {
        self.rc()
    }
    fn find_common_object(&self, id: ObjectId) -> bool {
        self.linked_space_object_base()
            .link
            .set_common_object(GameObjectBase::find(id, GameObjectClass::Ship));
        if let Some(ship) = self.get_common_ship() {
            ship.connect_i_notify(Some(self.rc()));
        }
        self.linked_space_object_base()
            .link
            .common_object()
            .is_some()
    }
    fn make_common_object(&self, archetype: &Rc<dyn ArchetypeRoot>) {
        self.create_common_object(GameObjectClass::Ship, archetype);
        self.common_ship().open(archetype.clone());
        self.common_ship().connect_i_notify(Some(self.rc()));
    }
    fn on_created(&self) {
        crate::flight::client_equipped_object_on_created(self);
        self.hull_hit.set(false);
        self.shield_hit.set(false);
        self.set_jump_state(JumpState::None);

        let common_ship = self.common_ship();
        self.load_pilot(
            common_ship
                .get_archetype()
                .require_client_object::<ArchetypeClientShip>()
                .pilot_mesh
                .get(),
        );

        if common_ship.simple_object_base().owner_player.get() == Player::client_id() {
            common_ship.create_behavior_interface(
                &self.space_object_rc(),
                StateGraphs::get_state_graph(Some("Player"), StateGraphsGraphType::Leader),
            );
        }
        if !common_ship.is_launching() && !common_ship.is_jumping() {
            common_ship.enable_collisions(true);
        }
    }
    fn get_lod(
        &self,
        camera: &Rc<dyn IRenderCamera>,
        forced: Option<&Rc<ObjectLod>>,
    ) -> Rc<ObjectLod> {
        crate::flight::client_equipped_object_get_lod(self, camera, forced)
    }
    fn pre_draw(&self) {
        crate::flight::client_equipped_object_pre_draw(self)
    }
    fn draw(
        &self,
        camera: &Rc<dyn IRenderCamera>,
        lod: &Rc<ObjectLod>,
        appearance: Option<&Rc<dyn MaterialBase>>,
    ) -> Rc<ObjectLod> {
        if Space::is_inside() && self.is_player_ship() {
            return ObjectLod::new_visibility_level(Visibility::Undetermined, LodLevel::NotDrawn);
        }

        let mut appearance = appearance.cloned();
        if ClientConfig::get_option(ConfigOption::Ships) > 0
            && lod.visibility.get() >= Visibility::PartiallyVisible
            && lod.level.get() < LodLevel::BeyondRenderDistance
            && self.pilot.is_valid()
        {
            let pilot = self.pilot.object_handle_base().instance.borrow().clone();
            if self
                .common_ship()
                .equipped_object_base()
                .cloak_percentage
                .get()
                > 0.0
            {
                EngineAppearance::get_material(AppearanceMaterial::Cloak, &mut appearance);
                let mut value = AppearanceValue::default();
                Self::get_appearance_value(self.get_instance().as_ref(), &mut value);
                EngineAppearance::set_value(pilot.as_ref(), &value);
            }
            self.set_lights(Some(camera));
            self.pilot
                .set_transform(self.get_transform() * self.pilot_transform.get());
            RenderHost::renderer().render_instance(
                &**camera,
                pilot.as_ref(),
                1.0,
                RenderOptions {
                    lod: LodMode::Relative,
                    ..Default::default()
                },
                None,
                appearance.as_ref(),
            );
        }
        crate::flight::client_equipped_object_draw(
            self,
            camera,
            &ObjectLod::duplicate(lod),
            appearance.as_ref(),
        )
    }
    fn set_lights(&self, camera: Option<&Rc<dyn IRenderCamera>>) {
        if !((self.jump_state.get() == JumpState::OutTunnel
            || self.jump_state.get() == JumpState::InTunnel)
            && self.is_player_ship())
        {
            crate::flight::client_game_object_set_lights(self, camera);
            return;
        }

        EngineLightBase::disable_all();
        let jump_effect = self.jump_effect.borrow().clone();
        let Some(jump_effect) = jump_effect else {
            return;
        };
        if let Some(ambient) = jump_effect.ambient.get() {
            EngineLightBase::set_ambient(ambient);
        }
        let tunnel = jump_effect.tunnel.borrow().clone();
        if let Some(tunnel) = tunnel {
            let position = self.get_position();
            let light = tunnel.light.borrow().clone();
            if let Some(light) = light {
                light.set_position(position);
                EngineLightBase::update_all(&mut [Some(light)], 1, camera, Some(position));
            }
        }
    }
    fn update(&self, delta: f32) {
        if self.is_vanished() {
            return;
        }

        let common_ship = self.common_ship();
        if self.is_player_ship() {
            if !Self::disable_collide_option_read() {
                Self::set_disable_collide_option(ClientConfig::get_option(
                    ConfigOption::DisableCollide,
                ));
                Self::set_disable_collide_option_read(true);
            }
            if Self::disable_collide_option()
                != ClientConfig::get_option(ConfigOption::DisableCollide)
            {
                Self::set_disable_collide_option(ClientConfig::get_option(
                    ConfigOption::DisableCollide,
                ));
                common_ship.enable_collisions(Self::disable_collide_option() == 0);
            }
        }

        if self.owner_player() == Space::get_client_id() {
            GameObject::update(&*common_ship, delta, UpdateLevel::Full);
        } else if !GameMode::is_single_player() {
            GameObject::update(&*common_ship, delta, UpdateLevel::Dumb);
        }
        crate::flight::client_equipped_object_update(self, delta);

        if self.seconds_until_bays_close.get() != 0.0 {
            self.seconds_until_bays_close
                .set(self.seconds_until_bays_close.get() - delta);
            if self.seconds_until_bays_close.get() <= 0.0 {
                while self.open_bays.get() > 0 {
                    self.common_ship().close_bay();
                    self.open_bays.set(self.open_bays.get() - 1);
                }
                self.seconds_until_bays_close.set(0.0);
            }
        }

        let jump_effect = self.jump_effect.borrow().clone();
        if let Some(jump_effect) = jump_effect.filter(|_| self.jump_state.get() != JumpState::None)
        {
            let mut step = delta;
            if delta > 0.1 {
                step = 0.1;
            }
            jump_effect
                .time_in_state
                .set(jump_effect.time_in_state.get() + step);
            let time_in_state = jump_effect.time_in_state.get();
            if Self::jump_fade_out_ready()
                && self.jump_state.get() == JumpState::OutTunnel
                && jump_effect.jump_out_tunnel_time.get() - time_in_state
                    <= Self::JUMP_FADE_OUT_TIME
            {
                Self::set_jump_fade_out_ready(false);
                ScreenFade::fade_out_to(Vector::new(1.0, 1.0, 1.0), Self::JUMP_FADE_OUT_TIME);
            }

            match self.jump_state.get() {
                JumpState::JumpOut => {
                    if jump_effect.jump_out_time.get() < time_in_state {
                        self.set_jump_state(JumpState::OutTunnel);
                    }
                }
                JumpState::OutTunnel => {
                    if jump_effect.jump_out_tunnel_time.get() < time_in_state {
                        Self::set_jump_fade_out_ready(true);
                        self.set_jump_state(JumpState::InTunnel);
                        ScreenFade::fade_in_from(
                            Vector::new(1.0, 1.0, 1.0),
                            Self::JUMP_FADE_IN_TIME,
                            true,
                        );
                    }
                }
                JumpState::InTunnel => {
                    if jump_effect.jump_in_tunnel_time.get() < time_in_state
                        && self.arrival_point_set.get()
                    {
                        self.set_jump_state(JumpState::JumpIn);
                    }
                }
                JumpState::JumpIn => {
                    if jump_effect.jump_in_time.get() < time_in_state {
                        self.set_jump_state(JumpState::Done);
                    }
                }
                JumpState::Done => {
                    if time_in_state > 1.0 {
                        self.set_jump_state(JumpState::None);
                    }
                }
                JumpState::None => {}
            }
            let jump_effect = self.jump_effect.borrow().clone();
            if let Some(jump_effect) = jump_effect {
                jump_effect.update(step);
            }
        }

        let colliding = PhysicsSystem::get_collision_state(&self.required_common_object());
        let atmosphere_solar = common_ship.atmosphere_solar.borrow().clone();
        if !self.atmosphere_burn_effect.alive() {
            if let Some(atmosphere_solar) =
                atmosphere_solar.filter(|_| colliding && !self.landing.get())
            {
                CreateEffectFactory::basic().create_owner_engine_instance(
                    IdString::new_name(Some("atmosphere_burn")),
                    Some(&self.space_object_rc()),
                    self.get_instance().as_ref(),
                    Transform::identity(),
                    Some(&self.atmosphere_burn_effect),
                );
                if self.is_player_ship() {
                    let solar_type = atmosphere_solar.simple_object_base().r#type.get();
                    if solar_type == ObjectType::Sun {
                        Self::say(Self::danger());
                        Self::say(Self::entering_sun_corona());
                    } else if solar_type == ObjectType::Planet {
                        Self::say(Self::danger());
                        Self::say(Self::entering_atmosphere());
                    }
                }
            }
        } else if !colliding || atmosphere_solar.is_none() || self.landing.get() {
            self.client_game_object_base()
                .effects
                .remove(&self.atmosphere_burn_effect);
        }

        if self.thruster_sound.borrow().is_none()
            && common_ship
                .equipped_object_base()
                .equip_manager
                .find_first(EquipType::Thruster)
                .is_some()
        {
            let thruster_sound = ThrusterSound::new(self.rc());
            *self.thruster_sound.borrow_mut() = Some(thruster_sound);
        }
        let thruster_sound = self.thruster_sound.borrow().clone();
        if let Some(thruster_sound) = thruster_sound {
            thruster_sound.update();
        }

        if self.fire_failed_timer.get() > 0.0 {
            self.fire_failed_timer
                .set(self.fire_failed_timer.get() - delta);
        }
    }
    fn hit_by_object(
        &self,
        contact: &Rc<CollisionContact>,
        sub_object: u16,
        other: &Rc<dyn ClientGameObject>,
    ) {
        crate::flight::client_equipped_object_hit_by_object(self, contact, sub_object, other);
        if self.is_player_ship()
            && let Some(indicator) =
                HudDamageIndicator::with_instance(|instance| instance.borrow().clone())
        {
            indicator.add_collision(contact.position.get());
        }
    }
    fn hit_by_munition(
        &self,
        contact: &Rc<CollisionContact>,
        sub_object: u16,
        munition: &Rc<dyn ClientGameObject>,
    ) {
        crate::flight::client_equipped_object_hit_by_munition(self, contact, sub_object, munition);
        if !SubObjectIds::is_shield_id(sub_object) {
            self.hull_hit.set(true);
        } else {
            self.shield_hit.set(true);
        }
        if self.is_player_ship()
            && let Some(indicator) =
                HudDamageIndicator::with_instance(|instance| instance.borrow().clone())
        {
            indicator.add_munition_hit(contact.position.get(), munition.get_velocity());
        }
    }
    fn set_remote_gun_target(&self, gun: u16, target: ObjectId, target_sub_object: u16) {
        crate::flight::client_equipped_object_set_remote_gun_target(
            self,
            gun,
            target,
            target_sub_object,
        )
    }
    fn apply_damage(&self, damage: &Rc<DamageList>) {
        if damage.cause.get() == DamageCause::CruiseDisruptor && self.is_player_ship() {
            self.toggle_cruise(false, true, Player::client_id());
            if let Some(behavior) = self.common_ship().get_behavior_interface() {
                behavior.update_current_behavior_cruise(false);
            }
        }

        crate::flight::client_equipped_object_apply_damage(self, damage);

        if self.is_player_ship() {
            if self.common_ship().get_relative_health() >= Self::HULL_BREACH_HEALTH {
                self.hull_breach_warned.set(false);
            } else if !self.hull_breach_warned.get() && !damage.destroyed.get() {
                self.hull_breach_warned.set(true);
                Self::say(Self::hull_breach_imminent());
            }
        }
        CurrentSystem::on_ship_damaged(&self.client_game_object_rc(), damage);
    }
    fn destroy(&self, r#type: DestroyType) {
        crate::flight::client_simple_destroy(self, r#type)
    }
    fn explode(&self, position: Option<Vector>) {
        self.atmosphere_burn_effect.stop();
        crate::flight::client_equipped_object_explode(self, position);
    }
    fn update_zone(&self, delta: f32) {
        let base = self.client_game_object_base();
        base.zone_timer.set(base.zone_timer.get() + delta);
        if self.jump_state.get() == JumpState::OutTunnel
            || self.jump_state.get() == JumpState::InTunnel
        {
            *base.zone.borrow_mut() = None;
            base.zone_immersion.set(0.0);
            return;
        }

        let mut interval = 1.0;
        if self.is_player_ship() {
            if base.zone_immersion.get() > 0.0 && base.zone_immersion.get() < 1.0 {
                interval = 0.1;
            } else {
                interval = 0.5;
            }
        }
        if base.zone_timer.get() > interval {
            let zone = base.zone.borrow().clone();
            let (zone, immersion) = CurrentSystem::find_nebula(self.get_position(), zone.as_ref());
            base.zone_immersion.set(immersion);
            *base.zone.borrow_mut() = zone;
            while base.zone_timer.get() > interval {
                base.zone_timer.set(base.zone_timer.get() - interval);
            }
        }
    }
}

impl ClientSimple for ClientShip {
    fn client_simple_base(&self) -> &ClientSimpleBase {
        &self.base.base
    }
    fn client_simple_rc(&self) -> Rc<dyn ClientSimple> {
        self.rc()
    }
}

impl ClientEquippedObject for ClientShip {
    fn client_equipped_object_base(&self) -> &ClientEquippedObjectBase {
        &self.base
    }
    fn client_equipped_object_rc(&self) -> Rc<dyn ClientEquippedObject> {
        self.rc()
    }
    fn light_fuse(
        &self,
        inflictor: ObjectId,
        fuse: IdString,
        sub_object: u16,
        fuse_time: f32,
        lifetime: f32,
    ) -> bool {
        let lit = crate::flight::client_equipped_object_light_fuse(
            self, inflictor, fuse, sub_object, fuse_time, lifetime,
        );
        if lit && fuse.id == GameConstants::death_comm_fuse().id {
            let common_ship = self.common_ship();
            let formation_followers = common_ship.formation_followers.borrow().clone();
            for follower in formation_followers {
                Self::tell_dying(&follower, self.get_id());
            }
            let followers = common_ship.followers.borrow().clone();
            for follower in followers {
                Self::tell_dying(&follower, self.get_id());
            }

            if let Some(player) = Space::get_player()
                && let Some(player_ship) = Ship::cast_game_object_2(
                    player
                        .linked_space_object_base()
                        .link
                        .common_object()
                        .as_ref(),
                )
                && let Some(target) = player_ship.get_target()
                && target.get_id() == self.get_id()
            {
                player.set_target(None, SubObjectIds::NONE, Player::client_id());
            }
        }
        lit
    }
    fn key_command(&self, command: &Rc<ShipKeyCommand>) -> bool {
        if FrameTiming::is_game_suspended() {
            return true;
        }

        let copy = ShipKeyCommand::duplicate(command);
        self.prepare_key_command(&copy);
        if crate::flight::client_equipped_object_key_command(self, &copy) {
            return true;
        }

        match copy.event.get() {
            UserCommand::FireForward => self.fire_all_forward(),
            UserCommand::SetTarget => {
                if let Some(target) = ObjectDatabase::find_by_id(copy.target.get(), ObjectKind::Any)
                {
                    self.target_object(Some(&target.space_object_rc()), copy.sub_target.get());
                }
            }
            _ => {}
        }
        true
    }
}

impl IWatchable for ClientShip {
    fn watchable_state(&self) -> Rc<WatchableState> {
        liberty_game::common::space_object_watchable_state(self)
    }
}

impl ICommonObjectLink for ClientShip {
    fn link(&self) -> Rc<CommonObjectLink> {
        liberty_game::common::linked_space_object_link(self)
    }
    fn get_common_object(&self) -> Option<Rc<dyn GameObject>> {
        liberty_game::common::linked_space_object_get_common_object(self)
    }
}

impl INotify for ClientShip {
    fn notify(&self, notification: &Rc<dyn Notification>) {
        if let Some(doors) = notification_as::<BayDoorsNotification>(notification) {
            let archetype: Rc<dyn ArchetypeRoot> = self.common_ship().ship_archetype();
            let ship_archetype = archetype.require_client_object::<ArchetypeClientShip>();
            let sound = if doors.open() {
                ship_archetype.bay_doors_open_sound.get()
            } else {
                ship_archetype.bay_doors_close_sound.get()
            };
            Self::play_at_bay(&self.rc(), ArchetypeClientIniSound::find(sound));
        } else if notification_as::<CargoDecayedNotification>(notification).is_some() {
            if self.is_player_ship() {
                Self::say(Self::cargo_expired());
            }
        } else if notification_as::<EquipDecayedNotification>(notification).is_some() {
            if self.is_player_ship() {
                Self::say(Self::weapon_expired());
            }
        } else if let Some(damaged) =
            notification_as::<CollisionGroupDamagedNotification>(notification)
            && self.is_player_ship()
            && damaged.group().is_engine()
            && f64::from(damaged.group().get_relative_health()) < 0.05
        {
            Self::say(Self::engine_critical());
        }
        crate::flight::client_equipped_object_notify(self, notification);
    }
}

pub struct ClientShipRemoteSync {
    pub this: Weak<Self>,
    pub time: Cell<f64>,
    pub simulation: Rc<dyn IRemotePhysicsSimulation>,
}

impl ClientShipRemoteSync {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            time: Cell::new(0.0),
            simulation: RemotePhysicsSimulationState::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub struct ClientShipLandAction {
    pub this: Weak<Self>,
    pub base: ObjectActionBase,
    pub ship: Option<Rc<dyn ClientGameObject>>,
    pub dock_target: BaseId,
    pub elapsed: Cell<f32>,
    pub start_speed: f32,
    pub instant: bool,
    pub reversed_launch_orientation: Matrix3,
    pub controller_state: Rc<PhysicsSystemControllerState>,
}

impl ClientShipLandAction {
    pub fn new(
        ship: Option<Rc<dyn ClientGameObject>>,
        target: &Rc<dyn EquippedObject>,
    ) -> Rc<Self> {
        let mut dock_target = BaseId::default();
        let mut start_speed = 0.0;
        let mut instant = false;
        let mut reversed_launch_orientation = Matrix3::default();
        if let Some(ship) = &ship {
            dock_target = target.equipped_object_base().dock_target.get();
            let mut position = Vector::default();
            target.get_launch_point(&mut position, &mut reversed_launch_orientation, 0);
            reversed_launch_orientation.set_i(-reversed_launch_orientation.get_i());
            reversed_launch_orientation.set_k(-reversed_launch_orientation.get_k());

            start_speed = ship.get_velocity().magnitude();
            instant = !target
                .equipped_archetype()
                .archetype_equipped_object_base()
                .docking_camera
                .get();
        }
        let action = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ObjectActionBase::new(),
            ship: ship.clone(),
            dock_target,
            elapsed: Cell::new(0.0),
            start_speed,
            instant,
            reversed_launch_orientation,
            controller_state: PhysicsSystemControllerState::new(),
        });
        if let Some(ship) = &ship {
            let common_ship = ship
                .required_common_object()
                .downcast::<Ship>()
                .expect("Specified cast is not valid.");
            <dyn PhysicsSystemIController>::register(
                &(action.clone() as Rc<dyn PhysicsSystemIController>),
                &ship.required_common_object(),
            );
            common_ship.enable_collisions(false);
            ClientShip::exclude_all_control(&common_ship);
            common_ship.set_throttle(0.0);
        }
        action
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ObjectAction for ClientShipLandAction {
    fn object_action_base(&self) -> &ObjectActionBase {
        &self.base
    }
    fn object_action_rc(&self) -> Rc<dyn ObjectAction> {
        self.rc()
    }
    fn update(&self, delta: f32) -> bool {
        self.elapsed.set(self.elapsed.get() + delta);
        if let Some(ship) = &self.ship
            && (self.instant || self.elapsed.get() >= ClientShip::LAND_TIME)
        {
            if same_client_object(Some(ship), Space::get_player().as_ref()) {
                Space::set_pending_base(self.dock_target);
            } else {
                ship.set_vanished(true);
            }
        }
        true
    }
    fn get_id(&self) -> Option<String> {
        Some("Land".to_string())
    }
    fn destruct(&self) {
        self.controller_state.delete();
        liberty_game::common::object_action_destruct(self);
    }
}

impl PhysicsSystemIController for ClientShipLandAction {
    fn controller_state(&self) -> Rc<PhysicsSystemControllerState> {
        self.controller_state.clone()
    }
}

impl IPhysicsControllerUser for ClientShipLandAction {
    fn simulate(&self, delta_time: f32) {
        let Some(ship) = self
            .ship
            .as_ref()
            .filter(|_| !self.instant && self.elapsed.get() < ClientShip::LAND_TIME)
        else {
            return;
        };

        let common_object = ship.required_common_object();
        let mut velocity = self.elapsed.get() * 50.0 + self.start_speed;
        if velocity > 100.0 {
            velocity = 100.0;
        }
        let step = -self.reversed_launch_orientation.get_k() * velocity * delta_time;
        let position = ship.get_position() + step;
        common_object.beam_object(position, common_object.get_orientation(), false);
    }
}

pub struct ClientShipJumpOutAction {
    pub this: Weak<Self>,
    pub base: ObjectActionBase,
    pub gate_type: ObjectType,
    pub elapsed: Cell<f32>,
    pub duration: f32,
    pub ship: Option<Rc<dyn ClientGameObject>>,
    pub start_orientation: Quaternion,
    pub start_position: Vector,
    pub end_orientation: Quaternion,
    pub end_position: Vector,
    pub done: Cell<bool>,
    pub controller_state: Rc<PhysicsSystemControllerState>,
}

impl ClientShipJumpOutAction {
    pub fn new(
        ship: Option<Rc<dyn ClientGameObject>>,
        duration: f32,
        gate_type: ObjectType,
    ) -> Rc<Self> {
        let mut start = Transform::default();
        let mut end = Transform::default();
        let mut start_orientation = Quaternion::default();
        let mut end_orientation = Quaternion::default();
        let equipped_object = ship.as_ref().and_then(|ship| {
            EquippedObjectBase::cast_game_object(
                ship.linked_space_object_base()
                    .link
                    .common_object()
                    .as_ref(),
            )
        });
        if let Some(ship) = &ship
            && let Some(equipped_object) = &equipped_object
        {
            equipped_object.enable_collisions(false);
            ship.set_throttle(1.0);
            ship.set_axis_throttle(Vector::new(0.0, 0.0, 0.0));

            start = ship.get_transform();
            end = start;
            let effect = ship
                .require_client::<ClientShip>()
                .jump_effect
                .borrow()
                .clone();
            if let Some(effect) = effect {
                end = effect.jump_out_transform;
            }
            start_orientation = Quaternion::from_matrix(start.orientation);
            end_orientation = Quaternion::from_matrix(end.orientation);
        }
        let action = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ObjectActionBase::new(),
            gate_type,
            elapsed: Cell::new(0.0),
            duration,
            ship,
            start_orientation,
            start_position: start.translation,
            end_orientation,
            end_position: end.translation,
            done: Cell::new(false),
            controller_state: PhysicsSystemControllerState::new(),
        });
        if let Some(equipped_object) = equipped_object {
            <dyn PhysicsSystemIController>::register(
                &(action.clone() as Rc<dyn PhysicsSystemIController>),
                &equipped_object.game_object_rc(),
            );
        }
        action
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ObjectAction for ClientShipJumpOutAction {
    fn object_action_base(&self) -> &ObjectActionBase {
        &self.base
    }
    fn object_action_rc(&self) -> Rc<dyn ObjectAction> {
        self.rc()
    }
    fn update(&self, _delta: f32) -> bool {
        if !self.done.get() {
            PhysicsSystemIController::wakeup(self);
        }
        !self.done.get()
    }
    fn get_id(&self) -> Option<String> {
        Some("JumpOut".to_string())
    }
    fn destruct(&self) {
        self.controller_state.delete();
        liberty_game::common::object_action_destruct(self);
    }
}

impl PhysicsSystemIController for ClientShipJumpOutAction {
    fn controller_state(&self) -> Rc<PhysicsSystemControllerState> {
        self.controller_state.clone()
    }
}

impl IPhysicsControllerUser for ClientShipJumpOutAction {
    fn simulate(&self, delta_time: f32) {
        self.elapsed.set(self.elapsed.get() + delta_time);
        if self.elapsed.get() > self.duration {
            self.done.set(true);
            return;
        }

        let mut progress = self.elapsed.get() / self.duration;
        progress = progress * progress;
        if progress > 1.0 {
            progress = 1.0;
        }

        let rotation = if self.gate_type == ObjectType::JumpHole {
            self.start_orientation
        } else {
            Quaternion::slerp(self.start_orientation, self.end_orientation, progress)
        };

        let position = Vector::new(
            ClientShip::lerp(self.start_position.x, self.end_position.x, progress),
            ClientShip::lerp(self.start_position.y, self.end_position.y, progress),
            ClientShip::lerp(self.start_position.z, self.end_position.z, progress),
        );

        let common_ship = self.ship.as_ref().and_then(|ship| {
            Ship::cast_game_object_2(
                ship.linked_space_object_base()
                    .link
                    .common_object()
                    .as_ref(),
            )
        });
        if let Some(common_ship) = common_ship {
            common_ship.beam_object(position, Matrix3::from_quaternion(rotation), false);
        }
    }
}
