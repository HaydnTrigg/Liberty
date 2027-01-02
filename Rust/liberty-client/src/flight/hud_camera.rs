use crate::ClientConfig;
use crate::ConfigOption;
use crate::common::DisplayManager;
use crate::common::EngineCamera;
use crate::common::FrameTiming;
use crate::common::Letterbox;
use crate::common::Mouse;
use crate::common::OpenGl;
use crate::common::SoundViewMode;
use crate::flight::CameraSpeed;
use crate::flight::ClientEquippedObject;
use crate::flight::ClientObjectCast;
use crate::flight::ClientShip;
use crate::flight::GameCamera;
use crate::flight::GameCameraBase;
use crate::flight::Hud;
use crate::flight::HudContactList;
use crate::flight::HudTargetableObjects;
use crate::flight::HudWarnings;
use crate::flight::JumpState;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::flight::PlayerControls;
use crate::flight::ShipKeyCommand;
use crate::flight::Space;
use crate::flight::SpaceRandom;
use crate::flight::game_camera_activate;
use crate::flight::game_camera_deactivate;
use crate::flight::game_camera_delete;
use crate::flight::game_camera_update;
use crate::flight::same_client_object;
use crate::interface::EventIHandler;
use crate::interface::KeyMap;
use crate::interface::UserCommand;
use crate::interface::WindowManager;
use crate::screens::NeuroNet;
use crate::screens::Player;
#[cfg(feature = "testing")]
use crate::test::TestDriver;
use glam::{Mat3, Vec3};
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::cameras::ViewPane;
use liberty_engine::scene::HardpointInfo;
use liberty_engine::scene::IInstanceHandler;
use liberty_game::common::ArchetypeMunitionSeekerType;
use liberty_game::common::EngineObject;
use liberty_game::common::Equip;
use liberty_game::common::EquipType;
use liberty_game::common::EquippedObject;
use liberty_game::common::GeometrySphere;
use liberty_game::common::GunEquip;
use liberty_game::common::Hierarchy;
use liberty_game::common::ObjectTypeSet;
use liberty_game::common::ReputationGroupId;
use liberty_game::common::ReputationVibe;
use liberty_game::common::ScannerEquip;
use liberty_game::common::Ship;
use liberty_game::common::SimpleObject;
use liberty_game::common::Solar;
use liberty_game::common::SpaceObject;
use liberty_game::common::SpatialPartitionQueryResult;
use liberty_game::common::Universe;
use liberty_game::common::VisitState;
use liberty_platform::Keyboard;
use liberty_platform::Log;
use liberty_platform::VirtualKey;
use std::cell::Cell;
use std::rc::Rc;

thread_local! {
    static HUD_CAMERA_VISIT_TIMER: Cell<f32> = Cell::new(Default::default());
    static HUD_CAMERA_FIRING: Cell<bool> = Cell::new(Default::default());
    static HUD_CAMERA_FIRING_STARTED: Cell<bool> = Cell::new(Default::default());
    static HUD_CAMERA_LOOK_RAMP: Cell<f32> = Cell::new(Default::default());
    static HUD_CAMERA_LOOK_KEYS_POSITIVE: Cell<Vec3> = Cell::new(Default::default());
    static HUD_CAMERA_LOOK_KEYS_NEGATIVE: Cell<Vec3> = Cell::new(Default::default());
    static HUD_CAMERA_LAST_LOOK_KEYS: Cell<Vec3> = Cell::new(Default::default());
    static HUD_CAMERA_LAST_LOOK: Cell<Vec3> = Cell::new(Default::default());
    static HUD_CAMERA_SHAKE_ANGLE: Cell<f32> = Cell::new(Default::default());
    static HUD_CAMERA_SPEED: Cell<CameraSpeed> = Cell::new(Default::default());
}

pub struct HudCameraBase {
    pub base: GameCameraBase,
}

impl HudCameraBase {
    pub const MAX_AIM_GUNS: i32 = 32;
    pub const SOLAR_QUERY_RANGE: f32 = 20000.0;
    pub const SOLAR_MIN_SEEN_RANGE: f32 = 10000.0;
    pub const WRECK_SEEN_RANGE: f32 = 7000.0;
    pub const ZONE_RANGE: f32 = 7500.0;
    pub const SHAKE_DECAY_PER_SECOND: f32 = 0.06;
    pub const HULL_HIT_SHAKE: f32 = 0.02;
    pub const SHIELD_HIT_SHAKE: f32 = 0.005;
    pub const LOOK_RAMP_PER_SECOND: f32 = 2.0;
    pub const LOOK_TARGET_EXPONENT: f32 = 2.0;
    pub const REFERENCE_FRAME_RATE: f32 = 60.0;
    pub fn frame_share(share_per_frame: f32, delta_time: f32) -> f32 {
        1.0 - (1.0 - share_per_frame)
            .max(0.0)
            .powf(delta_time * Self::REFERENCE_FRAME_RATE)
    }
    pub fn visit_timer() -> f32 {
        HUD_CAMERA_VISIT_TIMER.with(Cell::get)
    }
    pub fn set_visit_timer(value: f32) {
        HUD_CAMERA_VISIT_TIMER.with(|cell| cell.set(value));
    }
    pub fn firing() -> bool {
        HUD_CAMERA_FIRING.with(Cell::get)
    }
    pub fn set_firing(value: bool) {
        HUD_CAMERA_FIRING.with(|cell| cell.set(value));
    }
    pub fn firing_started() -> bool {
        HUD_CAMERA_FIRING_STARTED.with(Cell::get)
    }
    pub fn set_firing_started(value: bool) {
        HUD_CAMERA_FIRING_STARTED.with(|cell| cell.set(value));
    }
    pub fn look_ramp() -> f32 {
        HUD_CAMERA_LOOK_RAMP.with(Cell::get)
    }
    pub fn set_look_ramp(value: f32) {
        HUD_CAMERA_LOOK_RAMP.with(|cell| cell.set(value));
    }
    pub fn look_keys_positive() -> Vec3 {
        HUD_CAMERA_LOOK_KEYS_POSITIVE.with(Cell::get)
    }
    pub fn set_look_keys_positive(value: Vec3) {
        HUD_CAMERA_LOOK_KEYS_POSITIVE.with(|cell| cell.set(value));
    }
    pub fn look_keys_negative() -> Vec3 {
        HUD_CAMERA_LOOK_KEYS_NEGATIVE.with(Cell::get)
    }
    pub fn set_look_keys_negative(value: Vec3) {
        HUD_CAMERA_LOOK_KEYS_NEGATIVE.with(|cell| cell.set(value));
    }
    pub fn last_look_keys() -> Vec3 {
        HUD_CAMERA_LAST_LOOK_KEYS.with(Cell::get)
    }
    pub fn set_last_look_keys(value: Vec3) {
        HUD_CAMERA_LAST_LOOK_KEYS.with(|cell| cell.set(value));
    }
    pub fn last_look() -> Vec3 {
        HUD_CAMERA_LAST_LOOK.with(Cell::get)
    }
    pub fn set_last_look(value: Vec3) {
        HUD_CAMERA_LAST_LOOK.with(|cell| cell.set(value));
    }
    pub fn shake_angle() -> f32 {
        HUD_CAMERA_SHAKE_ANGLE.with(Cell::get)
    }
    pub fn set_shake_angle(value: f32) {
        HUD_CAMERA_SHAKE_ANGLE.with(|cell| cell.set(value));
    }
    pub fn camera_speed() -> CameraSpeed {
        HUD_CAMERA_SPEED.with(Cell::get)
    }
    pub fn set_camera_speed(value: CameraSpeed) {
        HUD_CAMERA_SPEED.with(|cell| cell.set(value));
    }
    pub const COCKPIT_ASPECT: f64 = 1.333;
    pub fn new() -> Self {
        Self {
            base: GameCameraBase::new(),
        }
    }
    pub fn update_visited() {
        if Letterbox::is_on() {
            return;
        }
        Self::set_visit_timer(Self::visit_timer() + FrameTiming::get_delta() as f32);
        if Self::visit_timer() < 1.0 {
            return;
        }
        Self::set_visit_timer(Self::visit_timer() - 1.0);

        let Some(player) = Space::get_player() else {
            return;
        };
        let position = player.get_position();

        let spatial = ObjectDatabase::instance().require_spatial(ObjectTypeSet::solars());
        let found = SpatialPartitionQueryResult::new();
        if spatial.query(
            GeometrySphere::new_sphere_center_sphere_radius(position, Self::SOLAR_QUERY_RANGE),
            &found,
        ) > 0
        {
            for found_index in 0..found.size() {
                let solar = found
                    .require(found_index)
                    .require_client_game_object()
                    .required_common_object()
                    .downcast::<Solar>()
                    .expect("Specified cast is not valid.");
                let visit = solar.visit_value.get();
                if visit.contains(VisitState::Seen) || visit.contains(VisitState::Never) {
                    continue;
                }
                let radius = solar.get_radius();
                let distance = (solar.get_position() - position).length() - radius;
                let seven_radii = radius * 7.0;
                let mut seen_range = if seven_radii < Self::SOLAR_MIN_SEEN_RANGE {
                    Self::SOLAR_MIN_SEEN_RANGE
                } else {
                    seven_radii
                };
                if visit.contains(VisitState::Wreck) {
                    seen_range = Self::WRECK_SEEN_RANGE;
                }
                if distance < seen_range {
                    Player::set_visited_state(solar.get_id().value, visit | VisitState::Seen, true);
                }
            }
        }

        let tree = Universe::require_system(Player::system()).get_zone_tree();
        let zones = SpatialPartitionQueryResult::new();
        if tree.query(
            GeometrySphere::new_sphere_center_sphere_radius(position, Self::ZONE_RANGE),
            &zones,
        ) > 0
        {
            for zone_index in 0..zones.size() {
                let zone = zones.require(zone_index);
                let visit = zone.get_visit();
                if !visit.contains(VisitState::Seen)
                    && !visit.contains(VisitState::Never)
                    && zone.in_zone(position, Self::ZONE_RANGE)
                {
                    Player::set_visited_state(
                        zone.get_id(),
                        visit | VisitState::Seen | VisitState::ZoneDescribed | VisitState::Zone,
                        true,
                    );
                }
            }
        }

        let ship = player
            .required_common_object()
            .downcast::<Ship>()
            .expect("Specified cast is not valid.");
        let mut range = HudContactList::DEFAULT_SCANNER_RANGE;
        if let Some(scanner) = ship
            .equipped_object_base()
            .equip_manager
            .find_first(EquipType::Scanner)
        {
            range = scanner
                .downcast::<ScannerEquip>()
                .expect("Specified cast is not valid.")
                .get_radar_range();
        }
        let mut next = ObjectDatabase::first(ObjectKind::Ship);
        while let Some(object) = next {
            next = object.client_game_object_base().next.borrow().clone();
            let scanned = &object.client_game_object_base().scanned;
            if scanned.get() || same_client_object(Some(&object), Some(&player)) {
                continue;
            }
            let other = object
                .required_common_object()
                .downcast::<Ship>()
                .expect("Specified cast is not valid.");
            if other.is_cloaked() {
                continue;
            }
            if (other.get_position() - position).length_squared() < range * range {
                scanned.set(true);
                let mut affiliation = ReputationGroupId::default();
                if ReputationVibe::get_affiliation(other.get_vibe(), &mut affiliation, false) {
                    let mut state = VisitState::default();
                    Player::get_visited_state(affiliation.value, &mut state);
                    if !state.contains(VisitState::Seen) {
                        Player::set_visited_state(
                            affiliation.value,
                            state | VisitState::Faction | VisitState::Seen,
                            true,
                        );
                    }
                }
            }
        }
    }
    pub fn find_cockpit(ship: &Rc<dyn SpaceObject>, position: &mut Vec3, orientation: &mut Mat3) {
        let mut part = None;
        let mut hardpoint = HardpointInfo::default();
        if Hierarchy::find_hardpoint_in_parent_space(
            ship.get_instance().as_ref(),
            Some("HpCockpit"),
            &mut part,
            &mut hardpoint,
        ) {
            *position = hardpoint.point;
            *orientation = hardpoint.orientation;
        } else {
            *position = Vec3::new(0.0, 0.0, -4.0);
            *orientation = Mat3::IDENTITY;
        }
    }
    pub fn check_aspect(camera: &Rc<dyn EngineCamera>) {
        let aspect = (camera.fov_x().to_radians()).tan() / (camera.fov_y().to_radians()).tan();
        if (aspect as f64 - Self::COCKPIT_ASPECT).abs() >= 0.05 {
            Log::warning(&format!(
                "cockpit aspect ({aspect:.6}) is not PC-compatible?"
            ));
        }
    }
    pub fn target_ship(target: Option<&Rc<dyn SpaceObject>>) -> Option<Rc<Ship>> {
        Ship::cast_game_object_2(
            target
                .and_then(|target| target.require_client_game_object().common_object())
                .as_ref(),
        )
    }
    pub fn in_jump_tunnel(ship: &Rc<ClientShip>) -> bool {
        ship.jump_state.get() == JumpState::OutTunnel
            || ship.jump_state.get() == JumpState::InTunnel
    }
}

impl Default for HudCameraBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait HudCamera: GameCamera + EventIHandler {
    fn hud_camera_base(&self) -> &HudCameraBase;
    fn hud_camera_rc(&self) -> Rc<dyn HudCamera>;
    fn render_hud(&self) {
        DisplayManager::end_world();
        if self.game_camera_base().target.get().is_some()
            && ClientConfig::is_option_on(ConfigOption::Interface)
            && ClientConfig::is_option_on(ConfigOption::Hud)
        {
            OpenGl::set_camera(Some(&(self.game_camera_rc() as Rc<dyn IRenderCamera>)));
            Hud::render(FrameTiming::get_delta() as f32);
        }
    }
    fn update_shake(&self, delta_time: f32) {
        if HudCameraBase::shake_angle() > 0.0 {
            HudCameraBase::set_shake_angle(
                HudCameraBase::shake_angle() - HudCameraBase::SHAKE_DECAY_PER_SECOND * delta_time,
            );
            if HudCameraBase::shake_angle() < 0.0001 {
                HudCameraBase::set_shake_angle(0.0);
            }
        }

        if let Some(ship) = self
            .game_camera_base()
            .target
            .get()
            .map(|target| target.require_client::<ClientShip>())
        {
            if ship.hull_hit.get() {
                HudCameraBase::set_shake_angle(HudCameraBase::HULL_HIT_SHAKE);
                ship.hull_hit.set(false);
            }
            if ship.shield_hit.get() {
                let shake = HudCameraBase::shake_angle();
                HudCameraBase::set_shake_angle(if shake < HudCameraBase::SHIELD_HIT_SHAKE {
                    HudCameraBase::SHIELD_HIT_SHAKE
                } else {
                    shake
                });
                ship.shield_hit.set(false);
            }
            let jump_effect = ship.jump_effect.borrow().clone();
            if ship.jump_state.get() != JumpState::None
                && let Some(jump_effect) = jump_effect
            {
                let jump_shake = jump_effect.get_shake();
                let shake = HudCameraBase::shake_angle();
                HudCameraBase::set_shake_angle(if shake < jump_shake {
                    jump_shake
                } else {
                    shake
                });
            }
        }
    }
    fn shake(&self, orientation: &mut Mat3, delta_time: f32) {
        self.update_shake(delta_time);
        let angle = HudCameraBase::shake_angle();
        if angle > 0.0 {
            *orientation = Mat3::from_rotation_y(SpaceRandom::range(-angle, angle)) * *orientation;
            *orientation = Mat3::from_rotation_z(SpaceRandom::range(-angle, angle)) * *orientation;
        }
    }
}

pub fn hud_camera_is_finished<This: HudCamera + ?Sized>(this: &This) -> bool {
    this.game_camera_base().target.get().is_none()
}

pub fn hud_camera_get_sound_view_mode<This: HudCamera + ?Sized>(_this: &This) -> SoundViewMode {
    SoundViewMode::Cockpit
}

pub fn hud_camera_delete<This: HudCamera + ?Sized>(this: &This) {
    <dyn EventIHandler>::destruct(&this.event_handler_rc());
    game_camera_delete(this);
}

pub fn hud_camera_set_target<This: HudCamera + ?Sized>(
    this: &This,
    object: Option<&Rc<dyn SpaceObject>>,
) {
    let target = &this.game_camera_base().target;
    target.copy_from(object);
    let ship = target.get().filter(|ship| {
        ship.require_client_game_object()
            .client_game_object_base()
            .kind
            == ObjectKind::Ship
    });
    Hud::set_target(ship.as_ref());
}

pub fn hud_camera_activate<This: HudCamera + ?Sized>(this: &This, pane: ViewPane) -> bool {
    Hud::set_buttons_shown(true);
    KeyMap::activate_map(Some("IDR_COCKPIT"));
    let events = [
        UserCommand::Radio,
        UserCommand::XRotate,
        UserCommand::XUnrotate,
        UserCommand::YRotate,
        UserCommand::YUnrotate,
        UserCommand::ZRotate,
        UserCommand::ZUnrotate,
        UserCommand::FireWeapons,
        UserCommand::TurnShip,
    ];
    for event in events {
        this.add(event);
    }
    game_camera_activate(this, pane)
}

pub fn hud_camera_deactivate<This: HudCamera + ?Sized>(this: &This) {
    this.remove_all();
    KeyMap::deactivate_map(Some("IDR_COCKPIT"));
    Hud::set_buttons_shown(false);
    game_camera_deactivate(this);
}

pub fn hud_camera_update<This: HudCamera + ?Sized>(this: &This, delta: f32) {
    let target = &this.game_camera_base().target;
    let required_target = || target.get().expect("The camera has no target.");
    let ship = HudCameraBase::target_ship(target.get().as_ref());
    let player_excluded = || {
        ship.as_ref()
            .is_some_and(|ship| ship.equipped_object_base().control_exclusion.get().player())
    };
    if ship.is_some() {
        if player_excluded() {
            if !FrameTiming::is_suspended() {
                Mouse::set_is_enabled(false);
                if !Letterbox::is_on() {
                    Letterbox::set(1.0, 3.0);
                }
            }
        } else {
            Mouse::set_is_enabled(true);
            if Letterbox::is_on() {
                Letterbox::set(0.0, 3.0);
            }
        }
    }

    if HudCameraBase::firing()
        && (ship.is_none()
            || !KeyMap::is_command_key_down(UserCommand::FireWeapons)
            || player_excluded()
            || WindowManager::neuro_net_dialog_open())
    {
        HudCameraBase::set_firing(false);
    }

    #[cfg(feature = "testing")]
    let aim = TestDriver::gun_aim().unwrap_or_else(|| HudTargetableObjects::required().aim.get());
    #[cfg(not(feature = "testing"))]
    let aim = HudTargetableObjects::required().aim.get();
    if let Some(ship) = &ship {
        for gun in ship
            .equipped_object_base()
            .equip_manager
            .equipment(EquipType::Gun, false)
        {
            gun.downcast::<GunEquip>()
                .expect("Specified cast is not valid.")
                .set_target_point(aim);
        }
    }

    if HudCameraBase::firing()
        && let Some(ship) = &ship
    {
        if HudCameraBase::firing_started() {
            HudCameraBase::set_firing_started(false);
            required_target().fire_weapons(&[], 0, Some(aim), Player::client_id());
        } else {
            let mut guns = [0u16; HudCameraBase::MAX_AIM_GUNS as usize];
            let mut count = 0u32;
            for gun in ship
                .equipped_object_base()
                .equip_manager
                .equipment(EquipType::Gun, false)
            {
                let gun = gun
                    .downcast::<GunEquip>()
                    .expect("Specified cast is not valid.");
                if count < HudCameraBase::MAX_AIM_GUNS as u32
                    && gun.munition_archetype().seeker.get() == ArchetypeMunitionSeekerType::None
                    && gun.is_active()
                {
                    guns[count as usize] = gun.get_id();
                    count += 1;
                }
            }
            if count != 0 {
                required_target().fire_weapons(&guns, count, Some(aim), Player::client_id());
            }
        }
    }

    HudCameraBase::update_visited();
    HudWarnings::update(delta);

    let mut look = HudCameraBase::look_keys_positive() + HudCameraBase::look_keys_negative();
    if (look - HudCameraBase::last_look_keys()).length() > 0.5 {
        HudCameraBase::set_look_ramp(0.0);
    }
    HudCameraBase::set_last_look_keys(look);
    let clamp = |value: f32| value.clamp(-1.0, 1.0);
    look.x = clamp(look.x);
    look.y = clamp(look.y);
    look.z = clamp(look.z);
    if (look.length_squared() as f64) < 0.01 {
        HudCameraBase::set_look_ramp(0.0);
    } else {
        let ramp = HudCameraBase::look_ramp() + HudCameraBase::LOOK_RAMP_PER_SECOND * delta;
        HudCameraBase::set_look_ramp(if 1.0 < ramp { 1.0 } else { ramp });
    }

    if Keyboard::is_down(VirtualKey::Shift) {
        let target = required_target();
        let mut other = None;
        target.get_target(&mut other);
        if let Some(other) = other {
            let mut direction = other.get_position() - target.get_position();
            direction = direction.normalize();
            let back = -target.get_orientation().z_axis;
            let scale = ((1.0
                - Vec3::dot(back, direction).powf(HudCameraBase::LOOK_TARGET_EXPONENT) as f64)
                * 1.5) as f32;
            look *= scale.clamp(0.1, 1.0);
        }
    } else {
        look *= HudCameraBase::look_ramp();
    }

    if !look.abs_diff_eq(HudCameraBase::last_look(), 0.001) {
        PlayerControls::set_direction(-look.y, -look.x, -look.z);
        HudCameraBase::set_last_look(look);
    }
    game_camera_update(this, delta);
}

pub fn hud_camera_handle<This: HudCamera + ?Sized>(this: &This, event: UserCommand) -> bool {
    if NeuroNet::is_unavailable() {
        return false;
    }

    let command = ShipKeyCommand::new();
    let pressed = |amount: f32| {
        if KeyMap::state().key_map_state_base().down.get() {
            amount
        } else {
            0.0
        }
    };
    let mut positive = HudCameraBase::look_keys_positive();
    let mut negative = HudCameraBase::look_keys_negative();
    match event {
        UserCommand::Radio => command.event.set(event),
        UserCommand::XRotate => positive.x = pressed(1.0),
        UserCommand::XUnrotate => negative.x = pressed(-1.0),
        UserCommand::YRotate => positive.y = pressed(1.0),
        UserCommand::YUnrotate => negative.y = pressed(-1.0),
        UserCommand::ZRotate => positive.z = pressed(1.0),
        UserCommand::ZUnrotate => negative.z = pressed(-1.0),
        UserCommand::FireWeapons => {
            if !Mouse::is_arrow_cursor() {
                HudCameraBase::set_firing(KeyMap::state().key_map_state_base().down.get());
                HudCameraBase::set_firing_started(true);
            }
        }
        UserCommand::TurnShip => Hud::toggle_hidden(),
        _ => return false,
    }
    HudCameraBase::set_look_keys_positive(positive);
    HudCameraBase::set_look_keys_negative(negative);

    if command.event.get() == UserCommand::None {
        return false;
    }
    let Some(object) = this
        .game_camera_base()
        .target
        .get()
        .map(|target| target.require_client_game_object())
        .filter(|object| object.client_game_object_base().kind == ObjectKind::Ship)
    else {
        return false;
    };
    object.require_client::<ClientShip>().key_command(&command);
    true
}

pub fn hud_camera_render<This: HudCamera + ?Sized>(this: &This) {
    if this.game_camera_base().target.get().is_some() {
        this.render_own();
        if ClientConfig::is_option_on(ConfigOption::Hud) {
            OpenGl::clear(false, true);
        }
        this.render_hud();
    }
}
