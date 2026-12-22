use crate::content::IReferenceCounted;
use crate::content::encounters::BattleEncounterDescription;
use crate::content::encounters::EncounterDescription;
use crate::content::random_missions::DestroyMissionInfo;
use crate::content::random_missions::RandomMissionInfo;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct CountedReference<T: ?Sized> {
    pub this: Weak<Self>,
    pub object: RefCell<Option<Rc<T>>>,
}

impl<T: IReferenceCounted + ?Sized + 'static> CountedReference<T> {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            object: RefCell::new(Default::default()),
        })
    }
    pub fn new_target(target: Option<Rc<T>>) -> Rc<Self> {
        let reference = Self::new();
        *reference.object.borrow_mut() = target;
        let object = reference.object.borrow().clone();
        if let Some(object) = object {
            object.add_reference();
        }
        reference
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn dispose(&self) {
        self.release();
    }
    pub fn release(&self) {
        let object = self.object.borrow().clone();
        if let Some(object) = object {
            object.release();
            *self.object.borrow_mut() = None;
        }
    }
    pub fn copy_from<TDerived: CountedUpcast<T> + IReferenceCounted + ?Sized + 'static>(
        &self,
        other: &Rc<CountedReference<TDerived>>,
    ) {
        let other_object = other.object.borrow().clone();
        if !same_object(self.object.borrow().as_ref(), other_object.as_ref()) {
            self.release();
            let object = TDerived::counted_upcast(other.required());
            *self.object.borrow_mut() = Some(object.clone());
            object.add_reference();
        }
    }
    pub fn assign(&self, other: &Rc<CountedReference<T>>) {
        self.release();
        let object = other.object.borrow().clone();
        *self.object.borrow_mut() = object.clone();
        if let Some(object) = object {
            object.add_reference();
        }
    }
    pub fn copy_from_other(&self, other: Option<Rc<T>>) {
        if !same_object(self.object.borrow().as_ref(), other.as_ref()) {
            self.release();
            *self.object.borrow_mut() = other.clone();
            if let Some(object) = other {
                object.add_reference();
            }
        }
    }
    pub fn required(&self) -> Rc<T> {
        self.object
            .borrow()
            .clone()
            .unwrap_or_else(|| panic!("The {} reference is empty.", type_name_of::<T>()))
    }
}

fn same_object<A: ?Sized, B: ?Sized>(first: Option<&Rc<A>>, second: Option<&Rc<B>>) -> bool {
    match (first, second) {
        (None, None) => true,
        (Some(first), Some(second)) => std::ptr::addr_eq(Rc::as_ptr(first), Rc::as_ptr(second)),
        _ => false,
    }
}

fn type_name_of<T: ?Sized>() -> String {
    let name = std::any::type_name::<T>();
    let name = name.strip_prefix("dyn ").unwrap_or(name);
    name.rsplit("::").next().unwrap_or(name).to_string()
}

pub trait CountedUpcast<T: ?Sized> {
    fn counted_upcast(this: Rc<Self>) -> Rc<T>;
}

impl<T: ?Sized> CountedUpcast<T> for T {
    fn counted_upcast(this: Rc<Self>) -> Rc<T> {
        this
    }
}

impl CountedUpcast<dyn EncounterDescription> for BattleEncounterDescription {
    fn counted_upcast(this: Rc<Self>) -> Rc<dyn EncounterDescription> {
        this
    }
}

impl CountedUpcast<dyn RandomMissionInfo> for DestroyMissionInfo {
    fn counted_upcast(this: Rc<Self>) -> Rc<dyn RandomMissionInfo> {
        this
    }
}
