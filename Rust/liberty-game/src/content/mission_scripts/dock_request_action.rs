use crate::common::ObjectId;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::content::players::ContentPlayer;
use crate::server::space::SpaceObjects;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct DockRequestAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub target: Cell<ObjectId>,
}

impl DockRequestAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            target: Cell::new(ObjectId::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerAction for DockRequestAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.target
            .set(ObjectId::from_nickname(Some(&ini.get_string(0))));
    }
    fn execute(&self) {
        let Some(player) =
            ContentPlayer::find(self.base.mission().mission_base().owner_client.get())
        else {
            return;
        };
        let ship = player.get_ship_id();
        if ship != ObjectId::none() {
            SpaceObjects::dock_request(ship, self.target.get());
        }
    }
}
