use std::ops::{BitAnd, BitOr, BitOrAssign};

#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub struct ClipFlags(pub i32);

impl ClipFlags {
    pub const NONE: ClipFlags = ClipFlags(0);
    pub const LEFT: ClipFlags = ClipFlags(1);
    pub const RIGHT: ClipFlags = ClipFlags(2);
    pub const ABOVE: ClipFlags = ClipFlags(4);
    pub const BELOW: ClipFlags = ClipFlags(8);
    pub const FRONT: ClipFlags = ClipFlags(16);
    pub const BEHIND: ClipFlags = ClipFlags(32);

    pub fn is_empty(self) -> bool {
        self.0 == 0
    }
}

impl BitOr for ClipFlags {
    type Output = ClipFlags;

    fn bitor(self, other: ClipFlags) -> ClipFlags {
        ClipFlags(self.0 | other.0)
    }
}

impl BitOrAssign for ClipFlags {
    fn bitor_assign(&mut self, other: ClipFlags) {
        self.0 |= other.0;
    }
}

impl BitAnd for ClipFlags {
    type Output = ClipFlags;

    fn bitand(self, other: ClipFlags) -> ClipFlags {
        ClipFlags(self.0 & other.0)
    }
}
