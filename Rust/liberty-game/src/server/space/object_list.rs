use crate::common::ObjectId;
use crate::common::ObjectTypeSet;
use crate::common::ReadOnlySpaceObject;
use crate::server::ServerModule;
use crate::server::StarSystem;
use crate::server::space::ServerObject;
use indexmap::IndexMap;
use liberty_engine::mathematics::Vector;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;
use std::vec::IntoIter;

#[derive(Default)]
pub struct ObjectList {
    pub this: Weak<Self>,
    objects: RefCell<Vec<Rc<dyn ServerObject>>>,
    by_id: RefCell<IndexMap<ObjectId, Rc<dyn ServerObject>>>,
}

impl ObjectList {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            objects: RefCell::new(Default::default()),
            by_id: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn count(&self) -> i32 {
        self.objects.borrow().len() as i32
    }
    pub fn get(&self, index: i32) -> Rc<dyn ServerObject> {
        self.objects.borrow()[index as usize].clone()
    }
    pub fn get_enumerator(&self) -> IntoIter<Rc<dyn ServerObject>> {
        self.objects.borrow().clone().into_iter()
    }
    pub fn find(&self, id: ObjectId) -> Option<Rc<dyn ServerObject>> {
        self.by_id.borrow().get(&id).cloned()
    }
    pub fn find_match(
        &self,
        r#match: &mut dyn FnMut(&Rc<dyn ServerObject>) -> bool,
    ) -> Option<Rc<dyn ServerObject>> {
        let objects = self.objects.borrow().clone();
        objects.into_iter().find(|object| r#match(object))
    }
    pub fn update(&self, delta: f32, dead: &RefCell<Vec<Rc<dyn ServerObject>>>) {
        let mut index = 0;
        while index < self.count() {
            let object = self.get(index);
            if !object.update(delta) {
                self.remove(&object);
                dead.borrow_mut().push(object.clone());
            }
            if index < self.count() && Rc::ptr_eq(&self.get(index), &object) {
                index += 1;
            }
        }
    }
    pub fn find_span_u32_vector_f32_object_type_set(
        &self,
        ids: &mut [ObjectId],
        max_ids: u32,
        position: Vector,
        radius: f32,
        types: ObjectTypeSet,
    ) -> u32 {
        let radius_squared = radius * radius;
        let mut count: u32 = 0;
        let mut index = 0;
        while count < max_ids && index < self.count() {
            let object = self.get(index);
            index += 1;
            let Some(simple) = ReadOnlySpaceObject::get_common_object(object.as_ref())
                .and_then(|common| StarSystem::as_simple_object(&common))
            else {
                continue;
            };
            if !types.contains(simple.get_object_type()) {
                continue;
            }

            if types.overlaps(ObjectTypeSet::ships()) && object.is_dead() {
                continue;
            }

            if (radius as f64) < 0.0
                || (position - simple.get_position()).magnitude_squared() <= radius_squared
            {
                ids[count as usize] = simple.get_id();
                count += 1;
            }
        }
        count
    }
    pub fn count_of_type(&self, types: ObjectTypeSet) -> u32 {
        let mut matching: u32 = 0;
        for object in self.get_enumerator() {
            if types.contains(object.get_object_type()) {
                matching += 1;
            }
        }
        matching
    }
    pub fn add_object(&self, object: Rc<dyn ServerObject>) {
        debug_assert!(
            object.link().common_object().is_some(),
            "adding a null cobject to ObjectList"
        );

        let id = object.get_id();
        if id != ObjectId::none() {
            let module = ServerModule::current();
            if id.is_static() {
                module
                    .global_solar_map
                    .borrow_mut()
                    .insert(id, object.clone());
            } else {
                module
                    .global_non_solar_map
                    .borrow_mut()
                    .insert(id, object.clone());
            }
            self.by_id
                .borrow_mut()
                .entry(id)
                .or_insert_with(|| object.clone());
        }
        self.objects.borrow_mut().push(object.clone());
        *object.server_object_base().list.borrow_mut() = Some(self.rc());
    }
    pub fn remove(&self, object: &Rc<dyn ServerObject>) -> bool {
        let position = self
            .objects
            .borrow()
            .iter()
            .position(|listed| Rc::ptr_eq(listed, object));
        let Some(position) = position else {
            return false;
        };
        self.objects.borrow_mut().remove(position);
        *object.server_object_base().list.borrow_mut() = None;
        let id = object.get_id();
        let found = self.by_id.borrow().get(&id).cloned();
        if let Some(found) = found
            && Rc::ptr_eq(&found, object)
        {
            self.by_id.borrow_mut().shift_remove(&id);
        }
        true
    }
    pub fn delete_all(&self) {
        let objects = self.objects.borrow().clone();
        for object in &objects {
            *object.server_object_base().list.borrow_mut() = None;
        }
        self.by_id.borrow_mut().clear();
        let mut objects = std::mem::take(&mut *self.objects.borrow_mut());
        StarSystem::delete_objects(&mut objects);
    }
}
