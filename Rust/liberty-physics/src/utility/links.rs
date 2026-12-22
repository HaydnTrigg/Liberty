use std::cell::Cell;
use std::fmt;
use std::rc::{Rc, Weak};

pub fn same<T: ?Sized, U: ?Sized>(first: &Rc<T>, second: &Rc<U>) -> bool {
    Rc::as_ptr(first) as *const () == Rc::as_ptr(second) as *const ()
}

pub fn same_option<T: ?Sized, U: ?Sized>(first: &Option<Rc<T>>, second: &Option<Rc<U>>) -> bool {
    match (first, second) {
        (Some(first), Some(second)) => same(first, second),
        (None, None) => true,
        _ => false,
    }
}

pub fn identity_hash<T: ?Sized>(value: &Rc<T>) -> i32 {
    let address = Rc::as_ptr(value) as *const () as usize as u64;
    ((address >> 4) ^ (address >> 36)) as i32
}

pub fn identity_hash_option<T: ?Sized>(value: &Option<Rc<T>>) -> i32 {
    match value {
        Some(value) => identity_hash(value),
        None => 0,
    }
}

pub struct Link<T: ?Sized>(Cell<Option<Rc<T>>>);

impl<T: ?Sized> Link<T> {
    pub fn new(value: Rc<T>) -> Link<T> {
        Link(Cell::new(Some(value)))
    }

    pub fn empty() -> Link<T> {
        Link(Cell::new(None))
    }

    pub fn get(&self) -> Rc<T> {
        let value = self.0.take();
        let result = value.clone();
        self.0.set(value);
        result.expect("The reference is not set.")
    }

    pub fn set(&self, value: Rc<T>) {
        self.0.set(Some(value));
    }

    pub fn is(&self, other: &Rc<T>) -> bool {
        let value = self.0.take();
        let result = value.as_ref().is_some_and(|value| same(value, other));
        self.0.set(value);
        result
    }

    pub fn is_set(&self) -> bool {
        let value = self.0.take();
        let result = value.is_some();
        self.0.set(value);
        result
    }

    pub fn clear(&self) {
        self.0.set(None);
    }
}

impl<T: ?Sized> Default for Link<T> {
    fn default() -> Link<T> {
        Link::empty()
    }
}

impl<T: ?Sized> fmt::Debug for Link<T> {
    fn fmt(&self, formatter: &mut fmt::Formatter<'_>) -> fmt::Result {
        formatter.write_str("Link")
    }
}

pub struct OptLink<T: ?Sized>(Cell<Option<Rc<T>>>);

impl<T: ?Sized> OptLink<T> {
    pub fn new(value: Option<Rc<T>>) -> OptLink<T> {
        OptLink(Cell::new(value))
    }

    pub fn none() -> OptLink<T> {
        OptLink(Cell::new(None))
    }

    pub fn get(&self) -> Option<Rc<T>> {
        let value = self.0.take();
        let result = value.clone();
        self.0.set(value);
        result
    }

    pub fn require(&self, message: &str) -> Rc<T> {
        self.get().unwrap_or_else(|| panic!("{message}"))
    }

    pub fn set(&self, value: Option<Rc<T>>) {
        self.0.set(value);
    }

    pub fn take(&self) -> Option<Rc<T>> {
        self.0.take()
    }

    pub fn is_some(&self) -> bool {
        let value = self.0.take();
        let result = value.is_some();
        self.0.set(value);
        result
    }

    pub fn is_none(&self) -> bool {
        !self.is_some()
    }

    pub fn is(&self, other: &Rc<T>) -> bool {
        let value = self.0.take();
        let result = value.as_ref().is_some_and(|value| same(value, other));
        self.0.set(value);
        result
    }
}

impl<T: ?Sized> Default for OptLink<T> {
    fn default() -> OptLink<T> {
        OptLink::none()
    }
}

impl<T: ?Sized> fmt::Debug for OptLink<T> {
    fn fmt(&self, formatter: &mut fmt::Formatter<'_>) -> fmt::Result {
        formatter.write_str("OptLink")
    }
}

pub struct WeakLink<T: ?Sized>(Cell<Option<Weak<T>>>);

impl<T: ?Sized> WeakLink<T> {
    pub fn new(value: &Rc<T>) -> WeakLink<T> {
        WeakLink(Cell::new(Some(Rc::downgrade(value))))
    }

    pub fn from_weak(value: Weak<T>) -> WeakLink<T> {
        WeakLink(Cell::new(Some(value)))
    }

    pub fn empty() -> WeakLink<T> {
        WeakLink(Cell::new(None))
    }

    pub fn get(&self) -> Rc<T> {
        self.try_get()
            .expect("The referenced object no longer exists.")
    }

    pub fn try_get(&self) -> Option<Rc<T>> {
        let value = self.0.take();
        let result = value.as_ref().and_then(Weak::upgrade);
        self.0.set(value);
        result
    }

    pub fn set(&self, value: Rc<T>) {
        self.0.set(Some(Rc::downgrade(&value)));
    }

    pub fn is(&self, other: &Rc<T>) -> bool {
        let value = self.0.take();
        let result = value.as_ref().is_some_and(|value| {
            Weak::as_ptr(value) as *const () == Rc::as_ptr(other) as *const ()
        });
        self.0.set(value);
        result
    }

    pub fn clear(&self) {
        self.0.set(None);
    }
}

impl<T: ?Sized> Default for WeakLink<T> {
    fn default() -> WeakLink<T> {
        WeakLink::empty()
    }
}

impl<T: ?Sized> fmt::Debug for WeakLink<T> {
    fn fmt(&self, formatter: &mut fmt::Formatter<'_>) -> fmt::Result {
        formatter.write_str("WeakLink")
    }
}

pub struct OptWeakLink<T: ?Sized>(Cell<Option<Weak<T>>>);

impl<T: ?Sized> OptWeakLink<T> {
    pub fn new(value: Option<Rc<T>>) -> OptWeakLink<T> {
        OptWeakLink(Cell::new(value.as_ref().map(Rc::downgrade)))
    }

    pub fn none() -> OptWeakLink<T> {
        OptWeakLink(Cell::new(None))
    }

    pub fn get(&self) -> Option<Rc<T>> {
        let value = self.0.take();
        let result = value.as_ref().and_then(Weak::upgrade);
        self.0.set(value);
        result
    }

    pub fn require(&self, message: &str) -> Rc<T> {
        self.get().unwrap_or_else(|| panic!("{message}"))
    }

    pub fn set(&self, value: Option<Rc<T>>) {
        self.0.set(value.as_ref().map(Rc::downgrade));
    }

    pub fn is_some(&self) -> bool {
        self.get().is_some()
    }

    pub fn is_none(&self) -> bool {
        self.get().is_none()
    }

    pub fn is(&self, other: &Rc<T>) -> bool {
        self.get().is_some_and(|value| same(&value, other))
    }
}

impl<T: ?Sized> Default for OptWeakLink<T> {
    fn default() -> OptWeakLink<T> {
        OptWeakLink::none()
    }
}

impl<T: ?Sized> fmt::Debug for OptWeakLink<T> {
    fn fmt(&self, formatter: &mut fmt::Formatter<'_>) -> fmt::Result {
        formatter.write_str("OptWeakLink")
    }
}
