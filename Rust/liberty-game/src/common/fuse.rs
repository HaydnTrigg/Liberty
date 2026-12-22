use crate::common::FuseAction;
use crate::common::IdString;
use crate::common::ObjectId;
use liberty_files::ini::IniReader;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::cmp::Ordering;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct FuseBase {
    pub name: Cell<IdString>,
    pub lifetime: Cell<f32>,
    pub death_fuse: Cell<bool>,
    pub actions: RefCell<Vec<(f32, Rc<dyn FuseAction>)>>,
    pub randomize: Cell<bool>,
    pub burnings: RefCell<Vec<Rc<FuseBurning>>>,
}

impl FuseBase {
    pub fn new_name_lifetime(name: IdString, lifetime: f32) -> Self {
        Self {
            name: Cell::new(name),
            lifetime: Cell::new(lifetime),
            death_fuse: Cell::new(false),
            actions: RefCell::new(Vec::new()),
            randomize: Cell::new(false),
            burnings: RefCell::new(Vec::new()),
        }
    }
    pub fn new() -> Self {
        Self::new_name_lifetime(IdString::new_name(Some("")), -1.0)
    }
    pub fn new_other(other: &Rc<dyn Fuse>) -> Self {
        let other_base = other.fuse_base();
        let actions = other_base
            .actions
            .borrow()
            .iter()
            .map(|(time, action)| (*time, action.clone()))
            .collect::<Vec<_>>();
        let actions = actions
            .into_iter()
            .map(|(time, action)| (time, FuseAction::clone(&*action)))
            .collect();
        Self {
            name: Cell::new(other_base.name.get()),
            lifetime: Cell::new(other_base.lifetime.get()),
            death_fuse: Cell::new(other_base.death_fuse.get()),
            actions: RefCell::new(actions),
            randomize: Cell::new(other_base.randomize.get()),
            burnings: RefCell::new(Vec::new()),
        }
    }
}

pub trait Fuse: Any {
    fn fuse_base(&self) -> &FuseBase;
    fn fuse_rc(&self) -> Rc<dyn Fuse>;
    fn is_burning(&self) -> bool {
        !self.fuse_base().burnings.borrow().is_empty()
    }
    fn is_death_fuse(&self) -> bool {
        self.fuse_base().death_fuse.get()
    }
    fn get_name(&self) -> IdString {
        self.fuse_base().name.get()
    }
    fn destruct(&self) {
        fuse_destruct(self)
    }
    fn delete(&self) {
        self.destruct()
    }
    fn free_actions(&self) {
        fuse_free_actions(self)
    }
    fn free_actions_own(&self) {
        let actions = self.fuse_base().actions.borrow().clone();
        for (_, action) in &actions {
            action.delete();
        }
        self.fuse_base().actions.borrow_mut().clear();
    }
    fn add_action(&self, time: f32, action: &Rc<dyn FuseAction>) -> i32 {
        let index = self.upper_bound(time);
        self.fuse_base()
            .actions
            .borrow_mut()
            .insert(index as usize, (time, action.clone()));
        index
    }
    fn lower_bound(&self, time: f32) -> i32 {
        let actions = self.fuse_base().actions.borrow();
        let mut index = 0usize;
        while index < actions.len() && actions[index].0 < time {
            index += 1;
        }
        index as i32
    }
    fn upper_bound(&self, time: f32) -> i32 {
        let actions = self.fuse_base().actions.borrow();
        let mut index = 0usize;
        while index < actions.len()
            && time
                .partial_cmp(&actions[index].0)
                .is_none_or(Ordering::is_ge)
        {
            index += 1;
        }
        index as i32
    }
    fn read_fuse_values(&self, ini: &mut IniReader) -> bool {
        self.free_actions();
        let base = self.fuse_base();
        let mut name = base.name.get();
        name.clear();
        base.name.set(name);
        base.lifetime.set(-1.0);
        base.death_fuse.set(false);
        while ini.read_value() {
            if ini.is_value("name") {
                base.name.set(IdString::new_name(Some(&ini.value())));
            } else if ini.is_value("lifetime") {
                base.lifetime.set(ini.get_float(0));
            } else if ini.is_value("death_fuse") {
                base.death_fuse.set(ini.get_bool(0));
            }
        }
        true
    }
    fn is_spent(&self) -> bool {
        for burning in self.fuse_base().burnings.borrow().iter() {
            if burning.low.get() <= 0.0 && burning.high.get() >= 1.0 {
                return true;
            }
        }
        false
    }
    fn ignite_at(&self, id: ObjectId, sub_object: u16, start: f32) -> bool {
        let base = self.fuse_base();
        for burning in base.burnings.borrow().iter() {
            if burning.sub_object.get() == sub_object && burning.start.get() == start {
                return false;
            }
        }
        let new_burning = FuseBurning::new();
        new_burning.id.set(id);
        new_burning.sub_object.set(sub_object);
        new_burning.start.set(start);
        new_burning.high.set(start);
        new_burning.low.set(start);
        base.burnings.borrow_mut().push(new_burning);
        true
    }
    fn burn(&self, time: f32) {
        if !self.is_burning() {
            return;
        }
        let base = self.fuse_base();
        let time = time / base.lifetime.get();
        let burnings = base.burnings.borrow().clone();
        for burning in &burnings {
            let low = burning.low.get() - time;
            burning.low.set(if 0.0 < low { low } else { 0.0 });
            let high = time + burning.high.get();
            burning.high.set(if high < 1.0 { high } else { 1.0 });
        }
        let mut index = 0usize;
        while index < base.burnings.borrow().len() {
            let burning = base.burnings.borrow()[index].clone();
            let mut action_index = self.lower_bound(burning.low.get());
            let end_index = self.upper_bound(burning.high.get());
            while action_index < end_index {
                let fuse_action = base.actions.borrow()[action_index as usize].1.clone();
                if !fuse_action.is_triggered_sub_object(burning.sub_object.get()) {
                    fuse_action.trigger(burning.id.get(), burning.sub_object.get());
                }
                action_index += 1;
            }
            index += 1;
        }
    }
    fn un_burn(&self, sub_object: u16, start: f32) -> bool {
        let base = self.fuse_base();
        let index = base.burnings.borrow().iter().position(|burning| {
            burning.sub_object.get() == sub_object && burning.start.get() == start
        });
        let Some(index) = index else {
            return false;
        };
        let burning = base.burnings.borrow()[index].clone();
        let mut action_index = self.lower_bound(burning.low.get());
        let end_index = self.upper_bound(burning.high.get());
        while action_index < end_index {
            let fuse_action = base.actions.borrow()[action_index as usize].1.clone();
            if fuse_action.is_triggered() {
                fuse_action.untrigger(burning.sub_object.get());
            }
            action_index += 1;
        }
        base.burnings.borrow_mut().remove(index);
        true
    }
    fn load(&self) {
        let actions = self.fuse_base().actions.borrow().clone();
        for (_, action) in &actions {
            action.load();
        }
    }
    fn un_load(&self) {
        let actions = self.fuse_base().actions.borrow().clone();
        for (_, action) in &actions {
            action.unload();
        }
    }
    fn randomize_actions(&self) {
        let base = self.fuse_base();
        if !base.randomize.get() {
            return;
        }
        let mut index = 0usize;
        while index < base.actions.borrow().len() {
            let action = base.actions.borrow()[index].1.clone();
            if action.should_randomize() {
                base.actions.borrow_mut().remove(index);
                action.randomize();
                if self.add_action(action.trigger_time(), &action) as usize <= index {
                    index += 1;
                }
            } else {
                index += 1;
            }
        }
        base.randomize.set(false);
    }
    fn override_lifetime(&self, time: f32) {
        if self.is_burning() {
            return;
        }
        self.fuse_base().lifetime.set(time);
    }
}

pub fn fuse_destruct<This: Fuse + ?Sized>(this: &This) {
    this.free_actions_own();
}

pub fn fuse_free_actions<This: Fuse + ?Sized>(this: &This) {
    this.free_actions_own();
}

#[derive(Default)]
pub struct FuseBurning {
    pub this: Weak<Self>,
    pub id: Cell<ObjectId>,
    pub sub_object: Cell<u16>,
    pub start: Cell<f32>,
    pub low: Cell<f32>,
    pub high: Cell<f32>,
}

impl FuseBurning {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            id: Cell::new(Default::default()),
            sub_object: Cell::new(Default::default()),
            start: Cell::new(Default::default()),
            low: Cell::new(Default::default()),
            high: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
