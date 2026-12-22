use crate::common::IdString;
use crate::content::DirectiveList;
use crate::content::VectorSet;
use crate::content::meta_behaviors::MetaBehavior;
use crate::server::ShipAiDirectivePriority;
use liberty_engine::mathematics::Transform;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub type WeightedShipClasses = (Rc<VectorSet<u32>>, f32);

pub struct MissionStoredEncounter {
    pub this: Weak<Self>,
    pub owner: Cell<IdString>,
    pub leader: Cell<i32>,
    pub transform: Cell<Transform>,
    pub ship_count: Cell<i32>,
    pub ship_types: RefCell<Vec<WeightedShipClasses>>,
    pub names: RefCell<Vec<String>>,
    pub objectives: Rc<DirectiveList>,
    pub behavior: RefCell<Option<Rc<dyn MetaBehavior>>>,
    pub object_list_priority: Cell<ShipAiDirectivePriority>,
}

impl MissionStoredEncounter {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            owner: Cell::new(IdString::new()),
            leader: Cell::new(-1),
            transform: Cell::new(Transform::identity()),
            ship_count: Cell::new(0),
            ship_types: RefCell::new(Vec::new()),
            names: RefCell::new(Vec::new()),
            objectives: DirectiveList::new(),
            behavior: RefCell::new(None),
            object_list_priority: Cell::new(ShipAiDirectivePriority::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        self.objectives.base.borrow_mut().clear();
    }
    pub fn delete(&self) {
        self.destruct()
    }
}
