use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_game::common::Hierarchy;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct InstanceBox {
    pub this: Weak<Self>,
    pub max: Cell<Vector>,
    pub min: Cell<Vector>,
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
    pub fn set(&self, instance: Option<&Rc<EngineInstance>>, frame: Transform, shields: bool) {
        let mut center = Vector::default();
        let radius = self.get_instance_sphere(instance, &mut center);
        self.min
            .set(frame.inverse_rotate_translate(center) - Vector::new(radius, radius, radius));
        self.max
            .set(frame.inverse_rotate_translate(center) + Vector::new(radius, radius, radius));
        self.add_children(instance, frame, shields);
    }
    pub fn get_instance_sphere(
        &self,
        instance: Option<&Rc<EngineInstance>>,
        center: &mut Vector,
    ) -> f32 {
        let mut radius = -1.0f32;
        *center = Vector::default();
        let live = EngineInstance::live(instance);
        if let Some(live) = &live {
            (radius, *center) = live.get_bounding_sphere(true);
        }
        *center = live
            .map_or(Transform::identity(), |live| live.transform())
            .rotate_translate(*center);
        radius
    }
    pub fn get_center(&self) -> Vector {
        (self.min.get() + self.max.get()) * 0.5
    }
    pub fn get_sphere(&self, center: &mut Vector) {
        *center = self.get_center();
    }
    pub fn get_max(&self) -> Vector {
        self.max.get()
    }
    pub fn get_min(&self) -> Vector {
        self.min.get()
    }
    pub fn add_children(
        &self,
        parent: Option<&Rc<EngineInstance>>,
        frame: Transform,
        shields: bool,
    ) {
        let Some(parent) = parent else {
            return;
        };
        for child in parent.children() {
            if !shields && self.is_shield_part(&child) {
                continue;
            }

            let mut center = Vector::default();
            let radius = self.get_instance_sphere(Some(&child), &mut center);
            let inner = frame.inverse_rotate_translate(center);

            let low = inner - Vector::new(radius, radius, radius);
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

            let high = inner + Vector::new(radius, radius, radius);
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
