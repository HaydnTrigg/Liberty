use crate::common::ReputationGroupId;
use crate::content::MissionReputationChangeRequest;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::MissionBaseBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::server::GameApi;
use crate::server::Reputations;
use liberty_files::ini::IniReader;
use std::rc::Rc;
use std::rc::Weak;

pub struct ReputationChangeRequestAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub request: Rc<MissionReputationChangeRequest>,
}

impl ReputationChangeRequestAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            request: MissionReputationChangeRequest::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerAction for ReputationChangeRequestAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        let mut system = self.request.system.get();
        GameApi::get_system_id(&mut system, Some(&ini.get_string(0)));
        self.request.system.set(system);
        let mut value_index: u32 = 1;
        while !ini.is_empty(value_index) && (value_index as i32) < MissionBaseBase::MAX_LINE_VALUES
        {
            let mut group = ReputationGroupId::none();
            Reputations::get_reputation_group(&mut group, Some(&ini.get_string(value_index)));
            self.request.groups.add_unique(&group);
            value_index += 1;
        }
        self.request.pending.set(true);
    }
    fn execute(&self) {
        let request = self
            .base
            .mission()
            .mission_base_base()
            .reputation_request
            .clone();
        request.copy_from(&self.request);
    }
}
