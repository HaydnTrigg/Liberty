use crate::common::ObjectId;
use crate::common::ObjectResult;
use crate::common::ObjectType;
use crate::common::ReadOnlySpaceObject;
use crate::common::SpaceObject;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ShipInfo {
    pub this: Weak<Self>,
    pub my_attitude: Cell<f32>,
    pub their_attitude: Cell<f32>,
    pub r#type: Cell<ObjectType>,
    pub center: Cell<Vector>,
    pub radius: Cell<f32>,
    pub attitude_valid: Cell<bool>,
    pub type_valid: Cell<bool>,
    pub bounds_valid: Cell<bool>,
    pub observer: RefCell<Option<Rc<dyn SpaceObject>>>,
    pub ship: RefCell<Rc<dyn SpaceObject>>,
}

impl ShipInfo {
    pub fn new(observer: Option<&Rc<dyn SpaceObject>>, ship: &Rc<dyn SpaceObject>) -> Rc<Self> {
        let info = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            my_attitude: Cell::new(0.0),
            their_attitude: Cell::new(0.0),
            r#type: Cell::new(ObjectType::default()),
            center: Cell::new(Vector::default()),
            radius: Cell::new(0.0),
            attitude_valid: Cell::new(false),
            type_valid: Cell::new(false),
            bounds_valid: Cell::new(false),
            observer: RefCell::new(None),
            ship: RefCell::new(ship.clone()),
        });
        info.set(observer.cloned(), ship.clone());
        info
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set(&self, observer: Option<Rc<dyn SpaceObject>>, ship: Rc<dyn SpaceObject>) {
        *self.observer.borrow_mut() = observer;
        *self.ship.borrow_mut() = ship;
        self.type_valid.set(false);
        self.attitude_valid.set(false);
        self.bounds_valid.set(false);
    }
    pub fn get_ship(&self) -> Rc<dyn SpaceObject> {
        self.ship.borrow().clone()
    }
    pub fn get_id(&self) -> ObjectId {
        self.get_ship().get_id()
    }
    pub fn is_player(&self) -> bool {
        self.get_ship().is_player()
    }
    pub fn get_orientation(&self) -> Matrix3 {
        self.get_ship().get_orientation()
    }
    pub fn get_transform(&self) -> Transform {
        self.get_ship().get_transform()
    }
    pub fn get_heading(&self) -> Vector {
        -self.get_ship().get_orientation().get_k()
    }
    pub fn get_velocity(&self) -> Vector {
        self.get_ship().get_velocity()
    }
    pub fn get_speed(&self) -> f32 {
        self.get_velocity().magnitude()
    }
    pub fn get_target(&self) -> Option<Rc<dyn SpaceObject>> {
        let mut target = None;
        self.get_ship().get_target(&mut target);
        target
    }
    pub fn get_subtarget(&self) -> u16 {
        let mut subtarget = 0u16;
        self.get_ship().get_subtarget(&mut subtarget);
        subtarget
    }
    pub fn get_hit_points(&self) -> f32 {
        let mut hit_points = 0.0;
        let mut max_hit_points = 0.0;
        self.get_ship()
            .get_status_max_hit_points(&mut hit_points, &mut max_hit_points);
        hit_points
    }
    pub fn get_max_hit_points(&self) -> f32 {
        let mut hit_points = 0.0;
        let mut max_hit_points = 0.0;
        self.get_ship()
            .get_status_max_hit_points(&mut hit_points, &mut max_hit_points);
        max_hit_points
    }
    pub fn update_bounds(&self) {
        if !self.bounds_valid.get() {
            self.bounds_valid.set(true);
            let mut radius = self.radius.get();
            let mut center = self.center.get();
            self.get_ship()
                .get_physical_radius(&mut radius, &mut center);
            self.radius.set(radius);
            self.center.set(center);
        }
    }
    pub fn get_center(&self) -> Vector {
        self.update_bounds();
        self.center.get()
    }
    pub fn get_radius(&self) -> f32 {
        self.update_bounds();
        self.radius.get()
    }
    pub fn get_object_type(&self) -> ObjectType {
        if !self.type_valid.get() {
            let mut r#type = self.r#type.get();
            self.get_ship().query_object_type(&mut r#type);
            self.r#type.set(r#type);
            self.type_valid.set(true);
        }
        self.r#type.get()
    }
    pub fn get_my_attitude(&self) -> f32 {
        let mut mine = 0.0;
        let mut theirs = 0.0;
        self.get_attitude(&mut mine, &mut theirs);
        mine
    }
    pub fn get_their_attitude(&self) -> f32 {
        let mut mine = 0.0;
        let mut theirs = 0.0;
        self.get_attitude(&mut mine, &mut theirs);
        theirs
    }
    pub fn get_attitude(&self, mine: &mut f32, theirs: &mut f32) {
        if !self.attitude_valid.get() {
            self.my_attitude.set(0.0);
            self.their_attitude.set(0.0);
            let observer = self.observer.borrow().clone();
            let mut my_attitude = self.my_attitude.get();
            let mut their_attitude = self.their_attitude.get();
            let ok = match observer {
                Some(observer) => {
                    let ship: Rc<dyn ReadOnlySpaceObject> = self.get_ship();
                    observer.get_attitude_towards_symmetrical(
                        &mut my_attitude,
                        Some(&ship),
                        &mut their_attitude,
                    ) == ObjectResult::Ok
                }
                None => false,
            };
            self.my_attitude.set(my_attitude);
            self.their_attitude.set(their_attitude);
            if !ok {
                self.my_attitude.set(0.0);
                self.their_attitude.set(0.0);
            }
            self.attitude_valid.set(true);
        }
        *mine = self.my_attitude.get();
        *theirs = self.their_attitude.get();
    }
}
