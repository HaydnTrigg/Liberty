#[derive(Clone, Copy, Default, PartialEq, Eq, Hash)]
pub struct AttackWeapons {
    pub guns: bool,
    pub guided: bool,
    pub unguided: bool,
    pub torpedo: bool,
}

impl AttackWeapons {
    pub fn new(guns: bool, guided: bool, unguided: bool, torpedo: bool) -> Self {
        Self {
            guns,
            guided,
            unguided,
            torpedo,
        }
    }
    pub fn guns(&self) -> bool {
        self.guns
    }
    pub fn guided(&self) -> bool {
        self.guided
    }
    pub fn unguided(&self) -> bool {
        self.unguided
    }
    pub fn torpedo(&self) -> bool {
        self.torpedo
    }
    pub fn all() -> AttackWeapons {
        AttackWeapons::new(true, true, true, true)
    }
}
