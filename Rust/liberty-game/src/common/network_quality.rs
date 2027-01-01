use liberty_platform::eq_ignore_case;

#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Debug, Default)]
pub enum NetworkQuality {
    Low,
    #[default]
    Medium,
    High,
}

impl NetworkQuality {
    pub const ALL: [NetworkQuality; 3] = [
        NetworkQuality::Low,
        NetworkQuality::Medium,
        NetworkQuality::High,
    ];
    const NAMES: [&str; 3] = ["Low", "Medium", "High"];

    pub fn index(self) -> usize {
        self as usize
    }

    pub fn value(self) -> f32 {
        self.index() as f32
    }

    pub fn from_value(value: f32) -> NetworkQuality {
        Self::ALL
            .get(value.round().max(0.0) as usize)
            .copied()
            .unwrap_or_default()
    }

    pub fn from_byte(value: u8) -> NetworkQuality {
        Self::from_value(f32::from(value))
    }

    pub fn name(self) -> &'static str {
        Self::NAMES[self.index()]
    }

    pub fn parse(name: &str) -> Option<NetworkQuality> {
        Self::ALL
            .into_iter()
            .find(|quality| eq_ignore_case(name.trim(), quality.name()))
    }

    pub fn divisor(self) -> f64 {
        (self.index() + 1) as f64
    }

    pub fn every_tick_range(self) -> f32 {
        match self {
            NetworkQuality::Low => 250.0,
            NetworkQuality::Medium => 500.0,
            NetworkQuality::High => 1000.0,
        }
    }
}
