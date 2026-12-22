use crate::common::StringId;
use crate::common::SystemId;
use crate::content::NameLimits;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::NeuroNetPathObjectFinder;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::content::missions::MissionNavPathState;
use crate::content::players::ContentPlayer;
use crate::server::GameApi;
use crate::server::space::StarSystems;
use crate::server::space::StarSystemsSystemObjectEnumerator;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct NeuroNetPathAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub position: Cell<Vector>,
    pub object: RefCell<String>,
    pub system: Cell<SystemId>,
    pub path_ids: Cell<StringId>,
    pub arrival_ids: Cell<StringId>,
}

impl NeuroNetPathAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            position: Cell::new(Vector::default()),
            object: RefCell::new(String::new()),
            system: Cell::new(SystemId::default()),
            path_ids: Cell::new(StringId::default()),
            arrival_ids: Cell::new(StringId::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn object(&self) -> String {
        self.object.borrow().clone()
    }
    pub fn set_object(&self, value: String) {
        *self.object.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
}

impl TriggerAction for NeuroNetPathAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.path_ids.set(StringId(ini.get_int(0) as u32));
        self.arrival_ids.set(StringId(ini.get_int(1) as u32));
        if !ini.is_empty(4) {
            let mut position = self.position.get();
            position.x = ini.get_float(2);
            position.y = ini.get_float(3);
            position.z = ini.get_float(4);
            self.position.set(position);
            if !ini.is_empty(5) {
                let mut system = self.system.get();
                GameApi::get_system_id(&mut system, Some(&ini.get_string(5)));
                self.system.set(system);
            }
        } else if !ini.is_empty(2) {
            self.set_object(ini.get_string(2));
            if !ini.is_empty(3) {
                let mut system = self.system.get();
                GameApi::get_system_id(&mut system, Some(&ini.get_string(3)));
                self.system.set(system);
                let finder = NeuroNetPathObjectFinder::new(&self.object());
                let enumerator: Rc<dyn StarSystemsSystemObjectEnumerator> = finder.clone();
                if StarSystems::enumerate_objects(self.system.get(), &enumerator) {
                    self.position.set(if finder.found.get() {
                        finder.position.get()
                    } else {
                        Vector::new(0.0, 0.0, 0.0)
                    });
                }
            }
        }
    }
    fn execute(&self) {
        let mission = self.base.mission();
        if ContentPlayer::find(mission.mission_base().owner_client.get()).is_none() {
            return;
        }
        let Some(player_system) = mission.required_owner_player().get_system() else {
            return;
        };
        let path = mission.mission_base_base().nav_path.clone();
        path.reset();
        path.target_position.set(self.position.get());
        path.path_ids.set(self.path_ids.get());
        path.arrival_ids.set(self.arrival_ids.get());
        path.target_system.set(if self.system.get().is_valid() {
            self.system.get()
        } else {
            player_system.get_id()
        });
        let object = self.object();
        if !object.is_empty() {
            *path.target_name.borrow_mut() = object;
        }
        path.path_state.set(MissionNavPathState::Loaded);
        path.active.set(true);
    }
}
