use crate::GameRandom;
use crate::common::CommReferrableState;
use crate::common::Costume;
use crate::common::Gender;
use crate::common::GoodId;
use crate::common::ICommReferrable;
use crate::common::NicknameId;
use crate::common::ReputationGroupId;
use crate::common::StringId;
use crate::content::ContentModule;
use crate::content::ScanCargo;
use crate::content::ScanParameters;
use crate::content::SpaceNpc;
use crate::content::VectorSet;
use crate::content::VoiceFlags;
use crate::content::VoiceProperties;
use crate::content::random_missions::FactionLegality;
use crate::content::random_missions::FactionNames;
use crate::content::random_missions::GroupCollector;
use crate::server::ConnectionType;
use crate::server::GameApi;
use crate::server::Reputations;
use crate::server::ReputationsEnumerator;
use crate::server::bases::Gameflow;
use crate::server::space::SpaceObjects;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

pub struct FactionProperties {
    pub this: Weak<Self>,
    pub npc_ships: RefCell<Vec<u32>>,
    pub jump_preference: Cell<ConnectionType>,
    pub scan: Rc<ScanParameters>,
    pub goods: RefCell<Vec<GoodId>>,
    pub legality: Cell<FactionLegality>,
    pub singular: Cell<bool>,
    pub formations: RefCell<BTreeMap<u32, u32>>,
    pub costumes: RefCell<Vec<Costume>>,
    pub voices: RefCell<Vec<u32>>,
    pub mc_costume: Cell<i32>,
    pub comm_referrable_state: Rc<CommReferrableState>,
}

impl FactionProperties {
    pub const TEXT_LAWFUL: StringId = StringId(16500);
    pub const TEXT_UNLAWFUL: StringId = StringId(16501);
    pub const TEXT_LEGALITY: StringId = StringId(16502);
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            npc_ships: RefCell::new(Vec::new()),
            jump_preference: Cell::new(ConnectionType::default()),
            scan: ScanParameters::new(),
            goods: RefCell::new(Vec::new()),
            legality: Cell::new(FactionLegality::default()),
            singular: Cell::new(true),
            formations: RefCell::new(BTreeMap::new()),
            costumes: RefCell::new(Vec::new()),
            voices: RefCell::new(Vec::new()),
            mc_costume: Cell::new(0),
            comm_referrable_state: CommReferrableState::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_formation(&self, id: u32, formation: &mut u32) {
        if let Some(found) = self.formations.borrow().get(&id) {
            *formation = *found;
        }
    }
    pub fn pick_costume(&self, gender: Gender, costume: &mut Costume) {
        let costumes = self.costumes.borrow().clone();
        let mut matches: Vec<u32> = Vec::new();
        for costume_index in 0..costumes.len() as u32 {
            let mut costume_gender = Gender::None;
            Gameflow::get_costume_skeleton_gender(
                &costumes[costume_index as usize],
                &mut costume_gender,
            );
            if gender == costume_gender {
                matches.push(costume_index);
            }
        }
        if matches.is_empty() {
            return;
        }
        *costume =
            costumes[matches[GameRandom::index(matches.len() as i32) as usize] as usize].clone();
    }
    pub fn pick_voice(&self, flags: VoiceFlags, voice: &mut u32) {
        let mut candidates = self.voices.borrow().clone();
        while !candidates.is_empty() {
            let candidate_index = GameRandom::element_index(&candidates) as usize;
            let info = VoiceProperties::find_voice(candidates[candidate_index]);
            if let Some(info) = info
                && info.has(flags)
            {
                *voice = candidates[candidate_index];
                return;
            }
            candidates.remove(candidate_index);
        }
    }
    pub fn pick_gender(&self, gender: &mut Gender) {
        let voices = self.voices.borrow().clone();
        let mut males: u32 = 0;
        for voice in voices.iter() {
            let info = VoiceProperties::find_voice(*voice);
            if let Some(info) = info
                && info.has(VoiceFlags::Male)
            {
                males += 1;
            }
        }
        if voices.is_empty() {
            return;
        }
        *gender = if (GameRandom::index(voices.len() as i32) as u32) < males {
            Gender::Male
        } else {
            Gender::Female
        };
    }
    pub fn load(ini: &mut IniReader) {
        while ini.read_header() {
            if !ini.is_header("FactionProps") {
                continue;
            }
            let properties = FactionProperties::new();
            let names = FactionNames::new();
            let mut group = ReputationGroupId::none();
            while ini.read_value() {
                if ini.is_value("affiliation") {
                    Reputations::get_reputation_group(&mut group, Some(&ini.value()));
                    names.read(ini);
                } else if ini.is_value("scan_announce") {
                    properties.scan.announce.set(ini.get_bool(0));
                } else if ini.is_value("formation") {
                    let id = NicknameId::create(Some(&ini.get_string(0)));
                    let formation = NicknameId::create(Some(&ini.get_string(1)));
                    properties
                        .formations
                        .borrow_mut()
                        .entry(id)
                        .or_insert(formation);
                } else if ini.is_value("scan_chance") {
                    properties.scan.chance.set(ini.get_float(0));
                } else if ini.is_value("npc_ship") {
                    properties
                        .npc_ships
                        .borrow_mut()
                        .push(NicknameId::create(Some(&ini.value())));
                } else if ini.is_value("scan_for_cargo") {
                    let cargo = ScanCargo::new();
                    let mut good = GoodId::none();
                    GameApi::get_good_id(&mut good, Some(&ini.get_string(0)));
                    let mut archetype = cargo.archetype.get();
                    SpaceObjects::get_archetype_id(good, &mut archetype);
                    cargo.archetype.set(archetype);
                    let level = ini.get_int(1);
                    if (0..=2).contains(&level) {
                        cargo.level.set(level);
                    }
                    properties.scan.cargo.add_unique(&cargo);
                } else if properties.read_comm_ini_data(ini) {
                } else if ini.is_value("mc_costume") {
                    let mut mc_costume = properties.mc_costume.get();
                    GameApi::get_costume_id(&mut mc_costume, Some(&ini.get_string(0)));
                    properties.mc_costume.set(mc_costume);
                } else if ini.is_value("space_costume") {
                    let mut costume = Costume::new();
                    SpaceNpc::read_costume(&mut costume, ini);
                    properties.costumes.borrow_mut().push(costume);
                } else if ini.is_value("voice") {
                    let mut voice: u32 = 0;
                    GameApi::get_voice_id(&mut voice, Some(&ini.value()));
                    properties.voices.borrow_mut().push(voice);
                } else if names.read(ini) {
                } else if ini.is_value("jump_preference") {
                    let preference = ini.get_string(0);
                    if preference == "jumpgate" {
                        properties.jump_preference.set(ConnectionType::JumpGate);
                    } else {
                        properties.jump_preference.set(if preference == "jumphole" {
                            ConnectionType::JumpHole
                        } else {
                            ConnectionType::Any
                        });
                    }
                } else if ini.is_value("Legality") {
                    if eq_ignore_case(&ini.get_string(0), "lawful") {
                        properties.legality.set(FactionLegality::Lawful);
                    } else if eq_ignore_case(&ini.get_string(0), "unlawful") {
                        properties.legality.set(FactionLegality::Unlawful);
                    }
                } else if ini.is_value("nickname_plurality") {
                    if eq_ignore_case(&ini.get_string(0), "singular") {
                        properties.singular.set(true);
                    } else if eq_ignore_case(&ini.get_string(0), "plural") {
                        properties.singular.set(false);
                    }
                }
            }
            if properties.legality.get() == FactionLegality::Lawful
                || properties.legality.get() == FactionLegality::Unlawful
            {
                let text = if properties.legality.get() == FactionLegality::Lawful {
                    Self::TEXT_LAWFUL
                } else {
                    Self::TEXT_UNLAWFUL
                };
                let mut texts = names.texts.borrow_mut();
                texts[7] = text;
                texts[3] = text;
                texts[2] = Self::TEXT_LEGALITY;
                texts[4] = text;
            }
            if group != ReputationGroupId::none() {
                let module = ContentModule::current();
                module
                    .faction_names
                    .borrow_mut()
                    .entry(group)
                    .or_insert(names);
                module
                    .faction_properties
                    .borrow_mut()
                    .entry(group)
                    .or_insert(properties);
            }
        }
        let collector: Rc<dyn ReputationsEnumerator> = GroupCollector::new();
        Reputations::enumerate_groups(&collector);
    }
    pub fn load_goods(ini: &mut IniReader) {
        while ini.read_header() {
            if !ini.is_header("FactionGood") {
                continue;
            }
            let mut properties: Option<Rc<FactionProperties>> = None;
            let mut group = ReputationGroupId::none();
            while ini.read_value() {
                if ini.is_value("faction") {
                    Reputations::get_reputation_group(&mut group, Some(&ini.get_string(0)));
                    properties = Self::find(group);
                } else if ini.is_value("MarketGood") && properties.is_some() {
                    let mut good = GoodId::none();
                    GameApi::get_good_id(&mut good, Some(&ini.get_string(0)));
                    properties
                        .as_ref()
                        .expect("checked")
                        .goods
                        .borrow_mut()
                        .push(good);
                }
            }
        }
    }
    pub fn find(group: ReputationGroupId) -> Option<Rc<FactionProperties>> {
        ContentModule::current()
            .faction_properties
            .borrow()
            .get(&group)
            .cloned()
    }
    pub fn require(group: ReputationGroupId) -> Rc<FactionProperties> {
        Self::find(group).unwrap_or_else(|| panic!("The faction {} has no properties.", group))
    }
    pub fn clear() {
        ContentModule::current()
            .faction_properties
            .borrow_mut()
            .clear();
    }
    pub fn get_groups() -> Rc<VectorSet<ReputationGroupId>> {
        ContentModule::current().faction_groups.clone()
    }
}

impl ICommReferrable for FactionProperties {
    fn comm_referrable_state(&self) -> Rc<CommReferrableState> {
        self.comm_referrable_state.clone()
    }
}
