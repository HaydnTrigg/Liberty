use crate::common::NicknameId;
use crate::content::Formation;
use crate::content::NameLimits;
use crate::content::NpcDirectives;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::content::players::ContentPlayer;
use crate::content::space::NpcGroups;
use liberty_files::ini::IniReader;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct PlayerFormationAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub ship: RefCell<String>,
    pub formation: RefCell<Option<Rc<Formation>>>,
}

impl PlayerFormationAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            ship: RefCell::new(String::new()),
            formation: RefCell::new(None),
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
    fn required_formation(&self) -> Rc<Formation> {
        self.formation
            .borrow()
            .clone()
            .expect("The action has no formation.")
    }
}

impl TriggerAction for PlayerFormationAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        *self.formation.borrow_mut() =
            Formation::find(NicknameId::create(Some(&ini.get_string(0))));
        self.set_ship(ini.get_string(1));
    }
    fn execute(&self) {
        let mission = self.base.mission();
        if ContentPlayer::find(mission.mission_base().owner_client.get()).is_some() {
            let owner: Rc<dyn NpcDirectives> = mission.owner_ship();
            let ship: Rc<dyn NpcDirectives> = mission.require_ship_nickname(&self.ship());
            let mut ships = vec![owner, ship];
            NpcGroups::form_ships(&mut ships, &self.required_formation(), false);
        }
    }
}
