#[derive(Clone, Copy, PartialEq, Debug)]
pub struct CameraSpeed(f32);

impl CameraSpeed {
    pub const SLOWEST: CameraSpeed = CameraSpeed(0.5);
    pub const NORMAL: CameraSpeed = CameraSpeed(1.0);
    pub const FASTEST: CameraSpeed = CameraSpeed(2.0);

    pub fn from_scale(scale: f32) -> CameraSpeed {
        CameraSpeed(scale.clamp(Self::SLOWEST.0, Self::FASTEST.0))
    }

    pub fn from_share(share: f32) -> CameraSpeed {
        CameraSpeed(Self::SLOWEST.0 * Self::span().powf(share.clamp(0.0, 1.0)))
    }

    pub fn share(self) -> f32 {
        (self.0 / Self::SLOWEST.0).ln() / Self::span().ln()
    }

    pub fn percent(self) -> i32 {
        (self.share() * 100.0).round() as i32
    }

    pub fn scale(self) -> f32 {
        self.0
    }

    fn span() -> f32 {
        Self::FASTEST.0 / Self::SLOWEST.0
    }
}

impl Default for CameraSpeed {
    fn default() -> CameraSpeed {
        CameraSpeed::NORMAL
    }
}
