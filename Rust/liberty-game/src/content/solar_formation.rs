use crate::common::Archetype;
use crate::common::ArchetypeNameValue;
use crate::common::IdString;
use crate::content::ContentModule;
use crate::content::SolarFormationEntry;
use crate::content::SolarFormationType;
use crate::content::SolarKind;
use crate::content::VectorSet;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Quaternion;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static SOLAR_FORMATION_FORMATION_TYPES: RefCell<Vec<Rc<ArchetypeNameValue<SolarFormationType>>>> = RefCell::new(vec![
        ArchetypeNameValue::new_value(Some("big_solar_formation"), SolarFormationType::BigSolar),
        ArchetypeNameValue::new_value(Some("battle_background_formation"), SolarFormationType::BattleBackground),
        ArchetypeNameValue::new_value(Some("defensive_outpost_formation"), SolarFormationType::DefensiveOutpost),
        ArchetypeNameValue::new_value(Some("loot_group_formation"), SolarFormationType::LootGroup),
    ]);
    static SOLAR_FORMATION_SOLAR_KINDS: RefCell<Vec<Rc<ArchetypeNameValue<SolarKind>>>> = RefCell::new(vec![
        ArchetypeNameValue::new_value(Some("big_solar"), SolarKind::Big),
        ArchetypeNameValue::new_value(Some("defensive_solar"), SolarKind::Defensive),
        ArchetypeNameValue::new_value(Some("killable_neutral"), SolarKind::KillableNeutral),
        ArchetypeNameValue::new_value(Some("background_solar"), SolarKind::Background),
    ]);
}

#[derive(Default)]
pub struct SolarFormation {
    pub this: Weak<Self>,
    pub nickname: Cell<IdString>,
    pub r#type: Cell<SolarFormationType>,
    pub entries: RefCell<Vec<Rc<SolarFormationEntry>>>,
}

impl SolarFormation {
    fn with_formation_types<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<ArchetypeNameValue<SolarFormationType>>>>) -> R,
    ) -> R {
        SOLAR_FORMATION_FORMATION_TYPES.with(f)
    }
    pub fn with_solar_kinds<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<ArchetypeNameValue<SolarKind>>>>) -> R,
    ) -> R {
        SOLAR_FORMATION_SOLAR_KINDS.with(f)
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            nickname: Cell::new(IdString::new()),
            r#type: Cell::new(SolarFormationType::None),
            entries: RefCell::new(Vec::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_optional_kinds(&self, kinds: &Rc<VectorSet<SolarKind>>) {
        for entry in self.entries.borrow().iter() {
            if !entry.required {
                kinds.add_unique(&entry.kind);
            }
        }
    }
    pub fn get_required_kinds(&self, kinds: &Rc<VectorSet<SolarKind>>) {
        for entry in self.entries.borrow().iter() {
            if entry.required {
                kinds.add_unique(&entry.kind);
            }
        }
    }
    pub fn get_count(&self) -> i32 {
        self.entries.borrow().len() as i32
    }
    pub fn get_entry(&self, index: u32) -> Option<Rc<SolarFormationEntry>> {
        let entries = self.entries.borrow();
        if index < entries.len() as u32 {
            Some(entries[index as usize].clone())
        } else {
            None
        }
    }
    pub fn get_all() -> BTreeMap<u32, Rc<SolarFormation>> {
        ContentModule::current().solar_formations.borrow().clone()
    }
    pub fn read_all(ini: &mut IniReader) {
        while ini.read_header() {
            if !ini.is_header("SolarFormation") {
                continue;
            }

            let formation = SolarFormation::new();
            while ini.read_value() {
                if ini.is_value("nickname") {
                    formation.nickname.set(IdString::from(ini.value().as_str()));
                } else if ini.is_value("type") {
                    let mut formation_type = formation.r#type.get();
                    Self::with_formation_types(|types| {
                        Archetype::find_name(
                            &types.borrow(),
                            Some(&ini.value()),
                            &mut formation_type,
                        )
                    });
                    formation.r#type.set(formation_type);
                } else if ini.is_value("pos") {
                    let mut required = false;
                    if eq_ignore_case(&ini.get_string(0), "mandatory") {
                        required = true;
                    }

                    let mut kind = SolarKind::Big;
                    Self::with_solar_kinds(|kinds| {
                        Archetype::find_name(&kinds.borrow(), Some(&ini.get_string(1)), &mut kind)
                    });

                    let mut transform = Transform::identity();
                    let z = ini.get_float(4);
                    let y = ini.get_float(3);
                    let x = ini.get_float(2);
                    transform.translation = Vector::new(x, y, z);
                    if !ini.is_empty(5) {
                        let rotation_z = ini.get_float(8);
                        let rotation_y = ini.get_float(7);
                        let rotation_x = ini.get_float(6);
                        let rotation_w = ini.get_float(5);
                        let mut rotation =
                            Quaternion::new(rotation_w, rotation_x, rotation_y, rotation_z);
                        rotation.normalize();
                        transform.orientation = Matrix3::from_quaternion(rotation);
                    }

                    formation
                        .entries
                        .borrow_mut()
                        .push(SolarFormationEntry::new(required, transform, kind));
                }
            }

            ContentModule::current()
                .solar_formations
                .borrow_mut()
                .entry(formation.nickname.get().get_id())
                .or_insert(formation);
        }
    }
}
