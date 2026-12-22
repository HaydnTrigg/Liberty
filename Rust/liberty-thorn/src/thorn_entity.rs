use std::any::Any;
use std::cell::{Cell, RefCell};
use std::cmp::Ordering;
use std::collections::BTreeMap;
use std::rc::Rc;

use liberty_engine::mathematics::{Matrix3, Vector};

use crate::thorn_scene::ThornScene;
use crate::{ThornControl, ThornEntityType};

pub type ThornEntityRef = Rc<dyn ThornEntity>;

pub trait ThornEntity: Any {
    fn base(&self) -> &ThornEntityBase;

    fn bind(&self, control: Rc<dyn ThornControl>) {
        self.base().bind_control(control);
    }

    fn release(&self) {
        self.base().release_control();
    }

    #[doc(hidden)]
    fn initialize(&self) {}

    #[doc(hidden)]
    fn set_position(&self, position: Vector) {
        self.base().set_position_base(position);
    }

    #[doc(hidden)]
    fn set_orientation(&self, orientation: Matrix3) {
        self.base().set_orientation_base(orientation);
    }
}

impl dyn ThornEntity {
    pub fn is<T: ThornEntity>(&self) -> bool {
        (self as &dyn Any).is::<T>()
    }

    pub fn downcast_ref<T: ThornEntity>(&self) -> Option<&T> {
        (self as &dyn Any).downcast_ref::<T>()
    }

    pub fn downcast_rc<T: ThornEntity>(self: &Rc<Self>) -> Option<Rc<T>> {
        let any: Rc<dyn Any> = self.clone();
        any.downcast::<T>().ok()
    }
}

pub struct ThornEntityBase {
    pub entity_type: Cell<ThornEntityType>,
    pub is_reference: Cell<bool>,
    pub lit_ambient: Cell<bool>,
    pub lit_dynamic: Cell<bool>,
    pub is_3d_sound: Cell<bool>,
    pub position: Cell<Vector>,
    pub orientation: Cell<Matrix3>,
    pub label: RefCell<Option<String>>,
    pub template_name: RefCell<Option<String>>,
    pub light_group: Cell<u8>,
    pub sort_group: Cell<i8>,
    pub is_star_sphere: Cell<bool>,
    pub is_backdrop: Cell<bool>,
    index: Cell<i32>,
    user_strings: RefCell<BTreeMap<NoCaseKey, String>>,
    scene: RefCell<Option<Rc<ThornScene>>>,
    control: RefCell<Option<Rc<dyn ThornControl>>>,
}

impl ThornEntityBase {
    pub const INVALID_INDEX: i32 = -1;

    pub fn new() -> ThornEntityBase {
        ThornEntityBase {
            entity_type: Cell::new(ThornEntityType::default()),
            is_reference: Cell::new(false),
            lit_ambient: Cell::new(false),
            lit_dynamic: Cell::new(false),
            is_3d_sound: Cell::new(false),
            position: Cell::new(Vector::default()),
            orientation: Cell::new(Matrix3::identity()),
            label: RefCell::new(None),
            template_name: RefCell::new(None),
            light_group: Cell::new(0),
            sort_group: Cell::new(0),
            is_star_sphere: Cell::new(false),
            is_backdrop: Cell::new(false),
            index: Cell::new(Self::INVALID_INDEX),
            user_strings: RefCell::new(BTreeMap::new()),
            scene: RefCell::new(None),
            control: RefCell::new(None),
        }
    }

    pub fn index(&self) -> i32 {
        self.index.get()
    }

    pub(crate) fn set_index(&self, index: i32) {
        self.index.set(index);
    }

    pub(crate) fn set_user_string(&self, name: String, text: String) {
        self.user_strings.borrow_mut().insert(NoCaseKey(name), text);
    }

    pub(crate) fn scene(&self) -> Option<Rc<ThornScene>> {
        self.scene.borrow().clone()
    }

    pub(crate) fn set_scene(&self, scene: Option<Rc<ThornScene>>) {
        *self.scene.borrow_mut() = scene;
    }

    pub(crate) fn control(&self) -> Option<Rc<dyn ThornControl>> {
        self.control.borrow().clone()
    }

    pub fn user_string(&self, name: &str) -> Option<String> {
        self.user_strings
            .borrow()
            .get(&NoCaseKey(name.to_string()))
            .cloned()
    }

    pub(crate) fn bind_control(&self, control: Rc<dyn ThornControl>) {
        *self.control.borrow_mut() = Some(control);
    }

    pub(crate) fn release_control(&self) {
        let control = self.control.borrow_mut().take();
        drop(control);
    }

    pub(crate) fn set_position_base(&self, position: Vector) {
        self.position.set(position);
        if let Some(control) = self.control() {
            let mut converted = position;
            if let Some(scene) = self.scene() {
                converted = scene.transform.get() * position;
            }
            control.set_position(converted);
        }
    }

    pub(crate) fn set_orientation_base(&self, orientation: Matrix3) {
        self.orientation.set(orientation);
        if let Some(control) = self.control() {
            let mut converted = orientation;
            if let Some(scene) = self.scene() {
                converted = scene.transform.get().orientation * orientation;
            }
            control.set_orientation(converted);
        }
    }

    pub(crate) fn get_position(&self) -> Vector {
        if let Some(control) = self.control() {
            self.position.set(control.get_position(self.position.get()));
            if let Some(scene) = self.scene() {
                let inverse = scene.transform.get().inverse();
                self.position.set(inverse * self.position.get());
            }
        }
        self.position.get()
    }

    pub(crate) fn get_orientation(&self) -> Matrix3 {
        if let Some(control) = self.control() {
            self.orientation
                .set(control.get_orientation(self.orientation.get()));
            if let Some(scene) = self.scene() {
                let inverse = scene.transform.get().inverse();
                self.orientation
                    .set(inverse.orientation * self.orientation.get());
            }
        }
        self.orientation.get()
    }

    #[cfg(feature = "testing")]
    pub fn user_strings_for_testing(&self) -> Vec<(String, String)> {
        self.user_strings
            .borrow()
            .iter()
            .map(|(key, value)| (key.0.clone(), value.clone()))
            .collect()
    }

    #[cfg(feature = "testing")]
    pub fn has_control_for_testing(&self) -> bool {
        self.control.borrow().is_some()
    }
}

impl Default for ThornEntityBase {
    fn default() -> ThornEntityBase {
        ThornEntityBase::new()
    }
}

impl ThornEntity for ThornEntityBase {
    fn base(&self) -> &ThornEntityBase {
        self
    }
}

struct NoCaseKey(String);

impl NoCaseKey {
    fn order(left: &str, right: &str) -> Ordering {
        let left: Vec<u16> = left.encode_utf16().collect();
        let right: Vec<u16> = right.encode_utf16().collect();
        let length = left.len().min(right.len());
        for index in 0..length {
            let order = fold(left[index]) - fold(right[index]);
            if order != 0 {
                return order.cmp(&0);
            }
        }
        left.len().cmp(&right.len())
    }
}

impl PartialEq for NoCaseKey {
    fn eq(&self, other: &NoCaseKey) -> bool {
        NoCaseKey::order(&self.0, &other.0) == Ordering::Equal
    }
}

impl Eq for NoCaseKey {}

impl PartialOrd for NoCaseKey {
    fn partial_cmp(&self, other: &NoCaseKey) -> Option<Ordering> {
        Some(self.cmp(other))
    }
}

impl Ord for NoCaseKey {
    fn cmp(&self, other: &NoCaseKey) -> Ordering {
        NoCaseKey::order(&self.0, &other.0)
    }
}

fn fold(character: u16) -> i32 {
    if (b'A' as u16..=b'Z' as u16).contains(&character) {
        character as i32 + (b'a' - b'A') as i32
    } else {
        character as i32
    }
}
