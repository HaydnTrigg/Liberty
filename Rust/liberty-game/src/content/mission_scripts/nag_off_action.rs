use crate::common::IdString;
use crate::common::NicknameId;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct NagOffAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub nag: Cell<IdString>,
}

impl NagOffAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            nag: Cell::new(IdString::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerAction for NagOffAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        let mut nag = self.nag.get();
        nag.id = NicknameId::create(Some(&ini.get_string(0)));
        self.nag.set(nag);
    }
    fn execute(&self) {
        let mission = self.base.mission();
        let nags = mission.mission_base_base().nags.clone();
        let id = self.nag.get().id;
        let found = nags.objects.borrow().get(&id).cloned();
        if let Some(found) = found {
            found.delete();
            nags.objects.borrow_mut().remove(&id);
        }
    }
}
