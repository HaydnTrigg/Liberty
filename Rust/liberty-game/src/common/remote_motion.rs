use glam::{Quat, Vec3};

#[derive(Clone, Copy, PartialEq, Debug)]
pub struct RemoteMotion {
    pub position: Vec3,
    pub orientation: Quat,
    pub velocity: Vec3,
    pub angular_velocity: Vec3,
}

impl Default for RemoteMotion {
    fn default() -> Self {
        Self {
            position: Vec3::ZERO,
            orientation: Quat::IDENTITY,
            velocity: Vec3::ZERO,
            angular_velocity: Vec3::ZERO,
        }
    }
}

impl RemoteMotion {
    pub fn extrapolate(&self, time: f64) -> RemoteMotion {
        let time = time as f32;
        RemoteMotion {
            position: self.position + self.velocity * time,
            orientation: (Quat::from_scaled_axis(self.angular_velocity * time) * self.orientation)
                .normalize(),
            ..*self
        }
    }
}
