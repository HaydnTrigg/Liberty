use super::IRenderCamera;
use glam::{Affine3, Mat3, Vec3};

pub trait IFxCamera {
    fn position(&self) -> Vec3;

    fn orientation(&self) -> Mat3;

    fn inverse_transform(&self) -> Affine3;

    fn as_render_camera(&self) -> Option<&dyn IRenderCamera> {
        None
    }
}
