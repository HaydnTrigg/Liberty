use crate::GameRandom;
use crate::common::ObjectId;
use liberty_files::ini::IniReader;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;

#[derive(Default)]
pub struct FuseActionBase {
    pub trigger_time: Cell<f32>,
    pub trigger_time_max: Cell<f32>,
    pub load_count: Cell<i32>,
    pub triggered: Cell<bool>,
    pub triggered_sub_objects: RefCell<Vec<u16>>,
}

impl FuseActionBase {
    pub fn new() -> Self {
        Self {
            trigger_time: Cell::new(-1.0),
            trigger_time_max: Cell::new(-1.0),
            load_count: Cell::new(0),
            triggered: Cell::new(false),
            triggered_sub_objects: RefCell::new(Vec::new()),
        }
    }
}

pub trait FuseAction: Any {
    fn fuse_action_base(&self) -> &FuseActionBase;
    fn fuse_action_rc(&self) -> Rc<dyn FuseAction>;
    fn destruct(&self) {
        fuse_action_destruct(self)
    }
    fn delete(&self) {
        self.destruct()
    }
    fn clone(&self) -> Rc<dyn FuseAction>;
    fn read(&self, ini: &mut IniReader) -> bool;
    fn is_triggered(&self) -> bool {
        fuse_action_is_triggered(self)
    }
    fn should_randomize(&self) -> bool {
        fuse_action_should_randomize(self)
    }
    fn trigger_time(&self) -> f32 {
        self.fuse_action_base().trigger_time.get()
    }
    fn set_trigger_time(&self, value: f32) {
        self.fuse_action_base().trigger_time.set(value);
    }
    fn is_triggered_sub_object(&self, sub_object: u16) -> bool {
        fuse_action_is_triggered_sub_object(self, sub_object)
    }
    fn trigger(&self, object_id: ObjectId, sub_object: u16) {
        fuse_action_trigger(self, object_id, sub_object)
    }
    fn untrigger(&self, sub_object: u16) {
        fuse_action_untrigger(self, sub_object)
    }
    fn load(&self) -> i32 {
        fuse_action_load(self)
    }
    fn unload(&self) -> i32 {
        fuse_action_unload(self)
    }
    fn copy_archetype_properties(&self, action: &Rc<dyn FuseAction>) {
        fuse_action_copy_archetype_properties(self, action)
    }
    fn read_fuse_action_value(&self, ini: &mut IniReader) -> bool {
        if !ini.is_value("at_t") {
            return false;
        }
        self.set_trigger_time(ini.get_float(0));
        if !ini.is_empty(1) {
            self.fuse_action_base()
                .trigger_time_max
                .set(ini.get_float(1));
        }
        true
    }
    fn randomize(&self) {
        fuse_action_andomize(self)
    }
}

pub fn fuse_action_destruct<This: FuseAction + ?Sized>(_this: &This) {}

pub fn fuse_action_is_triggered<This: FuseAction + ?Sized>(this: &This) -> bool {
    this.fuse_action_base().triggered.get()
}

pub fn fuse_action_should_randomize<This: FuseAction + ?Sized>(this: &This) -> bool {
    this.fuse_action_base().trigger_time_max.get() != -1.0
}

pub fn fuse_action_is_triggered_sub_object<This: FuseAction + ?Sized>(
    this: &This,
    sub_object: u16,
) -> bool {
    if !this.fuse_action_base().triggered.get() {
        return false;
    }
    this.fuse_action_base()
        .triggered_sub_objects
        .borrow()
        .contains(&sub_object)
}

pub fn fuse_action_trigger<This: FuseAction + ?Sized>(
    this: &This,
    _object_id: ObjectId,
    sub_object: u16,
) {
    let base = this.fuse_action_base();
    base.triggered.set(true);
    let mut sub_objects = base.triggered_sub_objects.borrow_mut();
    if !sub_objects.contains(&sub_object) {
        sub_objects.push(sub_object);
    }
}

pub fn fuse_action_untrigger<This: FuseAction + ?Sized>(this: &This, sub_object: u16) {
    let mut sub_objects = this.fuse_action_base().triggered_sub_objects.borrow_mut();
    if let Some(index) = sub_objects.iter().position(|value| *value == sub_object) {
        sub_objects.remove(index);
    }
}

pub fn fuse_action_load<This: FuseAction + ?Sized>(this: &This) -> i32 {
    let count = this.fuse_action_base().load_count.get().wrapping_add(1);
    this.fuse_action_base().load_count.set(count);
    count
}

pub fn fuse_action_unload<This: FuseAction + ?Sized>(this: &This) -> i32 {
    let count = this.fuse_action_base().load_count.get().wrapping_sub(1);
    this.fuse_action_base().load_count.set(count);
    count
}

pub fn fuse_action_copy_archetype_properties<This: FuseAction + ?Sized>(
    this: &This,
    action: &Rc<dyn FuseAction>,
) {
    this.set_trigger_time(action.trigger_time());
    this.fuse_action_base()
        .trigger_time_max
        .set(action.fuse_action_base().trigger_time_max.get());
}

pub fn fuse_action_andomize<This: FuseAction + ?Sized>(this: &This) {
    let high = this.fuse_action_base().trigger_time_max.get();
    let low = this.trigger_time();
    let fraction = GameRandom::next_single();
    this.fuse_action_base().trigger_time_max.set(-1.0);
    this.set_trigger_time(low + fraction * (high - low));
}
