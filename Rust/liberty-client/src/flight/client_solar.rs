use crate::ClientConfig;
use crate::ConfigOption;
use crate::bases::ClientObjectsTrait;
use crate::common::ArchetypeClient;
use crate::common::ArchetypeClientIniSound;
use crate::common::ArchetypeClientSolar;
use crate::common::EffectArchetype;
use crate::common::MaterialHookups;
use crate::common::Mouse;
use crate::common::Rgba;
use crate::common::Wireframe;
use crate::flight::ClientEquippedObject;
use crate::flight::ClientEquippedObjectBase;
use crate::flight::ClientGameObject;
use crate::flight::ClientGameObjectBase;
use crate::flight::ClientSimple;
use crate::flight::ClientSimpleBase;
use crate::flight::CollisionContact;
use crate::flight::CreateEffectFactory;
use crate::flight::CurrentSystem;
use crate::flight::HudWaypoint;
use crate::flight::JumpGateEffect;
use crate::flight::LodLevel;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::flight::ObjectLod;
use crate::flight::PlanetaryRings;
use crate::flight::Space;
use crate::flight::StarEffects;
use crate::flight::StarEffectsStar;
use crate::flight::TradeLane;
use crate::flight::notification_as;
use crate::interface::InterfaceColors;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::cameras::Visibility;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_files::DataFolder;
use liberty_files::ini::IniReader;
use liberty_game::common::ArchetypeRoot;
use liberty_game::common::BaseId;
use liberty_game::common::ClientId;
use liberty_game::common::CommonObjectLink;
use liberty_game::common::DamageList;
use liberty_game::common::DockCancelReason;
use liberty_game::common::EngineObject;
use liberty_game::common::EquipStatus;
use liberty_game::common::EquipType;
use liberty_game::common::EquipmentItemVector;
use liberty_game::common::EquipmentValue;
use liberty_game::common::EquipmentValueType;
use liberty_game::common::EquippedObject;
use liberty_game::common::GameMode;
use liberty_game::common::GameObject;
use liberty_game::common::GameObjectBase;
use liberty_game::common::GameObjectClass;
use liberty_game::common::ICommonObjectLink;
use liberty_game::common::INotify;
use liberty_game::common::IRequestCallback;
use liberty_game::common::IWatchable;
use liberty_game::common::IdString;
use liberty_game::common::LinkedSpaceObject;
use liberty_game::common::LinkedSpaceObjectBase;
use liberty_game::common::MotionEstimateThrustEquipType;
use liberty_game::common::NicknameId;
use liberty_game::common::ObjectId;
use liberty_game::common::ObjectResult;
use liberty_game::common::ObjectType;
use liberty_game::common::ObjectTypeSet;
use liberty_game::common::ReadOnlySpaceObject;
use liberty_game::common::ReadOnlySpaceObjectBase;
use liberty_game::common::ReadOnlySpaceObjectCargoEnumerator;
use liberty_game::common::ScanList;
use liberty_game::common::SimpleObject;
use liberty_game::common::Solar;
use liberty_game::common::SolarCreateParameters;
use liberty_game::common::SolarGateNotice;
use liberty_game::common::SpaceObject;
use liberty_game::common::SpaceObjectBase;
use liberty_game::common::StrafeDirection;
use liberty_game::common::SystemId;
use liberty_game::common::TerminalType;
use liberty_game::common::UpdateLevel;
use liberty_game::common::WatchableState;
use liberty_game::common::ai::BehaviorType;
use liberty_game::common::notifications::DockAnimationNotification;
use liberty_game::common::notifications::Notification;
use liberty_game::common::notifications::SetShieldInternalNotification;
use liberty_game::common::notifications::SystemGateNotification;
use liberty_game::server::DestroyType;
use liberty_game::server::space::ShipRequest;
use liberty_game::server::space::link_owner;
use liberty_platform::FloatConversion;
use liberty_rendering::materials::MaterialBase;
use liberty_rendering::meshes::SphereMeshArchetype;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ClientSolar {
    pub this: Weak<Self>,
    pub base: ClientEquippedObjectBase,
    pub star: RefCell<Option<Rc<StarEffectsStar>>>,
    pub ring_active: Cell<bool>,
    pub jump_effect: Cell<IdString>,
    pub jump_gate_effect: RefCell<Option<Rc<JumpGateEffect>>>,
}

impl ClientSolar {
    pub const WAYPOINT_SCALE_DISTANCE: f32 = 2500.0;
    pub const MAX_WAYPOINT_SCALE: f32 = 99.0;
    pub const WAYPOINT_OUTLINE: Rgba = Rgba {
        r: 255,
        g: 128,
        b: 255,
        a: 255,
    };
    pub fn new() -> Rc<Self> {
        link_owner(Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ClientEquippedObjectBase::new(ObjectKind::Solar),
            star: RefCell::new(None),
            ring_active: Cell::new(true),
            jump_effect: Cell::new(IdString::new()),
            jump_gate_effect: RefCell::new(None),
        }))
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn activate_object(&self, activate: bool, dock_point_or_ship: u32) {
        let solar = self.common_solar();
        if solar.simple_object_base().r#type.get() == ObjectType::TradelaneRing {
            TradeLane::activate_ring(&self.rc(), ObjectId::new(dock_point_or_ship), activate);
        }
        if !GameMode::is_single_player() {
            solar.activate(activate, dock_point_or_ship);
        }
    }
    fn find_zone(&self) {
        let base = self.client_game_object_base();
        let (zone, immersion) = CurrentSystem::find_nebula(self.get_position(), None);
        base.zone_immersion.set(immersion);
        *base.zone.borrow_mut() = zone;
    }
    fn is_jump_object(&self) -> bool {
        matches!(
            self.get_object_type(),
            ObjectType::JumpGate | ObjectType::JumpHole
        )
    }
    fn is_star_or_planet(&self) -> bool {
        matches!(
            self.common_solar().simple_object_base().r#type.get(),
            ObjectType::Moon | ObjectType::Planet | ObjectType::Sun | ObjectType::BlackHole
        )
    }
    pub fn load(&self, ini: &mut IniReader) {
        crate::flight::client_equipped_object_on_created(self);

        while ini.read_value() {
            if ini.is_value("ring") {
                let ring_zone = ini.get_string(0);
                let file = ini.get_string(1);
                PlanetaryRings::create().load(Some(&file), Some(&ring_zone));
            } else if ini.is_value("burn_color") {
            } else if ini.is_value("voice") {
                self.common_solar()
                    .equipped_object_base()
                    .voice_id
                    .set(NicknameId::create(Some(&ini.value())));
            } else if ini.is_value("jump_effect") {
                self.jump_effect.set(IdString::new_name(Some(&ini.value())));
            } else if ini.is_value("star") {
                let star = StarEffects::create(&self.rc());
                *self.star.borrow_mut() = Some(star.clone());
                let file = DataFolder::path("solar\\stararch.ini");
                star.load(&file, &ini.value());
            }
        }

        self.find_zone();
    }
    pub fn set_lod_scale(scale: f32) {
        let mut lod = scale + scale - 1.0;
        lod = lod.clamp(0.0, 1.0);

        let level = FloatConversion::float_to_int(3.0 * lod + 7.0);
        let pixel_error = FloatConversion::float_to_int(3.5 - (lod + lod));

        let mut next = ObjectDatabase::first(ObjectKind::Solar);
        while let Some(solar_object) = next {
            next = solar_object.client_game_object_base().next.borrow().clone();
            let common = solar_object
                .required_common_object()
                .downcast::<Solar>()
                .expect("Specified cast is not valid.");
            if !common.simple_object_base().r#type.get().is_planetary() {
                continue;
            }

            let instance = common.engine_object_base().instance.borrow().clone();
            let Some(mesh) = SphereMeshArchetype::instance(instance.as_ref()) else {
                continue;
            };
            mesh.set_max_tessellation_level(level);
            mesh.set_pixel_error(pixel_error as f32);
        }
    }
    pub fn create(ini: &mut IniReader) {
        let state = ini.position();

        let mut archetype = None;
        let parameters = SolarCreateParameters::new();
        Solar::read_object(ini, &mut archetype, &parameters);
        *parameters.base.base.object_database.borrow_mut() = Some(ObjectDatabase::instance());
        let Some(archetype) = archetype else {
            return;
        };

        let archetype: Rc<dyn ArchetypeRoot> = archetype;
        archetype.load();
        let solar = Self::new();
        solar.make_common_object(&archetype);
        solar
            .common_solar()
            .initialize_create_parameters_2(&parameters);
        archetype.required_client_object().load();
        ArchetypeClient::load_equipment(&parameters.base.equipment);
        MaterialHookups::hook_up_instance(solar.get_instance().as_ref());

        ini.set_position(state);
        solar.load(ini);
        ObjectDatabase::add(&solar.client_game_object_rc());
        archetype.release();
    }
    pub fn common_solar(&self) -> Rc<Solar> {
        Solar::cast_game_object_2(
            self.linked_space_object_base()
                .link
                .common_object()
                .as_ref(),
        )
        .expect("The client object is linked to no solar.")
    }
    pub fn get_common_solar(solar: Option<&Rc<ClientSolar>>) -> Option<Rc<Solar>> {
        Solar::cast_game_object_2(
            solar?
                .linked_space_object_base()
                .link
                .common_object()
                .as_ref(),
        )
    }
    pub fn play_dock_sound(solar: &Rc<ClientSolar>, open: bool) {
        let archetype: Rc<dyn ArchetypeRoot> = solar.common_solar().solar_archetype();
        let client_solar = archetype.require_client_object::<ArchetypeClientSolar>();
        let sound_effect = EffectArchetype::new();
        *sound_effect.sound_effect.borrow_mut() = ArchetypeClientIniSound::find(if open {
            client_solar.open_sound.get()
        } else {
            client_solar.close_sound.get()
        });
        CreateEffectFactory::basic().create_archetype_owner_engine_instance(
            Some(&sound_effect),
            Some(&solar.space_object_rc()),
            solar.get_instance().as_ref(),
            Transform::identity(),
            None,
        );
        sound_effect.delete();
    }
}

impl ReadOnlySpaceObject for ClientSolar {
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

impl SpaceObject for ClientSolar {
    fn space_object_base(&self) -> &SpaceObjectBase {
        &self.base.base.base.base.base
    }
    fn space_object_rc(&self) -> Rc<dyn SpaceObject> {
        self.rc()
    }
    fn set_throttle(&self, throttle: f32) {
        crate::flight::client_game_object_set_throttle(self, throttle)
    }
    fn set_axis_throttle(&self, throttle: Vector) {
        crate::flight::client_game_object_set_axis_throttle(self, throttle)
    }
    fn set_nudge_vector(&self, nudge: Vector) {
        crate::flight::client_game_object_set_nudge_vector(self, nudge)
    }
    fn set_strafe_direction(&self, direction: StrafeDirection) {
        crate::flight::client_game_object_set_strafe_direction(self, direction)
    }
    fn set_formation_leader(&self, leader: Option<&Rc<dyn SpaceObject>>) {
        crate::flight::client_game_object_set_formation_leader(self, leader)
    }
    fn set_formation_offset(&self, offset: Vector) {
        crate::flight::client_game_object_set_formation_offset(self, offset)
    }
    fn add_formation_follower(&self, follower: Option<&Rc<dyn SpaceObject>>) {
        crate::flight::client_game_object_add_formation_follower(self, follower)
    }
    fn remove_formation_follower(&self, follower: Option<&Rc<dyn SpaceObject>>) {
        crate::flight::client_game_object_remove_formation_follower(self, follower)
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
        crate::flight::client_game_object_jettison_cargo(self, id, count, client)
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
        crate::flight::client_game_object_set_target(self, target, sub_object_id, client)
    }
    fn toggle_item(&self, id: u16, activate: bool, client: ClientId) {
        crate::flight::client_equipped_object_toggle_item(self, id, activate, client)
    }
    fn toggle_cruise(&self, activate: bool, disrupted: bool, client: ClientId) {
        crate::flight::client_game_object_toggle_cruise(self, activate, disrupted, client)
    }
    fn toggle_thrusters(&self, activate: bool, client: ClientId) {
        crate::flight::client_game_object_toggle_thrusters(self, activate, client)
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
        crate::flight::client_game_object_request_event(
            self, r#type, target, next_ring, no_timeout, callback,
        )
    }
    fn request_cancel(&self, r#type: ShipRequest, target: ObjectId) {
        crate::flight::client_game_object_request_cancel(self, r#type, target)
    }
    fn go_tradelane(
        &self,
        entrance: Option<&Rc<dyn ReadOnlySpaceObject>>,
        exit: Option<&Rc<dyn ReadOnlySpaceObject>>,
        instant: bool,
    ) -> ObjectResult {
        crate::flight::client_game_object_go_tradelane(self, entrance, exit, instant)
    }
    fn stop_tradelane(&self) {
        crate::flight::client_game_object_stop_tradelane(self)
    }
    fn request_dock_cancel(&self, reason: DockCancelReason) {
        crate::flight::client_game_object_request_dock_cancel(self, reason)
    }
    fn report_launch_complete(&self, from: ObjectId) {
        crate::flight::client_game_object_report_launch_complete(self, from)
    }
    fn report_jump_in_complete(&self, system_id: SystemId) {
        crate::flight::client_game_object_report_jump_in_complete(self, system_id)
    }
}

impl LinkedSpaceObject for ClientSolar {
    fn linked_space_object_base(&self) -> &LinkedSpaceObjectBase {
        &self.base.base.base.base
    }
    fn linked_space_object_rc(&self) -> Rc<dyn LinkedSpaceObject> {
        self.rc()
    }
    fn destruct_default(&self) {
        let jump_gate_effect = self.jump_gate_effect.borrow_mut().take();
        if let Some(jump_gate_effect) = jump_gate_effect {
            jump_gate_effect.delete();
        }

        if self
            .linked_space_object_base()
            .link
            .common_object()
            .is_some()
        {
            self.common_solar()
                .disconnect(Some(&ObjectDatabase::instance()));
            self.common_solar().disconnect_default();
        }

        crate::flight::client_equipped_object_destruct_default(self);
        self.star.borrow_mut().take();
    }
    fn wrapper_of<'a>(
        &self,
        common: &'a Rc<dyn GameObject>,
    ) -> &'a RefCell<Option<Weak<dyn LinkedSpaceObject>>> {
        crate::flight::client_game_object_wrapper_of(self, common)
    }
}

impl ClientGameObject for ClientSolar {
    fn client_game_object_base(&self) -> &ClientGameObjectBase {
        &self.base.base.base
    }
    fn client_game_object_rc(&self) -> Rc<dyn ClientGameObject> {
        self.rc()
    }
    fn find_common_object(&self, id: ObjectId) -> bool {
        self.linked_space_object_base()
            .link
            .set_common_object(GameObjectBase::find(id, GameObjectClass::Solar));
        if let Some(solar) = Self::get_common_solar(Some(&self.rc())) {
            solar.connect_i_notify(Some(self.rc()));
        }
        self.linked_space_object_base()
            .link
            .common_object()
            .is_some()
    }
    fn make_common_object(&self, archetype: &Rc<dyn ArchetypeRoot>) {
        self.create_common_object(GameObjectClass::Solar, archetype);
        self.common_solar().open(archetype.clone());
        self.common_solar().connect_i_notify(Some(self.rc()));
    }
    fn on_created(&self) {
        crate::flight::client_equipped_object_on_created(self);
        self.find_zone();
    }
    fn get_radius(&self, center: &mut Vector) -> f32 {
        let star = self.star.borrow().clone();
        if let Some(star) = star {
            *center = star.get_center();
            return star.get_radius();
        }

        if self.common_solar().is_planetary() {
            let mut radius = -1.0;
            *center = Vector::default();
            if let Some(instance) = self.get_instance() {
                (radius, *center) = instance.get_bounding_sphere(true);
            }
            *center = self.get_transform().rotate_translate(*center);
            return radius;
        }

        crate::flight::client_game_object_get_radius(self, center)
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
        let mut result =
            ObjectLod::new_visibility_level(Visibility::Undetermined, LodLevel::NotDrawn);
        let solar = self.common_solar();
        let solar_type = solar.simple_object_base().r#type.get();

        let star = self.star.borrow().clone();
        if let Some(star) = star {
            if ClientConfig::is_option_on(ConfigOption::Sun) {
                star.draw(camera);
                return ObjectLod::new_visibility_level(
                    Visibility::FullyVisible,
                    LodLevel::NotDrawn,
                );
            }
        } else if solar_type.is_planetary() {
            if ClientConfig::is_option_on(ConfigOption::Planets) {
                result = crate::flight::client_equipped_object_draw(self, camera, lod, appearance);
            }
        } else if solar_type != ObjectType::BlackHole {
            if !solar.is_waypoint() {
                result = crate::flight::client_equipped_object_draw(self, camera, lod, appearance);
            } else if Mouse::is_enabled()
                && let Some(waypoint) =
                    HudWaypoint::with_current(|current| current.borrow().clone())
            {
                let shown = waypoint.targeted.get();
                let alpha = waypoint.fade.get();
                if shown {
                    let mut color = InterfaceColors::waypoint();
                    let mut scale = 1.0;
                    if let Some(player) = Space::get_player() {
                        let distance = (self.get_position() - player.get_position()).magnitude();
                        if distance > Self::WAYPOINT_SCALE_DISTANCE {
                            scale = distance * (1.0 / 2000.0);
                            if scale > Self::MAX_WAYPOINT_SCALE {
                                scale = Self::MAX_WAYPOINT_SCALE;
                            }
                        }
                    }

                    color.a = FloatConversion::float_to_int(f32::from(color.a) * alpha) as u8;
                    result = ObjectLod::new_visibility_level(
                        Wireframe::draw_solid(
                            Some(camera),
                            self.get_instance().as_ref(),
                            true,
                            color,
                            false,
                            scale,
                            false,
                        ),
                        LodLevel::NotDrawn,
                    );
                    if result.visibility.get() >= Visibility::PartiallyVisible
                        && solar.is_waypoint()
                    {
                        color = Self::WAYPOINT_OUTLINE;
                        color.a = FloatConversion::float_to_int(alpha * 255.0) as u8;
                        Wireframe::draw(
                            Some(camera),
                            self.get_instance().as_ref(),
                            true,
                            color,
                            false,
                            scale,
                        );
                    }
                }
            }
        }

        result
    }
    fn update(&self, delta: f32) {
        if !GameMode::is_single_player() {
            GameObject::update(&*self.common_solar(), delta, UpdateLevel::Dumb);
        }
        crate::flight::client_equipped_object_update(self, delta);
        let jump_gate_effect = self.jump_gate_effect.borrow().clone();
        if let Some(jump_gate_effect) = jump_gate_effect {
            jump_gate_effect.update(delta);
        }
        let star = self.star.borrow().clone();
        if let Some(star) = star {
            star.update(delta);
        }
    }
    fn hit_by_object(
        &self,
        contact: &Rc<CollisionContact>,
        sub_object: u16,
        other: &Rc<dyn ClientGameObject>,
    ) {
        if !self.is_star_or_planet() {
            crate::flight::client_equipped_object_hit_by_object(self, contact, sub_object, other);
        }
    }
    fn hit_by_munition(
        &self,
        contact: &Rc<CollisionContact>,
        sub_object: u16,
        munition: &Rc<dyn ClientGameObject>,
    ) {
        if !self.is_star_or_planet() {
            crate::flight::client_equipped_object_hit_by_munition(
                self, contact, sub_object, munition,
            );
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
        crate::flight::client_equipped_object_apply_damage(self, damage)
    }
    fn destroy(&self, r#type: DestroyType) {
        crate::flight::client_simple_destroy(self, r#type)
    }
    fn explode(&self, position: Option<Vector>) {
        crate::flight::client_equipped_object_explode(self, position);
    }
}

impl ClientSimple for ClientSolar {
    fn client_simple_base(&self) -> &ClientSimpleBase {
        &self.base.base
    }
    fn client_simple_rc(&self) -> Rc<dyn ClientSimple> {
        self.rc()
    }
}

impl ClientEquippedObject for ClientSolar {
    fn client_equipped_object_base(&self) -> &ClientEquippedObjectBase {
        &self.base
    }
    fn client_equipped_object_rc(&self) -> Rc<dyn ClientEquippedObject> {
        self.rc()
    }
}

impl IWatchable for ClientSolar {
    fn watchable_state(&self) -> Rc<WatchableState> {
        liberty_game::common::space_object_watchable_state(self)
    }
}

impl ICommonObjectLink for ClientSolar {
    fn link(&self) -> Rc<CommonObjectLink> {
        liberty_game::common::linked_space_object_link(self)
    }
    fn get_common_object(&self) -> Option<Rc<dyn GameObject>> {
        liberty_game::common::linked_space_object_get_common_object(self)
    }
}

impl INotify for ClientSolar {
    fn notify(&self, notification: &Rc<dyn Notification>) {
        if let Some(dock) = notification_as::<DockAnimationNotification>(notification) {
            if self
                .common_solar()
                .equipped_archetype()
                .archetype_equipped_object_base()
                .docking_camera
                .get()
            {
                Self::play_dock_sound(&self.rc(), dock.opening());
            }
        } else if let Some(gate) = notification_as::<SystemGateNotification>(notification) {
            match gate.notice() {
                SolarGateNotice::Opening => {
                    Self::play_dock_sound(&self.rc(), true);
                    if self.is_jump_object() && self.jump_gate_effect.borrow().is_none() {
                        let jump_gate_effect = JumpGateEffect::new(Some(self.rc()));
                        *self.jump_gate_effect.borrow_mut() = Some(jump_gate_effect);
                    }
                }
                SolarGateNotice::Closing => {
                    Self::play_dock_sound(&self.rc(), false);
                    let jump_gate_effect = self.jump_gate_effect.borrow().clone();
                    if self.is_jump_object()
                        && let Some(jump_gate_effect) = jump_gate_effect
                    {
                        jump_gate_effect.close();
                    }
                }
                SolarGateNotice::Closed => {
                    if self.is_jump_object() {
                        let jump_gate_effect = self.jump_gate_effect.borrow_mut().take();
                        if let Some(jump_gate_effect) = jump_gate_effect {
                            jump_gate_effect.delete();
                        }
                    }
                }
                SolarGateNotice::Open => {}
            }
        } else if let Some(shield) = notification_as::<SetShieldInternalNotification>(notification)
            && self.common_solar().is_lane_ring()
        {
            self.ring_active
                .set(TradeLane::set_ring_state(&self.rc(), shield.online()));
        }

        crate::flight::client_equipped_object_notify(self, notification);
    }
}
