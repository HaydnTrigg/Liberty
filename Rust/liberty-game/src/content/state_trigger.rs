use crate::common::ControllerEvent;
use crate::common::IMessageHandler;
use crate::common::IStateMachine;
use crate::common::IStateMachineMessageHandler;
use crate::common::MessageHandlerState;
use crate::common::ObjectId;
use crate::common::SmMessageScope;
use crate::common::StateMachineEvent;
use crate::common::StateMachineEventType;
use crate::common::StateMachineMessage;
use crate::common::StateMachineState;
use crate::common::SystemId;
use crate::content::ContentModule;
use crate::content::ContentTime;
use crate::content::ControlledObject;
use crate::content::GameSupport;
use crate::content::StateMachineEvents;
use crate::content::TriggerMessage;
use crate::content::encounters::BattleTrigger;
use crate::content::players::ContentPlayer;
use crate::server::messages::HeartbeatMessage;
use liberty_engine::mathematics::Vector;
use std::any::Any;
use std::cell::Cell;
use std::rc::Rc;

pub struct StateTriggerBase {
    pub receiver: u32,
    pub ship: Cell<ObjectId>,
    pub group: Cell<i32>,
    pub once: bool,
    pub delay: f32,
    pub fire_time: Cell<f64>,
    pub id: BattleTrigger,
    pub state_machine_state: Rc<StateMachineState>,
    pub message_handler_state: Rc<MessageHandlerState>,
}

impl StateTriggerBase {
    pub fn new(id: BattleTrigger, receiver: u32, once: bool, delay: f32) -> Self {
        Self {
            receiver,
            ship: Cell::new(ObjectId::default()),
            group: Cell::new(0),
            once,
            delay,
            fire_time: Cell::new(0.0),
            id,
            state_machine_state: StateMachineState::new(),
            message_handler_state: MessageHandlerState::new(
                &ContentModule::current().required_message_router(),
            ),
        }
    }
    pub fn construct(this: &Rc<dyn StateTrigger>) {
        let handler: Rc<dyn IStateMachineMessageHandler> = this.clone();
        <dyn IStateMachineMessageHandler>::construct_i_state_machine_message_handler(&handler);
    }
    pub fn is_heartbeat(event: &Rc<dyn StateMachineEvent>) -> bool {
        if event.get_event_type() != StateMachineEventType::User {
            return false;
        }
        let controller_event = (event.clone() as Rc<dyn Any>)
            .downcast::<ControllerEvent>()
            .unwrap_or_else(|_| panic!("Specified cast is not valid."));
        (controller_event.message.clone() as Rc<dyn Any>)
            .downcast::<HeartbeatMessage>()
            .is_ok()
    }
    pub fn get_player_distance(
        player: &Rc<ContentPlayer>,
        system: SystemId,
        position: Vector,
        distance_squared: &mut f32,
    ) -> bool {
        if player.get_ship().is_none() || player.required_system().get_id() != system {
            return false;
        }
        *distance_squared = (player.required_ship().get_position() - position).magnitude_squared();
        true
    }
}

pub trait StateTrigger: Any + IStateMachineMessageHandler {
    fn state_trigger_base(&self) -> &StateTriggerBase;
    fn state_trigger_rc(&self) -> Rc<dyn StateTrigger>;
    fn on_wait(&self, event: &Rc<dyn StateMachineEvent>, state: StateTriggerTriggerState);
    fn set_state_trigger_state(&self, state: StateTriggerTriggerState) {
        let machine: Rc<dyn IStateMachine> = self.state_trigger_rc();
        <dyn IStateMachine>::set_state(&machine, state.0);
    }
    fn send_delayed_message_state_machine_message_f32_u32(
        &self,
        message: &Rc<dyn StateMachineMessage>,
        delay: f32,
        receiver: u32,
    ) {
        state_trigger_send_delayed_message_state_machine_message_f32_u32(
            self, message, delay, receiver,
        )
    }
    fn send_delayed_message_to_self(
        &self,
        message: &Rc<dyn StateMachineMessage>,
        delay: f32,
        scope: SmMessageScope,
        state: i32,
    ) {
        let handler: Rc<dyn IStateMachineMessageHandler> = self.state_trigger_rc();
        <dyn IStateMachineMessageHandler>::send_delayed_message_to_me_i_state_machine_message_handler_state_machine_message_f32_sm_message_scope_i32(&handler, message, delay, scope, state);
    }
    fn destruct_default(&self) {
        state_trigger_destruct_default(self)
    }
    fn on_start(&self, event: &Rc<dyn StateMachineEvent>, state: StateTriggerTriggerState) {
        state_trigger_on_start(self, event, state)
    }
    fn on_fire(&self, event: &Rc<dyn StateMachineEvent>, state: StateTriggerTriggerState) {
        state_trigger_on_fire(self, event, state)
    }
    fn on_delay(&self, event: &Rc<dyn StateMachineEvent>, state: StateTriggerTriggerState) {
        state_trigger_on_delay(self, event, state)
    }
    fn on_done(&self) {
        state_trigger_on_done(self)
    }
    fn fire(&self) {
        state_trigger_fire(self)
    }
}

pub fn state_trigger_state_machine_state<This: StateTrigger + ?Sized>(
    this: &This,
) -> Rc<StateMachineState> {
    this.state_trigger_base().state_machine_state.clone()
}

pub fn state_trigger_message_handler_state<This: StateTrigger + ?Sized>(
    this: &This,
) -> Rc<MessageHandlerState> {
    this.state_trigger_base().message_handler_state.clone()
}

pub fn state_trigger_process<This: StateTrigger + ?Sized>(
    this: &This,
    event: &Rc<dyn StateMachineEvent>,
) {
    let machine: Rc<dyn IStateMachine> = this.state_trigger_rc();
    <dyn IStateMachine>::process_self(&machine, event);
}

pub fn state_trigger_handle_state_change<This: StateTrigger + ?Sized>(this: &This) {
    let machine: Rc<dyn IStateMachine> = this.state_trigger_rc();
    <dyn IStateMachine>::handle_state_change_self(&machine);
}

pub fn state_trigger_get_state<This: StateTrigger + ?Sized>(this: &This) -> i32 {
    let machine: Rc<dyn IStateMachine> = this.state_trigger_rc();
    <dyn IStateMachine>::get_state_self(&machine)
}

pub fn state_trigger_start<This: StateTrigger + ?Sized>(this: &This) {
    let machine: Rc<dyn IStateMachine> = this.state_trigger_rc();
    <dyn IStateMachine>::start_self(&machine);
}

pub fn state_trigger_send_delayed_message_state_machine_message_f32_u32<
    This: StateTrigger + ?Sized,
>(
    this: &This,
    message: &Rc<dyn StateMachineMessage>,
    delay: f32,
    receiver: u32,
) {
    let handler: Rc<dyn IMessageHandler> = this.state_trigger_rc();
    <dyn IMessageHandler>::send_delayed_message(&handler, message, delay, receiver);
}

pub fn state_trigger_get_id<This: StateTrigger + ?Sized>(this: &This) -> u32 {
    let handler: Rc<dyn IMessageHandler> = this.state_trigger_rc();
    <dyn IMessageHandler>::get_id_self(&handler)
}

pub fn state_trigger_eceive_message<This: StateTrigger + ?Sized>(
    this: &This,
    message: Option<&Rc<dyn StateMachineMessage>>,
) {
    let handler: Rc<dyn IStateMachineMessageHandler> = this.state_trigger_rc();
    <dyn IStateMachineMessageHandler>::receive_message_i_state_machine_message_handler_state_machine_message(&handler, message);
}

pub fn state_trigger_destruct_default<This: StateTrigger + ?Sized>(this: &This) {
    let handler: Rc<dyn IStateMachineMessageHandler> = this.state_trigger_rc();
    <dyn IStateMachineMessageHandler>::destruct_i_state_machine_message_handler(&handler);
}

pub fn state_trigger_delete<This: StateTrigger + ?Sized>(this: &This) {
    this.destruct_default();
}

pub fn state_trigger_handle_event<This: StateTrigger + ?Sized>(
    this: &This,
    event: &Rc<dyn StateMachineEvent>,
    state: i32,
) -> bool {
    let current = StateTriggerTriggerState(state);
    if current == StateTriggerTriggerState::TriggerStart {
        this.on_start(event, current);
    } else if current == StateTriggerTriggerState::TriggerWait {
        this.on_wait(event, current);
    } else if current == StateTriggerTriggerState::TriggerFire {
        this.on_fire(event, current);
    } else if current == StateTriggerTriggerState::TriggerDelay {
        this.on_delay(event, current);
    } else if current == StateTriggerTriggerState::TriggerDone {
        this.on_done();
    }
    false
}

pub fn state_trigger_on_start<This: StateTrigger + ?Sized>(
    this: &This,
    event: &Rc<dyn StateMachineEvent>,
    state: StateTriggerTriggerState,
) {
    if state != StateTriggerTriggerState::TriggerStart || !StateMachineEvents::is_enter_event(event)
    {
        return;
    }
    this.set_state_trigger_state(StateTriggerTriggerState::TriggerWait);
}

pub fn state_trigger_on_fire<This: StateTrigger + ?Sized>(
    this: &This,
    event: &Rc<dyn StateMachineEvent>,
    state: StateTriggerTriggerState,
) {
    if state != StateTriggerTriggerState::TriggerFire || !StateMachineEvents::is_enter_event(event)
    {
        return;
    }

    this.fire();
    let base = this.state_trigger_base();
    if base.once {
        this.set_state_trigger_state(StateTriggerTriggerState::TriggerDone);
    } else if base.delay > 0.0 {
        this.set_state_trigger_state(StateTriggerTriggerState::TriggerDelay);
    } else {
        this.set_state_trigger_state(StateTriggerTriggerState::TriggerWait);
    }
}

pub fn state_trigger_on_delay<This: StateTrigger + ?Sized>(
    this: &This,
    event: &Rc<dyn StateMachineEvent>,
    state: StateTriggerTriggerState,
) {
    if state != StateTriggerTriggerState::TriggerDelay || !StateTriggerBase::is_heartbeat(event) {
        return;
    }
    let base = this.state_trigger_base();
    if (base.delay as f64)
        < GameSupport::get_time_difference(GameSupport::get_game_time(), base.fire_time.get())
    {
        this.set_state_trigger_state(StateTriggerTriggerState::TriggerWait);
    }
}

pub fn state_trigger_on_done<This: StateTrigger + ?Sized>(_this: &This) {}

pub fn state_trigger_fire<This: StateTrigger + ?Sized>(this: &This) {
    let base = this.state_trigger_base();
    base.fire_time.set(GameSupport::get_game_time());

    let message = TriggerMessage::new(
        base.id,
        base.fire_time.get() != ContentTime::NOT_SET as f64 && base.once,
        base.ship.get(),
        base.group.get(),
    );
    this.send_delayed_message_state_machine_message_f32_u32(
        &(message as Rc<dyn StateMachineMessage>),
        0.01,
        base.receiver,
    );
}

liberty_platform::open_enum! {
    pub struct StateTriggerTriggerState(i32) {
        TriggerStart = 0,
        TriggerWait = 1,
        TriggerFire = 2,
        TriggerDelay = 3,
        TriggerDone = 4,
    }
}
