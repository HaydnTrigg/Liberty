use std::cell::Cell;
use std::rc::{Rc, Weak};

use crate::collisions::{CompactLedgeTreeNode, CompactTriangle};
use crate::utility::OptWeakLink;
use glam::{Vec3, Vec4};

pub struct CompactLedge {
    this: Weak<CompactLedge>,
    points: Rc<[Vec4]>,
    first_point: i32,
    triangles: Vec<Rc<CompactTriangle>>,
    ledge_tree_node: OptWeakLink<CompactLedgeTreeNode>,
    pub has_children: Cell<bool>,
    triangle_count: i32,
    client_data: Cell<i32>,
}

impl CompactLedge {
    pub const BOUNDING_BOX_STEP_SIZE: f32 = 1.0 / 250.0;
    pub const BOUNDING_BOX_DIRECTION_COUNT: i32 = 3;

    pub fn new(triangle_count: i32, points: Rc<[Vec4]>, first_point: i32) -> Rc<CompactLedge> {
        CompactLedge::new_allocated(triangle_count, triangle_count, points, first_point)
    }

    pub fn new_allocated(
        triangle_count: i32,
        allocated_triangle_count: i32,
        points: Rc<[Vec4]>,
        first_point: i32,
    ) -> Rc<CompactLedge> {
        Rc::new_cyclic(|this: &Weak<CompactLedge>| CompactLedge {
            this: this.clone(),
            points,
            first_point,
            triangles: (0..allocated_triangle_count)
                .map(|triangle_index| CompactTriangle::new(this.clone(), triangle_index))
                .collect(),
            ledge_tree_node: OptWeakLink::none(),
            has_children: Cell::new(false),
            triangle_count,
            client_data: Cell::new(0),
        })
    }

    pub fn rc(&self) -> Rc<CompactLedge> {
        self.this.upgrade().unwrap()
    }

    pub fn triangle_count(&self) -> i32 {
        self.triangle_count
    }

    pub fn client_data(&self) -> i32 {
        self.client_data.get()
    }

    pub fn set_client_data(&self, value: i32) {
        self.client_data.set(value);
    }

    pub fn first_triangle(&self) -> Rc<CompactTriangle> {
        self.triangles[0].clone()
    }

    pub fn ledge_tree_node(&self) -> Rc<CompactLedgeTreeNode> {
        self.ledge_tree_node.require("The ledge is not a hull.")
    }

    pub fn get_point(&self, index: i32) -> Vec3 {
        self.points[(self.first_point + index) as usize].truncate()
    }

    pub fn get_point_client_data(&self, index: i32) -> u32 {
        self.points[(self.first_point + index) as usize].w.to_bits()
    }

    pub fn get_triangle(&self, index: i32) -> Rc<CompactTriangle> {
        self.triangles[index as usize].clone()
    }

    pub fn is_terminal(&self) -> bool {
        !self.has_children.get()
    }

    pub fn set_ledge_tree_node(&self, node: &Rc<CompactLedgeTreeNode>, node_offset: i32) {
        self.ledge_tree_node.set(Some(node.clone()));
        self.client_data.set(node_offset);
    }
}
