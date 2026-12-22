use crate::common::IdString;
use crate::common::NicknameId;
use crate::content::NpcDirectives;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::server::ShipAiDirectivePriority;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SetPriorityAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub label: Cell<IdString>,
    pub priority: Cell<ShipAiDirectivePriority>,
}

impl SetPriorityAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            label: Cell::new(IdString::new()),
            priority: Cell::new(ShipAiDirectivePriority::HoldFire),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerAction for SetPriorityAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        let mut label = self.label.get();
        label.id = NicknameId::create(Some(&ini.get_string(0)));
        self.label.set(label);
        if eq_ignore_case(&ini.get_string(1), "NORMAL") {
            self.priority.set(ShipAiDirectivePriority::MayFight);
        } else if eq_ignore_case(&ini.get_string(1), "ALWAYS_EXECUTE") {
            self.priority.set(ShipAiDirectivePriority::HoldFire);
        }
    }
    fn execute(&self) {
        let mission = self.base.mission();
        let mut node = mission
            .mission_base()
            .label_objects
            .first(self.label.get().id);
        while let Some(current) = node {
            if let Some(npc) = mission.find_ship(current.value()) {
                npc.set_priority(self.priority.get());
            }
            node = current.next();
        }
    }
}
