use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct MovePlayerAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub position: Cell<Vector>,
    pub range_squared: Cell<f32>,
}

impl MovePlayerAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            position: Cell::new(Vector::default()),
            range_squared: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerAction for MovePlayerAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        let mut position = self.position.get();
        position.x = ini.get_float(0);
        position.y = ini.get_float(1);
        position.z = ini.get_float(2);
        self.position.set(position);
        self.range_squared.set(ini.get_float(3) * ini.get_float(3));
    }
    fn execute(&self) {
        self.base
            .mission()
            .move_player(self.position.get(), self.range_squared.get());
    }
}
