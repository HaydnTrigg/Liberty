use crate::common::ArchetypeId;
use crate::common::CacheString;
use crate::common::CollisionGroupState;
use crate::common::CollisionGroupType;
use crate::common::CommReferrableState;
use crate::common::EquipType;
use crate::common::ExplosionProcess;
use crate::common::HardpointType;
use crate::common::ICommReferrable;
use crate::common::IdString;
use crate::common::IniFields;
use crate::common::IniReaderExtensionsTrait;
use crate::common::NicknameId;
use crate::common::ObjectType;
use crate::common::PhysicsArchetype;
use crate::common::PhysicsArchetypePart;
use crate::common::StringId;
use crate::common::SubObjectIds;
use crate::common::SubObjectIdsCollisionGroupIdMaker;
use crate::common::SubObjectIdsShieldIdMaker;
use crate::common::TerminalType;
use crate::common::UniqueCacheString;
use indexmap::IndexMap;
use liberty_engine::components::EngineHost;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::ArchetypeLease;
use liberty_engine::scene::EngineArchetype;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::IInstanceHandler;
use liberty_engine::scene::PartName;
use liberty_engine::scene::animation::ScriptSet;
use liberty_files::DataFolder;
use liberty_files::ini::IniReader;
use liberty_files::utf::UtfArchive;
use liberty_files::utf::UtfEntry;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use liberty_platform::eq_ignore_case;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static ARCHETYPE_OBJECT_TYPES: RefCell<Vec<Rc<ArchetypeNameValue<ObjectType>>>> = RefCell::new(Archetype::initial_object_types());
    static ARCHETYPE_EQUIPMENT_TYPES: RefCell<Vec<Rc<ArchetypeNameValue<EquipType>>>> = RefCell::new(Archetype::initial_equipment_types());
    static ARCHETYPE_COLLISION_GROUP_TYPES: RefCell<Vec<Rc<ArchetypeNameValue<CollisionGroupType>>>> = RefCell::new(Archetype::initial_collision_group_types());
    static ARCHETYPE_DOCK_TYPES: RefCell<Vec<Rc<ArchetypeNameValue<TerminalType>>>> = RefCell::new(Archetype::initial_dock_types());
    static ARCHETYPE_HARDPOINT_TYPES: RefCell<Vec<Rc<ArchetypeNameValue<HardpointType>>>> = RefCell::new(Archetype::initial_hardpoint_types());
    static ARCHETYPE_GUN_HARDPOINT_TYPES: RefCell<Vec<HardpointType>> = RefCell::new(Archetype::initial_gun_hardpoint_types());
    static ARCHETYPE_SHIELD_HARDPOINT_TYPES: RefCell<Vec<HardpointType>> = RefCell::new(Archetype::initial_shield_hardpoint_types());
    static ARCHETYPE_LARGE_TO_SMALL: RefCell<IndexMap<ArchetypeId, u16>> = RefCell::new(Default::default());
    static ARCHETYPE_SMALL_TO_LARGE: RefCell<Vec<ArchetypeId>> = RefCell::new(Default::default());
    static ARCHETYPE_SIMPLES: RefCell<Rc<ArchetypeArchetypeDatabase<dyn ArchetypeRoot>>> = RefCell::new(Archetype::initial_simples());
    static ARCHETYPE_EQUIPMENT: RefCell<Rc<ArchetypeArchetypeDatabase<dyn ArchetypeEquipment>>> = RefCell::new(Archetype::initial_equipment());
    static ARCHETYPE_SHIPS: RefCell<Rc<ArchetypeArchetypeDatabase<ArchetypeShip>>> = RefCell::new(Archetype::initial_ships());
    static ARCHETYPE_SOLARS: RefCell<Rc<ArchetypeArchetypeDatabase<ArchetypeSolar>>> = RefCell::new(Archetype::initial_solars());
    static ARCHETYPE_ASTEROIDS: RefCell<Rc<ArchetypeArchetypeDatabase<ArchetypeAsteroid>>> = RefCell::new(Archetype::initial_asteroids());
    static ARCHETYPE_DYNAMIC_ASTEROIDS: RefCell<Rc<ArchetypeArchetypeDatabase<ArchetypeDynamicAsteroid>>> = RefCell::new(Archetype::initial_dynamic_asteroids());
    static ARCHETYPE_MOTORS: RefCell<Rc<ArchetypeArchetypeDatabase<ArchetypeMotorData>>> = RefCell::new(Archetype::initial_motors());
    static ARCHETYPE_EQUIPMENT_SECTIONS: RefCell<Vec<Rc<ArchetypeEquipmentSection>>> = RefCell::new(Archetype::initial_equipment_sections());
    static ARCHETYPE_EXPLOSIONS: RefCell<BTreeMap<u32, Rc<ArchetypeExplosion>>> = RefCell::new(Default::default());
    static ARCHETYPE_EQUIPPED_OBJECT_FIELDS: Rc<IniFields<Rc<dyn ArchetypeEquippedObject>>> = ArchetypeEquippedObjectBase::initial_fields();
    static ARCHETYPE_SOLAR_FIELDS: Rc<IniFields<Rc<ArchetypeSolar>>> = ArchetypeSolar::initial_fields();
    static ARCHETYPE_EQUIPMENT_FIELDS: Rc<IniFields<Rc<dyn ArchetypeEquipment>>> = ArchetypeEquipmentBase::initial_fields();
    static ARCHETYPE_COMMODITY_FIELDS: Rc<IniFields<Rc<ArchetypeCommodity>>> = ArchetypeCommodity::initial_fields();
    static ARCHETYPE_POWER_FIELDS: Rc<IniFields<Rc<ArchetypePower>>> = ArchetypePower::initial_fields();
    static ARCHETYPE_SCANNER_FIELDS: Rc<IniFields<Rc<ArchetypeScanner>>> = ArchetypeScanner::initial_fields();
    static ARCHETYPE_LIGHT_FIELDS: Rc<IniFields<Rc<ArchetypeLight>>> = ArchetypeLight::initial_fields();
    static ARCHETYPE_TRACTOR_FIELDS: Rc<IniFields<Rc<ArchetypeTractor>>> = ArchetypeTractor::initial_fields();
    static ARCHETYPE_REPAIR_DROID_FIELDS: Rc<IniFields<Rc<ArchetypeRepairDroid>>> = ArchetypeRepairDroid::initial_fields();
    static ARCHETYPE_REPAIR_KIT_FIELDS: Rc<IniFields<Rc<ArchetypeRepairKit>>> = ArchetypeRepairKit::initial_fields();
    static ARCHETYPE_SHIELD_BATTERY_FIELDS: Rc<IniFields<Rc<ArchetypeShieldBattery>>> = ArchetypeShieldBattery::initial_fields();
    static ARCHETYPE_INTERNAL_FX_EQUIP_FIELDS: Rc<IniFields<Rc<ArchetypeInternalFxEquip>>> = ArchetypeInternalFxEquip::initial_fields();
    static ARCHETYPE_ENGINE_FIELDS: Rc<IniFields<Rc<ArchetypeEngine>>> = ArchetypeEngine::initial_fields();
    static ARCHETYPE_ARMOR_FIELDS: Rc<IniFields<Rc<ArchetypeArmor>>> = ArchetypeArmor::initial_fields();
    static ARCHETYPE_ATTACHED_EQUIPMENT_FIELDS: Rc<IniFields<Rc<dyn ArchetypeAttachedEquipment>>> = ArchetypeAttachedEquipmentBase::initial_fields();
    static ARCHETYPE_CLOAKING_DEVICE_FIELDS: Rc<IniFields<Rc<ArchetypeCloakingDevice>>> = ArchetypeCloakingDevice::initial_fields();
    static ARCHETYPE_SHIELD_GENERATOR_FIELDS: Rc<IniFields<Rc<ArchetypeShieldGenerator>>> = ArchetypeShieldGenerator::initial_fields();
    static ARCHETYPE_THRUSTER_FIELDS: Rc<IniFields<Rc<ArchetypeThruster>>> = ArchetypeThruster::initial_fields();
    static ARCHETYPE_LAUNCHER_FIELDS: Rc<IniFields<Rc<dyn ArchetypeLauncher>>> = ArchetypeLauncherBase::initial_fields();
    static ARCHETYPE_GUN_FIELDS: Rc<IniFields<Rc<ArchetypeGun>>> = ArchetypeGun::initial_fields();
    static ARCHETYPE_COUNTER_MEASURE_DROPPER_FIELDS: Rc<IniFields<Rc<ArchetypeCounterMeasureDropper>>> = ArchetypeCounterMeasureDropper::initial_fields();
    static ARCHETYPE_PROJECTILE_FIELDS: Rc<IniFields<Rc<dyn ArchetypeProjectile>>> = ArchetypeProjectileBase::initial_fields();
    static ARCHETYPE_MUNITION_BEAM_ARCHETYPE: RefCell<Option<ArchetypeLease>> = RefCell::new(Default::default());
    static ARCHETYPE_MUNITION_FIELDS: Rc<IniFields<Rc<ArchetypeMunition>>> = ArchetypeMunition::initial_fields();
    static ARCHETYPE_MINE_FIELDS: Rc<IniFields<Rc<ArchetypeMine>>> = ArchetypeMine::initial_fields();
    static ARCHETYPE_COUNTER_MEASURE_FIELDS: Rc<IniFields<Rc<ArchetypeCounterMeasure>>> = ArchetypeCounterMeasure::initial_fields();
    static ARCHETYPE_ASTEROID_FIELDS: Rc<IniFields<Rc<ArchetypeAsteroid>>> = ArchetypeAsteroid::initial_fields();
    static ARCHETYPE_EXPLOSION_PROCESS_NAMES: RefCell<Vec<Rc<ArchetypeNameValue<ExplosionProcess>>>> = RefCell::new(ArchetypeExplosion::initial_process_names());
}

macro_rules! downcast_first {
    ($value:expr, $target:ty, $($concrete:ty),+ $(,)?) => {{
        let value: Rc<dyn Any> = $value;
        $(
            let value = match value.downcast::<$concrete>() {
                Ok(concrete) => return Some(concrete as $target),
                Err(value) => value,
            };
        )+
        drop(value);
        None
    }};
}

fn archetype_cast<T: 'static>(value: Rc<dyn Any>) -> Rc<T> {
    value
        .downcast::<T>()
        .unwrap_or_else(|_| panic!("Specified cast is not valid."))
}

fn copy_cell<T: Clone>(target: &RefCell<T>, source: &RefCell<T>) {
    let value = source.borrow().clone();
    *target.borrow_mut() = value;
}

fn cache_string(text: &str) -> CacheString {
    CacheString::new_text(Some(text))
}

fn id_string(text: &str) -> IdString {
    IdString::new_name(Some(text))
}

fn is_directory_separator(character: char) -> bool {
    character == '\\' || character == '/' || character == ':'
}

fn path_extension(path: &str) -> &str {
    for (index, character) in path.char_indices().rev() {
        if character == '.' {
            return if index + 1 < path.len() {
                &path[index..]
            } else {
                ""
            };
        }
        if is_directory_separator(character) {
            break;
        }
    }
    ""
}

fn path_change_extension(path: &str, extension: &str) -> String {
    let mut stem = path;
    for (index, character) in path.char_indices().rev() {
        if character == '.' {
            stem = &path[..index];
            break;
        }
        if is_directory_separator(character) {
            break;
        }
    }
    format!("{stem}{extension}")
}

pub fn archetype_as_equipped_object(
    archetype: &Rc<dyn ArchetypeRoot>,
) -> Option<Rc<dyn ArchetypeEquippedObject>> {
    downcast_first!(
        archetype.clone(),
        Rc<dyn ArchetypeEquippedObject>,
        ArchetypeShip,
        ArchetypeSolar
    )
}

pub fn archetype_as_equipment(
    archetype: &Rc<dyn ArchetypeRoot>,
) -> Option<Rc<dyn ArchetypeEquipment>> {
    downcast_first!(
        archetype.clone(),
        Rc<dyn ArchetypeEquipment>,
        ArchetypeLootCrate,
        ArchetypeCommodity,
        ArchetypePower,
        ArchetypeScanner,
        ArchetypeLight,
        ArchetypeTractor,
        ArchetypeRepairDroid,
        ArchetypeRepairKit,
        ArchetypeShieldBattery,
        ArchetypeAttachedFxEquip,
        ArchetypeInternalFxEquip,
        ArchetypeTradeLaneEquip,
        ArchetypeEngine,
        ArchetypeArmor,
        ArchetypeCargoPod,
        ArchetypeCloakingDevice,
        ArchetypeShield,
        ArchetypeShieldGenerator,
        ArchetypeThruster,
        ArchetypeGun,
        ArchetypeMineDropper,
        ArchetypeCounterMeasureDropper,
        ArchetypeMunition,
        ArchetypeMine,
        ArchetypeCounterMeasure,
    )
}

pub fn archetype_as_attached_equipment(
    archetype: &Rc<dyn ArchetypeRoot>,
) -> Option<Rc<dyn ArchetypeAttachedEquipment>> {
    downcast_first!(
        archetype.clone(),
        Rc<dyn ArchetypeAttachedEquipment>,
        ArchetypeCargoPod,
        ArchetypeCloakingDevice,
        ArchetypeShield,
        ArchetypeShieldGenerator,
        ArchetypeThruster,
        ArchetypeGun,
        ArchetypeMineDropper,
        ArchetypeCounterMeasureDropper,
    )
}

pub fn archetype_as_launcher(
    archetype: &Rc<dyn ArchetypeRoot>,
) -> Option<Rc<dyn ArchetypeLauncher>> {
    downcast_first!(
        archetype.clone(),
        Rc<dyn ArchetypeLauncher>,
        ArchetypeGun,
        ArchetypeMineDropper,
        ArchetypeCounterMeasureDropper
    )
}

pub fn archetype_as_projectile(
    archetype: &Rc<dyn ArchetypeRoot>,
) -> Option<Rc<dyn ArchetypeProjectile>> {
    downcast_first!(
        archetype.clone(),
        Rc<dyn ArchetypeProjectile>,
        ArchetypeMunition,
        ArchetypeMine,
        ArchetypeCounterMeasure
    )
}

pub struct Archetype;

impl Archetype {
    pub fn with_object_types<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<ArchetypeNameValue<ObjectType>>>>) -> R,
    ) -> R {
        ARCHETYPE_OBJECT_TYPES.with(f)
    }
    pub fn with_equipment_types<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<ArchetypeNameValue<EquipType>>>>) -> R,
    ) -> R {
        ARCHETYPE_EQUIPMENT_TYPES.with(f)
    }
    pub fn with_collision_group_types<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<ArchetypeNameValue<CollisionGroupType>>>>) -> R,
    ) -> R {
        ARCHETYPE_COLLISION_GROUP_TYPES.with(f)
    }
    pub fn with_dock_types<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<ArchetypeNameValue<TerminalType>>>>) -> R,
    ) -> R {
        ARCHETYPE_DOCK_TYPES.with(f)
    }
    pub fn with_hardpoint_types<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<ArchetypeNameValue<HardpointType>>>>) -> R,
    ) -> R {
        ARCHETYPE_HARDPOINT_TYPES.with(f)
    }
    pub fn with_gun_hardpoint_types<R>(f: impl FnOnce(&RefCell<Vec<HardpointType>>) -> R) -> R {
        ARCHETYPE_GUN_HARDPOINT_TYPES.with(f)
    }
    pub const GUN_HARDPOINT_TYPE_COUNT: i32 = 23;
    pub fn with_shield_hardpoint_types<R>(f: impl FnOnce(&RefCell<Vec<HardpointType>>) -> R) -> R {
        ARCHETYPE_SHIELD_HARDPOINT_TYPES.with(f)
    }
    pub const SHIELD_HARDPOINT_TYPE_COUNT: i32 = 34;
    pub const SHIP_LINEAR_DRAG: f32 = 100.0;
    pub const SHIP_ANGULAR_DRAG: f32 = 0.75;
    pub const SHIP_STEERING_TORQUE: f32 = 2000.0;
    pub fn with_large_to_small<R>(f: impl FnOnce(&RefCell<IndexMap<ArchetypeId, u16>>) -> R) -> R {
        ARCHETYPE_LARGE_TO_SMALL.with(f)
    }
    pub fn with_small_to_large<R>(f: impl FnOnce(&RefCell<Vec<ArchetypeId>>) -> R) -> R {
        ARCHETYPE_SMALL_TO_LARGE.with(f)
    }
    fn initial_simples() -> Rc<ArchetypeArchetypeDatabase<dyn ArchetypeRoot>> {
        ArchetypeArchetypeDatabase::new()
    }
    pub fn with_simples<R>(
        f: impl FnOnce(&RefCell<Rc<ArchetypeArchetypeDatabase<dyn ArchetypeRoot>>>) -> R,
    ) -> R {
        ARCHETYPE_SIMPLES.with(f)
    }
    fn initial_equipment() -> Rc<ArchetypeArchetypeDatabase<dyn ArchetypeEquipment>> {
        ArchetypeArchetypeDatabase::new()
    }
    pub fn with_equipment<R>(
        f: impl FnOnce(&RefCell<Rc<ArchetypeArchetypeDatabase<dyn ArchetypeEquipment>>>) -> R,
    ) -> R {
        ARCHETYPE_EQUIPMENT.with(f)
    }
    fn initial_ships() -> Rc<ArchetypeArchetypeDatabase<ArchetypeShip>> {
        ArchetypeArchetypeDatabase::new()
    }
    pub fn with_ships<R>(
        f: impl FnOnce(&RefCell<Rc<ArchetypeArchetypeDatabase<ArchetypeShip>>>) -> R,
    ) -> R {
        ARCHETYPE_SHIPS.with(f)
    }
    fn initial_solars() -> Rc<ArchetypeArchetypeDatabase<ArchetypeSolar>> {
        ArchetypeArchetypeDatabase::new()
    }
    pub fn with_solars<R>(
        f: impl FnOnce(&RefCell<Rc<ArchetypeArchetypeDatabase<ArchetypeSolar>>>) -> R,
    ) -> R {
        ARCHETYPE_SOLARS.with(f)
    }
    fn initial_asteroids() -> Rc<ArchetypeArchetypeDatabase<ArchetypeAsteroid>> {
        ArchetypeArchetypeDatabase::new()
    }
    pub fn with_asteroids<R>(
        f: impl FnOnce(&RefCell<Rc<ArchetypeArchetypeDatabase<ArchetypeAsteroid>>>) -> R,
    ) -> R {
        ARCHETYPE_ASTEROIDS.with(f)
    }
    fn initial_dynamic_asteroids() -> Rc<ArchetypeArchetypeDatabase<ArchetypeDynamicAsteroid>> {
        ArchetypeArchetypeDatabase::new()
    }
    pub fn with_dynamic_asteroids<R>(
        f: impl FnOnce(&RefCell<Rc<ArchetypeArchetypeDatabase<ArchetypeDynamicAsteroid>>>) -> R,
    ) -> R {
        ARCHETYPE_DYNAMIC_ASTEROIDS.with(f)
    }
    fn initial_motors() -> Rc<ArchetypeArchetypeDatabase<ArchetypeMotorData>> {
        ArchetypeArchetypeDatabase::new()
    }
    pub fn with_motors<R>(
        f: impl FnOnce(&RefCell<Rc<ArchetypeArchetypeDatabase<ArchetypeMotorData>>>) -> R,
    ) -> R {
        ARCHETYPE_MOTORS.with(f)
    }
    pub fn with_equipment_sections<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<ArchetypeEquipmentSection>>>) -> R,
    ) -> R {
        ARCHETYPE_EQUIPMENT_SECTIONS.with(f)
    }
    pub fn with_explosions<R>(
        f: impl FnOnce(&RefCell<BTreeMap<u32, Rc<ArchetypeExplosion>>>) -> R,
    ) -> R {
        ARCHETYPE_EXPLOSIONS.with(f)
    }
    fn simples() -> Rc<ArchetypeArchetypeDatabase<dyn ArchetypeRoot>> {
        ARCHETYPE_SIMPLES.with(|database| database.borrow().clone())
    }
    fn equipment() -> Rc<ArchetypeArchetypeDatabase<dyn ArchetypeEquipment>> {
        ARCHETYPE_EQUIPMENT.with(|database| database.borrow().clone())
    }
    fn ships() -> Rc<ArchetypeArchetypeDatabase<ArchetypeShip>> {
        ARCHETYPE_SHIPS.with(|database| database.borrow().clone())
    }
    fn solars() -> Rc<ArchetypeArchetypeDatabase<ArchetypeSolar>> {
        ARCHETYPE_SOLARS.with(|database| database.borrow().clone())
    }
    fn asteroids() -> Rc<ArchetypeArchetypeDatabase<ArchetypeAsteroid>> {
        ARCHETYPE_ASTEROIDS.with(|database| database.borrow().clone())
    }
    fn dynamic_asteroids() -> Rc<ArchetypeArchetypeDatabase<ArchetypeDynamicAsteroid>> {
        ARCHETYPE_DYNAMIC_ASTEROIDS.with(|database| database.borrow().clone())
    }
    fn motors() -> Rc<ArchetypeArchetypeDatabase<ArchetypeMotorData>> {
        ARCHETYPE_MOTORS.with(|database| database.borrow().clone())
    }
    fn name_value<T: 'static>(name: &str, value: T) -> Rc<ArchetypeNameValue<T>> {
        ArchetypeNameValue::new_value(Some(name), value)
    }
    fn initial_object_types() -> Vec<Rc<ArchetypeNameValue<ObjectType>>> {
        vec![
            Self::name_value("NONE", ObjectType::None),
            Self::name_value("MOON", ObjectType::Moon),
            Self::name_value("PLANET", ObjectType::Planet),
            Self::name_value("SUN", ObjectType::Sun),
            Self::name_value("ASTEROID", ObjectType::Asteroid),
            Self::name_value("BLACKHOLE", ObjectType::BlackHole),
            Self::name_value("SATELLITE", ObjectType::Satellite),
            Self::name_value("DOCKING_RING", ObjectType::DockingRing),
            Self::name_value("JUMP_GATE", ObjectType::JumpGate),
            Self::name_value("JUMP_HOLE", ObjectType::JumpHole),
            Self::name_value("WEAPONS_PLATFORM", ObjectType::WeaponsPlatform),
            Self::name_value("DESTROYABLE_DEPOT", ObjectType::DestroyableDepot),
            Self::name_value("NON_TARGETABLE", ObjectType::NonTargetable),
            Self::name_value("MISSION_SATELLITE", ObjectType::MissionSatellite),
            Self::name_value("AIRLOCK_GATE", ObjectType::AirlockGate),
            Self::name_value("TRADELANE_RING", ObjectType::TradelaneRing),
            Self::name_value("STATION", ObjectType::Station),
            Self::name_value("WAYPOINT", ObjectType::Waypoint),
            Self::name_value("FIGHTER", ObjectType::Fighter),
            Self::name_value("FREIGHTER", ObjectType::Freighter),
            Self::name_value("GUNBOAT", ObjectType::Gunboat),
            Self::name_value("CRUISER", ObjectType::Cruiser),
            Self::name_value("TRANSPORT", ObjectType::Transport),
            Self::name_value("CAPITAL", ObjectType::Capital),
            Self::name_value("MINING", ObjectType::Mining),
            Self::name_value("GUIDED", ObjectType::Guided),
            Self::name_value("MINE", ObjectType::Mine),
            Self::name_value("LOOT", ObjectType::Loot),
            Self::name_value("BULLET", ObjectType::Bullet),
        ]
    }
    fn initial_equipment_types() -> Vec<Rc<ArchetypeNameValue<EquipType>>> {
        vec![
            Self::name_value("scanner", EquipType::Scanner),
            Self::name_value("engine", EquipType::Engine),
            Self::name_value("weapon", EquipType::Gun),
            Self::name_value("shield", EquipType::Shield),
            Self::name_value("thruster", EquipType::Thruster),
            Self::name_value("power", EquipType::Power),
            Self::name_value("light", EquipType::Light),
            Self::name_value("tractor", EquipType::Tractor),
            Self::name_value("attached_fx", EquipType::AttachedFx),
            Self::name_value("internal_fx", EquipType::InternalFx),
            Self::name_value("tradelane", EquipType::TradeLaneEquip),
            Self::name_value("repairdroid", EquipType::RepairDroid),
            Self::name_value("cloaking_device", EquipType::CloakingDevice),
            Self::name_value("armor", EquipType::Armor),
        ]
    }
    fn initial_collision_group_types() -> Vec<Rc<ArchetypeNameValue<CollisionGroupType>>> {
        vec![
            Self::name_value("Fin", CollisionGroupType::Fin),
            Self::name_value("Top_Fin", CollisionGroupType::TopFin),
            Self::name_value("Port_Fin", CollisionGroupType::PortFin),
            Self::name_value("Starboard_Fin", CollisionGroupType::StarboardFin),
            Self::name_value("Port_Wing", CollisionGroupType::PortWing),
            Self::name_value("Starboard_Wing", CollisionGroupType::StarboardWing),
            Self::name_value("Middle_Wing", CollisionGroupType::MiddleWing),
            Self::name_value("Engine", CollisionGroupType::Engine),
            Self::name_value("Port_Engine", CollisionGroupType::PortEngine),
            Self::name_value("Middle_Engine", CollisionGroupType::MiddleEngine),
            Self::name_value("Starboard_Engine", CollisionGroupType::StarboardEngine),
            Self::name_value("Top_Engine", CollisionGroupType::TopEngine),
            Self::name_value("Bottom_Engine", CollisionGroupType::BottomEngine),
            Self::name_value("Spoiler", CollisionGroupType::Spoiler),
            Self::name_value("Tail", CollisionGroupType::Tail),
            Self::name_value("Port_Side_Panel", CollisionGroupType::PortSidePanel),
            Self::name_value(
                "Starboard_Side_Panel",
                CollisionGroupType::StarboardSidePanel,
            ),
            Self::name_value("Port_Arm", CollisionGroupType::PortArm),
            Self::name_value("Starboard_Arm", CollisionGroupType::StarboardArm),
        ]
    }
    fn initial_dock_types() -> Vec<Rc<ArchetypeNameValue<TerminalType>>> {
        vec![
            Self::name_value("berth", TerminalType::Berth),
            Self::name_value("moor_small", TerminalType::MoorSmall),
            Self::name_value("moor_medium", TerminalType::MoorMedium),
            Self::name_value("moor_large", TerminalType::MoorLarge),
            Self::name_value("ring", TerminalType::Ring),
            Self::name_value("pad", TerminalType::Ring),
            Self::name_value("jump", TerminalType::Jump),
            Self::name_value("airlock", TerminalType::Airlock),
        ]
    }
    fn initial_hardpoint_types() -> Vec<Rc<ArchetypeNameValue<HardpointType>>> {
        vec![
            Self::name_value("hp_gun", HardpointType::Gun),
            Self::name_value("hp_shield_generator", HardpointType::ShieldGenerator),
            Self::name_value(
                "hp_fighter_shield_generator",
                HardpointType::FighterShieldGenerator,
            ),
            Self::name_value(
                "hp_elite_shield_generator",
                HardpointType::EliteShieldGenerator,
            ),
            Self::name_value(
                "hp_freighter_shield_generator",
                HardpointType::FreighterShieldGenerator,
            ),
            Self::name_value("hp_thruster", HardpointType::Thruster),
            Self::name_value("hp_torpedo", HardpointType::Torpedo),
            Self::name_value("hp_mine_dropper", HardpointType::MineDropper),
            Self::name_value("hp_turret", HardpointType::Turret),
            Self::name_value(
                "hp_countermeasure_dropper",
                HardpointType::CountermeasureDropper,
            ),
            Self::name_value("hp_cargo_pod", HardpointType::CargoPod),
            Self::name_value("hp_gun_special_1", HardpointType::GunSpecial1),
            Self::name_value("hp_gun_special_2", HardpointType::GunSpecial2),
            Self::name_value("hp_gun_special_3", HardpointType::GunSpecial3),
            Self::name_value("hp_gun_special_4", HardpointType::GunSpecial4),
            Self::name_value("hp_gun_special_5", HardpointType::GunSpecial5),
            Self::name_value("hp_gun_special_6", HardpointType::GunSpecial6),
            Self::name_value("hp_gun_special_7", HardpointType::GunSpecial7),
            Self::name_value("hp_gun_special_8", HardpointType::GunSpecial8),
            Self::name_value("hp_gun_special_9", HardpointType::GunSpecial9),
            Self::name_value("hp_gun_special_10", HardpointType::GunSpecial10),
            Self::name_value("hp_turret_special_1", HardpointType::TurretSpecial1),
            Self::name_value("hp_turret_special_2", HardpointType::TurretSpecial2),
            Self::name_value("hp_turret_special_3", HardpointType::TurretSpecial3),
            Self::name_value("hp_turret_special_4", HardpointType::TurretSpecial4),
            Self::name_value("hp_turret_special_5", HardpointType::TurretSpecial5),
            Self::name_value("hp_turret_special_6", HardpointType::TurretSpecial6),
            Self::name_value("hp_turret_special_7", HardpointType::TurretSpecial7),
            Self::name_value("hp_turret_special_8", HardpointType::TurretSpecial8),
            Self::name_value("hp_turret_special_9", HardpointType::TurretSpecial9),
            Self::name_value("hp_turret_special_10", HardpointType::TurretSpecial10),
            Self::name_value("hp_torpedo_special_1", HardpointType::TorpedoSpecial1),
            Self::name_value("hp_torpedo_special_2", HardpointType::TorpedoSpecial2),
            Self::name_value(
                "hp_fighter_shield_special_1",
                HardpointType::FighterShieldSpecial1,
            ),
            Self::name_value(
                "hp_fighter_shield_special_2",
                HardpointType::FighterShieldSpecial2,
            ),
            Self::name_value(
                "hp_fighter_shield_special_3",
                HardpointType::FighterShieldSpecial3,
            ),
            Self::name_value(
                "hp_fighter_shield_special_4",
                HardpointType::FighterShieldSpecial4,
            ),
            Self::name_value(
                "hp_fighter_shield_special_5",
                HardpointType::FighterShieldSpecial5,
            ),
            Self::name_value(
                "hp_fighter_shield_special_6",
                HardpointType::FighterShieldSpecial6,
            ),
            Self::name_value(
                "hp_fighter_shield_special_7",
                HardpointType::FighterShieldSpecial7,
            ),
            Self::name_value(
                "hp_fighter_shield_special_8",
                HardpointType::FighterShieldSpecial8,
            ),
            Self::name_value(
                "hp_fighter_shield_special_9",
                HardpointType::FighterShieldSpecial9,
            ),
            Self::name_value(
                "hp_fighter_shield_special_10",
                HardpointType::FighterShieldSpecial10,
            ),
            Self::name_value(
                "hp_elite_shield_special_1",
                HardpointType::EliteShieldSpecial1,
            ),
            Self::name_value(
                "hp_elite_shield_special_2",
                HardpointType::EliteShieldSpecial2,
            ),
            Self::name_value(
                "hp_elite_shield_special_3",
                HardpointType::EliteShieldSpecial3,
            ),
            Self::name_value(
                "hp_elite_shield_special_4",
                HardpointType::EliteShieldSpecial4,
            ),
            Self::name_value(
                "hp_elite_shield_special_5",
                HardpointType::EliteShieldSpecial5,
            ),
            Self::name_value(
                "hp_elite_shield_special_6",
                HardpointType::EliteShieldSpecial6,
            ),
            Self::name_value(
                "hp_elite_shield_special_7",
                HardpointType::EliteShieldSpecial7,
            ),
            Self::name_value(
                "hp_elite_shield_special_8",
                HardpointType::EliteShieldSpecial8,
            ),
            Self::name_value(
                "hp_elite_shield_special_9",
                HardpointType::EliteShieldSpecial9,
            ),
            Self::name_value(
                "hp_elite_shield_special_10",
                HardpointType::EliteShieldSpecial10,
            ),
            Self::name_value(
                "hp_freighter_shield_special_1",
                HardpointType::FreighterShieldSpecial1,
            ),
            Self::name_value(
                "hp_freighter_shield_special_2",
                HardpointType::FreighterShieldSpecial2,
            ),
            Self::name_value(
                "hp_freighter_shield_special_3",
                HardpointType::FreighterShieldSpecial3,
            ),
            Self::name_value(
                "hp_freighter_shield_special_4",
                HardpointType::FreighterShieldSpecial4,
            ),
            Self::name_value(
                "hp_freighter_shield_special_5",
                HardpointType::FreighterShieldSpecial5,
            ),
            Self::name_value(
                "hp_freighter_shield_special_6",
                HardpointType::FreighterShieldSpecial6,
            ),
            Self::name_value(
                "hp_freighter_shield_special_7",
                HardpointType::FreighterShieldSpecial7,
            ),
            Self::name_value(
                "hp_freighter_shield_special_8",
                HardpointType::FreighterShieldSpecial8,
            ),
            Self::name_value(
                "hp_freighter_shield_special_9",
                HardpointType::FreighterShieldSpecial9,
            ),
            Self::name_value(
                "hp_freighter_shield_special_10",
                HardpointType::FreighterShieldSpecial10,
            ),
        ]
    }
    fn initial_gun_hardpoint_types() -> Vec<HardpointType> {
        vec![
            HardpointType::Gun,
            HardpointType::GunSpecial1,
            HardpointType::GunSpecial2,
            HardpointType::GunSpecial3,
            HardpointType::GunSpecial4,
            HardpointType::GunSpecial5,
            HardpointType::GunSpecial6,
            HardpointType::GunSpecial7,
            HardpointType::GunSpecial8,
            HardpointType::GunSpecial9,
            HardpointType::GunSpecial10,
            HardpointType::TurretSpecial1,
            HardpointType::TurretSpecial2,
            HardpointType::TurretSpecial3,
            HardpointType::TurretSpecial4,
            HardpointType::TurretSpecial5,
            HardpointType::TurretSpecial6,
            HardpointType::TurretSpecial7,
            HardpointType::TurretSpecial8,
            HardpointType::TurretSpecial9,
            HardpointType::TurretSpecial10,
            HardpointType::TorpedoSpecial1,
            HardpointType::TorpedoSpecial2,
        ]
    }
    fn initial_shield_hardpoint_types() -> Vec<HardpointType> {
        vec![
            HardpointType::ShieldGenerator,
            HardpointType::FighterShieldGenerator,
            HardpointType::EliteShieldGenerator,
            HardpointType::FreighterShieldGenerator,
            HardpointType::FighterShieldSpecial1,
            HardpointType::FighterShieldSpecial2,
            HardpointType::FighterShieldSpecial3,
            HardpointType::FighterShieldSpecial4,
            HardpointType::FighterShieldSpecial5,
            HardpointType::FighterShieldSpecial6,
            HardpointType::FighterShieldSpecial7,
            HardpointType::FighterShieldSpecial8,
            HardpointType::FighterShieldSpecial9,
            HardpointType::FighterShieldSpecial10,
            HardpointType::EliteShieldSpecial1,
            HardpointType::EliteShieldSpecial2,
            HardpointType::EliteShieldSpecial3,
            HardpointType::EliteShieldSpecial4,
            HardpointType::EliteShieldSpecial5,
            HardpointType::EliteShieldSpecial6,
            HardpointType::EliteShieldSpecial7,
            HardpointType::EliteShieldSpecial8,
            HardpointType::EliteShieldSpecial9,
            HardpointType::EliteShieldSpecial10,
            HardpointType::FreighterShieldSpecial1,
            HardpointType::FreighterShieldSpecial2,
            HardpointType::FreighterShieldSpecial3,
            HardpointType::FreighterShieldSpecial4,
            HardpointType::FreighterShieldSpecial5,
            HardpointType::FreighterShieldSpecial6,
            HardpointType::FreighterShieldSpecial7,
            HardpointType::FreighterShieldSpecial8,
            HardpointType::FreighterShieldSpecial9,
            HardpointType::FreighterShieldSpecial10,
        ]
    }
    fn section(
        header: &str,
        r#type: ArchetypeClassType,
        create: ArchetypeEquipmentConstructor,
    ) -> Rc<ArchetypeEquipmentSection> {
        Rc::new_cyclic(|this| ArchetypeEquipmentSection {
            this: this.clone(),
            header: Some(header.to_string()),
            r#type,
            create: Rc::new(create),
        })
    }
    fn initial_equipment_sections() -> Vec<Rc<ArchetypeEquipmentSection>> {
        vec![
            Self::section(
                "LootCrate",
                ArchetypeClassType::LootCrate,
                |client_object| ArchetypeLootCrate::new(client_object),
            ),
            Self::section(
                "Commodity",
                ArchetypeClassType::Commodity,
                |client_object| ArchetypeCommodity::new(client_object),
            ),
            Self::section("Power", ArchetypeClassType::Power, |client_object| {
                ArchetypePower::new(client_object)
            }),
            Self::section("Engine", ArchetypeClassType::Engine, |client_object| {
                ArchetypeEngine::new(client_object)
            }),
            Self::section("Armor", ArchetypeClassType::Armor, |client_object| {
                ArchetypeArmor::new(client_object)
            }),
            Self::section("Shield", ArchetypeClassType::Shield, |client_object| {
                ArchetypeShield::new(client_object)
            }),
            Self::section(
                "ShieldGenerator",
                ArchetypeClassType::ShieldGenerator,
                |client_object| ArchetypeShieldGenerator::new(client_object),
            ),
            Self::section("Thruster", ArchetypeClassType::Thruster, |client_object| {
                ArchetypeThruster::new(client_object)
            }),
            Self::section("Gun", ArchetypeClassType::Gun, |client_object| {
                ArchetypeGun::new(client_object)
            }),
            Self::section(
                "MineDropper",
                ArchetypeClassType::MineDropper,
                |client_object| ArchetypeMineDropper::new(client_object),
            ),
            Self::section(
                "CounterMeasureDropper",
                ArchetypeClassType::CounterMeasureDropper,
                |client_object| ArchetypeCounterMeasureDropper::new(client_object),
            ),
            Self::section("Scanner", ArchetypeClassType::Scanner, |client_object| {
                ArchetypeScanner::new(client_object)
            }),
            Self::section("Light", ArchetypeClassType::Light, |client_object| {
                ArchetypeLight::new(client_object)
            }),
            Self::section("Tractor", ArchetypeClassType::Tractor, |client_object| {
                ArchetypeTractor::new(client_object)
            }),
            Self::section("CargoPod", ArchetypeClassType::CargoPod, |client_object| {
                ArchetypeCargoPod::new(client_object)
            }),
            Self::section(
                "AttachedFX",
                ArchetypeClassType::AttachedFxEquip,
                |client_object| ArchetypeAttachedFxEquip::new(client_object),
            ),
            Self::section(
                "InternalFX",
                ArchetypeClassType::InternalFxEquip,
                |client_object| ArchetypeInternalFxEquip::new(client_object),
            ),
            Self::section(
                "TradeLane",
                ArchetypeClassType::TradeLaneEquip,
                |client_object| ArchetypeTradeLaneEquip::new(client_object),
            ),
            Self::section(
                "RepairDroid",
                ArchetypeClassType::RepairDroid,
                |client_object| ArchetypeRepairDroid::new(client_object),
            ),
            Self::section(
                "RepairKit",
                ArchetypeClassType::RepairKit,
                |client_object| ArchetypeRepairKit::new(client_object),
            ),
            Self::section(
                "ShieldBattery",
                ArchetypeClassType::ShieldBattery,
                |client_object| ArchetypeShieldBattery::new(client_object),
            ),
            Self::section(
                "CloakingDevice",
                ArchetypeClassType::CloakingDevice,
                |client_object| ArchetypeCloakingDevice::new(client_object),
            ),
            Self::section("Munition", ArchetypeClassType::Munition, |client_object| {
                ArchetypeMunition::new(client_object)
            }),
            Self::section("Mine", ArchetypeClassType::Mine, |client_object| {
                ArchetypeMine::new(client_object)
            }),
            Self::section(
                "CounterMeasure",
                ArchetypeClassType::CounterMeasure,
                |client_object| ArchetypeCounterMeasure::new(client_object),
            ),
        ]
    }
    pub fn large_id_to_small_id(id: ArchetypeId) -> u16 {
        ARCHETYPE_LARGE_TO_SMALL.with(|map| map.borrow().get(&id).copied().unwrap_or_default())
    }
    pub fn small_id_to_large_id(id: u16) -> ArchetypeId {
        ARCHETYPE_SMALL_TO_LARGE.with(|list| {
            let list = list.borrow();
            if id != 0 && id as usize <= list.len() {
                return list[id as usize - 1];
            }
            ArchetypeId::none()
        })
    }
    pub fn get_max_hit_points(id: ArchetypeId) -> i32 {
        if let Some(archetype) = Self::ships().get_id_report(id, false) {
            return FloatConversion::float_to_int(archetype.archetype_root_base().hit_points.get());
        }
        if let Some(archetype) = Self::solars().get_id_report(id, false) {
            return FloatConversion::float_to_int(archetype.archetype_root_base().hit_points.get());
        }
        if let Some(archetype) = Self::equipment().get_id_report(id, false) {
            return FloatConversion::float_to_int(archetype.archetype_root_base().hit_points.get());
        }
        1
    }
    pub fn load_root_script(
        file: Option<&str>,
        root: &UtfEntry,
        script: &mut Option<Rc<RefCell<ScriptSet>>>,
    ) -> (bool, Option<ArchetypeLease>) {
        if script.is_none() {
            *script = EngineHost::engine()
                .animation()
                .load_script_set(Some(root))
                .map(|set| Rc::new(RefCell::new(set)));
        }
        Self::load_root(file, root)
    }
    pub fn load_root(file: Option<&str>, root: &UtfEntry) -> (bool, Option<ArchetypeLease>) {
        let name = PartName::from_optional_name(file);
        let engine = EngineHost::engine();
        let archetype = match engine.find_archetype(&name) {
            Some(archetype) => Some(archetype),
            None => engine.create_archetype(&name, Some(root)),
        };
        (true, archetype)
    }
    pub fn load_script(
        file: Option<&str>,
        script: &mut Option<Rc<RefCell<ScriptSet>>>,
    ) -> (bool, Option<ArchetypeLease>) {
        match Self::open_archive(file) {
            Some(archive) => Self::load_root_script(file, &archive.root(), script),
            None => (false, None),
        }
    }
    pub fn load(file: Option<&str>) -> (bool, Option<ArchetypeLease>) {
        let archetype = EngineHost::engine().find_archetype(&PartName::from_optional_name(file));
        if archetype.is_some() {
            return (true, archetype);
        }

        match Self::open_archive(file) {
            Some(archive) => Self::load_root(file, &archive.root()),
            None => (false, None),
        }
    }
    fn open_archive(file: Option<&str>) -> Option<UtfArchive> {
        let archive = DataFolder::open_archive(file.unwrap_or(""));
        if archive.is_none() {
            Log::warning(&format!(
                "failed to open archetype ({}) file system",
                file.unwrap_or("")
            ));
        }
        archive
    }
    pub fn find_name<T: Clone + 'static>(
        table: &[Rc<ArchetypeNameValue<T>>],
        name: Option<&str>,
        value: &mut T,
    ) -> bool {
        for entry in table {
            if let (Some(entry_name), Some(name)) = (entry.name.as_deref(), name)
                && eq_ignore_case(name, entry_name)
            {
                *value = entry.value.clone();
                return true;
            }
        }
        false
    }
    pub fn decode_hardpoint_type(name: Option<&str>) -> HardpointType {
        let mut r#type = HardpointType::default();
        if Self::with_hardpoint_types(|table| Self::find_name(&table.borrow(), name, &mut r#type)) {
            r#type
        } else {
            HardpointType::None
        }
    }
    pub fn add_archetype<T: ArchetypeRoot + ?Sized + 'static>(
        database: &Rc<ArchetypeArchetypeDatabase<T>>,
        archetype: &Rc<T>,
        kind: Option<&str>,
    ) -> bool {
        if !database.add(
            archetype,
            archetype.archetype_root_base().nickname.get(),
            kind,
        ) {
            return false;
        }
        let client_object = archetype
            .archetype_root_base()
            .client_object
            .borrow()
            .clone();
        if let Some(client_object) = client_object {
            client_object.set_archetype(Some(&archetype.archetype_root_rc()));
        }
        true
    }
    pub fn free_archetypes<T: ArchetypeRoot + ?Sized + 'static>(
        database: &Rc<ArchetypeArchetypeDatabase<T>>,
        warn: &mut dyn FnMut(&Rc<T>, i32),
    ) {
        let archetypes: Vec<Rc<T>> = database.map.borrow().values().cloned().collect();
        for archetype in &archetypes {
            let mut count = 0;
            while archetype.is_loaded() {
                archetype.release();
                count += 1;
            }
            if count != 0 {
                warn(archetype, count);
            }
            archetype.delete();
        }
        database.map.borrow_mut().clear();
    }
    pub fn load_simple(
        ini: &mut IniReader,
        redefine: bool,
        factory: Option<&Rc<dyn ArchetypeIClientObjectFactory>>,
    ) {
        let mut client_object: Option<Rc<dyn ArchetypeIClientObject>> = None;
        if let Some(factory) = factory {
            factory.create(ArchetypeClassType::Root, &mut client_object);
        }

        let simple: Rc<dyn ArchetypeRoot> = ArchetypeRootBase::new_rc(client_object);
        while ini.read_value() {
            simple.read(ini);
        }

        let simples = Self::simples();
        if Self::add_archetype(&simples, &simple, Some("Simple")) {
            return;
        }
        let nickname = simple.archetype_root_base().nickname.get();
        if nickname.id == 0 {
        } else if redefine {
            simples.require(nickname).redefine(&simple);
        } else {
            Log::warning(&format!(
                "[Simple] nickname = {} value is not unique. Aborted second version.",
                nickname.get_string()
            ));
        }
        simple.delete();
    }
    pub fn add_damage_hardpoint(
        list: &Rc<ArchetypeDamageObjectInfoList>,
        hardpoint: Option<String>,
    ) {
        let last = list.base.borrow().last().cloned();
        match last.filter(|last| last.hardpoint.borrow().value().is_empty()) {
            Some(last) => {
                *last.hardpoint.borrow_mut() = CacheString::new_text(hardpoint.as_deref())
            }
            None => {
                let entry = ArchetypeDamageObjectInfo::new();
                *entry.hardpoint.borrow_mut() = CacheString::new_text(hardpoint.as_deref());
                list.base.borrow_mut().push(entry);
            }
        }
    }
    pub fn add_damage_archetype(
        list: &Rc<ArchetypeDamageObjectInfoList>,
        archetype: Option<String>,
    ) {
        let last = list.base.borrow().last().cloned();
        match last.filter(|last| last.archetype_nickname.get().is_empty()) {
            Some(last) => last
                .archetype_nickname
                .set(IdString::new_name(archetype.as_deref())),
            None => {
                let entry = ArchetypeDamageObjectInfo::new();
                entry
                    .archetype_nickname
                    .set(IdString::new_name(archetype.as_deref()));
                list.base.borrow_mut().push(entry);
            }
        }
    }
    pub fn read_damage_objects(
        ini: &mut IniReader,
        parent_objects: &Rc<ArchetypeDamageObjectInfoList>,
        group_objects: &Rc<ArchetypeDamageObjectInfoList>,
    ) -> bool {
        if ini.is_value("dmg_hp") {
            Self::add_damage_hardpoint(parent_objects, Some(ini.value()));
        } else if ini.is_value("dmg_obj") {
            Self::add_damage_archetype(parent_objects, Some(ini.value()));
        } else if ini.is_value("group_dmg_hp") {
            Self::add_damage_hardpoint(group_objects, Some(ini.value()));
        } else if ini.is_value("group_dmg_obj") {
            Self::add_damage_archetype(group_objects, Some(ini.value()));
        } else {
            return false;
        }
        true
    }
    pub fn read_collision_group(
        ini: &mut IniReader,
        archetype: &Rc<dyn ArchetypeEquippedObject>,
        id: u16,
    ) {
        let group = ArchetypeCollisionGroup::new();
        group.id.set(id);

        while ini.read_value() {
            if ini.is_value("obj") {
                *group.part.borrow_mut() = cache_string(&ini.value());
            } else if ini.is_value("type") {
                let mut r#type = CollisionGroupType::None;
                let found = Self::with_collision_group_types(|table| {
                    Self::find_name(&table.borrow(), Some(&ini.value()), &mut r#type)
                });
                group.r#type.set(if found {
                    r#type
                } else {
                    CollisionGroupType::Component
                });
            } else if ini.is_value("hit_pts") {
                group.hit_points.set(ini.get_int(0));
            } else if ini.is_value("separable") {
                group.separable.set(true);
            } else if ini.is_value("destroy_parent") {
                group.destroy_parent.set(if ini.is_empty(0) {
                    true
                } else {
                    ini.get_bool(0)
                });
            } else if ini.is_value("root_health_proxy") {
                group.root_health_proxy.set(ini.get_bool(0));
            } else if ini.is_value("parent_impulse") {
                group.parent_impulse.set(ini.get_float(0));
            } else if ini.is_value("child_impulse") {
                group.child_impulse.set(ini.get_float(0));
            } else if ini.is_value("mass") {
                group.mass.set(ini.get_float(0));
            } else if ini.is_value("rotation_inertia") {
                group.rotation_inertia.set(ini.get_vector());
                group.has_rotation_inertia.set(true);
            } else if ini.is_value("separation_explosion") {
                group.separation_explosion.set(id_string(&ini.value()));
            } else if ini.is_value("debris_type") {
                group.debris_type.set(id_string(&ini.value()));
            } else if Self::read_damage_objects(
                ini,
                &group.parent_damage_objects,
                &group.group_damage_objects,
            ) {
            } else if ini.is_value("explosion_resistance") {
                group.explosion_resistance.set(ini.get_float(0));
            } else if ini.is_value("fuse") {
                let fuse = ArchetypeFuseIgnition::new();
                fuse.fuse.set(id_string(&ini.get_string(0)));
                fuse.start_time.set(ini.get_float(1));
                fuse.hit_points.set(ini.get_float(2));
                group.fuses.base.borrow_mut().push(fuse);
            } else if ini.is_value("linked_equip") {
                let mut r#type = EquipType::None;
                let found = Self::with_equipment_types(|table| {
                    Self::find_name(&table.borrow(), Some(&ini.get_string(0)), &mut r#type)
                });
                group
                    .linked_equipment_type
                    .set(if found { r#type } else { EquipType::None });
                group.linked_equipment_damage.set(ini.get_float(1));
            }
        }

        if !group.parent_damage_objects.is_valid() {
            Log::warning(&format!(
                "Unmatched dmg_obj or dmg_hp values for Group[{}].  No damage objects will be attached.",
                group.part.borrow().get_string()
            ));
            group.parent_damage_objects.base.borrow_mut().clear();
        }
        if !group.group_damage_objects.is_valid() {
            Log::warning(&format!(
                "Unmatched group_dmg_obj or group_dmg_hp values for Group[{}].  No damage objects will be attached.",
                group.part.borrow().get_string()
            ));
            group.group_damage_objects.base.borrow_mut().clear();
        }

        let base = archetype.archetype_equipped_object_base();
        let link = base.collision_groups.borrow().clone();
        match link {
            None => *base.collision_groups.borrow_mut() = Some(group),
            Some(mut link) => {
                loop {
                    let next = link.next.borrow().clone();
                    match next {
                        Some(next) => link = next,
                        None => break,
                    }
                }
                *link.next.borrow_mut() = Some(group);
            }
        }
    }
    pub fn inherit_equipment(
        equipment: &Rc<dyn ArchetypeEquipment>,
        base: &Rc<dyn ArchetypeEquipment>,
    ) {
        let r#type = equipment.get_class_type();
        if r#type != base.get_class_type() {
            return;
        }

        let client_object = equipment
            .archetype_root_base()
            .client_object
            .borrow()
            .clone();
        if let Some(client_object) = &client_object {
            client_object.add_reference();
            let base_client = base.archetype_root_base().client_object.borrow().clone();
            client_object.copy(base_client.as_ref());
        }

        let nickname = equipment.archetype_root_base().nickname.get();

        let target = || equipment.clone() as Rc<dyn Any>;
        let source = || base.clone() as Rc<dyn Any>;
        match r#type {
            ArchetypeClassType::LootCrate => archetype_cast::<ArchetypeLootCrate>(target())
                .copy_from_equipment(
                    &(archetype_cast::<ArchetypeLootCrate>(source()) as Rc<dyn ArchetypeEquipment>),
                ),
            ArchetypeClassType::Commodity => archetype_cast::<ArchetypeCommodity>(target())
                .copy_from_commodity(&archetype_cast::<ArchetypeCommodity>(source())),
            ArchetypeClassType::Power => archetype_cast::<ArchetypePower>(target())
                .copy_from_power(&archetype_cast::<ArchetypePower>(source())),
            ArchetypeClassType::Engine => archetype_cast::<ArchetypeEngine>(target())
                .copy_from_engine(&archetype_cast::<ArchetypeEngine>(source())),
            ArchetypeClassType::Armor => archetype_cast::<ArchetypeArmor>(target())
                .copy_from_armor(&archetype_cast::<ArchetypeArmor>(source())),
            ArchetypeClassType::Shield => archetype_cast::<ArchetypeShield>(target())
                .copy_from_attached_equipment(
                    &(archetype_cast::<ArchetypeShield>(source())
                        as Rc<dyn ArchetypeAttachedEquipment>),
                ),
            ArchetypeClassType::CargoPod => archetype_cast::<ArchetypeCargoPod>(target())
                .copy_from_attached_equipment(
                    &(archetype_cast::<ArchetypeCargoPod>(source())
                        as Rc<dyn ArchetypeAttachedEquipment>),
                ),
            ArchetypeClassType::ShieldGenerator => archetype_cast::<ArchetypeShieldGenerator>(
                target(),
            )
            .copy_from_shield_generator(&archetype_cast::<ArchetypeShieldGenerator>(source())),
            ArchetypeClassType::Thruster => archetype_cast::<ArchetypeThruster>(target())
                .copy_from_thruster(&archetype_cast::<ArchetypeThruster>(source())),
            ArchetypeClassType::Gun => archetype_cast::<ArchetypeGun>(target())
                .copy_from_gun(&archetype_cast::<ArchetypeGun>(source())),
            ArchetypeClassType::MineDropper => archetype_cast::<ArchetypeMineDropper>(target())
                .copy_from_launcher(
                    &(archetype_cast::<ArchetypeMineDropper>(source())
                        as Rc<dyn ArchetypeLauncher>),
                ),
            ArchetypeClassType::CounterMeasureDropper => {
                archetype_cast::<ArchetypeCounterMeasureDropper>(target())
                    .copy_from_counter_measure_dropper(&archetype_cast::<
                        ArchetypeCounterMeasureDropper,
                    >(source()))
            }
            ArchetypeClassType::Scanner => archetype_cast::<ArchetypeScanner>(target())
                .copy_from_scanner(&archetype_cast::<ArchetypeScanner>(source())),
            ArchetypeClassType::Light => archetype_cast::<ArchetypeLight>(target())
                .copy_from_light(&archetype_cast::<ArchetypeLight>(source())),
            ArchetypeClassType::Tractor => archetype_cast::<ArchetypeTractor>(target())
                .copy_from_tractor(&archetype_cast::<ArchetypeTractor>(source())),
            ArchetypeClassType::AttachedFxEquip => {
                archetype_cast::<ArchetypeAttachedFxEquip>(target()).copy_from_equipment(
                    &(archetype_cast::<ArchetypeAttachedFxEquip>(source())
                        as Rc<dyn ArchetypeEquipment>),
                )
            }
            ArchetypeClassType::InternalFxEquip => archetype_cast::<ArchetypeInternalFxEquip>(
                target(),
            )
            .copy_from_internal_fx_equip(&archetype_cast::<ArchetypeInternalFxEquip>(source())),
            ArchetypeClassType::TradeLaneEquip => {
                archetype_cast::<ArchetypeTradeLaneEquip>(target()).copy_from_equipment(
                    &(archetype_cast::<ArchetypeTradeLaneEquip>(source())
                        as Rc<dyn ArchetypeEquipment>),
                )
            }
            ArchetypeClassType::RepairDroid => archetype_cast::<ArchetypeRepairDroid>(target())
                .copy_from_repair_droid(&archetype_cast::<ArchetypeRepairDroid>(source())),
            ArchetypeClassType::RepairKit => archetype_cast::<ArchetypeRepairKit>(target())
                .copy_from_repair_kit(&archetype_cast::<ArchetypeRepairKit>(source())),
            ArchetypeClassType::ShieldBattery => archetype_cast::<ArchetypeShieldBattery>(target())
                .copy_from_shield_battery(&archetype_cast::<ArchetypeShieldBattery>(source())),
            ArchetypeClassType::CloakingDevice => {
                archetype_cast::<ArchetypeCloakingDevice>(target())
                    .copy_from_cloaking_device(&archetype_cast::<ArchetypeCloakingDevice>(source()))
            }
            ArchetypeClassType::Munition => archetype_cast::<ArchetypeMunition>(target())
                .copy_from_munition(&archetype_cast::<ArchetypeMunition>(source())),
            ArchetypeClassType::Mine => archetype_cast::<ArchetypeMine>(target())
                .copy_from_mine(&archetype_cast::<ArchetypeMine>(source())),
            ArchetypeClassType::CounterMeasure => {
                archetype_cast::<ArchetypeCounterMeasure>(target())
                    .copy_from_counter_measure(&archetype_cast::<ArchetypeCounterMeasure>(source()))
            }
            _ => {}
        }

        let base_fields = equipment.archetype_root_base();
        base_fields.nickname.set(nickname);
        let current = base_fields.client_object.borrow().clone();
        if let Some(current) = current {
            current.release();
        }
        *base_fields.client_object.borrow_mut() = client_object;
    }
    pub fn decode_type(name: Option<&str>) -> ObjectType {
        let mut r#type = ObjectType::None;
        if Self::with_object_types(|table| Self::find_name(&table.borrow(), name, &mut r#type)) {
            return r#type;
        }
        Log::warning(&format!("unknown OBJECT_TYPE = '{}'", name.unwrap_or("")));
        ObjectType::None
    }
    pub fn load_simples(
        file_name: &str,
        redefine: bool,
        factory: Option<&Rc<dyn ArchetypeIClientObjectFactory>>,
    ) -> i32 {
        let count = Self::simples().count();

        let mut ini = IniReader::new();
        if ini.open(file_name) {
            while ini.read_header() {
                if ini.is_header("Simple") {
                    Self::load_simple(&mut ini, redefine, factory);
                } else if ini.is_header("Explosion") {
                    Self::load_explosion(&mut ini, redefine);
                }
            }
        }
        Self::simples().count().wrapping_sub(count) as i32
    }
    pub fn get_simple(id: ArchetypeId) -> Option<Rc<dyn ArchetypeRoot>> {
        Self::simples().get_id_report(id, true)
    }
    pub fn get_simple_id(nickname: IdString) -> ArchetypeId {
        ArchetypeId::new(nickname.id)
    }
    pub fn get_simple_by_name(nickname: IdString) -> Option<Rc<dyn ArchetypeRoot>> {
        Self::simples().get(nickname)
    }
    pub fn enumerate_simples(enumerator: &Rc<dyn ArchetypeIArchetypeEnumerator>) {
        Self::simples().enumerate(enumerator);
    }
    pub fn load_ships(
        file_name: &str,
        redefine: bool,
        factory: Option<&Rc<dyn ArchetypeIClientObjectFactory>>,
    ) -> i32 {
        let ships = Self::ships();
        let count = ships.map.borrow().len() as i32;

        let mut ini = IniReader::new();
        if ini.open(file_name) {
            let mut ship: Option<Rc<ArchetypeShip>> = None;
            let mut group_ids = SubObjectIdsCollisionGroupIdMaker::new();

            while ini.read_header() {
                if ini.is_header("Ship") {
                    let mut client_object: Option<Rc<dyn ArchetypeIClientObject>> = None;
                    if let Some(factory) = factory {
                        factory.create(ArchetypeClassType::Ship, &mut client_object);
                    }

                    let current = ArchetypeShip::new(client_object.as_ref());
                    ship = Some(current.clone());
                    group_ids.reset();

                    while ini.read_value() {
                        if ini.is_value("inherit") {
                            let id = id_string(&ini.value());
                            match Self::get_ship(ArchetypeId::new(id.id)) {
                                Some(base) => {
                                    let nickname = current.base.base.nickname.get();
                                    if let Some(client_object) = &client_object {
                                        client_object.add_reference();
                                        let base_client =
                                            base.base.base.client_object.borrow().clone();
                                        client_object.copy(base_client.as_ref());
                                    }
                                    let copy = ArchetypeShip::duplicate(&base);
                                    current.copy_from_ship(&copy);
                                    copy.delete();
                                    let old_client =
                                        current.base.base.client_object.borrow().clone();
                                    if let Some(old_client) = old_client {
                                        old_client.release();
                                    }
                                    *current.base.base.client_object.borrow_mut() =
                                        client_object.clone();
                                    current.base.base.nickname.set(nickname);
                                    let mut group = current.base.collision_groups.borrow().clone();
                                    while let Some(current_group) = group {
                                        group_ids.create_group_id();
                                        group = current_group.next.borrow().clone();
                                    }
                                }
                                None => Log::warning(&format!(
                                    "'inherit' failed. couldn't find {}",
                                    id.get_string()
                                )),
                            }
                        } else {
                            current.read(&mut ini);
                        }
                    }

                    if !Self::add_archetype(&ships, &current, Some("Ship")) {
                        let nickname = current.base.base.nickname.get();
                        if nickname.id == 0 {
                        } else if redefine {
                            ships
                                .require(nickname)
                                .redefine(&(current.clone() as Rc<dyn ArchetypeRoot>));
                        } else {
                            Log::warning(&format!(
                                "[Ship] nickname = {} value is not unique. Aborted second version.",
                                nickname.get_string()
                            ));
                        }
                        current.delete();
                        ship = None;
                    }
                } else if ini.is_header("CollisionGroup") {
                    if let Some(current) = &ship {
                        let id = group_ids.create_group_id();
                        if id != SubObjectIds::NONE {
                            Self::read_collision_group(
                                &mut ini,
                                &(current.clone() as Rc<dyn ArchetypeEquippedObject>),
                                id,
                            );
                        } else {
                            Log::warning(&format!(
                                "[Ship] nickname = {}: Exceeds maximum collision group",
                                current.base.base.nickname.get().get_string()
                            ));
                        }
                    }
                } else if ini.is_header("LOD") {
                    if let Some(current) = &ship {
                        let client_object = current.base.base.client_object.borrow().clone();
                        if let Some(client_object) = client_object {
                            client_object.read_lod(&mut ini);
                        }
                    }
                } else if ini.is_header("Simple") {
                    Self::load_simple(&mut ini, redefine, factory);
                } else if ini.is_header("Explosion") {
                    Self::load_explosion(&mut ini, redefine);
                }
            }
        }
        ships.map.borrow().len() as i32 - count
    }
    pub fn get_ship(id: ArchetypeId) -> Option<Rc<ArchetypeShip>> {
        Self::ships().get_id_report(id, true)
    }
    pub fn require_ship(id: ArchetypeId) -> Rc<ArchetypeShip> {
        Self::get_ship(id).expect("There is no such ship archetype.")
    }
    pub fn get_ship_by_name(nickname: IdString) -> Option<Rc<ArchetypeShip>> {
        Self::ships().get(nickname)
    }
    pub fn get_ship_id(nickname: IdString) -> ArchetypeId {
        ArchetypeId::new(nickname.id)
    }
    pub fn enumerate_ships(enumerator: &Rc<dyn ArchetypeIArchetypeEnumerator>) {
        Self::ships().enumerate(enumerator);
    }
    pub fn load_solar(
        file_name: &str,
        redefine: bool,
        factory: Option<&Rc<dyn ArchetypeIClientObjectFactory>>,
    ) -> i32 {
        let solars = Self::solars();
        let count = solars.map.borrow().len() as i32;

        let mut ini = IniReader::new();
        if ini.open(file_name) {
            let mut solar: Option<Rc<ArchetypeSolar>> = None;
            let mut group_ids = SubObjectIdsCollisionGroupIdMaker::new();

            while ini.read_header() {
                if ini.is_header("Solar") {
                    let mut client_object: Option<Rc<dyn ArchetypeIClientObject>> = None;
                    if let Some(factory) = factory {
                        factory.create(ArchetypeClassType::Solar, &mut client_object);
                    }

                    let current = ArchetypeSolar::new(client_object.as_ref());
                    solar = Some(current.clone());
                    group_ids.reset();

                    while ini.read_value() {
                        if ini.is_value("inherit") {
                            let id = id_string(&ini.value());
                            if let Some(base) = Self::get_solar_by_name(id) {
                                let nickname = current.base.base.nickname.get();
                                if let Some(client_object) = &client_object {
                                    client_object.add_reference();
                                    let base_client = base.base.base.client_object.borrow().clone();
                                    if let Some(base_client) = &base_client {
                                        client_object.copy(Some(base_client));
                                    }
                                }
                                let copy = ArchetypeSolar::duplicate(&base);
                                current.copy_from_solar(&copy);
                                copy.delete();
                                let old_client = current.base.base.client_object.borrow().clone();
                                if let Some(old_client) = old_client {
                                    old_client.release();
                                }
                                *current.base.base.client_object.borrow_mut() =
                                    client_object.clone();
                                current.base.base.nickname.set(nickname);
                                let mut group = current.base.collision_groups.borrow().clone();
                                while let Some(current_group) = group {
                                    group_ids.create_group_id();
                                    group = current_group.next.borrow().clone();
                                }
                            }
                        } else {
                            current.read(&mut ini);
                        }
                    }

                    if !Self::add_archetype(&solars, &current, Some("Solar")) {
                        let nickname = current.base.base.nickname.get();
                        if nickname.id != 0 {
                            solars
                                .require(nickname)
                                .redefine(&(current.clone() as Rc<dyn ArchetypeRoot>));
                        }
                        current.delete();
                        solar = None;
                    }
                } else if ini.is_header("CollisionGroup") {
                    match &solar {
                        Some(current) => {
                            let id = group_ids.create_group_id();
                            if id != SubObjectIds::NONE {
                                Self::read_collision_group(
                                    &mut ini,
                                    &(current.clone() as Rc<dyn ArchetypeEquippedObject>),
                                    id,
                                );
                            } else {
                                Log::warning(&format!(
                                    "[Solar] nickname = {}: Exceeds maximum collision group",
                                    current.base.base.nickname.get().get_string()
                                ));
                            }
                        }
                        None => Log::error(
                            "Attempt to load a solar group into a solar that wasn't loaded.",
                        ),
                    }
                } else if ini.is_header("Explosion") {
                    Self::load_explosion(&mut ini, redefine);
                } else if ini.is_header("LOD") && solar.is_some() {
                    let client_object = solar
                        .as_ref()
                        .and_then(|current| current.base.base.client_object.borrow().clone());
                    if let Some(client_object) = client_object {
                        client_object.read_lod(&mut ini);
                    }
                }
            }
        }
        solars.map.borrow().len() as i32 - count
    }
    pub fn get_solar(id: ArchetypeId) -> Option<Rc<ArchetypeSolar>> {
        Self::solars().get_id_report(id, true)
    }
    pub fn require_solar(id: ArchetypeId) -> Rc<ArchetypeSolar> {
        Self::get_solar(id).expect("There is no such solar archetype.")
    }
    pub fn get_solar_by_name(nickname: IdString) -> Option<Rc<ArchetypeSolar>> {
        Self::solars().get(nickname)
    }
    pub fn get_solar_id(nickname: IdString) -> ArchetypeId {
        ArchetypeId::new(nickname.id)
    }
    pub fn enumerate_solars(enumerator: &Rc<dyn ArchetypeIArchetypeEnumerator>) {
        Self::solars().enumerate(enumerator);
    }
    pub fn load_equipment(
        file_name: &str,
        redefine: bool,
        factory: Option<&Rc<dyn ArchetypeIClientObjectFactory>>,
    ) -> i32 {
        let equipment_database = Self::equipment();
        let motors = Self::motors();
        let count = equipment_database.map.borrow().len() as i32 + motors.map.borrow().len() as i32;

        let mut ini = IniReader::new();
        if ini.open(file_name) {
            let mut current: Option<Rc<dyn ArchetypeEquipment>> = None;
            let sections = Self::with_equipment_sections(|sections| sections.borrow().clone());

            while ini.read_header() {
                if ini.is_header("Motor") {
                    current = None;

                    let motor = ArchetypeMotorData::new();
                    while ini.read_value() {
                        motor.read(&mut ini);
                    }
                    let nickname = motor.nickname.get();
                    if !motors.add(&motor, nickname, Some("Motor")) && nickname.id != 0 {
                        motors.require(nickname).redefine(&motor);
                    }
                    continue;
                }
                if ini.is_header("Explosion") {
                    current = None;
                    Self::load_explosion(&mut ini, redefine);
                    continue;
                }

                let section = sections
                    .iter()
                    .find(|entry| ini.is_header(entry.header.as_deref().unwrap_or("")))
                    .cloned();

                let Some(section) = section else {
                    if ini.is_header("LOD") {
                        let client_object = current.as_ref().and_then(|current| {
                            current.archetype_root_base().client_object.borrow().clone()
                        });
                        if let Some(client_object) = client_object {
                            client_object.read_lod(&mut ini);
                        }
                    }
                    continue;
                };

                let mut client_object: Option<Rc<dyn ArchetypeIClientObject>> = None;
                if let Some(factory) = factory {
                    factory.create(section.r#type, &mut client_object);
                }

                let equipment = (section.create)(client_object.as_ref());
                while ini.read_value() {
                    equipment.read(&mut ini);
                }

                if Self::add_archetype(&equipment_database, &equipment, Some("Equipment")) {
                    current = Some(equipment);
                } else {
                    let nickname = equipment.archetype_root_base().nickname.get();
                    if redefine && nickname.id != 0 {
                        equipment_database
                            .require(nickname)
                            .redefine(&(equipment.clone() as Rc<dyn ArchetypeRoot>));
                    }
                    equipment.delete();
                    current = None;
                }
            }
        }

        ArchetypeMunition::load_beam_archetype();
        equipment_database.map.borrow().len() as i32 + motors.map.borrow().len() as i32 - count
    }
    pub fn get_equipment(id: ArchetypeId) -> Option<Rc<dyn ArchetypeEquipment>> {
        Self::equipment().get_id_report(id, true)
    }
    pub fn require_equipment(id: ArchetypeId) -> Rc<dyn ArchetypeEquipment> {
        Self::get_equipment(id).expect("There is no such equipment archetype.")
    }
    pub fn get_equipment_by_name(nickname: IdString) -> Option<Rc<dyn ArchetypeEquipment>> {
        Self::equipment().get(nickname)
    }
    pub fn get_equipment_id(nickname: IdString) -> ArchetypeId {
        ArchetypeId::new(nickname.id)
    }
    pub fn enumerate_equipment(enumerator: &Rc<dyn ArchetypeIArchetypeEnumerator>) {
        Self::equipment().enumerate(enumerator);
    }
    pub fn get_motor(id: ArchetypeId) -> Option<Rc<ArchetypeMotorData>> {
        Self::motors().get_id_report(id, true)
    }
    pub fn load_asteroids(
        file_name: &str,
        factory: Option<&Rc<dyn ArchetypeIClientObjectFactory>>,
    ) -> i32 {
        let asteroids = Self::asteroids();
        let dynamic_asteroids = Self::dynamic_asteroids();
        let asteroid_count = asteroids.map.borrow().len() as i32;
        let dynamic_count = dynamic_asteroids.map.borrow().len() as i32;

        let mut ini = IniReader::new();
        if ini.open(file_name) {
            while ini.read_header() {
                if ini.is_header("Asteroid") || ini.is_header("AsteroidMine") {
                    let mut client_object: Option<Rc<dyn ArchetypeIClientObject>> = None;
                    if let Some(factory) = factory {
                        factory.create(ArchetypeClassType::Asteroid, &mut client_object);
                    }

                    let asteroid = ArchetypeAsteroid::new(client_object.as_ref());
                    while ini.read_value() {
                        if ini.is_value("inherit") {
                            let id = id_string(&ini.value());
                            match Self::get_asteroid(ArchetypeId::new(id.id)) {
                                Some(base) => {
                                    let nickname = asteroid.base.nickname.get();
                                    if let Some(client_object) = &client_object {
                                        client_object.add_reference();
                                        let base_client = base.base.client_object.borrow().clone();
                                        client_object.copy(base_client.as_ref());
                                    }
                                    let copy = ArchetypeAsteroid::duplicate(&base);
                                    asteroid.copy_from_asteroid(&copy);
                                    copy.delete();
                                    let old_client = asteroid.base.client_object.borrow().clone();
                                    if let Some(old_client) = old_client {
                                        old_client.release();
                                    }
                                    *asteroid.base.client_object.borrow_mut() =
                                        client_object.clone();
                                    asteroid.base.nickname.set(nickname);
                                }
                                None => Log::warning(&format!(
                                    "'inherit' failed. couldn't find {}",
                                    id.get_string()
                                )),
                            }
                        } else {
                            asteroid.read(&mut ini);
                        }
                    }
                    if !Self::add_archetype(&asteroids, &asteroid, Some("Asteroid")) {
                        asteroid.delete();
                    }
                } else if ini.is_header("DynamicAsteroid") {
                    let mut client_object: Option<Rc<dyn ArchetypeIClientObject>> = None;
                    if let Some(factory) = factory {
                        factory.create(ArchetypeClassType::DynamicAsteroid, &mut client_object);
                    }

                    let dynamic_asteroid = ArchetypeDynamicAsteroid::new(client_object.as_ref());
                    while ini.read_value() {
                        dynamic_asteroid.read(&mut ini);
                    }
                    if !Self::add_archetype(
                        &dynamic_asteroids,
                        &dynamic_asteroid,
                        Some("DynamicAsteroid"),
                    ) {
                        dynamic_asteroid.delete();
                    }
                }
            }
        }
        asteroids.map.borrow().len() as i32 - asteroid_count
            + dynamic_asteroids.map.borrow().len() as i32
            - dynamic_count
    }
    pub fn get_asteroid(id: ArchetypeId) -> Option<Rc<ArchetypeAsteroid>> {
        Self::asteroids().get_id_report(id, true)
    }
    pub fn get_asteroid_by_name(nickname: IdString) -> Option<Rc<ArchetypeAsteroid>> {
        Self::asteroids().get(nickname)
    }
    pub fn get_asteroid_id(nickname: IdString) -> ArchetypeId {
        ArchetypeId::new(nickname.id)
    }
    pub fn get_dynamic_asteroid(id: ArchetypeId) -> Option<Rc<ArchetypeDynamicAsteroid>> {
        Self::dynamic_asteroids().get_id_report(id, true)
    }
    pub fn get_dynamic_asteroid_id(nickname: IdString) -> ArchetypeId {
        ArchetypeId::new(nickname.id)
    }
    pub fn enumerate_asteroids(enumerator: &Rc<dyn ArchetypeIArchetypeEnumerator>) {
        Self::asteroids().enumerate(enumerator);
    }
    pub fn enumerate_dynamic_asteroids(enumerator: &Rc<dyn ArchetypeIArchetypeEnumerator>) {
        Self::dynamic_asteroids().enumerate(enumerator);
    }
    pub fn free() {
        Self::free_archetypes(&Self::solars(), &mut |solar, count| {
            Log::warning(&format!(
                "Solar archetype {} has {count} dangling references.",
                solar.base.base.nickname.get().get_string()
            ));
        });
        Self::free_archetypes(&Self::ships(), &mut |ship, count| {
            Log::warning(&format!(
                "Ship archetype {} has {count} dangling references.",
                ship.base.base.nickname.get().get_string()
            ));
        });
        Self::free_archetypes(&Self::equipment(), &mut |equipment, count| {
            Log::warning(&format!(
                "Equipment archetype {} has {count} dangling references.",
                equipment.archetype_root_base().nickname.get().get_string()
            ));
        });

        Self::motors().map.borrow_mut().clear();

        ArchetypeMunition::free_beam_archetype();

        Self::free_archetypes(&Self::simples(), &mut |simple, count| {
            Log::warning(&format!(
                "Simple archetype {} has {count} dangling references.",
                simple.archetype_root_base().nickname.get().get_string()
            ));
        });
        Self::free_archetypes(&Self::asteroids(), &mut |asteroid, count| {
            Log::warning(&format!(
                "Asteroid archetype {} has {count} dangling references.",
                asteroid.base.nickname.get().get_string()
            ));
        });
        Self::free_archetypes(
            &Self::dynamic_asteroids(),
            &mut |dynamic_asteroid, count| {
                Log::warning(&format!(
                    "Dynamic asteroid archetype {} has {count} dangling references.",
                    dynamic_asteroid.base.nickname.get().get_string()
                ));
            },
        );
    }
    pub fn census_explosions() -> BTreeMap<u32, Rc<ArchetypeExplosion>> {
        ARCHETYPE_EXPLOSIONS.with(|explosions| explosions.borrow().clone())
    }
    pub fn get_explosion(id: IdString) -> Option<Rc<ArchetypeExplosion>> {
        ARCHETYPE_EXPLOSIONS.with(|explosions| explosions.borrow().get(&id.id).cloned())
    }
    pub fn load_explosion(ini: &mut IniReader, reset: bool) {
        let mut explosion: Option<Rc<ArchetypeExplosion>> = None;

        while ini.read_value() {
            if ini.is_value("nickname") {
                if explosion.is_none() {
                    let id = id_string(&ini.value());
                    let existing = ARCHETYPE_EXPLOSIONS
                        .with(|explosions| explosions.borrow().get(&id.id).cloned());
                    match existing {
                        None => {
                            let created = ArchetypeExplosion::new(id);
                            ARCHETYPE_EXPLOSIONS.with(|explosions| {
                                explosions.borrow_mut().insert(id.id, created.clone())
                            });
                            explosion = Some(created);
                        }
                        Some(existing) => {
                            if reset {
                                existing.reset();
                                existing.id.set(id);
                            }
                            explosion = Some(existing);
                        }
                    }
                }
            } else if let Some(explosion) = &explosion {
                explosion.read(ini);
            }
        }
    }
    pub fn free_explosions() {
        ARCHETYPE_EXPLOSIONS.with(|explosions| explosions.borrow_mut().clear());
    }
}

#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum ArchetypeClassType {
    #[default]
    Root = 0,
    EquippedObject = 1,
    Solar = 2,
    Ship = 3,
    Asteroid = 4,
    DynamicAsteroid = 5,
    Equipment = 6,
    AttachedEquipment = 7,
    LootCrate = 8,
    CargoPod = 9,
    Commodity = 10,
    Power = 11,
    Engine = 12,
    Shield = 13,
    ShieldGenerator = 14,
    Thruster = 15,
    Launcher = 16,
    Gun = 17,
    MineDropper = 18,
    CounterMeasureDropper = 19,
    Scanner = 20,
    Light = 21,
    Tractor = 22,
    AttachedFxEquip = 23,
    InternalFxEquip = 24,
    RepairDroid = 25,
    RepairKit = 26,
    ShieldBattery = 27,
    CloakingDevice = 28,
    TradeLaneEquip = 29,
    Projectile = 30,
    Munition = 31,
    Mine = 32,
    CounterMeasure = 33,
    Armor = 34,
}

pub trait ArchetypeIClientObject: Any {
    fn add_reference(&self);
    fn release(&self);
    fn read(&self, ini: &mut IniReader) -> bool;
    fn read_lod(&self, ini: &mut IniReader);
    fn redefine(&self, other: Option<&Rc<dyn ArchetypeIClientObject>>);
    fn set_archetype(&self, archetype: Option<&Rc<dyn ArchetypeRoot>>);
    fn free_resources(&self);
    fn copy(&self, other: Option<&Rc<dyn ArchetypeIClientObject>>);
    fn load(&self);
}

pub trait ArchetypeIClientObjectFactory: Any {
    fn create(
        &self,
        r#type: ArchetypeClassType,
        client_object: &mut Option<Rc<dyn ArchetypeIClientObject>>,
    );
}

pub trait ArchetypeIArchetypeEnumerator: Any {
    fn enumerate(&self, archetype: &Rc<dyn ArchetypeRoot>) -> bool;
}

#[derive(Default)]
pub struct ArchetypeRootBase {
    pub this: Weak<Self>,
    pub client_object: RefCell<Option<Rc<dyn ArchetypeIClientObject>>>,
    pub nickname: Cell<IdString>,
    pub archetype_file: RefCell<CacheString>,
    pub r#type: Cell<ObjectType>,
    pub ids_name: Cell<StringId>,
    pub ids_info: Cell<StringId>,
    pub hit_points: Cell<f32>,
    pub mass: Cell<f32>,
    pub explosion_archetype: Cell<IdString>,
    pub explosion_resistance: Cell<f32>,
    pub rotation_inertia: Cell<Vector>,
    pub has_rotation_inertia: Cell<bool>,
    pub phantom_physics: Cell<bool>,
    pub reference_count: Cell<i32>,
    pub engine_lease: RefCell<Option<ArchetypeLease>>,
    pub script_set: RefCell<Option<Rc<RefCell<ScriptSet>>>>,
    pub physical_parts: RefCell<IndexMap<u32, Rc<PhysicsArchetypePart>>>,
}

impl ArchetypeRootBase {
    pub fn new(client_object: Option<Rc<dyn ArchetypeIClientObject>>) -> Self {
        Self {
            this: Weak::new(),
            client_object: RefCell::new(client_object),
            nickname: Cell::new(IdString::default()),
            archetype_file: RefCell::new(CacheString::default()),
            r#type: Cell::new(ObjectType::None),
            ids_name: Cell::new(StringId::default()),
            ids_info: Cell::new(StringId::default()),
            hit_points: Cell::new(100.0),
            mass: Cell::new(1.0),
            explosion_archetype: Cell::new(IdString::default()),
            explosion_resistance: Cell::new(1.0),
            rotation_inertia: Cell::new(Vector::default()),
            has_rotation_inertia: Cell::new(false),
            phantom_physics: Cell::new(false),
            reference_count: Cell::new(0),
            engine_lease: RefCell::new(None),
            script_set: RefCell::new(None),
            physical_parts: RefCell::new(IndexMap::new()),
        }
    }
    pub fn new_rc(client_object: Option<Rc<dyn ArchetypeIClientObject>>) -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new(client_object);
            value.this = this.clone();
            value
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub trait ArchetypeRoot: Any {
    fn archetype_root_base(&self) -> &ArchetypeRootBase;
    fn archetype_root_rc(&self) -> Rc<dyn ArchetypeRoot>;
    fn get_class_type(&self) -> ArchetypeClassType {
        archetype_root_get_class_type(self)
    }
    fn get_reference_count(&self) -> i32 {
        self.archetype_root_base().reference_count.get()
    }
    fn get_id(&self) -> ArchetypeId {
        ArchetypeId::new(self.archetype_root_base().nickname.get().id)
    }
    fn get_script_set(&self) -> Option<Rc<RefCell<ScriptSet>>> {
        self.archetype_root_base().script_set.borrow().clone()
    }
    fn required_client_object(&self) -> Rc<dyn ArchetypeIClientObject> {
        let base = self.archetype_root_base();
        let client_object = base.client_object.borrow().clone();
        client_object.unwrap_or_else(|| {
            panic!(
                "Archetype '{}' has no client object.",
                base.nickname.get().get_string()
            )
        })
    }
    fn engine_archetype(&self) -> Option<Rc<EngineArchetype>> {
        self.archetype_root_base()
            .engine_lease
            .borrow()
            .as_ref()
            .map(|lease| lease.archetype().clone())
    }
    fn copy_from(&self, other: &Rc<dyn ArchetypeRoot>) {
        let base = self.archetype_root_base();
        let other_base = other.archetype_root_base();
        let same = std::ptr::eq(base, other_base);

        let current = base.client_object.borrow().clone();
        if let Some(current) = current {
            current.release();
        }
        let client_object = other_base.client_object.borrow().clone();
        *base.client_object.borrow_mut() = client_object.clone();
        if let Some(client_object) = client_object {
            client_object.add_reference();
        }

        if !same {
            let parts: Vec<(u32, Rc<PhysicsArchetypePart>)> = other_base
                .physical_parts
                .borrow()
                .iter()
                .map(|(id, part)| (*id, PhysicsArchetypePart::duplicate(part)))
                .collect();
            let mut physical_parts = base.physical_parts.borrow_mut();
            physical_parts.clear();
            for (id, part) in parts {
                physical_parts.insert(id, part);
            }
        }
        base.nickname.set(other_base.nickname.get());
        copy_cell(&base.archetype_file, &other_base.archetype_file);
        base.r#type.set(other_base.r#type.get());
        base.ids_name.set(other_base.ids_name.get());
        base.ids_info.set(other_base.ids_info.get());
        base.hit_points.set(other_base.hit_points.get());
        base.mass.set(other_base.mass.get());
        base.phantom_physics.set(other_base.phantom_physics.get());
        base.explosion_archetype
            .set(other_base.explosion_archetype.get());
        base.explosion_resistance
            .set(other_base.explosion_resistance.get());
        base.rotation_inertia.set(other_base.rotation_inertia.get());
        base.has_rotation_inertia
            .set(other_base.has_rotation_inertia.get());
        base.reference_count.set(other_base.reference_count.get());
        if !same {
            let lease = other_base
                .engine_lease
                .borrow()
                .as_ref()
                .map(|lease| EngineHost::engine().lease(lease.archetype()));
            *base.engine_lease.borrow_mut() = lease;
        }
        copy_cell(&base.script_set, &other_base.script_set);
    }
    fn destruct(&self) {
        archetype_root_destruct(self)
    }
    fn delete(&self) {
        self.destruct();
    }
    fn create_instance(
        &self,
        handler: Option<&Rc<dyn IInstanceHandler>>,
    ) -> Option<Rc<EngineInstance>> {
        let base = self.archetype_root_base();
        let archetype = base
            .engine_lease
            .borrow()
            .as_ref()
            .map(|lease| lease.archetype().clone());
        let Some(archetype) = archetype else {
            let file = base.archetype_file.borrow().value();
            if file.is_empty() {
                Log::error(&format!(
                    "Cannot create an instance: archetype ({}) has no file assigned. NOT IGNORABLE!",
                    base.nickname.get().get_string()
                ));
            } else {
                Log::error(&format!(
                    "Cannot create an instance: archetype ({}) file isn't loaded/valid: {file}.  NOT IGNORABLE!",
                    base.nickname.get().get_string()
                ));
            }
            return None;
        };
        EngineHost::engine().create_instance(Some(&archetype), handler.cloned())
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        archetype_root_ead(self, ini)
    }
    fn redefine(&self, other: &Rc<dyn ArchetypeRoot>) {
        archetype_root_edefine(self, other)
    }
    fn is_loaded(&self) -> bool {
        self.archetype_root_base().engine_lease.borrow().is_some()
    }
    fn load(&self) -> bool {
        archetype_root_load(self)
    }
    fn free_resources(&self) {
        archetype_root_free_resources(self)
    }
    fn initialize_physical_representation(&self) {
        let base = self.archetype_root_base();
        if base.engine_lease.borrow().is_none() {
            return;
        }

        let file = base.archetype_file.borrow().value();
        if eq_ignore_case(path_extension(&file), ".sph") {
            return;
        }

        let surfaces = path_change_extension(&file, ".sur");
        PhysicsArchetype::load_surfaces(Some(&surfaces), &mut base.physical_parts.borrow_mut());
    }
    fn free_physical_representation(&self) {
        self.archetype_root_base()
            .physical_parts
            .borrow_mut()
            .clear();
    }
    fn add_reference(&self) {
        let base = self.archetype_root_base();
        base.reference_count.set(base.reference_count.get() + 1);
    }
    fn release(&self) {
        let base = self.archetype_root_base();
        let count = base.reference_count.get() - 1;
        base.reference_count.set(count);
        if count == 0 {
            self.free_resources();
        }
    }
    fn get_physical_part(&self, part: u32) -> Option<Rc<PhysicsArchetypePart>> {
        self.archetype_root_base()
            .physical_parts
            .borrow()
            .get(&part)
            .cloned()
    }
}

pub fn archetype_root_get_class_type<This: ArchetypeRoot + ?Sized>(
    _this: &This,
) -> ArchetypeClassType {
    ArchetypeClassType::Root
}

pub fn archetype_root_destruct<This: ArchetypeRoot + ?Sized>(this: &This) {
    let client_object = this.archetype_root_base().client_object.borrow().clone();
    if let Some(client_object) = client_object {
        client_object.release();
    }
}

pub fn archetype_root_ead<This: ArchetypeRoot + ?Sized>(this: &This, ini: &mut IniReader) -> bool {
    let base = this.archetype_root_base();
    if ini.is_value("nickname") {
        base.nickname.set(id_string(&ini.get_string(0)));
    } else if ini.is_value("DA_archetype") || ini.is_value("attachment_archetype") {
        let unique = UniqueCacheString::new_text(Some(&ini.get_string(0)));
        let mut file = CacheString::new();
        file.set_value(unique.value());
        *base.archetype_file.borrow_mut() = file;
    } else if ini.is_value("type") {
        base.r#type
            .set(Archetype::decode_type(Some(&ini.get_string(0))));
    } else if ini.is_value("ids_name") {
        base.ids_name.set(StringId::from(ini.get_int(0) as u32));
    } else if ini.is_value("ids_info") {
        base.ids_info.set(StringId::from(ini.get_int(0) as u32));
    } else if ini.is_value("explosion_arch") {
        base.explosion_archetype.set(id_string(&ini.get_string(0)));
    } else if ini.is_value("explosion_resistance") {
        base.explosion_resistance.set(ini.get_float(0));
    } else if ini.is_value("hit_pts") {
        base.hit_points.set(ini.get_float(0));
    } else if ini.is_value("mass") {
        base.mass.set(ini.get_float(0));
    } else if ini.is_value("rotation_inertia") {
        base.rotation_inertia.set(ini.get_vector());
        base.has_rotation_inertia.set(true);
    } else if ini.is_value("phantom_physics") {
        base.phantom_physics.set(ini.get_bool(0));
    } else if ini.is_value("mission_property") {
    } else {
        let client_object = base.client_object.borrow().clone();
        return match client_object {
            Some(client_object) => client_object.read(ini),
            None => false,
        };
    }
    true
}

pub fn archetype_root_edefine<This: ArchetypeRoot + ?Sized>(
    this: &This,
    other: &Rc<dyn ArchetypeRoot>,
) {
    let base = this.archetype_root_base();
    let other_base = other.archetype_root_base();
    let client_object = base.client_object.borrow().clone();
    if let Some(client_object) = client_object {
        let other_client = other_base.client_object.borrow().clone();
        client_object.redefine(other_client.as_ref());
    }

    base.ids_name.set(other_base.ids_name.get());
    base.ids_info.set(other_base.ids_info.get());
    base.hit_points.set(other_base.hit_points.get());
    base.explosion_archetype
        .set(other_base.explosion_archetype.get());
    base.explosion_resistance
        .set(other_base.explosion_resistance.get());
    base.mass.set(other_base.mass.get());
    base.rotation_inertia.set(other_base.rotation_inertia.get());
}

pub fn archetype_root_load<This: ArchetypeRoot + ?Sized>(this: &This) -> bool {
    let base = this.archetype_root_base();
    let mut loaded = false;
    let file = base.archetype_file.borrow().value();
    if base.engine_lease.borrow().is_none() && !file.is_empty() {
        let mut script = base.script_set.borrow().clone();
        let (found, lease) = Archetype::load_script(Some(&file), &mut script);
        *base.engine_lease.borrow_mut() = lease;
        *base.script_set.borrow_mut() = script;
        if found {
            this.initialize_physical_representation();
            loaded = true;
        } else {
            Log::warning(&format!("missing Archetype file {file}"));
        }
    }
    this.add_reference();
    loaded
}

pub fn archetype_root_free_resources<This: ArchetypeRoot + ?Sized>(this: &This) {
    let base = this.archetype_root_base();
    *base.script_set.borrow_mut() = None;
    if let Some(lease) = base.engine_lease.borrow_mut().as_mut() {
        lease.dispose();
    }
    this.free_physical_representation();
    *base.engine_lease.borrow_mut() = None;

    let client_object = base.client_object.borrow().clone();
    if let Some(client_object) = client_object {
        client_object.free_resources();
    }
}

impl ArchetypeRoot for ArchetypeRootBase {
    fn archetype_root_base(&self) -> &ArchetypeRootBase {
        self
    }
    fn archetype_root_rc(&self) -> Rc<dyn ArchetypeRoot> {
        self.rc()
    }
}

#[derive(Default)]
pub struct ArchetypeFuseIgnition {
    pub this: Weak<Self>,
    pub fuse: Cell<IdString>,
    pub start_time: Cell<f32>,
    pub hit_points: Cell<f32>,
}

impl ArchetypeFuseIgnition {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            fuse: Cell::new(Default::default()),
            start_time: Cell::new(Default::default()),
            hit_points: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<ArchetypeFuseIgnition> {
        let copy = ArchetypeFuseIgnition::new();
        copy.fuse.set(self.fuse.get());
        copy.start_time.set(self.start_time.get());
        copy.hit_points.set(self.hit_points.get());
        copy
    }
}

#[derive(Default)]
pub struct ArchetypeFuseIgnitionList {
    pub this: Weak<Self>,
    pub base: RefCell<Vec<Rc<ArchetypeFuseIgnition>>>,
}

impl ArchetypeFuseIgnitionList {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: Default::default(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from(&self, other: &Rc<ArchetypeFuseIgnitionList>) {
        if !std::ptr::eq(self, Rc::as_ptr(other)) {
            let copies: Vec<Rc<ArchetypeFuseIgnition>> = other
                .base
                .borrow()
                .iter()
                .map(|ignition| ArchetypeFuseIgnition::duplicate(ignition))
                .collect();
            let mut list = self.base.borrow_mut();
            list.clear();
            list.extend(copies);
        }
    }
}

#[derive(Default)]
pub struct ArchetypeDockHardpointInfo {
    pub this: Weak<Self>,
    pub radius: Cell<f32>,
    pub hardpoint: RefCell<CacheString>,
    pub animation: RefCell<CacheString>,
    pub r#type: Cell<TerminalType>,
}

impl ArchetypeDockHardpointInfo {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            radius: Cell::new(Default::default()),
            hardpoint: RefCell::new(Default::default()),
            animation: RefCell::new(Default::default()),
            r#type: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<ArchetypeDockHardpointInfo> {
        let copy = ArchetypeDockHardpointInfo::new();
        copy.copy_from_info(self);
        copy
    }
    pub fn copy_from(&self, other: &Rc<ArchetypeDockHardpointInfo>) {
        self.copy_from_info(other);
    }
    fn copy_from_info(&self, other: &ArchetypeDockHardpointInfo) {
        self.radius.set(other.radius.get());
        copy_cell(&self.hardpoint, &other.hardpoint);
        copy_cell(&self.animation, &other.animation);
        self.r#type.set(other.r#type.get());
    }
}

#[derive(Default)]
pub struct ArchetypeShieldLink {
    pub this: Weak<Self>,
    pub shield_archetype: Cell<IdString>,
    pub shield_id: Cell<u16>,
    pub hardpoint: RefCell<CacheString>,
    pub linked_hardpoints: RefCell<Vec<CacheString>>,
}

impl ArchetypeShieldLink {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            shield_archetype: Cell::new(IdString::default()),
            shield_id: Cell::new(SubObjectIds::NONE),
            hardpoint: RefCell::new(CacheString::default()),
            linked_hardpoints: RefCell::new(Vec::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<ArchetypeShieldLink> {
        let copy = ArchetypeShieldLink::new();
        copy.copy_from_link(self);
        copy
    }
    pub fn copy_from(&self, other: &Rc<ArchetypeShieldLink>) {
        self.copy_from_link(other);
    }
    fn copy_from_link(&self, other: &ArchetypeShieldLink) {
        self.shield_archetype.set(other.shield_archetype.get());
        self.shield_id.set(other.shield_id.get());
        copy_cell(&self.hardpoint, &other.hardpoint);
        let linked = if std::ptr::eq(self, other) {
            Vec::new()
        } else {
            other.linked_hardpoints.borrow().clone()
        };
        let mut hardpoints = self.linked_hardpoints.borrow_mut();
        hardpoints.clear();
        hardpoints.extend(linked);
    }
}

pub struct ArchetypeEquippedObjectBase {
    pub base: ArchetypeRootBase,
    pub collision_groups: RefCell<Option<Rc<ArchetypeCollisionGroup>>>,
    pub shield_id_maker: Cell<SubObjectIdsShieldIdMaker>,
    pub shield_links: RefCell<Vec<Rc<ArchetypeShieldLink>>>,
    pub fuse_ignitions: Rc<ArchetypeFuseIgnitionList>,
    pub nomad: Cell<bool>,
    pub docking_camera: Cell<bool>,
    pub dock_info: RefCell<Vec<Rc<ArchetypeDockHardpointInfo>>>,
}

impl ArchetypeEquippedObjectBase {
    fn initial_fields() -> Rc<IniFields<Rc<dyn ArchetypeEquippedObject>>> {
        IniFields::new()
            .with(
                "docking_camera",
                |archetype: &Rc<dyn ArchetypeEquippedObject>, ini| {
                    archetype
                        .archetype_equipped_object_base()
                        .docking_camera
                        .set(ini.get_bool(0))
                },
            )
            .with(
                "docking_sphere",
                |archetype: &Rc<dyn ArchetypeEquippedObject>, ini| {
                    let dock = ArchetypeDockHardpointInfo::new();
                    let mut r#type = TerminalType::default();
                    let found = Archetype::with_dock_types(|table| {
                        Archetype::find_name(&table.borrow(), Some(&ini.get_string(0)), &mut r#type)
                    });
                    dock.r#type
                        .set(if found { r#type } else { TerminalType::None });
                    *dock.hardpoint.borrow_mut() = cache_string(&ini.get_string(1).to_lowercase());
                    dock.radius.set(ini.get_float(2));
                    if !ini.is_empty(3) {
                        *dock.animation.borrow_mut() = cache_string(&ini.get_string(3));
                    }
                    archetype
                        .archetype_equipped_object_base()
                        .dock_info
                        .borrow_mut()
                        .push(dock);
                },
            )
            .with(
                "fuse",
                |archetype: &Rc<dyn ArchetypeEquippedObject>, ini| {
                    let fuse = ArchetypeFuseIgnition::new();
                    fuse.fuse.set(id_string(&ini.get_string(0)));
                    fuse.start_time.set(ini.get_float(1));
                    fuse.hit_points.set(ini.get_float(2));
                    archetype
                        .archetype_equipped_object_base()
                        .fuse_ignitions
                        .base
                        .borrow_mut()
                        .push(fuse);
                },
            )
            .with(
                "shield_link",
                |archetype: &Rc<dyn ArchetypeEquippedObject>, ini| {
                    let base = archetype.archetype_equipped_object_base();
                    let link = ArchetypeShieldLink::new();
                    base.shield_links.borrow_mut().push(link.clone());
                    link.shield_archetype.set(id_string(&ini.get_string(0)));
                    let mut maker = base.shield_id_maker.get();
                    link.shield_id.set(maker.create_shield_id());
                    base.shield_id_maker.set(maker);
                    *link.hardpoint.borrow_mut() = cache_string(&ini.get_string(1));
                    let mut value_index: u32 = 2;
                    while !ini.is_empty(value_index) {
                        link.linked_hardpoints
                            .borrow_mut()
                            .push(cache_string(&ini.get_string(value_index)));
                        value_index += 1;
                    }
                },
            )
            .with(
                "nomad",
                |archetype: &Rc<dyn ArchetypeEquippedObject>, ini| {
                    archetype
                        .archetype_equipped_object_base()
                        .nomad
                        .set(ini.get_bool(0))
                },
            )
    }
    fn fields() -> Rc<IniFields<Rc<dyn ArchetypeEquippedObject>>> {
        ARCHETYPE_EQUIPPED_OBJECT_FIELDS.with(Clone::clone)
    }
    pub fn new(client_object: Option<&Rc<dyn ArchetypeIClientObject>>) -> Self {
        Self {
            base: ArchetypeRootBase::new(client_object.cloned()),
            collision_groups: RefCell::new(None),
            shield_id_maker: Cell::new(SubObjectIdsShieldIdMaker::new()),
            shield_links: RefCell::new(Vec::new()),
            fuse_ignitions: ArchetypeFuseIgnitionList::new(),
            nomad: Cell::new(false),
            docking_camera: Cell::new(true),
            dock_info: RefCell::new(Vec::new()),
        }
    }
}

pub trait ArchetypeEquippedObject: ArchetypeRoot {
    fn archetype_equipped_object_base(&self) -> &ArchetypeEquippedObjectBase;
    fn archetype_equipped_object_rc(&self) -> Rc<dyn ArchetypeEquippedObject>;
    fn dock_terminal_valid(&self, terminal: i32) -> bool {
        terminal != -1
            && (terminal as u32)
                < self
                    .archetype_equipped_object_base()
                    .dock_info
                    .borrow()
                    .len() as u32
    }
    fn copy_from_equipped_object(&self, other: &Rc<dyn ArchetypeEquippedObject>) {
        let base = self.archetype_equipped_object_base();
        let other_base = other.archetype_equipped_object_base();
        if std::ptr::eq(base, other_base) {
            return;
        }

        self.copy_from(&(other.clone() as Rc<dyn ArchetypeRoot>));
        base.shield_id_maker.set(other_base.shield_id_maker.get());
        let shield_links: Vec<Rc<ArchetypeShieldLink>> = other_base
            .shield_links
            .borrow()
            .iter()
            .map(|element| ArchetypeShieldLink::duplicate(element))
            .collect();
        {
            let mut links = base.shield_links.borrow_mut();
            links.clear();
            links.extend(shield_links);
        }
        base.fuse_ignitions.copy_from(&other_base.fuse_ignitions);
        base.nomad.set(other_base.nomad.get());
        base.docking_camera.set(other_base.docking_camera.get());
        let dock_info: Vec<Rc<ArchetypeDockHardpointInfo>> = other_base
            .dock_info
            .borrow()
            .iter()
            .map(|element| ArchetypeDockHardpointInfo::duplicate(element))
            .collect();
        {
            let mut docks = base.dock_info.borrow_mut();
            docks.clear();
            docks.extend(dock_info);
        }

        loop {
            let current = base.collision_groups.borrow().clone();
            let Some(current) = current else {
                break;
            };
            let next = current.next.borrow().clone();
            current.delete();
            *base.collision_groups.borrow_mut() = next;
        }
        let mut link: Option<Rc<ArchetypeCollisionGroup>> = None;
        let mut group = other_base.collision_groups.borrow().clone();
        while let Some(current) = group {
            let copy = ArchetypeCollisionGroup::duplicate(&current);
            match &link {
                None => *base.collision_groups.borrow_mut() = Some(copy.clone()),
                Some(link) => *link.next.borrow_mut() = Some(copy.clone()),
            }
            link = Some(copy);
            group = current.next.borrow().clone();
        }
        match link {
            None => *base.collision_groups.borrow_mut() = None,
            Some(link) => *link.next.borrow_mut() = None,
        }
    }
    fn traverse_groups(&self, group: &mut Option<Rc<ArchetypeCollisionGroup>>) -> bool {
        *group = match group {
            Some(current) => current.next.borrow().clone(),
            None => self
                .archetype_equipped_object_base()
                .collision_groups
                .borrow()
                .clone(),
        };
        group.is_some()
    }
    fn get_group_by_id(&self, id: u16) -> Option<Rc<ArchetypeCollisionGroup>> {
        let mut group: Option<Rc<ArchetypeCollisionGroup>> = None;
        while self.traverse_groups(&mut group) {
            if let Some(current) = &group
                && current.id.get() == id
            {
                return group;
            }
        }
        None
    }
    fn get_group_by_name(&self, name: &CacheString) -> Option<Rc<ArchetypeCollisionGroup>> {
        let value = name.value();
        let mut group: Option<Rc<ArchetypeCollisionGroup>> = None;
        while self.traverse_groups(&mut group) {
            if let Some(current) = &group
                && current.part.borrow().value() == value
            {
                return group;
            }
        }
        None
    }
    fn get_undamaged_collision_group_list(&self, groups: &mut Vec<CollisionGroupState>) {
        groups.clear();

        let mut group: Option<Rc<ArchetypeCollisionGroup>> = None;
        while self.traverse_groups(&mut group) {
            if let Some(current) = &group {
                let state = CollisionGroupState {
                    id: current.id.get(),
                    health: 1.0,
                };
                groups.push(state);
            }
        }
    }
}

pub fn archetype_equipped_object_get_class_type<This: ArchetypeEquippedObject + ?Sized>(
    _this: &This,
) -> ArchetypeClassType {
    ArchetypeClassType::EquippedObject
}

pub fn archetype_equipped_object_destruct<This: ArchetypeEquippedObject + ?Sized>(this: &This) {
    let mut group = this
        .archetype_equipped_object_base()
        .collision_groups
        .borrow()
        .clone();
    while let Some(current) = group {
        let next = current.next.borrow().clone();
        current.delete();
        group = next;
    }
    archetype_root_destruct(this);
}

pub fn archetype_equipped_object_ead<This: ArchetypeEquippedObject + ?Sized>(
    this: &This,
    ini: &mut IniReader,
) -> bool {
    archetype_root_ead(this, ini)
        || ArchetypeEquippedObjectBase::fields().read(ini, &this.archetype_equipped_object_rc())
}

pub fn archetype_equipped_object_edefine<This: ArchetypeEquippedObject + ?Sized>(
    this: &This,
    other: &Rc<dyn ArchetypeRoot>,
) {
    archetype_root_edefine(this, other);
}

pub struct ArchetypeShip {
    pub this: Weak<Self>,
    pub base: ArchetypeEquippedObjectBase,
    pub bay_door_animation: RefCell<CacheString>,
    pub bay_surface_hardpoint: RefCell<CacheString>,
    pub bay_external_hardpoint: RefCell<CacheString>,
    pub tractor_source_hardpoint: RefCell<CacheString>,
    pub ids_info1: Cell<StringId>,
    pub ids_info2: Cell<StringId>,
    pub ids_info3: Cell<StringId>,
    pub ship_class: Cell<u32>,
    pub exhaust_nozzle_count: Cell<i32>,
    pub hold_size: Cell<f32>,
    pub linear_drag: Cell<f32>,
    pub angular_drag: Cell<Vector>,
    pub steering_torque: Cell<Vector>,
    pub nudge_force: Cell<f32>,
    pub strafe_force: Cell<f32>,
    pub strafe_power_usage: Cell<f32>,
    pub max_bank_angle: Cell<f32>,
    pub hardpoint_types: RefCell<Vec<Rc<ArchetypeShipHardpointsOfType>>>,
    pub nanobot_limit: Cell<i32>,
    pub shield_battery_limit: Cell<i32>,
    pub comm_referrable_state: Rc<CommReferrableState>,
}

impl ArchetypeShip {
    pub const MAX_EXHAUST_NOZZLES: i32 = 9;
    pub fn new(client_object: Option<&Rc<dyn ArchetypeIClientObject>>) -> Rc<Self> {
        let comm_referrable_state = CommReferrableState::new();
        let base = ArchetypeEquippedObjectBase::new(client_object);
        let tractor_source_hardpoint = cache_string("HpHeadlight");
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            bay_door_animation: RefCell::new(CacheString::default()),
            bay_surface_hardpoint: RefCell::new(CacheString::default()),
            bay_external_hardpoint: RefCell::new(CacheString::default()),
            tractor_source_hardpoint: RefCell::new(tractor_source_hardpoint),
            ids_info1: Cell::new(StringId::None),
            ids_info2: Cell::new(StringId::None),
            ids_info3: Cell::new(StringId::None),
            ship_class: Cell::new(0),
            exhaust_nozzle_count: Cell::new(Self::MAX_EXHAUST_NOZZLES),
            hold_size: Cell::new(0.0),
            linear_drag: Cell::new(Archetype::SHIP_LINEAR_DRAG),
            angular_drag: Cell::new(Vector::new(
                Archetype::SHIP_ANGULAR_DRAG,
                Archetype::SHIP_ANGULAR_DRAG,
                Archetype::SHIP_ANGULAR_DRAG,
            )),
            steering_torque: Cell::new(Vector::new(
                Archetype::SHIP_STEERING_TORQUE,
                Archetype::SHIP_STEERING_TORQUE,
                Archetype::SHIP_STEERING_TORQUE,
            )),
            nudge_force: Cell::new(0.0),
            strafe_force: Cell::new(0.0),
            strafe_power_usage: Cell::new(0.0),
            max_bank_angle: Cell::new(0.0),
            hardpoint_types: RefCell::new(Vec::new()),
            nanobot_limit: Cell::new(-1),
            shield_battery_limit: Cell::new(-1),
            comm_referrable_state,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<ArchetypeShip> {
        let copy = ArchetypeShip::new(None);
        copy.copy_from_ship(&self.rc());
        copy
    }
    pub fn copy_from_ship(&self, other: &Rc<ArchetypeShip>) {
        self.copy_from_equipped_object(&(other.clone() as Rc<dyn ArchetypeEquippedObject>));
        copy_cell(
            &self.comm_referrable_state.message_id_prefix,
            &other.comm_referrable_state.message_id_prefix,
        );
        copy_cell(&self.bay_door_animation, &other.bay_door_animation);
        copy_cell(&self.bay_surface_hardpoint, &other.bay_surface_hardpoint);
        copy_cell(&self.bay_external_hardpoint, &other.bay_external_hardpoint);
        copy_cell(
            &self.tractor_source_hardpoint,
            &other.tractor_source_hardpoint,
        );
        self.ids_info1.set(other.ids_info1.get());
        self.ids_info2.set(other.ids_info2.get());
        self.ids_info3.set(other.ids_info3.get());
        self.ship_class.set(other.ship_class.get());
        self.exhaust_nozzle_count
            .set(other.exhaust_nozzle_count.get());
        self.hold_size.set(other.hold_size.get());
        self.linear_drag.set(other.linear_drag.get());
        self.angular_drag.set(other.angular_drag.get());
        self.steering_torque.set(other.steering_torque.get());
        self.nudge_force.set(other.nudge_force.get());
        self.strafe_force.set(other.strafe_force.get());
        self.strafe_power_usage.set(other.strafe_power_usage.get());
        self.max_bank_angle.set(other.max_bank_angle.get());
        let hardpoint_types: Vec<Rc<ArchetypeShipHardpointsOfType>> =
            if std::ptr::eq(self, Rc::as_ptr(other)) {
                Vec::new()
            } else {
                other
                    .hardpoint_types
                    .borrow()
                    .iter()
                    .map(|element| ArchetypeShipHardpointsOfType::duplicate(element))
                    .collect()
            };
        {
            let mut types = self.hardpoint_types.borrow_mut();
            types.clear();
            types.extend(hardpoint_types);
        }
        self.nanobot_limit.set(other.nanobot_limit.get());
        self.shield_battery_limit
            .set(other.shield_battery_limit.get());
    }
    pub fn get_legal_hardpoints(&self, r#type: HardpointType) -> Option<Vec<CacheString>> {
        for line in self.hardpoint_types.borrow().iter() {
            if line.r#type.get() == r#type {
                return Some(line.hardpoints.borrow().clone());
            }
        }
        None
    }
}

impl ArchetypeRoot for ArchetypeShip {
    fn archetype_root_base(&self) -> &ArchetypeRootBase {
        &self.base.base
    }
    fn archetype_root_rc(&self) -> Rc<dyn ArchetypeRoot> {
        self.rc()
    }
    fn get_class_type(&self) -> ArchetypeClassType {
        ArchetypeClassType::Ship
    }
    fn destruct(&self) {
        archetype_equipped_object_destruct(self)
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        if archetype_equipped_object_ead(self, ini) {
        } else if ini.is_value("bay_door_anim") {
            *self.bay_door_animation.borrow_mut() = cache_string(&ini.value());
        } else if ini.is_value("HP_bay_surface") {
            *self.bay_surface_hardpoint.borrow_mut() = cache_string(&ini.value());
        } else if ini.is_value("HP_bay_external") {
            *self.bay_external_hardpoint.borrow_mut() = cache_string(&ini.value());
        } else if ini.is_value("HP_tractor_source") {
            *self.tractor_source_hardpoint.borrow_mut() = cache_string(&ini.value());
        } else if ini.is_value("num_exhaust_nozzles") {
            self.exhaust_nozzle_count.set(ini.get_int(0));
        } else if ini.is_value("hold_size") {
            self.hold_size.set(ini.get_float(0));
        } else if ini.is_value("linear_drag") {
            self.linear_drag.set(ini.get_float(0));
        } else if ini.is_value("angular_drag") {
            self.angular_drag.set(ini.get_vector());
        } else if ini.is_value("steering_torque") {
            self.steering_torque.set(ini.get_vector());
        } else if ini.is_value("nudge_force") {
            self.nudge_force.set(ini.get_float(0));
        } else if ini.is_value("strafe_force") {
            self.strafe_force.set(ini.get_float(0));
        } else if ini.is_value("strafe_power_usage") {
            self.strafe_power_usage.set(ini.get_float(0));
        } else if ini.is_value("ids_info1") {
            self.ids_info1.set(StringId::from(ini.get_int(0) as u32));
        } else if ini.is_value("ids_info2") {
            self.ids_info2.set(StringId::from(ini.get_int(0) as u32));
        } else if ini.is_value("ids_info3") {
            self.ids_info3.set(StringId::from(ini.get_int(0) as u32));
        } else if ini.is_value("ship_class") {
            self.ship_class.set(ini.get_int(0) as u32);
        } else if ini.is_value("nanobot_limit") {
            self.nanobot_limit.set(ini.get_int(0));
        } else if ini.is_value("shield_battery_limit") {
            self.shield_battery_limit.set(ini.get_int(0));
        } else if ini.is_value("max_bank_angle") {
            let angle = ini.get_float(0);
            self.max_bank_angle
                .set((if angle > 180.0 { 180.0 } else { angle }) * 0.017453292);
        } else if ICommReferrable::read_comm_ini_data(self, ini) {
        } else if ini.is_value("hp_type") {
            let r#type = Archetype::decode_hardpoint_type(Some(&ini.get_string(0)));
            if r#type != HardpointType::None {
                let line = ArchetypeShipHardpointsOfType::new();
                self.hardpoint_types.borrow_mut().push(line.clone());
                line.r#type.set(r#type);
                let mut value_index: u32 = 1;
                while !ini.is_empty(value_index) {
                    line.hardpoints
                        .borrow_mut()
                        .push(cache_string(&ini.get_string(value_index)));
                    value_index += 1;
                }
            }
        } else {
            return false;
        }
        true
    }
    fn redefine(&self, other: &Rc<dyn ArchetypeRoot>) {
        let other_ship = archetype_cast::<ArchetypeShip>(other.clone() as Rc<dyn Any>);

        archetype_equipped_object_edefine(self, other);
        copy_cell(
            &self.bay_surface_hardpoint,
            &other_ship.bay_surface_hardpoint,
        );
        copy_cell(
            &self.bay_external_hardpoint,
            &other_ship.bay_external_hardpoint,
        );
        copy_cell(
            &self.tractor_source_hardpoint,
            &other_ship.tractor_source_hardpoint,
        );
        self.hold_size.set(other_ship.hold_size.get());
        self.linear_drag.set(other_ship.linear_drag.get());
        self.angular_drag.set(other_ship.angular_drag.get());
        self.steering_torque.set(other_ship.steering_torque.get());
        self.nudge_force.set(other_ship.nudge_force.get());
        self.strafe_force.set(other_ship.strafe_force.get());
        self.max_bank_angle.set(other_ship.max_bank_angle.get());
    }
}

impl ArchetypeEquippedObject for ArchetypeShip {
    fn archetype_equipped_object_base(&self) -> &ArchetypeEquippedObjectBase {
        &self.base
    }
    fn archetype_equipped_object_rc(&self) -> Rc<dyn ArchetypeEquippedObject> {
        self.rc()
    }
}

impl ICommReferrable for ArchetypeShip {
    fn comm_referrable_state(&self) -> Rc<CommReferrableState> {
        self.comm_referrable_state.clone()
    }
}

#[derive(Default)]
pub struct ArchetypeShipHardpointsOfType {
    pub this: Weak<Self>,
    pub r#type: Cell<HardpointType>,
    pub hardpoints: RefCell<Vec<CacheString>>,
}

impl ArchetypeShipHardpointsOfType {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            r#type: Cell::new(Default::default()),
            hardpoints: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<ArchetypeShipHardpointsOfType> {
        let copy = ArchetypeShipHardpointsOfType::new();
        copy.r#type.set(self.r#type.get());
        *copy.hardpoints.borrow_mut() = self.hardpoints.borrow().clone();
        copy
    }
}

pub struct ArchetypeSolar {
    pub this: Weak<Self>,
    pub base: ArchetypeEquippedObjectBase,
    pub destructible: Cell<bool>,
    pub solar_radius: Cell<f32>,
    pub toughness: Cell<i32>,
    pub open_animation: RefCell<CacheString>,
    pub jump_out_hardpoint: RefCell<CacheString>,
    pub loadout_id: Cell<IdString>,
}

impl ArchetypeSolar {
    fn initial_fields() -> Rc<IniFields<Rc<ArchetypeSolar>>> {
        IniFields::new()
            .with("toughness", |archetype: &Rc<ArchetypeSolar>, ini| {
                archetype.toughness.set(ini.get_int(0))
            })
            .with("destructible", |archetype: &Rc<ArchetypeSolar>, ini| {
                archetype.destructible.set(ini.get_bool(0))
            })
            .with("open_anim", |archetype: &Rc<ArchetypeSolar>, ini| {
                *archetype.open_animation.borrow_mut() = cache_string(&ini.value())
            })
            .with("loadout", |archetype: &Rc<ArchetypeSolar>, ini| {
                archetype.loadout_id.set(id_string(&ini.value()))
            })
            .with("jump_out_hp", |archetype: &Rc<ArchetypeSolar>, ini| {
                *archetype.jump_out_hardpoint.borrow_mut() = cache_string(&ini.value())
            })
            .with("solar_radius", |archetype: &Rc<ArchetypeSolar>, ini| {
                archetype.solar_radius.set(ini.get_float(0))
            })
    }
    fn fields() -> Rc<IniFields<Rc<ArchetypeSolar>>> {
        ARCHETYPE_SOLAR_FIELDS.with(Clone::clone)
    }
    pub fn new(client_object: Option<&Rc<dyn ArchetypeIClientObject>>) -> Rc<Self> {
        let base = ArchetypeEquippedObjectBase::new(client_object);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            destructible: Cell::new(false),
            solar_radius: Cell::new(500.0),
            toughness: Cell::new(0),
            open_animation: RefCell::new(CacheString::default()),
            jump_out_hardpoint: RefCell::new(CacheString::default()),
            loadout_id: Cell::new(IdString::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<ArchetypeSolar> {
        let copy = ArchetypeSolar::new(None);
        copy.copy_from_solar(&self.rc());
        copy
    }
    pub fn copy_from_solar(&self, other: &Rc<ArchetypeSolar>) {
        self.copy_from_equipped_object(&(other.clone() as Rc<dyn ArchetypeEquippedObject>));
        self.destructible.set(other.destructible.get());
        self.solar_radius.set(other.solar_radius.get());
        self.toughness.set(other.toughness.get());
        copy_cell(&self.open_animation, &other.open_animation);
        copy_cell(&self.jump_out_hardpoint, &other.jump_out_hardpoint);
        self.loadout_id.set(other.loadout_id.get());
    }
}

impl ArchetypeRoot for ArchetypeSolar {
    fn archetype_root_base(&self) -> &ArchetypeRootBase {
        &self.base.base
    }
    fn archetype_root_rc(&self) -> Rc<dyn ArchetypeRoot> {
        self.rc()
    }
    fn get_class_type(&self) -> ArchetypeClassType {
        ArchetypeClassType::Solar
    }
    fn destruct(&self) {
        archetype_equipped_object_destruct(self)
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        archetype_equipped_object_ead(self, ini) || Self::fields().read(ini, &self.rc())
    }
    fn redefine(&self, other: &Rc<dyn ArchetypeRoot>) {
        archetype_equipped_object_edefine(self, other);
        self.toughness.set(
            archetype_cast::<ArchetypeSolar>(other.clone() as Rc<dyn Any>)
                .toughness
                .get(),
        );
    }
}

impl ArchetypeEquippedObject for ArchetypeSolar {
    fn archetype_equipped_object_base(&self) -> &ArchetypeEquippedObjectBase {
        &self.base
    }
    fn archetype_equipped_object_rc(&self) -> Rc<dyn ArchetypeEquippedObject> {
        self.rc()
    }
}

#[derive(Default)]
pub struct ArchetypeEquipmentBase {
    pub base: ArchetypeRootBase,
    pub volume: Cell<f32>,
    pub units_per_container: Cell<u32>,
    pub tractored_explosion: Cell<IdString>,
    pub lootable: Cell<bool>,
}

impl ArchetypeEquipmentBase {
    fn initial_fields() -> Rc<IniFields<Rc<dyn ArchetypeEquipment>>> {
        IniFields::new()
            .with("inherit", |archetype: &Rc<dyn ArchetypeEquipment>, ini| {
                let value = ini.value();
                match Archetype::equipment()
                    .get_id_report(ArchetypeId::from_nickname(Some(&value)), true)
                {
                    Some(base) => Archetype::inherit_equipment(archetype, &base),
                    None => Log::warning(&format!("'inherit' failed. couldn't find {value}")),
                }
            })
            .with(
                "use_count",
                |_archetype: &Rc<dyn ArchetypeEquipment>, _ini| {},
            )
            .with(
                "units_per_container",
                |archetype: &Rc<dyn ArchetypeEquipment>, ini| {
                    archetype
                        .archetype_equipment_base()
                        .units_per_container
                        .set(ini.get_int(0) as u32)
                },
            )
            .with("hit_pts", |archetype: &Rc<dyn ArchetypeEquipment>, ini| {
                archetype
                    .archetype_root_base()
                    .hit_points
                    .set(ini.get_float(0))
            })
            .with("volume", |archetype: &Rc<dyn ArchetypeEquipment>, ini| {
                archetype
                    .archetype_equipment_base()
                    .volume
                    .set(ini.get_float(0))
            })
            .with(
                "tractored_explosion",
                |archetype: &Rc<dyn ArchetypeEquipment>, ini| {
                    archetype
                        .archetype_equipment_base()
                        .tractored_explosion
                        .set(id_string(&ini.value()))
                },
            )
            .with("lootable", |archetype: &Rc<dyn ArchetypeEquipment>, ini| {
                archetype
                    .archetype_equipment_base()
                    .lootable
                    .set(ini.get_bool(0))
            })
    }
    fn fields() -> Rc<IniFields<Rc<dyn ArchetypeEquipment>>> {
        ARCHETYPE_EQUIPMENT_FIELDS.with(Clone::clone)
    }
    pub fn new(client_object: Option<&Rc<dyn ArchetypeIClientObject>>) -> Self {
        let value = Self {
            base: ArchetypeRootBase::new(client_object.cloned()),
            volume: Cell::new(0.0),
            units_per_container: Cell::new(1),
            tractored_explosion: Cell::new(IdString::default()),
            lootable: Cell::new(true),
        };
        value.base.hit_points.set(1.0);
        value
    }
}

pub trait ArchetypeEquipment: ArchetypeRoot {
    fn archetype_equipment_base(&self) -> &ArchetypeEquipmentBase;
    fn archetype_equipment_rc(&self) -> Rc<dyn ArchetypeEquipment>;
    fn get_hardpoint_type(&self) -> HardpointType {
        archetype_equipment_get_hardpoint_type(self)
    }
    fn get_loot_appearance(&self) -> Option<Rc<dyn ArchetypeEquipment>> {
        archetype_equipment_get_loot_appearance(self)
    }
    fn get_pod_appearance(&self) -> Option<Rc<ArchetypeCargoPod>> {
        archetype_equipment_get_pod_appearance(self)
    }
    fn is_attached(&self) -> bool {
        archetype_equipment_is_attached(self)
    }
    fn copy_from_equipment(&self, other: &Rc<dyn ArchetypeEquipment>) {
        self.copy_from(&(other.clone() as Rc<dyn ArchetypeRoot>));
        let base = self.archetype_equipment_base();
        let other_base = other.archetype_equipment_base();
        base.volume.set(other_base.volume.get());
        base.units_per_container
            .set(other_base.units_per_container.get());
        base.tractored_explosion
            .set(other_base.tractored_explosion.get());
        base.lootable.set(other_base.lootable.get());
    }
}

pub fn archetype_equipment_get_hardpoint_type<This: ArchetypeEquipment + ?Sized>(
    _this: &This,
) -> HardpointType {
    HardpointType::None
}

pub fn archetype_equipment_get_loot_appearance<This: ArchetypeEquipment + ?Sized>(
    this: &This,
) -> Option<Rc<dyn ArchetypeEquipment>> {
    Some(this.archetype_equipment_rc())
}

pub fn archetype_equipment_get_pod_appearance<This: ArchetypeEquipment + ?Sized>(
    _this: &This,
) -> Option<Rc<ArchetypeCargoPod>> {
    None
}

pub fn archetype_equipment_is_attached<This: ArchetypeEquipment + ?Sized>(_this: &This) -> bool {
    false
}

pub fn archetype_equipment_get_class_type<This: ArchetypeEquipment + ?Sized>(
    _this: &This,
) -> ArchetypeClassType {
    ArchetypeClassType::Equipment
}

pub fn archetype_equipment_ead<This: ArchetypeEquipment + ?Sized>(
    this: &This,
    ini: &mut IniReader,
) -> bool {
    archetype_root_ead(this, ini)
        || ArchetypeEquipmentBase::fields().read(ini, &this.archetype_equipment_rc())
}

pub fn archetype_equipment_edefine<This: ArchetypeEquipment + ?Sized>(
    this: &This,
    other: &Rc<dyn ArchetypeRoot>,
) {
    let other_equipment =
        archetype_as_equipment(other).unwrap_or_else(|| panic!("Specified cast is not valid."));

    archetype_root_edefine(this, other);
    let base = this.archetype_equipment_base();
    let other_base = other_equipment.archetype_equipment_base();
    base.units_per_container
        .set(other_base.units_per_container.get());
    base.volume.set(other_base.volume.get());
    base.lootable.set(other_base.lootable.get());
}

#[derive(Default)]
pub struct ArchetypeLootCrate {
    pub this: Weak<Self>,
    pub base: ArchetypeEquipmentBase,
}

impl ArchetypeLootCrate {
    pub fn new(client_object: Option<&Rc<dyn ArchetypeIClientObject>>) -> Rc<Self> {
        let base = ArchetypeEquipmentBase::new(client_object);
        base.base.r#type.set(ObjectType::Loot);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ArchetypeRoot for ArchetypeLootCrate {
    fn archetype_root_base(&self) -> &ArchetypeRootBase {
        &self.base.base
    }
    fn archetype_root_rc(&self) -> Rc<dyn ArchetypeRoot> {
        self.rc()
    }
    fn get_class_type(&self) -> ArchetypeClassType {
        ArchetypeClassType::LootCrate
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        archetype_equipment_ead(self, ini)
    }
    fn redefine(&self, other: &Rc<dyn ArchetypeRoot>) {
        archetype_equipment_edefine(self, other)
    }
}

impl ArchetypeEquipment for ArchetypeLootCrate {
    fn archetype_equipment_base(&self) -> &ArchetypeEquipmentBase {
        &self.base
    }
    fn archetype_equipment_rc(&self) -> Rc<dyn ArchetypeEquipment> {
        self.rc()
    }
}

#[derive(Default)]
pub struct ArchetypeCommodity {
    pub this: Weak<Self>,
    pub base: ArchetypeEquipmentBase,
    pub decay_per_second: Cell<f32>,
    pub loot_appearance: RefCell<Option<Rc<dyn ArchetypeEquipment>>>,
    pub pod_appearance: RefCell<Option<Rc<ArchetypeCargoPod>>>,
}

impl ArchetypeCommodity {
    fn initial_fields() -> Rc<IniFields<Rc<ArchetypeCommodity>>> {
        IniFields::new()
            .with(
                "decay_per_second",
                |archetype: &Rc<ArchetypeCommodity>, ini| {
                    archetype.decay_per_second.set(ini.get_float(0))
                },
            )
            .with(
                "loot_appearance",
                |archetype: &Rc<ArchetypeCommodity>, ini| {
                    *archetype.loot_appearance.borrow_mut() =
                        Archetype::equipment().get(id_string(&ini.value()))
                },
            )
            .with(
                "pod_appearance",
                |archetype: &Rc<ArchetypeCommodity>, ini| {
                    let pod = Archetype::equipment().get(id_string(&ini.value()));
                    if let Some(pod) = pod
                        && pod.get_class_type() == ArchetypeClassType::CargoPod
                    {
                        *archetype.pod_appearance.borrow_mut() =
                            Some(archetype_cast::<ArchetypeCargoPod>(pod as Rc<dyn Any>));
                    }
                },
            )
    }
    fn fields() -> Rc<IniFields<Rc<ArchetypeCommodity>>> {
        ARCHETYPE_COMMODITY_FIELDS.with(Clone::clone)
    }
    pub fn new(client_object: Option<&Rc<dyn ArchetypeIClientObject>>) -> Rc<Self> {
        let base = ArchetypeEquipmentBase::new(client_object);
        base.base.r#type.set(ObjectType::Loot);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            decay_per_second: Cell::new(0.0),
            loot_appearance: RefCell::new(None),
            pod_appearance: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from_commodity(&self, other: &Rc<ArchetypeCommodity>) {
        self.copy_from_equipment(&(other.clone() as Rc<dyn ArchetypeEquipment>));
        self.decay_per_second.set(other.decay_per_second.get());
        copy_cell(&self.loot_appearance, &other.loot_appearance);
        copy_cell(&self.pod_appearance, &other.pod_appearance);
    }
    pub fn get_decay_per_second(&self) -> f32 {
        let limit = self.base.base.hit_points.get() * 0.25;
        let decay = self.decay_per_second.get();
        if decay < limit { decay } else { limit }
    }
}

impl ArchetypeRoot for ArchetypeCommodity {
    fn archetype_root_base(&self) -> &ArchetypeRootBase {
        &self.base.base
    }
    fn archetype_root_rc(&self) -> Rc<dyn ArchetypeRoot> {
        self.rc()
    }
    fn get_class_type(&self) -> ArchetypeClassType {
        ArchetypeClassType::Commodity
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        archetype_equipment_ead(self, ini) || Self::fields().read(ini, &self.rc())
    }
    fn redefine(&self, other: &Rc<dyn ArchetypeRoot>) {
        archetype_equipment_edefine(self, other);
        self.decay_per_second.set(
            archetype_cast::<ArchetypeCommodity>(other.clone() as Rc<dyn Any>)
                .decay_per_second
                .get(),
        );
    }
}

impl ArchetypeEquipment for ArchetypeCommodity {
    fn archetype_equipment_base(&self) -> &ArchetypeEquipmentBase {
        &self.base
    }
    fn archetype_equipment_rc(&self) -> Rc<dyn ArchetypeEquipment> {
        self.rc()
    }
    fn get_hardpoint_type(&self) -> HardpointType {
        HardpointType::Cargo
    }
    fn get_loot_appearance(&self) -> Option<Rc<dyn ArchetypeEquipment>> {
        let loot_appearance = self.loot_appearance.borrow().clone();
        match loot_appearance {
            Some(loot_appearance) => Some(loot_appearance),
            None => Some(self.rc()),
        }
    }
    fn get_pod_appearance(&self) -> Option<Rc<ArchetypeCargoPod>> {
        self.pod_appearance.borrow().clone()
    }
}

#[derive(Default)]
pub struct ArchetypePower {
    pub this: Weak<Self>,
    pub base: ArchetypeEquipmentBase,
    pub capacity: Cell<f32>,
    pub charge_rate: Cell<f32>,
    pub thrust_capacity: Cell<f32>,
    pub thrust_charge_rate: Cell<f32>,
}

impl ArchetypePower {
    fn initial_fields() -> Rc<IniFields<Rc<ArchetypePower>>> {
        IniFields::new()
            .with("capacity", |archetype: &Rc<ArchetypePower>, ini| {
                archetype.capacity.set(ini.get_float(0))
            })
            .with("charge_rate", |archetype: &Rc<ArchetypePower>, ini| {
                archetype.charge_rate.set(ini.get_float(0))
            })
            .with("thrust_capacity", |archetype: &Rc<ArchetypePower>, ini| {
                archetype.thrust_capacity.set(ini.get_float(0))
            })
            .with(
                "thrust_charge_rate",
                |archetype: &Rc<ArchetypePower>, ini| {
                    archetype.thrust_charge_rate.set(ini.get_float(0))
                },
            )
    }
    fn fields() -> Rc<IniFields<Rc<ArchetypePower>>> {
        ARCHETYPE_POWER_FIELDS.with(Clone::clone)
    }
    pub fn new(client_object: Option<&Rc<dyn ArchetypeIClientObject>>) -> Rc<Self> {
        let base = ArchetypeEquipmentBase::new(client_object);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            capacity: Cell::new(0.0),
            charge_rate: Cell::new(0.0),
            thrust_capacity: Cell::new(0.0),
            thrust_charge_rate: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from_power(&self, other: &Rc<ArchetypePower>) {
        self.copy_from_equipment(&(other.clone() as Rc<dyn ArchetypeEquipment>));
        self.capacity.set(other.capacity.get());
        self.charge_rate.set(other.charge_rate.get());
        self.thrust_capacity.set(other.thrust_capacity.get());
        self.thrust_charge_rate.set(other.thrust_charge_rate.get());
    }
}

impl ArchetypeRoot for ArchetypePower {
    fn archetype_root_base(&self) -> &ArchetypeRootBase {
        &self.base.base
    }
    fn archetype_root_rc(&self) -> Rc<dyn ArchetypeRoot> {
        self.rc()
    }
    fn get_class_type(&self) -> ArchetypeClassType {
        ArchetypeClassType::Power
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        archetype_equipment_ead(self, ini) || Self::fields().read(ini, &self.rc())
    }
    fn redefine(&self, other: &Rc<dyn ArchetypeRoot>) {
        let other_power = archetype_cast::<ArchetypePower>(other.clone() as Rc<dyn Any>);

        archetype_equipment_edefine(self, other);
        self.capacity.set(other_power.capacity.get());
        self.charge_rate.set(other_power.charge_rate.get());
        self.thrust_capacity.set(other_power.thrust_capacity.get());
        self.thrust_charge_rate
            .set(other_power.thrust_charge_rate.get());
    }
}

impl ArchetypeEquipment for ArchetypePower {
    fn archetype_equipment_base(&self) -> &ArchetypeEquipmentBase {
        &self.base
    }
    fn archetype_equipment_rc(&self) -> Rc<dyn ArchetypeEquipment> {
        self.rc()
    }
    fn get_hardpoint_type(&self) -> HardpointType {
        HardpointType::Internal
    }
}

#[derive(Default)]
pub struct ArchetypeScanner {
    pub this: Weak<Self>,
    pub base: ArchetypeEquipmentBase,
    pub power_usage: Cell<f32>,
    pub range: Cell<f32>,
    pub cargo_scan_range: Cell<f32>,
}

impl ArchetypeScanner {
    fn initial_fields() -> Rc<IniFields<Rc<ArchetypeScanner>>> {
        IniFields::new()
            .with("power_usage", |archetype: &Rc<ArchetypeScanner>, ini| {
                archetype.power_usage.set(ini.get_float(0))
            })
            .with("range", |archetype: &Rc<ArchetypeScanner>, ini| {
                archetype.range.set(ini.get_float(0))
            })
            .with(
                "cargo_scan_range",
                |archetype: &Rc<ArchetypeScanner>, ini| {
                    archetype.cargo_scan_range.set(ini.get_float(0))
                },
            )
    }
    fn fields() -> Rc<IniFields<Rc<ArchetypeScanner>>> {
        ARCHETYPE_SCANNER_FIELDS.with(Clone::clone)
    }
    pub fn new(client_object: Option<&Rc<dyn ArchetypeIClientObject>>) -> Rc<Self> {
        let base = ArchetypeEquipmentBase::new(client_object);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            power_usage: Cell::new(0.0),
            range: Cell::new(1000.0),
            cargo_scan_range: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from_scanner(&self, other: &Rc<ArchetypeScanner>) {
        self.copy_from_equipment(&(other.clone() as Rc<dyn ArchetypeEquipment>));
        self.power_usage.set(other.power_usage.get());
        self.range.set(other.range.get());
        self.cargo_scan_range.set(other.cargo_scan_range.get());
    }
}

impl ArchetypeRoot for ArchetypeScanner {
    fn archetype_root_base(&self) -> &ArchetypeRootBase {
        &self.base.base
    }
    fn archetype_root_rc(&self) -> Rc<dyn ArchetypeRoot> {
        self.rc()
    }
    fn get_class_type(&self) -> ArchetypeClassType {
        ArchetypeClassType::Scanner
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        archetype_equipment_ead(self, ini) || Self::fields().read(ini, &self.rc())
    }
    fn redefine(&self, other: &Rc<dyn ArchetypeRoot>) {
        let other_scanner = archetype_cast::<ArchetypeScanner>(other.clone() as Rc<dyn Any>);

        archetype_equipment_edefine(self, other);
        self.power_usage.set(other_scanner.power_usage.get());
        self.range.set(other_scanner.range.get());
        self.cargo_scan_range
            .set(other_scanner.cargo_scan_range.get());
    }
}

impl ArchetypeEquipment for ArchetypeScanner {
    fn archetype_equipment_base(&self) -> &ArchetypeEquipmentBase {
        &self.base
    }
    fn archetype_equipment_rc(&self) -> Rc<dyn ArchetypeEquipment> {
        self.rc()
    }
    fn get_hardpoint_type(&self) -> HardpointType {
        HardpointType::Internal
    }
}

#[derive(Default)]
pub struct ArchetypeLight {
    pub this: Weak<Self>,
    pub base: ArchetypeEquipmentBase,
    pub always_on: Cell<bool>,
    pub docking_light: Cell<bool>,
}

impl ArchetypeLight {
    fn initial_fields() -> Rc<IniFields<Rc<ArchetypeLight>>> {
        IniFields::new()
            .with("always_on", |archetype: &Rc<ArchetypeLight>, ini| {
                archetype.always_on.set(ini.get_bool(0))
            })
            .with("docking_light", |archetype: &Rc<ArchetypeLight>, ini| {
                archetype.docking_light.set(ini.get_bool(0))
            })
    }
    fn fields() -> Rc<IniFields<Rc<ArchetypeLight>>> {
        ARCHETYPE_LIGHT_FIELDS.with(Clone::clone)
    }
    pub fn new(client_object: Option<&Rc<dyn ArchetypeIClientObject>>) -> Rc<Self> {
        let base = ArchetypeEquipmentBase::new(client_object);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            always_on: Cell::new(true),
            docking_light: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from_light(&self, other: &Rc<ArchetypeLight>) {
        self.copy_from_equipment(&(other.clone() as Rc<dyn ArchetypeEquipment>));
        self.always_on.set(other.always_on.get());
        self.docking_light.set(other.docking_light.get());
    }
}

impl ArchetypeRoot for ArchetypeLight {
    fn archetype_root_base(&self) -> &ArchetypeRootBase {
        &self.base.base
    }
    fn archetype_root_rc(&self) -> Rc<dyn ArchetypeRoot> {
        self.rc()
    }
    fn get_class_type(&self) -> ArchetypeClassType {
        ArchetypeClassType::Light
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        archetype_equipment_ead(self, ini) || Self::fields().read(ini, &self.rc())
    }
    fn redefine(&self, other: &Rc<dyn ArchetypeRoot>) {
        archetype_equipment_edefine(self, other)
    }
}

impl ArchetypeEquipment for ArchetypeLight {
    fn archetype_equipment_base(&self) -> &ArchetypeEquipmentBase {
        &self.base
    }
    fn archetype_equipment_rc(&self) -> Rc<dyn ArchetypeEquipment> {
        self.rc()
    }
}

#[derive(Default)]
pub struct ArchetypeTractor {
    pub this: Weak<Self>,
    pub base: ArchetypeEquipmentBase,
    pub max_length: Cell<f32>,
    pub reach_speed: Cell<f32>,
}

impl ArchetypeTractor {
    fn initial_fields() -> Rc<IniFields<Rc<ArchetypeTractor>>> {
        IniFields::new()
            .with("max_length", |archetype: &Rc<ArchetypeTractor>, ini| {
                archetype.max_length.set(ini.get_float(0))
            })
            .with("reach_speed", |archetype: &Rc<ArchetypeTractor>, ini| {
                archetype.reach_speed.set(ini.get_float(0))
            })
    }
    fn fields() -> Rc<IniFields<Rc<ArchetypeTractor>>> {
        ARCHETYPE_TRACTOR_FIELDS.with(Clone::clone)
    }
    pub fn new(client_object: Option<&Rc<dyn ArchetypeIClientObject>>) -> Rc<Self> {
        let base = ArchetypeEquipmentBase::new(client_object);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            max_length: Cell::new(0.0),
            reach_speed: Cell::new(100.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from_tractor(&self, other: &Rc<ArchetypeTractor>) {
        self.copy_from_equipment(&(other.clone() as Rc<dyn ArchetypeEquipment>));
        self.max_length.set(other.max_length.get());
        self.reach_speed.set(other.reach_speed.get());
    }
}

impl ArchetypeRoot for ArchetypeTractor {
    fn archetype_root_base(&self) -> &ArchetypeRootBase {
        &self.base.base
    }
    fn archetype_root_rc(&self) -> Rc<dyn ArchetypeRoot> {
        self.rc()
    }
    fn get_class_type(&self) -> ArchetypeClassType {
        ArchetypeClassType::Tractor
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        archetype_equipment_ead(self, ini) || Self::fields().read(ini, &self.rc())
    }
    fn redefine(&self, other: &Rc<dyn ArchetypeRoot>) {
        let other_tractor = archetype_cast::<ArchetypeTractor>(other.clone() as Rc<dyn Any>);

        archetype_equipment_edefine(self, other);
        self.max_length.set(other_tractor.max_length.get());
        self.reach_speed.set(other_tractor.reach_speed.get());
    }
}

impl ArchetypeEquipment for ArchetypeTractor {
    fn archetype_equipment_base(&self) -> &ArchetypeEquipmentBase {
        &self.base
    }
    fn archetype_equipment_rc(&self) -> Rc<dyn ArchetypeEquipment> {
        self.rc()
    }
    fn get_hardpoint_type(&self) -> HardpointType {
        HardpointType::Internal
    }
}

#[derive(Default)]
pub struct ArchetypeRepairDroid {
    pub this: Weak<Self>,
    pub base: ArchetypeEquipmentBase,
    pub repair_rate: Cell<f32>,
}

impl ArchetypeRepairDroid {
    fn initial_fields() -> Rc<IniFields<Rc<ArchetypeRepairDroid>>> {
        IniFields::new().with(
            "repair_rate",
            |archetype: &Rc<ArchetypeRepairDroid>, ini| archetype.repair_rate.set(ini.get_float(0)),
        )
    }
    fn fields() -> Rc<IniFields<Rc<ArchetypeRepairDroid>>> {
        ARCHETYPE_REPAIR_DROID_FIELDS.with(Clone::clone)
    }
    pub fn new(client_object: Option<&Rc<dyn ArchetypeIClientObject>>) -> Rc<Self> {
        let base = ArchetypeEquipmentBase::new(client_object);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            repair_rate: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from_repair_droid(&self, other: &Rc<ArchetypeRepairDroid>) {
        self.copy_from_equipment(&(other.clone() as Rc<dyn ArchetypeEquipment>));
        self.repair_rate.set(other.repair_rate.get());
    }
}

impl ArchetypeRoot for ArchetypeRepairDroid {
    fn archetype_root_base(&self) -> &ArchetypeRootBase {
        &self.base.base
    }
    fn archetype_root_rc(&self) -> Rc<dyn ArchetypeRoot> {
        self.rc()
    }
    fn get_class_type(&self) -> ArchetypeClassType {
        ArchetypeClassType::RepairDroid
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        archetype_equipment_ead(self, ini) || Self::fields().read(ini, &self.rc())
    }
    fn redefine(&self, other: &Rc<dyn ArchetypeRoot>) {
        archetype_equipment_edefine(self, other);
        self.repair_rate.set(
            archetype_cast::<ArchetypeRepairDroid>(other.clone() as Rc<dyn Any>)
                .repair_rate
                .get(),
        );
    }
}

impl ArchetypeEquipment for ArchetypeRepairDroid {
    fn archetype_equipment_base(&self) -> &ArchetypeEquipmentBase {
        &self.base
    }
    fn archetype_equipment_rc(&self) -> Rc<dyn ArchetypeEquipment> {
        self.rc()
    }
    fn get_hardpoint_type(&self) -> HardpointType {
        HardpointType::Internal
    }
}

#[derive(Default)]
pub struct ArchetypeRepairKit {
    pub this: Weak<Self>,
    pub base: ArchetypeEquipmentBase,
    pub loot_appearance: RefCell<Option<Rc<dyn ArchetypeEquipment>>>,
}

impl ArchetypeRepairKit {
    fn initial_fields() -> Rc<IniFields<Rc<ArchetypeRepairKit>>> {
        IniFields::new().with(
            "loot_appearance",
            |archetype: &Rc<ArchetypeRepairKit>, ini| {
                *archetype.loot_appearance.borrow_mut() =
                    Archetype::equipment().get(id_string(&ini.value()))
            },
        )
    }
    fn fields() -> Rc<IniFields<Rc<ArchetypeRepairKit>>> {
        ARCHETYPE_REPAIR_KIT_FIELDS.with(Clone::clone)
    }
    pub fn new(client_object: Option<&Rc<dyn ArchetypeIClientObject>>) -> Rc<Self> {
        let base = ArchetypeEquipmentBase::new(client_object);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            loot_appearance: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from_repair_kit(&self, other: &Rc<ArchetypeRepairKit>) {
        self.copy_from_equipment(&(other.clone() as Rc<dyn ArchetypeEquipment>));
        copy_cell(&self.loot_appearance, &other.loot_appearance);
    }
}

impl ArchetypeRoot for ArchetypeRepairKit {
    fn archetype_root_base(&self) -> &ArchetypeRootBase {
        &self.base.base
    }
    fn archetype_root_rc(&self) -> Rc<dyn ArchetypeRoot> {
        self.rc()
    }
    fn get_class_type(&self) -> ArchetypeClassType {
        ArchetypeClassType::RepairKit
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        archetype_equipment_ead(self, ini) || Self::fields().read(ini, &self.rc())
    }
    fn redefine(&self, other: &Rc<dyn ArchetypeRoot>) {
        archetype_equipment_edefine(self, other)
    }
}

impl ArchetypeEquipment for ArchetypeRepairKit {
    fn archetype_equipment_base(&self) -> &ArchetypeEquipmentBase {
        &self.base
    }
    fn archetype_equipment_rc(&self) -> Rc<dyn ArchetypeEquipment> {
        self.rc()
    }
    fn get_hardpoint_type(&self) -> HardpointType {
        HardpointType::Internal
    }
    fn get_loot_appearance(&self) -> Option<Rc<dyn ArchetypeEquipment>> {
        let loot_appearance = self.loot_appearance.borrow().clone();
        match loot_appearance {
            Some(loot_appearance) => Some(loot_appearance),
            None => Some(self.rc()),
        }
    }
}

#[derive(Default)]
pub struct ArchetypeShieldBattery {
    pub this: Weak<Self>,
    pub base: ArchetypeEquipmentBase,
    pub loot_appearance: RefCell<Option<Rc<dyn ArchetypeEquipment>>>,
}

impl ArchetypeShieldBattery {
    fn initial_fields() -> Rc<IniFields<Rc<ArchetypeShieldBattery>>> {
        IniFields::new().with(
            "loot_appearance",
            |archetype: &Rc<ArchetypeShieldBattery>, ini| {
                *archetype.loot_appearance.borrow_mut() =
                    Archetype::equipment().get(id_string(&ini.value()))
            },
        )
    }
    fn fields() -> Rc<IniFields<Rc<ArchetypeShieldBattery>>> {
        ARCHETYPE_SHIELD_BATTERY_FIELDS.with(Clone::clone)
    }
    pub fn new(client_object: Option<&Rc<dyn ArchetypeIClientObject>>) -> Rc<Self> {
        let base = ArchetypeEquipmentBase::new(client_object);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            loot_appearance: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from_shield_battery(&self, other: &Rc<ArchetypeShieldBattery>) {
        self.copy_from_equipment(&(other.clone() as Rc<dyn ArchetypeEquipment>));
        copy_cell(&self.loot_appearance, &other.loot_appearance);
    }
}

impl ArchetypeRoot for ArchetypeShieldBattery {
    fn archetype_root_base(&self) -> &ArchetypeRootBase {
        &self.base.base
    }
    fn archetype_root_rc(&self) -> Rc<dyn ArchetypeRoot> {
        self.rc()
    }
    fn get_class_type(&self) -> ArchetypeClassType {
        ArchetypeClassType::ShieldBattery
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        archetype_equipment_ead(self, ini) || Self::fields().read(ini, &self.rc())
    }
    fn redefine(&self, other: &Rc<dyn ArchetypeRoot>) {
        archetype_equipment_edefine(self, other)
    }
}

impl ArchetypeEquipment for ArchetypeShieldBattery {
    fn archetype_equipment_base(&self) -> &ArchetypeEquipmentBase {
        &self.base
    }
    fn archetype_equipment_rc(&self) -> Rc<dyn ArchetypeEquipment> {
        self.rc()
    }
    fn get_hardpoint_type(&self) -> HardpointType {
        HardpointType::Internal
    }
    fn get_loot_appearance(&self) -> Option<Rc<dyn ArchetypeEquipment>> {
        let loot_appearance = self.loot_appearance.borrow().clone();
        match loot_appearance {
            Some(loot_appearance) => Some(loot_appearance),
            None => Some(self.rc()),
        }
    }
}

#[derive(Default)]
pub struct ArchetypeAttachedFxEquip {
    pub this: Weak<Self>,
    pub base: ArchetypeEquipmentBase,
}

impl ArchetypeAttachedFxEquip {
    pub fn new(client_object: Option<&Rc<dyn ArchetypeIClientObject>>) -> Rc<Self> {
        let base = ArchetypeEquipmentBase::new(client_object);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ArchetypeRoot for ArchetypeAttachedFxEquip {
    fn archetype_root_base(&self) -> &ArchetypeRootBase {
        &self.base.base
    }
    fn archetype_root_rc(&self) -> Rc<dyn ArchetypeRoot> {
        self.rc()
    }
    fn get_class_type(&self) -> ArchetypeClassType {
        ArchetypeClassType::AttachedFxEquip
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        archetype_equipment_ead(self, ini)
    }
    fn redefine(&self, other: &Rc<dyn ArchetypeRoot>) {
        archetype_equipment_edefine(self, other)
    }
}

impl ArchetypeEquipment for ArchetypeAttachedFxEquip {
    fn archetype_equipment_base(&self) -> &ArchetypeEquipmentBase {
        &self.base
    }
    fn archetype_equipment_rc(&self) -> Rc<dyn ArchetypeEquipment> {
        self.rc()
    }
}

#[derive(Default)]
pub struct ArchetypeInternalFxEquip {
    pub this: Weak<Self>,
    pub base: ArchetypeEquipmentBase,
    pub use_animation: RefCell<CacheString>,
}

impl ArchetypeInternalFxEquip {
    fn initial_fields() -> Rc<IniFields<Rc<ArchetypeInternalFxEquip>>> {
        IniFields::new().with(
            "use_animation",
            |archetype: &Rc<ArchetypeInternalFxEquip>, ini| {
                *archetype.use_animation.borrow_mut() = cache_string(&ini.value())
            },
        )
    }
    fn fields() -> Rc<IniFields<Rc<ArchetypeInternalFxEquip>>> {
        ARCHETYPE_INTERNAL_FX_EQUIP_FIELDS.with(Clone::clone)
    }
    pub fn new(client_object: Option<&Rc<dyn ArchetypeIClientObject>>) -> Rc<Self> {
        let base = ArchetypeEquipmentBase::new(client_object);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            use_animation: RefCell::new(CacheString::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from_internal_fx_equip(&self, other: &Rc<ArchetypeInternalFxEquip>) {
        self.copy_from_equipment(&(other.clone() as Rc<dyn ArchetypeEquipment>));
        copy_cell(&self.use_animation, &other.use_animation);
    }
}

impl ArchetypeRoot for ArchetypeInternalFxEquip {
    fn archetype_root_base(&self) -> &ArchetypeRootBase {
        &self.base.base
    }
    fn archetype_root_rc(&self) -> Rc<dyn ArchetypeRoot> {
        self.rc()
    }
    fn get_class_type(&self) -> ArchetypeClassType {
        ArchetypeClassType::InternalFxEquip
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        archetype_equipment_ead(self, ini) || Self::fields().read(ini, &self.rc())
    }
    fn redefine(&self, other: &Rc<dyn ArchetypeRoot>) {
        archetype_equipment_edefine(self, other);
        let other_equip = archetype_cast::<ArchetypeInternalFxEquip>(other.clone() as Rc<dyn Any>);
        copy_cell(&self.use_animation, &other_equip.use_animation);
    }
}

impl ArchetypeEquipment for ArchetypeInternalFxEquip {
    fn archetype_equipment_base(&self) -> &ArchetypeEquipmentBase {
        &self.base
    }
    fn archetype_equipment_rc(&self) -> Rc<dyn ArchetypeEquipment> {
        self.rc()
    }
}

#[derive(Default)]
pub struct ArchetypeTradeLaneEquip {
    pub this: Weak<Self>,
    pub base: ArchetypeEquipmentBase,
}

impl ArchetypeTradeLaneEquip {
    pub fn new(client_object: Option<&Rc<dyn ArchetypeIClientObject>>) -> Rc<Self> {
        let base = ArchetypeEquipmentBase::new(client_object);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ArchetypeRoot for ArchetypeTradeLaneEquip {
    fn archetype_root_base(&self) -> &ArchetypeRootBase {
        &self.base.base
    }
    fn archetype_root_rc(&self) -> Rc<dyn ArchetypeRoot> {
        self.rc()
    }
    fn get_class_type(&self) -> ArchetypeClassType {
        ArchetypeClassType::TradeLaneEquip
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        archetype_equipment_ead(self, ini)
    }
    fn redefine(&self, other: &Rc<dyn ArchetypeRoot>) {
        archetype_equipment_edefine(self, other)
    }
}

impl ArchetypeEquipment for ArchetypeTradeLaneEquip {
    fn archetype_equipment_base(&self) -> &ArchetypeEquipmentBase {
        &self.base
    }
    fn archetype_equipment_rc(&self) -> Rc<dyn ArchetypeEquipment> {
        self.rc()
    }
}

#[derive(Default)]
pub struct ArchetypeEngine {
    pub this: Weak<Self>,
    pub base: ArchetypeEquipmentBase,
    pub max_force: Cell<f32>,
    pub linear_drag: Cell<f32>,
    pub power_usage: Cell<f32>,
    pub cruise_power_usage: Cell<f32>,
    pub cruise_charge_time: Cell<f32>,
    pub indestructible: Cell<bool>,
    pub reverse_fraction: Cell<f32>,
}

impl ArchetypeEngine {
    fn initial_fields() -> Rc<IniFields<Rc<ArchetypeEngine>>> {
        IniFields::new()
            .with("power_usage", |archetype: &Rc<ArchetypeEngine>, ini| {
                archetype.power_usage.set(ini.get_float(0))
            })
            .with(
                "cruise_power_usage",
                |archetype: &Rc<ArchetypeEngine>, ini| {
                    archetype.cruise_power_usage.set(ini.get_float(0))
                },
            )
            .with(
                "cruise_charge_time",
                |archetype: &Rc<ArchetypeEngine>, ini| {
                    archetype.cruise_charge_time.set(ini.get_float(0))
                },
            )
            .with("max_force", |archetype: &Rc<ArchetypeEngine>, ini| {
                archetype.max_force.set(ini.get_float(0))
            })
            .with("linear_drag", |archetype: &Rc<ArchetypeEngine>, ini| {
                archetype.linear_drag.set(ini.get_float(0))
            })
            .with("indestructible", |archetype: &Rc<ArchetypeEngine>, ini| {
                archetype.indestructible.set(ini.get_bool(0))
            })
            .with(
                "reverse_fraction",
                |archetype: &Rc<ArchetypeEngine>, ini| {
                    archetype.reverse_fraction.set(ini.get_float(0))
                },
            )
    }
    fn fields() -> Rc<IniFields<Rc<ArchetypeEngine>>> {
        ARCHETYPE_ENGINE_FIELDS.with(Clone::clone)
    }
    pub fn new(client_object: Option<&Rc<dyn ArchetypeIClientObject>>) -> Rc<Self> {
        let base = ArchetypeEquipmentBase::new(client_object);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            max_force: Cell::new(0.0),
            linear_drag: Cell::new(0.0),
            power_usage: Cell::new(0.0),
            cruise_power_usage: Cell::new(0.0),
            cruise_charge_time: Cell::new(0.0),
            indestructible: Cell::new(false),
            reverse_fraction: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from_engine(&self, other: &Rc<ArchetypeEngine>) {
        self.copy_from_equipment(&(other.clone() as Rc<dyn ArchetypeEquipment>));
        self.max_force.set(other.max_force.get());
        self.linear_drag.set(other.linear_drag.get());
        self.power_usage.set(other.power_usage.get());
        self.cruise_power_usage.set(other.cruise_power_usage.get());
        self.cruise_charge_time.set(other.cruise_charge_time.get());
        self.indestructible.set(other.indestructible.get());
        self.reverse_fraction.set(other.reverse_fraction.get());
    }
}

impl ArchetypeRoot for ArchetypeEngine {
    fn archetype_root_base(&self) -> &ArchetypeRootBase {
        &self.base.base
    }
    fn archetype_root_rc(&self) -> Rc<dyn ArchetypeRoot> {
        self.rc()
    }
    fn get_class_type(&self) -> ArchetypeClassType {
        ArchetypeClassType::Engine
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        archetype_equipment_ead(self, ini) || Self::fields().read(ini, &self.rc())
    }
    fn redefine(&self, other: &Rc<dyn ArchetypeRoot>) {
        let other_engine = archetype_cast::<ArchetypeEngine>(other.clone() as Rc<dyn Any>);

        archetype_equipment_edefine(self, other);
        self.power_usage.set(other_engine.power_usage.get());
        self.cruise_power_usage
            .set(other_engine.cruise_power_usage.get());
        self.cruise_charge_time
            .set(other_engine.cruise_charge_time.get());
        self.max_force.set(other_engine.max_force.get());
        self.linear_drag.set(other_engine.linear_drag.get());
        self.reverse_fraction
            .set(other_engine.reverse_fraction.get());
    }
}

impl ArchetypeEquipment for ArchetypeEngine {
    fn archetype_equipment_base(&self) -> &ArchetypeEquipmentBase {
        &self.base
    }
    fn archetype_equipment_rc(&self) -> Rc<dyn ArchetypeEquipment> {
        self.rc()
    }
    fn get_hardpoint_type(&self) -> HardpointType {
        HardpointType::Internal
    }
}

#[derive(Default)]
pub struct ArchetypeArmor {
    pub this: Weak<Self>,
    pub base: ArchetypeEquipmentBase,
    pub hit_points_scale: Cell<f32>,
}

impl ArchetypeArmor {
    fn initial_fields() -> Rc<IniFields<Rc<ArchetypeArmor>>> {
        IniFields::new().with("hit_pts_scale", |archetype: &Rc<ArchetypeArmor>, ini| {
            archetype.hit_points_scale.set(ini.get_float(0))
        })
    }
    fn fields() -> Rc<IniFields<Rc<ArchetypeArmor>>> {
        ARCHETYPE_ARMOR_FIELDS.with(Clone::clone)
    }
    pub fn new(client_object: Option<&Rc<dyn ArchetypeIClientObject>>) -> Rc<Self> {
        let base = ArchetypeEquipmentBase::new(client_object);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            hit_points_scale: Cell::new(1.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from_armor(&self, other: &Rc<ArchetypeArmor>) {
        self.copy_from_equipment(&(other.clone() as Rc<dyn ArchetypeEquipment>));
        self.hit_points_scale.set(other.hit_points_scale.get());
    }
}

impl ArchetypeRoot for ArchetypeArmor {
    fn archetype_root_base(&self) -> &ArchetypeRootBase {
        &self.base.base
    }
    fn archetype_root_rc(&self) -> Rc<dyn ArchetypeRoot> {
        self.rc()
    }
    fn get_class_type(&self) -> ArchetypeClassType {
        ArchetypeClassType::Armor
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        archetype_equipment_ead(self, ini) || Self::fields().read(ini, &self.rc())
    }
    fn redefine(&self, other: &Rc<dyn ArchetypeRoot>) {
        archetype_equipment_edefine(self, other);
        self.hit_points_scale.set(
            archetype_cast::<ArchetypeArmor>(other.clone() as Rc<dyn Any>)
                .hit_points_scale
                .get(),
        );
    }
}

impl ArchetypeEquipment for ArchetypeArmor {
    fn archetype_equipment_base(&self) -> &ArchetypeEquipmentBase {
        &self.base
    }
    fn archetype_equipment_rc(&self) -> Rc<dyn ArchetypeEquipment> {
        self.rc()
    }
    fn get_hardpoint_type(&self) -> HardpointType {
        HardpointType::Internal
    }
}

#[derive(Default)]
pub struct ArchetypeAttachedEquipmentBase {
    pub base: ArchetypeEquipmentBase,
    pub separation_explosion: Cell<IdString>,
    pub debris_type: Cell<IdString>,
    pub child_impulse: Cell<f32>,
    pub parent_impulse: Cell<f32>,
    pub child_hardpoint: RefCell<CacheString>,
    pub toughness: Cell<i32>,
}

impl ArchetypeAttachedEquipmentBase {
    fn initial_fields() -> Rc<IniFields<Rc<dyn ArchetypeAttachedEquipment>>> {
        IniFields::new()
            .with(
                "separation_explosion",
                |archetype: &Rc<dyn ArchetypeAttachedEquipment>, ini| {
                    archetype
                        .archetype_attached_equipment_base()
                        .separation_explosion
                        .set(id_string(&ini.get_string(0)))
                },
            )
            .with(
                "debris_type",
                |archetype: &Rc<dyn ArchetypeAttachedEquipment>, ini| {
                    archetype
                        .archetype_attached_equipment_base()
                        .debris_type
                        .set(id_string(&ini.get_string(0)))
                },
            )
            .with(
                "child_impulse",
                |archetype: &Rc<dyn ArchetypeAttachedEquipment>, ini| {
                    archetype
                        .archetype_attached_equipment_base()
                        .child_impulse
                        .set(ini.get_float(0))
                },
            )
            .with(
                "parent_impulse",
                |archetype: &Rc<dyn ArchetypeAttachedEquipment>, ini| {
                    archetype
                        .archetype_attached_equipment_base()
                        .parent_impulse
                        .set(ini.get_float(0))
                },
            )
            .with(
                "HP_child",
                |archetype: &Rc<dyn ArchetypeAttachedEquipment>, ini| {
                    *archetype
                        .archetype_attached_equipment_base()
                        .child_hardpoint
                        .borrow_mut() = cache_string(&ini.get_string(0))
                },
            )
            .with(
                "toughness",
                |archetype: &Rc<dyn ArchetypeAttachedEquipment>, ini| {
                    archetype
                        .archetype_attached_equipment_base()
                        .toughness
                        .set(ini.get_int(0))
                },
            )
    }
    fn fields() -> Rc<IniFields<Rc<dyn ArchetypeAttachedEquipment>>> {
        ARCHETYPE_ATTACHED_EQUIPMENT_FIELDS.with(Clone::clone)
    }
    pub fn new(client_object: Option<&Rc<dyn ArchetypeIClientObject>>) -> Self {
        Self {
            base: ArchetypeEquipmentBase::new(client_object),
            separation_explosion: Cell::new(IdString::default()),
            debris_type: Cell::new(IdString::default()),
            child_impulse: Cell::new(0.0),
            parent_impulse: Cell::new(0.0),
            child_hardpoint: RefCell::new(CacheString::default()),
            toughness: Cell::new(0),
        }
    }
}

pub trait ArchetypeAttachedEquipment: ArchetypeEquipment {
    fn archetype_attached_equipment_base(&self) -> &ArchetypeAttachedEquipmentBase;
    fn archetype_attached_equipment_rc(&self) -> Rc<dyn ArchetypeAttachedEquipment>;
    fn copy_from_attached_equipment(&self, other: &Rc<dyn ArchetypeAttachedEquipment>) {
        self.copy_from_equipment(&(other.clone() as Rc<dyn ArchetypeEquipment>));
        let base = self.archetype_attached_equipment_base();
        let other_base = other.archetype_attached_equipment_base();
        base.separation_explosion
            .set(other_base.separation_explosion.get());
        base.debris_type.set(other_base.debris_type.get());
        base.child_impulse.set(other_base.child_impulse.get());
        base.parent_impulse.set(other_base.parent_impulse.get());
        copy_cell(&base.child_hardpoint, &other_base.child_hardpoint);
        base.toughness.set(other_base.toughness.get());
    }
}

pub fn archetype_attached_equipment_get_class_type<This: ArchetypeAttachedEquipment + ?Sized>(
    _this: &This,
) -> ArchetypeClassType {
    ArchetypeClassType::AttachedEquipment
}

pub fn archetype_attached_equipment_is_attached<This: ArchetypeAttachedEquipment + ?Sized>(
    _this: &This,
) -> bool {
    true
}

pub fn archetype_attached_equipment_ead<This: ArchetypeAttachedEquipment + ?Sized>(
    this: &This,
    ini: &mut IniReader,
) -> bool {
    archetype_equipment_ead(this, ini)
        || ArchetypeAttachedEquipmentBase::fields()
            .read(ini, &this.archetype_attached_equipment_rc())
}

pub fn archetype_attached_equipment_edefine<This: ArchetypeAttachedEquipment + ?Sized>(
    this: &This,
    other: &Rc<dyn ArchetypeRoot>,
) {
    let other_equipment = archetype_as_attached_equipment(other)
        .unwrap_or_else(|| panic!("Specified cast is not valid."));

    archetype_equipment_edefine(this, other);
    let base = this.archetype_attached_equipment_base();
    let other_base = other_equipment.archetype_attached_equipment_base();
    base.separation_explosion
        .set(other_base.separation_explosion.get());
    base.debris_type.set(other_base.debris_type.get());
    base.child_impulse.set(other_base.child_impulse.get());
    base.parent_impulse.set(other_base.parent_impulse.get());
    copy_cell(&base.child_hardpoint, &other_base.child_hardpoint);
}

#[derive(Default)]
pub struct ArchetypeCargoPod {
    pub this: Weak<Self>,
    pub base: ArchetypeAttachedEquipmentBase,
}

impl ArchetypeCargoPod {
    pub fn new(client_object: Option<&Rc<dyn ArchetypeIClientObject>>) -> Rc<Self> {
        let base = ArchetypeAttachedEquipmentBase::new(client_object);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ArchetypeRoot for ArchetypeCargoPod {
    fn archetype_root_base(&self) -> &ArchetypeRootBase {
        &self.base.base.base
    }
    fn archetype_root_rc(&self) -> Rc<dyn ArchetypeRoot> {
        self.rc()
    }
    fn get_class_type(&self) -> ArchetypeClassType {
        ArchetypeClassType::CargoPod
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        archetype_attached_equipment_ead(self, ini)
    }
    fn redefine(&self, other: &Rc<dyn ArchetypeRoot>) {
        archetype_attached_equipment_edefine(self, other)
    }
}

impl ArchetypeEquipment for ArchetypeCargoPod {
    fn archetype_equipment_base(&self) -> &ArchetypeEquipmentBase {
        &self.base.base
    }
    fn archetype_equipment_rc(&self) -> Rc<dyn ArchetypeEquipment> {
        self.rc()
    }
    fn get_hardpoint_type(&self) -> HardpointType {
        HardpointType::CargoPod
    }
    fn is_attached(&self) -> bool {
        archetype_attached_equipment_is_attached(self)
    }
}

impl ArchetypeAttachedEquipment for ArchetypeCargoPod {
    fn archetype_attached_equipment_base(&self) -> &ArchetypeAttachedEquipmentBase {
        &self.base
    }
    fn archetype_attached_equipment_rc(&self) -> Rc<dyn ArchetypeAttachedEquipment> {
        self.rc()
    }
}

#[derive(Default)]
pub struct ArchetypeCloakingDevice {
    pub this: Weak<Self>,
    pub base: ArchetypeAttachedEquipmentBase,
    pub cloakin_time: Cell<f32>,
    pub cloakout_time: Cell<f32>,
    pub cloakin_fx: Cell<IdString>,
    pub cloakout_fx: Cell<IdString>,
}

impl ArchetypeCloakingDevice {
    fn initial_fields() -> Rc<IniFields<Rc<ArchetypeCloakingDevice>>> {
        IniFields::new()
            .with(
                "power_usage",
                |_archetype: &Rc<ArchetypeCloakingDevice>, _ini| {},
            )
            .with(
                "cloakin_time",
                |archetype: &Rc<ArchetypeCloakingDevice>, ini| {
                    archetype.cloakin_time.set(ini.get_float(0))
                },
            )
            .with(
                "cloakout_time",
                |archetype: &Rc<ArchetypeCloakingDevice>, ini| {
                    archetype.cloakout_time.set(ini.get_float(0))
                },
            )
            .with(
                "cloakin_fx",
                |archetype: &Rc<ArchetypeCloakingDevice>, ini| {
                    archetype.cloakin_fx.set(id_string(&ini.value()))
                },
            )
            .with(
                "cloakout_fx",
                |archetype: &Rc<ArchetypeCloakingDevice>, ini| {
                    archetype.cloakout_fx.set(id_string(&ini.value()))
                },
            )
    }
    fn fields() -> Rc<IniFields<Rc<ArchetypeCloakingDevice>>> {
        ARCHETYPE_CLOAKING_DEVICE_FIELDS.with(Clone::clone)
    }
    pub fn new(client_object: Option<&Rc<dyn ArchetypeIClientObject>>) -> Rc<Self> {
        let base = ArchetypeAttachedEquipmentBase::new(client_object);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            cloakin_time: Cell::new(0.0),
            cloakout_time: Cell::new(0.0),
            cloakin_fx: Cell::new(IdString::default()),
            cloakout_fx: Cell::new(IdString::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from_cloaking_device(&self, other: &Rc<ArchetypeCloakingDevice>) {
        self.copy_from_attached_equipment(&(other.clone() as Rc<dyn ArchetypeAttachedEquipment>));
        self.cloakin_time.set(other.cloakin_time.get());
        self.cloakout_time.set(other.cloakout_time.get());
        self.cloakin_fx.set(other.cloakin_fx.get());
        self.cloakout_fx.set(other.cloakout_fx.get());
    }
}

impl ArchetypeRoot for ArchetypeCloakingDevice {
    fn archetype_root_base(&self) -> &ArchetypeRootBase {
        &self.base.base.base
    }
    fn archetype_root_rc(&self) -> Rc<dyn ArchetypeRoot> {
        self.rc()
    }
    fn get_class_type(&self) -> ArchetypeClassType {
        ArchetypeClassType::CloakingDevice
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        archetype_attached_equipment_ead(self, ini) || Self::fields().read(ini, &self.rc())
    }
    fn redefine(&self, other: &Rc<dyn ArchetypeRoot>) {
        archetype_attached_equipment_edefine(self, other);
    }
}

impl ArchetypeEquipment for ArchetypeCloakingDevice {
    fn archetype_equipment_base(&self) -> &ArchetypeEquipmentBase {
        &self.base.base
    }
    fn archetype_equipment_rc(&self) -> Rc<dyn ArchetypeEquipment> {
        self.rc()
    }
    fn is_attached(&self) -> bool {
        archetype_attached_equipment_is_attached(self)
    }
}

impl ArchetypeAttachedEquipment for ArchetypeCloakingDevice {
    fn archetype_attached_equipment_base(&self) -> &ArchetypeAttachedEquipmentBase {
        &self.base
    }
    fn archetype_attached_equipment_rc(&self) -> Rc<dyn ArchetypeAttachedEquipment> {
        self.rc()
    }
}

#[derive(Default)]
pub struct ArchetypeShield {
    pub this: Weak<Self>,
    pub base: ArchetypeAttachedEquipmentBase,
}

impl ArchetypeShield {
    pub fn new(client_object: Option<&Rc<dyn ArchetypeIClientObject>>) -> Rc<Self> {
        let base = ArchetypeAttachedEquipmentBase::new(client_object);
        base.base.base.hit_points.set(0.0);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ArchetypeRoot for ArchetypeShield {
    fn archetype_root_base(&self) -> &ArchetypeRootBase {
        &self.base.base.base
    }
    fn archetype_root_rc(&self) -> Rc<dyn ArchetypeRoot> {
        self.rc()
    }
    fn get_class_type(&self) -> ArchetypeClassType {
        ArchetypeClassType::Shield
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        archetype_attached_equipment_ead(self, ini)
    }
    fn redefine(&self, other: &Rc<dyn ArchetypeRoot>) {
        archetype_attached_equipment_edefine(self, other)
    }
}

impl ArchetypeEquipment for ArchetypeShield {
    fn archetype_equipment_base(&self) -> &ArchetypeEquipmentBase {
        &self.base.base
    }
    fn archetype_equipment_rc(&self) -> Rc<dyn ArchetypeEquipment> {
        self.rc()
    }
    fn is_attached(&self) -> bool {
        archetype_attached_equipment_is_attached(self)
    }
}

impl ArchetypeAttachedEquipment for ArchetypeShield {
    fn archetype_attached_equipment_base(&self) -> &ArchetypeAttachedEquipmentBase {
        &self.base
    }
    fn archetype_attached_equipment_rc(&self) -> Rc<dyn ArchetypeAttachedEquipment> {
        self.rc()
    }
}

#[derive(Default)]
pub struct ArchetypeShieldGenerator {
    pub this: Weak<Self>,
    pub base: ArchetypeAttachedEquipmentBase,
    pub hardpoint_type: Cell<HardpointType>,
    pub shield_type: Cell<IdString>,
    pub regeneration_rate: Cell<f32>,
    pub max_capacity: Cell<f32>,
    pub constant_power_draw: Cell<f32>,
    pub rebuild_power_draw: Cell<f32>,
    pub offline_threshold: Cell<f32>,
    pub offline_rebuild_time: Cell<f32>,
    pub shield_hardpoint_types: RefCell<Vec<HardpointType>>,
}

impl ArchetypeShieldGenerator {
    fn initial_fields() -> Rc<IniFields<Rc<ArchetypeShieldGenerator>>> {
        IniFields::new()
            .with(
                "hp_type",
                |archetype: &Rc<ArchetypeShieldGenerator>, ini| {
                    archetype
                        .hardpoint_type
                        .set(Archetype::decode_hardpoint_type(Some(&ini.get_string(0))));
                    if archetype.hardpoint_type.get() == HardpointType::None {
                        archetype
                            .hardpoint_type
                            .set(HardpointType::EliteShieldGenerator);
                    }
                },
            )
            .with(
                "shield_type",
                |archetype: &Rc<ArchetypeShieldGenerator>, ini| {
                    archetype.shield_type.set(id_string(&ini.get_string(0)))
                },
            )
            .with(
                "regeneration_rate",
                |archetype: &Rc<ArchetypeShieldGenerator>, ini| {
                    archetype.regeneration_rate.set(ini.get_float(0))
                },
            )
            .with(
                "max_capacity",
                |archetype: &Rc<ArchetypeShieldGenerator>, ini| {
                    archetype.max_capacity.set(ini.get_float(0))
                },
            )
            .with(
                "constant_power_draw",
                |archetype: &Rc<ArchetypeShieldGenerator>, ini| {
                    archetype.constant_power_draw.set(ini.get_float(0))
                },
            )
            .with(
                "rebuild_power_draw",
                |archetype: &Rc<ArchetypeShieldGenerator>, ini| {
                    archetype.rebuild_power_draw.set(ini.get_float(0))
                },
            )
            .with(
                "offline_rebuild_time",
                |archetype: &Rc<ArchetypeShieldGenerator>, ini| {
                    archetype.offline_rebuild_time.set(ini.get_float(0))
                },
            )
            .with(
                "offline_threshold",
                |archetype: &Rc<ArchetypeShieldGenerator>, ini| {
                    archetype.offline_threshold.set(ini.get_float(0))
                },
            )
            .with(
                "hp_shield_type",
                |archetype: &Rc<ArchetypeShieldGenerator>, ini| {
                    let mut value_index: u32 = 0;
                    while !ini.is_empty(value_index) {
                        let r#type =
                            Archetype::decode_hardpoint_type(Some(&ini.get_string(value_index)));
                        if r#type != HardpointType::None {
                            archetype.shield_hardpoint_types.borrow_mut().push(r#type);
                        }
                        value_index += 1;
                    }
                },
            )
    }
    fn fields() -> Rc<IniFields<Rc<ArchetypeShieldGenerator>>> {
        ARCHETYPE_SHIELD_GENERATOR_FIELDS.with(Clone::clone)
    }
    pub fn new(client_object: Option<&Rc<dyn ArchetypeIClientObject>>) -> Rc<Self> {
        let base = ArchetypeAttachedEquipmentBase::new(client_object);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            hardpoint_type: Cell::new(HardpointType::ShieldGenerator),
            shield_type: Cell::new(IdString::default()),
            regeneration_rate: Cell::new(0.0),
            max_capacity: Cell::new(0.0),
            constant_power_draw: Cell::new(0.0),
            rebuild_power_draw: Cell::new(0.0),
            offline_threshold: Cell::new(0.0),
            offline_rebuild_time: Cell::new(0.0),
            shield_hardpoint_types: RefCell::new(Vec::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from_shield_generator(&self, other: &Rc<ArchetypeShieldGenerator>) {
        self.copy_from_attached_equipment(&(other.clone() as Rc<dyn ArchetypeAttachedEquipment>));
        self.hardpoint_type.set(other.hardpoint_type.get());
        self.shield_type.set(other.shield_type.get());
        self.regeneration_rate.set(other.regeneration_rate.get());
        self.max_capacity.set(other.max_capacity.get());
        self.constant_power_draw
            .set(other.constant_power_draw.get());
        self.rebuild_power_draw.set(other.rebuild_power_draw.get());
        self.offline_threshold.set(other.offline_threshold.get());
        self.offline_rebuild_time
            .set(other.offline_rebuild_time.get());
        let types = if std::ptr::eq(self, Rc::as_ptr(other)) {
            Vec::new()
        } else {
            other.shield_hardpoint_types.borrow().clone()
        };
        let mut shield_hardpoint_types = self.shield_hardpoint_types.borrow_mut();
        shield_hardpoint_types.clear();
        shield_hardpoint_types.extend(types);
    }
    pub fn get_hardpoint_type_count(&self) -> i32 {
        let count = self.shield_hardpoint_types.borrow().len() as i32;
        if count != 0 {
            count
        } else {
            Archetype::SHIELD_HARDPOINT_TYPE_COUNT
        }
    }
    pub fn get_hardpoint_type_by_index(&self, index: i32) -> HardpointType {
        let types = self.shield_hardpoint_types.borrow();
        let count = types.len() as i32;
        if count == 0 {
            if (0..Archetype::SHIELD_HARDPOINT_TYPE_COUNT).contains(&index) {
                return Archetype::with_shield_hardpoint_types(|table| {
                    table.borrow()[index as usize]
                });
            }
        } else if index >= 0 && index < count {
            return types[index as usize];
        }
        HardpointType::None
    }
}

impl ArchetypeRoot for ArchetypeShieldGenerator {
    fn archetype_root_base(&self) -> &ArchetypeRootBase {
        &self.base.base.base
    }
    fn archetype_root_rc(&self) -> Rc<dyn ArchetypeRoot> {
        self.rc()
    }
    fn get_class_type(&self) -> ArchetypeClassType {
        ArchetypeClassType::ShieldGenerator
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        archetype_attached_equipment_ead(self, ini) || Self::fields().read(ini, &self.rc())
    }
    fn redefine(&self, other: &Rc<dyn ArchetypeRoot>) {
        let other_generator =
            archetype_cast::<ArchetypeShieldGenerator>(other.clone() as Rc<dyn Any>);

        archetype_attached_equipment_edefine(self, other);
        self.shield_type.set(other_generator.shield_type.get());
        self.regeneration_rate
            .set(other_generator.regeneration_rate.get());
        self.constant_power_draw
            .set(other_generator.constant_power_draw.get());
        self.rebuild_power_draw
            .set(other_generator.rebuild_power_draw.get());
        self.offline_rebuild_time
            .set(other_generator.offline_rebuild_time.get());
        self.offline_threshold
            .set(other_generator.offline_threshold.get());
    }
}

impl ArchetypeEquipment for ArchetypeShieldGenerator {
    fn archetype_equipment_base(&self) -> &ArchetypeEquipmentBase {
        &self.base.base
    }
    fn archetype_equipment_rc(&self) -> Rc<dyn ArchetypeEquipment> {
        self.rc()
    }
    fn get_hardpoint_type(&self) -> HardpointType {
        self.hardpoint_type.get()
    }
    fn is_attached(&self) -> bool {
        archetype_attached_equipment_is_attached(self)
    }
}

impl ArchetypeAttachedEquipment for ArchetypeShieldGenerator {
    fn archetype_attached_equipment_base(&self) -> &ArchetypeAttachedEquipmentBase {
        &self.base
    }
    fn archetype_attached_equipment_rc(&self) -> Rc<dyn ArchetypeAttachedEquipment> {
        self.rc()
    }
}

#[derive(Default)]
pub struct ArchetypeThruster {
    pub this: Weak<Self>,
    pub base: ArchetypeAttachedEquipmentBase,
    pub power_usage: Cell<f32>,
    pub max_force: Cell<f32>,
}

impl ArchetypeThruster {
    fn initial_fields() -> Rc<IniFields<Rc<ArchetypeThruster>>> {
        IniFields::new()
            .with("power_usage", |archetype: &Rc<ArchetypeThruster>, ini| {
                archetype.power_usage.set(ini.get_float(0))
            })
            .with("max_force", |archetype: &Rc<ArchetypeThruster>, ini| {
                archetype.max_force.set(ini.get_float(0))
            })
    }
    fn fields() -> Rc<IniFields<Rc<ArchetypeThruster>>> {
        ARCHETYPE_THRUSTER_FIELDS.with(Clone::clone)
    }
    pub fn new(client_object: Option<&Rc<dyn ArchetypeIClientObject>>) -> Rc<Self> {
        let base = ArchetypeAttachedEquipmentBase::new(client_object);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            power_usage: Cell::new(0.0),
            max_force: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from_thruster(&self, other: &Rc<ArchetypeThruster>) {
        self.copy_from_attached_equipment(&(other.clone() as Rc<dyn ArchetypeAttachedEquipment>));
        self.power_usage.set(other.power_usage.get());
        self.max_force.set(other.max_force.get());
    }
}

impl ArchetypeRoot for ArchetypeThruster {
    fn archetype_root_base(&self) -> &ArchetypeRootBase {
        &self.base.base.base
    }
    fn archetype_root_rc(&self) -> Rc<dyn ArchetypeRoot> {
        self.rc()
    }
    fn get_class_type(&self) -> ArchetypeClassType {
        ArchetypeClassType::Thruster
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        archetype_attached_equipment_ead(self, ini) || Self::fields().read(ini, &self.rc())
    }
    fn redefine(&self, other: &Rc<dyn ArchetypeRoot>) {
        let other_thruster = archetype_cast::<ArchetypeThruster>(other.clone() as Rc<dyn Any>);

        archetype_attached_equipment_edefine(self, other);
        self.power_usage.set(other_thruster.power_usage.get());
        self.max_force.set(other_thruster.max_force.get());
    }
}

impl ArchetypeEquipment for ArchetypeThruster {
    fn archetype_equipment_base(&self) -> &ArchetypeEquipmentBase {
        &self.base.base
    }
    fn archetype_equipment_rc(&self) -> Rc<dyn ArchetypeEquipment> {
        self.rc()
    }
    fn get_hardpoint_type(&self) -> HardpointType {
        HardpointType::Thruster
    }
    fn is_attached(&self) -> bool {
        archetype_attached_equipment_is_attached(self)
    }
}

impl ArchetypeAttachedEquipment for ArchetypeThruster {
    fn archetype_attached_equipment_base(&self) -> &ArchetypeAttachedEquipmentBase {
        &self.base
    }
    fn archetype_attached_equipment_rc(&self) -> Rc<dyn ArchetypeAttachedEquipment> {
        self.rc()
    }
}

#[derive(Default)]
pub struct ArchetypeLauncherBase {
    pub base: ArchetypeAttachedEquipmentBase,
    pub power_usage: Cell<f32>,
    pub refire_delay: Cell<f32>,
    pub muzzle_velocity: Cell<f32>,
    pub projectile_archetype: Cell<IdString>,
    pub use_animation: RefCell<CacheString>,
}

impl ArchetypeLauncherBase {
    fn initial_fields() -> Rc<IniFields<Rc<dyn ArchetypeLauncher>>> {
        IniFields::new()
            .with(
                "damage_per_fire",
                |_archetype: &Rc<dyn ArchetypeLauncher>, _ini| {},
            )
            .with(
                "power_usage",
                |archetype: &Rc<dyn ArchetypeLauncher>, ini| {
                    archetype
                        .archetype_launcher_base()
                        .power_usage
                        .set(ini.get_float(0))
                },
            )
            .with(
                "refire_delay",
                |archetype: &Rc<dyn ArchetypeLauncher>, ini| {
                    archetype
                        .archetype_launcher_base()
                        .refire_delay
                        .set(ini.get_float(0))
                },
            )
            .with(
                "muzzle_velocity",
                |archetype: &Rc<dyn ArchetypeLauncher>, ini| {
                    archetype
                        .archetype_launcher_base()
                        .muzzle_velocity
                        .set(ini.get_float(0))
                },
            )
            .with(
                "projectile_archetype",
                |archetype: &Rc<dyn ArchetypeLauncher>, ini| {
                    archetype
                        .archetype_launcher_base()
                        .projectile_archetype
                        .set(id_string(&ini.value()))
                },
            )
            .with(
                "use_animation",
                |archetype: &Rc<dyn ArchetypeLauncher>, ini| {
                    *archetype
                        .archetype_launcher_base()
                        .use_animation
                        .borrow_mut() = cache_string(&ini.value())
                },
            )
    }
    fn fields() -> Rc<IniFields<Rc<dyn ArchetypeLauncher>>> {
        ARCHETYPE_LAUNCHER_FIELDS.with(Clone::clone)
    }
    pub fn new(client_object: Option<&Rc<dyn ArchetypeIClientObject>>) -> Self {
        Self {
            base: ArchetypeAttachedEquipmentBase::new(client_object),
            power_usage: Cell::new(0.0),
            refire_delay: Cell::new(0.0),
            muzzle_velocity: Cell::new(0.0),
            projectile_archetype: Cell::new(IdString::default()),
            use_animation: RefCell::new(CacheString::default()),
        }
    }
}

pub trait ArchetypeLauncher: ArchetypeAttachedEquipment {
    fn archetype_launcher_base(&self) -> &ArchetypeLauncherBase;
    fn archetype_launcher_rc(&self) -> Rc<dyn ArchetypeLauncher>;
    fn copy_from_launcher(&self, other: &Rc<dyn ArchetypeLauncher>) {
        self.copy_from_attached_equipment(&(other.clone() as Rc<dyn ArchetypeAttachedEquipment>));
        let base = self.archetype_launcher_base();
        let other_base = other.archetype_launcher_base();
        base.power_usage.set(other_base.power_usage.get());
        base.refire_delay.set(other_base.refire_delay.get());
        base.muzzle_velocity.set(other_base.muzzle_velocity.get());
        base.projectile_archetype
            .set(other_base.projectile_archetype.get());
        copy_cell(&base.use_animation, &other_base.use_animation);
    }
}

pub fn archetype_launcher_get_class_type<This: ArchetypeLauncher + ?Sized>(
    _this: &This,
) -> ArchetypeClassType {
    ArchetypeClassType::Launcher
}

pub fn archetype_launcher_ead<This: ArchetypeLauncher + ?Sized>(
    this: &This,
    ini: &mut IniReader,
) -> bool {
    archetype_attached_equipment_ead(this, ini)
        || ArchetypeLauncherBase::fields().read(ini, &this.archetype_launcher_rc())
}

pub fn archetype_launcher_edefine<This: ArchetypeLauncher + ?Sized>(
    this: &This,
    other: &Rc<dyn ArchetypeRoot>,
) {
    let other_launcher =
        archetype_as_launcher(other).unwrap_or_else(|| panic!("Specified cast is not valid."));

    archetype_attached_equipment_edefine(this, other);
    let base = this.archetype_launcher_base();
    let other_base = other_launcher.archetype_launcher_base();
    base.power_usage.set(other_base.power_usage.get());
    base.muzzle_velocity.set(other_base.muzzle_velocity.get());
    base.projectile_archetype
        .set(other_base.projectile_archetype.get());
    base.refire_delay.set(other_base.refire_delay.get());
}

#[derive(Default)]
pub struct ArchetypeGun {
    pub this: Weak<Self>,
    pub base: ArchetypeLauncherBase,
    pub dispersion_angle: Cell<f32>,
    pub turn_rate: Cell<f32>,
    pub turret_limits: RefCell<Vec<f32>>,
    pub auto_turret: Cell<bool>,
    pub gun_hardpoint_types: RefCell<Vec<HardpointType>>,
    pub munition_range_valid: Cell<bool>,
    pub munition_range: Cell<f32>,
}

impl ArchetypeGun {
    fn initial_fields() -> Rc<IniFields<Rc<ArchetypeGun>>> {
        IniFields::new()
            .with("dispersion_angle", |archetype: &Rc<ArchetypeGun>, ini| {
                archetype
                    .dispersion_angle
                    .set(ini.get_float(0) * MathConstants::DEGREES_TO_RADIANS)
            })
            .with("auto_turret", |archetype: &Rc<ArchetypeGun>, ini| {
                archetype.auto_turret.set(ini.get_bool(0))
            })
            .with("turn_rate", |archetype: &Rc<ArchetypeGun>, ini| {
                archetype
                    .turn_rate
                    .set(ini.get_float(0) * MathConstants::DEGREES_TO_RADIANS)
            })
            .with("gun_azimuth", |archetype: &Rc<ArchetypeGun>, ini| {
                archetype.turret_limits.borrow_mut()[0] = ini.get_float(0);
                archetype.turret_limits.borrow_mut()[1] = ini.get_float(1);
            })
            .with("gun_elevation", |archetype: &Rc<ArchetypeGun>, ini| {
                archetype.turret_limits.borrow_mut()[2] = ini.get_float(0);
                archetype.turret_limits.borrow_mut()[3] = ini.get_float(1);
            })
            .with("hp_gun_type", |archetype: &Rc<ArchetypeGun>, ini| {
                let mut value_index: u32 = 0;
                while !ini.is_empty(value_index) {
                    let r#type =
                        Archetype::decode_hardpoint_type(Some(&ini.get_string(value_index)));
                    if r#type != HardpointType::None {
                        archetype.gun_hardpoint_types.borrow_mut().push(r#type);
                    }
                    value_index += 1;
                }
            })
    }
    fn fields() -> Rc<IniFields<Rc<ArchetypeGun>>> {
        ARCHETYPE_GUN_FIELDS.with(Clone::clone)
    }
    pub fn new(client_object: Option<&Rc<dyn ArchetypeIClientObject>>) -> Rc<Self> {
        let base = ArchetypeLauncherBase::new(client_object);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            dispersion_angle: Cell::new(0.0),
            turn_rate: Cell::new(15.0 * MathConstants::DEGREES_TO_RADIANS),
            turret_limits: RefCell::new(vec![0.0, 0.0, 0.0, 0.0]),
            auto_turret: Cell::new(false),
            gun_hardpoint_types: RefCell::new(Vec::new()),
            munition_range_valid: Cell::new(false),
            munition_range: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from_gun(&self, other: &Rc<ArchetypeGun>) {
        self.copy_from_launcher(&(other.clone() as Rc<dyn ArchetypeLauncher>));
        self.dispersion_angle.set(other.dispersion_angle.get());
        self.turn_rate.set(other.turn_rate.get());
        let limits = other.turret_limits.borrow().clone();
        {
            let mut turret_limits = self.turret_limits.borrow_mut();
            let length = turret_limits.len();
            turret_limits[..length].copy_from_slice(&limits[..length]);
        }
        self.auto_turret.set(other.auto_turret.get());
        let types = if std::ptr::eq(self, Rc::as_ptr(other)) {
            Vec::new()
        } else {
            other.gun_hardpoint_types.borrow().clone()
        };
        {
            let mut gun_hardpoint_types = self.gun_hardpoint_types.borrow_mut();
            gun_hardpoint_types.clear();
            gun_hardpoint_types.extend(types);
        }
        self.munition_range_valid
            .set(other.munition_range_valid.get());
        self.munition_range.set(other.munition_range.get());
    }
    pub fn get_hardpoint_type_count(&self) -> i32 {
        let count = self.gun_hardpoint_types.borrow().len() as i32;
        if count != 0 {
            count
        } else {
            Archetype::GUN_HARDPOINT_TYPE_COUNT
        }
    }
    pub fn get_hardpoint_type_by_index(&self, index: i32) -> HardpointType {
        let types = self.gun_hardpoint_types.borrow();
        let count = types.len() as i32;
        if count == 0 {
            if (0..Archetype::GUN_HARDPOINT_TYPE_COUNT).contains(&index) {
                return Archetype::with_gun_hardpoint_types(|table| table.borrow()[index as usize]);
            }
        } else if index >= 0 && index < count {
            return types[index as usize];
        }
        HardpointType::None
    }
    pub fn get_munition_range(&self) -> f32 {
        if self.munition_range_valid.get() {
            return self.munition_range.get();
        }

        self.munition_range.set(0.0);

        let projectile_archetype = self.base.projectile_archetype.get();
        let projectile =
            Archetype::equipment().get_id_report(ArchetypeId::new(projectile_archetype.id), true);
        let Some(projectile) = projectile
            .filter(|projectile| projectile.get_class_type() == ArchetypeClassType::Munition)
        else {
            Log::error(&format!(
                "Gun.GetMunitionRange failed: Couldn't find [Munition] {} for [Gun] {}",
                projectile_archetype.get_string(),
                self.base.base.base.base.nickname.get().get_string()
            ));
            return self.munition_range.get();
        };

        let munition = archetype_cast::<ArchetypeMunition>(projectile as Rc<dyn Any>);
        let muzzle_velocity = self.base.muzzle_velocity.get();
        let life_time = munition.base.life_time.get();
        let motor_id = munition.motor_id.get();
        if motor_id.is_empty() {
            self.munition_range.set(life_time * muzzle_velocity);
            self.munition_range_valid.set(true);
            return self.munition_range.get();
        }

        let Some(motor) = Archetype::motors().get_id_report(ArchetypeId::new(motor_id.id), true)
        else {
            Log::error(&format!(
                "Gun.GetMunitionRange failed: Couldn't find [Motor] {} for [Munition] {} for [Gun] {}",
                motor_id.get_string(),
                projectile_archetype.get_string(),
                self.base.base.base.base.nickname.get().get_string()
            ));
            return self.munition_range.get();
        };

        let delay = motor.delay.get();
        let lifetime = motor.lifetime.get();
        let acceleration = motor.acceleration.get();
        let mut range = delay * muzzle_velocity;
        range += lifetime * lifetime * acceleration * 0.5;
        range += muzzle_velocity * lifetime;
        range += (lifetime * acceleration + muzzle_velocity) * (life_time - lifetime);
        self.munition_range.set(range);
        self.munition_range_valid.set(true);
        self.munition_range.get()
    }
}

impl ArchetypeRoot for ArchetypeGun {
    fn archetype_root_base(&self) -> &ArchetypeRootBase {
        &self.base.base.base.base
    }
    fn archetype_root_rc(&self) -> Rc<dyn ArchetypeRoot> {
        self.rc()
    }
    fn get_class_type(&self) -> ArchetypeClassType {
        ArchetypeClassType::Gun
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        archetype_launcher_ead(self, ini) || Self::fields().read(ini, &self.rc())
    }
    fn redefine(&self, other: &Rc<dyn ArchetypeRoot>) {
        let other_gun = archetype_cast::<ArchetypeGun>(other.clone() as Rc<dyn Any>);

        archetype_launcher_edefine(self, other);
        self.dispersion_angle.set(other_gun.dispersion_angle.get());
        self.turn_rate.set(other_gun.turn_rate.get());
    }
}

impl ArchetypeEquipment for ArchetypeGun {
    fn archetype_equipment_base(&self) -> &ArchetypeEquipmentBase {
        &self.base.base.base
    }
    fn archetype_equipment_rc(&self) -> Rc<dyn ArchetypeEquipment> {
        self.rc()
    }
    fn get_hardpoint_type(&self) -> HardpointType {
        if self.auto_turret.get() {
            return HardpointType::Turret;
        }
        let projectile_archetype = self.base.projectile_archetype.get();
        if !projectile_archetype.is_empty() {
            let projectile = Archetype::equipment()
                .get_id_report(ArchetypeId::new(projectile_archetype.id), true);
            if let Some(projectile) = projectile
                && projectile.get_class_type() == ArchetypeClassType::Munition
            {
                return archetype_cast::<ArchetypeMunition>(projectile as Rc<dyn Any>)
                    .hardpoint_type
                    .get();
            }
        }
        HardpointType::None
    }
    fn is_attached(&self) -> bool {
        archetype_attached_equipment_is_attached(self)
    }
}

impl ArchetypeAttachedEquipment for ArchetypeGun {
    fn archetype_attached_equipment_base(&self) -> &ArchetypeAttachedEquipmentBase {
        &self.base.base
    }
    fn archetype_attached_equipment_rc(&self) -> Rc<dyn ArchetypeAttachedEquipment> {
        self.rc()
    }
}

impl ArchetypeLauncher for ArchetypeGun {
    fn archetype_launcher_base(&self) -> &ArchetypeLauncherBase {
        &self.base
    }
    fn archetype_launcher_rc(&self) -> Rc<dyn ArchetypeLauncher> {
        self.rc()
    }
}

#[derive(Default)]
pub struct ArchetypeMineDropper {
    pub this: Weak<Self>,
    pub base: ArchetypeLauncherBase,
}

impl ArchetypeMineDropper {
    pub fn new(client_object: Option<&Rc<dyn ArchetypeIClientObject>>) -> Rc<Self> {
        let base = ArchetypeLauncherBase::new(client_object);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ArchetypeRoot for ArchetypeMineDropper {
    fn archetype_root_base(&self) -> &ArchetypeRootBase {
        &self.base.base.base.base
    }
    fn archetype_root_rc(&self) -> Rc<dyn ArchetypeRoot> {
        self.rc()
    }
    fn get_class_type(&self) -> ArchetypeClassType {
        ArchetypeClassType::MineDropper
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        archetype_launcher_ead(self, ini)
    }
    fn redefine(&self, other: &Rc<dyn ArchetypeRoot>) {
        archetype_launcher_edefine(self, other)
    }
}

impl ArchetypeEquipment for ArchetypeMineDropper {
    fn archetype_equipment_base(&self) -> &ArchetypeEquipmentBase {
        &self.base.base.base
    }
    fn archetype_equipment_rc(&self) -> Rc<dyn ArchetypeEquipment> {
        self.rc()
    }
    fn get_hardpoint_type(&self) -> HardpointType {
        HardpointType::MineDropper
    }
    fn is_attached(&self) -> bool {
        archetype_attached_equipment_is_attached(self)
    }
}

impl ArchetypeAttachedEquipment for ArchetypeMineDropper {
    fn archetype_attached_equipment_base(&self) -> &ArchetypeAttachedEquipmentBase {
        &self.base.base
    }
    fn archetype_attached_equipment_rc(&self) -> Rc<dyn ArchetypeAttachedEquipment> {
        self.rc()
    }
}

impl ArchetypeLauncher for ArchetypeMineDropper {
    fn archetype_launcher_base(&self) -> &ArchetypeLauncherBase {
        &self.base
    }
    fn archetype_launcher_rc(&self) -> Rc<dyn ArchetypeLauncher> {
        self.rc()
    }
}

#[derive(Default)]
pub struct ArchetypeCounterMeasureDropper {
    pub this: Weak<Self>,
    pub base: ArchetypeLauncherBase,
    pub ai_range_squared: Cell<f32>,
}

impl ArchetypeCounterMeasureDropper {
    fn initial_fields() -> Rc<IniFields<Rc<ArchetypeCounterMeasureDropper>>> {
        IniFields::new().with(
            "ai_range",
            |archetype: &Rc<ArchetypeCounterMeasureDropper>, ini| {
                let range = ini.get_float(0);
                archetype.ai_range_squared.set(range * range);
            },
        )
    }
    fn fields() -> Rc<IniFields<Rc<ArchetypeCounterMeasureDropper>>> {
        ARCHETYPE_COUNTER_MEASURE_DROPPER_FIELDS.with(Clone::clone)
    }
    pub fn new(client_object: Option<&Rc<dyn ArchetypeIClientObject>>) -> Rc<Self> {
        let base = ArchetypeLauncherBase::new(client_object);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            ai_range_squared: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from_counter_measure_dropper(&self, other: &Rc<ArchetypeCounterMeasureDropper>) {
        self.copy_from_launcher(&(other.clone() as Rc<dyn ArchetypeLauncher>));
        self.ai_range_squared.set(other.ai_range_squared.get());
    }
}

impl ArchetypeRoot for ArchetypeCounterMeasureDropper {
    fn archetype_root_base(&self) -> &ArchetypeRootBase {
        &self.base.base.base.base
    }
    fn archetype_root_rc(&self) -> Rc<dyn ArchetypeRoot> {
        self.rc()
    }
    fn get_class_type(&self) -> ArchetypeClassType {
        ArchetypeClassType::CounterMeasureDropper
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        archetype_launcher_ead(self, ini) || Self::fields().read(ini, &self.rc())
    }
    fn redefine(&self, other: &Rc<dyn ArchetypeRoot>) {
        archetype_launcher_edefine(self, other);
        self.ai_range_squared.set(
            archetype_cast::<ArchetypeCounterMeasureDropper>(other.clone() as Rc<dyn Any>)
                .ai_range_squared
                .get(),
        );
    }
}

impl ArchetypeEquipment for ArchetypeCounterMeasureDropper {
    fn archetype_equipment_base(&self) -> &ArchetypeEquipmentBase {
        &self.base.base.base
    }
    fn archetype_equipment_rc(&self) -> Rc<dyn ArchetypeEquipment> {
        self.rc()
    }
    fn get_hardpoint_type(&self) -> HardpointType {
        HardpointType::CountermeasureDropper
    }
    fn is_attached(&self) -> bool {
        archetype_attached_equipment_is_attached(self)
    }
}

impl ArchetypeAttachedEquipment for ArchetypeCounterMeasureDropper {
    fn archetype_attached_equipment_base(&self) -> &ArchetypeAttachedEquipmentBase {
        &self.base.base
    }
    fn archetype_attached_equipment_rc(&self) -> Rc<dyn ArchetypeAttachedEquipment> {
        self.rc()
    }
}

impl ArchetypeLauncher for ArchetypeCounterMeasureDropper {
    fn archetype_launcher_base(&self) -> &ArchetypeLauncherBase {
        &self.base
    }
    fn archetype_launcher_rc(&self) -> Rc<dyn ArchetypeLauncher> {
        self.rc()
    }
}

#[derive(Default)]
pub struct ArchetypeProjectileBase {
    pub base: ArchetypeEquipmentBase,
    pub life_time: Cell<f32>,
    pub owner_safe_time: Cell<f32>,
    pub requires_ammo: Cell<bool>,
    pub force_gun_orientation: Cell<bool>,
    pub loot_appearance: RefCell<Option<Rc<dyn ArchetypeEquipment>>>,
}

impl ArchetypeProjectileBase {
    fn initial_fields() -> Rc<IniFields<Rc<dyn ArchetypeProjectile>>> {
        IniFields::new()
            .with(
                "lifetime",
                |archetype: &Rc<dyn ArchetypeProjectile>, ini| {
                    archetype
                        .archetype_projectile_base()
                        .life_time
                        .set(ini.get_float(0))
                },
            )
            .with(
                "owner_safe_time",
                |archetype: &Rc<dyn ArchetypeProjectile>, ini| {
                    archetype
                        .archetype_projectile_base()
                        .owner_safe_time
                        .set(ini.get_float(0))
                },
            )
            .with(
                "requires_ammo",
                |archetype: &Rc<dyn ArchetypeProjectile>, ini| {
                    archetype
                        .archetype_projectile_base()
                        .requires_ammo
                        .set(ini.get_bool(0))
                },
            )
            .with(
                "force_gun_ori",
                |archetype: &Rc<dyn ArchetypeProjectile>, ini| {
                    archetype
                        .archetype_projectile_base()
                        .force_gun_orientation
                        .set(ini.get_bool(0))
                },
            )
            .with(
                "loot_appearance",
                |archetype: &Rc<dyn ArchetypeProjectile>, ini| {
                    *archetype
                        .archetype_projectile_base()
                        .loot_appearance
                        .borrow_mut() = Archetype::equipment().get(id_string(&ini.value()));
                },
            )
    }
    fn fields() -> Rc<IniFields<Rc<dyn ArchetypeProjectile>>> {
        ARCHETYPE_PROJECTILE_FIELDS.with(Clone::clone)
    }
    pub fn new(client_object: Option<&Rc<dyn ArchetypeIClientObject>>) -> Self {
        Self {
            base: ArchetypeEquipmentBase::new(client_object),
            life_time: Cell::new(0.0),
            owner_safe_time: Cell::new(-1.0),
            requires_ammo: Cell::new(false),
            force_gun_orientation: Cell::new(false),
            loot_appearance: RefCell::new(None),
        }
    }
}

pub trait ArchetypeProjectile: ArchetypeEquipment {
    fn archetype_projectile_base(&self) -> &ArchetypeProjectileBase;
    fn archetype_projectile_rc(&self) -> Rc<dyn ArchetypeProjectile>;
    fn copy_from_projectile(&self, other: &Rc<dyn ArchetypeProjectile>) {
        self.copy_from_equipment(&(other.clone() as Rc<dyn ArchetypeEquipment>));
        let base = self.archetype_projectile_base();
        let other_base = other.archetype_projectile_base();
        base.life_time.set(other_base.life_time.get());
        base.owner_safe_time.set(other_base.owner_safe_time.get());
        base.requires_ammo.set(other_base.requires_ammo.get());
        base.force_gun_orientation
            .set(other_base.force_gun_orientation.get());
        copy_cell(&base.loot_appearance, &other_base.loot_appearance);
    }
}

pub fn archetype_projectile_get_class_type<This: ArchetypeProjectile + ?Sized>(
    _this: &This,
) -> ArchetypeClassType {
    ArchetypeClassType::Projectile
}

pub fn archetype_projectile_ead<This: ArchetypeProjectile + ?Sized>(
    this: &This,
    ini: &mut IniReader,
) -> bool {
    archetype_equipment_ead(this, ini)
        || ArchetypeProjectileBase::fields().read(ini, &this.archetype_projectile_rc())
}

pub fn archetype_projectile_edefine<This: ArchetypeProjectile + ?Sized>(
    this: &This,
    other: &Rc<dyn ArchetypeRoot>,
) {
    let other_projectile =
        archetype_as_projectile(other).unwrap_or_else(|| panic!("Specified cast is not valid."));

    archetype_equipment_edefine(this, other);
    let base = this.archetype_projectile_base();
    let other_base = other_projectile.archetype_projectile_base();
    base.life_time.set(other_base.life_time.get());
    base.owner_safe_time.set(other_base.owner_safe_time.get());
    base.requires_ammo.set(other_base.requires_ammo.get());
    base.force_gun_orientation
        .set(other_base.force_gun_orientation.get());
}

pub fn archetype_projectile_get_loot_appearance<This: ArchetypeProjectile + ?Sized>(
    this: &This,
) -> Option<Rc<dyn ArchetypeEquipment>> {
    let loot_appearance = this
        .archetype_projectile_base()
        .loot_appearance
        .borrow()
        .clone();
    match loot_appearance {
        Some(loot_appearance) => Some(loot_appearance),
        None => Some(this.archetype_equipment_rc()),
    }
}

#[derive(Default)]
pub struct ArchetypeMunition {
    pub this: Weak<Self>,
    pub base: ArchetypeProjectileBase,
    pub hull_damage: Cell<f32>,
    pub energy_damage: Cell<f32>,
    pub weapon_type: Cell<IdString>,
    pub motor_id: Cell<IdString>,
    pub seeker: Cell<ArchetypeMunitionSeekerType>,
    pub time_to_lock: Cell<f32>,
    pub seeker_range: Cell<f32>,
    pub seeker_fov_cosine: Cell<f32>,
    pub max_angular_velocity: Cell<f32>,
    pub detonation_distance_squared: Cell<f32>,
    pub hardpoint_type: Cell<HardpointType>,
    pub cruise_disruptor: Cell<bool>,
}

impl ArchetypeMunition {
    pub fn with_beam_archetype<R>(f: impl FnOnce(&RefCell<Option<ArchetypeLease>>) -> R) -> R {
        ARCHETYPE_MUNITION_BEAM_ARCHETYPE.with(f)
    }
    fn initial_fields() -> Rc<IniFields<Rc<ArchetypeMunition>>> {
        IniFields::new()
            .with("damage", |archetype: &Rc<ArchetypeMunition>, ini| {
                archetype.hull_damage.set(ini.get_float(0))
            })
            .with("hull_damage", |archetype: &Rc<ArchetypeMunition>, ini| {
                archetype.hull_damage.set(ini.get_float(0))
            })
            .with("energy_damage", |archetype: &Rc<ArchetypeMunition>, ini| {
                archetype.energy_damage.set(ini.get_float(0))
            })
            .with("weapon_type", |archetype: &Rc<ArchetypeMunition>, ini| {
                archetype.weapon_type.set(id_string(&ini.value()))
            })
            .with("motor", |archetype: &Rc<ArchetypeMunition>, ini| {
                archetype.motor_id.set(id_string(&ini.value()))
            })
            .with("seeker", |archetype: &Rc<ArchetypeMunition>, ini| {
                let value = ini.value();
                if eq_ignore_case("dumb", &value) {
                    archetype.seeker.set(ArchetypeMunitionSeekerType::Dumb);
                } else if eq_ignore_case("lock", &value) {
                    archetype.seeker.set(ArchetypeMunitionSeekerType::Lock);
                } else {
                    archetype.seeker.set(ArchetypeMunitionSeekerType::None);
                }
                archetype.base.base.base.r#type.set(
                    if archetype.seeker.get() != ArchetypeMunitionSeekerType::None {
                        ObjectType::Guided
                    } else {
                        ObjectType::Bullet
                    },
                );
            })
            .with("time_to_lock", |archetype: &Rc<ArchetypeMunition>, ini| {
                archetype.time_to_lock.set(ini.get_float(0))
            })
            .with("seeker_range", |archetype: &Rc<ArchetypeMunition>, ini| {
                archetype.seeker_range.set(ini.get_float(0))
            })
            .with(
                "seeker_fov_deg",
                |archetype: &Rc<ArchetypeMunition>, ini| {
                    archetype.seeker_fov_cosine.set(
                        ((ini.get_float(0) * MathConstants::DEGREES_TO_RADIANS) as f64).cos()
                            as f32,
                    );
                },
            )
            .with(
                "max_angular_velocity",
                |archetype: &Rc<ArchetypeMunition>, ini| {
                    archetype.max_angular_velocity.set(ini.get_float(0))
                },
            )
            .with(
                "detonation_dist",
                |archetype: &Rc<ArchetypeMunition>, ini| {
                    let distance = ini.get_float(0);
                    archetype
                        .detonation_distance_squared
                        .set(distance * distance);
                },
            )
            .with("hp_type", |archetype: &Rc<ArchetypeMunition>, ini| {
                archetype
                    .hardpoint_type
                    .set(Archetype::decode_hardpoint_type(Some(&ini.value())));
                if archetype.hardpoint_type.get() == HardpointType::None {
                    archetype.hardpoint_type.set(HardpointType::Gun);
                }
            })
            .with(
                "cruise_disruptor",
                |archetype: &Rc<ArchetypeMunition>, ini| {
                    archetype.cruise_disruptor.set(ini.get_bool(0))
                },
            )
    }
    fn fields() -> Rc<IniFields<Rc<ArchetypeMunition>>> {
        ARCHETYPE_MUNITION_FIELDS.with(Clone::clone)
    }
    pub fn new(client_object: Option<&Rc<dyn ArchetypeIClientObject>>) -> Rc<Self> {
        let base = ArchetypeProjectileBase::new(client_object);
        base.base.base.r#type.set(ObjectType::Bullet);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            hull_damage: Cell::new(0.0),
            energy_damage: Cell::new(0.0),
            weapon_type: Cell::new(IdString::default()),
            motor_id: Cell::new(IdString::default()),
            seeker: Cell::new(ArchetypeMunitionSeekerType::None),
            time_to_lock: Cell::new(0.0),
            seeker_range: Cell::new(0.0),
            seeker_fov_cosine: Cell::new(1.0),
            max_angular_velocity: Cell::new(100.0),
            detonation_distance_squared: Cell::new(0.0),
            hardpoint_type: Cell::new(HardpointType::Gun),
            cruise_disruptor: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn is_guided(&self) -> bool {
        self.seeker.get() == ArchetypeMunitionSeekerType::Lock
    }
    pub fn copy_from_munition(&self, other: &Rc<ArchetypeMunition>) {
        self.copy_from_projectile(&(other.clone() as Rc<dyn ArchetypeProjectile>));
        self.hull_damage.set(other.hull_damage.get());
        self.energy_damage.set(other.energy_damage.get());
        self.weapon_type.set(other.weapon_type.get());
        self.motor_id.set(other.motor_id.get());
        self.seeker.set(other.seeker.get());
        self.time_to_lock.set(other.time_to_lock.get());
        self.seeker_range.set(other.seeker_range.get());
        self.seeker_fov_cosine.set(other.seeker_fov_cosine.get());
        self.max_angular_velocity
            .set(other.max_angular_velocity.get());
        self.detonation_distance_squared
            .set(other.detonation_distance_squared.get());
        self.hardpoint_type.set(other.hardpoint_type.get());
        self.cruise_disruptor.set(other.cruise_disruptor.get());
    }
    pub fn load_beam_archetype() {
        ARCHETYPE_MUNITION_BEAM_ARCHETYPE.with(|beam| {
            if beam.borrow().is_none() {
                let lease =
                    EngineHost::engine().allocate_archetype(&PartName::from_name("BEAM_ARCH"));
                *beam.borrow_mut() = Some(lease);
            }
        });
    }
    pub fn free_beam_archetype() {
        ARCHETYPE_MUNITION_BEAM_ARCHETYPE.with(|beam| {
            let lease = beam.borrow_mut().take();
            if let Some(mut lease) = lease {
                lease.dispose();
            }
        });
    }
}

impl ArchetypeRoot for ArchetypeMunition {
    fn archetype_root_base(&self) -> &ArchetypeRootBase {
        &self.base.base.base
    }
    fn archetype_root_rc(&self) -> Rc<dyn ArchetypeRoot> {
        self.rc()
    }
    fn get_class_type(&self) -> ArchetypeClassType {
        ArchetypeClassType::Munition
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        archetype_projectile_ead(self, ini) || Self::fields().read(ini, &self.rc())
    }
    fn redefine(&self, other: &Rc<dyn ArchetypeRoot>) {
        let other_munition = archetype_cast::<ArchetypeMunition>(other.clone() as Rc<dyn Any>);

        archetype_projectile_edefine(self, other);
        self.hull_damage.set(other_munition.hull_damage.get());
        self.energy_damage.set(other_munition.energy_damage.get());
        self.weapon_type.set(other_munition.weapon_type.get());
        self.motor_id.set(other_munition.motor_id.get());
        self.time_to_lock.set(other_munition.time_to_lock.get());
        self.seeker_range.set(other_munition.seeker_range.get());
        self.seeker_fov_cosine
            .set(other_munition.seeker_fov_cosine.get());
        self.max_angular_velocity
            .set(other_munition.max_angular_velocity.get());
    }
    fn load(&self) -> bool {
        let base = self.archetype_root_base();
        if base.archetype_file.borrow().value().is_empty() {
            let lease = ARCHETYPE_MUNITION_BEAM_ARCHETYPE.with(|beam| {
                beam.borrow()
                    .as_ref()
                    .map(|beam| EngineHost::engine().lease(beam.archetype()))
            });
            *base.engine_lease.borrow_mut() = lease;
            base.reference_count.set(base.reference_count.get() + 1);
            return true;
        }
        archetype_root_load(self)
    }
    fn free_resources(&self) {
        let base = self.archetype_root_base();
        if !base.archetype_file.borrow().value().is_empty() {
            archetype_root_free_resources(self);
            return;
        }

        if let Some(lease) = base.engine_lease.borrow_mut().as_mut() {
            lease.dispose();
        }
        *base.engine_lease.borrow_mut() = None;
        let client_object = base.client_object.borrow().clone();
        if let Some(client_object) = client_object {
            client_object.free_resources();
        }
    }
}

impl ArchetypeEquipment for ArchetypeMunition {
    fn archetype_equipment_base(&self) -> &ArchetypeEquipmentBase {
        &self.base.base
    }
    fn archetype_equipment_rc(&self) -> Rc<dyn ArchetypeEquipment> {
        self.rc()
    }
    fn get_hardpoint_type(&self) -> HardpointType {
        HardpointType::Ammo
    }
    fn get_loot_appearance(&self) -> Option<Rc<dyn ArchetypeEquipment>> {
        archetype_projectile_get_loot_appearance(self)
    }
}

impl ArchetypeProjectile for ArchetypeMunition {
    fn archetype_projectile_base(&self) -> &ArchetypeProjectileBase {
        &self.base
    }
    fn archetype_projectile_rc(&self) -> Rc<dyn ArchetypeProjectile> {
        self.rc()
    }
}

#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum ArchetypeMunitionSeekerType {
    #[default]
    None = 0,
    Dumb = 1,
    Lock = 2,
}

#[derive(Default)]
pub struct ArchetypeMine {
    pub this: Weak<Self>,
    pub base: ArchetypeProjectileBase,
    pub linear_drag: Cell<f32>,
    pub detonation_distance: Cell<f32>,
    pub seek_distance: Cell<f32>,
    pub acceleration: Cell<f32>,
    pub top_speed: Cell<f32>,
}

impl ArchetypeMine {
    fn initial_fields() -> Rc<IniFields<Rc<ArchetypeMine>>> {
        IniFields::new()
            .with("linear_drag", |archetype: &Rc<ArchetypeMine>, ini| {
                archetype.linear_drag.set(ini.get_float(0))
            })
            .with("detonation_dist", |archetype: &Rc<ArchetypeMine>, ini| {
                archetype.detonation_distance.set(ini.get_float(0))
            })
            .with("seek_dist", |archetype: &Rc<ArchetypeMine>, ini| {
                archetype.seek_distance.set(ini.get_float(0))
            })
            .with("acceleration", |archetype: &Rc<ArchetypeMine>, ini| {
                archetype.acceleration.set(ini.get_float(0))
            })
            .with("top_speed", |archetype: &Rc<ArchetypeMine>, ini| {
                archetype.top_speed.set(ini.get_float(0))
            })
    }
    fn fields() -> Rc<IniFields<Rc<ArchetypeMine>>> {
        ARCHETYPE_MINE_FIELDS.with(Clone::clone)
    }
    pub fn new(client_object: Option<&Rc<dyn ArchetypeIClientObject>>) -> Rc<Self> {
        let base = ArchetypeProjectileBase::new(client_object);
        base.base.base.r#type.set(ObjectType::Mine);
        base.requires_ammo.set(true);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            linear_drag: Cell::new(0.0),
            detonation_distance: Cell::new(0.0),
            seek_distance: Cell::new(0.0),
            acceleration: Cell::new(-1.0),
            top_speed: Cell::new(40.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from_mine(&self, other: &Rc<ArchetypeMine>) {
        self.copy_from_projectile(&(other.clone() as Rc<dyn ArchetypeProjectile>));
        self.linear_drag.set(other.linear_drag.get());
        self.detonation_distance
            .set(other.detonation_distance.get());
        self.seek_distance.set(other.seek_distance.get());
        self.acceleration.set(other.acceleration.get());
        self.top_speed.set(other.top_speed.get());
    }
}

impl ArchetypeRoot for ArchetypeMine {
    fn archetype_root_base(&self) -> &ArchetypeRootBase {
        &self.base.base.base
    }
    fn archetype_root_rc(&self) -> Rc<dyn ArchetypeRoot> {
        self.rc()
    }
    fn get_class_type(&self) -> ArchetypeClassType {
        ArchetypeClassType::Mine
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        archetype_projectile_ead(self, ini) || Self::fields().read(ini, &self.rc())
    }
    fn redefine(&self, other: &Rc<dyn ArchetypeRoot>) {
        let other_mine = archetype_cast::<ArchetypeMine>(other.clone() as Rc<dyn Any>);

        archetype_projectile_edefine(self, other);
        self.linear_drag.set(other_mine.linear_drag.get());
        self.detonation_distance
            .set(other_mine.detonation_distance.get());
        self.seek_distance.set(other_mine.seek_distance.get());
        self.top_speed.set(other_mine.top_speed.get());
        self.acceleration.set(other_mine.acceleration.get());
    }
}

impl ArchetypeEquipment for ArchetypeMine {
    fn archetype_equipment_base(&self) -> &ArchetypeEquipmentBase {
        &self.base.base
    }
    fn archetype_equipment_rc(&self) -> Rc<dyn ArchetypeEquipment> {
        self.rc()
    }
    fn get_hardpoint_type(&self) -> HardpointType {
        HardpointType::Ammo
    }
    fn get_loot_appearance(&self) -> Option<Rc<dyn ArchetypeEquipment>> {
        archetype_projectile_get_loot_appearance(self)
    }
}

impl ArchetypeProjectile for ArchetypeMine {
    fn archetype_projectile_base(&self) -> &ArchetypeProjectileBase {
        &self.base
    }
    fn archetype_projectile_rc(&self) -> Rc<dyn ArchetypeProjectile> {
        self.rc()
    }
}

#[derive(Default)]
pub struct ArchetypeCounterMeasure {
    pub this: Weak<Self>,
    pub base: ArchetypeProjectileBase,
    pub linear_drag: Cell<f32>,
    pub range: Cell<f32>,
    pub diversion_percentage: Cell<i32>,
}

impl ArchetypeCounterMeasure {
    fn initial_fields() -> Rc<IniFields<Rc<ArchetypeCounterMeasure>>> {
        IniFields::new()
            .with(
                "linear_drag",
                |archetype: &Rc<ArchetypeCounterMeasure>, ini| {
                    archetype.linear_drag.set(ini.get_float(0))
                },
            )
            .with("range", |archetype: &Rc<ArchetypeCounterMeasure>, ini| {
                archetype.range.set(ini.get_float(0))
            })
            .with(
                "diversion_pctg",
                |archetype: &Rc<ArchetypeCounterMeasure>, ini| {
                    archetype
                        .diversion_percentage
                        .set(FloatConversion::float_to_int(ini.get_float(0)))
                },
            )
    }
    fn fields() -> Rc<IniFields<Rc<ArchetypeCounterMeasure>>> {
        ARCHETYPE_COUNTER_MEASURE_FIELDS.with(Clone::clone)
    }
    pub fn new(client_object: Option<&Rc<dyn ArchetypeIClientObject>>) -> Rc<Self> {
        let base = ArchetypeProjectileBase::new(client_object);
        base.requires_ammo.set(true);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            linear_drag: Cell::new(0.0),
            range: Cell::new(0.0),
            diversion_percentage: Cell::new(0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from_counter_measure(&self, other: &Rc<ArchetypeCounterMeasure>) {
        self.copy_from_projectile(&(other.clone() as Rc<dyn ArchetypeProjectile>));
        self.linear_drag.set(other.linear_drag.get());
        self.range.set(other.range.get());
        self.diversion_percentage
            .set(other.diversion_percentage.get());
    }
}

impl ArchetypeRoot for ArchetypeCounterMeasure {
    fn archetype_root_base(&self) -> &ArchetypeRootBase {
        &self.base.base.base
    }
    fn archetype_root_rc(&self) -> Rc<dyn ArchetypeRoot> {
        self.rc()
    }
    fn get_class_type(&self) -> ArchetypeClassType {
        ArchetypeClassType::CounterMeasure
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        archetype_projectile_ead(self, ini) || Self::fields().read(ini, &self.rc())
    }
    fn redefine(&self, other: &Rc<dyn ArchetypeRoot>) {
        let other_measure = archetype_cast::<ArchetypeCounterMeasure>(other.clone() as Rc<dyn Any>);

        archetype_projectile_edefine(self, other);
        self.linear_drag.set(other_measure.linear_drag.get());
        self.range.set(other_measure.range.get());
        self.diversion_percentage
            .set(other_measure.diversion_percentage.get());
    }
}

impl ArchetypeEquipment for ArchetypeCounterMeasure {
    fn archetype_equipment_base(&self) -> &ArchetypeEquipmentBase {
        &self.base.base
    }
    fn archetype_equipment_rc(&self) -> Rc<dyn ArchetypeEquipment> {
        self.rc()
    }
    fn get_hardpoint_type(&self) -> HardpointType {
        HardpointType::Ammo
    }
    fn get_loot_appearance(&self) -> Option<Rc<dyn ArchetypeEquipment>> {
        archetype_projectile_get_loot_appearance(self)
    }
}

impl ArchetypeProjectile for ArchetypeCounterMeasure {
    fn archetype_projectile_base(&self) -> &ArchetypeProjectileBase {
        &self.base
    }
    fn archetype_projectile_rc(&self) -> Rc<dyn ArchetypeProjectile> {
        self.rc()
    }
}

#[derive(Default)]
pub struct ArchetypeDamageObjectInfo {
    pub this: Weak<Self>,
    pub hardpoint: RefCell<CacheString>,
    pub archetype_nickname: Cell<IdString>,
}

impl ArchetypeDamageObjectInfo {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            hardpoint: RefCell::new(Default::default()),
            archetype_nickname: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<ArchetypeDamageObjectInfo> {
        let copy = ArchetypeDamageObjectInfo::new();
        *copy.hardpoint.borrow_mut() = self.hardpoint.borrow().clone();
        copy.archetype_nickname.set(self.archetype_nickname.get());
        copy
    }
}

#[derive(Default)]
pub struct ArchetypeDamageObjectInfoList {
    pub this: Weak<Self>,
    pub base: RefCell<Vec<Rc<ArchetypeDamageObjectInfo>>>,
}

impl ArchetypeDamageObjectInfoList {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: Default::default(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn is_valid(&self) -> bool {
        for entry in self.base.borrow().iter() {
            if entry.hardpoint.borrow().value().is_empty()
                || NicknameId::is_null(entry.archetype_nickname.get().id)
            {
                return false;
            }
        }
        true
    }
    pub fn copy_from(&self, other: &Rc<ArchetypeDamageObjectInfoList>) {
        if !std::ptr::eq(self, Rc::as_ptr(other)) {
            let copies: Vec<Rc<ArchetypeDamageObjectInfo>> = other
                .base
                .borrow()
                .iter()
                .map(|entry| ArchetypeDamageObjectInfo::duplicate(entry))
                .collect();
            let mut list = self.base.borrow_mut();
            list.clear();
            list.extend(copies);
        }
    }
    pub fn destruct(&self) {}
    pub fn delete(&self) {
        self.destruct();
    }
}

pub struct ArchetypeCollisionGroup {
    pub this: Weak<Self>,
    pub next: RefCell<Option<Rc<ArchetypeCollisionGroup>>>,
    pub id: Cell<u16>,
    pub part: RefCell<CacheString>,
    pub r#type: Cell<CollisionGroupType>,
    pub hit_points: Cell<i32>,
    pub separable: Cell<bool>,
    pub destroy_parent: Cell<bool>,
    pub root_health_proxy: Cell<bool>,
    pub parent_impulse: Cell<f32>,
    pub child_impulse: Cell<f32>,
    pub mass: Cell<f32>,
    pub has_rotation_inertia: Cell<bool>,
    pub rotation_inertia: Cell<Vector>,
    pub separation_explosion: Cell<IdString>,
    pub debris_type: Cell<IdString>,
    pub explosion_resistance: Cell<f32>,
    pub parent_damage_objects: Rc<ArchetypeDamageObjectInfoList>,
    pub group_damage_objects: Rc<ArchetypeDamageObjectInfoList>,
    pub fuses: Rc<ArchetypeFuseIgnitionList>,
    pub linked_equipment_type: Cell<EquipType>,
    pub linked_equipment_damage: Cell<f32>,
}

impl ArchetypeCollisionGroup {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            next: RefCell::new(None),
            id: Cell::new(SubObjectIds::NONE),
            part: RefCell::new(CacheString::default()),
            r#type: Cell::new(CollisionGroupType::Component),
            hit_points: Cell::new(0),
            separable: Cell::new(false),
            destroy_parent: Cell::new(false),
            root_health_proxy: Cell::new(false),
            parent_impulse: Cell::new(0.0),
            child_impulse: Cell::new(0.0),
            mass: Cell::new(1.0),
            has_rotation_inertia: Cell::new(false),
            rotation_inertia: Cell::new(Vector::default()),
            separation_explosion: Cell::new(IdString::default()),
            debris_type: Cell::new(IdString::default()),
            explosion_resistance: Cell::new(1.0),
            parent_damage_objects: ArchetypeDamageObjectInfoList::new(),
            group_damage_objects: ArchetypeDamageObjectInfoList::new(),
            fuses: ArchetypeFuseIgnitionList::new(),
            linked_equipment_type: Cell::new(EquipType::default()),
            linked_equipment_damage: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<ArchetypeCollisionGroup> {
        let copy = ArchetypeCollisionGroup::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<ArchetypeCollisionGroup>) {
        copy_cell(&self.next, &other.next);
        self.id.set(other.id.get());
        copy_cell(&self.part, &other.part);
        self.r#type.set(other.r#type.get());
        self.hit_points.set(other.hit_points.get());
        self.separable.set(other.separable.get());
        self.destroy_parent.set(other.destroy_parent.get());
        self.root_health_proxy.set(other.root_health_proxy.get());
        self.parent_impulse.set(other.parent_impulse.get());
        self.child_impulse.set(other.child_impulse.get());
        self.mass.set(other.mass.get());
        self.has_rotation_inertia
            .set(other.has_rotation_inertia.get());
        self.rotation_inertia.set(other.rotation_inertia.get());
        self.separation_explosion
            .set(other.separation_explosion.get());
        self.debris_type.set(other.debris_type.get());
        self.explosion_resistance
            .set(other.explosion_resistance.get());
        self.parent_damage_objects
            .copy_from(&other.parent_damage_objects);
        self.group_damage_objects
            .copy_from(&other.group_damage_objects);
        self.fuses.copy_from(&other.fuses);
        self.linked_equipment_type
            .set(other.linked_equipment_type.get());
        self.linked_equipment_damage
            .set(other.linked_equipment_damage.get());
    }
    pub fn destruct(&self) {
        self.group_damage_objects.delete();
        self.parent_damage_objects.delete();
    }
    pub fn delete(&self) {
        self.destruct();
    }
}

#[derive(Default)]
pub struct ArchetypeAsteroid {
    pub this: Weak<Self>,
    pub base: ArchetypeRootBase,
    pub detect_radius: Cell<f32>,
    pub explosion_offset: Cell<f32>,
    pub recharge_time: Cell<f32>,
}

impl ArchetypeAsteroid {
    fn initial_fields() -> Rc<IniFields<Rc<ArchetypeAsteroid>>> {
        IniFields::new()
            .with("detect_radius", |archetype: &Rc<ArchetypeAsteroid>, ini| {
                archetype.detect_radius.set(ini.get_float(0))
            })
            .with(
                "explosion_offset",
                |archetype: &Rc<ArchetypeAsteroid>, ini| {
                    archetype.explosion_offset.set(ini.get_float(0))
                },
            )
            .with("recharge_time", |archetype: &Rc<ArchetypeAsteroid>, ini| {
                archetype.recharge_time.set(ini.get_float(0))
            })
    }
    fn fields() -> Rc<IniFields<Rc<ArchetypeAsteroid>>> {
        ARCHETYPE_ASTEROID_FIELDS.with(Clone::clone)
    }
    pub fn new(client_object: Option<&Rc<dyn ArchetypeIClientObject>>) -> Rc<Self> {
        let base = ArchetypeRootBase::new(client_object.cloned());
        base.r#type.set(ObjectType::Asteroid);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            detect_radius: Cell::new(25.0),
            explosion_offset: Cell::new(0.0),
            recharge_time: Cell::new(1000.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<ArchetypeAsteroid> {
        let copy = ArchetypeAsteroid::new(None);
        copy.copy_from_asteroid(&self.rc());
        copy
    }
    pub fn copy_from_asteroid(&self, other: &Rc<ArchetypeAsteroid>) {
        self.copy_from(&(other.clone() as Rc<dyn ArchetypeRoot>));
        self.detect_radius.set(other.detect_radius.get());
        self.explosion_offset.set(other.explosion_offset.get());
        self.recharge_time.set(other.recharge_time.get());
    }
}

impl ArchetypeRoot for ArchetypeAsteroid {
    fn archetype_root_base(&self) -> &ArchetypeRootBase {
        &self.base
    }
    fn archetype_root_rc(&self) -> Rc<dyn ArchetypeRoot> {
        self.rc()
    }
    fn get_class_type(&self) -> ArchetypeClassType {
        ArchetypeClassType::Asteroid
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        archetype_root_ead(self, ini) || Self::fields().read(ini, &self.rc())
    }
}

#[derive(Default)]
pub struct ArchetypeDynamicAsteroid {
    pub this: Weak<Self>,
    pub base: ArchetypeRootBase,
}

impl ArchetypeDynamicAsteroid {
    pub fn new(client_object: Option<&Rc<dyn ArchetypeIClientObject>>) -> Rc<Self> {
        let base = ArchetypeRootBase::new(client_object.cloned());
        base.r#type.set(ObjectType::DynamicAsteroid);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ArchetypeRoot for ArchetypeDynamicAsteroid {
    fn archetype_root_base(&self) -> &ArchetypeRootBase {
        &self.base
    }
    fn archetype_root_rc(&self) -> Rc<dyn ArchetypeRoot> {
        self.rc()
    }
    fn get_class_type(&self) -> ArchetypeClassType {
        ArchetypeClassType::DynamicAsteroid
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        archetype_root_ead(self, ini)
    }
}

#[derive(Default)]
pub struct ArchetypeMotorData {
    pub this: Weak<Self>,
    pub nickname: Cell<IdString>,
    pub delay: Cell<f32>,
    pub acceleration: Cell<f32>,
    pub lifetime: Cell<f32>,
}

impl ArchetypeMotorData {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            nickname: Cell::new(IdString::default()),
            delay: Cell::new(0.0),
            acceleration: Cell::new(15.0),
            lifetime: Cell::new(1.5),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn read(&self, ini: &mut IniReader) {
        if ini.is_value("nickname") {
            self.nickname.set(id_string(&ini.value()));
        } else if ini.is_value("accel") {
            self.acceleration.set(ini.get_float(0));
        } else if ini.is_value("lifetime") {
            self.lifetime.set(ini.get_float(0));
        } else if ini.is_value("delay") {
            self.delay.set(ini.get_float(0));
        }
    }
    pub fn redefine(&self, other: &Rc<ArchetypeMotorData>) {
        self.acceleration.set(other.acceleration.get());
        self.lifetime.set(other.lifetime.get());
        self.delay.set(other.delay.get());
    }
}

#[derive(Default)]
pub struct ArchetypeExplosion {
    pub this: Weak<Self>,
    pub id: Cell<IdString>,
    pub radius: Cell<f32>,
    pub impulse: Cell<f32>,
    pub hull_damage: Cell<f32>,
    pub energy_damage: Cell<f32>,
    pub process: Cell<ExplosionProcess>,
    pub lifetime_min: Cell<f32>,
    pub lifetime_max: Cell<f32>,
    pub effects: RefCell<Vec<Rc<ArchetypeExplosionEffect>>>,
    pub child_piece_count: Cell<i32>,
    pub debris_impulse: Cell<f32>,
    pub innards_debris_start_time: Cell<f32>,
    pub innards_debris_count: Cell<f32>,
    pub innards_debris_radius: Cell<f32>,
    pub innards_debris_objects: RefCell<Vec<IdString>>,
    pub debris_types: RefCell<Vec<Rc<ArchetypeExplosionDebris>>>,
}

impl ArchetypeExplosion {
    pub fn with_process_names<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<ArchetypeNameValue<ExplosionProcess>>>>) -> R,
    ) -> R {
        ARCHETYPE_EXPLOSION_PROCESS_NAMES.with(f)
    }
    fn initial_process_names() -> Vec<Rc<ArchetypeNameValue<ExplosionProcess>>> {
        vec![
            ArchetypeNameValue::new_value(Some("none"), ExplosionProcess::None),
            ArchetypeNameValue::new_value(Some("shatter"), ExplosionProcess::Shatter),
            ArchetypeNameValue::new_value(Some("disappear"), ExplosionProcess::Disappear),
        ]
    }
    pub fn new(nickname: IdString) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            id: Cell::new(nickname),
            radius: Cell::new(0.0),
            impulse: Cell::new(0.0),
            hull_damage: Cell::new(0.0),
            energy_damage: Cell::new(0.0),
            process: Cell::new(ExplosionProcess::Disappear),
            lifetime_min: Cell::new(0.0),
            lifetime_max: Cell::new(10000.0),
            effects: RefCell::new(Vec::new()),
            child_piece_count: Cell::new(0),
            debris_impulse: Cell::new(5.0),
            innards_debris_start_time: Cell::new(-1.0),
            innards_debris_count: Cell::new(0.0),
            innards_debris_radius: Cell::new(0.0),
            innards_debris_objects: RefCell::new(Vec::new()),
            debris_types: RefCell::new(Vec::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn read(&self, ini: &mut IniReader) {
        if ini.is_value("radius") {
            self.radius.set(ini.get_number(0) as f32);
        } else if ini.is_value("impulse") {
            self.impulse.set(ini.get_number(0) as f32);
        } else if ini.is_value("hull_damage") {
            self.hull_damage.set(ini.get_number(0) as f32);
        } else if ini.is_value("energy_damage") {
            self.energy_damage.set(ini.get_number(0) as f32);
        } else if ini.is_value("lifetime") {
            self.lifetime_min.set(ini.get_number(0) as f32);
            self.lifetime_max.set(if ini.is_empty(1) {
                self.lifetime_min.get()
            } else {
                ini.get_number(1) as f32
            });
        } else if ini.is_value("effect") {
            let effect_id = id_string(&ini.get_string(0));
            let time = if ini.is_empty(1) {
                -1.0
            } else {
                ini.get_number(1) as f32
            };
            let effect = Rc::new_cyclic(|this| ArchetypeExplosionEffect {
                this: this.clone(),
                effect_id,
                time,
            });
            self.effects.borrow_mut().push(effect);
        } else if ini.is_value("process") {
            let mut process = self.process.get();
            Self::with_process_names(|names| {
                Archetype::find_name(&names.borrow(), Some(&ini.value()), &mut process)
            });
            self.process.set(process);
        } else if ini.is_value("debris_type") {
            let r#type = id_string(&ini.get_string(0));
            let entry = Rc::new_cyclic(|this| ArchetypeExplosionDebris {
                this: this.clone(),
                r#type,
                count: Cell::new(0.0),
            });
            if !ini.is_empty(1) {
                entry.count.set(ini.get_int(1) as f32);
            }
            self.debris_types.borrow_mut().push(entry);
        } else if ini.is_value("num_child_pieces") {
            self.child_piece_count
                .set(FloatConversion::double_to_int(ini.get_number(0)));
        } else if ini.is_value("debris_impulse") {
            self.debris_impulse.set(ini.get_number(0) as f32);
        } else if ini.is_value("innards_debris_object") {
            self.innards_debris_objects
                .borrow_mut()
                .push(id_string(&ini.value()));
        } else if ini.is_value("innards_debris_radius") {
            self.innards_debris_radius.set(ini.get_number(0) as f32);
        } else if ini.is_value("innards_debris_start_time") {
            self.innards_debris_start_time.set(ini.get_number(0) as f32);
        } else if ini.is_value("innards_debris_num") {
            self.innards_debris_count.set(ini.get_number(0) as f32);
        }
    }
    pub fn reset(&self) {
        self.radius.set(0.0);
        self.impulse.set(0.0);
        self.hull_damage.set(0.0);
        self.energy_damage.set(0.0);
        self.lifetime_min.set(0.0);
        self.lifetime_max.set(10000.0);
        self.process.set(ExplosionProcess::Disappear);
        self.debris_impulse.set(5.0);
        self.child_piece_count.set(0);
        self.innards_debris_start_time.set(-1.0);
        self.innards_debris_count.set(0.0);
        self.innards_debris_radius.set(0.0);
        self.effects.borrow_mut().clear();
        self.innards_debris_objects.borrow_mut().clear();
        self.debris_types.borrow_mut().clear();
    }
}

#[derive(Default)]
pub struct ArchetypeExplosionEffect {
    pub this: Weak<Self>,
    pub effect_id: IdString,
    pub time: f32,
}

impl ArchetypeExplosionEffect {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            effect_id: Default::default(),
            time: Default::default(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

#[derive(Default)]
pub struct ArchetypeExplosionDebris {
    pub this: Weak<Self>,
    pub r#type: IdString,
    pub count: Cell<f32>,
}

impl ArchetypeExplosionDebris {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            r#type: Default::default(),
            count: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub struct ArchetypeNameValue<T> {
    pub this: Weak<Self>,
    pub name: Option<String>,
    pub value: T,
}

impl<T: Default + 'static> ArchetypeNameValue<T> {
    pub fn new() -> Rc<Self> {
        Self::new_value(None, T::default())
    }
}

impl<T: 'static> ArchetypeNameValue<T> {
    pub fn new_value(name: Option<&str>, value: T) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            name: name.map(str::to_string),
            value,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn name(&self) -> Option<String> {
        self.name.clone()
    }
}

impl<T: Clone + 'static> ArchetypeNameValue<T> {
    pub fn value(&self) -> T {
        self.value.clone()
    }
}

pub trait ArchetypeDatabaseEntry {
    fn database_root(entry: &Rc<Self>) -> Rc<dyn ArchetypeRoot>;
}

impl ArchetypeDatabaseEntry for dyn ArchetypeRoot {
    fn database_root(entry: &Rc<Self>) -> Rc<dyn ArchetypeRoot> {
        entry.clone()
    }
}

impl ArchetypeDatabaseEntry for dyn ArchetypeEquipment {
    fn database_root(entry: &Rc<Self>) -> Rc<dyn ArchetypeRoot> {
        entry.clone() as Rc<dyn ArchetypeRoot>
    }
}

impl ArchetypeDatabaseEntry for ArchetypeShip {
    fn database_root(entry: &Rc<Self>) -> Rc<dyn ArchetypeRoot> {
        entry.clone()
    }
}

impl ArchetypeDatabaseEntry for ArchetypeSolar {
    fn database_root(entry: &Rc<Self>) -> Rc<dyn ArchetypeRoot> {
        entry.clone()
    }
}

impl ArchetypeDatabaseEntry for ArchetypeAsteroid {
    fn database_root(entry: &Rc<Self>) -> Rc<dyn ArchetypeRoot> {
        entry.clone()
    }
}

impl ArchetypeDatabaseEntry for ArchetypeDynamicAsteroid {
    fn database_root(entry: &Rc<Self>) -> Rc<dyn ArchetypeRoot> {
        entry.clone()
    }
}

#[derive(Default)]
pub struct ArchetypeArchetypeDatabase<T: ?Sized> {
    pub this: Weak<Self>,
    pub map: RefCell<BTreeMap<ArchetypeId, Rc<T>>>,
}

impl<T: ?Sized + 'static> ArchetypeArchetypeDatabase<T> {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            map: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_id_report(&self, id: ArchetypeId, report: bool) -> Option<Rc<T>> {
        let archetype = self.map.borrow().get(&id).cloned();
        if archetype.is_none() && report {
            Log::error(&format!("ArchetypeDatabase.Get({id}) failed"));
        }
        archetype
    }
    pub fn get(&self, name: IdString) -> Option<Rc<T>> {
        let id = ArchetypeId::new(name.get_id());
        let archetype = self.map.borrow().get(&id).cloned();
        if archetype.is_none() {
            Log::error(&format!(
                "ArchetypeDatabase.Get({}) failed. ID={id}",
                name.get_string()
            ));
        }
        archetype
    }
    pub fn require(&self, name: IdString) -> Rc<T> {
        self.get(name)
            .expect("The database has no archetype of the name.")
    }
    pub fn count(&self) -> u32 {
        self.map.borrow().len() as u32
    }
    pub fn add(&self, archetype: &Rc<T>, name: IdString, kind: Option<&str>) -> bool {
        let id = ArchetypeId::new(name.id);
        if id == ArchetypeId::none() {
            Log::error(&format!(
                "Loaded '{}' has no nickname .. not adding to database.",
                kind.unwrap_or("")
            ));
            return false;
        }
        {
            let mut map = self.map.borrow_mut();
            if map.contains_key(&id) {
                return false;
            }
            map.insert(id, archetype.clone());
        }
        if !ARCHETYPE_LARGE_TO_SMALL.with(|map| map.borrow().contains_key(&id)) {
            let count = ARCHETYPE_SMALL_TO_LARGE.with(|list| {
                let mut list = list.borrow_mut();
                list.push(id);
                list.len()
            });
            ARCHETYPE_LARGE_TO_SMALL.with(|map| map.borrow_mut().insert(id, count as u16));
        }
        true
    }
}

impl<T: ArchetypeDatabaseEntry + ?Sized + 'static> ArchetypeArchetypeDatabase<T> {
    pub fn enumerate(&self, enumerator: &Rc<dyn ArchetypeIArchetypeEnumerator>) {
        let archetypes: Vec<Rc<T>> = self.map.borrow().values().cloned().collect();
        for archetype in &archetypes {
            if !enumerator.enumerate(&T::database_root(archetype)) {
                break;
            }
        }
    }
}

pub type ArchetypeEquipmentConstructor =
    fn(Option<&Rc<dyn ArchetypeIClientObject>>) -> Rc<dyn ArchetypeEquipment>;
pub type ArchetypeEquipmentFactory =
    Rc<dyn Fn(Option<&Rc<dyn ArchetypeIClientObject>>) -> Rc<dyn ArchetypeEquipment>>;

pub struct ArchetypeEquipmentSection {
    pub this: Weak<Self>,
    pub header: Option<String>,
    pub r#type: ArchetypeClassType,
    pub create: ArchetypeEquipmentFactory,
}

impl ArchetypeEquipmentSection {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| {
            Self {
            this: this.clone(),
            header: None,
            r#type: ArchetypeClassType::default(),
            create: Rc::new(|_client_object: Option<&Rc<dyn ArchetypeIClientObject>>| -> Rc<dyn ArchetypeEquipment> { panic!("The equipment section has no create function.") }),
        }
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
