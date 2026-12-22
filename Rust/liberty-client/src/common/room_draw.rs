use crate::bases::RoomObject;
use crate::bases::SupportObject;
use liberty_rendering::materials::IBatchClient;
use std::any::TypeId;
use std::rc::Rc;
use std::rc::Weak;

pub struct RoomDraw {
    pub this: Weak<Self>,
    pub room: Rc<RoomObject>,
    pub object: Rc<dyn SupportObject>,
}

impl RoomDraw {
    pub fn new(room: &Rc<RoomObject>, object: &Rc<dyn SupportObject>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            room: room.clone(),
            object: object.clone(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn equality_contract(&self) -> TypeId {
        TypeId::of::<RoomDraw>()
    }
    pub fn room(&self) -> Rc<RoomObject> {
        self.room.clone()
    }
    pub fn object(&self) -> Rc<dyn SupportObject> {
        self.object.clone()
    }
}

impl IBatchClient for RoomDraw {
    fn light(&self) {
        self.room.light_object(&self.object);
    }
}
