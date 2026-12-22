use crate::common::IdString;
use crate::common::NicknameId;
use crate::content::NameLimits;
use crate::content::NpcDirectives;
use crate::content::meta_behaviors::MetaBehaviorInfo;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GiveMetaBehaviorAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub ship: RefCell<String>,
    pub behavior: Cell<IdString>,
}

impl GiveMetaBehaviorAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            ship: RefCell::new(String::new()),
            behavior: Cell::new(IdString::new()),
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
}

impl TriggerAction for GiveMetaBehaviorAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.set_ship(ini.get_string(0));
        let mut behavior = self.behavior.get();
        behavior.id = NicknameId::create(Some(&ini.get_string(1)));
        self.behavior.set(behavior);
    }
    fn execute(&self) {
        let mission = self.base.mission();
        let Some(npc) = mission.find_ship_nickname(&self.ship()) else {
            return;
        };
        let Some(definitions) = mission
            .mission_base()
            .meta_behaviors
            .borrow()
            .get(&self.behavior.get().id)
            .cloned()
        else {
            return;
        };
        npc.cancel_directives();
        if !definitions.is_empty() {
            let info: Rc<dyn MetaBehaviorInfo> = definitions[0].meta_behavior_info_rc();
            *info.meta_behavior_info_base().owner.borrow_mut() = Some(npc.clone());
            npc.set_behavior(&info, true);
            *info.meta_behavior_info_base().owner.borrow_mut() = None;
        }
    }
}
