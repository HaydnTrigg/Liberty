use super::{IFxCamera, ViewPane, Visibility};
use glam::Vec3;

pub trait IRenderCamera: IFxCamera {
    fn pane(&self) -> ViewPane;

    fn fov_x(&self) -> f32;

    fn fov_y(&self) -> f32;

    fn z_near(&self) -> f32;

    fn z_far(&self) -> f32;

    fn aspect(&self) -> f32;

    fn horizontal_projection_constant(&self) -> f32;

    fn vertical_projection_constant(&self) -> f32;

    fn object_visibility(&self, view_position: Vec3, radius: f32) -> Visibility;

    fn point_to_screen(
        &self,
        screen_x: &mut f32,
        screen_y: &mut f32,
        depth: &mut f32,
        world_vector: Vec3,
    ) -> bool;

    fn screen_to_point(&self, world_vector: &mut Vec3, screen_x: f32, screen_y: f32) -> f32;
}
