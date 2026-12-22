use crate::common::ArchetypeNameValue;
use crate::common::IdString;
use crate::common::ReputationGroupId;
use crate::content::ContentModule;
use crate::content::VectorSet;
use crate::content::encounters::EncounterObjectiveKind;
use crate::content::random_missions::VignetteNodeData;
use crate::content::random_missions::VignetteParameters;
use crate::content::random_missions::VignetteRangeList;
use crate::server::Reputations;
use crate::server::ReputationsEnumerator;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static VIGNETTE_NODE_OBJECTIVE_NAMES: RefCell<Vec<Rc<ArchetypeNameValue<EncounterObjectiveKind>>>> = RefCell::new(VignetteNode::initial_objective_names());
}

pub struct VignetteNode {
    pub this: Weak<Self>,
    pub nickname: Cell<IdString>,
    pub id: Cell<u32>,
    pub parents: RefCell<Vec<u32>>,
    pub children: RefCell<Vec<u32>>,
    pub implemented: Cell<bool>,
    pub ranges: Rc<VignetteRangeList>,
    pub data: Rc<VignetteNodeData>,
}

impl VignetteNode {
    fn initial_objective_names() -> Vec<Rc<ArchetypeNameValue<EncounterObjectiveKind>>> {
        vec![
            ArchetypeNameValue::new_value(
                Some("guide_to_main_battle"),
                EncounterObjectiveKind::GuideToMainBattle,
            ),
            ArchetypeNameValue::new_value(
                Some("guide_to_pre_battle"),
                EncounterObjectiveKind::GuideToPreBattle,
            ),
            ArchetypeNameValue::new_value(
                Some("guide_to_main_from_pre"),
                EncounterObjectiveKind::GuideToMainFromPre,
            ),
            ArchetypeNameValue::new_value(
                Some("kill_big_solar"),
                EncounterObjectiveKind::KillBigSolar,
            ),
            ArchetypeNameValue::new_value(
                Some("kill_other_solars"),
                EncounterObjectiveKind::KillOtherSolars,
            ),
            ArchetypeNameValue::new_value(
                Some("pb_kill_ships"),
                EncounterObjectiveKind::PreBattleKillShips,
            ),
            ArchetypeNameValue::new_value(
                Some("pb_kill_big_ships"),
                EncounterObjectiveKind::PreBattleKillBigShips,
            ),
            ArchetypeNameValue::new_value(
                Some("pb_dont_kill_ships"),
                EncounterObjectiveKind::PreBattleDontKillShips,
            ),
            ArchetypeNameValue::new_value(
                Some("mb_kill_ships"),
                EncounterObjectiveKind::MainBattleKillShips,
            ),
            ArchetypeNameValue::new_value(
                Some("mb_kill_big_ships"),
                EncounterObjectiveKind::MainBattleKillBigShips,
            ),
            ArchetypeNameValue::new_value(
                Some("mb_dont_kill_ships"),
                EncounterObjectiveKind::MainBattleDontKillShips,
            ),
            ArchetypeNameValue::new_value(
                Some("return_to_battle"),
                EncounterObjectiveKind::ReturnToBattle,
            ),
            ArchetypeNameValue::new_value(
                Some("destroy_loot"),
                EncounterObjectiveKind::DestroyLoot,
            ),
            ArchetypeNameValue::new_value(
                Some("tractor_loot"),
                EncounterObjectiveKind::TractorLoot,
            ),
            ArchetypeNameValue::new_value(Some("return_loot"), EncounterObjectiveKind::ReturnLoot),
            ArchetypeNameValue::new_value(
                Some("jettison_loot"),
                EncounterObjectiveKind::JettisonLoot,
            ),
        ]
    }
    pub fn with_objective_names<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<ArchetypeNameValue<EncounterObjectiveKind>>>>) -> R,
    ) -> R {
        VIGNETTE_NODE_OBJECTIVE_NAMES.with(f)
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            nickname: Cell::new(IdString::new()),
            id: Cell::new(u32::MAX),
            parents: RefCell::new(Vec::new()),
            children: RefCell::new(Vec::new()),
            implemented: Cell::new(true),
            ranges: VignetteRangeList::new(),
            data: VignetteNodeData::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_first_chance(&self) -> f32 {
        1.0 / self.children.borrow().len() as i32 as f32
    }
    pub fn fits(&self, parameters: &Rc<VignetteParameters>) -> bool {
        self.data
            .offer_groups
            .contains(&parameters.offer_group.get())
            && self
                .data
                .hostile_groups
                .contains(&parameters.enemy_group.get())
            && self.ranges.contains(parameters.difficulty.get())
    }
    pub fn read_value(&self, ini: &mut IniReader) -> bool {
        if ini.is_value("node_id") {
            self.id.set(ini.get_int(0) as u32);
        } else if ini.is_value("child_node") {
            self.children.borrow_mut().push(ini.get_int(0) as u32);
        } else if ini.is_value("implemented") {
            self.implemented.set(ini.get_bool(0));
        } else if ini.is_value("nickname") || ini.is_value("documentation") {
            self.nickname.set(IdString::new_name(Some(&ini.value())));
        } else {
            return false;
        }
        true
    }
    pub fn read(&self, ini: &mut IniReader) {
        while ini.read_value() {
            if !self.read_value(ini) {
                self.data.read_value(ini);
            }
        }
        if self.data.weight.get() == 0.0 {
            self.data.weight.set(1.0);
        }
    }
    pub fn get_all_reputation_groups() -> Rc<VectorSet<ReputationGroupId>> {
        let module = ContentModule::current();
        if !module.all_reputation_groups_enumerated.get() {
            let enumerator: Rc<dyn ReputationsEnumerator> = module.all_reputation_groups.clone();
            Reputations::enumerate_groups(&enumerator);
            module.all_reputation_groups_enumerated.set(true);
        }
        module.all_reputation_groups.groups.clone()
    }
    pub fn read_vignette_groups(ini: &mut IniReader, groups: &Rc<VectorSet<ReputationGroupId>>) {
        if eq_ignore_case(&ini.get_string(0), "all") {
            let all = Self::get_all_reputation_groups().base.borrow().clone();
            let mut base = groups.base.borrow_mut();
            base.clear();
            base.extend(all);
            return;
        }
        let mut value_index: u32 = 0;
        while !ini.is_empty(value_index) {
            let mut group = ReputationGroupId::default();
            Reputations::get_reputation_group(&mut group, Some(&ini.get_string(value_index)));
            groups.add_unique(&group);
            value_index += 1;
        }
    }
}
