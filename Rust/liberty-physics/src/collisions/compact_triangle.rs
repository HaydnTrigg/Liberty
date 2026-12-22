use std::cell::Cell;
use std::rc::{Rc, Weak};

use crate::collisions::{CompactEdge, CompactLedge};

pub struct CompactTriangle {
    this: Weak<CompactTriangle>,
    edges: [Rc<CompactEdge>; 3],
    compact_ledge: Weak<CompactLedge>,
    triangle_index: i32,
    pierce_index: Cell<i32>,
    material_index: Cell<i32>,
    is_virtual: Cell<bool>,
}

impl CompactTriangle {
    pub fn new(ledge: Weak<CompactLedge>, triangle_index: i32) -> Rc<CompactTriangle> {
        Rc::new_cyclic(|this: &Weak<CompactTriangle>| CompactTriangle {
            this: this.clone(),
            edges: [
                CompactEdge::new(this.clone(), 0),
                CompactEdge::new(this.clone(), 1),
                CompactEdge::new(this.clone(), 2),
            ],
            compact_ledge: ledge,
            triangle_index: triangle_index & 0xfff,
            pierce_index: Cell::new(0),
            material_index: Cell::new(0),
            is_virtual: Cell::new(false),
        })
    }

    pub fn rc(&self) -> Rc<CompactTriangle> {
        self.this.upgrade().unwrap()
    }

    pub fn compact_ledge(&self) -> Rc<CompactLedge> {
        self.compact_ledge
            .upgrade()
            .expect("The referenced object no longer exists.")
    }

    pub fn triangle_index(&self) -> i32 {
        self.triangle_index
    }

    pub fn pierce_index(&self) -> i32 {
        self.pierce_index.get()
    }

    pub fn set_pierce_index(&self, value: i32) {
        self.pierce_index.set(value);
    }

    pub fn material_index(&self) -> i32 {
        self.material_index.get()
    }

    pub fn set_material_index(&self, value: i32) {
        self.material_index.set(value);
    }

    pub fn is_virtual(&self) -> bool {
        self.is_virtual.get()
    }

    pub fn set_is_virtual(&self, value: bool) {
        self.is_virtual.set(value);
    }

    pub fn first_edge(&self) -> Rc<CompactEdge> {
        self.edges[0].clone()
    }

    pub fn get_edge(&self, index: i32) -> Rc<CompactEdge> {
        self.edges[index as usize].clone()
    }
}
