use crate::server::ObjectiveKind;

#[derive(Clone, Copy, Default, PartialEq, Eq, Hash)]
pub struct ObjectiveState {
    pub kind: ObjectiveKind,
    pub queued: bool,
    pub logged: bool,
    pub queue_again: bool,
    pub queue_reset: bool,
    pub repeat_changes: bool,
}

impl ObjectiveState {
    const KIND_BITS: u32 = 15;
    const QUEUED_BIT: u32 = 16;
    const LOGGED_BIT: u32 = 32;
    const QUEUE_AGAIN_BIT: u32 = 64;
    const QUEUE_RESET_BIT: u32 = 128;
    const REPEAT_CHANGES_BIT: u32 = 256;
    pub fn kind(&self) -> ObjectiveKind {
        self.kind
    }
    pub fn queued(&self) -> bool {
        self.queued
    }
    pub fn logged(&self) -> bool {
        self.logged
    }
    pub fn queue_again(&self) -> bool {
        self.queue_again
    }
    pub fn queue_reset(&self) -> bool {
        self.queue_reset
    }
    pub fn repeat_changes(&self) -> bool {
        self.repeat_changes
    }
    pub fn from_number(number: u32) -> ObjectiveState {
        ObjectiveState {
            kind: ObjectiveKind(number & Self::KIND_BITS),
            queued: (number & Self::QUEUED_BIT) != 0,
            logged: (number & Self::LOGGED_BIT) != 0,
            queue_again: (number & Self::QUEUE_AGAIN_BIT) != 0,
            queue_reset: (number & Self::QUEUE_RESET_BIT) != 0,
            repeat_changes: (number & Self::REPEAT_CHANGES_BIT) != 0,
        }
    }
    pub fn to_number(&self) -> u32 {
        self.kind.0
            | (if self.queued { Self::QUEUED_BIT } else { 0 })
            | (if self.logged { Self::LOGGED_BIT } else { 0 })
            | (if self.queue_again {
                Self::QUEUE_AGAIN_BIT
            } else {
                0
            })
            | (if self.queue_reset {
                Self::QUEUE_RESET_BIT
            } else {
                0
            })
            | (if self.repeat_changes {
                Self::REPEAT_CHANGES_BIT
            } else {
                0
            })
    }
}
