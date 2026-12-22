use crate::common::ReputationGroupId;
use crate::common::SystemId;
use crate::content::ContentModule;
use crate::content::CountedReference;
use crate::content::IReferenceCounted;
use crate::content::encounters::EncounterDescription;
use crate::content::random_missions::RandomMissionInfo;
use crate::content::random_missions::RandomMissionInfoBase;
use crate::content::random_missions::VignetteTreePath;
use crate::content::random_missions::random_mission_info_ead_value;
use crate::content::random_missions::random_mission_info_save;
use crate::server::ControllersCreateParameters;
use crate::server::ControllersCreateParametersBase;
use crate::server::controllers_create_parameters_destruct;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use liberty_files::ini::Numbers;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct DestroyMissionInfo {
    pub this: Weak<Self>,
    pub base: RandomMissionInfoBase,
    pub objective_position: Cell<Vector>,
    pub objective_zone: Cell<u32>,
    pub random_seed: Cell<i32>,
    pub tree_path: Rc<VignetteTreePath>,
    pub encounters: RefCell<Vec<Rc<CountedReference<dyn EncounterDescription>>>>,
}

impl DestroyMissionInfo {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: RandomMissionInfoBase::new(),
            objective_position: Cell::new(Vector::default()),
            objective_zone: Cell::new(0),
            random_seed: Cell::new(0),
            tree_path: VignetteTreePath::new(),
            encounters: RefCell::new(Vec::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ControllersCreateParameters for DestroyMissionInfo {
    fn controllers_create_parameters_base(&self) -> &ControllersCreateParametersBase {
        &self.base.base
    }
    fn controllers_create_parameters_rc(&self) -> Rc<dyn ControllersCreateParameters> {
        self.rc()
    }
    fn destruct(&self) {
        if self.objective_zone.get() != 0 {
            let zone = self.objective_zone.get();
            let zones = ContentModule::current().objective_zones.clone();
            let mut base = zones.base.borrow_mut();
            if let Some(position) = base.iter().position(|value| *value == zone) {
                base.remove(position);
            }
        }
        let encounters = self.encounters.borrow().clone();
        for encounter in encounters {
            encounter.release();
        }
        controllers_create_parameters_destruct(self);
    }
}

impl RandomMissionInfo for DestroyMissionInfo {
    fn random_mission_info_base(&self) -> &RandomMissionInfoBase {
        &self.base
    }
    fn random_mission_info_rc(&self) -> Rc<dyn RandomMissionInfo> {
        self.rc()
    }
    fn save(&self, file: &mut String) {
        random_mission_info_save(self, file);
        file.push_str(&format!(
            "enemy_group = {}\r\n",
            self.base.enemy_group.get()
        ));
        file.push_str(&format!("dest_sys = {}\r\n", self.base.system.get()));
        let position = self.objective_position.get();
        let x = Numbers::format_g(position.x as f64);
        let y = Numbers::format_g(position.y as f64);
        let z = Numbers::format_g(position.z as f64);
        file.push_str(&format!("objective_pos = {},{},{}\r\n", x, y, z));
        file.push_str(&format!(
            "objective_zone = {}\r\n",
            self.objective_zone.get()
        ));
        file.push_str(&format!("random_seed = {}\r\n", self.random_seed.get()));
        file.push_str("\r\n");
    }
    fn read_value(&self, ini: &mut IniReader) {
        random_mission_info_ead_value(self, ini);
        if ini.is_value("enemy_group") {
            self.base.enemy_group.set(ReputationGroupId {
                value: ini.get_int(0) as u32,
            });
        } else if ini.is_value("dest_sys") {
            self.base.system.set(SystemId {
                value: ini.get_int(0) as u32,
            });
        } else if ini.is_value("objective_pos") {
            let mut position = self.objective_position.get();
            position.x = ini.get_float(0);
            position.y = ini.get_float(1);
            position.z = ini.get_float(2);
            self.objective_position.set(position);
        } else if ini.is_value("objective_zone") {
            self.objective_zone.set(ini.get_int(0) as u32);
            ContentModule::current()
                .objective_zones
                .add_unique(&self.objective_zone.get());
        } else if ini.is_value("random_seed") {
            self.random_seed.set(ini.get_int(0));
        }
    }
}

impl IReferenceCounted for DestroyMissionInfo {
    fn reference_count(&self) -> i32 {
        crate::content::random_missions::random_mission_info_eference_count(self)
    }
    fn set_reference_count(&self, value: i32) {
        crate::content::random_missions::random_mission_info_set_reference_count(self, value)
    }
    fn delete(&self) {
        crate::server::controllers_create_parameters_delete(self)
    }
}
