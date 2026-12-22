use std::cell::Cell;
use std::rc::Rc;

use liberty_engine::mathematics::Vector;

use super::{FxCollideFieldProperties, FxNode, FxNodeProperties, FxParticleMotion};

pub(crate) struct FxCollideField {
    reflectivity: Cell<f32>,
    last_seconds: Cell<f32>,
    normal: Cell<Vector>,
    point: Cell<Vector>,
    offset: Cell<Vector>,
}

impl FxCollideField {
    pub fn new() -> FxCollideField {
        FxCollideField {
            reflectivity: Cell::new(0.0),
            last_seconds: Cell::new(0.0),
            normal: Cell::new(Vector::default()),
            point: Cell::new(Vector::default()),
            offset: Cell::new(Vector::default()),
        }
    }

    pub fn create_properties(&self) -> Rc<dyn FxNodeProperties> {
        Rc::new(FxCollideFieldProperties::new())
    }

    pub fn update(&self, node: &FxNode, seconds: f32) {
        node.advance(seconds);
        self.reflectivity.set(
            node.properties_as::<FxCollideFieldProperties>()
                .reflectivity
                .sample(node.parameter.get(), node.age.get()),
        );
        self.last_seconds.set(seconds);
    }

    pub fn prepare(&self, node: &FxNode, appearance: &FxNode) {
        let to_appearance = node.get_relative_transform(appearance);
        let mut normal = to_appearance.rotate(Vector::new(0.0, 1.0, 0.0));
        normal.normalize();
        self.normal.set(normal);
        self.point
            .set(to_appearance.rotate_translate(Vector::new(1.0, 0.0, 1.0)));
        self.offset.set(normal * 5.0);
    }

    pub fn affect(&self, particle: &mut FxParticleMotion) {
        let normal = self.normal.get();
        let point = self.point.get();
        let offset = self.offset.get();
        let last_seconds = self.last_seconds.get();
        let raised = particle.position + offset;
        let before = Vector::dot(raised - point, normal);
        if before < 0.0 {
            return;
        }
        let step = particle.velocity * last_seconds;
        if Vector::dot(step, normal) > 0.0 {
            return;
        }
        let lowered = step - offset;
        let after = Vector::dot(raised + lowered - point, normal);
        if after > 0.0 {
            return;
        }
        let crossing = before / (before - after);
        particle.position = lowered * crossing + raised;
        let speed = particle.velocity.magnitude();
        if f64::from(speed) > 0.001 {
            particle.velocity = Vector::reflection(normal, particle.velocity / speed);
            particle.velocity *= -(speed * self.reflectivity.get());
            particle.position -= particle.velocity * ((1.0 - crossing) * last_seconds);
        }
    }
}
