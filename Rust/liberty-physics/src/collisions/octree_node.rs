use std::cell::{Cell, RefCell};
use std::rc::{Rc, Weak};

use crate::collisions::{OctreeElement, OctreeNodeData};
use crate::utility::{ListExtensions, OptWeakLink};

pub struct OctreeNode {
    this: Weak<OctreeNode>,
    pub data: Cell<OctreeNodeData>,
    pub parent: OptWeakLink<OctreeNode>,
    pub children: RefCell<Vec<Rc<OctreeNode>>>,
    pub elements: RefCell<Vec<Rc<OctreeElement>>>,
}

impl OctreeNode {
    pub fn rc(&self) -> Rc<OctreeNode> {
        self.this.upgrade().unwrap()
    }

    pub fn new() -> Rc<OctreeNode> {
        Rc::new_cyclic(|this| OctreeNode {
            this: this.clone(),
            data: Cell::new(OctreeNodeData::default()),
            parent: OptWeakLink::none(),
            children: RefCell::new(Vec::new()),
            elements: RefCell::new(Vec::new()),
        })
    }

    pub fn delete(&self) {
        if let Some(parent) = self.parent.get() {
            parent.children.borrow_mut().remove_last(&self.rc());
        }
        while !self.children.borrow().is_empty() {
            let child = self.children.borrow()[0].clone();
            child.delete();
        }
    }
}
