use crate::GameRandom;
use crate::common::BaseId;
use crate::common::ClientId;
use crate::common::ReputationGroupId;
use crate::common::StringId;
use crate::common::SystemId;
use crate::common::WeightedVector;
use crate::content::BonusLoot;
use crate::content::ContentData;
use crate::content::ContentModule;
use crate::content::CountedReference;
use crate::content::CriticalLoot;
use crate::content::Difficulty;
use crate::content::KillableSolar;
use crate::content::SolarFormation;
use crate::content::VignetteZoneTypes;
use crate::content::comms::GcsLine;
use crate::content::comms::GcsSequence;
use crate::content::encounters::BattleEncounterDescription;
use crate::content::encounters::EncounterCommLine;
use crate::content::encounters::EncounterCondition;
use crate::content::encounters::EncounterDescription;
use crate::content::encounters::EncounterObjective;
use crate::content::encounters::EncounterObjectiveFields;
use crate::content::encounters::EncounterObjectiveKind;
use crate::content::encounters::EncounterObjectsObjective;
use crate::content::encounters::EncounterRuleTable;
use crate::content::encounters::EncounterText;
use crate::content::encounters::IEncounterTextParameters;
use crate::content::random_missions::FactionProperties;
use crate::content::random_missions::MissionBoard;
use crate::content::random_missions::VignetteGenerator;
use crate::content::random_missions::VignetteGeneratorBase;
use crate::content::random_missions::VignetteNode;
use crate::content::random_missions::VignetteObjectiveTexts;
use crate::content::random_missions::VignetteParameters;
use crate::content::random_missions::VignetteRange;
use crate::content::random_missions::VignetteRangeList;
use crate::content::random_missions::VignetteStage;
use crate::content::random_missions::VignetteStageBase;
use crate::content::random_missions::VignetteTables;
use crate::content::random_missions::VignetteTreePath;
use crate::content::systems::SystemInfo;
use crate::server::GameApi;
use liberty_files::ini::IniReader;
use liberty_platform::FloatConversion;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::cmp::Ordering;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct VignetteDecisionTree {
    pub this: Weak<Self>,
    pub base: VignetteGeneratorBase,
    pub built: Cell<bool>,
    pub root: Cell<u32>,
    pub leaves: RefCell<Vec<u32>>,
    pub nodes: RefCell<BTreeMap<u32, Rc<VignetteNode>>>,
}

impl VignetteDecisionTree {
    pub const OFFER_FRAME_STRING_ID: StringId = StringId(327681);
    pub fn new() -> Rc<Self> {
        let tree = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: VignetteGeneratorBase::new(),
            built: Cell::new(false),
            root: Cell::new(u32::MAX),
            leaves: RefCell::new(Vec::new()),
            nodes: RefCell::new(BTreeMap::new()),
        });
        let generator: Rc<dyn VignetteGenerator> = tree.clone();
        *ContentModule::current().vignette_generator.borrow_mut() = Some(generator);
        let mut ini = IniReader::new();
        if ContentData::open_ini(Some("RandomMissions\\NpcRankToDiff.ini"), &mut ini) {
            VignetteTables::load_rank_difficulties(&mut ini);
            ini.close();
        }
        if ContentData::open_ini(Some("RandomMissions\\Diff2Money.ini"), &mut ini) {
            Self::read_difficulty_to_money(&mut ini);
            ini.close();
        }
        if ContentData::open_ini(Some("RandomMissions\\RMLootInfo.ini"), &mut ini) {
            BonusLoot::read(&mut ini);
            ini.close();
        }
        if ContentData::open_ini(Some("RandomMissions\\SolarFormations.ini"), &mut ini) {
            SolarFormation::read_all(&mut ini);
            ini.close();
        }
        if ContentData::open_ini(Some("RandomMissions\\KillableSolars.ini"), &mut ini) {
            KillableSolar::read_all(&mut ini);
            ini.close();
        }
        if ContentData::open_ini(Some("RandomMissions\\VignetteCriticalLoot.ini"), &mut ini) {
            CriticalLoot::read(&mut ini);
            ini.close();
        }
        if ContentData::open_ini(Some("RandomMissions\\VignetteParams.ini"), &mut ini) {
            tree.load(&mut ini);
            ini.close();
        }
        tree
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn load(&self, ini: &mut IniReader) {
        while ini.read_header() {
            let node = VignetteNode::new();
            if ini.is_header("DecisionNode")
                || ini.is_header("DocumentationNode")
                || ini.is_header("DataNode")
            {
                node.read(ini);
            }
            self.nodes.borrow_mut().entry(node.id.get()).or_insert(node);
        }
        self.build();
    }
    pub fn pick_leaf(&self, parameters: &Rc<VignetteParameters>) -> u32 {
        let found: Rc<WeightedVector<u32>> = WeightedVector::new();
        let leaves = self.leaves.borrow().clone();
        for id in leaves {
            let node = self.node(id);
            if node.fits(parameters) {
                found
                    .base
                    .borrow_mut()
                    .push((node.id.get(), node.data.weight.get()));
            }
        }
        let pick = found.pick();
        if pick != -1 {
            found.base.borrow()[pick as usize].0
        } else {
            u32::MAX
        }
    }
    pub fn find_paths(
        &self,
        paths: &mut Vec<Rc<VignetteTreePath>>,
        steps_below: &mut Vec<bool>,
        id: u32,
        range: VignetteRange,
        group: ReputationGroupId,
    ) {
        let node = self.node(id);
        if node.parents.borrow().is_empty() {
            let steps = VignetteTreePath::new();
            paths.push(steps.clone());
            steps.base.borrow_mut().extend(steps_below.iter().copied());
            return;
        }
        let parents = node.parents.borrow().clone();
        for parent_id in parents {
            let parent = self.node(parent_id);
            let first = parent.children.borrow()[0] == id;
            if parent.ranges.overlaps(range)
                && (parent.data.offer_groups.base.borrow().is_empty()
                    || parent.data.offer_groups.contains(&group))
            {
                let difficulty = parent.data.difficulty.get();
                let mut above = VignetteRange::new();
                above.low = range.low - difficulty.high;
                above.high = range.high - difficulty.low;
                steps_below.insert(0, first);
                self.find_paths(paths, steps_below, parent.id.get(), above, group);
                steps_below.remove(0);
            }
        }
    }
    pub fn pick_path(&self, paths: &[Rc<VignetteTreePath>]) -> Option<Rc<VignetteTreePath>> {
        let chances: Rc<WeightedVector<Option<Rc<VignetteTreePath>>>> = WeightedVector::new();
        for path in paths {
            let mut chance: f32 = 1.0;
            let mut id = self.root.get();
            let steps = path.base.borrow().clone();
            for first in steps {
                let node = self.node(id);
                chance *= if first {
                    node.get_first_chance()
                } else {
                    1.0 - node.get_first_chance()
                };
                id = Self::step_child(&node, first);
            }
            chances.base.borrow_mut().push((Some(path.clone()), chance));
        }
        let pick = chances.pick();
        if pick != -1 {
            chances.base.borrow()[pick as usize].0.clone()
        } else {
            None
        }
    }
    pub fn find_path(
        &self,
        path: &Rc<VignetteTreePath>,
        leaf: u32,
        difficulty: f32,
        group: ReputationGroupId,
    ) -> bool {
        let mut paths = Vec::new();
        let mut steps = Vec::new();
        self.find_paths(
            &mut paths,
            &mut steps,
            leaf,
            VignetteRange::new_low_high(difficulty, difficulty),
            group,
        );
        let Some(picked) = self.pick_path(&paths) else {
            return false;
        };
        path.copy_from(&picked);
        true
    }
    pub fn disable(&self, children: &[u32]) {
        for id in children {
            let child = self.node(*id);
            if child.implemented.get() {
                child.implemented.set(false);
                let grandchildren = child.children.borrow().clone();
                self.disable(&grandchildren);
            }
        }
    }
    pub fn add_ranges(&self, id: u32) {
        let node = self.node(id);
        if node.ranges.ranges.borrow().is_empty() {
            node.ranges.add_range(node.data.difficulty.get());
        }
        let children = node.children.borrow().clone();
        for child_id in children {
            let child = self.node(child_id);
            let child_ranges = VignetteRangeList::duplicate(&node.ranges);
            child_ranges.shift(child.data.difficulty.get());
            child.ranges.add(&child_ranges);
            self.add_ranges(child.id.get());
        }
    }
    pub fn build(&self) {
        if self.built.get() {
            return;
        }
        let nodes: Vec<Rc<VignetteNode>> = self.nodes.borrow().values().cloned().collect();
        for node in nodes.iter() {
            let children = node.children.borrow().clone();
            for child in children {
                let linked = self
                    .nodes
                    .borrow_mut()
                    .entry(child)
                    .or_insert_with(VignetteNode::new)
                    .clone();
                linked.parents.borrow_mut().push(node.id.get());
            }
        }
        if let Some(first) = self.nodes.borrow().keys().next() {
            self.root.set(*first);
        }
        loop {
            let root = self.node(self.root.get());
            let Some(parent) = root.parents.borrow().first().copied() else {
                break;
            };
            self.root.set(parent);
        }
        let nodes: Vec<Rc<VignetteNode>> = self.nodes.borrow().values().cloned().collect();
        for node in nodes.iter() {
            if !node.implemented.get() {
                let children = node.children.borrow().clone();
                self.disable(&children);
            }
        }
        for node in nodes.iter() {
            if node.implemented.get() && node.children.borrow().is_empty() {
                self.leaves.borrow_mut().push(node.id.get());
            }
        }
        self.add_ranges(self.root.get());
        self.built.set(true);
    }
    pub fn add_rules(
        &self,
        parameters: &Rc<VignetteParameters>,
        description: &Rc<CountedReference<dyn EncounterDescription>>,
        objectives: &Rc<VignetteObjectiveTexts>,
    ) {
        let battle = (description.required() as Rc<dyn Any>)
            .downcast::<BattleEncounterDescription>()
            .unwrap_or_else(|_| panic!("Specified cast is not valid."));
        let texts: Vec<(EncounterObjectiveKind, Rc<dyn EncounterText>)> = objectives
            .base
            .borrow()
            .iter()
            .map(|(key, value)| (*key, value.clone()))
            .collect();
        for (key, value) in texts {
            let rule: Rc<dyn EncounterObjective> = if key
                == EncounterObjectiveKind::GuideToPreBattle
                || key == EncounterObjectiveKind::GuideToMainBattle
                || key == EncounterObjectiveKind::GuideToMainFromPre
            {
                let objective = EncounterObjectiveFields::new_text_rc(&value);
                objective.set_target(
                    parameters.system.get(),
                    EncounterObjectiveFields::MARKER_VALUE,
                    parameters.position.get(),
                );
                objective
            } else {
                EncounterObjectsObjective::new(&value)
            };
            let table: Option<Rc<EncounterRuleTable>> = match key {
                EncounterObjectiveKind::GuideToPreBattle
                | EncounterObjectiveKind::GuideToMainBattle
                | EncounterObjectiveKind::ReturnToBattle
                | EncounterObjectiveKind::DestroyLoot
                | EncounterObjectiveKind::TractorLoot
                | EncounterObjectiveKind::ReturnLoot
                | EncounterObjectiveKind::JettisonLoot => {
                    Some(battle.spawner.encounter_spawner_base().table.clone())
                }
                EncounterObjectiveKind::KillBigSolar | EncounterObjectiveKind::KillOtherSolars => {
                    Some(battle.main_solars.base.table.clone())
                }
                EncounterObjectiveKind::GuideToMainFromPre
                | EncounterObjectiveKind::PreBattleKillShips
                | EncounterObjectiveKind::PreBattleKillBigShips
                | EncounterObjectiveKind::PreBattleDontKillShips => {
                    Some(battle.pre_battle.base.base.table.clone())
                }
                EncounterObjectiveKind::MainBattleKillShips
                | EncounterObjectiveKind::MainBattleKillBigShips
                | EncounterObjectiveKind::MainBattleDontKillShips => Some(
                    battle
                        .main_battle
                        .battle_ship_spawner_base()
                        .base
                        .table
                        .clone(),
                ),
                _ => None,
            };
            let Some(table) = table else {
                rule.delete();
                continue;
            };
            let r#type = match key {
                EncounterObjectiveKind::PreBattleKillShips
                | EncounterObjectiveKind::MainBattleKillShips => EncounterObjectiveKind::KillShips,
                EncounterObjectiveKind::PreBattleKillBigShips
                | EncounterObjectiveKind::MainBattleKillBigShips => {
                    EncounterObjectiveKind::KillBigShips
                }
                EncounterObjectiveKind::PreBattleDontKillShips
                | EncounterObjectiveKind::MainBattleDontKillShips => {
                    EncounterObjectiveKind::DontKillShips
                }
                other => other,
            };
            table.base.borrow_mut().entry(r#type).or_insert(Some(rule));
        }
    }
    pub fn add_texts(
        &self,
        parameters: &Rc<VignetteParameters>,
        path: &Rc<VignetteTreePath>,
        description: &Rc<CountedReference<dyn EncounterDescription>>,
    ) {
        let encounter = description.required();
        let title = encounter.encounter_description_base().title.clone();
        let offer_properties = FactionProperties::find(parameters.offer_group.get());
        let enemy_properties = FactionProperties::find(parameters.enemy_group.get());
        let offer_singular = offer_properties
            .as_ref()
            .is_some_and(|properties| properties.singular.get());
        let enemy_singular = enemy_properties
            .as_ref()
            .is_some_and(|properties| properties.singular.get());
        let mut node = self.node(self.root.get());
        let objectives = VignetteObjectiveTexts::new();
        title.begin_mad_lib(Self::OFFER_FRAME_STRING_ID);
        let text_parameters: Rc<dyn IEncounterTextParameters> = encounter.clone();
        let mut step = 0usize;
        loop {
            let texts: Vec<(EncounterObjectiveKind, Rc<dyn EncounterText>)> = node
                .data
                .objective_texts
                .base
                .borrow()
                .iter()
                .map(|(key, value)| (*key, value.clone()))
                .collect();
            for (key, value) in texts {
                objectives.for_type(key).copy_from(&value);
            }
            let offer_texts = node.data.offer_texts.borrow().clone();
            if !offer_texts.is_empty() {
                let text = offer_texts[GameRandom::element_index(&offer_texts) as usize].clone();
                if !text.append_mode.get() {
                    title.clear();
                    title.begin_mad_lib(Self::OFFER_FRAME_STRING_ID);
                }
                text.append(offer_singular, enemy_singular, &title, &text_parameters);
            }
            if !node.data.reward_text.is_empty() {
                encounter
                    .encounter_description_base()
                    .reward_text
                    .copy_from(&node.data.reward_text);
            }
            if !node.data.failure_text.is_empty() {
                encounter
                    .encounter_description_base()
                    .failure_text
                    .copy_from(&node.data.failure_text);
            }
            if node.children.borrow().is_empty() {
                break;
            }
            let first = path.base.borrow()[step];
            node = self.node(Self::step_child(&node, first));
            step += 1;
        }
        self.add_rules(parameters, description, &objectives);
    }
    pub fn add_comms(&self, path: &Rc<VignetteTreePath>, battle: &Rc<BattleEncounterDescription>) {
        let mut node = self.node(self.root.get());
        let mut step = 0usize;
        loop {
            let lines = node.data.comm_sequence.borrow().clone();
            for line in lines {
                let condition = EncounterCondition::new();
                battle
                    .spawner
                    .encounter_spawner_base()
                    .conditions
                    .borrow_mut()
                    .push(condition.clone());
                condition.event.set(line.event.get());
                condition.delay.set(GameRandom::between(
                    line.min_delay.get(),
                    line.max_delay.get(),
                ));
                let texts = line.lines.borrow().clone();
                for (speaker, text) in texts {
                    let comm = EncounterCommLine::new();
                    comm.audience.set(line.audience.get());
                    comm.speaker.set(speaker);
                    *comm.line.borrow_mut() = text;
                    let comm: Rc<dyn GcsLine> = comm;
                    condition.gcs_sequence_base().lines.borrow_mut().push(comm);
                }
            }
            if node.children.borrow().is_empty() {
                break;
            }
            let first = path.base.borrow()[step];
            node = self.node(Self::step_child(&node, first));
            step += 1;
        }
    }
    pub fn make_encounter(
        &self,
        path: &Rc<VignetteTreePath>,
        parameters: &Rc<VignetteParameters>,
        description: &Rc<CountedReference<dyn EncounterDescription>>,
    ) -> bool {
        let system = SystemInfo::get(parameters.system.get());
        let zone = system
            .as_ref()
            .and_then(|system| system.find_zone(parameters.zone.get()));
        let Some(zone) = zone else {
            return false;
        };
        let mut stage: Rc<dyn VignetteStage> = VignetteStageBase::new_rc();
        let zone_type = zone.r#type.get();
        let mut node = self.node(self.root.get());
        let steps = path.base.borrow().clone();
        for first in steps {
            if (zone_type & node.data.zone_types.get()) == VignetteZoneTypes::None {
                stage.delete();
                return false;
            }
            if stage.select(&node, first) && stage.decided() {
                let next = stage.next();
                stage.delete();
                stage = next;
            }
            node = self.node(Self::step_child(&node, first));
        }
        let succeeded = stage.create(parameters, description);
        stage.delete();
        if !succeeded || description.object.borrow().is_none() {
            return false;
        }
        let required = description.required();
        let base = required.encounter_description_base();
        *base.system.borrow_mut() = SystemInfo::get(parameters.system.get());
        base.offer_group.set(parameters.offer_group.get());
        base.enemy_group.set(parameters.enemy_group.get());
        base.level
            .set(Self::difficulty_level(parameters.difficulty.get()));
        base.reward.set(parameters.reward.get());
        base.reputation_hit.set(parameters.reputation_hit.get());
        base.reputation_reward
            .set(parameters.reputation_reward.get());
        base.offer_base.set(parameters.offer_base.get());
        let offer_properties = FactionProperties::find(parameters.offer_group.get());
        base.mc_costume
            .set(offer_properties.map_or(0, |properties| properties.mc_costume.get()));
        let mut voice = base.voice.get();
        GameApi::get_voice_id(&mut voice, Some("mc_leg_m01"));
        base.voice.set(voice);
        self.add_texts(parameters, path, description);
        if let Ok(battle) =
            (description.required() as Rc<dyn Any>).downcast::<BattleEncounterDescription>()
        {
            self.add_comms(path, &battle);
        }
        true
    }
    pub fn difficulty_level(difficulty: f32) -> f32 {
        let value = difficulty as f64;
        let mut level = if value < 0.900376 {
            (15.193 * value * value * value - 28.236 * value * value + 28.682 * value - 1.0113)
                as f32
        } else {
            (value.ln() * 6.3693 + 13.668) as f32
        };
        if level < 0.0 {
            level = 0.0;
        }
        let rounded = FloatConversion::double_to_int((level as f64 + 0.5).floor()) as f32;
        if 1.0 < rounded { rounded } else { 1.0 }
    }
    pub fn read_difficulty_to_money(ini: &mut IniReader) {
        while ini.read_header() {
            if !ini.is_header("Diff2Money") {
                continue;
            }
            while ini.read_value() {
                if ini.is_value("Diff2Money") {
                    let difficulty = ini.get_float(0);
                    let money = ini.get_int(1);
                    ContentModule::current().difficulty_money_try_add(difficulty, money);
                }
            }
        }
    }
    fn node(&self, id: u32) -> Rc<VignetteNode> {
        self.nodes
            .borrow()
            .get(&id)
            .cloned()
            .unwrap_or_else(|| panic!("The given key '{}' was not present in the dictionary.", id))
    }
    pub fn step_child(node: &Rc<VignetteNode>, first: bool) -> u32 {
        if first {
            node.children.borrow()[0]
        } else {
            node.children.borrow()[1]
        }
    }
}

impl VignetteGenerator for VignetteDecisionTree {
    fn vignette_generator_base(&self) -> &VignetteGeneratorBase {
        &self.base
    }
    fn vignette_generator_rc(&self) -> Rc<dyn VignetteGenerator> {
        self.rc()
    }
    fn create(
        &self,
        parameters: &Rc<VignetteParameters>,
        description: &Rc<CountedReference<dyn EncounterDescription>>,
        path: &Rc<VignetteTreePath>,
    ) -> bool {
        MissionBoard::load_pending_system(parameters.system.get());
        description.release();
        let position = parameters.position.get();
        if parameters.offer_group.get() == ReputationGroupId::none()
            || parameters.enemy_group.get() == ReputationGroupId::none()
            || parameters.reward.get() <= 0
            || parameters
                .reputation_reward
                .get()
                .partial_cmp(&0.0)
                .is_none_or(Ordering::is_le)
            || parameters
                .reputation_hit
                .get()
                .partial_cmp(&0.0)
                .is_none_or(Ordering::is_ge)
            || parameters.offer_base.get() == BaseId::none()
            || parameters
                .difficulty
                .get()
                .partial_cmp(&Difficulty::MINIMUM)
                .is_none_or(Ordering::is_lt)
            || parameters
                .difficulty
                .get()
                .partial_cmp(&Difficulty::MAXIMUM)
                .is_none_or(Ordering::is_gt)
            || parameters.zone.get() == 0
            || position.x * position.x + position.y * position.y + position.z * position.z == 0.0
            || parameters.player.get() == ClientId::none()
            || parameters.system.get() == SystemId::none()
        {
            return false;
        }
        let leaf = self.pick_leaf(parameters);
        if leaf == u32::MAX
            || !self.find_path(
                path,
                leaf,
                parameters.difficulty.get(),
                parameters.offer_group.get(),
            )
        {
            return false;
        }
        self.make_encounter(path, parameters, description)
    }
}
