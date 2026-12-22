use std::rc::Rc;

use crate::simulation::*;
use crate::utility::*;

pub struct FrictionHash {
    pub store: ValueHashStore<Rc<FrictionSystem>, Option<Rc<FrictionInfoForCore>>>,
}

impl FrictionHash {
    pub fn new(size: i32) -> FrictionHash {
        FrictionHash {
            store: ValueHashStore::new(size),
        }
    }

    pub fn add_friction_info(&mut self, friction_info: &Rc<FrictionInfoForCore>) {
        self.store.add(
            friction_info.owner_system.get(),
            Some(friction_info.clone()),
        );
    }

    pub fn remove_friction_info(
        &mut self,
        friction_info: &Rc<FrictionInfoForCore>,
    ) -> Rc<FrictionInfoForCore> {
        self.store
            .remove(&friction_info.owner_system.get())
            .expect("The friction info is not in the hash.")
    }

    pub fn find_friction_info(
        &self,
        friction_system: &Rc<FrictionSystem>,
    ) -> Option<Rc<FrictionInfoForCore>> {
        self.store.find(friction_system)
    }

    pub fn delete(&mut self) {
        self.store.delete();
    }
}
