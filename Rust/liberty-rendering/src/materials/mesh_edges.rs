use std::rc::Rc;

use liberty_engine::mathematics::Vector;

#[derive(Clone, Debug, Default)]
pub struct MeshEdges {
    pub angles: Rc<[f32]>,
    pub points: Rc<[Vector]>,
    pub point_indices: Rc<[u16]>,
    defined: bool,
}

impl MeshEdges {
    pub fn new(angles: Rc<[f32]>, points: Rc<[Vector]>, point_indices: Rc<[u16]>) -> MeshEdges {
        MeshEdges {
            angles,
            points,
            point_indices,
            defined: true,
        }
    }

    pub fn none() -> MeshEdges {
        MeshEdges::default()
    }
}

impl PartialEq for MeshEdges {
    fn eq(&self, other: &Self) -> bool {
        match (self.defined, other.defined) {
            (false, false) => true,
            (true, true) => {
                Rc::ptr_eq(&self.angles, &other.angles)
                    && Rc::ptr_eq(&self.points, &other.points)
                    && Rc::ptr_eq(&self.point_indices, &other.point_indices)
            }
            _ => false,
        }
    }
}
