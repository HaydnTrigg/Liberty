use crate::common::AmbientScriptInfo;
use crate::common::CharacterPlacementInfo;
use crate::common::FlashLightSetInfo;
use crate::common::RoomButtonInfo;
use crate::common::RoomCameraInfo;
use crate::common::RoomLightInfo;
use crate::common::RoomPropInfo;
use crate::common::SetpointInfo;
use crate::common::ShipPlacementInfo;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub trait OwnerVectorItem {
    fn create() -> Rc<Self>;
    fn delete_item(&self) {}
}

impl OwnerVectorItem for RoomCameraInfo {
    fn create() -> Rc<Self> {
        RoomCameraInfo::new()
    }
}

impl OwnerVectorItem for RoomLightInfo {
    fn create() -> Rc<Self> {
        RoomLightInfo::new()
    }
    fn delete_item(&self) {
        self.delete();
    }
}

impl OwnerVectorItem for RoomPropInfo {
    fn create() -> Rc<Self> {
        RoomPropInfo::new()
    }
    fn delete_item(&self) {
        self.delete();
    }
}

impl OwnerVectorItem for SetpointInfo {
    fn create() -> Rc<Self> {
        SetpointInfo::new()
    }
    fn delete_item(&self) {
        self.delete();
    }
}

impl OwnerVectorItem for CharacterPlacementInfo {
    fn create() -> Rc<Self> {
        CharacterPlacementInfo::new()
    }
    fn delete_item(&self) {
        self.delete();
    }
}

impl OwnerVectorItem for ShipPlacementInfo {
    fn create() -> Rc<Self> {
        ShipPlacementInfo::new()
    }
    fn delete_item(&self) {
        self.delete();
    }
}

impl OwnerVectorItem for RoomButtonInfo {
    fn create() -> Rc<Self> {
        RoomButtonInfo::new()
    }
    fn delete_item(&self) {
        self.delete();
    }
}

impl OwnerVectorItem for FlashLightSetInfo {
    fn create() -> Rc<Self> {
        FlashLightSetInfo::new()
    }
    fn delete_item(&self) {
        self.delete();
    }
}

impl OwnerVectorItem for AmbientScriptInfo {
    fn create() -> Rc<Self> {
        AmbientScriptInfo::new()
    }
    fn delete_item(&self) {
        self.delete();
    }
}

#[derive(Default)]
pub struct OwnerVector<T: ?Sized> {
    pub this: Weak<Self>,
    pub items: RefCell<Vec<Rc<T>>>,
}

impl<T: ?Sized + 'static> OwnerVector<T> {
    pub fn new() -> Rc<Self> {
        let vector = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            items: RefCell::new(Vec::new()),
        });
        vector.items.borrow_mut().clear();
        vector
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn clear(&self) {
        self.items.borrow_mut().clear();
    }
    pub fn count(&self) -> i32 {
        self.items.borrow().len() as i32
    }
    pub fn get(&self, index: i32) -> Rc<T> {
        self.items.borrow()[index as usize].clone()
    }
}

impl<T: OwnerVectorItem + ?Sized + 'static> OwnerVector<T> {
    pub fn destroy(&self) {
        let mut item_index: u32 = 0;
        while item_index < self.items.borrow().len() as u32 {
            let item = self.items.borrow()[item_index as usize].clone();
            item.delete_item();
            item_index += 1;
        }
        self.items.borrow_mut().clear();
    }
    pub fn add(&self) -> Rc<T> {
        let item = T::create();
        self.items.borrow_mut().push(item.clone());
        item
    }
}
