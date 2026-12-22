use crate::common::ClientId;
use crate::common::Costume;
use crate::common::IdString;
use crate::common::ReputationGroupId;
use crate::common::RoomId;
use crate::common::StringId;
use crate::content::NameLimits;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct CharacterInfo {
    pub this: Weak<Self>,
    pub client: Cell<ClientId>,
    pub affiliation: Cell<ReputationGroupId>,
    pub individual_name: Cell<StringId>,
    pub costume: RefCell<Costume>,
    pub voice: Cell<u32>,
    pub location: Cell<RoomId>,
    pub placement: Cell<i32>,
    pub fixture: RefCell<String>,
    pub posture: RefCell<String>,
    pub nickname: Cell<IdString>,
}

impl CharacterInfo {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            client: Cell::new(ClientId::default()),
            affiliation: Cell::new(ReputationGroupId::default()),
            individual_name: Cell::new(StringId::default()),
            costume: RefCell::new(Costume::new()),
            voice: Cell::new(0),
            location: Cell::new(RoomId::default()),
            placement: Cell::new(-1),
            fixture: RefCell::new(String::new()),
            posture: RefCell::new(String::new()),
            nickname: Cell::new(IdString::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn fixture(&self) -> String {
        self.fixture.borrow().clone()
    }
    pub fn set_fixture(&self, value: String) {
        *self.fixture.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::SHORT_NAME).unwrap_or_default();
    }
    pub fn posture(&self) -> String {
        self.posture.borrow().clone()
    }
    pub fn set_posture(&self, value: String) {
        *self.posture.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::LONG_NAME).unwrap_or_default();
    }
}
