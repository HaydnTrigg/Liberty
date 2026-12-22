use crate::content::ControlledObject;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::content::players::ContentPlayer;
use crate::server::ShipAi;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct PlayerEnemyClampAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub min_enemies: Cell<i32>,
    pub max_enemies: Cell<i32>,
}

impl PlayerEnemyClampAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            min_enemies: Cell::new(2),
            max_enemies: Cell::new(2),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerAction for PlayerEnemyClampAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.min_enemies.set(ini.get_int(0));
        self.max_enemies.set(ini.get_int(1));
    }
    fn execute(&self) {
        let mission = self.base.mission();
        if ContentPlayer::find(mission.mission_base().owner_client.get()).is_some()
            && mission.required_owner_player().get_ship_id().is_valid()
        {
            ShipAi::set_player_enemy_clamp(
                mission.owner_ship().get_id(),
                self.min_enemies.get(),
                self.max_enemies.get(),
            );
        }
    }
}
