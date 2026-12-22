use crate::common::IdString;
use crate::common::NicknameId;
use crate::content::NameLimits;
use crate::content::NpcDirectives;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::content::players::ContentPlayer;
use crate::content::players::PlayerShip;
use crate::server::ShipAiDirectivePriority;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GiveObjectiveListAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub ship: RefCell<String>,
    pub list: Cell<IdString>,
}

impl GiveObjectiveListAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            ship: RefCell::new(String::new()),
            list: Cell::new(IdString::new()),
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

impl TriggerAction for GiveObjectiveListAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.set_ship(ini.get_string(0));
        let mut list = self.list.get();
        list.id = NicknameId::create(Some(&ini.get_string(1)));
        self.list.set(list);
    }
    fn execute(&self) {
        let mission = self.base.mission();
        if ContentPlayer::find(mission.mission_base().owner_client.get()).is_none() {
            return;
        }
        let npc_ship = mission.find_ship_nickname(&self.ship());
        let mut npc: Option<Rc<dyn NpcDirectives>> =
            npc_ship.clone().map(|ship| ship as Rc<dyn NpcDirectives>);
        if npc.is_none() && eq_ignore_case(PlayerShip::SCRIPT_NICKNAME, &self.ship()) {
            npc = mission
                .required_owner_player()
                .ship
                .borrow()
                .clone()
                .map(|ship| ship as Rc<dyn NpcDirectives>);
        }
        let Some(npc) = npc else {
            return;
        };
        let Some(directives) = mission
            .mission_base()
            .object_lists
            .borrow()
            .get(&self.list.get().id)
            .cloned()
        else {
            return;
        };
        if npc.get_id() != mission.required_owner_player().get_ship_id() {
            let ship =
                npc_ship.expect("Unable to cast object of type 'PlayerShip' to type 'NpcShip'.");
            ship.set_behavior_new_behavior_reset(None, true, false);
        }
        npc.set_directives(&directives, ShipAiDirectivePriority::HoldFire);
    }
}
