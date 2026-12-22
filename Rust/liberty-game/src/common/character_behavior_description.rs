use crate::common::BehaviorOfferKind;
use crate::common::ClientId;
use crate::common::FormattedText;
use crate::common::OfferResponseType;
use crate::common::RoomId;
use crate::common::SequenceScriptType;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct CharacterBehaviorDescription {
    pub this: Weak<Self>,
    pub location: Cell<RoomId>,
    pub place_entities: Cell<bool>,
    pub autoplay: Cell<bool>,
    pub skippable: Cell<bool>,
    pub relocate_location: Cell<RoomId>,
    pub start_room: Cell<RoomId>,
    pub bind_character: Cell<bool>,
    pub characters: RefCell<Vec<u32>>,
    pub fixtures: RefCell<Vec<Option<String>>>,
    pub character_count: Cell<i32>,
    pub strings: RefCell<Vec<Option<String>>>,
    pub string_types: RefCell<Vec<SequenceScriptType>>,
    pub string_count: Cell<i32>,
    pub offer_kind: Cell<BehaviorOfferKind>,
    pub user: Cell<u32>,
    pub response_type: Cell<OfferResponseType>,
    pub offer_text: Rc<FormattedText>,
    pub offer_information: Rc<FormattedText>,
    pub rtc: Cell<u32>,
    pub client: Cell<ClientId>,
}

impl CharacterBehaviorDescription {
    pub const MAX_STRINGS: i32 = 32;
    pub const MAX_CHARACTERS: i32 = 32;
    pub fn new() -> Rc<Self> {
        let description = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            location: Cell::new(RoomId::default()),
            place_entities: Cell::new(false),
            autoplay: Cell::new(false),
            skippable: Cell::new(false),
            relocate_location: Cell::new(RoomId::default()),
            start_room: Cell::new(RoomId::default()),
            bind_character: Cell::new(false),
            characters: RefCell::new(vec![
                0;
                CharacterBehaviorDescription::MAX_CHARACTERS as usize
            ]),
            fixtures: RefCell::new(vec![
                None;
                CharacterBehaviorDescription::MAX_CHARACTERS as usize
            ]),
            character_count: Cell::new(0),
            strings: RefCell::new(vec![
                None;
                CharacterBehaviorDescription::MAX_STRINGS as usize
            ]),
            string_types: RefCell::new(vec![
                SequenceScriptType::default();
                CharacterBehaviorDescription::MAX_STRINGS as usize
            ]),
            string_count: Cell::new(0),
            offer_kind: Cell::new(BehaviorOfferKind::default()),
            user: Cell::new(0),
            response_type: Cell::new(OfferResponseType::default()),
            offer_text: FormattedText::new(),
            offer_information: FormattedText::new(),
            rtc: Cell::new(0),
            client: Cell::new(ClientId::default()),
        });
        description.clear();
        description
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn clear(&self) {
        self.location.set(RoomId::none());
        self.place_entities.set(true);
        self.autoplay.set(false);
        self.skippable.set(true);
        self.relocate_location.set(RoomId::none());
        self.start_room.set(RoomId::none());
        self.bind_character.set(true);
        self.character_count.set(0);
        for string_index in 0..CharacterBehaviorDescription::MAX_STRINGS as usize {
            self.strings.borrow_mut()[string_index] = None;
            self.string_types.borrow_mut()[string_index] = SequenceScriptType::Next;
        }
        self.string_count.set(0);
        self.offer_kind.set(BehaviorOfferKind::Blowoff);
        self.user.set(0);
        self.response_type.set(OfferResponseType::None);
        self.offer_text.clear();
        self.offer_information.clear();
        self.rtc.set(0);
        self.client.set(ClientId::all());
    }
    pub fn add_string(&self, text: Option<&str>, r#type: SequenceScriptType) {
        let count = self.string_count.get();
        self.strings.borrow_mut()[count as usize] = text.map(str::to_string);
        self.string_count.set(count + 1);
        self.string_types.borrow_mut()[count as usize] = r#type;
    }
}
