use crate::common::DisplayManager;
use glam::{IVec2, Vec2};

pub const CENTRE: Vec2 = Vec2::new(0.0, 0.0);
pub const TOP: Vec2 = Vec2::new(0.0, -1.0);
pub const BOTTOM: Vec2 = Vec2::new(0.0, 1.0);
pub const TOP_LEFT: Vec2 = Vec2::new(-1.0, -1.0);
pub const TOP_RIGHT: Vec2 = Vec2::new(1.0, -1.0);
pub const BOTTOM_LEFT: Vec2 = Vec2::new(-1.0, 1.0);
pub const BOTTOM_RIGHT: Vec2 = Vec2::new(1.0, 1.0);

const NAMED: [(&str, Vec2); 13] = [
    ("HUD_Target", BOTTOM_LEFT),
    ("HUD_ContactList", BOTTOM_LEFT),
    ("HUD_Status", BOTTOM_RIGHT),
    ("HUD_Core", BOTTOM),
    ("HUD_CruiseProgress", BOTTOM),
    ("SpecialModeText", BOTTOM),
    ("SpecialModeTextCancel", BOTTOM),
    ("HUD_Maneuvers", TOP),
    ("NavBar", TOP),
    ("NN_MainButton", TOP_RIGHT),
    ("NN_ArrivalText", TOP_LEFT),
    ("HUD_Receiver", TOP_LEFT),
    ("CTID", BOTTOM_LEFT),
];

pub fn named(name: &str) -> Option<Vec2> {
    NAMED
        .iter()
        .find(|(named, _)| *named == name)
        .map(|&(_, anchor)| anchor)
}

pub fn shift(anchor: Vec2) -> IVec2 {
    let spare = Vec2::new(
        (DisplayManager::screen_width() - DisplayManager::layout_width()) as f32,
        (DisplayManager::screen_height() - DisplayManager::layout_height()) as f32,
    ) * 0.5;
    (anchor * spare).round().as_ivec2()
}
