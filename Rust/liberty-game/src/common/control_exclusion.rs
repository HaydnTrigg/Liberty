#[derive(Clone, Copy, Default, PartialEq, Eq, Hash)]
pub struct ControlExclusion {
    pub behavior: bool,
    pub scripted: bool,
    pub player: bool,
}

impl ControlExclusion {
    pub fn new(behavior: bool, scripted: bool, player: bool) -> Self {
        Self {
            behavior,
            scripted,
            player,
        }
    }
    pub fn behavior(&self) -> bool {
        self.behavior
    }
    pub fn scripted(&self) -> bool {
        self.scripted
    }
    pub fn player(&self) -> bool {
        self.player
    }
    pub fn all() -> ControlExclusion {
        ControlExclusion::new(true, true, true)
    }
    pub fn none() -> ControlExclusion {
        ControlExclusion::default()
    }
    pub fn any(&self) -> bool {
        self.behavior || self.scripted || self.player
    }
}
