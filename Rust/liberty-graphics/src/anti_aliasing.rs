#[derive(Clone, Copy, PartialEq, Eq, Hash, Debug, Default)]
pub enum AntiAliasing {
    #[default]
    Off,
    Msaa2,
    Msaa4,
    Msaa8,
    Ssaa2,
    Ssaa3,
}

impl AntiAliasing {
    pub const ALL: [AntiAliasing; 6] = [
        AntiAliasing::Off,
        AntiAliasing::Msaa2,
        AntiAliasing::Msaa4,
        AntiAliasing::Msaa8,
        AntiAliasing::Ssaa2,
        AntiAliasing::Ssaa3,
    ];

    pub fn samples(self) -> u32 {
        match self {
            AntiAliasing::Msaa2 => 2,
            AntiAliasing::Msaa4 => 4,
            AntiAliasing::Msaa8 => 8,
            _ => 1,
        }
    }

    pub fn scale(self) -> u32 {
        match self {
            AntiAliasing::Ssaa2 => 2,
            AntiAliasing::Ssaa3 => 3,
            _ => 1,
        }
    }

    pub fn name(self) -> &'static str {
        match self {
            AntiAliasing::Off => "off",
            AntiAliasing::Msaa2 => "msaa_2x",
            AntiAliasing::Msaa4 => "msaa_4x",
            AntiAliasing::Msaa8 => "msaa_8x",
            AntiAliasing::Ssaa2 => "ssaa_2x2",
            AntiAliasing::Ssaa3 => "ssaa_3x3",
        }
    }

    pub fn from_name(name: &str) -> Option<AntiAliasing> {
        Self::ALL
            .into_iter()
            .find(|mode| mode.name().eq_ignore_ascii_case(name.trim()))
    }
}
