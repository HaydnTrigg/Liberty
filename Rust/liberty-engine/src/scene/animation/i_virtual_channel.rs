use super::{ChannelObjectRef, Target};

pub trait IVirtualChannel {
    fn update(
        &self,
        destination: &mut [f32],
        channel: &ChannelObjectRef,
        target: &Target,
        time: f32,
    ) -> i32;
}
