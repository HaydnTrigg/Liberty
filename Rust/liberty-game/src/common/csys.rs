use glam::{Affine3, Mat3, Quat, Vec3};
use liberty_engine::mathematics::mat3_from_quat;
use liberty_engine::scene::EngineInstance;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct Csys {
    pub this: Weak<Self>,
    pub position: Cell<Vec3>,
    pub orientation: Cell<Mat3>,
}

impl Csys {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            position: Cell::new(Default::default()),
            orientation: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_identity(&self) {
        self.position.set(Vec3::new(0.0, 0.0, 0.0));
        self.orientation.set(Mat3::IDENTITY);
    }
    pub fn initialize(&self, position: Vec3, orientation: Mat3) {
        self.position.set(position);
        self.orientation.set(orientation);
    }
    pub fn get_transform(&self) -> Affine3 {
        Affine3::from_mat3_translation(self.orientation.get(), self.position.get())
    }
    pub fn set_transform(&self, transform: Affine3) {
        self.position.set(transform.translation);
        self.orientation.set(transform.matrix3);
    }
    pub fn copy_from(&self, other: &Rc<Csys>) {
        self.position.set(other.position.get());
        self.orientation.set(other.orientation.get());
    }
    pub fn transform_from_frame(&self, position: Vec3) -> Vec3 {
        self.orientation.get() * position + self.position.get()
    }
    pub fn transform_from_frame_orientation(&self, orientation: Mat3) -> Mat3 {
        self.orientation.get() * orientation
    }
    pub fn transform_from_frame_frame(&self, frame: &Rc<Csys>) -> Rc<Csys> {
        let result = Csys::new();
        result
            .position
            .set(self.orientation.get() * frame.position.get() + self.position.get());
        result
            .orientation
            .set(self.orientation.get() * frame.orientation.get());
        result
    }
    pub fn transform_to_frame(&self, position: Vec3) -> Vec3 {
        self.orientation.get().transpose() * (position - self.position.get())
    }
    pub fn transform_to_frame_orientation(&self, orientation: Mat3) -> Mat3 {
        self.orientation.get().transpose() * orientation
    }
    pub fn transform_to_frame_frame(&self, frame: &Rc<Csys>) -> Rc<Csys> {
        let result = Csys::new();
        result
            .position
            .set(self.orientation.get().transpose() * (frame.position.get() - self.position.get()));
        result
            .orientation
            .set(self.orientation.get().transpose() * frame.orientation.get());
        result
    }
    pub fn get_inverse(&self) -> Rc<Csys> {
        let result = Csys::new();
        result
            .position
            .set(-(self.orientation.get().transpose() * self.position.get()));
        result.orientation.set(self.orientation.get().transpose());
        result
    }
    pub fn multiply(frame: &Rc<Csys>, placed: &Rc<Csys>) -> Rc<Csys> {
        frame.transform_from_frame_frame(placed)
    }
    pub fn from_engine_instance(instance: Option<&Rc<EngineInstance>>) -> Rc<Csys> {
        let csys = Csys::new();
        csys.set_transform(instance.map_or(Affine3::IDENTITY, |instance| instance.transform()));
        csys
    }
    pub fn interpolate(start: &Rc<Csys>, end: &Rc<Csys>, fraction: f32) -> Rc<Csys> {
        let result = Csys::new();
        result
            .position
            .set((end.position.get() - start.position.get()) * fraction + start.position.get());
        result.orientation.set(mat3_from_quat(Quat::slerp(
            Quat::from_mat3(&start.orientation.get()),
            Quat::from_mat3(&end.orientation.get()),
            fraction,
        )));
        result
    }
}
