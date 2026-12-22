use crate::common::ArchetypeId;
use crate::common::IdString;
use crate::common::NicknameId;
use crate::content::ContentModule;
use crate::content::VectorSet;
use crate::server::GameApi;
use crate::server::StateGraphs;
use crate::server::StateGraphsGraphType;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

pub struct NpcShipArchetype {
    pub this: Weak<Self>,
    pub nickname: Cell<IdString>,
    pub ship_archetype: Cell<ArchetypeId>,
    pub loadout: Cell<u32>,
    pub pilot: Cell<IdString>,
    pub state_graph: Cell<i32>,
    pub npc_class: Rc<VectorSet<u32>>,
    pub level: Cell<i32>,
}

impl NpcShipArchetype {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            nickname: Cell::new(IdString::new()),
            ship_archetype: Cell::new(ArchetypeId::default()),
            loadout: Cell::new(0),
            pilot: Cell::new(IdString::new()),
            state_graph: Cell::new(-1),
            npc_class: VectorSet::new(),
            level: Cell::new(0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_level(&self) -> i32 {
        self.level.get()
    }
    pub fn find(
        nickname: u32,
        archetypes: &BTreeMap<u32, Rc<NpcShipArchetype>>,
    ) -> Option<Rc<NpcShipArchetype>> {
        archetypes.get(&nickname).cloned()
    }
    pub fn require(
        nickname: u32,
        archetypes: &BTreeMap<u32, Rc<NpcShipArchetype>>,
    ) -> Rc<NpcShipArchetype> {
        Self::find(nickname, archetypes)
            .unwrap_or_else(|| panic!("There is no NPC ship archetype {nickname}."))
    }
    pub fn find_by_ship(
        ship_archetype: ArchetypeId,
        archetypes: &BTreeMap<u32, Rc<NpcShipArchetype>>,
    ) -> Option<Rc<NpcShipArchetype>> {
        for archetype in archetypes.values() {
            if archetype.ship_archetype.get() == ship_archetype {
                return Some(archetype.clone());
            }
        }
        None
    }
    pub fn load_all(
        ini: &mut IniReader,
        archetypes: &RefCell<BTreeMap<u32, Rc<NpcShipArchetype>>>,
    ) {
        while ini.read_header() {
            if !ini.is_header("NPCShipArch") {
                continue;
            }

            let archetype = NpcShipArchetype::new();
            let mut nickname = IdString::new();
            while ini.read_value() {
                if ini.is_value("nickname") {
                    nickname = IdString::new_name(Some(&ini.get_string(0)));
                    archetype.nickname.set(nickname);
                } else if ini.is_value("ship_archetype") {
                    let mut ship_archetype = archetype.ship_archetype.get();
                    GameApi::get_ship_id(&mut ship_archetype, Some(&ini.get_string(0)));
                    archetype.ship_archetype.set(ship_archetype);
                } else if ini.is_value("pilot") {
                    archetype
                        .pilot
                        .set(IdString::new_name(Some(&ini.get_string(0))));
                } else if ini.is_value("loadout") {
                    let mut loadout = archetype.loadout.get();
                    GameApi::get_loadout_id(&mut loadout, Some(&ini.get_string(0)));
                    archetype.loadout.set(loadout);
                } else if ini.is_value("state_graph") {
                    archetype.state_graph.set(StateGraphs::get_state_graph(
                        Some(&ini.get_string(0)),
                        StateGraphsGraphType::Leader,
                    ));
                } else if ini.is_value("npc_class") {
                    let mut value_index = 0u32;
                    while !ini.is_empty(value_index) {
                        archetype
                            .npc_class
                            .add_unique(&NicknameId::create(Some(&ini.get_string(value_index))));
                        value_index += 1;
                    }
                } else if ini.is_value("level") {
                    archetype.level.set(Self::parse_level(&ini.get_string(0)));
                }
            }
            archetypes
                .borrow_mut()
                .entry(nickname.get_id())
                .or_insert(archetype);
        }
    }
    fn parse_level(level: &str) -> i32 {
        let level: Vec<u16> = level.encode_utf16().collect();
        let is_digit = |c: u16| (b'0' as u16..=b'9' as u16).contains(&c);
        let mut start = 0;
        while start < level.len() && !is_digit(level[start]) {
            start += 1;
        }
        let mut end = start;
        while end < level.len() && is_digit(level[end]) {
            end += 1;
        }
        if end == start {
            return 0;
        }
        let mut digits: i32 = 0;
        for &c in &level[start..end] {
            match digits
                .checked_mul(10)
                .and_then(|d| d.checked_add((c - b'0' as u16) as i32))
            {
                Some(value) => digits = value,
                None => return i32::MAX,
            }
        }
        digits
    }
    pub fn clear_all() {
        ContentModule::current()
            .npc_ship_archetypes
            .borrow_mut()
            .clear();
    }
}
