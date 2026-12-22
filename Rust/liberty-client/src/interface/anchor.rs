use crate::common::DisplayManager;

#[derive(Clone, Copy, PartialEq, Debug)]
pub struct Anchor {
    pub x: f32,
    pub y: f32,
}

impl Anchor {
    pub const CENTRE: Anchor = Anchor::new(0.0, 0.0);
    pub const TOP: Anchor = Anchor::new(0.0, -1.0);
    pub const BOTTOM: Anchor = Anchor::new(0.0, 1.0);
    pub const TOP_LEFT: Anchor = Anchor::new(-1.0, -1.0);
    pub const TOP_RIGHT: Anchor = Anchor::new(1.0, -1.0);
    pub const BOTTOM_LEFT: Anchor = Anchor::new(-1.0, 1.0);
    pub const BOTTOM_RIGHT: Anchor = Anchor::new(1.0, 1.0);
    const NAMED: [(&str, Anchor); 13] = [
        ("HUD_Target", Self::BOTTOM_LEFT),
        ("HUD_ContactList", Self::BOTTOM_LEFT),
        ("HUD_Status", Self::BOTTOM_RIGHT),
        ("HUD_Core", Self::BOTTOM),
        ("HUD_CruiseProgress", Self::BOTTOM),
        ("SpecialModeText", Self::BOTTOM),
        ("SpecialModeTextCancel", Self::BOTTOM),
        ("HUD_Maneuvers", Self::TOP),
        ("NavBar", Self::TOP),
        ("NN_MainButton", Self::TOP_RIGHT),
        ("NN_ArrivalText", Self::TOP_LEFT),
        ("HUD_Receiver", Self::TOP_LEFT),
        ("CTID", Self::BOTTOM_LEFT),
    ];
    pub const fn new(x: f32, y: f32) -> Self {
        Self { x, y }
    }
    pub fn named(name: &str) -> Option<Anchor> {
        Self::NAMED
            .iter()
            .find(|(named, _)| *named == name)
            .map(|&(_, anchor)| anchor)
    }
    pub fn scaled(self, weight: f32) -> Anchor {
        Anchor::new(self.x * weight, self.y * weight)
    }
    pub fn shift(self) -> (i32, i32) {
        let spare_x =
            (DisplayManager::screen_width() - DisplayManager::layout_width()) as f32 * 0.5;
        let spare_y =
            (DisplayManager::screen_height() - DisplayManager::layout_height()) as f32 * 0.5;
        (
            (self.x * spare_x).round() as i32,
            (self.y * spare_y).round() as i32,
        )
    }
}
