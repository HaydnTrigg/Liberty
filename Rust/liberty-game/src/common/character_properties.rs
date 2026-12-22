use crate::common::CharacterDescription;
use crate::common::ClientId;
use crate::common::Costume;
use crate::common::Occupancy;
use crate::common::Posture;
use crate::common::ReputationGroupId;
use crate::common::RoomId;
use crate::common::StringId;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct CharacterProperties {
    pub this: Weak<Self>,
    pub id: Cell<u32>,
    pub client: Cell<ClientId>,
    pub room: Cell<RoomId>,
    pub individual_name: Cell<StringId>,
    pub affiliation: Cell<ReputationGroupId>,
    pub name: RefCell<String>,
    pub placement: RefCell<String>,
    pub occupancy: Cell<Occupancy>,
    pub posture: Cell<Posture>,
    pub costume: RefCell<Costume>,
    pub script: RefCell<String>,
    pub behavior: Cell<i32>,
    pub voice: Cell<u32>,
}

impl CharacterProperties {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            id: Cell::new(0),
            client: Cell::new(ClientId::default()),
            room: Cell::new(RoomId::default()),
            individual_name: Cell::new(StringId::None),
            affiliation: Cell::new(ReputationGroupId::none()),
            name: RefCell::new(String::new()),
            placement: RefCell::new(String::new()),
            occupancy: Cell::new(Occupancy::Npc),
            posture: Cell::new(Posture::Stand),
            costume: RefCell::new(Costume::new()),
            script: RefCell::new(String::new()),
            behavior: Cell::new(-1),
            voice: Cell::new(0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_key(&self) -> u32 {
        self.id.get()
    }
    pub fn duplicate(&self) -> Rc<CharacterProperties> {
        let copy = CharacterProperties::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<CharacterProperties>) {
        self.id.set(other.id.get());
        self.client.set(other.client.get());
        self.room.set(other.room.get());
        self.individual_name.set(other.individual_name.get());
        self.affiliation.set(other.affiliation.get());
        let name = other.name.borrow().clone();
        *self.name.borrow_mut() = name;
        let placement = other.placement.borrow().clone();
        *self.placement.borrow_mut() = placement;
        self.occupancy.set(other.occupancy.get());
        self.posture.set(other.posture.get());
        let costume = other.costume.borrow().clone();
        *self.costume.borrow_mut() = costume;
        let script = other.script.borrow().clone();
        *self.script.borrow_mut() = script;
        self.behavior.set(other.behavior.get());
        self.voice.set(other.voice.get());
    }
    pub fn initialize(&self, description: &Rc<CharacterDescription>) {
        self.id.set(0);
        self.client.set(ClientId::none());
        self.room.set(description.location.get());
        self.individual_name.set(description.individual_name.get());
        self.affiliation.set(description.affiliation.get());
        *self.name.borrow_mut() = String::new();
        *self.placement.borrow_mut() = description
            .placement_name
            .borrow()
            .clone()
            .unwrap_or_default();
        self.occupancy.set(Occupancy::Npc);
        self.posture.set(Posture::Stand);
        *self.costume.borrow_mut() = description.costume.borrow().clone();
        *self.script.borrow_mut() = description.posture.borrow().clone().unwrap_or_default();
        self.behavior.set(description.behavior.get());
        self.voice.set(description.voice.get());
    }
}
