use super::ChannelObjectRef;
use glam::Affine3;

pub trait IAnimationEventHandler {
    fn on_loop(&self, channel: &ChannelObjectRef, transform: &mut Affine3);
}
