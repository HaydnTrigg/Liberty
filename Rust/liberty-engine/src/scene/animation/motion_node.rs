use std::cell::{Cell, RefCell};
use std::rc::{Rc, Weak};

use super::{ChannelNode, MotionNodeType, MotionStack, PoseNode, TransitionNode};
use crate::mathematics::Vector;

pub(crate) type MotionNodeRef = Rc<MotionNode>;

pub(crate) enum MotionKind {
    Channel(ChannelNode),
    Transition(TransitionNode),
    Pose(PoseNode),
}

pub(crate) struct MotionNode {
    previous: RefCell<Weak<MotionNode>>,
    next: RefCell<Option<MotionNodeRef>>,
    delete_me: Cell<bool>,
    kind: MotionKind,
}

impl MotionNode {
    pub(crate) fn new(kind: MotionKind) -> MotionNodeRef {
        Rc::new(MotionNode {
            previous: RefCell::new(Weak::new()),
            next: RefCell::new(None),
            delete_me: Cell::new(false),
            kind,
        })
    }

    pub(crate) fn r#type(&self) -> MotionNodeType {
        match self.kind {
            MotionKind::Channel(_) => MotionNodeType::Channel,
            MotionKind::Transition(_) => MotionNodeType::Transition,
            MotionKind::Pose(_) => MotionNodeType::Pose,
        }
    }

    pub(crate) fn as_channel(&self) -> Option<&ChannelNode> {
        if let MotionKind::Channel(node) = &self.kind {
            Some(node)
        } else {
            None
        }
    }

    pub(crate) fn as_transition(&self) -> Option<&TransitionNode> {
        if let MotionKind::Transition(node) = &self.kind {
            Some(node)
        } else {
            None
        }
    }

    pub(crate) fn as_pose(&self) -> Option<&PoseNode> {
        if let MotionKind::Pose(node) = &self.kind {
            Some(node)
        } else {
            None
        }
    }

    pub(crate) fn previous(&self) -> Option<MotionNodeRef> {
        self.previous.borrow().upgrade()
    }

    pub(crate) fn set_previous(&self, value: Option<&MotionNodeRef>) {
        *self.previous.borrow_mut() = value.map(Rc::downgrade).unwrap_or_default();
    }

    pub(crate) fn next(&self) -> Option<MotionNodeRef> {
        self.next.borrow().clone()
    }

    pub(crate) fn set_next(&self, value: Option<&MotionNodeRef>) {
        *self.next.borrow_mut() = value.cloned();
    }

    pub(crate) fn required_previous(&self) -> MotionNodeRef {
        self.previous()
            .unwrap_or_else(|| panic!("No motion is in front of the node."))
    }

    pub(crate) fn required_next(&self) -> MotionNodeRef {
        self.next()
            .unwrap_or_else(|| panic!("No motion is after the node."))
    }

    pub(crate) fn delete_me(&self) -> bool {
        self.delete_me.get()
    }

    pub(crate) fn set_delete_me(&self, value: bool) {
        self.delete_me.set(value);
    }

    pub(crate) fn update(&self, seconds: f32) -> i32 {
        match &self.kind {
            MotionKind::Channel(node) => node.update(seconds),
            MotionKind::Transition(node) => node.update(seconds),
            MotionKind::Pose(node) => node.update(seconds),
        }
    }

    pub(crate) fn evaluate(&self, destination: &mut [f32], stack: &mut MotionStack) {
        match &self.kind {
            MotionKind::Channel(node) => node.evaluate(destination, stack),
            MotionKind::Transition(node) => node.evaluate(destination, stack),
            MotionKind::Pose(node) => node.evaluate(destination, stack),
        }
    }

    pub(crate) fn is_transition_source(&self) -> bool {
        self.next()
            .and_then(|next| next.next())
            .is_some_and(|node| node.r#type() == MotionNodeType::Transition)
    }

    pub(crate) fn is_transition_destination(&self) -> bool {
        self.next()
            .is_some_and(|node| node.r#type() == MotionNodeType::Transition)
    }

    pub(crate) fn get_translation(&self, interval: f32) -> Vector {
        match &self.kind {
            MotionKind::Channel(node) => node.get_translation(interval),
            MotionKind::Transition(_) => self.required_previous().get_translation(interval),
            MotionKind::Pose(node) => node.get_translation(interval),
        }
    }
}
