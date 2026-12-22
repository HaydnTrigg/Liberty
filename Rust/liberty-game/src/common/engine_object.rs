use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::BoundingSphere;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::IInstanceHandler;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;

#[derive(Default)]
pub struct EngineObjectBase {
    pub instance: RefCell<Option<Rc<EngineInstance>>>,
    pub transform: Cell<Transform>,
    pub radius: Cell<f32>,
    pub center: Cell<Vector>,
}

impl EngineObjectBase {
    pub fn new() -> Self {
        Self {
            instance: RefCell::new(None),
            transform: Cell::new(Transform::identity()),
            radius: Cell::new(0.0),
            center: Cell::new(Vector::new(0.0, 0.0, 0.0)),
        }
    }
}

pub trait EngineObject: Any + IInstanceHandler {
    fn engine_object_base(&self) -> &EngineObjectBase;
    fn engine_object_rc(&self) -> Rc<dyn EngineObject>;
    fn destruct(&self) {
        engine_object_destruct(self)
    }
    fn delete(&self) {
        self.destruct()
    }
    fn get_radius(&self) -> f32 {
        self.engine_object_base().radius.get()
    }
    fn required_instance(&self) -> Rc<EngineInstance> {
        self.engine_object_base()
            .instance
            .borrow()
            .clone()
            .expect("The object has no engine instance.")
    }
}

pub fn engine_object_destruct<This: EngineObject + ?Sized>(_this: &This) {}

pub fn engine_object_initialize_instance<This: EngineObject + ?Sized>(
    this: &This,
    instance: &Rc<EngineInstance>,
) {
    *this.engine_object_base().instance.borrow_mut() = Some(instance.clone());
}

pub fn engine_object_create_instance<This: EngineObject + ?Sized>(_this: &This) {}

pub fn engine_object_destroy_instance<This: EngineObject + ?Sized>(this: &This) {
    *this.engine_object_base().instance.borrow_mut() = None;
}

pub fn engine_object_set_position<This: EngineObject + ?Sized>(this: &This, position: Vector) {
    let base = this.engine_object_base();
    let mut transform = base.transform.get();
    transform.translation = position;
    base.transform.set(transform);
}

pub fn engine_object_get_position<This: EngineObject + ?Sized>(this: &This) -> Vector {
    this.engine_object_base().transform.get().translation
}

pub fn engine_object_set_orientation<This: EngineObject + ?Sized>(
    this: &This,
    orientation: Matrix3,
) {
    let base = this.engine_object_base();
    let mut transform = base.transform.get();
    transform.orientation = orientation;
    base.transform.set(transform);
}

pub fn engine_object_get_orientation<This: EngineObject + ?Sized>(this: &This) -> Matrix3 {
    this.engine_object_base().transform.get().orientation
}

pub fn engine_object_set_transform<This: EngineObject + ?Sized>(this: &This, transform: Transform) {
    this.engine_object_base().transform.set(transform);
}

pub fn engine_object_get_transform<This: EngineObject + ?Sized>(this: &This) -> Transform {
    this.engine_object_base().transform.get()
}

pub fn engine_object_bounds<This: EngineObject + ?Sized>(this: &This) -> BoundingSphere {
    let base = this.engine_object_base();
    BoundingSphere::new(base.radius.get(), base.center.get())
}

pub fn engine_object_set_bounds<This: EngineObject + ?Sized>(this: &This, value: BoundingSphere) {
    let base = this.engine_object_base();
    base.radius.set(value.radius);
    base.center.set(value.center);
}

pub fn engine_object_joint_changed<This: EngineObject + ?Sized>(_this: &This) -> bool {
    false
}
