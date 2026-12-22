use liberty_game::network::Packet;
use std::cell::RefCell;
use std::collections::VecDeque;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct PacketQueue {
    pub this: Weak<Self>,
    to_server: RefCell<VecDeque<Rc<dyn Packet>>>,
    to_client: RefCell<VecDeque<Rc<dyn Packet>>>,
}

impl PacketQueue {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            to_server: RefCell::new(Default::default()),
            to_client: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn push_to_client(&self, packet: &Rc<dyn Packet>) {
        self.to_client.borrow_mut().push_back(packet.clone());
    }
    pub fn push_to_server(&self, packet: &Rc<dyn Packet>) {
        self.to_server.borrow_mut().push_back(packet.clone());
    }
    pub fn pop_for_client(&self) -> Option<Rc<dyn Packet>> {
        Self::pop(&mut self.to_client.borrow_mut())
    }
    pub fn pop_for_server(&self) -> Option<Rc<dyn Packet>> {
        Self::pop(&mut self.to_server.borrow_mut())
    }
    fn pop(queue: &mut VecDeque<Rc<dyn Packet>>) -> Option<Rc<dyn Packet>> {
        queue.pop_front()
    }
}
