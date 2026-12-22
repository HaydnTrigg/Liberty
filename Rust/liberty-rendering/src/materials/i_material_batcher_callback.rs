use std::rc::Rc;

use crate::materials::IBatchClient;

pub trait IMaterialBatcherCallback {
    fn begin_primitive(&self, client: Option<&Rc<dyn IBatchClient>>);
}
