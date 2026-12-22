use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct RayPick {
    pub this: Weak<Self>,
    pub origin: Cell<Vector>,
    pub direction: Cell<Vector>,
    pub hits: Cell<i32>,
    pub nearest_negative_cosine: Cell<f32>,
}

impl RayPick {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            origin: Cell::new(Default::default()),
            direction: Cell::new(Default::default()),
            hits: Cell::new(Default::default()),
            nearest_negative_cosine: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_ray(&self, start: Vector, target: Vector) {
        self.origin.set(start);
        let mut direction = target - self.origin.get();
        direction.normalize();
        self.direction.set(direction);
        self.hits.set(0);
        self.nearest_negative_cosine.set(0.0);
    }
    pub fn closest(
        origin: Vector,
        direction: Vector,
        center: Vector,
        radius: f32,
        ray_point: &mut Vector,
        sphere_point: &mut Vector,
        transform: Transform,
    ) -> f32 {
        let mut result = 1.0f32;
        let world = transform * center;
        let to_center = world - origin;

        let along_ray = Vector::dot(to_center, direction);
        if along_ray < 0.0 {
            *ray_point = origin;
        } else {
            *ray_point = origin + direction * along_ray;
            result = along_ray / to_center.magnitude();
        }

        let offset = *ray_point - world;
        let distance = offset.magnitude();
        *sphere_point = world + offset * (radius / distance);
        if distance < radius {
            *ray_point = *sphere_point;
        }

        result
    }
    pub fn pick(&self, instance: Option<&Rc<EngineInstance>>, max_distance: f32) -> bool {
        let mut hit = false;
        let live = EngineInstance::live(instance);
        if let Some(live) = &live {
            for child in live.children() {
                if self.pick(Some(&child), max_distance) {
                    hit = true;
                }
            }
        }

        let mut radius = -1.0f32;
        let mut center = Vector::default();
        if let Some(live) = &live {
            (radius, center) = live.get_bounding_sphere(false);
        }

        let mut on_ray = Vector::default();
        let mut on_sphere = Vector::default();
        let transform = live
            .as_ref()
            .map_or(Transform::identity(), |live| live.transform());
        let cosine = Self::closest(
            self.origin.get(),
            self.direction.get(),
            center,
            radius,
            &mut on_ray,
            &mut on_sphere,
            transform,
        );
        if cosine > 0.5 {
            let gap = on_ray - on_sphere;
            let negative_cosine = -cosine;
            if gap.magnitude() <= max_distance
                && (self.hits.get() == 0 || negative_cosine < self.nearest_negative_cosine.get())
            {
                self.nearest_negative_cosine.set(negative_cosine);
                self.hits.set(self.hits.get() + 1);
                hit = true;
            }
        }

        hit
    }
}
