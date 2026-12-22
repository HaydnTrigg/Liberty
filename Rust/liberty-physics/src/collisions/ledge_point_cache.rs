use std::rc::Rc;

use crate::collisions::{CompactLedge, RealSynapse};
use crate::simulation::{ObjectCache, RealObject};
use crate::utility::OptLink;

pub struct LedgePointCache {
    pub compact_ledge: Rc<CompactLedge>,
    pub cache_object: Rc<ObjectCache>,
    pub owner_object: Rc<RealObject>,
    synapse: OptLink<RealSynapse>,
}

impl LedgePointCache {
    pub fn synapse(&self) -> Rc<RealSynapse> {
        self.synapse.require("The cache works for no synapse.")
    }

    pub fn set_synapse(&self, value: Rc<RealSynapse>) {
        self.synapse.set(Some(value));
    }

    pub fn remove_reference(&self) {
        self.cache_object.remove_reference();
    }

    pub fn new(real_object: &Rc<RealObject>, ledge: &Rc<CompactLedge>) -> Rc<LedgePointCache> {
        Rc::new(LedgePointCache {
            compact_ledge: ledge.clone(),
            cache_object: real_object.get_cache_object(),
            owner_object: real_object.clone(),
            synapse: OptLink::none(),
        })
    }
}
