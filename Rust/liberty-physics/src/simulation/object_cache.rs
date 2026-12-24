use std::cell::Cell;
use std::rc::{Rc, Weak};

use crate::simulation::*;
use crate::utility::*;
use glam::{Affine3, Mat3, Quat, Vec3};

pub struct ObjectCache {
    this: Weak<ObjectCache>,
    pub valid_until_time_code: Cell<i32>,
    pub reference_count: Cell<i32>,
    pub real_object: OptWeakLink<RealObject>,
    pub rotation_world_from_object: Cell<Quat>,
    pub world_from_object: Cell<Affine3>,
    pub core_position: Cell<Vec3>,
}

impl ObjectCache {
    pub fn new() -> Rc<ObjectCache> {
        Rc::new_cyclic(|this| ObjectCache {
            this: this.clone(),
            valid_until_time_code: Cell::new(0),
            reference_count: Cell::new(0),
            real_object: OptWeakLink::none(),
            rotation_world_from_object: Cell::new(Quat::default()),
            world_from_object: Cell::new(Affine3::default()),
            core_position: Cell::new(Vec3::default()),
        })
    }

    pub fn rc(&self) -> Rc<ObjectCache> {
        self.this.upgrade().unwrap()
    }

    pub fn real_object(&self) -> Rc<RealObject> {
        self.real_object.require("The object cache has no object.")
    }

    pub fn remove_reference(&self) {
        self.reference_count.set(self.reference_count.get() - 1);
    }

    pub fn update_cache_object(&self) {
        let real_object = self.real_object();
        let environment = real_object.environment.get();

        let current_time = environment.current_time.get();
        self.valid_until_time_code
            .set(environment.current_time_code.get());

        let mut rotation_world_from_object = self.rotation_world_from_object.get();
        let mut world_from_object = self.world_from_object.get();

        let core = real_object.physical_core.get();
        if current_time - core.time_of_last_psi.get() == 0.0 {
            rotation_world_from_object = core.rotation_world_from_core_last_psi.get();
            world_from_object.translation = core.position_world_from_core_last_psi.get();
        } else {
            real_object
                .physical_core
                .get()
                .calculate_rotation_at(current_time, &mut rotation_world_from_object);
            real_object
                .physical_core
                .get()
                .calculate_position_at(current_time, &mut world_from_object.translation);
        }
        let core_position = world_from_object.translation;
        world_from_object.matrix3 = Mat3::from_quat(rotation_world_from_object);

        if !real_object.flags.get().shift_core_from_object_is_zero {
            world_from_object.translation =
                world_from_object.transform_point3(real_object.shift_core_from_object.get());
        }

        if let Some(rotation_core_from_object) = real_object.rotation_core_from_object.get() {
            rotation_world_from_object *= rotation_core_from_object;
            world_from_object.matrix3 = Mat3::from_quat(rotation_world_from_object);
        }

        self.rotation_world_from_object
            .set(rotation_world_from_object);
        self.world_from_object.set(world_from_object);
        self.core_position.set(core_position);
    }

    pub fn transform_position_to_object_coords(
        &self,
        world_position: &Vec3,
        object_position: &mut Vec3,
    ) {
        let world_from_object = self.world_from_object.get();
        *object_position = world_from_object.matrix3.transpose()
            * (*world_position - world_from_object.translation);
    }

    pub fn transform_position_to_world_coords(
        &self,
        object_position: &Vec3,
        world_position: &mut Vec3,
    ) {
        *world_position = self
            .world_from_object
            .get()
            .transform_point3(*object_position);
    }

    pub fn transform_vector_to_object_coords(&self, world_vector: &Vec3, object_vector: &mut Vec3) {
        *object_vector = self.world_from_object.get().matrix3.transpose() * *world_vector;
    }

    pub fn transform_vector_to_world_coords(&self, object_vector: &Vec3, world_vector: &mut Vec3) {
        *world_vector = self.world_from_object.get().matrix3 * *object_vector;
    }
}
