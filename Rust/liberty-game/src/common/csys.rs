use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Quaternion;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct Csys {
    pub this: Weak<Self>,
    pub position: Cell<Vector>,
    pub orientation: Cell<Matrix3>,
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
        self.position.set(Vector::new(0.0, 0.0, 0.0));
        self.orientation.set(Matrix3::identity());
    }
    pub fn initialize(&self, position: Vector, orientation: Matrix3) {
        self.position.set(position);
        self.orientation.set(orientation);
    }
    pub fn get_transform(&self) -> Transform {
        Transform::new(self.orientation.get(), self.position.get())
    }
    pub fn set_transform(&self, transform: Transform) {
        self.position.set(transform.translation);
        self.orientation.set(transform.orientation);
    }
    pub fn copy_from(&self, other: &Rc<Csys>) {
        self.position.set(other.position.get());
        self.orientation.set(other.orientation.get());
    }
    pub fn transform_from_frame(&self, position: Vector) -> Vector {
        self.orientation.get() * position + self.position.get()
    }
    pub fn transform_from_frame_orientation(&self, orientation: Matrix3) -> Matrix3 {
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
    pub fn transform_to_frame(&self, position: Vector) -> Vector {
        Matrix3::transpose_multiply(self.orientation.get(), position - self.position.get())
    }
    pub fn transform_to_frame_orientation(&self, orientation: Matrix3) -> Matrix3 {
        self.orientation.get().transpose() * orientation
    }
    pub fn transform_to_frame_frame(&self, frame: &Rc<Csys>) -> Rc<Csys> {
        let result = Csys::new();
        result.position.set(Matrix3::transpose_multiply(
            self.orientation.get(),
            frame.position.get() - self.position.get(),
        ));
        result
            .orientation
            .set(self.orientation.get().transpose() * frame.orientation.get());
        result
    }
    pub fn get_inverse(&self) -> Rc<Csys> {
        let result = Csys::new();
        result.position.set(-Matrix3::transpose_multiply(
            self.orientation.get(),
            self.position.get(),
        ));
        result.orientation.set(self.orientation.get().transpose());
        result
    }
    pub fn multiply(frame: &Rc<Csys>, placed: &Rc<Csys>) -> Rc<Csys> {
        frame.transform_from_frame_frame(placed)
    }
    pub fn from_engine_instance(instance: Option<&Rc<EngineInstance>>) -> Rc<Csys> {
        let csys = Csys::new();
        csys.set_transform(instance.map_or(Transform::identity(), |instance| instance.transform()));
        csys
    }
    pub fn interpolate(start: &Rc<Csys>, end: &Rc<Csys>, fraction: f32) -> Rc<Csys> {
        let result = Csys::new();
        result
            .position
            .set((end.position.get() - start.position.get()) * fraction + start.position.get());
        result
            .orientation
            .set(Matrix3::from_quaternion(Quaternion::slerp(
                Quaternion::from_matrix(start.orientation.get()),
                Quaternion::from_matrix(end.orientation.get()),
                fraction,
            )));
        result
    }
}
