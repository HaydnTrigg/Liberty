use crate::common::Costume;
use crate::common::CostumePart;
use crate::common::IdString;
use crate::common::IniFields;
use crate::common::NicknameId;
use crate::common::ReputationGroupId;
use crate::common::StringId;
use crate::server::GameApi;
use crate::server::Reputations;
use crate::server::bases::Gameflow;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static SPACE_NPC_NPC_FIELDS: Rc<IniFields<Rc<SpaceNpc>>> = SpaceNpc::initial_npc_fields();
}

#[derive(Default)]
pub struct SpaceNpc {
    pub this: Weak<Self>,
    pub affiliation: Cell<ReputationGroupId>,
    pub individual_name: Cell<StringId>,
    pub npc_ship_archetype: Cell<IdString>,
    pub costume: RefCell<Costume>,
    pub voice: Cell<u32>,
}

impl SpaceNpc {
    fn initial_npc_fields() -> Rc<IniFields<Rc<SpaceNpc>>> {
        IniFields::new()
            .with(
                "space_costume",
                |npc: &Rc<SpaceNpc>, ini: &mut IniReader| {
                    Self::read_costume(&mut npc.costume.borrow_mut(), ini)
                },
            )
            .with("voice", |npc: &Rc<SpaceNpc>, ini: &mut IniReader| {
                let mut voice = npc.voice.get();
                GameApi::get_voice_id(&mut voice, Some(&ini.value()));
                npc.voice.set(voice);
            })
            .with(
                "npc_ship_arch",
                |npc: &Rc<SpaceNpc>, ini: &mut IniReader| {
                    npc.npc_ship_archetype.set(IdString {
                        id: NicknameId::create(Some(&ini.value())),
                    })
                },
            )
            .with("affiliation", |npc: &Rc<SpaceNpc>, ini: &mut IniReader| {
                let mut affiliation = npc.affiliation.get();
                Reputations::get_reputation_group(&mut affiliation, Some(&ini.value()));
                npc.affiliation.set(affiliation);
            })
            .with(
                "individual_name",
                |npc: &Rc<SpaceNpc>, ini: &mut IniReader| {
                    npc.individual_name
                        .set(StringId::from(ini.get_int(0) as u32))
                },
            )
    }
    fn npc_fields() -> Rc<IniFields<Rc<SpaceNpc>>> {
        SPACE_NPC_NPC_FIELDS.with(Clone::clone)
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            affiliation: Cell::new(ReputationGroupId::none()),
            individual_name: Cell::new(StringId::None),
            npc_ship_archetype: Cell::new(IdString::new()),
            costume: RefCell::new(Costume::new()),
            voice: Cell::new(0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from(&self, other: &Rc<SpaceNpc>) {
        self.affiliation.set(other.affiliation.get());
        self.individual_name.set(other.individual_name.get());
        self.npc_ship_archetype.set(other.npc_ship_archetype.get());
        let costume = other.costume.borrow().clone();
        *self.costume.borrow_mut() = costume;
        self.voice.set(other.voice.get());
    }
    pub fn read_costume(costume: &mut Costume, ini: &mut IniReader) {
        costume.head = Gameflow::get_body_part(Some(&ini.get_string(0)), CostumePart::Head) as u32;
        costume.body = Gameflow::get_body_part(Some(&ini.get_string(1)), CostumePart::Body) as u32;
        let mut value_index = 2u32;
        while !ini.is_empty(value_index) && costume.accessory_count() < Costume::MAX_ACCESSORIES {
            costume
                .add_accessory(Gameflow::get_accessory(Some(&ini.get_string(value_index))) as u32);
            value_index += 1;
        }
    }
    pub fn read(nickname: &mut IdString, npc: &Rc<SpaceNpc>, ini: &mut IniReader) {
        npc.voice.set(0);
        let fields = Self::npc_fields();
        while ini.read_value() {
            if ini.is_value("nickname") {
                nickname.id = NicknameId::create(Some(&ini.value()));
            } else {
                fields.read(ini, npc);
            }
        }
    }
}
