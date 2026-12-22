use crate::common::ClientId;
use crate::common::Costume;
use crate::common::ReputationGroupId;
use crate::common::RoomId;
use crate::common::StringId;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct CharacterDescription {
    pub this: Weak<Self>,
    pub location: Cell<RoomId>,
    pub costume: RefCell<Costume>,
    pub individual_name: Cell<StringId>,
    pub affiliation: Cell<ReputationGroupId>,
    pub posture: RefCell<Option<String>>,
    pub behavior: Cell<i32>,
    pub placement_name: RefCell<Option<String>>,
    pub voice: Cell<u32>,
    pub client: Cell<ClientId>,
}

impl CharacterDescription {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            location: Cell::new(RoomId::default()),
            costume: RefCell::new(Costume::new()),
            individual_name: Cell::new(StringId::default()),
            affiliation: Cell::new(ReputationGroupId::none()),
            posture: RefCell::new(None),
            behavior: Cell::new(-1),
            placement_name: RefCell::new(None),
            voice: Cell::new(0),
            client: Cell::new(ClientId::all()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
