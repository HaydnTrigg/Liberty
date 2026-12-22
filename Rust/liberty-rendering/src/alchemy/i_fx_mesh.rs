use liberty_engine::cameras::IFxCamera;
use liberty_engine::mathematics::Transform;

pub trait IFxMesh {
    fn transform(&self) -> Transform;

    fn set_transform(&self, value: Transform);

    fn update(&self, seconds: f32);

    fn render(&self, camera: &dyn IFxCamera);

    fn destroy(&self);
}
