use crate::content::MissionOwnerEvent;
use crate::content::StoryState;
use std::any::Any;

pub trait IMissionOwner: Any {
    fn mission_event(&self, event: MissionOwnerEvent, state: StoryState, mission: u32);
}
