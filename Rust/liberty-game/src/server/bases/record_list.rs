use crate::common::ClientId;
use crate::server::bases::BroadcastRecord;
use crate::server::bases::IBroadcastRecord;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct RecordList<T: ?Sized> {
    pub this: Weak<Self>,
    records: RefCell<Vec<Rc<T>>>,
}

impl<T: BroadcastRecord + IBroadcastRecord + ?Sized + 'static> RecordList<T> {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            records: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn add(&self, record: &Rc<T>, client: ClientId, clients: &[ClientId]) {
        record.broadcast_record_base().client.set(client);
        self.records.borrow_mut().push(record.clone());
        self.send(record, clients);
    }
    pub fn find(&self, id: u32) -> Option<Rc<T>> {
        let records = self.records.borrow().clone();
        records.into_iter().find(|record| record.get_id() == id)
    }
    pub fn remove(&self, id: u32, clients: &[ClientId]) {
        let mut index = 0;
        while index < self.records.borrow().len() {
            let record = self.records.borrow()[index].clone();
            if record.get_id() == id {
                for &recipient in clients {
                    if record.is_for(recipient) {
                        record.unsend(recipient);
                    }
                }
                self.records.borrow_mut().remove(index);
                record.delete();
                return;
            }
            index += 1;
        }
    }
    pub fn update(&self, clients: &[ClientId]) {
        let records = self.records.borrow().clone();
        for record in records {
            if record.broadcast_record_base().changed.get() {
                self.send(&record, clients);
                record.broadcast_record_base().changed.set(false);
            }
        }
    }
    pub fn send_all(&self, recipient: ClientId) {
        let records = self.records.borrow().clone();
        for record in records {
            if record.is_for(recipient) {
                record.send(recipient);
            }
        }
    }
    pub fn get_records(&self) -> Vec<Rc<T>> {
        self.records.borrow().clone()
    }
    fn send(&self, record: &Rc<T>, clients: &[ClientId]) {
        for &recipient in clients {
            if record.is_for(recipient) {
                record.send(recipient);
            }
        }
    }
}
