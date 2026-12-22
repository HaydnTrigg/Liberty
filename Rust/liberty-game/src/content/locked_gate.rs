use crate::common::ClientId;
use crate::common::ObjectId;
use crate::content::VectorSet;
use std::rc::Rc;
use std::rc::Weak;

pub struct LockedGate {
    pub this: Weak<Self>,
    pub gate: ObjectId,
    pub clients: Rc<VectorSet<ClientId>>,
}

impl LockedGate {
    pub fn new(gate: ObjectId, clients: &Rc<VectorSet<ClientId>>) -> Rc<Self> {
        let values = clients.base.borrow().clone();
        let locked = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            gate,
            clients: VectorSet::new(),
        });
        locked.clients.base.borrow_mut().clear();
        locked.clients.base.borrow_mut().extend(values);
        locked
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn is_locked(&self, client: ClientId) -> bool {
        let clients = self.clients.base.borrow();
        clients.contains(&ClientId::all()) || clients.contains(&client)
    }
}
