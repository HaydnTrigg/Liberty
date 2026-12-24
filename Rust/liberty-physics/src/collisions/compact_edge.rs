use std::cell::Cell;
use std::rc::{Rc, Weak};

use crate::collisions::{CompactLedge, CompactTriangle};
use crate::utility::WeakLink;
use glam::Vec3;

pub struct CompactEdge {
    this: Weak<CompactEdge>,
    opposite: WeakLink<CompactEdge>,
    triangle: Weak<CompactTriangle>,
    edge_index: i32,
    start_point_index: Cell<i32>,
    is_virtual: Cell<bool>,
}

impl CompactEdge {
    pub fn new(triangle: Weak<CompactTriangle>, edge_index: i32) -> Rc<CompactEdge> {
        Rc::new_cyclic(|this| CompactEdge {
            this: this.clone(),
            opposite: WeakLink::empty(),
            triangle,
            edge_index,
            start_point_index: Cell::new(0),
            is_virtual: Cell::new(false),
        })
    }

    pub fn rc(&self) -> Rc<CompactEdge> {
        self.this.upgrade().unwrap()
    }

    pub fn triangle(&self) -> Rc<CompactTriangle> {
        self.triangle
            .upgrade()
            .expect("The referenced object no longer exists.")
    }

    pub fn edge_index(&self) -> i32 {
        self.edge_index
    }

    pub fn start_point_index(&self) -> i32 {
        self.start_point_index.get()
    }

    pub fn set_start_point_index(&self, value: i32) {
        self.start_point_index.set(value);
    }

    pub fn is_virtual(&self) -> bool {
        self.is_virtual.get()
    }

    pub fn set_is_virtual(&self, value: bool) {
        self.is_virtual.set(value);
    }

    pub fn opposite(&self) -> Rc<CompactEdge> {
        self.opposite
            .try_get()
            .expect("The edge has no opposite edge.")
    }

    pub fn set_opposite(&self, value: &Rc<CompactEdge>) {
        self.opposite.set(value.clone());
    }

    pub fn next(&self) -> Rc<CompactEdge> {
        self.triangle().get_edge(if self.edge_index == 2 {
            0
        } else {
            self.edge_index + 1
        })
    }

    pub fn previous(&self) -> Rc<CompactEdge> {
        self.triangle().get_edge(if self.edge_index == 0 {
            2
        } else {
            self.edge_index - 1
        })
    }

    pub fn compact_ledge(&self) -> Rc<CompactLedge> {
        self.triangle().compact_ledge()
    }

    pub fn get_start_point(&self, ledge: &CompactLedge) -> Vec3 {
        ledge.get_point(self.start_point_index.get())
    }

    pub fn get_start_point_client_data(&self, ledge: &CompactLedge) -> u32 {
        ledge.get_point_client_data(self.start_point_index.get())
    }
}
