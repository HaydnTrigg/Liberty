use crate::content::NameLimits;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::ScriptFleeKind;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SetFleeAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub ship: RefCell<String>,
    pub mode: Cell<ScriptFleeKind>,
    pub position: Cell<Vector>,
    pub object: RefCell<String>,
    pub distance: Cell<f32>,
    pub dock: Cell<bool>,
}

impl SetFleeAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            ship: RefCell::new(String::new()),
            mode: Cell::new(ScriptFleeKind::Clear),
            position: Cell::new(Vector::default()),
            object: RefCell::new(String::new()),
            distance: Cell::new(0.0),
            dock: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn ship(&self) -> String {
        self.ship.borrow().clone()
    }
    pub fn set_ship(&self, value: String) {
        *self.ship.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
    pub fn object(&self) -> String {
        self.object.borrow().clone()
    }
    pub fn set_object(&self, value: String) {
        *self.object.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
}

impl TriggerAction for SetFleeAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        let kind = ini.get_string(0);
        if eq_ignore_case(&kind, "CLEAR") {
            self.mode.set(ScriptFleeKind::Clear);
        } else if eq_ignore_case(&kind, "SET_POS") {
            self.mode.set(ScriptFleeKind::Position);
        } else if eq_ignore_case(&kind, "SET_OBJ") {
            self.mode.set(ScriptFleeKind::Object);
        }
        self.set_ship(ini.get_string(1));
        match self.mode.get() {
            ScriptFleeKind::Position => {
                let z = ini.get_float(4);
                let y = ini.get_float(3);
                let x = ini.get_float(2);
                self.position.set(Vector::new(x, y, z));
                self.distance.set(ini.get_float(5));
                self.dock.set(ini.get_bool(6));
            }
            ScriptFleeKind::Object => {
                self.set_object(ini.get_string(2));
                self.distance.set(ini.get_float(3));
                self.dock.set(ini.get_bool(4));
            }
            ScriptFleeKind::Clear => {}
        }
    }
    fn execute(&self) {
        let mission = self.base.mission();
        let Some(npc) = mission.find_ship_nickname(&self.ship()) else {
            return;
        };
        match self.mode.get() {
            ScriptFleeKind::Position => {
                npc.set_flee_position(self.position.get(), self.distance.get());
            }
            ScriptFleeKind::Object => {
                let id = mission.find_object_id(&self.object());
                if id.is_valid() {
                    npc.set_flee_object(id, self.distance.get(), self.dock.get());
                }
            }
            ScriptFleeKind::Clear => {
                npc.clear_flee();
            }
        }
    }
}
