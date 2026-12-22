use crate::common::IdString;
use crate::common::NicknameId;
use crate::common::ObjectId;
use crate::content::NameLimits;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerCondition;
use crate::content::mission_scripts::TriggerConditionBase;
use crate::content::mission_scripts::message_as;
use crate::content::missions::write_line;
use crate::content::players::ContentPlayer;
use crate::server::ControllerMessage;
use crate::server::DestroyType;
use crate::server::messages::ObjectDestroyedMessage;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct DestroyedCondition {
    pub this: Weak<Self>,
    pub base: TriggerConditionBase,
    pub destroyed_count: Cell<i32>,
    pub required_count: Cell<i32>,
    pub label: Cell<IdString>,
    pub killer: RefCell<String>,
    pub killer_id: Cell<ObjectId>,
    pub destruction: Cell<Option<DestroyType>>,
    pub ignores_landing: Cell<bool>,
}

impl DestroyedCondition {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerConditionBase::new(mission.clone()),
            destroyed_count: Cell::new(0),
            required_count: Cell::new(-1),
            label: Cell::new(IdString::new()),
            killer: RefCell::new(String::new()),
            killer_id: Cell::new(ObjectId::none()),
            destruction: Cell::new(None),
            ignores_landing: Cell::new(true),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn killer(&self) -> String {
        self.killer.borrow().clone()
    }
    pub fn set_killer(&self, value: String) {
        *self.killer.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
}

impl TriggerCondition for DestroyedCondition {
    fn trigger_condition_base(&self) -> &TriggerConditionBase {
        &self.base
    }
    fn trigger_condition_rc(&self) -> Rc<dyn TriggerCondition> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        let mut label = self.label.get();
        label.id = NicknameId::create(Some(&ini.get_string(0)));
        self.label.set(label);
        if !ini.is_empty(1) && ini.get_int(1) >= -1 {
            self.required_count.set(ini.get_int(1));
        }
        if !ini.is_empty(2) {
            let how = ini.get_string(2);
            if eq_ignore_case(&how, "EXPLODE") {
                self.destruction.set(Some(DestroyType::Fuse));
            } else if eq_ignore_case(&how, "SILENT") {
                self.destruction.set(Some(DestroyType::Vanish));
            } else if eq_ignore_case(&how, "ALL") {
                self.ignores_landing.set(false);
            } else if eq_ignore_case(&how, "ALL_IGNORE_LANDING") {
                self.ignores_landing.set(true);
            }
        }
        if !ini.is_empty(3) {
            self.set_killer(ini.get_string(3));
        }
    }
    fn test(&self, message: Option<&Rc<dyn ControllerMessage>>) -> bool {
        let mission = self.base.mission();
        let Some(destroyed) = message.and_then(message_as::<ObjectDestroyedMessage>) else {
            return false;
        };
        if ContentPlayer::find(mission.mission_base().owner_client.get()).is_none() {
            return false;
        }
        let skip = match self.destruction.get() {
            Some(destruction) => destroyed.r#type.get() != destruction,
            None => {
                self.ignores_landing.get()
                    && mission.required_owner_player().ship.borrow().is_none()
            }
        };
        if skip {
            return false;
        }
        if !mission.has_label(destroyed.object.get(), self.label.get().id) {
            return false;
        }
        if !self.killer.borrow().is_empty() && !self.killer_id.get().is_valid() {
            let killer = self.killer();
            self.killer_id.set(mission.find_ship_id(&killer));
        }
        if !TriggerConditionBase::matches(&destroyed.killer.get(), &self.killer_id.get()) {
            return false;
        }
        if self.required_count.get() == -1 {
            return mission
                .mission_base()
                .label_objects
                .count(self.label.get().id)
                <= 1;
        }
        self.destroyed_count.set(self.destroyed_count.get() + 1);
        self.destroyed_count.get() == self.required_count.get()
    }
    fn activate(&self) {
        self.destroyed_count.set(0);
        if !self.killer.borrow().is_empty() {
            let killer = self.killer();
            self.killer_id
                .set(self.base.mission().find_ship_id(&killer));
        }
    }
    fn save(&self, file: &mut String) {
        write_line(
            file,
            &format!("Cnd_Destroyed = {}", self.destroyed_count.get()),
        );
    }
    fn load(&self, ini: &mut IniReader) {
        while ini.read_value() {
            if ini.is_value("Cnd_Destroyed") {
                self.destroyed_count.set(ini.get_int(0));
            }
        }
    }
}
