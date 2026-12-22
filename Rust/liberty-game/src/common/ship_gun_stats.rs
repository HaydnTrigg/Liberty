#[derive(Clone, Copy, Default)]
pub struct ShipGunStats {
    pub gun_count: i32,
    pub mean_muzzle_velocity: f32,
    pub longest_gun_range: f32,
    pub missile_launcher_count: i32,
    pub longest_missile_range: f32,
}

impl ShipGunStats {
    pub fn new() -> Self {
        ShipGunStats {
            gun_count: 0,
            mean_muzzle_velocity: 0.0,
            longest_gun_range: 0.0,
            missile_launcher_count: 0,
            longest_missile_range: 0.0,
        }
    }
    pub fn clear(&mut self) {
        self.gun_count = 0;
        self.mean_muzzle_velocity = 0.0;
        self.longest_gun_range = 0.0;
        self.missile_launcher_count = 0;
        self.longest_missile_range = 0.0;
    }
}
