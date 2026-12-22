use crate::common::RdlNode;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct RdlEntry {
    pub this: Weak<Self>,
    pub node: RefCell<Option<Rc<dyn RdlNode>>>,
}

impl RdlEntry {
    pub fn new(other: &Rc<dyn RdlNode>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            node: RefCell::new(RdlNode::clone(&**other)),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        self.clear();
    }
    pub fn delete(&self) {
        self.destruct()
    }
    pub fn clear(&self) {
        let node = self.node.borrow().clone();
        if let Some(node) = node {
            node.delete();
            *self.node.borrow_mut() = None;
        }
    }
    pub fn required_node(&self) -> Rc<dyn RdlNode> {
        self.node
            .borrow()
            .clone()
            .unwrap_or_else(|| panic!("The display list entry is empty."))
    }
    pub fn duplicate(&self) -> Rc<RdlEntry> {
        RdlEntry::new(&self.required_node())
    }
}
