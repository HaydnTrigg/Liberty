use std::cell::{Cell, RefCell};

use super::{MotionNodeRef, MotionNodeType};

pub(crate) struct MotionList {
    first: RefCell<Option<MotionNodeRef>>,
    last: RefCell<Option<MotionNodeRef>>,
    count: Cell<i32>,
}

impl MotionList {
    pub(crate) fn new() -> MotionList {
        MotionList {
            first: RefCell::new(None),
            last: RefCell::new(None),
            count: Cell::new(0),
        }
    }

    pub(crate) fn first(&self) -> Option<MotionNodeRef> {
        self.first.borrow().clone()
    }

    pub(crate) fn last(&self) -> Option<MotionNodeRef> {
        self.last.borrow().clone()
    }

    pub(crate) fn count(&self) -> i32 {
        self.count.get()
    }

    pub(crate) fn next_of(&self, node: Option<&MotionNodeRef>) -> Option<MotionNodeRef> {
        match node {
            None => self.first(),
            Some(node) => node.next(),
        }
    }

    pub(crate) fn link(&self, node: &MotionNodeRef, next: Option<&MotionNodeRef>) {
        let previous;
        match next {
            None => {
                previous = self.last();
                *self.last.borrow_mut() = Some(node.clone());
            }
            Some(next) => {
                previous = next.previous();
                next.set_previous(Some(node));
            }
        }

        match &previous {
            None => *self.first.borrow_mut() = Some(node.clone()),
            Some(previous) => previous.set_next(Some(node)),
        }

        node.set_next(next);
        node.set_previous(previous.as_ref());
        self.count.set(self.count.get().wrapping_add(1));
    }

    pub(crate) fn unlink(&self, node: &MotionNodeRef) {
        let node_previous = node.previous();
        let node_next = node.next();
        match &node_previous {
            None => *self.first.borrow_mut() = node_next.clone(),
            Some(previous) => previous.set_next(node_next.as_ref()),
        }

        match &node_next {
            None => *self.last.borrow_mut() = node_previous.clone(),
            Some(next) => next.set_previous(node_previous.as_ref()),
        }
        self.count.set(self.count.get().wrapping_sub(1));
    }

    pub(crate) fn free(&self, node: &MotionNodeRef) {
        self.unlink(node);
    }

    pub(crate) fn free_all(&self) {
        while let Some(first) = self.first() {
            self.free(&first);
        }
    }

    pub(crate) fn remove_transition(&self, node: &MotionNodeRef, remove_destination: bool) {
        let destination = node.previous();
        let source = destination
            .as_ref()
            .and_then(|destination| destination.previous());

        if let Some(source) = &source {
            if source.r#type() == MotionNodeType::Transition {
                self.remove_transition(source, true);
            } else {
                if let Some(channel) = source.as_channel() {
                    channel.channel().finish();
                }
                self.free(source);
            }
        }

        if let Some(destination) = destination.filter(|_| remove_destination) {
            if let Some(channel) = destination.as_channel() {
                channel.channel().finish();
            }
            self.free(&destination);
        }

        self.free(node);
    }
}
