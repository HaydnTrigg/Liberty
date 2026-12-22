use crate::common::IMessageHandler;
use crate::common::MessageHandlerState;
use crate::common::StateMachineMessage;
use crate::content::ControlledObject;
use crate::content::MissionShip;
use crate::content::encounters::BattleEncounter;
use crate::content::encounters::EncounterCommLine;
use crate::content::encounters::EncounterCommReceiver;
use crate::content::encounters::EncounterGroup;
use crate::content::encounters::EncounterShipGroups;
use crate::content::encounters::EncounterSpawner;
use crate::content::encounters::EncounterSpawnerBase;
use crate::content::players::ContentPlayer;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct BattleShipSpawnerBase {
    pub this: Weak<Self>,
    pub base: EncounterSpawnerBase,
    pub groups: Rc<EncounterShipGroups>,
    pub position: Cell<Vector>,
}

impl BattleShipSpawnerBase {
    pub fn new() -> Self {
        Self {
            this: Weak::new(),
            base: EncounterSpawnerBase::new(),
            groups: EncounterShipGroups::new(),
            position: Cell::new(Vector::default()),
        }
    }
    pub fn new_rc() -> Rc<Self> {
        let spawner = Rc::new_cyclic(|this| {
            let mut value = Self::new();
            value.this = this.clone();
            value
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

impl Default for BattleShipSpawnerBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait BattleShipSpawner: EncounterSpawner {
    fn battle_ship_spawner_base(&self) -> &BattleShipSpawnerBase;
    fn battle_ship_spawner_rc(&self) -> Rc<dyn BattleShipSpawner>;
}

pub fn battle_ship_spawner_destruct_default<This: BattleShipSpawner + ?Sized>(this: &This) {
    let groups = this.battle_ship_spawner_base().groups.base.borrow().clone();
    for group in groups {
        let ships = group.ships.borrow().clone();
        for ship in ships {
            ship.delete();
        }
    }
    crate::content::encounters::encounter_spawner_destruct_default(this);
}

pub fn battle_ship_spawner_test_rule<This: BattleShipSpawner + ?Sized>(
    this: &This,
    for_speaker: bool,
    rule: &Rc<EncounterCommLine>,
    group: &Rc<dyn EncounterGroup>,
    player: Option<&Rc<ContentPlayer>>,
) -> bool {
    if for_speaker {
        return crate::content::encounters::encounter_spawner_test_rule(
            this, true, rule, group, player,
        );
    }
    if rule.audience.get() != EncounterCommReceiver::PlayersInRange
        && rule.audience.get() != EncounterCommReceiver::PlayersOutOfRange
    {
        return crate::content::encounters::encounter_spawner_test_rule(
            this, false, rule, group, player,
        );
    }
    let Some(player) = player else {
        return crate::content::encounters::encounter_spawner_test_rule(
            this, true, rule, group, None,
        );
    };
    let in_range = rule.audience.get() == EncounterCommReceiver::PlayersInRange;
    let players = group.encounter_group_base().mission().get_players();
    rule.base.clients.borrow_mut().reserve(players.len());
    let position = player.required_ship().get_position();
    for other_player in players.iter() {
        if other_player.get_ship().is_none() {
            continue;
        }
        let distance = (other_player.required_ship().get_position() - position).magnitude_squared();
        if if in_range {
            distance < BattleEncounter::COMM_RANGE_SQUARED
        } else {
            distance > BattleEncounter::COMM_RANGE_SQUARED
        } {
            rule.base.clients.borrow_mut().push(other_player.client);
        }
    }
    true
}

impl EncounterSpawner for BattleShipSpawnerBase {
    fn encounter_spawner_base(&self) -> &EncounterSpawnerBase {
        &self.base
    }
    fn encounter_spawner_rc(&self) -> Rc<dyn EncounterSpawner> {
        self.rc()
    }
    fn destruct_default(&self) {
        battle_ship_spawner_destruct_default(self)
    }
    fn test_rule(
        &self,
        for_speaker: bool,
        rule: &Rc<EncounterCommLine>,
        group: &Rc<dyn EncounterGroup>,
        player: Option<&Rc<ContentPlayer>>,
    ) -> bool {
        battle_ship_spawner_test_rule(self, for_speaker, rule, group, player)
    }
}

impl BattleShipSpawner for BattleShipSpawnerBase {
    fn battle_ship_spawner_base(&self) -> &BattleShipSpawnerBase {
        self
    }
    fn battle_ship_spawner_rc(&self) -> Rc<dyn BattleShipSpawner> {
        self.rc()
    }
}

impl IMessageHandler for BattleShipSpawnerBase {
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
