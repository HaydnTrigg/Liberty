use crate::common::IdString;
use crate::common::NicknameId;
use liberty_files::ini::IniReader;
use liberty_platform::Log;
use std::cell::RefCell;
use std::collections::BTreeMap;

thread_local! {
    static WEAPON_MODIFIER_DATABASE_WEAPON_MODIFIERS: RefCell<BTreeMap<u32, BTreeMap<u32, f32>>> = RefCell::new(Default::default());
}

pub struct WeaponModifierDatabase;

impl WeaponModifierDatabase {
    pub fn with_weapon_modifiers<R>(
        f: impl FnOnce(&RefCell<BTreeMap<u32, BTreeMap<u32, f32>>>) -> R,
    ) -> R {
        WEAPON_MODIFIER_DATABASE_WEAPON_MODIFIERS.with(f)
    }
    pub fn load(file_name: &str) {
        let mut ini = IniReader::new();
        if !ini.open(file_name) {
            Log::error(&format!("Failed to open WeaponMod file {file_name}."));
            return;
        }

        while ini.read_header() {
            if !ini.is_header("WeaponType") {
                continue;
            }
            let mut modifiers: Option<u32> = None;
            while ini.read_value() {
                if ini.is_value("nickname") {
                    let weapon = NicknameId::create(Some(&ini.value()));
                    WEAPON_MODIFIER_DATABASE_WEAPON_MODIFIERS.with(|map| {
                        map.borrow_mut().entry(weapon).or_default();
                    });
                    modifiers = Some(weapon);
                } else if ini.is_value("shield_mod") && modifiers.is_some() {
                    let weapon = modifiers.unwrap_or_default();
                    let shield = NicknameId::create(Some(&ini.get_string(0)));
                    let modifier = ini.get_float(1);
                    WEAPON_MODIFIER_DATABASE_WEAPON_MODIFIERS.with(|map| {
                        map.borrow_mut()
                            .entry(weapon)
                            .or_default()
                            .entry(shield)
                            .or_insert(modifier);
                    });
                }
            }
        }
    }
    pub fn destroy() {
        WEAPON_MODIFIER_DATABASE_WEAPON_MODIFIERS.with(|map| map.borrow_mut().clear());
    }
    pub fn get_modifier(weapon_type: IdString, shield_type: IdString) -> f32 {
        WEAPON_MODIFIER_DATABASE_WEAPON_MODIFIERS.with(|map| {
            map.borrow()
                .get(&weapon_type.id)
                .and_then(|modifiers| modifiers.get(&shield_type.id).copied())
                .unwrap_or(1.0)
        })
    }
    pub fn census_weapon_modifiers() -> BTreeMap<u32, BTreeMap<u32, f32>> {
        WEAPON_MODIFIER_DATABASE_WEAPON_MODIFIERS.with(|map| map.borrow().clone())
    }
}
