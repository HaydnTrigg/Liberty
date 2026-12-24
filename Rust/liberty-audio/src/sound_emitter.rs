use glam::Vec3;

#[derive(Clone, Copy, Default, Debug)]
pub(crate) struct SoundEmitter {
    pub position: Vec3,
    pub velocity: Vec3,
    pub min_distance: f32,
    pub max_distance: f32,
    pub mute_at_max_distance: bool,
    pub cone_inside_angle: u32,
    pub cone_outside_angle: u32,
    pub cone_orientation: Vec3,
    pub cone_outside_volume: f32,
}
