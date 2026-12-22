use std::cell::{Cell, RefCell};
use std::cmp::Ordering;
use std::rc::{Rc, Weak};

use super::{IAnimationEventHandler, TargetType};
use crate::scene::{EngineInstance, EngineInstanceRef};

#[derive(Clone, Default)]
pub struct Target {
    pub r#type: TargetType,

    pub event_handler: Option<Rc<dyn IAnimationEventHandler>>,

    pub instance: Option<EngineInstanceRef>,
}

impl Target {
    pub fn new() -> Target {
        Target {
            r#type: TargetType::Event,
            event_handler: None,
            instance: None,
        }
    }

    pub(crate) fn live_instance(&self) -> Option<EngineInstanceRef> {
        EngineInstance::live(self.instance.as_ref())
    }

    pub fn equals(&self, other: &Target) -> bool {
        self.r#type == other.r#type
            && match self.r#type {
                TargetType::Joint | TargetType::Object => {
                    same_instance(self.instance.as_ref(), other.instance.as_ref())
                }
                TargetType::Event => {
                    same_handler(self.event_handler.as_ref(), other.event_handler.as_ref())
                }
            }
    }

    pub fn compare_to(&self, other: &Target) -> Ordering {
        if self.r#type != other.r#type {
            return (self.r#type as i32).cmp(&(other.r#type as i32));
        }
        match self.r#type {
            TargetType::Joint | TargetType::Object => {
                id_of(self.instance.as_ref()).cmp(&id_of(other.instance.as_ref()))
            }
            TargetType::Event => HandlerOrder::number_of(self.event_handler.as_ref())
                .cmp(&HandlerOrder::number_of(other.event_handler.as_ref())),
        }
    }
}

impl PartialEq for Target {
    fn eq(&self, other: &Self) -> bool {
        self.equals(other)
    }
}

fn same_instance(left: Option<&EngineInstanceRef>, right: Option<&EngineInstanceRef>) -> bool {
    match (left, right) {
        (Some(left), Some(right)) => Rc::ptr_eq(left, right),
        (None, None) => true,
        _ => false,
    }
}

fn same_handler(
    left: Option<&Rc<dyn IAnimationEventHandler>>,
    right: Option<&Rc<dyn IAnimationEventHandler>>,
) -> bool {
    match (left, right) {
        (Some(left), Some(right)) => std::ptr::addr_eq(Rc::as_ptr(left), Rc::as_ptr(right)),
        (None, None) => true,
        _ => false,
    }
}

fn id_of(instance: Option<&EngineInstanceRef>) -> i32 {
    instance.map_or(-1, |instance| instance.id())
}

struct HandlerOrder;

thread_local! {
    static NUMBERS: RefCell<Vec<(Weak<dyn IAnimationEventHandler>, i64)>> = const { RefCell::new(Vec::new()) };
    static NEXT: Cell<i64> = const { Cell::new(0) };
}

impl HandlerOrder {
    fn number_of(handler: Option<&Rc<dyn IAnimationEventHandler>>) -> i64 {
        let Some(handler) = handler else {
            return 0;
        };
        NUMBERS.with_borrow_mut(|numbers| {
            numbers.retain(|(entry, _)| entry.strong_count() > 0);
            if let Some((_, number)) = numbers
                .iter()
                .find(|(entry, _)| std::ptr::addr_eq(entry.as_ptr(), Rc::as_ptr(handler)))
            {
                return *number;
            }
            let number = NEXT.get() + 1;
            NEXT.set(number);
            numbers.push((Rc::downgrade(handler), number));
            number
        })
    }
}
