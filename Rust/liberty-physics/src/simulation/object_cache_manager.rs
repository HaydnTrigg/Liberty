use std::cell::Cell;
use std::rc::{Rc, Weak};

use crate::simulation::*;

pub struct ObjectCacheManager {
    this: Weak<ObjectCacheManager>,
    pub cache_object_count: Cell<i32>,
    pub reuse_loop_index: Cell<i32>,
    pub cache_objects: Vec<Rc<ObjectCache>>,
}

impl ObjectCacheManager {
    pub fn new(number_of_cache_elements: i32) -> Rc<ObjectCacheManager> {
        Rc::new_cyclic(|this| ObjectCacheManager {
            this: this.clone(),
            cache_object_count: Cell::new(number_of_cache_elements),
            cache_objects: (0..number_of_cache_elements)
                .map(|_| ObjectCache::new())
                .collect(),
            reuse_loop_index: Cell::new(0),
        })
    }

    pub fn rc(&self) -> Rc<ObjectCacheManager> {
        self.this.upgrade().unwrap()
    }

    pub fn cache_object_at(&self, index: i32) -> Rc<ObjectCache> {
        self.cache_objects[index as usize].clone()
    }

    pub fn invalid_cache_object(real_object: &RealObject) {
        if let Some(cache_object) = real_object.cache_object.get() {
            cache_object.real_object.set(None);
            real_object.cache_object.set(None);
        }
    }

    pub fn get_cache_object(&self, real_object: &Rc<RealObject>) -> Rc<ObjectCache> {
        let mut cache;
        loop {
            cache = self.cache_object_at(self.reuse_loop_index.get());
            if cache.reference_count.get() == 0 {
                break;
            }
            self.reuse_loop_index
                .set((self.reuse_loop_index.get() + 1) & (self.cache_object_count.get() - 1));
        }
        self.reuse_loop_index
            .set((self.reuse_loop_index.get() + 1) & (self.cache_object_count.get() - 1));
        let previous_object = cache.real_object.get();
        if let Some(previous_object) = previous_object {
            ObjectCacheManager::invalid_cache_object(&previous_object);
        }
        cache.real_object.set(Some(real_object.clone()));
        real_object.cache_object.set(Some(cache.clone()));

        cache.valid_until_time_code.set(0);
        if !real_object.flags.get().object_movement_state.is_simulated() {
            cache.update_cache_object();
        }

        cache
    }

    pub fn delete(&self) {
        let mut cache_index = 0;
        while cache_index < self.cache_object_count.get() {
            let cache = self.cache_object_at(cache_index);
            if let Some(real_object) = cache.real_object.get() {
                ObjectCacheManager::invalid_cache_object(&real_object);
            }
            cache_index += 1;
        }
    }
}
