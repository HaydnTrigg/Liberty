use glam::Vec3;

#[derive(Clone, Copy, Default)]
pub struct DistanceFade {
    pub far_distance: f32,
    pub near_distance: f32,
    pub level: f32,
    pub rate: f32,
}

impl DistanceFade {
    pub fn new() -> Self {
        Self {
            far_distance: 0.0,
            near_distance: 0.0,
            level: 1.0,
            rate: 0.0,
        }
    }
    pub fn approach(&mut self, target: f32, seconds: f32) -> f32 {
        if self.level < target {
            self.level += seconds * self.rate;
            if self.level > target {
                self.level = target;
            }
        } else if self.level > target {
            self.level -= seconds * self.rate;
            if self.level < target {
                self.level = target;
            }
        }
        self.level
    }
    pub fn set(&mut self, rate: f32, first_distance: f32, second_distance: f32) {
        self.far_distance = second_distance;
        self.near_distance = first_distance;
        if first_distance > second_distance {
            self.near_distance = second_distance;
            self.far_distance = first_distance;
        }

        self.rate = if rate > 0.0 { rate } else { 0.0 };
    }
    pub fn update(&mut self, seconds: f32, point: Vec3, other_point: Option<Vec3>) -> f32 {
        let Some(other) = other_point else {
            return self.approach(0.0, seconds);
        };

        let distance_squared = point.distance_squared(other);

        if distance_squared >= self.far_distance * self.far_distance {
            self.approach(0.0, seconds);
        } else if distance_squared <= self.near_distance * self.near_distance {
            self.approach(1.0, seconds);
        } else {
            let target = 1.0
                - (distance_squared.sqrt() - self.near_distance)
                    / (self.far_distance - self.near_distance);
            self.approach(target, seconds);
        }
        self.level
    }
}
