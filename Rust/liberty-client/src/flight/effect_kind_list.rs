use crate::flight::EffectLink;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct EffectKindList {
    pub this: Weak<Self>,
    pub tail: RefCell<Option<Rc<EffectLink>>>,
    pub head: RefCell<Option<Rc<EffectLink>>>,
}

impl EffectKindList {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            tail: RefCell::new(Default::default()),
            head: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn append(&self, link: Option<Rc<EffectLink>>) {
        if let Some(link) = link {
            let tail = self.tail.borrow().clone();
            *link.next.borrow_mut() = None;
            match &tail {
                Some(tail) => *tail.next.borrow_mut() = Some(link.clone()),
                None => *self.head.borrow_mut() = Some(link.clone()),
            }
            *link.previous.borrow_mut() = tail;
            *self.tail.borrow_mut() = Some(link);
        }
    }
    pub fn remove(&self, link: Option<&Rc<EffectLink>>) {
        if let Some(link) = link {
            let next = link.next.borrow_mut().take();
            let previous = link.previous.borrow_mut().take();
            match (next, previous) {
                (None, previous) => {
                    match &previous {
                        Some(tail) => *tail.next.borrow_mut() = None,
                        None => *self.head.borrow_mut() = None,
                    }
                    *self.tail.borrow_mut() = previous;
                }
                (Some(next), None) => {
                    *next.previous.borrow_mut() = None;
                    *self.head.borrow_mut() = Some(next);
                }
                (Some(next), Some(previous)) => {
                    *next.previous.borrow_mut() = Some(previous.clone());
                    *previous.next.borrow_mut() = Some(next);
                }
            }
        }
    }
}
