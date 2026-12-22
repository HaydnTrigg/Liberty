use crate::flight::GameLight;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GameLightList {
    pub this: Weak<Self>,
    pub head: RefCell<Option<Rc<dyn GameLight>>>,
    pub tail: RefCell<Option<Rc<dyn GameLight>>>,
}

impl GameLightList {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            head: RefCell::new(Default::default()),
            tail: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn add(&self, light: Rc<dyn GameLight>) {
        let base = light.game_light_base();
        let tail = self.tail.borrow().clone();
        match &tail {
            Some(tail) => *tail.game_light_base().next.borrow_mut() = Some(light.clone()),
            None => *self.head.borrow_mut() = Some(light.clone()),
        }
        *base.previous.borrow_mut() = tail;
        *base.next.borrow_mut() = None;
        *self.tail.borrow_mut() = Some(light);
    }
    pub fn remove(&self, light: &Rc<dyn GameLight>) {
        let base = light.game_light_base();
        let next = base.next.borrow_mut().take();
        let previous = base.previous.borrow_mut().take();
        match (previous, next) {
            (None, next) => {
                match &next {
                    Some(head) => *head.game_light_base().previous.borrow_mut() = None,
                    None => *self.tail.borrow_mut() = None,
                }
                *self.head.borrow_mut() = next;
            }
            (Some(previous), None) => {
                *previous.game_light_base().next.borrow_mut() = None;
                *self.tail.borrow_mut() = Some(previous);
            }
            (Some(previous), Some(next)) => {
                *next.game_light_base().previous.borrow_mut() = Some(previous.clone());
                *previous.game_light_base().next.borrow_mut() = Some(next);
            }
        }
    }
    pub fn traverse(&self, light: &mut Option<Rc<dyn GameLight>>) -> bool {
        let next = match light.as_ref() {
            Some(light) => light.game_light_base().next.borrow().clone(),
            None => self.head.borrow().clone(),
        };
        *light = next;
        light.is_some()
    }
}
