use crate::LinkedList;
use crate::LinkedListNode;
use crate::common::ObjectId;
use indexmap::IndexMap;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct LabelObjects {
    pub this: Weak<Self>,
    labels: RefCell<IndexMap<u32, LinkedList<ObjectId>>>,
}

impl LabelObjects {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            labels: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn add(&self, label: u32, object: ObjectId) {
        let mut labels = self.labels.borrow_mut();
        labels.entry(label).or_default().add_last(object);
    }
    pub fn first(&self, label: u32) -> Option<Rc<LinkedListNode<ObjectId>>> {
        self.labels
            .borrow()
            .get(&label)
            .and_then(|objects| objects.first())
    }
    pub fn count(&self, label: u32) -> i32 {
        self.labels
            .borrow()
            .get(&label)
            .map_or(0, |objects| objects.count())
    }
    pub fn remove(&self, object: ObjectId) {
        let labels = self.labels.borrow();
        for objects in labels.values() {
            let mut node = objects.first();
            while let Some(current) = node {
                let next = current.next();
                if current.value() == object {
                    objects.remove_node(&current);
                }
                node = next;
            }
        }
    }
}
