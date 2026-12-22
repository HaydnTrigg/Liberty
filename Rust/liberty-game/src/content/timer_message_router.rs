use crate::LinkedList;
use crate::common::IMessageHandler;
use crate::common::MessageRouter;
use crate::common::MessageRouterBase;
use crate::common::StateMachineMessage;
use crate::content::ContentModule;
use crate::content::GameSupport;
use crate::server::GameApi;
use crate::server::messages::TimerExpiredMessage;
use std::cell::Cell;
use std::cell::RefCell;
use std::cmp::Ordering;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct TimerMessageRouter {
    pub this: Weak<Self>,
    pub base: MessageRouterBase,
    pub messages: LinkedList<Rc<dyn StateMachineMessage>>,
    pub timer_id: u32,
    pub last_handler_id: Cell<u32>,
    pub handlers: RefCell<Vec<Rc<dyn IMessageHandler>>>,
}

impl TimerMessageRouter {
    pub fn new() -> Rc<Self> {
        let router = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: MessageRouterBase::new(),
            messages: LinkedList::new(),
            timer_id: ContentModule::next_timer_id(),
            last_handler_id: Cell::new(0),
            handlers: RefCell::new(Vec::new()),
        });
        *ContentModule::current().message_router.borrow_mut() = Some(router.clone());
        router
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        for message in self.messages.values() {
            message.delete();
        }
        *ContentModule::current().message_router.borrow_mut() = None;
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn timer_expired(&self, timer: &Rc<TimerExpiredMessage>) {
        if timer.id.get() != self.timer_id {
            return;
        }

        let node = self.messages.first().expect("No message waits.");
        let message = node.value();
        if let Some(handler) = self.find_handler(message.receiver()) {
            handler.receive_message(Some(&message));
        }

        message.delete();
        self.messages.remove_node(&node);
    }
}

impl MessageRouter for TimerMessageRouter {
    fn message_router_base(&self) -> &MessageRouterBase {
        &self.base
    }
    fn message_router_rc(&self) -> Rc<dyn MessageRouter> {
        self.rc()
    }
    fn send_message(
        &self,
        message: &Rc<dyn StateMachineMessage>,
        delay: f32,
        receiver: u32,
        sender: u32,
        state: i32,
    ) {
        if delay <= 0.0 {
            message.set_delivery_options(0.0, sender, receiver, state);

            if let Some(handler) = self.find_handler(message.receiver()) {
                handler.receive_message(Some(message));
            }
            return;
        }

        let time = (GameSupport::get_game_time() + delay as f64) as f32;
        let mut first_due_later = self.messages.first();
        while let Some(node) = first_due_later.clone() {
            if node
                .value()
                .delivery_time()
                .partial_cmp(&time)
                .is_none_or(Ordering::is_gt)
            {
                break;
            }
            first_due_later = node.next();
        }

        let copy = message.clone_message();
        copy.set_delivery_options(time, sender, receiver, state);
        match first_due_later {
            Some(node) => {
                self.messages.add_before(&node, copy);
            }
            None => {
                self.messages.add_last(copy);
            }
        }

        let expired = TimerExpiredMessage::new();
        expired.id.set(self.timer_id);
        GameApi::set_timer(
            ContentModule::current().space_support_id.get(),
            &expired,
            delay,
        );
    }
    fn register_handler(&self, handler: &Rc<dyn IMessageHandler>) -> u32 {
        self.handlers.borrow_mut().push(handler.clone());
        self.last_handler_id
            .set(self.last_handler_id.get().wrapping_add(1));
        self.last_handler_id.get()
    }
    fn unregister_handler(&self, handler: &Rc<dyn IMessageHandler>) {
        let mut handlers = self.handlers.borrow_mut();
        if let Some(index) = handlers
            .iter()
            .position(|candidate| std::ptr::addr_eq(Rc::as_ptr(candidate), Rc::as_ptr(handler)))
        {
            handlers.remove(index);
        }
    }
    fn find_handler(&self, id: u32) -> Option<Rc<dyn IMessageHandler>> {
        let handlers = self.handlers.borrow().clone();
        handlers.into_iter().find(|handler| handler.get_id() == id)
    }
}
