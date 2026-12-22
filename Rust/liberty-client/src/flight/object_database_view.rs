use crate::flight::ClientGameObject;
use crate::flight::CurrentSystem;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::flight::ObjectList;
use liberty_game::common::ObjectId;
use liberty_game::common::ObjectTypeSet;
use liberty_game::common::SpaceObject;
use liberty_game::common::SpaceObjectDatabase;
use liberty_game::common::SpaceObjectDatabaseBase;
use liberty_game::common::SpaceObjectDatabaseIterator;
use liberty_game::common::SpatialPartition;
use liberty_game::common::UniverseStarSystem;
use std::any::Any;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ObjectDatabaseView {
    pub this: Weak<Self>,
    pub base: SpaceObjectDatabaseBase,
}

impl ObjectDatabaseView {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: SpaceObjectDatabaseBase::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn next_in(
        types: ObjectTypeSet,
        objects: &Rc<ObjectList>,
        node: &mut Option<Rc<dyn Any>>,
        list: &mut Option<Rc<dyn Any>>,
    ) -> Option<Rc<dyn SpaceObject>> {
        if list
            .as_ref()
            .is_some_and(|list| !std::ptr::addr_eq(Rc::as_ptr(list), Rc::as_ptr(objects)))
        {
            return None;
        }

        let mut cursor = node.as_ref().map(|node| {
            node.downcast_ref::<Rc<dyn ClientGameObject>>()
                .expect("Specified cast is not valid.")
                .clone()
        });
        let mut object = objects.next(&mut cursor);
        while let Some(current) = &object {
            if types.contains(
                current
                    .required_common_object()
                    .as_simple_object()
                    .expect("Specified cast is not valid.")
                    .simple_object_base()
                    .r#type
                    .get(),
            ) {
                break;
            }
            object = objects.next(&mut cursor);
        }
        if object.is_some() {
            *node = cursor.map(|cursor| Rc::new(cursor) as Rc<dyn Any>);
            *list = Some(objects.clone());
        } else {
            *node = None;
            *list = None;
        }
        object.map(|object| object as Rc<dyn SpaceObject>)
    }
}

impl SpaceObjectDatabase for ObjectDatabaseView {
    fn space_object_database_base(&self) -> &SpaceObjectDatabaseBase {
        &self.base
    }
    fn space_object_database_rc(&self) -> Rc<dyn SpaceObjectDatabase> {
        self.rc()
    }
    fn traverse(&self, iterator: &Rc<SpaceObjectDatabaseIterator>) -> Option<Rc<dyn SpaceObject>> {
        let mut object = None;
        for (types, kind) in ObjectDatabase::traverse_order() {
            if iterator.types.get().overlaps(types) && object.is_none() {
                let mut node = iterator.node.borrow().clone();
                let mut list = iterator.list.borrow().clone();
                object = Self::next_in(
                    iterator.types.get(),
                    &ObjectDatabase::list(kind),
                    &mut node,
                    &mut list,
                );
                *iterator.node.borrow_mut() = node;
                *iterator.list.borrow_mut() = list;
            }
        }
        object
    }
    fn find_object(&self, id: ObjectId) -> Option<Rc<dyn SpaceObject>> {
        ObjectDatabase::find_by_id(id, ObjectKind::Any).map(|object| object as Rc<dyn SpaceObject>)
    }
    fn get_system(&self) -> Option<Rc<dyn UniverseStarSystem>> {
        CurrentSystem::system()
    }
    fn get_spatial(
        &self,
        types: ObjectTypeSet,
    ) -> Option<Rc<dyn SpatialPartition<dyn SpaceObject>>> {
        if types.overlaps(ObjectTypeSet::solars()) {
            ObjectDatabase::spatial_index()
        } else {
            None
        }
    }
}
