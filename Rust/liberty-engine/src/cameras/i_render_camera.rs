use super::{IFxCamera, ViewPane, Visibility};
use crate::mathematics::Vector;

pub trait IRenderCamera: IFxCamera {
    fn pane(&self) -> ViewPane;

    fn fov_x(&self) -> f32;

    fn fov_y(&self) -> f32;

    fn z_near(&self) -> f32;

    fn z_far(&self) -> f32;

    fn aspect(&self) -> f32;

    fn horizontal_projection_constant(&self) -> f32;

    fn vertical_projection_constant(&self) -> f32;

    fn object_visibility(&self, view_position: Vector, radius: f32) -> Visibility;

    fn point_to_screen(
        &self,
        screen_x: &mut f32,
        screen_y: &mut f32,
        depth: &mut f32,
        world_vector: Vector,
    ) -> bool;

    fn screen_to_point(&self, world_vector: &mut Vector, screen_x: f32, screen_y: f32) -> f32;
}
