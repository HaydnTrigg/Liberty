use std::rc::{Rc, Weak};

use crate::collisions::CompactLedge;
use crate::utility::{FixedArray3, FloatTriple, OptLink};

pub struct CompactLedgeTreeNode {
    this: Weak<CompactLedgeTreeNode>,
    left: OptLink<CompactLedgeTreeNode>,
    right: OptLink<CompactLedgeTreeNode>,

    pub center: FloatTriple,

    pub radius: f32,

    pub box_sizes: FixedArray3<u8>,

    compact_hull: OptLink<CompactLedge>,
}

impl CompactLedgeTreeNode {
    pub fn new(
        center: FloatTriple,
        radius: f32,
        box_sizes: FixedArray3<u8>,
    ) -> Rc<CompactLedgeTreeNode> {
        Rc::new_cyclic(|this| CompactLedgeTreeNode {
            this: this.clone(),
            left: OptLink::none(),
            right: OptLink::none(),
            center,
            radius,
            box_sizes,
            compact_hull: OptLink::none(),
        })
    }

    pub fn rc(&self) -> Rc<CompactLedgeTreeNode> {
        self.this.upgrade().unwrap()
    }

    pub fn set_sons(
        &self,
        left_son: Rc<CompactLedgeTreeNode>,
        right_son: Option<Rc<CompactLedgeTreeNode>>,
    ) {
        self.left.set(Some(left_son));
        self.right.set(right_son);
    }

    pub fn compact_hull(&self) -> Option<Rc<CompactLedge>> {
        self.compact_hull.get()
    }

    pub fn set_compact_hull(&self, value: Option<Rc<CompactLedge>>) {
        self.compact_hull.set(value);
    }

    pub fn compact_ledge(&self) -> Rc<CompactLedge> {
        self.compact_hull.require("The node has no ledge.")
    }

    pub fn left_son(&self) -> Rc<CompactLedgeTreeNode> {
        self.left.require("The node has no sons.")
    }

    pub fn right_son(&self) -> Rc<CompactLedgeTreeNode> {
        self.right.require("The node has no sons.")
    }

    pub fn is_terminal(&self) -> bool {
        self.right.is_none()
    }
}
