use crate::common::IMessageHandler;
use crate::common::MessageHandlerState;
use crate::common::StateMachineMessage;
use crate::content::encounters::BattleShipSpawner;
use crate::content::encounters::BattleShipSpawnerBase;
use crate::content::encounters::EncounterCommLine;
use crate::content::encounters::EncounterGroup;
use crate::content::encounters::EncounterSpawner;
use crate::content::encounters::EncounterSpawnerBase;
use crate::content::encounters::PreBattleEnd;
use crate::content::players::ContentPlayer;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct PreBattleSpawner {
    pub this: Weak<Self>,
    pub base: BattleShipSpawnerBase,
    pub end_kind: Cell<PreBattleEnd>,
    pub end_value: Cell<i32>,
}

impl PreBattleSpawner {
    pub fn new() -> Rc<Self> {
        let spawner = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: BattleShipSpawnerBase::new(),
            end_kind: Cell::new(PreBattleEnd::default()),
            end_value: Cell::new(-1),
        });
        let handler: Rc<dyn IMessageHandler> = spawner.clone();
        <dyn IMessageHandler>::construct(&handler);
        spawner
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl EncounterSpawner for PreBattleSpawner {
    fn encounter_spawner_base(&self) -> &EncounterSpawnerBase {
        &self.base.base
    }
    fn encounter_spawner_rc(&self) -> Rc<dyn EncounterSpawner> {
        self.rc()
    }
    fn destruct_default(&self) {
        crate::content::encounters::battle_ship_spawner_destruct_default(self)
    }
    fn test_rule(
        &self,
        for_speaker: bool,
        rule: &Rc<EncounterCommLine>,
        group: &Rc<dyn EncounterGroup>,
        player: Option<&Rc<ContentPlayer>>,
    ) -> bool {
        crate::content::encounters::battle_ship_spawner_test_rule(
            self,
            for_speaker,
            rule,
            group,
            player,
        )
    }
}

impl BattleShipSpawner for PreBattleSpawner {
    fn battle_ship_spawner_base(&self) -> &BattleShipSpawnerBase {
        &self.base
    }
    fn battle_ship_spawner_rc(&self) -> Rc<dyn BattleShipSpawner> {
        self.rc()
    }
}

impl IMessageHandler for PreBattleSpawner {
    fn message_handler_state(&self) -> Rc<MessageHandlerState> {
        crate::content::encounters::encounter_spawner_message_handler_state(self)
    }
    fn receive_message(&self, message: Option<&Rc<dyn StateMachineMessage>>) {
        crate::content::encounters::encounter_spawner_eceive_message(self, message)
    }
    fn get_id(&self) -> u32 {
        crate::content::encounters::encounter_spawner_get_id(self)
    }
}
