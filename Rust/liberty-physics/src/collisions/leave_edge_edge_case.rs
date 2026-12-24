use std::rc::Rc;

use crate::collisions::{CompactEdge, LedgePointCache};
use glam::Vec3;

#[derive(Clone, Default)]
pub struct LeaveEdgeEdgeCase {
    pub face: Option<Rc<CompactEdge>>,
    pub point: Option<Rc<CompactEdge>>,
    pub point_in_face_space: Vec3,
    pub point_cache: Option<Rc<LedgePointCache>>,
    pub face_cache: Option<Rc<LedgePointCache>>,
    pub normal_in_face_space: Vec3,
    pub hesse_in_face_space: Vec3,
}
