use crate::common::ObjectId;
use crate::content::comms::GcsLine;
use crate::content::comms::GcsLineBase;
use crate::content::systems::SystemInfo;
use std::rc::Rc;

#[derive(Default)]
pub struct GcsCopyableLineBase {
    pub base: GcsLineBase,
}

impl GcsCopyableLineBase {
    pub fn new(system: Option<&Rc<SystemInfo>>, sender: ObjectId, receiver: ObjectId) -> Self {
        Self {
            base: GcsLineBase::new(system.cloned(), sender, receiver),
        }
    }
}

pub trait GcsCopyableLine: GcsLine {
    fn gcs_copyable_line_base(&self) -> &GcsCopyableLineBase;
    fn gcs_copyable_line_rc(&self) -> Rc<dyn GcsCopyableLine>;
    fn clone_line(&self) -> Rc<dyn GcsCopyableLine>;
}
