use crate::common::CharacterDescription;
use crate::common::ClientId;
use crate::common::Gender;
use crate::common::IdString;
use crate::common::Posture;
use crate::common::ReputationGroupId;
use crate::common::RoomId;
use crate::content::CharacterInfo;
use crate::content::NameLimits;
use crate::content::bases::GenericScripts;
use crate::content::bases::Offer;
use crate::server::bases::Gameflow;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct Character {
    pub this: Weak<Self>,
    pub references: Cell<i32>,
    pub behavior: Cell<u32>,
    pub handle: Cell<u32>,
    pub location: Cell<RoomId>,
    pub affiliation: Cell<ReputationGroupId>,
    pub placement: Cell<i32>,
    pub fixture: RefCell<String>,
    pub client: Cell<ClientId>,
    pub gender: Cell<Gender>,
    pub voice: Cell<u32>,
    pub nickname: Cell<IdString>,
    pub talk_count: Cell<i32>,
    pub offer: Rc<Offer>,
}

impl Character {
    pub const NO_BEHAVIOR: u32 = 4294967295;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            references: Cell::new(1),
            behavior: Cell::new(Character::NO_BEHAVIOR),
            handle: Cell::new(0),
            location: Cell::new(RoomId::default()),
            affiliation: Cell::new(ReputationGroupId::none()),
            placement: Cell::new(-1),
            fixture: RefCell::new(String::new()),
            client: Cell::new(ClientId::default()),
            gender: Cell::new(Gender::default()),
            voice: Cell::new(0),
            nickname: Cell::new(IdString::new()),
            talk_count: Cell::new(0),
            offer: Offer::new(),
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
    pub fn duplicate(&self) -> Rc<Character> {
        let copy = Character::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<Character>) {
        self.references.set(other.references.get());
        self.behavior.set(other.behavior.get());
        self.handle.set(other.handle.get());
        self.location.set(other.location.get());
        self.affiliation.set(other.affiliation.get());
        self.placement.set(other.placement.get());
        self.set_fixture(other.fixture());
        self.client.set(other.client.get());
        self.gender.set(other.gender.get());
        self.voice.set(other.voice.get());
        self.nickname.set(other.nickname.get());
        self.talk_count.set(other.talk_count.get());
        self.offer.copy_from(&other.offer);
    }
    pub fn destruct(&self) {
        self.offer.delete();
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn set_behavior(&self, new_behavior: u32) {
        if self.behavior.get() != Character::NO_BEHAVIOR {
            let mut behavior = self.behavior.get();
            Gameflow::character_behavior_destroy(&mut behavior);
            self.behavior.set(behavior);
        }
        Gameflow::character_set_behavior(self.handle.get(), new_behavior);
        self.behavior.set(new_behavior);
    }
    pub fn create(&self, info: &Rc<CharacterInfo>) {
        let description = CharacterDescription::new();
        description.location.set(info.location.get());
        *description.costume.borrow_mut() = info.costume.borrow().clone();
        let mut gender = self.gender.get();
        Gameflow::get_costume_skeleton_gender(&info.costume.borrow(), &mut gender);
        self.gender.set(gender);
        description.individual_name.set(info.individual_name.get());
        description.affiliation.set(info.affiliation.get());
        if info.posture.borrow().is_empty() {
            let mut posture = Posture::Stand;
            Gameflow::get_character_placement_posture(
                info.location.get(),
                info.placement.get(),
                &mut posture,
            );
            *description.posture.borrow_mut() =
                GenericScripts::get_posture(self.gender.get(), posture);
        } else {
            *description.posture.borrow_mut() = Some(info.posture());
        }
        description.behavior.set(-1);
        *description.placement_name.borrow_mut() = if info.placement.get() != -1 {
            Gameflow::get_character_placement_name(info.location.get(), info.placement.get())
        } else {
            None
        };
        description.voice.set(info.voice.get());
        description.client.set(info.client.get());

        self.handle.set(Gameflow::character_create(&description));
        self.client.set(info.client.get());
        self.affiliation.set(info.affiliation.get());
        self.location.set(info.location.get());
        self.placement.set(info.placement.get());
        self.set_fixture(info.fixture());
        self.nickname.set(info.nickname.get());
        self.voice.set(info.voice.get());
    }
    pub fn add_talk(&self) {
        self.talk_count.set(self.talk_count.get().wrapping_add(1));
    }
    pub fn set_offer(&self, new_offer: &Rc<Offer>) {
        self.offer.copy_from(new_offer);
    }
}
