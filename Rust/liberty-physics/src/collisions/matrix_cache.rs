use std::rc::Rc;

use crate::collisions::Solver3DBase;
use crate::simulation::{Core, MovementTypeExtensions, ObjectCache, RealObject};
use crate::utility::{PhysicsTime, TransformMatrix};

#[repr(u8)]
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub enum MatrixSource {
    #[default]
    NotCalculated = 0,
    CalculatedMatrix = 1,
    ObjectCacheMatrix = 2,
}

pub struct MatrixCache {
    pub object: Rc<RealObject>,
    pub core: Rc<Core>,
    pub world_from_object_sources: [MatrixSource; (Solver3DBase::MAX_STEPS_PER_PSI + 1) as usize],
    object_cache: Rc<ObjectCache>,
    pub calculated_matrices: [TransformMatrix; (Solver3DBase::MAX_STEPS_PER_PSI + 1) as usize],
}

impl MatrixCache {
    pub fn get_world_from_object(&self, step_index: i32) -> TransformMatrix {
        match self.world_from_object_sources[step_index as usize] {
            MatrixSource::CalculatedMatrix => self.calculated_matrices[step_index as usize],
            MatrixSource::ObjectCacheMatrix => self.object_cache.world_from_object.get(),
            _ => unreachable!(),
        }
    }

    pub fn calculate_matrix_at(&mut self, time: PhysicsTime, step_index: i32) -> TransformMatrix {
        if self.world_from_object_sources[step_index as usize] == MatrixSource::NotCalculated {
            self.world_from_object_sources[step_index as usize] = MatrixSource::CalculatedMatrix;
            self.object
                .calculate_at_matrix(time, &mut self.calculated_matrices[step_index as usize]);
        }
        self.get_world_from_object(step_index)
    }

    pub fn get_matrix_at_now(&self) -> TransformMatrix {
        self.get_world_from_object(0)
    }

    fn initialize(&mut self, object_cache: &Rc<ObjectCache>) {
        self.object = object_cache.real_object();
        self.core = self.object.physical_core.get();
        self.object_cache = object_cache.clone();
        if !self.object.flags.get().object_movement_state.is_simulated() {
            let mut step_index = Solver3DBase::MAX_STEPS_PER_PSI;
            while step_index >= 0 {
                self.world_from_object_sources[step_index as usize] =
                    MatrixSource::ObjectCacheMatrix;
                step_index -= 1;
            }
        } else {
            let mut step_index = Solver3DBase::MAX_STEPS_PER_PSI;
            while step_index > 0 {
                self.world_from_object_sources[step_index as usize] = MatrixSource::NotCalculated;
                step_index -= 1;
            }
            self.world_from_object_sources[0] = MatrixSource::ObjectCacheMatrix;
        }
    }

    pub fn new(object_cache: &Rc<ObjectCache>) -> MatrixCache {
        let object = object_cache.real_object();
        let core = object.physical_core.get();
        let mut matrix_cache = MatrixCache {
            object,
            core,
            world_from_object_sources: [MatrixSource::NotCalculated;
                (Solver3DBase::MAX_STEPS_PER_PSI + 1) as usize],
            object_cache: object_cache.clone(),
            calculated_matrices: [TransformMatrix::default();
                (Solver3DBase::MAX_STEPS_PER_PSI + 1) as usize],
        };
        matrix_cache.initialize(object_cache);
        matrix_cache
    }
}
