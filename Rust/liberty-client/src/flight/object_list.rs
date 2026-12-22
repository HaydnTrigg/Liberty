use crate::flight::ClientGameObject;
use crate::flight::ObjectDatabase;
use crate::flight::same_client_object;
use indexmap::IndexMap;
use liberty_game::common::ObjectId;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ObjectList {
    pub this: Weak<Self>,
    pub count: Cell<i32>,
    pub head: RefCell<Option<Rc<dyn ClientGameObject>>>,
    pub tail: RefCell<Option<Rc<dyn ClientGameObject>>>,
    by_id: RefCell<IndexMap<ObjectId, Rc<dyn ClientGameObject>>>,
}

impl ObjectList {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            count: Cell::new(Default::default()),
            head: RefCell::new(Default::default()),
            tail: RefCell::new(Default::default()),
            by_id: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn unlink(&self, object: Option<&Rc<dyn ClientGameObject>>) {
        let Some(object) = object else {
            return;
        };
        let base = object.client_game_object_base();
        let previous = base.previous.borrow().clone();
        let next = base.next.borrow().clone();
        match (&previous, &next) {
            (None, _) => {
                *self.head.borrow_mut() = next.clone();
                if let Some(head) = &next {
                    *head.client_game_object_base().previous.borrow_mut() = None;
                } else {
                    *self.tail.borrow_mut() = None;
                }
            }
            (Some(tail), None) => {
                *self.tail.borrow_mut() = previous.clone();
                *tail.client_game_object_base().next.borrow_mut() = None;
            }
            (Some(before), Some(after)) => {
                *before.client_game_object_base().next.borrow_mut() = next.clone();
                *after.client_game_object_base().previous.borrow_mut() = previous.clone();
            }
        }
        *base.previous.borrow_mut() = None;
        *base.next.borrow_mut() = None;
        *base.list.borrow_mut() = None;
        let listed =
            same_client_object(self.by_id.borrow().get(&base.listed_id.get()), Some(object));
        if listed {
            self.by_id.borrow_mut().shift_remove(&base.listed_id.get());
        }
        self.count.set(self.count.get() - 1);
    }
    pub fn next(
        &self,
        object: &mut Option<Rc<dyn ClientGameObject>>,
    ) -> Option<Rc<dyn ClientGameObject>> {
        let next = match object.as_ref() {
            None => self.head.borrow().clone(),
            Some(object) => object.client_game_object_base().next.borrow().clone(),
        };
        *object = next;
        object.clone()
    }
    pub fn add(&self, object: Option<Rc<dyn ClientGameObject>>) {
        let Some(object) = object else {
            return;
        };

        let base = object.client_game_object_base();
        let tail = self.tail.borrow().clone();
        *base.previous.borrow_mut() = tail.clone();
        if let Some(tail) = tail {
            *tail.client_game_object_base().next.borrow_mut() = Some(object.clone());
        } else {
            *self.head.borrow_mut() = Some(object.clone());
        }
        *self.tail.borrow_mut() = Some(object.clone());
        *base.next.borrow_mut() = None;
        *base.list.borrow_mut() = Some(self.rc());
        base.listed_id.set(object.get_id());
        if base.listed_id.get() != ObjectId::none() {
            self.by_id
                .borrow_mut()
                .entry(base.listed_id.get())
                .or_insert_with(|| object.clone());
        }
        self.count.set(self.count.get() + 1);
    }
    pub fn find(&self, id: ObjectId) -> Option<Rc<dyn ClientGameObject>> {
        self.by_id.borrow().get(&id).cloned()
    }
    pub fn remove(&self, object: Option<&Rc<dyn ClientGameObject>>) {
        self.unlink(object);
    }
    pub fn remove_all(&self, keep: Option<&[Rc<dyn ClientGameObject>]>, destroy: bool) {
        let mut object = self.head.borrow().clone();
        while let Some(current) = object {
            let following = current.client_game_object_base().next.borrow().clone();
            if !keep.is_some_and(|keep| {
                keep.iter()
                    .any(|kept| same_client_object(Some(kept), Some(&current)))
            }) {
                self.unlink(Some(&current));
                if destroy {
                    current.delete();
                }
            }
            object = following;
        }
    }
    pub fn update(&self, delta: f32) {
        let mut object = self.head.borrow().clone();
        while let Some(current) = object {
            current.update(delta);
            object = current.client_game_object_base().next.borrow().clone();
        }
    }
    pub fn remove_gone(&self) {
        let mut object = self.head.borrow().clone();
        while let Some(current) = object {
            let following = current.client_game_object_base().next.borrow().clone();
            if current.is_vanished() {
                ObjectDatabase::remove(&current);
                current.delete();
            }
            object = following;
        }
    }
}
