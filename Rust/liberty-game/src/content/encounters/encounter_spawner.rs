use crate::common::IMessageHandler;
use crate::common::MessageHandlerState;
use crate::common::StateMachineMessage;
use crate::common::StringId;
use crate::content::ContentModule;
use crate::content::comms::GcsCopyableSequence;
use crate::content::comms::GcsLine;
use crate::content::comms::GcsLineBase;
use crate::content::comms::GcsLineParts;
use crate::content::comms::GcsSequence;
use crate::content::encounters::EncounterCommEvent;
use crate::content::encounters::EncounterCommLine;
use crate::content::encounters::EncounterCondition;
use crate::content::encounters::EncounterGroup;
use crate::content::encounters::EncounterRuleMessage;
use crate::content::encounters::EncounterRuleTable;
use crate::content::players::ContentPlayer;
use crate::server::GameApi;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct EncounterSpawnerBase {
    pub this: Weak<Self>,
    pub active: Cell<bool>,
    pub conditions: RefCell<Vec<Rc<EncounterCondition>>>,
    pub table: Rc<EncounterRuleTable>,
    pub message_handler_state: Rc<MessageHandlerState>,
}

impl EncounterSpawnerBase {
    pub fn new() -> Self {
        Self {
            this: Weak::new(),
            active: Cell::new(false),
            conditions: RefCell::new(Vec::new()),
            table: EncounterRuleTable::new(),
            message_handler_state: MessageHandlerState::new(
                &ContentModule::current().required_message_router(),
            ),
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

impl Default for EncounterSpawnerBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait EncounterSpawner: Any + IMessageHandler {
    fn encounter_spawner_base(&self) -> &EncounterSpawnerBase;
    fn encounter_spawner_rc(&self) -> Rc<dyn EncounterSpawner>;
    fn destruct_default(&self) {
        encounter_spawner_destruct_default(self)
    }
    fn delete(&self) {
        self.destruct_default();
    }
    fn send_delayed_message_state_machine_message_f32_u32(
        &self,
        message: &Rc<dyn StateMachineMessage>,
        delay: f32,
        receiver: u32,
    ) {
        encounter_spawner_send_delayed_message_state_machine_message_f32_u32(
            self, message, delay, receiver,
        )
    }
    fn start_conditions(
        &self,
        event: EncounterCommEvent,
        group: &Rc<dyn EncounterGroup>,
        player: Option<&Rc<ContentPlayer>>,
    ) {
        let conditions = self.encounter_spawner_base().conditions.borrow().clone();
        for condition in conditions {
            if condition.event.get() == event {
                self.prepare(&condition, group, player);
                let sequence: Rc<dyn GcsCopyableSequence> = condition.clone();
                let message: Rc<dyn StateMachineMessage> = EncounterRuleMessage::new(&sequence);
                self.send_delayed_message_state_machine_message_f32_u32(
                    &message,
                    condition.delay.get(),
                    group.get_id(),
                );
                message.delete();
            }
        }
    }
    fn prepare(
        &self,
        condition: &Rc<EncounterCondition>,
        group: &Rc<dyn EncounterGroup>,
        player: Option<&Rc<ContentPlayer>>,
    ) {
        condition.started.set(true);
        let lines = condition.gcs_sequence_base().lines.borrow().clone();
        for gcs_line in lines {
            let line = (gcs_line as Rc<dyn Any>)
                .downcast::<EncounterCommLine>()
                .unwrap_or_else(|_| panic!("Specified cast is not valid."));
            line.gcs_line_base().lines.borrow_mut().clear();
            line.base.clients.borrow_mut().clear();
            self.test_rule(true, &line, group, player);
            self.test_rule(false, &line, group, player);
            let voice = line.get_voice();
            let variant = GcsLineParts::get_line_variant(&line.line.borrow(), "-", voice);
            line.gcs_line_base()
                .lines
                .borrow_mut()
                .push(GameApi::get_nickname_id(Some(&variant)));
            line.gcs_line_base()
                .text_id
                .set(StringId(GcsLineBase::TEXT_BASE.0.wrapping_add(1)));
            line.ready.set(true);
        }
    }
    fn test_rule(
        &self,
        for_speaker: bool,
        rule: &Rc<EncounterCommLine>,
        group: &Rc<dyn EncounterGroup>,
        player: Option<&Rc<ContentPlayer>>,
    ) -> bool {
        encounter_spawner_test_rule(self, for_speaker, rule, group, player)
    }
}

pub fn encounter_spawner_eceive_message<This: EncounterSpawner + ?Sized>(
    _this: &This,
    _message: Option<&Rc<dyn StateMachineMessage>>,
) {
}

pub fn encounter_spawner_message_handler_state<This: EncounterSpawner + ?Sized>(
    this: &This,
) -> Rc<MessageHandlerState> {
    this.encounter_spawner_base().message_handler_state.clone()
}

pub fn encounter_spawner_destruct_default<This: EncounterSpawner + ?Sized>(this: &This) {
    let base = this.encounter_spawner_base();
    base.table.delete();
    let conditions = base.conditions.borrow().clone();
    for condition in conditions {
        condition.delete();
    }
    let handler: Rc<dyn IMessageHandler> = this.encounter_spawner_rc();
    <dyn IMessageHandler>::destruct(&handler);
}

pub fn encounter_spawner_send_delayed_message_state_machine_message_f32_u32<
    This: EncounterSpawner + ?Sized,
>(
    this: &This,
    message: &Rc<dyn StateMachineMessage>,
    delay: f32,
    receiver: u32,
) {
    let handler: Rc<dyn IMessageHandler> = this.encounter_spawner_rc();
    <dyn IMessageHandler>::send_delayed_message(&handler, message, delay, receiver);
}

pub fn encounter_spawner_get_id<This: EncounterSpawner + ?Sized>(this: &This) -> u32 {
    this.encounter_spawner_base().message_handler_state.id.get()
}

pub fn encounter_spawner_test_rule<This: EncounterSpawner + ?Sized>(
    _this: &This,
    for_speaker: bool,
    rule: &Rc<EncounterCommLine>,
    group: &Rc<dyn EncounterGroup>,
    player: Option<&Rc<ContentPlayer>>,
) -> bool {
    group.test_rule(for_speaker, rule, player)
}

impl EncounterSpawner for EncounterSpawnerBase {
    fn encounter_spawner_base(&self) -> &EncounterSpawnerBase {
        self
    }
    fn encounter_spawner_rc(&self) -> Rc<dyn EncounterSpawner> {
        self.rc()
    }
}

impl IMessageHandler for EncounterSpawnerBase {
    fn message_handler_state(&self) -> Rc<MessageHandlerState> {
        encounter_spawner_message_handler_state(self)
    }
    fn receive_message(&self, message: Option<&Rc<dyn StateMachineMessage>>) {
        encounter_spawner_eceive_message(self, message)
    }
    fn get_id(&self) -> u32 {
        encounter_spawner_get_id(self)
    }
}
