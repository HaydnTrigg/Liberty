use crate::flight::CommSpeaker;
use crate::flight::RadioInbox;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct CommChannel {
    pub this: Weak<Self>,
    pub inbox: Rc<RadioInbox>,
    pub speaker: Rc<CommSpeaker>,
    pub priority: Cell<i32>,
    pub playing: Cell<bool>,
}

impl CommChannel {
    pub fn new(inbox: Rc<RadioInbox>, speaker: Rc<CommSpeaker>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            inbox,
            speaker,
            priority: Cell::new(Default::default()),
            playing: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
