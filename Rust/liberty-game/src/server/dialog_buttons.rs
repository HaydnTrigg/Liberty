#[derive(Clone, Copy, Default, PartialEq, Eq, Hash)]
pub struct DialogButtons {
    pub yes: bool,
    pub no: bool,
    pub later: bool,
    pub close: bool,
}

impl DialogButtons {
    pub fn yes(&self) -> bool {
        self.yes
    }
    pub fn no(&self) -> bool {
        self.no
    }
    pub fn later(&self) -> bool {
        self.later
    }
    pub fn close(&self) -> bool {
        self.close
    }
}
