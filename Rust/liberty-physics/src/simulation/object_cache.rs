use std::cell::Cell;
use std::rc::{Rc, Weak};

use crate::simulation::*;
use crate::utility::*;

pub struct ObjectCache {
    this: Weak<ObjectCache>,
    pub valid_until_time_code: Cell<i32>,
    pub reference_count: Cell<i32>,
    pub real_object: OptWeakLink<RealObject>,
    pub rotation_world_from_object: Cell<FloatQuaternion>,
    pub world_from_object: Cell<TransformMatrix>,
    pub core_position: Cell<FloatPoint>,
}

impl ObjectCache {
    pub fn new() -> Rc<ObjectCache> {
        Rc::new_cyclic(|this| ObjectCache {
            this: this.clone(),
            valid_until_time_code: Cell::new(0),
            reference_count: Cell::new(0),
            real_object: OptWeakLink::none(),
            rotation_world_from_object: Cell::new(FloatQuaternion::default()),
            world_from_object: Cell::new(TransformMatrix::default()),
            core_position: Cell::new(FloatPoint::default()),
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
        let mut core_position = self.core_position.get();

        let core = real_object.physical_core.get();
        if current_time - core.time_of_last_psi.get() == 0.0 {
            rotation_world_from_object = core.rotation_world_from_core_last_psi.get();
            world_from_object
                .translation
                .set(&core.position_world_from_core_last_psi.get());
            core_position.set(&core.position_world_from_core_last_psi.get());
        } else {
            real_object
                .physical_core
                .get()
                .calculate_rotation_at(current_time, &mut rotation_world_from_object);
            real_object
                .physical_core
                .get()
                .calculate_position_at(current_time, &mut world_from_object.translation);
            core_position.set(&world_from_object.translation);
        }
        rotation_world_from_object.get_rotation_matrix(&mut world_from_object);

        if !real_object.flags.get().shift_core_from_object_is_zero {
            let transform = world_from_object;
            transform.transform_point(
                &real_object.shift_core_from_object.get(),
                &mut world_from_object.translation,
            );
        }

        if let Some(rotation_core_from_object) = real_object.rotation_core_from_object.get() {
            let rotation = rotation_world_from_object;
            rotation_world_from_object.set_product(&rotation, &rotation_core_from_object);
            rotation_world_from_object.get_rotation_matrix(&mut world_from_object);
        }

        self.rotation_world_from_object
            .set(rotation_world_from_object);
        self.world_from_object.set(world_from_object);
        self.core_position.set(core_position);
    }

    pub fn transform_position_to_object_coords(
        &self,
        world_position: &FloatPoint,
        object_position: &mut FloatPoint,
    ) {
        self.world_from_object
            .get()
            .inverse_transform_point(world_position, object_position);
    }

    pub fn transform_position_to_world_coords(
        &self,
        object_position: &FloatPoint,
        world_position: &mut FloatPoint,
    ) {
        self.world_from_object
            .get()
            .transform_point(object_position, world_position);
    }

    pub fn transform_vector_to_object_coords(
        &self,
        world_vector: &FloatPoint,
        object_vector: &mut FloatPoint,
    ) {
        self.world_from_object
            .get()
            .inverse_transform_vector(world_vector, object_vector);
    }

    pub fn transform_vector_to_world_coords(
        &self,
        object_vector: &FloatPoint,
        world_vector: &mut FloatPoint,
    ) {
        self.world_from_object
            .get()
            .transform_vector(object_vector, world_vector);
    }
}
