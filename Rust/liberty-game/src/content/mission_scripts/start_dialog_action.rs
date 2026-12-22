use crate::common::IdString;
use crate::common::NicknameId;
use crate::content::Dialog;
use crate::content::MissionTimer;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct StartDialogAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub dialog: Cell<IdString>,
    pub repeat_delay: Cell<i32>,
    pub waiting: Cell<bool>,
}

impl StartDialogAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            dialog: Cell::new(IdString::new()),
            repeat_delay: Cell::new(-1),
            waiting: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerAction for StartDialogAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        let mut dialog = self.dialog.get();
        dialog.id = NicknameId::create(Some(&ini.get_string(0)));
        self.dialog.set(dialog);
        if !ini.is_empty(1) {
            self.repeat_delay.set(ini.get_int(1));
            if self.repeat_delay.get() >= -1
                && self.repeat_delay.get() != 0
                && self.repeat_delay.get() <= 10
            {
                self.waiting.set(true);
            } else {
                self.repeat_delay.set(-1);
            }
        }
    }
    fn execute(&self) {
        let mission = self.base.mission();
        if self.waiting.get() {
            let timer = MissionTimer::new();
            timer.time_left.set(self.repeat_delay.get() as f32);
            *timer.action.borrow_mut() = Some(self.rc());
            mission.mission_base_base().timers.borrow_mut().push(timer);
            self.waiting.set(false);
            return;
        }
        Dialog::start_by_id(
            self.dialog.get().id,
            mission.mission_base().owner_client.get(),
        );
        if self.repeat_delay.get() != -1 {
            self.waiting.set(true);
        }
    }
}
