use crate::common::Costume;
use crate::common::CostumePart;
use crate::common::IdString;
use crate::common::ReputationGroupId;
use crate::common::StringId;
use crate::server::GameApi;
use crate::server::Reputations;
use crate::server::bases::Gameflow;
use liberty_files::ini::IniReader;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct NpcCharacterBase {
    pub this: Weak<Self>,
    pub costume: RefCell<Costume>,
    pub voice: Cell<u32>,
    pub individual_name: Cell<StringId>,
    pub affiliation: Cell<ReputationGroupId>,
    pub nickname: Cell<IdString>,
}

impl NpcCharacterBase {
    pub fn new() -> Self {
        Self {
            this: Weak::new(),
            costume: RefCell::new(Costume::new()),
            voice: Cell::new(0),
            individual_name: Cell::new(StringId::default()),
            affiliation: Cell::new(ReputationGroupId::none()),
            nickname: Cell::new(IdString::new()),
        }
    }
    pub fn new_rc() -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new();
            value.this = this.clone();
            value
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn read(nickname: &mut IdString, npc: &Rc<dyn NpcCharacter>, ini: &mut IniReader) {
        while ini.read_value() {
            npc.read_value(ini, nickname);
        }
    }
}

pub trait NpcCharacter: Any {
    fn npc_character_base(&self) -> &NpcCharacterBase;
    fn npc_character_rc(&self) -> Rc<dyn NpcCharacter>;
    fn read_value(&self, ini: &mut IniReader, nickname: &mut IdString) -> bool {
        let base = self.npc_character_base();
        if ini.is_value("base_appr") {
            let mut id = 0;
            if GameApi::get_costume_id(&mut id, Some(&ini.value())) {
                Gameflow::get_costume_by_id(id, &mut base.costume.borrow_mut());
            }
        } else if ini.is_value("head") {
            base.costume.borrow_mut().head =
                Gameflow::get_body_part(Some(&ini.value()), CostumePart::Head) as u32;
        } else if ini.is_value("body") {
            base.costume.borrow_mut().body =
                Gameflow::get_body_part(Some(&ini.value()), CostumePart::Body) as u32;
        } else if ini.is_value("lefthand") {
            base.costume.borrow_mut().left_hand =
                Gameflow::get_body_part(Some(&ini.value()), CostumePart::LeftHand) as u32;
        } else if ini.is_value("righthand") {
            base.costume.borrow_mut().right_hand =
                Gameflow::get_body_part(Some(&ini.value()), CostumePart::RightHand) as u32;
        } else if ini.is_value("accessory") {
            if base.costume.borrow().accessory_count() < Costume::MAX_ACCESSORIES {
                let accessory = Gameflow::get_accessory(Some(&ini.value())) as u32;
                base.costume.borrow_mut().add_accessory(accessory);
            }
        } else if ini.is_value("nickname") {
            *nickname = IdString::from(ini.value().as_str());
            base.nickname.set(*nickname);
        } else if ini.is_value("voice") {
            let mut voice = base.voice.get();
            GameApi::get_voice_id(&mut voice, Some(&ini.value()));
            base.voice.set(voice);
        } else if ini.is_value("individual_name") {
            base.individual_name.set(StringId(ini.get_int(0) as u32));
        } else if ini.is_value("affiliation") {
            let mut affiliation = base.affiliation.get();
            Reputations::get_reputation_group(&mut affiliation, Some(&ini.value()));
            base.affiliation.set(affiliation);
        } else {
            return false;
        }
        true
    }
}

impl NpcCharacter for NpcCharacterBase {
    fn npc_character_base(&self) -> &NpcCharacterBase {
        self
    }
    fn npc_character_rc(&self) -> Rc<dyn NpcCharacter> {
        self.rc()
    }
}
