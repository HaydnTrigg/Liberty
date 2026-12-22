use crate::GameRandom;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerCondition;
use crate::content::mission_scripts::TriggerConditionBase;
use crate::content::mission_scripts::message_as;
use crate::content::missions::format_f6;
use crate::content::missions::write_line;
use crate::content::players::ContentPlayer;
use crate::server::ControllerMessage;
use crate::server::messages::HeartbeatMessage;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct TimerCondition {
    pub this: Weak<Self>,
    pub base: TriggerConditionBase,
    pub elapsed: Cell<f32>,
    pub duration: Cell<f32>,
    pub run_on_base: Cell<bool>,
}

impl TimerCondition {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerConditionBase::new(mission.clone()),
            elapsed: Cell::new(0.0),
            duration: Cell::new(0.0),
            run_on_base: Cell::new(true),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerCondition for TimerCondition {
    fn trigger_condition_base(&self) -> &TriggerConditionBase {
        &self.base
    }
    fn trigger_condition_rc(&self) -> Rc<dyn TriggerCondition> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.duration.set(ini.get_float(0));
        if !ini.is_empty(1) {
            let max = ini.get_float(1);
            let min = self.duration.get();
            self.duration.set(GameRandom::between(min, max));
        }
        if !ini.is_empty(2) {
            if eq_ignore_case(&ini.get_string(2), "RUN_ON_BASE") {
                self.run_on_base.set(true);
            } else if eq_ignore_case(&ini.get_string(2), "RUN_IN_SPACE_ONLY") {
                self.run_on_base.set(false);
            }
        }
    }
    fn test(&self, message: Option<&Rc<dyn ControllerMessage>>) -> bool {
        let mission = self.base.mission();
        if ContentPlayer::find(mission.mission_base().owner_client.get()).is_some()
            && (mission.required_owner_player().ship.borrow().is_some() || self.run_on_base.get())
        {
            if let Some(heartbeat) = message.and_then(message_as::<HeartbeatMessage>) {
                self.elapsed.set(self.elapsed.get() + heartbeat.seconds);
            }
            return self.elapsed.get() >= self.duration.get();
        }
        false
    }
    fn activate(&self) {
        self.elapsed.set(0.0);
    }
    fn save(&self, file: &mut String) {
        write_line(
            file,
            &format!("Cnd_Timer = {}", format_f6(self.elapsed.get())),
        );
    }
    fn load(&self, ini: &mut IniReader) {
        while ini.read_value() {
            if ini.is_value("Cnd_Timer") {
                self.elapsed.set(ini.get_float(0));
            }
        }
    }
}
