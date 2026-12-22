use super::ChannelObjectRef;
use crate::mathematics::Transform;

pub trait IAnimationEventHandler {
    fn on_loop(&self, channel: &ChannelObjectRef, transform: &mut Transform);
}
