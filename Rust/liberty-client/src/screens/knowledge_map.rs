use crate::common::utf16_prefix;
use crate::screens::Player;
use liberty_files::DataFolder;
use liberty_files::ini::IniReader;
use liberty_game::common::BaseId;
use liberty_game::common::CensusScope;
use liberty_game::common::CensusWriter;
use liberty_game::common::FormattedArgumentType;
use liberty_game::common::FormattedText;
use liberty_game::common::NicknameId;
use liberty_game::common::Reputation;
use liberty_game::common::ReputationGroupId;
use liberty_game::common::StringId;
use liberty_game::common::SystemId;
use liberty_game::common::Universe;
use liberty_game::common::VisitState;
use liberty_platform::FloatConversion;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static KNOWLEDGE_MAP_MAP: RefCell<Option<Rc<KnowledgeMapMap>>> = RefCell::new(Default::default());
}

pub struct KnowledgeMap;

impl KnowledgeMap {
    pub fn with_map<R>(f: impl FnOnce(&RefCell<Option<Rc<KnowledgeMapMap>>>) -> R) -> R {
        KNOWLEDGE_MAP_MAP.with(f)
    }
    pub const REPUTATION_NAME_LENGTH: i32 = 15;
    fn map() -> Option<Rc<KnowledgeMapMap>> {
        Self::with_map(|map| map.borrow().clone())
    }
    pub fn learn(string_id: StringId) {
        if let Some(map) = Self::map() {
            map.learn(string_id);
        }
    }
    pub fn learn_text(text: &Rc<FormattedText>) {
        let Some(map) = Self::map() else {
            return;
        };

        map.learn(text.string_id.get());
        let mut next = text.arguments.borrow().clone();
        while let Some(argument) = next {
            let value = argument.number.get();
            match argument.r#type.get() {
                FormattedArgumentType::String => map.learn(argument.string_id()),
                FormattedArgumentType::System => {
                    if let Some(system) = Universe::get_system(SystemId::new(value)) {
                        map.learn(system.get_name());
                    }
                }
                FormattedArgumentType::Base => {
                    if let Some(base) = Universe::get_base(BaseId::new(value)) {
                        map.learn(base.get_name());
                    }
                }
                FormattedArgumentType::ReputationGroup => {
                    map.learn(Reputation::get_name(ReputationGroupId::new(value)))
                }
                FormattedArgumentType::Zone => {
                    if let Some(zone) = Universe::get_zone(value) {
                        map.learn(zone.get_name());
                    }
                }
                FormattedArgumentType::Text => Self::learn_text(&argument.required_text()),
                _ => {}
            }
            next = argument.next.borrow().clone();
        }
    }
    pub fn find_object(text: &Rc<FormattedText>, id: &mut u32, visit: &mut VisitState) -> bool {
        match Self::map() {
            Some(map) => map.find(text, id, visit),
            None => false,
        }
    }
    pub fn write_census(census: &Rc<CensusWriter>) {
        let created_for_census = Self::map().is_none();
        Self::create();
        census.section(Some("client.knowledge_map"));
        let entries = Self::map().map(|map| map.entries()).unwrap_or_default();
        for (string_id, objects) in &entries {
            let _scope =
                CensusScope::new(census.clone(), &format!("knowledge_map {}", string_id.0));
            census.integer(Some("object.count"), objects.len() as i64);
            for (object_index, object) in objects.iter().enumerate() {
                let _element = CensusScope::new(census.clone(), &format!("object[{object_index}]"));
                census.hex(Some("id"), object.id.get());
                census.hex(Some("flags"), object.visit.get().0 as u32);
            }
        }
        census.integer(Some("knowledge_map.count"), entries.len() as i64);
        if created_for_census {
            Self::destroy();
        }
    }
    pub fn create() {
        if Self::map().is_none() {
            let created = KnowledgeMapMap::new();
            Self::with_map(|map| *map.borrow_mut() = Some(created));
        }
    }
    pub fn destroy() {
        Self::with_map(|map| *map.borrow_mut() = None);
    }
}

#[derive(Default)]
pub struct KnowledgeMapKnowledgeEntry {
    pub this: Weak<Self>,
    pub id: Cell<u32>,
    pub visit: Cell<VisitState>,
}

impl KnowledgeMapKnowledgeEntry {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            id: Cell::new(Default::default()),
            visit: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

#[derive(Default)]
pub struct KnowledgeMapMap {
    pub this: Weak<Self>,
    pub entries: RefCell<BTreeMap<StringId, Vec<Rc<KnowledgeMapKnowledgeEntry>>>>,
}

impl KnowledgeMapMap {
    pub fn new() -> Rc<Self> {
        let map = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            entries: RefCell::new(BTreeMap::new()),
        });
        map.load();
        map
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn learn(&self, string_id: StringId) {
        let Some(objects) = self.entries.borrow().get(&string_id).cloned() else {
            return;
        };

        for entry in &objects {
            let mut state = VisitState::default();
            if !Player::get_visited_state(entry.id.get(), &mut state) {
                Player::set_visited_state(entry.id.get(), entry.visit.get(), true);
            } else if !state.contains(entry.visit.get()) {
                Player::set_visited_state(entry.id.get(), state | entry.visit.get(), true);
            }
        }
    }
    pub fn find(&self, text: &Rc<FormattedText>, id: &mut u32, visit: &mut VisitState) -> bool {
        if self.find_first_object(text.string_id.get(), id, visit) {
            return true;
        }

        let mut next = text.arguments.borrow().clone();
        while let Some(argument) = next {
            let value = argument.number.get();
            let found = match argument.r#type.get() {
                FormattedArgumentType::String => {
                    self.learn(argument.string_id());
                    self.find_first_object(argument.string_id(), id, visit)
                }
                FormattedArgumentType::System => Universe::get_system(SystemId::new(value))
                    .is_some_and(|system| self.find_first_object(system.get_name(), id, visit)),
                FormattedArgumentType::Base => Universe::get_base(BaseId::new(value))
                    .is_some_and(|base| self.find_first_object(base.get_name(), id, visit)),
                FormattedArgumentType::ReputationGroup => self.find_first_object(
                    Reputation::get_name(ReputationGroupId::new(value)),
                    id,
                    visit,
                ),
                _ => false,
            };
            if found {
                return true;
            }
            next = argument.next.borrow().clone();
        }
        false
    }
    fn find_first_object(&self, string_id: StringId, id: &mut u32, visit: &mut VisitState) -> bool {
        let entries = self.entries.borrow();
        let Some(objects) = entries.get(&string_id) else {
            return false;
        };

        *id = objects[0].id.get();
        *visit = objects[0].visit.get();
        true
    }
    fn load(&self) {
        let path = DataFolder::path("interface\\KnowledgeMap.ini");

        let mut ini = IniReader::new();
        if !ini.open(&path) {
            return;
        }

        while ini.read_header() {
            if !ini.is_header("KnowledgeMapTable") {
                continue;
            }

            while ini.read_value() {
                if !ini.is_value("map") {
                    continue;
                }

                let string_id = StringId(FloatConversion::float_to_int(ini.get_float(0)) as u32);
                let entry = KnowledgeMapKnowledgeEntry::new();
                entry.id.set(NicknameId::create(Some(&ini.get_string(1))));
                entry.visit.set(VisitState(
                    FloatConversion::float_to_int(ini.get_float(2)) as u8
                ));
                if entry.visit.get().contains(VisitState::Faction) {
                    let name = utf16_prefix(
                        &ini.get_string(1),
                        KnowledgeMap::REPUTATION_NAME_LENGTH as usize,
                    );
                    entry.id.set(Reputation::get_id(&name).value);
                }

                let mut entries = self.entries.borrow_mut();
                let objects = entries.entry(string_id).or_default();
                let index = if objects.is_empty() { 0 } else { 1 };
                objects.insert(index, entry);
            }
        }
    }
    pub fn entries(&self) -> BTreeMap<StringId, Vec<Rc<KnowledgeMapKnowledgeEntry>>> {
        self.entries.borrow().clone()
    }
    pub fn set_entries(&self, value: BTreeMap<StringId, Vec<Rc<KnowledgeMapKnowledgeEntry>>>) {
        *self.entries.borrow_mut() = value;
    }
}
