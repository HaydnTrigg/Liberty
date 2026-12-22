use crate::common::BaseWatcher;
use crate::common::GeometrySphere;
use crate::common::ObjectTypeSet;
use crate::common::SpaceObject;
use crate::common::SpaceObjectDatabase;
use crate::common::SpaceObjectDatabaseIterator;
use crate::common::SpatialPartitionQueryResult;
use crate::common::Watcher;
use liberty_engine::mathematics::Vector;
use std::any::Any;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ScanList {
    pub this: Weak<Self>,
    pub objects: Vec<Rc<Watcher<Rc<dyn SpaceObject>>>>,
    pub count: Cell<i32>,
    pub capacity: Cell<i32>,
    found: Rc<SpatialPartitionQueryResult<dyn SpaceObject>>,
    iterator: Rc<SpaceObjectDatabaseIterator>,
}

impl ScanList {
    const MAX_OBJECT_COUNT: i32 = 256;
    pub fn new() -> Rc<Self> {
        let value = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            objects: (0..Self::MAX_OBJECT_COUNT)
                .map(|_| Watcher::new(None))
                .collect(),
            count: Cell::new(0),
            capacity: Cell::new(0),
            found: SpatialPartitionQueryResult::new(),
            iterator: SpaceObjectDatabaseIterator::new(),
        });
        value.reset();
        value
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        for watcher_index in (0..self.objects.len()).rev() {
            BaseWatcher::delete(&*self.objects[watcher_index]);
        }
    }
    pub fn delete(&self) {
        self.destruct()
    }
    pub fn reset(&self) {
        self.count.set(0);
        self.capacity.set(Self::MAX_OBJECT_COUNT);
    }
    pub fn add_in_range(
        &self,
        position: Vector,
        range: f32,
        database: &Rc<dyn SpaceObjectDatabase>,
        types: ObjectTypeSet,
        filter: &Rc<dyn ScanListIFilter>,
    ) {
        let range_squared = range * range;
        if types.overlaps(ObjectTypeSet::solars())
            && let Some(spatial) = database.get_spatial(ObjectTypeSet::solars())
        {
            let found = &self.found;
            found.clear();
            if spatial.query(
                GeometrySphere::new_sphere_center_sphere_radius(position, range),
                found,
            ) > 0
            {
                let mut found_index = 0u32;
                while found_index < found.count.get() && self.count.get() < self.capacity.get() {
                    let solar = found.require(found_index);
                    if filter.accepts(&solar) {
                        let count = self.count.get();
                        self.count.set(count + 1);
                        self.objects[count as usize].copy_from(Some(&solar));
                    }
                    found_index += 1;
                }
            }
        }
        let iterator = &self.iterator;
        *iterator.list.borrow_mut() = None;
        *iterator.node.borrow_mut() = None;
        iterator.index.set(0);
        iterator.types.set(types.except(ObjectTypeSet::solars()));
        let mut candidate = database.traverse(iterator);
        while let Some(current) = candidate {
            let delta = current.get_position() - position;
            if delta.x * delta.x + delta.y * delta.y + delta.z * delta.z < range_squared {
                if self.count.get() >= self.capacity.get() {
                    break;
                }
                if filter.accepts(&current) {
                    let count = self.count.get();
                    self.count.set(count + 1);
                    self.objects[count as usize].copy_from(Some(&current));
                }
            }
            candidate = database.traverse(iterator);
        }
    }
}

pub trait ScanListIFilter: Any {
    fn accepts(&self, candidate: &Rc<dyn SpaceObject>) -> bool;
}
