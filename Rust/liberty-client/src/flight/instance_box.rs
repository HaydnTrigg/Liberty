use glam::{Affine3, Vec3};
use liberty_engine::scene::EngineInstance;
use liberty_game::common::Hierarchy;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct InstanceBox {
    pub this: Weak<Self>,
    pub max: Cell<Vec3>,
    pub min: Cell<Vec3>,
}

impl InstanceBox {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            max: Cell::new(Default::default()),
            min: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set(&self, instance: Option<&Rc<EngineInstance>>, frame: Affine3, shields: bool) {
        let mut center = Vec3::default();
        let radius = self.get_instance_sphere(instance, &mut center);
        self.min
            .set(frame.inverse().transform_point3(center) - Vec3::new(radius, radius, radius));
        self.max
            .set(frame.inverse().transform_point3(center) + Vec3::new(radius, radius, radius));
        self.add_children(instance, frame, shields);
    }
    pub fn get_instance_sphere(
        &self,
        instance: Option<&Rc<EngineInstance>>,
        center: &mut Vec3,
    ) -> f32 {
        let mut radius = -1.0f32;
        *center = Vec3::default();
        let live = EngineInstance::live(instance);
        if let Some(live) = &live {
            (radius, *center) = live.get_bounding_sphere(true);
        }
        *center = live
            .map_or(Affine3::IDENTITY, |live| live.transform())
            .transform_point3(*center);
        radius
    }
    pub fn get_center(&self) -> Vec3 {
        (self.min.get() + self.max.get()) * 0.5
    }
    pub fn get_sphere(&self, center: &mut Vec3) {
        *center = self.get_center();
    }
    pub fn get_max(&self) -> Vec3 {
        self.max.get()
    }
    pub fn get_min(&self) -> Vec3 {
        self.min.get()
    }
    pub fn add_children(&self, parent: Option<&Rc<EngineInstance>>, frame: Affine3, shields: bool) {
        let Some(parent) = parent else {
            return;
        };
        for child in parent.children() {
            if !shields && self.is_shield_part(&child) {
                continue;
            }

            let mut center = Vec3::default();
            let radius = self.get_instance_sphere(Some(&child), &mut center);
            let inner = frame.inverse().transform_point3(center);

            let low = inner - Vec3::new(radius, radius, radius);
            let mut min = self.min.get();
            if low.x < min.x {
                min.x = low.x;
            }
            if low.y < min.y {
                min.y = low.y;
            }
            if low.z < min.z {
                min.z = low.z;
            }
            self.min.set(min);

            let high = inner + Vec3::new(radius, radius, radius);
            let mut max = self.max.get();
            if high.x > max.x {
                max.x = high.x;
            }
            if high.y > max.y {
                max.y = high.y;
            }
            if high.z > max.z {
                max.z = high.z;
            }
            self.max.set(max);

            self.add_children(Some(&child), frame, shields);
        }
    }
    pub fn is_shield_part(&self, instance: &Rc<EngineInstance>) -> bool {
        let object = Hierarchy::require_object(Some(instance));
        object.is_shield_part(object.instance_to_part(Some(instance)))
    }
}
