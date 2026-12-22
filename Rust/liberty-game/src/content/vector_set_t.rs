use crate::common::ArchetypeId;
use crate::common::BaseId;
use crate::common::ClientId;
use crate::common::Costume;
use crate::common::GoodId;
use crate::common::ObjectId;
use crate::common::ReputationGroupId;
use crate::common::SystemId;
use crate::content::PatrolPathObject;
use crate::content::ScanCargo;
use crate::content::SolarKind;
use crate::content::TradeLane;
use crate::content::TradeLaneRings;
use crate::content::encounters::LootGoal;
use crate::content::players::ContentPlayer;
use std::cell::RefCell;
use std::marker::PhantomData;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct VectorSet<T> {
    pub this: Weak<Self>,
    pub base: RefCell<Vec<T>>,
    pub phantom_t: PhantomData<T>,
}

impl<T: 'static> VectorSet<T> {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: Default::default(),
            phantom_t: Default::default(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl<T: VectorSetItem> VectorSet<T> {
    pub fn new_values(values: &[T]) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: RefCell::new(values.to_vec()),
            phantom_t: Default::default(),
        })
    }
    pub fn contains(&self, value: &T) -> bool {
        self.base
            .borrow()
            .iter()
            .any(|entry| entry.vector_set_equals(value))
    }
    pub fn add_unique(&self, value: &T) {
        if !self.contains(value) {
            self.base.borrow_mut().push(value.clone());
        }
    }
    pub fn add_unique_values(&self, values: &[T]) {
        for value in values {
            self.add_unique(value);
        }
    }
}

pub trait VectorSetItem: Clone + 'static {
    fn vector_set_equals(&self, other: &Self) -> bool;
}

macro_rules! vector_set_value_items {
    ($($type:ty),*) => {
        $(impl VectorSetItem for $type {
            fn vector_set_equals(&self, other: &Self) -> bool {
                self == other
            }
        })*
    };
}

macro_rules! vector_set_reference_items {
    ($($type:ty),*) => {
        $(impl VectorSetItem for Rc<$type> {
            fn vector_set_equals(&self, other: &Self) -> bool {
                Rc::ptr_eq(self, other)
            }
        })*
    };
}

vector_set_value_items!(
    u32,
    i32,
    String,
    ObjectId,
    ReputationGroupId,
    ClientId,
    BaseId,
    SystemId,
    GoodId,
    ArchetypeId,
    SolarKind,
    LootGoal,
    Costume
);
vector_set_reference_items!(ContentPlayer, PatrolPathObject, TradeLane, TradeLaneRings);

impl VectorSetItem for Rc<ScanCargo> {
    fn vector_set_equals(&self, other: &Self) -> bool {
        self.equals(Some(other))
    }
}
