use crate::flight::RadioMessage;
use liberty_platform::Log;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static RADIO_INBOX_PLAYER: Rc<RadioInbox> = RadioInbox::initial_player();
    static RADIO_INBOX_OTHERS: Rc<RadioInbox> = RadioInbox::initial_others();
}

#[derive(Default)]
pub struct RadioInbox {
    pub this: Weak<Self>,
    pub count: Cell<u32>,
    pub messages: Vec<Rc<RadioMessage>>,
}

impl RadioInbox {
    pub const CAPACITY: i32 = 16;
    fn initial_player() -> Rc<RadioInbox> {
        Self::new()
    }
    pub fn player() -> Rc<RadioInbox> {
        RADIO_INBOX_PLAYER.with(Clone::clone)
    }
    fn initial_others() -> Rc<RadioInbox> {
        Self::new()
    }
    pub fn others() -> Rc<RadioInbox> {
        RADIO_INBOX_OTHERS.with(Clone::clone)
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            count: Cell::new(0),
            messages: (0..Self::CAPACITY).map(|_| RadioMessage::new()).collect(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn push(&self, message: &Rc<RadioMessage>) {
        let count = self.count.get();
        if count < Self::CAPACITY as u32 {
            self.count.set(count + 1);
            self.messages[count as usize].copy_from(message);
        } else {
            Log::warning("inbox overflow - too many comm messages");
        }
    }
    pub fn pop(&self, message: &Rc<RadioMessage>) {
        if self.count.get() == 0 {
            return;
        }
        message.copy_from(&self.messages[0]);
        for message_index in 1..self.count.get() as usize {
            self.messages[message_index - 1].copy_from(&self.messages[message_index]);
        }
        self.count.set(self.count.get() - 1);
    }
    pub fn peek(&self, message: &Rc<RadioMessage>) -> bool {
        if self.count.get() == 0 {
            return false;
        }
        message.copy_from(&self.messages[0]);
        true
    }
}
