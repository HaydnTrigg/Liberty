use std::cell::{Cell, RefCell};
use std::cmp::Ordering;
use std::rc::{Rc, Weak};

use liberty_engine::mathematics::{Transform, Vector};
use liberty_platform::FloatConversion;

use super::{
    FxConeEmitter, FxCubeEmitter, FxEmitterProperties, FxNode, FxNodeProperties, FxNodeRef,
    FxParticleMotion, FxSphereEmitter,
};

pub(crate) enum FxEmitterShape {
    Sphere(FxSphereEmitter),
    Cone(FxConeEmitter),
    Cube(FxCubeEmitter),
}

pub(crate) struct FxEmitter {
    last_position: Cell<Vector>,
    last_time: Cell<f32>,
    needs_reset: Cell<bool>,
    remainder: Cell<f32>,
    appearance: RefCell<Option<FxNodeRef>>,
    pressure: Cell<f32>,
    particle_life_span: Cell<f32>,
    to_appearance: Cell<Transform>,
    shape: FxEmitterShape,
}

impl FxEmitter {
    pub const CLASS_ID: i32 = 300;

    pub fn new(shape: FxEmitterShape) -> FxEmitter {
        FxEmitter {
            last_position: Cell::new(Vector::default()),
            last_time: Cell::new(0.0),
            needs_reset: Cell::new(true),
            remainder: Cell::new(0.0),
            appearance: RefCell::new(None),
            pressure: Cell::new(0.0),
            particle_life_span: Cell::new(0.0),
            to_appearance: Cell::new(Transform::identity()),
            shape,
        }
    }

    pub fn type_name(&self) -> &'static str {
        match &self.shape {
            FxEmitterShape::Sphere(_) => "Liberty.Rendering.Alchemy.FxSphereEmitter",
            FxEmitterShape::Cone(_) => "Liberty.Rendering.Alchemy.FxConeEmitter",
            FxEmitterShape::Cube(_) => "Liberty.Rendering.Alchemy.FxCubeEmitter",
        }
    }

    pub fn create_properties(&self) -> Rc<dyn FxNodeProperties> {
        match &self.shape {
            FxEmitterShape::Sphere(emitter) => emitter.create_properties(),
            FxEmitterShape::Cone(emitter) => emitter.create_properties(),
            FxEmitterShape::Cube(emitter) => emitter.create_properties(),
        }
    }

    pub fn clone_emitter(&self) -> FxEmitter {
        FxEmitter::new(match &self.shape {
            FxEmitterShape::Sphere(_) => FxEmitterShape::Sphere(FxSphereEmitter::new()),
            FxEmitterShape::Cone(_) => FxEmitterShape::Cone(FxConeEmitter::new()),
            FxEmitterShape::Cube(_) => FxEmitterShape::Cube(FxCubeEmitter::new()),
        })
    }

    fn emitter_properties(node: &FxNode) -> &FxEmitterProperties {
        node.properties().as_emitter().unwrap_or_else(|| {
            panic!(
                "Unable to cast the properties of {} to FxEmitterProperties.",
                node.type_name()
            )
        })
    }

    fn appearance(&self) -> Option<FxNodeRef> {
        self.appearance.borrow().clone()
    }

    pub fn set_appearance(&self, target: Option<FxNodeRef>) {
        if let Some(target) = &target {
            target.add_reference();
        }
        if let Some(appearance) = self.appearance() {
            appearance.release();
        }
        *self.appearance.borrow_mut() = target;
        self.needs_reset.set(true);
        if let Some(appearance) = self.appearance() {
            appearance.appearance().add_emitter();
        }
    }

    pub fn detach(&self, node: &FxNode) {
        if let Some(appearance) = self.appearance() {
            appearance.appearance().remove_emitter();
        }
        node.detach_base();
    }

    pub fn destroy(&self) {
        if let Some(appearance) = self.appearance() {
            appearance.release();
        }
    }

    pub fn update(&self, node: &FxNode, seconds: f32) {
        match &self.shape {
            FxEmitterShape::Sphere(emitter) => emitter.update(node, self, seconds),
            FxEmitterShape::Cone(emitter) => emitter.update(node, self, seconds),
            FxEmitterShape::Cube(emitter) => emitter.update(node, self, seconds),
        }
    }

    fn emit(&self, node: &FxNode, particle_age: f32, position: Vector, velocity: Vector) {
        match &self.shape {
            FxEmitterShape::Sphere(emitter) => {
                emitter.emit(node, self, particle_age, position, velocity)
            }
            FxEmitterShape::Cone(emitter) => {
                emitter.emit(node, self, particle_age, position, velocity)
            }
            FxEmitterShape::Cube(emitter) => {
                emitter.emit(node, self, particle_age, position, velocity)
            }
        }
    }

    pub fn update_base(&self, node: &FxNode, seconds: f32) {
        node.advance(seconds);
        let Some(appearance) = self.appearance() else {
            return;
        };
        if appearance.is_detached() || node.is_detached() {
            appearance.release();
            *self.appearance.borrow_mut() = None;
            return;
        }

        self.to_appearance
            .set(node.get_relative_transform(&appearance));
        let properties = Self::emitter_properties(node);
        let parameter = node.parameter.get();
        self.pressure
            .set(properties.pressure.sample(parameter, node.age.get()));
        self.particle_life_span.set(
            properties
                .initial_life_span
                .sample(parameter, node.age.get()),
        );
        let rate = properties.frequency.sample(parameter, node.age.get());

        let elapsed = node.age.get() - self.last_time.get();
        let mut count = FloatConversion::double_to_int(f64::from(elapsed * rate));
        if self.needs_reset.get() {
            count = count.wrapping_add(properties.initial_particles.get());
            self.needs_reset.set(false);
            self.last_position.set(node.world.get().translation);
        }

        let bursts = properties.emit_count.get_key_curve(0);
        let keys = bursts.key_count();
        for index in 0..keys {
            let time = bursts.get_key_time(index);
            if time.partial_cmp(&self.last_time.get()) != Some(Ordering::Less) {
                if time > node.age.get() {
                    break;
                }
                count = FloatConversion::double_to_int(f64::from(
                    count as f32 + bursts.get_key(index).value,
                ));
            }
        }

        self.remainder.set(
            self.remainder.get()
                + properties.lod_curve.sample(parameter, node.intensity.get()) * count as f32,
        );
        count = FloatConversion::double_to_int(f64::from(self.remainder.get()));
        self.remainder.set(self.remainder.get() - count as f32);
        if count == 0 {
            if rate == 0.0 {
                self.last_time.set(node.age.get());
            }
            return;
        }

        let world = node.world.get();
        let mut offset = world.inverse_rotate_translate(self.last_position.get());
        let mut velocity = Vector::default();
        self.last_position.set(world.translation);
        let mut step = offset / count as f32;
        if elapsed > 0.0 {
            let direction = offset / -elapsed;
            let approach = properties
                .velocity_approach
                .sample(parameter, node.age.get());
            velocity = direction * approach;
        }

        let interval = 1.0 / count as f32 * elapsed;
        let mut particle_age = elapsed;
        if Weak::ptr_eq(&appearance.parent.borrow(), &node.parent.borrow()) {
            step = Vector::default();
            offset = Vector::default();
        }

        let limit = properties.max_particles.sample(parameter, node.age.get());
        let target = appearance.appearance();
        let room = limit - target.particle_count() as f32;
        if room < count as f32 {
            count = FloatConversion::double_to_int(f64::from(room));
        }

        target.begin_emission(&appearance);
        while count > 0 {
            particle_age -= interval;
            offset -= step;
            self.emit(node, particle_age, offset, velocity);
            count -= 1;
        }
        target.end_emission();
        self.last_time.set(self.last_time.get() + elapsed);
    }

    pub fn launch(
        &self,
        mut motion: FxParticleMotion,
        particle_age: f32,
        position: Vector,
        velocity: Vector,
    ) {
        let to_appearance = self.to_appearance.get();
        motion.velocity *= self.pressure.get();
        motion.position += motion.velocity * particle_age;
        motion.position += position;
        motion.velocity += velocity;
        motion.velocity = to_appearance.rotate(motion.velocity);
        motion.position = to_appearance.rotate_translate(motion.position);
        if let Some(target) = self.appearance() {
            let appearance = target.appearance();
            if appearance.admit_particle(
                &target,
                &motion,
                particle_age,
                self.particle_life_span.get(),
            ) {
                appearance.emit_particle(
                    &target,
                    &motion,
                    particle_age,
                    self.particle_life_span.get(),
                );
            }
        }
    }
}
