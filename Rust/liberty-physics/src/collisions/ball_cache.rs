use std::rc::Rc;

use crate::simulation::ObjectCache;

pub struct BallCache {
    pub cache_object: Rc<ObjectCache>,
}
