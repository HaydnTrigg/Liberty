use crate::common::ClientId;
use crate::common::FormattedText;
use crate::common::ISave;
use crate::common::IniReaderExtensionsTrait;
use crate::common::PerSide;
use crate::common::ReputationGroupId;
use crate::common::Side;
use crate::common::StringId;
use indexmap::IndexMap;
use liberty_files::ini::IniReader;
use liberty_files::ini::Numbers;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::cmp::Ordering;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static REPUTATION_STORY_FACTION_NAMES: RefCell<Vec<String>> = RefCell::new(
        ["fc_ln_grp", "fc_kn_grp", "fc_rn_grp", "fc_n_grp", "fc_or_grp", "fc_f_grp", "fc_q_grp", "fc_ouk_grp", "fc_uk_grp"].iter().map(|name| name.to_string()).collect()
    );
    static REPUTATION_GROUPS: PerSide<RefCell<BTreeMap<ReputationGroupId, Rc<ReputationReputationGroup>>>> = Default::default();
    static REPUTATION_STORY_FACTIONS: RefCell<Vec<ReputationGroupId>> = RefCell::new(Default::default());
    static REPUTATION_CHANGED_AFFILIATIONS: PerSide<RefCell<BTreeMap<ClientId, ReputationGroupId>>> = Default::default();
    static REPUTATION_DYNAMIC_VIBES: PerSide<RefCell<IndexMap<i32, Rc<ReputationVibeInfo>>>> = Default::default();
    static REPUTATION_STATIC_VIBES: PerSide<RefCell<Vec<Rc<ReputationStaticVibe>>>> = Default::default();
    static REPUTATION_STATIC_VIBES_LOADING: PerSide<Cell<bool>> = Default::default();
    static REPUTATION_REVISION: PerSide<Cell<u64>> = Default::default();
}

pub struct Reputation;

impl Reputation {
    pub const NICKNAME_LENGTH: usize = 15;
    pub const MIN_REPUTATION: f32 = -1.0;
    pub const MAX_REPUTATION: f32 = 1.0;
    pub const NEUTRAL_REPUTATION: f32 = 0.0;
    pub const HOSTILE_REPUTATION: f32 = -0.6;
    pub const FRIENDLY_REPUTATION: f32 = 0.6;
    pub const ATTITUDE_SCALE: f64 = 100.0;
    pub const ATTITUDE_HALF_STEP: f64 = 0.005;
    pub const ATTITUDE_EPSILON: f64 = 1.0e-08;
    pub const KEEP_AFFILIATION_FEELINGS: f32 = 0.65;
    pub const NEW_AFFILIATION_FEELINGS: f32 = 0.9;
    pub fn with_story_faction_names<R>(f: impl FnOnce(&RefCell<Vec<String>>) -> R) -> R {
        REPUTATION_STORY_FACTION_NAMES.with(f)
    }
    pub fn with_groups<R>(
        f: impl FnOnce(&RefCell<BTreeMap<ReputationGroupId, Rc<ReputationReputationGroup>>>) -> R,
    ) -> R {
        REPUTATION_GROUPS.with(|sides| f(Side::pick(sides)))
    }
    pub fn with_story_factions<R>(f: impl FnOnce(&RefCell<Vec<ReputationGroupId>>) -> R) -> R {
        REPUTATION_STORY_FACTIONS.with(f)
    }
    pub fn with_changed_affiliations<R>(
        f: impl FnOnce(&RefCell<BTreeMap<ClientId, ReputationGroupId>>) -> R,
    ) -> R {
        REPUTATION_CHANGED_AFFILIATIONS.with(|sides| f(Side::pick(sides)))
    }
    pub fn with_dynamic_vibes<R>(
        f: impl FnOnce(&RefCell<IndexMap<i32, Rc<ReputationVibeInfo>>>) -> R,
    ) -> R {
        REPUTATION_DYNAMIC_VIBES.with(|sides| f(Side::pick(sides)))
    }
    pub fn with_static_vibes<R>(f: impl FnOnce(&RefCell<Vec<Rc<ReputationStaticVibe>>>) -> R) -> R {
        REPUTATION_STATIC_VIBES.with(|sides| f(Side::pick(sides)))
    }
    pub fn static_vibes_loading() -> bool {
        REPUTATION_STATIC_VIBES_LOADING.with(|sides| Side::pick(sides).get())
    }
    pub fn set_static_vibes_loading(value: bool) {
        REPUTATION_STATIC_VIBES_LOADING.with(|sides| Side::pick(sides).set(value));
    }
    pub fn revision() -> u64 {
        REPUTATION_REVISION.with(|sides| Side::pick(sides).get())
    }
    fn revise() {
        REPUTATION_REVISION.with(|sides| {
            let revision = Side::pick(sides);
            revision.set(revision.get().wrapping_add(1));
        });
    }
    pub fn get_changed_affiliation_client_map() -> Option<BTreeMap<ClientId, ReputationGroupId>> {
        Reputation::with_changed_affiliations(|changed| {
            let changed = changed.borrow();
            if changed.is_empty() {
                None
            } else {
                Some(changed.clone())
            }
        })
    }
    pub fn shutdown() {
        Side::each(|| Reputation::with_groups(|groups| groups.borrow_mut().clear()));
    }
    pub fn startup(file: &str) {
        Side::each(|| Reputation::read_groups(file));
    }
    fn read_groups(file: &str) {
        let mut ini = IniReader::new();
        if !ini.open(file) {
            return;
        }

        while ini.read_header() {
            if !ini.is_header("Group") {
                continue;
            }

            ini.read_value();
            let nickname = ini.value();

            let id = ReputationGroupId::from_nickname(&nickname);
            let group = match Reputation::find_group(id) {
                Some(group) => group,
                None => {
                    let group = ReputationReputationGroup::new();
                    Reputation::with_groups(|groups| groups.borrow_mut().insert(id, group.clone()));
                    group
                }
            };
            *group.nickname.borrow_mut() = nickname;
            ini.read_value();
            group.name.set(StringId(
                FloatConversion::float_to_int(ini.get_float(0)) as u32
            ));
            ini.read_value();
            group.info_card.set(if ini.is_value("ids_info") {
                StringId(FloatConversion::float_to_int(ini.get_float(0)) as u32)
            } else {
                StringId::None
            });
            ini.read_value();
            group.short_name.set(if ini.is_value("ids_short_name") {
                StringId(FloatConversion::float_to_int(ini.get_float(0)) as u32)
            } else {
                StringId::None
            });
        }
    }
    fn find_group(id: ReputationGroupId) -> Option<Rc<ReputationReputationGroup>> {
        Reputation::with_groups(|groups| groups.borrow().get(&id).cloned())
    }
    pub fn save(save: &Rc<dyn ISave>) {
        let groups: Vec<Rc<ReputationReputationGroup>> =
            Reputation::with_groups(|groups| groups.borrow().values().cloned().collect());
        for group in groups {
            save.write_header(Some("Group"));
            save.write_string(Some("nickname"), Some(&group.nickname.borrow()));
            let feelings: Vec<(ReputationGroupId, f32)> = group
                .feelings
                .borrow()
                .iter()
                .map(|(&id, &feeling)| (id, feeling))
                .collect();
            for (other_id, feeling) in feelings {
                let feeling_text = Numbers::format_g(feeling as f64);
                let other = Reputation::find_group(other_id)
                    .map(|other| other.nickname.borrow().clone())
                    .unwrap_or_default();
                save.write_string(Some("rep"), Some(&(feeling_text + ", " + &other)));
            }
        }
    }
    pub fn load_feelings(ini: &mut IniReader) {
        while ini.read_header() {
            if !ini.is_header("Group") {
                continue;
            }

            ini.read_value();
            let nickname = ini.value();

            let Some(group) = Reputation::find_group(ReputationGroupId::from_nickname(&nickname))
            else {
                continue;
            };

            let mut count = 0;
            while ini.read_value() {
                if ini.is_value("rep") {
                    count += 1;
                    let other = ini.get_string(1);
                    let feelings = ini.get_number(0) as f32;
                    let id = ReputationGroupId::from_nickname(&other);
                    group.feelings.borrow_mut().entry(id).or_insert(feelings);
                    Reputation::revise();
                }
            }

            if count == 0 {
                Log::error(&format!(
                    "FACTION: save game has corrupted reputation data for group {}, please re-create the savegame",
                    group.nickname.borrow()
                ));
            }
        }
    }
    pub fn free_feelings() {
        let groups: Vec<Rc<ReputationReputationGroup>> =
            Reputation::with_groups(|groups| groups.borrow().values().cloned().collect());
        for group in groups {
            group.feelings.borrow_mut().clear();
        }
        Reputation::revise();
    }
    pub fn get_id(nickname: &str) -> ReputationGroupId {
        if !nickname.is_empty() {
            let id = ReputationGroupId::from_nickname(nickname);
            if Reputation::with_groups(|groups| groups.borrow().contains_key(&id)) {
                return id;
            }
        }
        ReputationGroupId::none()
    }
    pub fn get_nickname(nickname: &mut String, id: ReputationGroupId) {
        if let Some(group) = Reputation::find_group(id) {
            *nickname = group.nickname.borrow().clone();
        }
    }
    pub fn get_name(id: ReputationGroupId) -> StringId {
        Reputation::find_group(id).map_or(StringId::None, |group| group.name.get())
    }
    pub fn get_short_name(id: ReputationGroupId) -> StringId {
        Reputation::find_group(id).map_or(StringId::None, |group| group.short_name.get())
    }
    pub fn get_info_card(id: ReputationGroupId) -> StringId {
        Reputation::find_group(id).map_or(StringId::None, |group| group.info_card.get())
    }
    pub fn group_count() -> u32 {
        Reputation::with_groups(|groups| groups.borrow().len() as u32)
    }
    pub fn enumerate(callback: &Rc<dyn ReputationGroupCallback>) {
        let ids: Vec<ReputationGroupId> =
            Reputation::with_groups(|groups| groups.borrow().keys().copied().collect());
        for id in ids {
            if !callback.process(id) {
                break;
            }
        }
    }
    pub fn get_feelings_towards(
        from: ReputationGroupId,
        towards: ReputationGroupId,
        feelings: &mut f32,
    ) -> bool {
        if from == ReputationGroupId::none() || towards == ReputationGroupId::none() {
            *feelings = 0.0;
            return true;
        }

        let Some(group) = Reputation::find_group(from) else {
            return false;
        };
        if !Reputation::with_groups(|groups| groups.borrow().contains_key(&towards)) {
            return false;
        }
        *feelings = 0.0;
        Reputation::get_group_feelings(Some(&group), from, towards, feelings);
        true
    }
    pub fn is_story_faction(group: ReputationGroupId) -> bool {
        if Reputation::with_story_factions(|factions| factions.borrow().is_empty()) {
            let names = Reputation::with_story_faction_names(|names| names.borrow().clone());
            for name in names {
                Reputation::with_story_factions(|factions| {
                    factions
                        .borrow_mut()
                        .push(ReputationGroupId::from_nickname(&name))
                });
            }
        }
        Reputation::with_story_factions(|factions| factions.borrow().contains(&group))
    }
    pub fn begin_static_vibes() {
        Side::each(|| {
            Reputation::set_static_vibes_loading(true);
            Reputation::with_static_vibes(|vibes| {
                let mut vibes = vibes.borrow_mut();
                let additional = 4096usize.saturating_sub(vibes.len());
                vibes.reserve(additional);
            });
        });
    }
    pub fn end_static_vibes() {
        Side::each(|| {
            Reputation::set_static_vibes_loading(false);
            Reputation::with_static_vibes(|vibes| vibes.borrow_mut().sort_by_key(|first| first.id));
        });
    }
    pub fn free_static_vibes() {
        Side::each(|| Reputation::with_static_vibes(|vibes| vibes.borrow_mut().clear()));
    }
    pub fn free_dynamic_vibes() {
        ReputationVibe::free_dynamic();
    }
    pub fn group_feelings(group: ReputationGroupId) -> Option<BTreeMap<ReputationGroupId, f32>> {
        Reputation::find_group(group).map(|found| found.feelings.borrow().clone())
    }
    pub fn clamp_feelings(feelings: f32) -> f32 {
        let low = if feelings < Reputation::MAX_REPUTATION {
            feelings
        } else {
            Reputation::MAX_REPUTATION
        };
        if Reputation::MIN_REPUTATION < low {
            low
        } else {
            Reputation::MIN_REPUTATION
        }
    }
    pub fn round_attitude(attitude: f32) -> f32 {
        if (attitude as f64) < -Reputation::ATTITUDE_EPSILON {
            return (FloatConversion::double_to_int(
                (attitude as f64 - Reputation::ATTITUDE_HALF_STEP) * Reputation::ATTITUDE_SCALE,
            ) as f64
                / Reputation::ATTITUDE_SCALE
                - Reputation::ATTITUDE_EPSILON) as f32;
        }
        if (attitude as f64) > Reputation::ATTITUDE_EPSILON {
            return (FloatConversion::double_to_int(
                (attitude as f64 + Reputation::ATTITUDE_HALF_STEP) * Reputation::ATTITUDE_SCALE,
            ) as f64
                / Reputation::ATTITUDE_SCALE
                + Reputation::ATTITUDE_EPSILON) as f32;
        }
        0.0
    }
    pub fn get_group_feelings(
        group: Option<&Rc<ReputationReputationGroup>>,
        id: ReputationGroupId,
        other: ReputationGroupId,
        feelings: &mut f32,
    ) {
        match group {
            None => *feelings = 0.0,
            Some(_) if other == ReputationGroupId::none() => *feelings = 0.0,
            Some(_) if id == other => *feelings = 1.0,
            Some(group) => {
                if let Some(&found) = group.feelings.borrow().get(&other) {
                    *feelings = found;
                }
            }
        }
    }
    pub fn find_static_vibe(id: i32) -> Option<Rc<ReputationVibeInfo>> {
        Reputation::with_static_vibes(|vibes| {
            let vibes = vibes.borrow();
            if Reputation::static_vibes_loading() {
                return vibes
                    .iter()
                    .find(|entry| entry.id == id)
                    .map(|entry| entry.vibe.clone());
            }
            let mut low = 0;
            let mut high = vibes.len();
            while low < high {
                let middle = low + (high - low) / 2;
                if vibes[middle].id < id {
                    low = middle + 1;
                } else {
                    high = middle;
                }
            }
            if low < vibes.len() && vibes[low].id == id {
                Some(vibes[low].vibe.clone())
            } else {
                None
            }
        })
    }
    pub fn get_vibe(id: i32) -> Option<Rc<ReputationVibeInfo>> {
        match Reputation::with_dynamic_vibes(|vibes| vibes.borrow().get(&id).cloned()) {
            Some(vibe) => Some(vibe),
            None => Reputation::find_static_vibe(id),
        }
    }
    pub fn attitude(
        from: &Rc<ReputationVibeInfo>,
        towards: &Rc<ReputationVibeInfo>,
        towards_id: i32,
    ) -> f32 {
        if Side::current() == Side::Client {
            return from.player_attitude.get();
        }

        let mut feelings = 0.0;
        let group = from.group.borrow().clone();
        Reputation::get_group_feelings(
            group.as_ref(),
            from.affiliation.get(),
            towards.affiliation.get(),
            &mut feelings,
        );

        let mut attitude = if towards.is_player() { 0.0 } else { feelings };
        attitude += towards.feelings_towards(from.affiliation.get());
        for adjustment in from.adjustments.borrow().iter() {
            if adjustment.vibe == towards_id {
                attitude += adjustment.offset.get();
                break;
            }
        }
        attitude
    }
    pub fn get_attitude(
        from: i32,
        towards: i32,
        attitude: &mut f32,
    ) -> (
        bool,
        Option<Rc<ReputationVibeInfo>>,
        Option<Rc<ReputationVibeInfo>>,
    ) {
        *attitude = Reputation::NEUTRAL_REPUTATION;

        let Some(from_vibe) = Reputation::get_vibe(from) else {
            return (false, None, None);
        };
        let Some(towards_vibe) = Reputation::get_vibe(towards) else {
            return (false, Some(from_vibe), None);
        };

        *attitude = Reputation::round_attitude(Reputation::clamp_feelings(Reputation::attitude(
            &from_vibe,
            &towards_vibe,
            towards,
        )));
        (true, Some(from_vibe), Some(towards_vibe))
    }
    pub fn group_feelings_towards(id: i32, group: ReputationGroupId) -> f32 {
        let mut feelings = Reputation::NEUTRAL_REPUTATION;
        ReputationVibe::get_group_feelings_towards(id, group, &mut feelings);
        feelings
    }
}

#[derive(Clone, Copy, Default)]
pub struct ReputationRelation {
    pub group: ReputationGroupId,
    pub feelings: f32,
}

#[derive(Default)]
pub struct ReputationGroupCallbackBase;

impl ReputationGroupCallbackBase {
    pub fn new() -> Self {
        Self
    }
}

pub trait ReputationGroupCallback: Any {
    fn reputation_group_callback_base(&self) -> &ReputationGroupCallbackBase;
    fn reputation_group_callback_rc(&self) -> Rc<dyn ReputationGroupCallback>;
    fn process(&self, group: ReputationGroupId) -> bool;
}

#[derive(Default)]
pub struct ReputationReputationGroup {
    pub this: Weak<Self>,
    pub nickname: RefCell<String>,
    pub name: Cell<StringId>,
    pub info_card: Cell<StringId>,
    pub short_name: Cell<StringId>,
    pub feelings: RefCell<BTreeMap<ReputationGroupId, f32>>,
}

impl ReputationReputationGroup {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            nickname: RefCell::new("".to_string()),
            name: Cell::new(StringId::None),
            info_card: Cell::new(StringId::None),
            short_name: Cell::new(StringId::None),
            feelings: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

#[derive(Default)]
pub struct ReputationAdjustment {
    pub this: Weak<Self>,
    pub vibe: i32,
    pub offset: Cell<f32>,
}

impl ReputationAdjustment {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            vibe: Default::default(),
            offset: Cell::new(Default::default()),
        })
    }
    pub fn new_values(vibe: i32, offset: f32) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            vibe,
            offset: Cell::new(offset),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub struct ReputationStaticVibe {
    pub this: Weak<Self>,
    pub id: i32,
    pub vibe: Rc<ReputationVibeInfo>,
}

impl ReputationStaticVibe {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            id: 0,
            vibe: ReputationVibeInfo::new(),
        })
    }
    pub fn new_id(id: i32) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            id,
            vibe: ReputationVibeInfo::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub struct ReputationVibeInfo {
    pub this: Weak<Self>,
    pub affiliation: Cell<ReputationGroupId>,
    pub player_attitude: Cell<f32>,
    pub client: Cell<ClientId>,
    pub group: RefCell<Option<Rc<ReputationReputationGroup>>>,
    pub first_name: Rc<FormattedText>,
    pub second_name: Rc<FormattedText>,
    pub info_card: Cell<StringId>,
    pub name: RefCell<String>,
    pub rank: Cell<u32>,
    pub relations: RefCell<Vec<(ReputationGroupId, f32)>>,
    pub adjustments: RefCell<Vec<Rc<ReputationAdjustment>>>,
}

impl ReputationVibeInfo {
    pub const NAME_LENGTH: i32 = 23;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            affiliation: Cell::new(ReputationGroupId::none()),
            player_attitude: Cell::new(0.0),
            client: Cell::new(ClientId::default()),
            group: RefCell::new(None),
            first_name: FormattedText::new(),
            second_name: FormattedText::new(),
            info_card: Cell::new(StringId::None),
            name: RefCell::new(String::new()),
            rank: Cell::new(0),
            relations: RefCell::new(Vec::new()),
            adjustments: RefCell::new(Vec::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_name_str(&self, text: String) {
        self.set_name(text);
    }
    pub fn is_player(&self) -> bool {
        self.client.get() != ClientId::none()
    }
    pub fn feelings_towards(&self, towards: ReputationGroupId) -> f32 {
        if towards != ReputationGroupId::none() {
            for &(group, feelings) in self.relations.borrow().iter() {
                if group == towards {
                    return feelings;
                }
            }
        }
        0.0
    }
    pub fn set_relation(&self, towards: ReputationGroupId, feelings: f32) {
        let mut relations = self.relations.borrow_mut();
        if let Some(index) = relations.iter().position(|relation| relation.0 == towards) {
            relations[index] = (towards, feelings);
            return;
        }
        relations.push((towards, feelings));
    }
    pub fn remove_adjustments(&self, vibe: i32) {
        let mut adjustments = self.adjustments.borrow_mut();
        let mut index = adjustments.len();
        while index > 0 {
            index -= 1;
            if adjustments[index].vibe == vibe {
                adjustments.remove(index);
            }
        }
    }
    pub fn find_adjustment(&self, vibe: i32) -> Option<Rc<ReputationAdjustment>> {
        self.adjustments
            .borrow()
            .iter()
            .find(|adjustment| adjustment.vibe == vibe)
            .cloned()
    }
    pub fn name(&self) -> String {
        self.name.borrow().clone()
    }
    pub fn set_name(&self, value: String) {
        let units: Vec<u16> = value.encode_utf16().collect();
        let length = ReputationVibeInfo::NAME_LENGTH as usize;
        *self.name.borrow_mut() = if units.len() > length {
            String::from_utf16_lossy(&units[..length])
        } else {
            value
        };
    }
    pub fn copy_from(&self, other: &Rc<ReputationVibeInfo>) {
        self.affiliation.set(other.affiliation.get());
        let group = other.group.borrow().clone();
        *self.group.borrow_mut() = group;
        self.client.set(other.client.get());
        let copies: Vec<(i32, f32)> = other
            .adjustments
            .borrow()
            .iter()
            .map(|adjustment| (adjustment.vibe, adjustment.offset.get()))
            .collect();
        for (vibe, offset) in copies {
            self.adjustments
                .borrow_mut()
                .insert(0, ReputationAdjustment::new_values(vibe, offset));
        }
        self.rank.set(other.rank.get());
        if !std::ptr::eq(self, &**other) {
            let relations = other.relations.borrow().clone();
            let mut own = self.relations.borrow_mut();
            own.clear();
            own.extend(relations);
        }
        self.first_name.copy_from(&other.first_name);
        self.second_name.copy_from(&other.second_name);
        self.player_attitude.set(other.player_attitude.get());
        self.info_card.set(other.info_card.get());
        self.set_name(other.name());
    }
    pub fn update_affiliation(&self) {
        if self.client.get() == ClientId::none() {
            return;
        }

        let mut best_group = ReputationGroupId::none();
        let mut best = Reputation::NEW_AFFILIATION_FEELINGS;
        let relations = self.relations.borrow().clone();
        for (group, feelings) in relations {
            if group == self.affiliation.get() && feelings > Reputation::KEEP_AFFILIATION_FEELINGS {
                return;
            }
            if feelings > best && !Reputation::is_story_faction(group) {
                best_group = group;
                best = feelings;
            }
        }

        if best_group != self.affiliation.get() {
            let old = self.affiliation.get();
            self.affiliation.set(best_group);
            Reputation::with_changed_affiliations(|changed| {
                changed.borrow_mut().insert(self.client.get(), old)
            });
            *self.group.borrow_mut() = None;
        }
    }
}

#[derive(Clone, Copy)]
pub struct ReputationVibeNames<'a> {
    pub first: &'a Rc<FormattedText>,
    pub second: &'a Rc<FormattedText>,
}

pub struct ReputationVibe;

impl ReputationVibe {
    pub fn free_dynamic() {
        let ids: Vec<i32> =
            Reputation::with_dynamic_vibes(|vibes| vibes.borrow().keys().copied().collect());
        let statics = Reputation::with_static_vibes(|vibes| vibes.borrow().clone());
        for id in ids {
            for static_vibe in &statics {
                static_vibe.vibe.remove_adjustments(id);
            }
        }
        Reputation::with_dynamic_vibes(|vibes| vibes.borrow_mut().clear());
        Reputation::revise();
    }
    pub fn verify(id: i32) -> bool {
        Reputation::get_vibe(id).is_some()
    }
    pub fn alloc(id: i32) -> bool {
        if id == -1 {
            return false;
        }

        if Reputation::static_vibes_loading() {
            match Reputation::find_static_vibe(id) {
                Some(vibe) => vibe.copy_from(&ReputationVibeInfo::new()),
                None => Reputation::with_static_vibes(|vibes| {
                    vibes.borrow_mut().push(ReputationStaticVibe::new_id(id))
                }),
            }
        } else {
            match Reputation::with_dynamic_vibes(|vibes| vibes.borrow().get(&id).cloned()) {
                Some(vibe) => vibe.copy_from(&ReputationVibeInfo::new()),
                None => {
                    Reputation::with_dynamic_vibes(|vibes| {
                        vibes.borrow_mut().insert(id, ReputationVibeInfo::new())
                    });
                }
            }
        }
        Reputation::revise();
        true
    }
    pub fn ensure_exists(id: i32) {
        if Reputation::get_vibe(id).is_none() {
            ReputationVibe::alloc(id);
        }
    }
    pub fn free(id: i32) {
        if Reputation::with_dynamic_vibes(|vibes| vibes.borrow_mut().shift_remove(&id)).is_none() {
            return;
        }
        let dynamics: Vec<Rc<ReputationVibeInfo>> =
            Reputation::with_dynamic_vibes(|vibes| vibes.borrow().values().cloned().collect());
        for vibe in dynamics {
            vibe.remove_adjustments(id);
        }
        let statics = Reputation::with_static_vibes(|vibes| vibes.borrow().clone());
        for static_vibe in statics {
            static_vibe.vibe.remove_adjustments(id);
        }
        Reputation::revise();
    }
    pub fn get(
        id: i32,
        affiliation: &mut ReputationGroupId,
        rank: &mut u32,
        count: &mut u8,
        relations: &mut [ReputationRelation],
        names: ReputationVibeNames,
        name: &mut Option<String>,
    ) {
        let Some(vibe) = Reputation::get_vibe(id) else {
            return;
        };

        *affiliation = vibe.affiliation.get();
        *rank = vibe.rank.get();
        *count = 0;
        for &(group, feelings) in vibe.relations.borrow().iter() {
            relations[*count as usize].group = group;
            relations[*count as usize].feelings = feelings;
            *count = count.wrapping_add(1);
        }
        names.first.copy_from(&vibe.first_name);
        names.second.copy_from(&vibe.second_name);
        *name = Some(vibe.name());
    }
    pub fn set(
        id: i32,
        affiliation: ReputationGroupId,
        rank: u32,
        count: u8,
        relations: &[ReputationRelation],
        names: ReputationVibeNames,
        name: &str,
    ) {
        if id == -1 {
            return;
        }
        let Some(vibe) = Reputation::get_vibe(id) else {
            return;
        };

        vibe.affiliation.set(affiliation);
        if vibe.client.get() == ClientId::none() {
            *vibe.group.borrow_mut() = Reputation::find_group(affiliation);
        }
        vibe.rank.set(rank);
        ReputationVibe::set_relations(id, &relations[..count as usize]);
        vibe.first_name.copy_from(names.first);
        vibe.second_name.copy_from(names.second);
        vibe.set_name_str(name.to_string());
    }
    pub fn set_relations(id: i32, relations: &[ReputationRelation]) {
        let Some(vibe) = Reputation::get_vibe(id) else {
            return;
        };
        *vibe.relations.borrow_mut() = relations
            .iter()
            .filter(|relation| {
                Reputation::with_groups(|groups| groups.borrow().contains_key(&relation.group))
            })
            .map(|relation| (relation.group, relation.feelings))
            .collect();
        Reputation::revise();
    }
    pub fn update_affiliation(id: i32) {
        if let Some(vibe) = Reputation::get_vibe(id) {
            vibe.update_affiliation();
        }
    }
    pub fn set_client_id(id: i32, client: ClientId) {
        if let Some(dynamic) =
            Reputation::with_dynamic_vibes(|vibes| vibes.borrow().get(&id).cloned())
        {
            dynamic.client.set(client);
        }
    }
    pub fn get_client_id(id: i32) -> ClientId {
        Reputation::with_dynamic_vibes(|vibes| {
            vibes
                .borrow()
                .get(&id)
                .map_or(ClientId::none(), |vibe| vibe.client.get())
        })
    }
    pub fn count() -> u32 {
        (Reputation::with_static_vibes(|vibes| vibes.borrow().len())
            + Reputation::with_dynamic_vibes(|vibes| vibes.borrow().len())) as u32
    }
    pub fn get_group_feelings_towards(
        id: i32,
        group: ReputationGroupId,
        feelings: &mut f32,
    ) -> bool {
        *feelings = Reputation::NEUTRAL_REPUTATION;

        let Some(vibe) = Reputation::get_vibe(id) else {
            return false;
        };
        if !Reputation::get_feelings_towards(group, vibe.affiliation.get(), feelings) {
            return false;
        }
        if vibe.is_player() {
            *feelings = 0.0;
        }
        *feelings = Reputation::clamp_feelings(*feelings + vibe.feelings_towards(group));
        true
    }
    pub fn set_rank(id: i32, rank: u32) -> bool {
        let Some(vibe) = Reputation::get_vibe(id) else {
            return false;
        };
        vibe.rank.set(rank);
        true
    }
    pub fn get_rank(id: i32, rank: &mut u32) -> bool {
        *rank = 0;
        let Some(vibe) = Reputation::get_vibe(id) else {
            return false;
        };
        *rank = vibe.rank.get();
        true
    }
    pub fn get_name(
        id: i32,
        first_name: &Rc<FormattedText>,
        second_name: &Rc<FormattedText>,
        name: &mut Option<String>,
    ) -> bool {
        let Some(vibe) = Reputation::get_vibe(id) else {
            return false;
        };
        first_name.copy_from(&vibe.first_name);
        second_name.copy_from(&vibe.second_name);
        *name = Some(vibe.name());
        true
    }
    pub fn set_name(
        id: i32,
        first_name: &Rc<FormattedText>,
        second_name: &Rc<FormattedText>,
        name: Option<&str>,
    ) {
        let Some(vibe) = Reputation::get_vibe(id) else {
            return;
        };
        vibe.first_name.copy_from(first_name);
        vibe.second_name.copy_from(second_name);
        match name {
            Some(name) => vibe.set_name_str(name.to_string()),
            None => vibe.set_name(String::new()),
        }
    }
    pub fn get_infocard(id: i32, info_card: &mut StringId) {
        *info_card = StringId::None;
        let Some(vibe) = Reputation::get_vibe(id) else {
            return;
        };
        *info_card = vibe.info_card.get();
    }
    pub fn set_infocard(id: i32, info_card: StringId) {
        if let Some(vibe) = Reputation::get_vibe(id) {
            vibe.info_card.set(info_card);
        }
    }
    pub fn set_affiliation(id: i32, affiliation: ReputationGroupId, notify: bool) -> bool {
        let Some(vibe) = Reputation::get_vibe(id) else {
            return false;
        };
        let affiliation_group = Reputation::find_group(affiliation);
        if affiliation_group.is_none() && affiliation != ReputationGroupId::none() {
            return false;
        }

        if vibe.affiliation.get() != affiliation {
            let old = vibe.affiliation.get();
            vibe.affiliation.set(affiliation);
            if notify {
                Reputation::with_changed_affiliations(|changed| {
                    changed.borrow_mut().insert(vibe.client.get(), old)
                });
                *vibe.group.borrow_mut() = None;
            } else {
                *vibe.group.borrow_mut() = affiliation_group;
            }
            Reputation::revise();
        }
        true
    }
    pub fn set_group_feelings_towards(id: i32, group: ReputationGroupId, feelings: f32) -> bool {
        let Some(vibe) = Reputation::get_vibe(id) else {
            return false;
        };

        let mut feelings = feelings;
        let mut result = false;
        let mut group_feelings = 0.0;
        if Reputation::get_feelings_towards(group, vibe.affiliation.get(), &mut group_feelings) {
            result = true;
            feelings -= if vibe.is_player() {
                0.0
            } else {
                group_feelings
            };
            if Reputation::with_groups(|groups| groups.borrow().contains_key(&group)) {
                vibe.set_relation(group, Reputation::clamp_feelings(feelings));
            }
        }

        Reputation::revise();
        if vibe.is_player() {
            let affiliation = vibe.affiliation.get();
            if affiliation != ReputationGroupId::none() {
                if vibe
                    .feelings_towards(affiliation)
                    .partial_cmp(&Reputation::KEEP_AFFILIATION_FEELINGS)
                    .is_none_or(Ordering::is_gt)
                {
                    return result;
                }
                vibe.affiliation.set(ReputationGroupId::none());
            }
            vibe.update_affiliation();
        }
        result
    }
    pub fn get_affiliation(id: i32, affiliation: &mut ReputationGroupId, not_player: bool) -> bool {
        *affiliation = ReputationGroupId::none();
        let Some(vibe) = Reputation::get_vibe(id) else {
            return false;
        };
        if !not_player || !vibe.is_player() {
            *affiliation = vibe.affiliation.get();
        }
        true
    }
    pub fn attitude_towards(from: i32, towards: i32, attitude: &mut f32) -> bool {
        Reputation::get_attitude(from, towards, attitude).0
    }
    pub fn attitude_towards_symmetrical(
        from: i32,
        towards: i32,
        attitude: &mut f32,
        back: &mut f32,
    ) -> bool {
        let (result, from_vibe, towards_vibe) = Reputation::get_attitude(from, towards, attitude);
        if let (Some(from_vibe), Some(towards_vibe)) = (from_vibe, towards_vibe) {
            *back = Reputation::round_attitude(Reputation::clamp_feelings(Reputation::attitude(
                &towards_vibe,
                &from_vibe,
                from,
            )));
        }
        result
    }
    pub fn set_attitude_towards_player(id: i32, attitude: f32) {
        if let Some(vibe) = Reputation::get_vibe(id) {
            vibe.player_attitude.set(attitude);
        }
    }
    pub fn adjust_attitude(from: i32, towards: i32, attitude: f32) -> bool {
        let Some(vibe) = Reputation::get_vibe(from) else {
            return false;
        };
        if Reputation::get_vibe(towards).is_none() {
            return false;
        }

        let adjustment = match vibe.find_adjustment(towards) {
            Some(adjustment) => adjustment,
            None => {
                let adjustment = ReputationAdjustment::new_values(towards, 0.0);
                vibe.adjustments.borrow_mut().insert(0, adjustment.clone());
                adjustment
            }
        };

        let mut affiliation = ReputationGroupId::default();
        ReputationVibe::get_affiliation(from, &mut affiliation, false);
        adjustment
            .offset
            .set(attitude - Reputation::group_feelings_towards(towards, affiliation));
        Reputation::revise();
        true
    }
}
