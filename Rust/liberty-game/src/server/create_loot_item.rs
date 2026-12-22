use crate::common::ArchetypeId;
use crate::common::ObjectId;
use crate::common::StringId;
use liberty_engine::mathematics::Quaternion;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct CreateLootItem {
    pub this: Weak<Self>,
    pub id: Cell<ObjectId>,
    pub contents_archetype_id: Cell<ArchetypeId>,
    pub contents_hit_points: Cell<f32>,
    pub units: Cell<u32>,
    pub archetype_id: Cell<ArchetypeId>,
    pub hit_points: Cell<f32>,
    pub name: Cell<StringId>,
    pub position: Cell<Vector>,
    pub orientation: Cell<Quaternion>,
    pub velocity: Cell<Vector>,
    pub temporary: Cell<bool>,
    pub flagged: Cell<bool>,
}

impl CreateLootItem {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            id: Cell::new(Default::default()),
            contents_archetype_id: Cell::new(Default::default()),
            contents_hit_points: Cell::new(Default::default()),
            units: Cell::new(Default::default()),
            archetype_id: Cell::new(Default::default()),
            hit_points: Cell::new(Default::default()),
            name: Cell::new(Default::default()),
            position: Cell::new(Default::default()),
            orientation: Cell::new(Default::default()),
            velocity: Cell::new(Default::default()),
            temporary: Cell::new(Default::default()),
            flagged: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
