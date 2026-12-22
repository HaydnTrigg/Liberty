use crate::flight::GameLight;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct LightTree {
    pub this: Weak<Self>,
    pub entries: Vec<Rc<LightTreeEntry>>,
    pub free_entries: RefCell<Option<Rc<LightTreeEntry>>>,
    pub nodes: Vec<Rc<LightTreeNode>>,
    pub free_nodes: RefCell<Option<Rc<LightTreeNode>>>,
    pub root: Rc<LightTreeNode>,
    pub root_side_length: Cell<i32>,
}

impl LightTree {
    pub const CAPACITY: i32 = 256;
    pub fn new() -> Rc<Self> {
        let tree = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            entries: (0..Self::CAPACITY).map(|_| LightTreeEntry::new()).collect(),
            free_entries: RefCell::new(None),
            nodes: (0..Self::CAPACITY).map(|_| LightTreeNode::new()).collect(),
            free_nodes: RefCell::new(None),
            root: LightTreeNode::new(),
            root_side_length: Cell::new(36000),
        });
        tree.clear();
        tree
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn clear(&self) {
        self.root.children.borrow_mut().fill(None);
        *self.root.entries.borrow_mut() = None;
        self.root.x.set(0);
        self.root.z.set(0);
        self.root.half_side.set(self.root_side_length.get() / 2);

        let mut free_entries = None;
        for entry in &self.entries {
            *entry.next.borrow_mut() = free_entries;
            free_entries = Some(entry.clone());
        }
        *self.free_entries.borrow_mut() = free_entries;

        let mut free_nodes = None;
        for node in &self.nodes {
            node.children.borrow_mut()[0] = free_nodes;
            free_nodes = Some(node.clone());
        }
        *self.free_nodes.borrow_mut() = free_nodes;
    }
    pub fn new_node(&self) -> Option<Rc<LightTreeNode>> {
        let node = self.free_nodes.borrow_mut().take();
        if let Some(node) = &node {
            *self.free_nodes.borrow_mut() = node.children.borrow_mut()[0].take();
            node.children.borrow_mut().fill(None);
            *node.entries.borrow_mut() = None;
        }
        node
    }
    pub fn get_child(
        &self,
        node: &Rc<LightTreeNode>,
        index: i32,
        side_x: i32,
        side_z: i32,
    ) -> Option<Rc<LightTreeNode>> {
        let child = node.children.borrow()[index as usize].clone();
        if child.is_some() {
            return child;
        }
        let child = self.new_node()?;
        node.children.borrow_mut()[index as usize] = Some(child.clone());
        child.half_side.set(node.half_side.get() / 2);
        child.x.set(node.x.get() + side_x * child.half_side.get());
        child.z.set(node.z.get() + side_z * child.half_side.get());
        Some(child)
    }
    pub fn insert(&self, node: &Rc<LightTreeNode>, entry: &Rc<LightTreeEntry>) {
        if node.half_side.get() >= entry.radius.get() {
            let radius = entry.radius.get();
            let offset_x = entry.x.get().wrapping_sub(node.x.get());
            let offset_z = entry.z.get().wrapping_sub(node.z.get());
            let insert_below = |index: i32, side_x: i32, side_z: i32| {
                if let Some(child) = self.get_child(node, index, side_x, side_z) {
                    self.insert(&child, entry);
                }
            };
            if offset_x < radius {
                if offset_z < radius {
                    insert_below(1, -1, -1);
                }
                if offset_z.wrapping_neg() < radius {
                    insert_below(3, -1, 1);
                }
            }
            if offset_x.wrapping_neg() < radius {
                if offset_z < radius {
                    insert_below(0, 1, -1);
                }
                if offset_z.wrapping_neg() < radius {
                    insert_below(2, 1, 1);
                }
            }
        } else {
            let slot = self.free_entries.borrow().clone();
            if let Some(slot) = slot {
                let next = slot.next.borrow_mut().take();
                *self.free_entries.borrow_mut() = next;
                slot.copy_from(entry);
                let entries = node.entries.borrow_mut().take();
                *slot.next.borrow_mut() = entries;
                *node.entries.borrow_mut() = Some(slot);
            }
        }
    }
    pub fn collect(
        &self,
        found: &mut Vec<Rc<LightTreeNode>>,
        node: Option<&Rc<LightTreeNode>>,
        area: &Rc<LightTreeEntry>,
    ) {
        let Some(node) = node else {
            return;
        };

        if node.entries.borrow().is_some() {
            found.push(node.clone());
        }

        let offset_x = area.x.get().wrapping_sub(node.x.get());
        let offset_z = area.z.get().wrapping_sub(node.z.get());
        let radius = area.radius.get();
        let children = node.children.borrow();
        if offset_x < radius {
            if offset_z < radius {
                self.collect(found, children[1].as_ref(), area);
            }
            if offset_z.wrapping_neg() < radius {
                self.collect(found, children[3].as_ref(), area);
            }
        }
        if offset_x.wrapping_neg() < radius {
            if offset_z < radius {
                self.collect(found, children[0].as_ref(), area);
            }
            if offset_z.wrapping_neg() < radius {
                self.collect(found, children[2].as_ref(), area);
            }
        }
    }
}

#[derive(Default)]
pub struct LightTreeEntry {
    pub this: Weak<Self>,
    pub next: RefCell<Option<Rc<LightTreeEntry>>>,
    pub light: RefCell<Option<Rc<dyn GameLight>>>,
    pub x: Cell<i32>,
    pub z: Cell<i32>,
    pub radius: Cell<i32>,
}

impl LightTreeEntry {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            next: RefCell::new(Default::default()),
            light: RefCell::new(Default::default()),
            x: Cell::new(Default::default()),
            z: Cell::new(Default::default()),
            radius: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from(&self, other: &Rc<LightTreeEntry>) {
        let next = other.next.borrow().clone();
        *self.next.borrow_mut() = next;
        let light = other.light.borrow().clone();
        *self.light.borrow_mut() = light;
        self.x.set(other.x.get());
        self.z.set(other.z.get());
        self.radius.set(other.radius.get());
    }
}

#[derive(Default)]
pub struct LightTreeNode {
    pub this: Weak<Self>,
    pub children: RefCell<Vec<Option<Rc<LightTreeNode>>>>,
    pub entries: RefCell<Option<Rc<LightTreeEntry>>>,
    pub x: Cell<i32>,
    pub z: Cell<i32>,
    pub half_side: Cell<i32>,
}

impl LightTreeNode {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            children: RefCell::new(vec![None; 4]),
            ..Default::default()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
