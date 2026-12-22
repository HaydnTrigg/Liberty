use crate::Arrays;
use crate::common::BehaviorOfferKind;
use crate::common::CharacterBehaviorDescription;
use crate::common::FormattedText;
use crate::common::OfferResponseType;
use crate::common::RoomId;
use crate::common::SequenceScriptType;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ScriptBehavior {
    pub this: Weak<Self>,
    pub id: Cell<u32>,
    pub room: Cell<RoomId>,
    pub place_entities: Cell<bool>,
    pub autoplay: Cell<bool>,
    pub skippable: Cell<bool>,
    pub relocate_location: Cell<RoomId>,
    pub start_room: Cell<RoomId>,
    pub bind_character: Cell<bool>,
    pub characters: RefCell<Vec<u32>>,
    pub fixtures: RefCell<Vec<String>>,
    pub character_count: Cell<i32>,
    pub script_lines: RefCell<Vec<String>>,
    pub script_line_types: RefCell<Vec<SequenceScriptType>>,
    pub script_line_count: Cell<i32>,
    pub offer_kind: Cell<BehaviorOfferKind>,
    pub user: Cell<u32>,
    pub response_type: Cell<OfferResponseType>,
    pub offer_text: Rc<FormattedText>,
    pub offer_information: Rc<FormattedText>,
    pub rtc: Cell<u32>,
}

impl ScriptBehavior {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            id: Cell::new(u32::MAX),
            room: Cell::new(RoomId::default()),
            place_entities: Cell::new(true),
            autoplay: Cell::new(false),
            skippable: Cell::new(true),
            relocate_location: Cell::new(RoomId::default()),
            start_room: Cell::new(RoomId::default()),
            bind_character: Cell::new(true),
            characters: RefCell::new(vec![
                0;
                CharacterBehaviorDescription::MAX_CHARACTERS as usize
            ]),
            fixtures: RefCell::new(Arrays::text(32)),
            character_count: Cell::new(0),
            script_lines: RefCell::new(Arrays::text(32)),
            script_line_types: RefCell::new(vec![
                SequenceScriptType::default();
                CharacterBehaviorDescription::MAX_STRINGS as usize
            ]),
            script_line_count: Cell::new(0),
            offer_kind: Cell::new(BehaviorOfferKind::Blowoff),
            user: Cell::new(0),
            response_type: Cell::new(OfferResponseType::None),
            offer_text: FormattedText::new(),
            offer_information: FormattedText::new(),
            rtc: Cell::new(0),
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
    pub fn destruct(&self) {
        self.offer_information.delete();
        self.offer_text.delete();
    }
    pub fn delete(&self) {
        self.destruct()
    }
    pub fn duplicate(&self) -> Rc<ScriptBehavior> {
        let copy = ScriptBehavior::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<ScriptBehavior>) {
        self.id.set(other.id.get());
        self.room.set(other.room.get());
        self.place_entities.set(other.place_entities.get());
        self.autoplay.set(other.autoplay.get());
        self.skippable.set(other.skippable.get());
        self.relocate_location.set(other.relocate_location.get());
        self.start_room.set(other.start_room.get());
        self.bind_character.set(other.bind_character.get());
        let characters = other.characters.borrow().clone();
        let length = self.characters.borrow().len();
        self.characters.borrow_mut()[..length].copy_from_slice(&characters[..length]);
        let fixtures = other.fixtures.borrow().clone();
        let length = self.fixtures.borrow().len();
        self.fixtures.borrow_mut()[..length].clone_from_slice(&fixtures[..length]);
        self.character_count.set(other.character_count.get());
        let script_lines = other.script_lines.borrow().clone();
        let length = self.script_lines.borrow().len();
        self.script_lines.borrow_mut()[..length].clone_from_slice(&script_lines[..length]);
        let script_line_types = other.script_line_types.borrow().clone();
        let length = self.script_line_types.borrow().len();
        self.script_line_types.borrow_mut()[..length].copy_from_slice(&script_line_types[..length]);
        self.script_line_count.set(other.script_line_count.get());
        self.offer_kind.set(other.offer_kind.get());
        self.user.set(other.user.get());
        self.response_type.set(other.response_type.get());
        self.offer_text.copy_from(&other.offer_text);
        self.offer_information.copy_from(&other.offer_information);
        self.rtc.set(other.rtc.get());
    }
    pub fn initialize(&self, description: &Rc<CharacterBehaviorDescription>) {
        self.id.set(u32::MAX);
        self.room.set(description.location.get());
        self.place_entities.set(description.place_entities.get());
        self.autoplay.set(description.autoplay.get());
        self.skippable.set(description.skippable.get());
        self.relocate_location
            .set(description.relocate_location.get());
        self.start_room.set(description.start_room.get());
        self.bind_character.set(description.bind_character.get());
        self.character_count
            .set(description.character_count.get().min(32));
        for character_index in 0..self.character_count.get() as usize {
            self.characters.borrow_mut()[character_index] =
                description.characters.borrow()[character_index];
            self.fixtures.borrow_mut()[character_index] = description.fixtures.borrow()
                [character_index]
                .clone()
                .unwrap_or_default();
        }
        self.script_line_count
            .set(description.string_count.get().min(32));
        for string_index in 0..self.script_line_count.get() as usize {
            self.script_lines.borrow_mut()[string_index] = description.strings.borrow()
                [string_index]
                .clone()
                .unwrap_or_default();
            self.script_line_types.borrow_mut()[string_index] =
                description.string_types.borrow()[string_index];
        }
        self.offer_kind.set(description.offer_kind.get());
        self.user.set(description.user.get());
        self.response_type.set(description.response_type.get());
        self.offer_text.copy_from(&description.offer_text);
        self.offer_information
            .copy_from(&description.offer_information);
        self.rtc.set(description.rtc.get());
    }
}
