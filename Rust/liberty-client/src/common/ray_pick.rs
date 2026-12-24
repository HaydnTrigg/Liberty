use glam::{Affine3, Vec3};
use liberty_engine::scene::EngineInstance;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct RayPick {
    pub this: Weak<Self>,
    pub origin: Cell<Vec3>,
    pub direction: Cell<Vec3>,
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
    pub fn set_ray(&self, start: Vec3, target: Vec3) {
        self.origin.set(start);
        let mut direction = target - self.origin.get();
        direction = direction.normalize();
        self.direction.set(direction);
        self.hits.set(0);
        self.nearest_negative_cosine.set(0.0);
    }
    pub fn closest(
        origin: Vec3,
        direction: Vec3,
        center: Vec3,
        radius: f32,
        ray_point: &mut Vec3,
        sphere_point: &mut Vec3,
        transform: Affine3,
    ) -> f32 {
        let mut result = 1.0f32;
        let world = transform.transform_point3(center);
        let to_center = world - origin;

        let along_ray = Vec3::dot(to_center, direction);
        if along_ray < 0.0 {
            *ray_point = origin;
        } else {
            *ray_point = origin + direction * along_ray;
            result = along_ray / to_center.length();
        }

        let offset = *ray_point - world;
        let distance = offset.length();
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
        let mut center = Vec3::default();
        if let Some(live) = &live {
            (radius, center) = live.get_bounding_sphere(false);
        }

        let mut on_ray = Vec3::default();
        let mut on_sphere = Vec3::default();
        let transform = live
            .as_ref()
            .map_or(Affine3::IDENTITY, |live| live.transform());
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
            if gap.length() <= max_distance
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
