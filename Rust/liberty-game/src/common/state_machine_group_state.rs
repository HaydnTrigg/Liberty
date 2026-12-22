use crate::LinkedList;
use crate::LinkedListNode;
use crate::common::IStateMachineMessageHandler;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub type HandlerNode = Rc<LinkedListNode<Rc<dyn IStateMachineMessageHandler>>>;

#[derive(Default)]
pub struct StateMachineGroupState {
    pub this: Weak<Self>,
    pub machines: LinkedList<Rc<dyn IStateMachineMessageHandler>>,
    pub dying: RefCell<Vec<HandlerNode>>,
}

impl StateMachineGroupState {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            machines: Default::default(),
            dying: Default::default(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
