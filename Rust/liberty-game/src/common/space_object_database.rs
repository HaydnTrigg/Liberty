use crate::common::ObjectId;
use crate::common::ObjectTypeSet;
use crate::common::SpaceObject;
use crate::common::SpatialPartition;
use crate::common::UniverseStarSystem;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SpaceObjectDatabaseBase;

impl SpaceObjectDatabaseBase {
    pub fn new() -> Self {
        Self
    }
}

pub trait SpaceObjectDatabase: Any {
    fn space_object_database_base(&self) -> &SpaceObjectDatabaseBase;
    fn space_object_database_rc(&self) -> Rc<dyn SpaceObjectDatabase>;
    fn traverse(&self, iterator: &Rc<SpaceObjectDatabaseIterator>) -> Option<Rc<dyn SpaceObject>>;
    fn find_object(&self, id: ObjectId) -> Option<Rc<dyn SpaceObject>>;
    fn require_object(&self, id: ObjectId) -> Rc<dyn SpaceObject> {
        self.find_object(id)
            .unwrap_or_else(|| panic!("The object database has no such object."))
    }
    fn get_system(&self) -> Option<Rc<dyn UniverseStarSystem>>;
    fn required_system(&self) -> Rc<dyn UniverseStarSystem> {
        self.get_system()
            .unwrap_or_else(|| panic!("The object database has no star system."))
    }
    fn get_spatial(
        &self,
        types: ObjectTypeSet,
    ) -> Option<Rc<dyn SpatialPartition<dyn SpaceObject>>> {
        space_object_database_get_spatial(self, types)
    }
    fn require_spatial(&self, types: ObjectTypeSet) -> Rc<dyn SpatialPartition<dyn SpaceObject>> {
        self.get_spatial(types)
            .unwrap_or_else(|| panic!("The objects of the types have no spatial index."))
    }
}

pub fn space_object_database_get_spatial<This: SpaceObjectDatabase + ?Sized>(
    _this: &This,
    _types: ObjectTypeSet,
) -> Option<Rc<dyn SpatialPartition<dyn SpaceObject>>> {
    None
}

#[derive(Default)]
pub struct SpaceObjectDatabaseIterator {
    pub this: Weak<Self>,
    pub node: RefCell<Option<Rc<dyn Any>>>,
    pub list: RefCell<Option<Rc<dyn Any>>>,
    pub index: Cell<i32>,
    pub types: Cell<ObjectTypeSet>,
}

impl SpaceObjectDatabaseIterator {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            node: RefCell::new(Default::default()),
            list: RefCell::new(Default::default()),
            index: Cell::new(Default::default()),
            types: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
