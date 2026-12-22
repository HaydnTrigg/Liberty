use super::{ChannelObject, ChannelObjectRef, MotionStack};
use crate::mathematics::Vector;

pub(crate) struct ChannelNode {
    channel: ChannelObjectRef,
}

impl ChannelNode {
    pub(crate) fn new(channel: ChannelObjectRef) -> ChannelNode {
        ChannelNode { channel }
    }

    pub(crate) fn channel(&self) -> &ChannelObjectRef {
        &self.channel
    }

    pub(crate) fn update(&self, seconds: f32) -> i32 {
        ChannelObject::update(&self.channel, seconds)
    }

    pub(crate) fn evaluate(&self, destination: &mut [f32], _stack: &mut MotionStack) {
        self.channel.get_last_result(destination);
    }

    pub(crate) fn get_translation(&self, interval: f32) -> Vector {
        self.channel.get_translation(interval)
    }
}
