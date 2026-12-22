use std::rc::Rc;

use crate::collisions::{CompactEdge, SynapsePolygonStatus};

#[derive(Clone, Default)]
pub struct MinimizerLoopEntry {
    pub first_edge: Option<Rc<CompactEdge>>,
    pub first_status: SynapsePolygonStatus,
    pub second_edge: Option<Rc<CompactEdge>>,
    pub second_status: SynapsePolygonStatus,
}
