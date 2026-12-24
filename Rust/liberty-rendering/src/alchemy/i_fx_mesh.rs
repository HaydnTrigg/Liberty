use glam::Affine3;
use liberty_engine::cameras::IFxCamera;

pub trait IFxMesh {
    fn transform(&self) -> Affine3;

    fn set_transform(&self, value: Affine3);

    fn update(&self, seconds: f32);

    fn render(&self, camera: &dyn IFxCamera);

    fn destroy(&self);
}
