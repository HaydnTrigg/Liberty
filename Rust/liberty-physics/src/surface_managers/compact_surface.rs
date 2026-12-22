use std::rc::Rc;

use crate::collisions::CompactLedgeTreeNode;
use crate::utility::FloatTriple;

pub struct CompactSurface {
    pub mass_center: FloatTriple,
    pub rotation_inertia: FloatTriple,
    pub upper_limit_radius: f32,
    pub max_factor_surface_deviation: u32,
    pub ledge_tree_root: Rc<CompactLedgeTreeNode>,
}

impl CompactSurface {
    pub const DEVIATION_STEP_SIZE: f32 = 1.0 / 250.0;

    pub fn new(ledge_tree_root: Rc<CompactLedgeTreeNode>) -> CompactSurface {
        CompactSurface {
            mass_center: FloatTriple::default(),
            rotation_inertia: FloatTriple::default(),
            upper_limit_radius: 0.0,
            max_factor_surface_deviation: 0,
            ledge_tree_root,
        }
    }
}
