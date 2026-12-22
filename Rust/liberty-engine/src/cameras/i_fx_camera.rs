use super::IRenderCamera;
use crate::mathematics::{Matrix3, Transform, Vector};

pub trait IFxCamera {
    fn position(&self) -> Vector;

    fn orientation(&self) -> Matrix3;

    fn inverse_transform(&self) -> Transform;

    fn as_render_camera(&self) -> Option<&dyn IRenderCamera> {
        None
    }
}
