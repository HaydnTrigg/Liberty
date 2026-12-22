use crate::content::NameLimits;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::server::bases::Gameflow;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct RemoveAmbientAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub script: RefCell<String>,
}

impl RemoveAmbientAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            script: RefCell::new(String::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn script(&self) -> String {
        self.script.borrow().clone()
    }
    pub fn set_script(&self, value: String) {
        *self.script.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::FILE_NAME).unwrap_or_default();
    }
}

impl TriggerAction for RemoveAmbientAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.set_script(ini.get_string(0));
    }
    fn execute(&self) {
        let mission = self.base.mission();
        let scenes = &mission.mission_base_base().ambient_scenes;
        let script = self.script();
        let mut index = 0;
        while index < scenes.borrow().len() {
            let scene = scenes.borrow()[index].clone();
            if eq_ignore_case(&scene.script(), &script) {
                let mut ambient_script = scene.ambient_script.get();
                Gameflow::ambient_script_destroy(&mut ambient_script);
                scene.ambient_script.set(ambient_script);
                scenes.borrow_mut().remove(index);
                break;
            }
            index += 1;
        }
    }
}
