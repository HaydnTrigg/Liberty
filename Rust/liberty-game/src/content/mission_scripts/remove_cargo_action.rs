use crate::common::GoodId;
use crate::common::NicknameId;
use crate::content::NameLimits;
use crate::content::mission_scripts::CargoItemFinder;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::server::GameApi;
use crate::server::GameApiCargoEnumerator;
use crate::server::players::Player;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct RemoveCargoAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub cargo: RefCell<String>,
    pub count: Cell<u32>,
}

impl RemoveCargoAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            cargo: RefCell::new(String::new()),
            count: Cell::new(1),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn cargo(&self) -> String {
        self.cargo.borrow().clone()
    }
    pub fn set_cargo(&self, value: String) {
        *self.cargo.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
}

impl TriggerAction for RemoveCargoAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.set_cargo(ini.get_string(0));
        if !ini.is_empty(1) {
            self.count.set(ini.get_int(1) as u32);
        }
    }
    fn execute(&self) {
        let mission = self.base.mission();
        let Some(loot) = mission.find_loot(mission.find_loot_id(&self.cargo())) else {
            return;
        };
        let mut good = GoodId::none();
        GameApi::translate_archetype_to_good(
            loot.mission_loot_base().loot.archetype_id.get(),
            &mut good,
        );
        let finder = CargoItemFinder::new(good);
        let enumerator: Rc<dyn GameApiCargoEnumerator> = finder.clone();
        let client = mission.mission_base().owner_client.get();
        Player::enumerate_cargo(client, &enumerator);
        if !NicknameId::is_null(finder.id.get() as u32) {
            Player::remove_cargo(client, finder.id.get(), self.count.get());
        }
    }
}
