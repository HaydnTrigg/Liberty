use crate::flight::EffectLodType;
use crate::flight::EffectSystem;
use crate::flight::EffectType;
use crate::flight::EffectTypeInfo;
use liberty_files::ini::IniReader;
use liberty_game::common::CensusScope;
use liberty_game::common::CensusWriter;
use liberty_platform::Log;
use liberty_platform::eq_ignore_case;
use std::cell::RefCell;
use std::rc::Rc;

thread_local! {
    static EFFECT_TYPES_TYPES: RefCell<Vec<Rc<EffectTypeInfo>>> = RefCell::new(vec![
        EffectTypeInfo::new_values("EFT_NONE", 0.0, 0.0, EffectLodType::None, 10.0, false, false, 15.0, [100.0, 500.0]),
        EffectTypeInfo::new_values("EFT_EXPLOSION_SMALL", 1.0, 0.5, EffectLodType::Small, 10.0, false, false, 15.0, [100.0, 500.0]),
        EffectTypeInfo::new_values("EFT_EXPLOSION_MEDIUM", 1.0, 0.5, EffectLodType::Medium, 50.0, true, true, 15.0, [100.0, 500.0]),
        EffectTypeInfo::new_values("EFT_EXPLOSION_LARGE", 1.0, 0.5, EffectLodType::Large, 100.0, true, true, 15.0, [100.0, 500.0]),
        EffectTypeInfo::new_values("EFT_EXPLOSION_DEBRIS", 0.0, 0.0, EffectLodType::Small, 10.0, false, false, 15.0, [100.0, 500.0]),
        EffectTypeInfo::new_values("EFT_EXPLOSION_SHIP", 1.0, 0.5, EffectLodType::Medium, 50.0, false, false, 15.0, [100.0, 500.0]),
        EffectTypeInfo::new_values("EFT_EXPLOSION_MISSILE", 0.0, 0.0, EffectLodType::SmallDistant, 7.5, false, false, 15.0, [100.0, 500.0]),
        EffectTypeInfo::new_values("EFT_EXPLOSION_MINE", 0.0, 0.0, EffectLodType::SmallDistant, 7.5, false, false, 15.0, [100.0, 500.0]),
        EffectTypeInfo::new_values("EFT_MUZZLE_FLASH", 0.0, 0.0, EffectLodType::SmallDistant, 5.0, false, false, 15.0, [100.0, 500.0]),
        EffectTypeInfo::new_values("EFT_MUZZLE_LARGE_FLASH", 1.0, 0.5, EffectLodType::SmallDistant, 7.5, false, false, 15.0, [100.0, 500.0]),
        EffectTypeInfo::new_values("EFT_MISSILE_DRIVE", 0.5, 0.5, EffectLodType::Weapon, 100.0, true, false, -1.0, [100.0, 500.0]),
        EffectTypeInfo::new_values("EFT_WEAPON_PROJ", 1.0, 0.5, EffectLodType::Weapon, 15.0, true, false, -1.0, [100.0, 500.0]),
        EffectTypeInfo::new_values("EFT_WEAPON_LARGE_PROJ", 1.0, 0.5, EffectLodType::Large, 50.0, true, false, -1.0, [100.0, 500.0]),
        EffectTypeInfo::new_values("EFT_WEAPON_IMPACT", 0.5, 0.5, EffectLodType::SmallDistant, 7.5, false, false, 15.0, [100.0, 500.0]),
        EffectTypeInfo::new_values("EFT_WEAPON_LARGE_IMPACT", 1.0, 0.5, EffectLodType::Medium, 20.0, false, false, 15.0, [100.0, 500.0]),
        EffectTypeInfo::new_values("EFT_WEAPON_COUNTER_MEASURE", 1.0, 0.5, EffectLodType::SmallDistant, 7.5, false, false, 15.0, [100.0, 500.0]),
        EffectTypeInfo::new_values("EFT_WEAPON_MINE", 1.0, 0.5, EffectLodType::Medium, 20.0, false, false, 15.0, [100.0, 500.0]),
        EffectTypeInfo::new_values("EFT_DAMAGE_HULL", 0.5, 0.5, EffectLodType::SmallDistant, 7.5, false, false, 15.0, [100.0, 500.0]),
        EffectTypeInfo::new_values("EFT_DAMAGE_LARGE_SHIELD", 1.0, 0.5, EffectLodType::Large, 100.0, false, false, 15.0, [100.0, 500.0]),
        EffectTypeInfo::new_values("EFT_DAMAGE_SHIELD", 0.5, 0.5, EffectLodType::Small, 5.0, false, false, 15.0, [100.0, 500.0]),
        EffectTypeInfo::new_values("EFT_DAMAGE_CRUISE", 0.5, 0.5, EffectLodType::SmallDistant, 7.5, false, false, 15.0, [100.0, 500.0]),
        EffectTypeInfo::new_values("EFT_DAMAGE_SMOKE", 0.5, 0.5, EffectLodType::Medium, 20.0, true, false, -1.0, [100.0, 500.0]),
        EffectTypeInfo::new_values("EFT_DAMAGE_LARGE_SMOKE", 0.5, 0.5, EffectLodType::Large, 20.0, true, false, -1.0, [100.0, 500.0]),
        EffectTypeInfo::new_values("EFT_DEBRIS_TRAIL", 0.5, 0.5, EffectLodType::Small, 5.0, true, false, -1.0, [100.0, 500.0]),
        EffectTypeInfo::new_values("EFT_ENGINE_CONTRAIL", 0.0, 0.0, EffectLodType::Small, 5.0, true, true, -1.0, [100.0, 500.0]),
        EffectTypeInfo::new_values("EFT_ENGINE_TRAIL", 1.0, 0.5, EffectLodType::Trail, 100.0, true, true, -1.0, [100.0, 500.0]),
        EffectTypeInfo::new_values("EFT_ENGINE_LARGE_TRAIL", 1.0, 0.5, EffectLodType::Trail, 100.0, true, true, -1.0, [500.0, 2000.0]),
        EffectTypeInfo::new_values("EFT_ENGINE_FIRE", 0.5, 0.5, EffectLodType::SmallDistant, 7.5, true, false, -1.0, [100.0, 500.0]),
        EffectTypeInfo::new_values("EFT_ENGINE_LARGE_FIRE", 0.5, 0.5, EffectLodType::SmallDistant, 25.0, true, false, -1.0, [250.0, 1000.0]),
        EffectTypeInfo::new_values("EFT_ENGINE_THRUSTER", 0.0, 0.0, EffectLodType::SmallDistant, 7.5, true, false, -1.0, [100.0, 500.0]),
        EffectTypeInfo::new_values("EFT_EQUIP_CLOAK", 1.0, 0.5, EffectLodType::Small, 5.0, false, false, -1.0, [100.0, 500.0]),
        EffectTypeInfo::new_values("EFT_EQUIP_LARGE_CLOAK", 1.0, 0.5, EffectLodType::Medium, 100.0, false, false, -1.0, [500.0, 1500.0]),
        EffectTypeInfo::new_values("EFT_EQUIP_ATTACHED", 1.0, 0.5, EffectLodType::Large, 100.0, true, false, -1.0, [100.0, 500.0]),
        EffectTypeInfo::new_values("EFT_EQUIP_ATTACHED_LARGE", 1.0, 0.5, EffectLodType::Large, 500.0, true, false, -1.0, [1000.0, 5000.0]),
        EffectTypeInfo::new_values("EFT_EQUIP_ATTACHED_INSANELY_LARGE", 1.0, 0.5, EffectLodType::Large, 500.0, true, false, -1.0, [1000.0, 5000.0]),
        EffectTypeInfo::new_values("EFT_MISC_DUST", 0.5, 0.5, EffectLodType::None, 500.0, true, true, -1.0, [100.0, 500.0]),
        EffectTypeInfo::new_values("EFT_MOTION_DUST", 1.0, 1.0, EffectLodType::None, 500.0, true, true, -1.0, [100.0, 500.0]),
        EffectTypeInfo::new_values("EFT_JUMP_EFFECTS", 1.0, 0.5, EffectLodType::None, 0.0, true, true, -1.0, [100.0, 500.0]),
        EffectTypeInfo::new_values("EFT_JUMP_GATE_EFFECTS", 1.0, 0.5, EffectLodType::None, 0.0, true, true, -1.0, [1000.0, 2500.0]),
        EffectTypeInfo::new_values("EFT_LANE_ACTIVE", 0.5, 0.5, EffectLodType::None, 50.0, true, false, -1.0, [100.0, 500.0]),
        EffectTypeInfo::new_values("EFT_LANE_TUBE", 1.0, 0.5, EffectLodType::None, 50.0, true, false, -1.0, [100.0, 500.0]),
        EffectTypeInfo::new_values("EFT_LANE_SHIP", 0.5, 0.5, EffectLodType::Medium, 50.0, false, false, 15.0, [100.0, 500.0]),
        EffectTypeInfo::new_values("EFT_LANE_SHIP_TRAVEL", 0.5, 0.5, EffectLodType::Medium, 50.0, true, false, -1.0, [100.0, 500.0]),
        EffectTypeInfo::new_values("EFT_CUSTOM_EFFECTS", 0.0, 0.0, EffectLodType::Large, -1.0, false, false, 15.0, [100.0, 500.0]),
        EffectTypeInfo::new_values("EFT_CODE_PROJ_EFFECT", 1.0, 0.5, EffectLodType::Weapon, 15.0, true, false, -1.0, [100.0, 500.0]),
        EffectTypeInfo::new_values("EFT_TRACTORBEAM", 1.0, 1.0, EffectLodType::None, -1.0, true, true, -1.0, [100.0, 500.0]),
        EffectTypeInfo::new_values("EFT_FLASHLIGHT", 1.0, 1.0, EffectLodType::None, -1.0, true, false, -1.0, [100.0, 500.0]),
        EffectTypeInfo::new_values("EFT_NUMTYPES", 0.0, 0.0, EffectLodType::None, 10.0, false, false, 15.0, [100.0, 500.0]),
    ]);
    static EFFECT_TYPES_LOD_TYPE_NAMES: RefCell<Vec<Option<String>>> = RefCell::new(["EFT_LOD_NONE", "EFT_LOD_TRAIL", "EFT_LOD_WEAPON", "EFT_LOD_SMALL", "EFT_LOD_MEDIUM", "EFT_LOD_LARGE", "EFT_LOD_SMALL_DISTANT", "EFT_LOD_NUM_TYPES"].into_iter().map(|name| Some(name.to_string())).collect());
}

pub struct EffectTypes;

impl EffectTypes {
    pub fn with_types<R>(f: impl FnOnce(&RefCell<Vec<Rc<EffectTypeInfo>>>) -> R) -> R {
        EFFECT_TYPES_TYPES.with(f)
    }
    pub fn with_lod_type_names<R>(f: impl FnOnce(&RefCell<Vec<Option<String>>>) -> R) -> R {
        EFFECT_TYPES_LOD_TYPE_NAMES.with(f)
    }
    pub fn from_name(name: Option<&str>) -> EffectType {
        EffectType::ALL
            .into_iter()
            .take_while(|r#type| *r#type < EffectType::Unknown)
            .find(|r#type| {
                Self::with_types(|types| {
                    types.borrow()[*r#type as usize].nickname.as_deref() == name
                })
            })
            .unwrap_or(EffectType::Unknown)
    }
    pub fn get(r#type: EffectType) -> Option<Rc<EffectTypeInfo>> {
        Self::with_types(|types| Some(types.borrow()[r#type as usize].clone()))
    }
    pub fn require(r#type: EffectType) -> Rc<EffectTypeInfo> {
        Self::get(r#type).expect("The effect type has no settings.")
    }
    pub fn is_enabled(r#type: EffectType) -> bool {
        Self::require(r#type).priority.get() >= EffectSystem::minimum_priority()
    }
    pub fn read(ini: &mut IniReader) {
        let mut effect_type: Option<Rc<EffectTypeInfo>> = None;
        while ini.read_value() {
            if ini.is_value("nickname") {
                let r#type = Self::from_name(Some(&ini.value()));
                if r#type == EffectType::Unknown {
                    Log::warning("EffectTypes: unknown type");
                } else {
                    effect_type = Self::get(r#type);
                }
            } else if let Some(effect_type) = &effect_type {
                let nickname = effect_type.nickname.as_deref().unwrap_or("");
                if ini.is_value("priority") {
                    effect_type.priority.set(ini.get_float(0));
                } else if ini.is_value("generic_priority") {
                    effect_type.generic_priority.set(ini.get_float(0));
                } else if ini.is_value("lod_type") {
                    let value = ini.value();
                    for lod in [
                        EffectLodType::Trail,
                        EffectLodType::Weapon,
                        EffectLodType::Small,
                        EffectLodType::Medium,
                        EffectLodType::Large,
                        EffectLodType::SmallDistant,
                    ] {
                        if Self::with_lod_type_names(|names| {
                            names.borrow()[lod as usize]
                                .as_deref()
                                .is_some_and(|name| eq_ignore_case(&value, name))
                        }) {
                            effect_type.lod_type.set(lod);
                            break;
                        }
                    }
                } else if ini.is_value("radius") {
                    let mut radius = ini.get_float(0);
                    if radius < 0.0 {
                        Log::error(&format!("effect type ({nickname}) has negative radius"));
                        radius = 1.0;
                    }
                    effect_type.radius.set(radius);
                } else if ini.is_value("visibility") {
                    effect_type
                        .exist_offscreen
                        .set(eq_ignore_case(&ini.value(), "EXIST_OFFSCREEN"));
                } else if ini.is_value("update") {
                    effect_type
                        .update_offscreen
                        .set(eq_ignore_case(&ini.value(), "UPDATE_OFFSCREEN"));
                } else if ini.is_value("run_time") {
                    effect_type.run_time.set(ini.get_float(0));
                } else if ini.is_value("fps") {
                } else if ini.is_value("pbubble") {
                    let mut range = effect_type.draw_distance_range.borrow_mut();
                    range[0] = ini.get_float(0);
                    range[1] = ini.get_float(1);
                    if range[1] < range[0] {
                        Log::warning("pbubble ranges backwards");
                    }
                } else {
                    Log::error(&format!(
                        "EffectType ({nickname}) has unknown parameter ({})",
                        ini.file_name()
                    ));
                }
            }
        }
    }
    pub fn write_census(census: &Rc<CensusWriter>) {
        census.section(Some("client.effect_type"));
        let types = Self::with_types(|types| types.borrow().clone());
        for (r#type, effect_type) in types.iter().enumerate().take(EffectType::Unknown as usize) {
            let _scope = CensusScope::new(census.clone(), &format!("effect_type[{}]", r#type));
            census.text(Some("nickname"), effect_type.nickname.as_deref());
            census.real(Some("priority"), effect_type.priority.get());
            census.real(Some("generic_priority"), effect_type.generic_priority.get());
            census.integer(Some("lod_type"), effect_type.lod_type.get() as i64);
            census.real(Some("radius"), effect_type.radius.get());
            census.flag(Some("exist_offscreen"), effect_type.exist_offscreen.get());
            census.flag(Some("update_offscreen"), effect_type.update_offscreen.get());
            census.real(Some("run_time"), effect_type.run_time.get());
            census.real(
                Some("pbubble[0]"),
                effect_type.draw_distance_range.borrow()[0],
            );
            census.real(
                Some("pbubble[1]"),
                effect_type.draw_distance_range.borrow()[1],
            );
        }
        let _count_scope = CensusScope::new(census.clone(), "effect_type");
        census.integer(Some("count"), EffectType::Unknown as i64);
    }
}
