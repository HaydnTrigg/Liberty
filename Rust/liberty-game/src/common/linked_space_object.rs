use crate::common::ArchetypeMunitionSeekerType;
use crate::common::BaseId;
use crate::common::CargoEquip;
use crate::common::CommonObjectLink;
use crate::common::EngineEquip;
use crate::common::Equip;
use crate::common::EquipStatus;
use crate::common::EquipType;
use crate::common::EquipmentItemVector;
use crate::common::EquipmentValue;
use crate::common::EquipmentValueType;
use crate::common::EquippedObject;
use crate::common::GameObject;
use crate::common::GameObjectClass;
use crate::common::Guided;
use crate::common::GunEquip;
use crate::common::HardpointType;
use crate::common::Hierarchy;
use crate::common::ICommonObjectLink;
use crate::common::IWatchable;
use crate::common::LaneAction;
use crate::common::LauncherEquip;
use crate::common::MotionEstimateThrustEquipType;
use crate::common::MunitionKind;
use crate::common::ObjectId;
use crate::common::ObjectResult;
use crate::common::ObjectType;
use crate::common::ObjectTypeSet;
use crate::common::PowerEquip;
use crate::common::ReadOnlySpaceObject;
use crate::common::ReadOnlySpaceObjectCargoEnumerator;
use crate::common::ReputationVibe;
use crate::common::ScanList;
use crate::common::ScannerEquip;
use crate::common::ScannerEquipScanResult;
use crate::common::Ship;
use crate::common::SimpleObject;
use crate::common::Solar;
use crate::common::SpaceObject;
use crate::common::SpaceObjectBase;
use crate::common::StrafeDirection;
use crate::common::SubObjectIds;
use crate::common::TerminalType;
use crate::common::ThrusterEquip;
use crate::common::TractorEquip;
use crate::common::ai::BehaviorType;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_platform::Log;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct LinkedSpaceObjectBase {
    pub base: SpaceObjectBase,
    pub link: Rc<CommonObjectLink>,
}

impl LinkedSpaceObjectBase {
    pub fn new() -> Self {
        Self {
            base: SpaceObjectBase::new(),
            link: CommonObjectLink::new_unowned(),
        }
    }
}

impl Default for LinkedSpaceObjectBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait LinkedSpaceObject: SpaceObject + ICommonObjectLink {
    fn linked_space_object_base(&self) -> &LinkedSpaceObjectBase;
    fn linked_space_object_rc(&self) -> Rc<dyn LinkedSpaceObject>;
    fn destruct_default(&self) {
        linked_space_object_destruct_default(self)
    }
    fn delete(&self) {
        self.destruct_default();
    }
    fn wrapper_of<'a>(
        &self,
        common: &'a Rc<dyn GameObject>,
    ) -> &'a RefCell<Option<Weak<dyn LinkedSpaceObject>>>;
    fn find_equipment_u16_object_result(&self, id: u16) -> (Option<Rc<dyn Equip>>, ObjectResult) {
        let Some(equipped_object) = equipped(self) else {
            return (None, ObjectResult::NotSupported);
        };

        let equipment = equipped_object
            .equipped_object_base()
            .equip_manager
            .find_by_id(id);
        let result = if equipment
            .as_ref()
            .is_some_and(|equipment| !equipment.is_destroyed())
        {
            ObjectResult::Ok
        } else {
            ObjectResult::NotFound
        };
        (
            if result == ObjectResult::Ok {
                equipment
            } else {
                None
            },
            result,
        )
    }
}

fn common<This: LinkedSpaceObject + ?Sized>(this: &This) -> Option<Rc<dyn GameObject>> {
    ICommonObjectLink::link(this).common_object()
}

fn required<This: LinkedSpaceObject + ?Sized>(this: &This) -> Rc<dyn GameObject> {
    ReadOnlySpaceObject::required_common_object(this)
}

fn ship<This: LinkedSpaceObject + ?Sized>(this: &This) -> Option<Rc<Ship>> {
    common(this).and_then(|object| object.downcast::<Ship>())
}

fn solar<This: LinkedSpaceObject + ?Sized>(this: &This) -> Option<Rc<Solar>> {
    common(this).and_then(|object| object.downcast::<Solar>())
}

fn simple<This: LinkedSpaceObject + ?Sized>(this: &This) -> Option<Rc<dyn SimpleObject>> {
    common(this).and_then(|object| object.as_simple_object())
}

fn equipped<This: LinkedSpaceObject + ?Sized>(this: &This) -> Option<Rc<dyn EquippedObject>> {
    common(this).and_then(|object| object.as_equipped_object())
}

fn gun(equip: &Rc<dyn Equip>) -> Rc<GunEquip> {
    equip
        .downcast::<GunEquip>()
        .unwrap_or_else(|| panic!("Unable to cast the equipment to GunEquip."))
}

fn scanner_of(equipped_object: &Rc<dyn EquippedObject>) -> Option<Rc<ScannerEquip>> {
    equipped_object
        .equipped_object_base()
        .equip_manager
        .find_first(EquipType::Scanner)
        .map(|equip| {
            equip
                .downcast::<ScannerEquip>()
                .unwrap_or_else(|| panic!("Unable to cast the equipment to ScannerEquip."))
        })
}

fn dotnet_min(x: f32, y: f32) -> f32 {
    if x != y {
        if !x.is_nan() {
            return if x < y { x } else { y };
        }
        return x;
    }
    if x.is_sign_negative() { x } else { y }
}

fn dotnet_max(x: f32, y: f32) -> f32 {
    if x != y {
        if !x.is_nan() {
            return if x < y { y } else { x };
        }
        return x;
    }
    if y.is_sign_negative() { x } else { y }
}

pub fn linked_space_object_destruct_default<This: LinkedSpaceObject + ?Sized>(this: &This) {
    ICommonObjectLink::link(this).delete();
    let watchable: Rc<dyn IWatchable> = this.linked_space_object_rc();
    <dyn IWatchable>::destruct(&watchable);
}

pub fn linked_space_object_link<This: LinkedSpaceObject + ?Sized>(
    this: &This,
) -> Rc<CommonObjectLink> {
    this.linked_space_object_base().link.clone()
}

pub fn linked_space_object_get_toughness<This: LinkedSpaceObject + ?Sized>(this: &This) -> i32 {
    if let Some(equipped_object) = equipped(this) {
        let mut rank = 0u32;
        ReputationVibe::get_rank(equipped_object.equipped_object_base().vibe.get(), &mut rank);
        return rank as i32;
    }
    0
}

pub fn linked_space_object_get_common_object<This: LinkedSpaceObject + ?Sized>(
    this: &This,
) -> Option<Rc<dyn GameObject>> {
    common(this)
}

pub fn linked_space_object_get_position<This: LinkedSpaceObject + ?Sized>(this: &This) -> Vector {
    required(this).get_position()
}

pub fn linked_space_object_get_velocity<This: LinkedSpaceObject + ?Sized>(this: &This) -> Vector {
    required(this).get_velocity()
}

pub fn linked_space_object_get_angular_velocity<This: LinkedSpaceObject + ?Sized>(
    this: &This,
) -> Vector {
    required(this).get_angular_velocity()
}

pub fn linked_space_object_get_orientation<This: LinkedSpaceObject + ?Sized>(
    this: &This,
) -> Matrix3 {
    required(this).get_orientation()
}

pub fn linked_space_object_get_transform<This: LinkedSpaceObject + ?Sized>(
    this: &This,
) -> Transform {
    required(this).get_transform()
}

pub fn linked_space_object_get_instance<This: LinkedSpaceObject + ?Sized>(
    this: &This,
) -> Option<Rc<EngineInstance>> {
    required(this)
        .engine_object_base()
        .instance
        .borrow()
        .clone()
}

pub fn linked_space_object_get_id<This: LinkedSpaceObject + ?Sized>(this: &This) -> ObjectId {
    match simple(this) {
        Some(simple) => simple.get_id(),
        None => ObjectId::none(),
    }
}

pub fn linked_space_object_get_archetype_extents<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    minimum: &mut Vector,
    maximum: &mut Vector,
) -> ObjectResult {
    if required(this).get_surface_extents(minimum, maximum) {
        return ObjectResult::Ok;
    }

    minimum.z = 0.0;
    minimum.y = 0.0;
    minimum.x = 0.0;
    maximum.z = 0.0;
    maximum.y = 0.0;
    maximum.x = 0.0;
    ObjectResult::Failed
}

pub fn linked_space_object_get_physical_radius<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    radius: &mut f32,
    center: &mut Vector,
) -> ObjectResult {
    *radius = required(this).get_physical_radius(center);
    ObjectResult::Ok
}

pub fn linked_space_object_get_mass<This: LinkedSpaceObject + ?Sized>(this: &This) -> f32 {
    required(this).get_mass()
}

pub fn linked_space_object_get_status<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    hit_points: &mut f32,
) {
    let Some(simple) = simple(this) else {
        return;
    };
    if simple.get_object_type() != ObjectType::TradelaneRing {
        *hit_points = simple.get_relative_health();
        if *hit_points < 0.0 {
            *hit_points = 0.0;
        }
        return;
    }

    let equipped_object = common(this)
        .and_then(|object| object.as_equipped_object())
        .unwrap_or_else(|| panic!("Unable to cast the object to EquippedObject."));
    for shield in equipped_object
        .equipped_object_base()
        .equip_manager
        .equipment(EquipType::Shield, false)
    {
        if !shield.is_functioning() {
            *hit_points = 0.0;
            break;
        }
        *hit_points = 1.0;
    }
}

pub fn linked_space_object_get_status_max_hit_points<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    hit_points: &mut f32,
    max_hit_points: &mut f32,
) {
    if let Some(simple) = simple(this) {
        *hit_points = simple.get_hit_points();
        *max_hit_points = simple.get_max_hit_points();
    }
}

pub fn linked_space_object_get_shield_status<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    health: &mut f32,
) {
    let mut shield = 0.0;
    let mut max_shield = 0.0;
    let result =
        ReadOnlySpaceObject::get_shield_status_max_health(this, &mut shield, &mut max_shield);
    if result == ObjectResult::Ok {
        *health = if max_shield > 0.0 {
            shield / max_shield
        } else {
            0.0
        };
    }
}

pub fn linked_space_object_get_shield_status_max_health<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    health: &mut f32,
    max_health: &mut f32,
) -> ObjectResult {
    let Some(equipped_object) = equipped(this) else {
        return ObjectResult::NotSupported;
    };

    *health = 0.0;
    *max_health = 0.0;
    for equip in equipped_object
        .equipped_object_base()
        .equip_manager
        .equipment(EquipType::Shield, false)
    {
        *health += equip.get_hit_points();
        *max_health += equip.get_max_hit_points();
    }
    ObjectResult::Ok
}

pub fn linked_space_object_get_time_to_accelerate<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    throttle: f32,
    start_speed: f32,
    end_speed: f32,
    thrust: MotionEstimateThrustEquipType,
) -> f32 {
    ship(this).map_or(-1.0, |ship| {
        ship.get_time_to_accelerate(throttle, start_speed, end_speed, thrust)
    })
}

pub fn linked_space_object_get_distance_traveled<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    throttle: f32,
    start_speed: f32,
    time: f32,
    thrust: MotionEstimateThrustEquipType,
) -> f32 {
    ship(this).map_or(-1.0, |ship| {
        ship.get_distance_traveled(throttle, start_speed, time, thrust)
    })
}

pub fn linked_space_object_get_initial_speed_to_coast_distance<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    distance: f32,
    cruise: bool,
) -> f32 {
    ship(this).map_or(-1.0, |ship| {
        ship.get_initial_speed_to_coast_distance(distance, cruise)
    })
}

pub fn linked_space_object_get_projected_throttle<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    speed: f32,
    thrust: MotionEstimateThrustEquipType,
) -> f32 {
    ship(this).map_or(-1.0, |ship| ship.get_projected_throttle(speed, thrust))
}

pub fn linked_space_object_get_speed<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    throttle: f32,
    thrust: MotionEstimateThrustEquipType,
) -> f32 {
    ship(this).map_or(-1.0, |ship| ship.get_speed(throttle, thrust))
}

pub fn linked_space_object_get_time_to_accelerate_angularly<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    throttle_x: f32,
    throttle_y: f32,
    start_speed: f32,
    end_speed: f32,
) -> f32 {
    ship(this).map_or(-1.0, |ship| {
        ship.get_time_to_accelerate_angularly(throttle_x, throttle_y, start_speed, end_speed)
    })
}

pub fn linked_space_object_get_angular_distance_traveled_throttle_x_throttle_y<
    This: LinkedSpaceObject + ?Sized,
>(
    this: &This,
    throttle_x: f32,
    throttle_y: f32,
    start_speed: f32,
    time: f32,
) -> f32 {
    ship(this).map_or(-1.0, |ship| {
        ship.get_angular_distance_traveled_throttle_x_throttle_y(
            throttle_x,
            throttle_y,
            start_speed,
            time,
        )
    })
}

pub fn linked_space_object_get_angular_distance_traveled<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    throttle_z: f32,
    start_speed: f32,
    time: f32,
) -> f32 {
    ship(this).map_or(-1.0, |ship| {
        ship.get_angular_distance_traveled(throttle_z, start_speed, time)
    })
}

pub fn linked_space_object_get_projected_axis_throttle_xy<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    speed: f32,
) -> f32 {
    ship(this).map_or(-1.0, |ship| ship.get_projected_axis_throttle_xy(speed))
}

pub fn linked_space_object_get_angular_speed_xy<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    throttle_x: f32,
    throttle_y: f32,
) -> f32 {
    ship(this).map_or(-1.0, |ship| {
        ship.get_angular_speed_xy(throttle_x, throttle_y)
    })
}

pub fn linked_space_object_get_angular_speed_z<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    throttle_z: f32,
) -> f32 {
    ship(this).map_or(-1.0, |ship| ship.get_angular_speed_z(throttle_z))
}

pub fn linked_space_object_get_max_bank_angle<This: LinkedSpaceObject + ?Sized>(
    this: &This,
) -> f32 {
    ship(this).map_or(0.0, |ship| ship.get_max_bank_angle())
}

pub fn linked_space_object_get_throttle<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    throttle: &mut f32,
) {
    if let Some(ship) = ship(this) {
        *throttle = ship.get_throttle();
    }
}

pub fn linked_space_object_get_axis_throttle<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    throttle: &mut Vector,
) -> ObjectResult {
    if let Some(ship) = ship(this) {
        *throttle = ship.get_axis_throttle();
        return ObjectResult::Ok;
    }
    ObjectResult::NotSupported
}

pub fn linked_space_object_get_nudge_vector<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    nudge: &mut Vector,
) -> ObjectResult {
    if let Some(ship) = ship(this) {
        *nudge = ship.get_nudge_vector();
        return ObjectResult::Ok;
    }
    ObjectResult::NotSupported
}

pub fn linked_space_object_get_strafe_direction<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    direction: &mut StrafeDirection,
) -> ObjectResult {
    if let Some(ship) = ship(this) {
        *direction = ship.get_strafe_direction();
        return ObjectResult::Ok;
    }
    ObjectResult::NotSupported
}

pub fn linked_space_object_is_cruise_active<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    active: &mut bool,
) -> ObjectResult {
    if let Some(ship) = ship(this) {
        *active = ship.is_cruise_active();
        return ObjectResult::Ok;
    }
    ObjectResult::NotSupported
}

pub fn linked_space_object_is_cruise_active_charging<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    active: &mut bool,
    charging: &mut bool,
) {
    let Some(ship) = ship(this) else {
        return;
    };

    let Some(engine) = ship
        .base
        .equip_manager
        .find_first(EquipType::Engine)
        .and_then(|equip| equip.downcast::<EngineEquip>())
    else {
        return;
    };

    *active = engine.is_cruise_engaged();
    *charging = if *active {
        engine.cruise_charge_time_elapsed.get() < engine.get_cruise_charge_time()
    } else {
        false
    };
}

pub fn linked_space_object_are_thrusters_active<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    active: &mut bool,
) {
    if let Some(ship) = ship(this) {
        *active = ship.any_thrusters_on();
    }
}

pub fn linked_space_object_get_attitude_towards<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    attitude: &mut f32,
    other: Option<&Rc<dyn ReadOnlySpaceObject>>,
) -> ObjectResult {
    let Some(other) = other else {
        return ObjectResult::Invalid;
    };

    let other_object = other
        .get_common_object()
        .and_then(|object| object.as_equipped_object());
    let own_object = equipped(this);
    if let (Some(other_object), Some(own_object)) = (other_object, own_object) {
        *attitude = own_object.attitude_towards(&other_object);
        return ObjectResult::Ok;
    }
    ObjectResult::NotSupported
}

pub fn linked_space_object_get_attitude_towards_symmetrical<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    attitude: &mut f32,
    other: Option<&Rc<dyn ReadOnlySpaceObject>>,
    other_attitude: &mut f32,
) -> ObjectResult {
    let Some(other) = other else {
        return ObjectResult::Invalid;
    };

    let other_object = other
        .get_common_object()
        .and_then(|object| object.as_equipped_object());
    let own_object = equipped(this);
    if let (Some(other_object), Some(own_object)) = (other_object, own_object) {
        own_object.attitude_towards_symmetrical(attitude, &other_object, other_attitude);
        return ObjectResult::Ok;
    }
    ObjectResult::NotSupported
}

pub fn linked_space_object_get_target<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    target: &mut Option<Rc<dyn SpaceObject>>,
) -> ObjectResult {
    let object = required(this);
    match object.game_object_base().object_class {
        GameObjectClass::Guided => {
            *target = object
                .downcast::<Guided>()
                .unwrap_or_else(|| panic!("Unable to cast the object to Guided."))
                .get_target();
            ObjectResult::Ok
        }
        GameObjectClass::Ship => {
            *target = object
                .downcast::<Ship>()
                .unwrap_or_else(|| panic!("Unable to cast the object to Ship."))
                .get_target();
            ObjectResult::Ok
        }
        _ => ObjectResult::NotSupported,
    }
}

pub fn linked_space_object_query_object_type<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    r#type: &mut ObjectType,
) -> ObjectResult {
    *r#type = ObjectType::None;
    if let Some(simple) = simple(this) {
        *r#type = simple.get_object_type();
        return ObjectResult::Ok;
    }
    ObjectResult::NotSupported
}

pub fn linked_space_object_get_base<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    base: &mut BaseId,
) {
    if let Some(solar) = solar(this) {
        *base = solar.get_base();
    }
}

pub fn linked_space_object_get_dock_target<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    target: &mut BaseId,
) {
    if let Some(solar) = solar(this) {
        *target = solar.get_dock_target();
    }
}

pub fn linked_space_object_get_scanner_interference<This: LinkedSpaceObject + ?Sized>(
    this: &This,
) -> f32 {
    simple(this).map_or(0.0, |simple| simple.get_scanner_interference())
}

pub fn linked_space_object_is_dying<This: LinkedSpaceObject + ?Sized>(_this: &This) -> bool {
    false
}

pub fn linked_space_object_is_player<This: LinkedSpaceObject + ?Sized>(this: &This) -> bool {
    ship(this).is_some_and(|ship| ship.is_player())
}

pub fn linked_space_object_get_hardpoint_orientation<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    name: Option<&str>,
    position: &mut Vector,
    orientation: &mut Matrix3,
) -> ObjectResult {
    let instance = required(this)
        .engine_object_base()
        .instance
        .borrow()
        .clone();
    if Hierarchy::hardpoint_position_orientation(instance.as_ref(), name, position, orientation) {
        ObjectResult::Ok
    } else {
        ObjectResult::NotFound
    }
}

pub fn linked_space_object_find_equipment<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    ids: &mut [u16],
    max_ids: u32,
    types: EquipType,
) -> ObjectResult {
    let Some(equipped_object) = equipped(this) else {
        return ObjectResult::NotSupported;
    };

    let mut count = 0u32;
    for equip in equipped_object
        .equipped_object_base()
        .equip_manager
        .equipment(types, false)
    {
        if count >= max_ids {
            break;
        }
        ids[count as usize] = equip.get_id();
        count += 1;
    }
    if count < max_ids {
        ids[count as usize] = SubObjectIds::NONE;
    }
    ObjectResult::Ok
}

pub fn linked_space_object_get_equipment_status<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    status: &mut EquipStatus,
    id: u16,
) -> ObjectResult {
    let (equip, result) = this.find_equipment_u16_object_result(id);
    if let Some(equip) = equip {
        equip.get_status(status);
    }
    result
}

pub fn linked_space_object_get_target_lead_fire_position<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    gun_id: u16,
    position: &mut Vector,
) {
    let (equip, _) = this.find_equipment_u16_object_result(gun_id);
    let Some(equip) = equip else {
        return;
    };
    if equip.get_type() != EquipType::Gun {
        return;
    }
    gun(&equip).compute_target_lead_position(position);
}

pub fn linked_space_object_is_pointing_at<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    pointing: &mut bool,
    gun_id: u16,
    tolerance: f32,
) {
    let (equip, _) = this.find_equipment_u16_object_result(gun_id);
    let Some(equip) = equip else {
        return;
    };
    if equip.get_type() != EquipType::Gun {
        return;
    }
    *pointing = gun(&equip).can_see_target_object(tolerance);
}

pub fn linked_space_object_can_point_at<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    can: &mut bool,
    gun_id: u16,
    position: Vector,
    tolerance: f32,
) {
    let (equip, _) = this.find_equipment_u16_object_result(gun_id);
    let Some(equip) = equip else {
        return;
    };
    if equip.get_type() != EquipType::Gun {
        return;
    }
    *can = gun(&equip).can_point_at(position, tolerance);
}

pub fn linked_space_object_get_subtarget<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    sub_object_id: &mut u16,
) {
    let object = required(this);
    match object.game_object_base().object_class {
        GameObjectClass::Guided => {
            *sub_object_id = object
                .downcast::<Guided>()
                .unwrap_or_else(|| panic!("Unable to cast the object to Guided."))
                .sub_target
                .get()
        }
        GameObjectClass::Ship => {
            *sub_object_id = object
                .downcast::<Ship>()
                .unwrap_or_else(|| panic!("Unable to cast the object to Ship."))
                .sub_target
                .get()
        }
        _ => {}
    }
}

pub fn linked_space_object_get_formation_offset<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    offset: &mut Vector,
) {
    if let Some(ship) = ship(this) {
        *offset = ship.formation_offset.get();
    }
}

pub fn linked_space_object_get_formation_leader<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    leader: &mut Option<Rc<dyn SpaceObject>>,
) {
    if let Some(ship) = ship(this) {
        *leader = ship.formation_leader.get();
    }
}

pub fn linked_space_object_get_center_of_mass<This: LinkedSpaceObject + ?Sized>(
    this: &This,
) -> Vector {
    required(this).get_center_of_mass()
}

pub fn linked_space_object_get_sub_object_center_of_mass<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    sub_object_id: u16,
    center: &mut Vector,
) -> ObjectResult {
    if let Some(equipped_object) = equipped(this) {
        return if equipped_object.get_sub_object_center_of_mass(sub_object_id, center) {
            ObjectResult::Ok
        } else {
            ObjectResult::NotFound
        };
    }
    ObjectResult::NotSupported
}

pub fn linked_space_object_is_targetable<This: LinkedSpaceObject + ?Sized>(this: &This) -> bool {
    simple(this).is_some_and(|simple| simple.is_targetable())
}

pub fn linked_space_object_get_scanlist<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    list: &mut Option<Rc<ScanList>>,
    types: ObjectTypeSet,
    all: bool,
) -> ObjectResult {
    *list = None;

    let Some(equipped_object) = equipped(this) else {
        return ObjectResult::NotSupported;
    };
    let Some(scanner) = scanner_of(&equipped_object) else {
        return ObjectResult::NotFound;
    };

    if !all {
        scanner.clear_cache();
    }
    scanner.scan_for_types(types);
    *list = Some(scanner.scan_list.clone());
    ObjectResult::Ok
}

pub fn linked_space_object_get_equipment_value<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    value: &mut EquipmentValue,
    id: u16,
    r#type: EquipmentValueType,
    time: f32,
) -> ObjectResult {
    let (equip, mut result) = this.find_equipment_u16_object_result(id);
    let Some(equip) = equip else {
        return result;
    };

    result = ObjectResult::NotSupported;
    let equip_type = equip.get_type();
    if equip_type == EquipType::Gun {
        let gun = gun(&equip);
        result = ObjectResult::Ok;
        match r#type {
            EquipmentValueType::Power => value.as_float = gun.get_power_draw_per_fire(),
            EquipmentValueType::HullDamage => {
                value.as_float = gun.get_projectiles_per_fire() as f32
                    * gun.munition_archetype().hull_damage.get()
            }
            EquipmentValueType::RefireDelay => {
                value.as_float = gun.gun_archetype().base.refire_delay.get()
            }
            EquipmentValueType::AmmoCount => value.as_int = gun.get_ammo_count(),
            EquipmentValueType::Range => value.as_float = gun.get_munition_range(),
            EquipmentValueType::MunitionKind => {
                let munition = gun.munition_archetype();
                if munition.cruise_disruptor.get() {
                    value.as_munition_kind = MunitionKind::CruiseDisruptor;
                } else if munition.hardpoint_type.get() == HardpointType::Torpedo {
                    value.as_munition_kind = MunitionKind::Torpedo;
                } else {
                    value.as_munition_kind =
                        if munition.seeker.get() != ArchetypeMunitionSeekerType::None {
                            MunitionKind::Seeking
                        } else {
                            MunitionKind::Other
                        };
                }
            }
            EquipmentValueType::MuzzleVelocity => {
                value.as_float = gun.gun_archetype().base.muzzle_velocity.get()
            }
            EquipmentValueType::AutoTurret => value.as_bool = gun.gun_archetype().auto_turret.get(),
            EquipmentValueType::Seeking => {
                value.as_bool =
                    gun.munition_archetype().seeker.get() != ArchetypeMunitionSeekerType::None
            }
            EquipmentValueType::TargetId => {
                let mut target: Option<Rc<dyn SimpleObject>> = None;
                let mut sub_object_id = 0u16;
                gun.get_target(&mut target, &mut sub_object_id);
                value.as_object_id = match target {
                    Some(target) => target.get_id(),
                    None => ObjectId::none(),
                };
            }
            _ => result = ObjectResult::NotSupported,
        }
    } else if equip_type == EquipType::Thruster {
        if r#type == EquipmentValueType::Power {
            value.as_float = equip
                .downcast::<ThrusterEquip>()
                .unwrap_or_else(|| panic!("Unable to cast the equipment to ThrusterEquip."))
                .get_power_draw();
            result = ObjectResult::Ok;
        }
    } else if equip_type == EquipType::Engine {
        if r#type == EquipmentValueType::Power {
            let throttle = dotnet_max(-1.0, dotnet_min(1.0, time));
            if throttle != time {
                return ObjectResult::Invalid;
            }
            value.as_float = equip
                .downcast::<EngineEquip>()
                .unwrap_or_else(|| panic!("Unable to cast the equipment to EngineEquip."))
                .get_power_draw(throttle);
            result = ObjectResult::Ok;
        }
    } else if equip_type == EquipType::Power {
        let power = || {
            equip
                .downcast::<PowerEquip>()
                .unwrap_or_else(|| panic!("Unable to cast the equipment to PowerEquip."))
        };
        if r#type == EquipmentValueType::Power {
            value.as_float = power().get_charge_rate();
            result = ObjectResult::Ok;
        } else if r#type == EquipmentValueType::Capacity {
            value.as_float = power().get_capacity();
            result = ObjectResult::Ok;
        }
    } else if equip_type == EquipType::Scanner {
        let scanner = || {
            equip
                .downcast::<ScannerEquip>()
                .unwrap_or_else(|| panic!("Unable to cast the equipment to ScannerEquip."))
        };
        if r#type == EquipmentValueType::Range {
            value.as_float = scanner().get_radar_range();
            result = ObjectResult::Ok;
        } else if r#type == EquipmentValueType::CargoScanRange {
            value.as_float = scanner().scanner_archetype().cargo_scan_range.get();
            result = ObjectResult::Ok;
        }
    } else if equip_type == EquipType::Tractor && r#type == EquipmentValueType::Range {
        value.as_float = equip
            .downcast::<TractorEquip>()
            .unwrap_or_else(|| panic!("Unable to cast the equipment to TractorEquip."))
            .get_range();
        result = ObjectResult::Ok;
    }
    result
}

pub fn linked_space_object_has_dock_hardpoints<This: LinkedSpaceObject + ?Sized>(
    this: &This,
) -> bool {
    let Some(equipped_object) = equipped(this) else {
        return false;
    };

    let docks = equipped_object
        .equipped_archetype()
        .archetype_equipped_object_base()
        .dock_info
        .borrow()
        .clone();
    for dock in docks.iter() {
        let r#type = dock.r#type.get();
        if r#type == TerminalType::Berth
            || r#type == TerminalType::Ring
            || r#type == TerminalType::Jump
        {
            return true;
        }
    }
    false
}

pub fn linked_space_object_get_dock_hardpoints<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    index: i32,
    r#type: &mut TerminalType,
    dock: &mut Transform,
    first_approach: &mut Transform,
    second_approach: &mut Transform,
    radius: &mut f32,
) {
    let Some(equipped_object) = equipped(this) else {
        return;
    };

    let equipped_archetype = equipped_object.equipped_archetype();
    if !equipped_archetype.dock_terminal_valid(index) {
        return;
    }

    let dock_info = equipped_archetype
        .archetype_equipped_object_base()
        .dock_info
        .borrow()[index as usize]
        .clone();
    *r#type = dock_info.r#type.get();
    *radius = dock_info.radius.get();

    let hardpoint = dock_info.hardpoint.borrow().get_string();
    if ReadOnlySpaceObject::get_hardpoint_orientation(
        this,
        Some(&hardpoint),
        &mut dock.translation,
        &mut dock.orientation,
    ) != ObjectResult::Ok
        || !hardpoint.contains("hpdockmount")
    {
        Log::warning("station hardpoint in file must be misnamed");
        return;
    }

    let letter = hardpoint
        .chars()
        .last()
        .expect("The hardpoint has no name.");

    let mut name = format!("hpdockpoint{}01", letter);
    if ReadOnlySpaceObject::get_hardpoint_orientation(
        this,
        Some(&name),
        &mut first_approach.translation,
        &mut first_approach.orientation,
    ) != ObjectResult::Ok
    {
        *first_approach = *dock;
    }

    name = format!("hpdockpoint{}02", letter);
    if ReadOnlySpaceObject::get_hardpoint_orientation(
        this,
        Some(&name),
        &mut second_approach.translation,
        &mut second_approach.orientation,
    ) != ObjectResult::Ok
    {
        *second_approach = *dock;
    }
}

pub fn linked_space_object_enumerate_cargo<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    enumerator: &Rc<dyn ReadOnlySpaceObjectCargoEnumerator>,
) {
    let Some(equipped_object) = equipped(this) else {
        return;
    };

    for equip in equipped_object
        .equipped_object_base()
        .equip_manager
        .equipment(EquipType::Cargo, false)
    {
        let count = equip
            .downcast::<CargoEquip>()
            .unwrap_or_else(|| panic!("Unable to cast the equipment to CargoEquip."))
            .get_count();
        if !enumerator.cargo(equip.get_id(), &equip.get_archetype(), count) {
            break;
        }
    }
}

pub fn linked_space_object_scan_cargo<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    scanner: &Rc<dyn SpaceObject>,
    cargo: &Rc<EquipmentItemVector>,
) -> ObjectResult {
    let Some(equipped_object) = equipped(this) else {
        return ObjectResult::NotSupported;
    };

    let scanner_equip = scanner_of(&equipped_object);
    let other = scanner
        .get_common_object()
        .and_then(|object| object.as_equipped_object());
    if let (Some(scanner_equip), Some(other)) = (scanner_equip, other)
        && scanner_equip.scan_cargo(Some(&other)) == ScannerEquipScanResult::Ok
    {
        let scanned = scanner_equip.scanned_cargo.borrow().clone();
        cargo.copy_items(&scanned);
        return ObjectResult::Ok;
    }
    ObjectResult::NotSupported
}

pub fn linked_space_object_get_lane_direction<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    transform: Transform,
    forward: &mut bool,
) -> ObjectResult {
    if !solar(this).is_some_and(|solar| solar.is_lane_ring()) {
        return ObjectResult::Invalid;
    }

    let mut radius = 0.0;
    let mut center = Vector::default();
    if ReadOnlySpaceObject::get_physical_radius(this, &mut radius, &mut center) != ObjectResult::Ok
    {
        center = ReadOnlySpaceObject::get_position(this);
    }
    *forward = Vector::dot(
        center - transform.translation,
        ReadOnlySpaceObject::get_orientation(this).get_k(),
    ) < 0.0;
    ObjectResult::Ok
}

pub fn linked_space_object_get_ring_side<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    transform: Transform,
    side: &mut bool,
) {
    if !solar(this).is_some_and(|solar| solar.is_lane_ring()) {
        return;
    }

    let axis = ReadOnlySpaceObject::get_orientation(this).get_k();
    *side = Vector::dot(
        transform.translation - ReadOnlySpaceObject::get_position(this),
        axis,
    ) > 0.0;
}

pub fn linked_space_object_traverse_rings<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    ring: &mut ObjectId,
    forward: bool,
) -> ObjectResult {
    let Some(solar) = solar(this).filter(|solar| solar.is_lane_ring()) else {
        return ObjectResult::Invalid;
    };

    *ring = if forward {
        solar.next_ring.get()
    } else {
        solar.previous_ring.get()
    };
    if ring.is_valid() {
        ObjectResult::Ok
    } else {
        ObjectResult::NotFound
    }
}

pub fn linked_space_object_is_using_tradelane<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    using_lane: &mut bool,
) {
    *using_lane = ship(this).is_some_and(|ship| ship.is_using_tradelane());
}

pub fn linked_space_object_get_lane_start<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    lane: Option<&Rc<dyn ReadOnlySpaceObject>>,
    start: &mut Option<Rc<dyn ReadOnlySpaceObject>>,
    position: &mut Vector,
    direction: &mut Vector,
) -> ObjectResult {
    let Some(simple) = simple(this) else {
        return ObjectResult::NotSupported;
    };
    LaneAction::get_lane_start(
        Some(&this.read_only_space_object_rc()),
        lane,
        start,
        position,
        direction,
        &simple.required_object_database(),
    )
}

pub fn linked_space_object_get_follow_offset<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    offset: &mut Vector,
) {
    if let Some(ship) = ship(this) {
        *offset = ship.get_follow_offset();
    }
}

pub fn linked_space_object_get_follow_leader<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    leader: &mut Option<Rc<dyn SpaceObject>>,
) {
    if let Some(ship) = ship(this) {
        *leader = ship.get_follow_leader();
    }
}

pub fn linked_space_object_generate_follow_offset<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    leader: Option<&Rc<dyn ReadOnlySpaceObject>>,
    offset: &mut Transform,
) -> bool {
    ship(this).is_some_and(|ship| ship.generate_follow_offset(leader, offset))
}

pub fn linked_space_object_get_behavior_id<This: LinkedSpaceObject + ?Sized>(
    this: &This,
) -> BehaviorType {
    let Some(equipped_object) = equipped(this) else {
        return BehaviorType::None;
    };

    if let Some(manager) = equipped_object.get_behavior_interface() {
        return manager.current_behavior.get();
    }
    equipped_object.equipped_object_base().own_behavior.get()
}

pub fn linked_space_object_get_formation_followers<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    followers: &mut [Option<Rc<dyn SpaceObject>>],
    max_followers: u32,
) -> i32 {
    ship(this).map_or(0, |ship| {
        ship.get_formation_followers(followers, max_followers)
    })
}

pub fn linked_space_object_get_atmosphere_range<This: LinkedSpaceObject + ?Sized>(
    this: &This,
    range: &mut f32,
) {
    if let Some(solar) = solar(this) {
        *range = solar.get_atmosphere_range();
    }
}
