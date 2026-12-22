use crate::LinkedList;
use crate::common::ArchetypeId;
use crate::common::BaseId;
use crate::common::ClientId;
use crate::common::MessageRouter;
use crate::common::ObjectId;
use crate::common::ReputationGroupId;
use crate::common::SystemId;
use crate::content::BasePop;
use crate::content::BaseVisit;
use crate::content::ContentObject;
use crate::content::Dialog;
use crate::content::DockActivation;
use crate::content::DockReservation;
use crate::content::Formation;
use crate::content::GameSupport;
use crate::content::GenericMission;
use crate::content::KillableSolar;
use crate::content::LockedGate;
use crate::content::LootProperties;
use crate::content::MissionKind;
use crate::content::NpcCharacter;
use crate::content::NpcShip;
use crate::content::NpcShipArchetype;
use crate::content::NpcShipInfo;
use crate::content::PhantomLoot;
use crate::content::ScriptSegment;
use crate::content::SolarFormation;
use crate::content::SpacePop;
use crate::content::SpacePopEncounterZone;
use crate::content::Story;
use crate::content::StoryLauncher;
use crate::content::VectorSet;
use crate::content::VoiceInfo;
use crate::content::WeightedBonusLoot;
use crate::content::bases::BaseInfo;
use crate::content::bases::BaseSupport;
use crate::content::bases::NewsItem;
use crate::content::comms::GcsEventKind;
use crate::content::comms::GcsHandler;
use crate::content::comms::GcsHandlerKind;
use crate::content::comms::GcsHandlerList;
use crate::content::comms::GcsHistoryEntry;
use crate::content::comms::GcsManager;
use crate::content::content_object_delete;
use crate::content::missions::Mission01a;
use crate::content::missions::Mission01b;
use crate::content::missions::Mission02;
use crate::content::missions::Mission03;
use crate::content::missions::Mission04;
use crate::content::missions::Mission05;
use crate::content::missions::Mission06;
use crate::content::missions::Mission07;
use crate::content::missions::Mission08;
use crate::content::missions::Mission09;
use crate::content::missions::Mission10;
use crate::content::missions::Mission11;
use crate::content::missions::Mission12;
use crate::content::missions::Mission13;
use crate::content::personalities::PilotRecord;
use crate::content::players::ContentPlayer;
use crate::content::players::ToughnessPoint;
use crate::content::random_missions::DestroyMission;
use crate::content::random_missions::FactionEmpathy;
use crate::content::random_missions::FactionNames;
use crate::content::random_missions::FactionProperties;
use crate::content::random_missions::RankDifficulty;
use crate::content::random_missions::ReputationGroupEnumerator;
use crate::content::random_missions::VignetteCriticalLoot;
use crate::content::random_missions::VignetteDecisionTree;
use crate::content::random_missions::VignetteGenerator;
use crate::content::space::NpcShipEvents;
use crate::content::space::SpaceSupport;
use crate::content::space::SpaceSupportReputationObject;
use crate::content::space::VoiceLineLength;
use crate::content::systems::SystemInfo;
use crate::server::ControllersCreateParameters;
use crate::server::ShipAiPersonalityBuzzHeadTowardUse;
use crate::server::ShipAiPersonalityBuzzPassByUse;
use crate::server::ShipAiPersonalityCountermeasureUse;
use crate::server::ShipAiPersonalityDamageReactionSettings;
use crate::server::ShipAiPersonalityEngineKillUse;
use crate::server::ShipAiPersonalityEvadeBreakUse;
use crate::server::ShipAiPersonalityEvadeDodgeUse;
use crate::server::ShipAiPersonalityFormationUse;
use crate::server::ShipAiPersonalityGunUse;
use crate::server::ShipAiPersonalityJobSettings;
use crate::server::ShipAiPersonalityMineUse;
use crate::server::ShipAiPersonalityMissileReactionSettings;
use crate::server::ShipAiPersonalityMissileUse;
use crate::server::ShipAiPersonalityRepairUse;
use crate::server::ShipAiPersonalityStrafeUse;
use crate::server::ShipAiPersonalityTrailUse;
use indexmap::IndexMap;
use indexmap::IndexSet;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::cmp::Ordering;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static CONTENT_MODULE_CURRENT: RefCell<Option<Rc<ContentModule>>> = RefCell::new(Default::default());
}

pub struct ContentModule {
    pub this: Weak<Self>,
    pub base_pop: RefCell<Option<Rc<BasePop>>>,
    pub base_visits: RefCell<IndexMap<ClientId, Rc<BaseVisit>>>,
    pub base_infos: RefCell<BTreeMap<BaseId, Rc<BaseInfo>>>,
    pub generic_scripts: RefCell<Vec<Vec<Vec<Vec<String>>>>>,
    pub gcs_exclusions: RefCell<BTreeMap<u32, Vec<String>>>,
    pub news: RefCell<Vec<Rc<NewsItem>>>,
    pub bonus_loot: RefCell<BTreeMap<ReputationGroupId, Vec<WeightedBonusLoot>>>,
    pub bonus_loot_chance: Cell<f32>,
    pub vignette_generator: RefCell<Option<Rc<dyn VignetteGenerator>>>,
    pub difficulty_money: RefCell<Vec<(f32, i32)>>,
    pub rank_difficulty: RefCell<BTreeMap<i32, Vec<f32>>>,
    pub gcs_handlers_by_kind: RefCell<IndexMap<GcsHandlerKind, Rc<dyn GcsHandler>>>,
    pub gcs_enabled: Cell<bool>,
    pub gcs_default_interval: Cell<f64>,
    pub gcs_history: RefCell<IndexMap<GcsEventKind, Vec<Rc<GcsHistoryEntry>>>>,
    pub gcs_intervals: RefCell<IndexMap<GcsEventKind, f32>>,
    pub gcs_chances: RefCell<IndexMap<GcsEventKind, f32>>,
    pub receiver_kinds: RefCell<IndexSet<GcsEventKind>>,
    pub sender_kinds: RefCell<IndexSet<GcsEventKind>>,
    pub gcs_handlers: Rc<GcsHandlerList>,
    pub dock_requests: LinkedList<Rc<DockReservation>>,
    pub dock_queue: LinkedList<Rc<DockReservation>>,
    pub behavior_ships: LinkedList<Option<Rc<NpcShip>>>,
    load_count: Cell<i32>,
    pub killable_solars: RefCell<BTreeMap<u32, Rc<KillableSolar>>>,
    pub critical_loots: RefCell<Vec<Rc<VignetteCriticalLoot>>>,
    pub last_ship_group_id: Cell<i32>,
    pub battle_return_time: Cell<f32>,
    pub formations: RefCell<BTreeMap<u32, Rc<Formation>>>,
    pub game_time: Cell<f64>,
    pub serial_number: Cell<u32>,
    pub gcs_manager: Rc<GcsManager>,
    pub message_router: RefCell<Option<Rc<dyn MessageRouter>>>,
    pub space_support_id: Cell<u32>,
    pub space_pop_controller: Cell<u32>,
    pub attack_clamp: Cell<bool>,
    pub scan_clamp: Cell<bool>,
    pub dialogs: RefCell<IndexMap<u32, Rc<Dialog>>>,
    pub players: RefCell<BTreeMap<ClientId, Rc<ContentPlayer>>>,
    pub loot_properties: RefCell<Vec<Rc<LootProperties>>>,
    pub phantom_loot: RefCell<Vec<Rc<PhantomLoot>>>,
    pub resend_objectives: Cell<bool>,
    pub next_scene_id: Cell<i32>,
    pub loaded_systems: RefCell<Vec<SystemId>>,
    pub first_visit_base: Cell<BaseId>,
    pub next_timer_id: Cell<u32>,
    pub npc_ship_archetypes: RefCell<BTreeMap<u32, Rc<NpcShipArchetype>>>,
    pub npc_characters: RefCell<BTreeMap<u32, Rc<dyn NpcCharacter>>>,
    pub pilots: RefCell<IndexMap<u32, Rc<PilotRecord>>>,
    pub evade_dodge_blocks: RefCell<IndexMap<u32, Rc<ShipAiPersonalityEvadeDodgeUse>>>,
    pub evade_break_blocks: RefCell<IndexMap<u32, Rc<ShipAiPersonalityEvadeBreakUse>>>,
    pub buzz_head_toward_blocks: RefCell<IndexMap<u32, Rc<ShipAiPersonalityBuzzHeadTowardUse>>>,
    pub buzz_pass_by_blocks: RefCell<IndexMap<u32, Rc<ShipAiPersonalityBuzzPassByUse>>>,
    pub trail_blocks: RefCell<IndexMap<u32, Rc<ShipAiPersonalityTrailUse>>>,
    pub strafe_blocks: RefCell<IndexMap<u32, Rc<ShipAiPersonalityStrafeUse>>>,
    pub engine_kill_blocks: RefCell<IndexMap<u32, Rc<ShipAiPersonalityEngineKillUse>>>,
    pub repair_blocks: RefCell<IndexMap<u32, Rc<ShipAiPersonalityRepairUse>>>,
    pub gun_blocks: RefCell<IndexMap<u32, Rc<ShipAiPersonalityGunUse>>>,
    pub mine_blocks: RefCell<IndexMap<u32, Rc<ShipAiPersonalityMineUse>>>,
    pub missile_blocks: RefCell<IndexMap<u32, Rc<ShipAiPersonalityMissileUse>>>,
    pub damage_reaction_blocks: RefCell<IndexMap<u32, Rc<ShipAiPersonalityDamageReactionSettings>>>,
    pub missile_reaction_blocks:
        RefCell<IndexMap<u32, Rc<ShipAiPersonalityMissileReactionSettings>>>,
    pub countermeasure_blocks: RefCell<IndexMap<u32, Rc<ShipAiPersonalityCountermeasureUse>>>,
    pub formation_blocks: RefCell<IndexMap<u32, Rc<ShipAiPersonalityFormationUse>>>,
    pub job_blocks: RefCell<IndexMap<u32, Rc<ShipAiPersonalityJobSettings>>>,
    pub toughness_scale: RefCell<Vec<ToughnessPoint>>,
    pub objective_zones: Rc<VectorSet<u32>>,
    pub empathy: RefCell<BTreeMap<ReputationGroupId, Rc<FactionEmpathy>>>,
    pub faction_properties: RefCell<IndexMap<ReputationGroupId, Rc<FactionProperties>>>,
    pub faction_names: RefCell<IndexMap<ReputationGroupId, Rc<FactionNames>>>,
    pub faction_groups: Rc<VectorSet<ReputationGroupId>>,
    pub rank_difficulties: RefCell<Vec<RankDifficulty>>,
    pub vignette_ship_count: Cell<i32>,
    pub vignette_solar_count: Cell<i32>,
    pub all_reputation_groups: Rc<ReputationGroupEnumerator>,
    pub all_reputation_groups_enumerated: Cell<bool>,
    pub reputation_objects: Vec<Rc<SpaceSupportReputationObject>>,
    pub ship_classes: RefCell<BTreeMap<u32, Rc<VectorSet<u32>>>>,
    pub ship_properties: RefCell<BTreeMap<ArchetypeId, Vec<u32>>>,
    pub ship_properties_read: Cell<bool>,
    pub solar_formations: RefCell<BTreeMap<u32, Rc<SolarFormation>>>,
    pub voice_lines: RefCell<Vec<VoiceLineLength>>,
    pub tradelane_attacks: Cell<bool>,
    pub forced_mission: Cell<Option<(MissionKind, i32)>>,
    pub random_pop: Cell<bool>,
    pub hostile_clamp_on: Cell<bool>,
    pub random_pop_solar_detection: Cell<bool>,
    pub encounter_zones: RefCell<Vec<Rc<SpacePopEncounterZone>>>,
    pub queued_npc_ships: RefCell<BTreeMap<ObjectId, LinkedList<Rc<NpcShipInfo>>>>,
    pub npc_ship_events: Rc<NpcShipEvents>,
    pub npc_locked_gates: Rc<VectorSet<ObjectId>>,
    pub locked_gates: RefCell<Vec<Rc<LockedGate>>>,
    pub dock_activations: RefCell<Vec<Rc<DockActivation>>>,
    pub pending_dock_activations: RefCell<Vec<Rc<DockActivation>>>,
    pub mission: Cell<u32>,
    pub system_paths_computed: Cell<bool>,
    pub systems: RefCell<BTreeMap<SystemId, Rc<SystemInfo>>>,
    pub shortest_paths: RefCell<BTreeMap<SystemId, BTreeMap<SystemId, Vec<SystemId>>>>,
    pub legal_paths: RefCell<BTreeMap<SystemId, BTreeMap<SystemId, Vec<SystemId>>>>,
    pub illegal_paths: RefCell<BTreeMap<SystemId, BTreeMap<SystemId, Vec<SystemId>>>>,
    pub voices: RefCell<Vec<Rc<VoiceInfo>>>,
}

impl ContentModule {
    fn with_static_current<R>(f: impl FnOnce(&RefCell<Option<Rc<ContentModule>>>) -> R) -> R {
        CONTENT_MODULE_CURRENT.with(f)
    }
    const FIRST_CONTENT_TIMER_ID: u32 = 6;
    fn new() -> Rc<Self> {
        let module = Self::new_fields();
        Self::with_static_current(|cell| *cell.borrow_mut() = Some(module.clone()));
        let _ = VignetteDecisionTree::new();
        module
    }
    fn new_fields() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base_pop: RefCell::new(None),
            base_visits: RefCell::new(IndexMap::new()),
            base_infos: RefCell::new(BTreeMap::new()),
            generic_scripts: RefCell::new(
                (0..ScriptSegment::Count.0)
                    .map(|_| {
                        (0..2)
                            .map(|_| (0..2).map(|_| Vec::new()).collect())
                            .collect()
                    })
                    .collect(),
            ),
            gcs_exclusions: RefCell::new(BTreeMap::new()),
            news: RefCell::new(Vec::new()),
            bonus_loot: RefCell::new(BTreeMap::new()),
            bonus_loot_chance: Cell::new(0.0),
            vignette_generator: RefCell::new(None),
            difficulty_money: RefCell::new(Vec::new()),
            rank_difficulty: RefCell::new(BTreeMap::new()),
            gcs_handlers_by_kind: RefCell::new(IndexMap::new()),
            gcs_enabled: Cell::new(true),
            gcs_default_interval: Cell::new(12.0),
            gcs_history: RefCell::new(IndexMap::new()),
            gcs_intervals: RefCell::new(IndexMap::new()),
            gcs_chances: RefCell::new(IndexMap::new()),
            receiver_kinds: RefCell::new(IndexSet::new()),
            sender_kinds: RefCell::new(IndexSet::new()),
            gcs_handlers: GcsHandlerList::new(),
            dock_requests: LinkedList::new(),
            dock_queue: LinkedList::new(),
            behavior_ships: LinkedList::new(),
            load_count: Cell::new(0),
            killable_solars: RefCell::new(BTreeMap::new()),
            critical_loots: RefCell::new(Vec::new()),
            last_ship_group_id: Cell::new(0),
            battle_return_time: Cell::new(30.0),
            formations: RefCell::new(BTreeMap::new()),
            game_time: Cell::new(0.0),
            serial_number: Cell::new(0),
            gcs_manager: GcsManager::new(),
            message_router: RefCell::new(None),
            space_support_id: Cell::new(0),
            space_pop_controller: Cell::new(0),
            attack_clamp: Cell::new(false),
            scan_clamp: Cell::new(false),
            dialogs: RefCell::new(IndexMap::new()),
            players: RefCell::new(BTreeMap::new()),
            loot_properties: RefCell::new(Vec::new()),
            phantom_loot: RefCell::new(Vec::new()),
            resend_objectives: Cell::new(true),
            next_scene_id: Cell::new(1),
            loaded_systems: RefCell::new(Vec::new()),
            first_visit_base: Cell::new(BaseId::default()),
            next_timer_id: Cell::new(Self::FIRST_CONTENT_TIMER_ID),
            npc_ship_archetypes: RefCell::new(BTreeMap::new()),
            npc_characters: RefCell::new(BTreeMap::new()),
            pilots: RefCell::new(IndexMap::new()),
            evade_dodge_blocks: RefCell::new(IndexMap::new()),
            evade_break_blocks: RefCell::new(IndexMap::new()),
            buzz_head_toward_blocks: RefCell::new(IndexMap::new()),
            buzz_pass_by_blocks: RefCell::new(IndexMap::new()),
            trail_blocks: RefCell::new(IndexMap::new()),
            strafe_blocks: RefCell::new(IndexMap::new()),
            engine_kill_blocks: RefCell::new(IndexMap::new()),
            repair_blocks: RefCell::new(IndexMap::new()),
            gun_blocks: RefCell::new(IndexMap::new()),
            mine_blocks: RefCell::new(IndexMap::new()),
            missile_blocks: RefCell::new(IndexMap::new()),
            damage_reaction_blocks: RefCell::new(IndexMap::new()),
            missile_reaction_blocks: RefCell::new(IndexMap::new()),
            countermeasure_blocks: RefCell::new(IndexMap::new()),
            formation_blocks: RefCell::new(IndexMap::new()),
            job_blocks: RefCell::new(IndexMap::new()),
            toughness_scale: RefCell::new(Vec::new()),
            objective_zones: VectorSet::new(),
            empathy: RefCell::new(BTreeMap::new()),
            faction_properties: RefCell::new(IndexMap::new()),
            faction_names: RefCell::new(IndexMap::new()),
            faction_groups: VectorSet::new(),
            rank_difficulties: RefCell::new(Vec::new()),
            vignette_ship_count: Cell::new(0),
            vignette_solar_count: Cell::new(0),
            all_reputation_groups: ReputationGroupEnumerator::new(),
            all_reputation_groups_enumerated: Cell::new(false),
            reputation_objects: (0..32)
                .map(|_| SpaceSupportReputationObject::new())
                .collect(),
            ship_classes: RefCell::new(BTreeMap::new()),
            ship_properties: RefCell::new(BTreeMap::new()),
            ship_properties_read: Cell::new(false),
            solar_formations: RefCell::new(BTreeMap::new()),
            voice_lines: RefCell::new(Vec::new()),
            tradelane_attacks: Cell::new(true),
            forced_mission: Cell::new(None),
            random_pop: Cell::new(true),
            hostile_clamp_on: Cell::new(true),
            random_pop_solar_detection: Cell::new(true),
            encounter_zones: RefCell::new(Vec::new()),
            queued_npc_ships: RefCell::new(BTreeMap::new()),
            npc_ship_events: NpcShipEvents::new(),
            npc_locked_gates: VectorSet::new(),
            locked_gates: RefCell::new(Vec::new()),
            dock_activations: RefCell::new(Vec::new()),
            pending_dock_activations: RefCell::new(Vec::new()),
            mission: Cell::new(0),
            system_paths_computed: Cell::new(false),
            systems: RefCell::new(BTreeMap::new()),
            shortest_paths: RefCell::new(BTreeMap::new()),
            legal_paths: RefCell::new(BTreeMap::new()),
            illegal_paths: RefCell::new(BTreeMap::new()),
            voices: RefCell::new(Vec::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn create_instance(
        id: u32,
        name: Option<&str>,
        parameters: Option<&Rc<dyn ControllersCreateParameters>>,
    ) -> Option<Rc<dyn ContentObject>> {
        let is = |other: &str| name.is_some_and(|name| eq_ignore_case(name, other));
        let required = || {
            parameters
                .cloned()
                .expect("The controller needs create parameters.")
        };
        if is(GameSupport::NAME) {
            return Some(GameSupport::new(id));
        }
        if is(SpaceSupport::NAME) {
            return Some(SpaceSupport::new(id));
        }
        if is(BaseSupport::NAME) {
            return Some(BaseSupport::new());
        }
        if is(DestroyMission::NAME) {
            return Some(DestroyMission::new(id, parameters));
        }
        if is(SpacePop::NAME) {
            return Some(SpacePop::new(id));
        }
        if is(BasePop::NAME) {
            return Some(BasePop::new(id));
        }
        if is(StoryLauncher::NAME) {
            return Some(StoryLauncher::new(id));
        }
        if is(Story::NAME) {
            return Some(Story::new(id, &required()));
        }
        if is(Mission01a::NAME) {
            return Some(Mission01a::new(id, parameters));
        }
        if is(Mission01b::NAME) {
            return Some(Mission01b::new(id, parameters));
        }
        if is(Mission02::NAME) {
            return Some(Mission02::new(id, parameters));
        }
        if is(Mission03::NAME) {
            return Some(Mission03::new(id, parameters));
        }
        if is(Mission04::NAME) {
            return Some(Mission04::new(id, parameters));
        }
        if is(Mission05::NAME) {
            return Some(Mission05::new(id, parameters));
        }
        if is(Mission06::NAME) {
            return Some(Mission06::new(id, parameters));
        }
        if is(Mission07::NAME) {
            return Some(Mission07::new(id, parameters));
        }
        if is(Mission08::NAME) {
            return Some(Mission08::new(id, parameters));
        }
        if is(Mission09::NAME) {
            return Some(Mission09::new(id, parameters));
        }
        if is(Mission10::NAME) {
            return Some(Mission10::new(id, parameters));
        }
        if is(Mission11::NAME) {
            return Some(Mission11::new(id, parameters));
        }
        if is(Mission12::NAME) {
            return Some(Mission12::new(id, parameters));
        }
        if is(Mission13::NAME) {
            return Some(Mission13::new(id, parameters));
        }
        if is(GenericMission::NAME) {
            return Some(GenericMission::new(id, &required()));
        }
        None
    }
    pub fn destroy_instance(instance: Option<&Rc<dyn ContentObject>>) {
        if let Some(instance) = instance {
            content_object_delete(instance.as_ref());
        }
    }
    pub fn current() -> Rc<ContentModule> {
        Self::with_static_current(|cell| cell.borrow().clone())
            .expect("The content module is not loaded.")
    }
    pub fn try_current() -> Option<Rc<ContentModule>> {
        Self::with_static_current(|cell| cell.borrow().clone())
    }
    pub fn is_loaded() -> bool {
        Self::with_static_current(|cell| cell.borrow().is_some())
    }
    pub fn load() -> Rc<ContentModule> {
        if !Self::is_loaded() {
            let _ = Self::new();
        }
        let current = Self::current();
        current.load_count.set(current.load_count.get() + 1);
        current
    }
    pub fn free(&self) {
        self.load_count.set(self.load_count.get() - 1);
        if self.load_count.get() == 0 {
            Self::with_static_current(|cell| *cell.borrow_mut() = None);
        }
    }
    pub fn required_message_router(&self) -> Rc<dyn MessageRouter> {
        self.message_router
            .borrow()
            .clone()
            .expect("The content module has no message router.")
    }
    pub fn space_pop_controller(&self) -> u32 {
        self.space_pop_controller.get()
    }
    pub fn next_timer_id() -> u32 {
        let current = ContentModule::current();
        let id = current.next_timer_id.get();
        current.next_timer_id.set(id.wrapping_add(1));
        id
    }
    pub fn story_mission(&self) -> u32 {
        self.mission.get()
    }
    pub fn compare_difficulty(first: f32, second: f32) -> Ordering {
        if first < second {
            Ordering::Less
        } else if first > second {
            Ordering::Greater
        } else if first == second {
            Ordering::Equal
        } else if first.is_nan() {
            if second.is_nan() {
                Ordering::Equal
            } else {
                Ordering::Less
            }
        } else {
            Ordering::Greater
        }
    }
    pub fn difficulty_money_try_add(&self, difficulty: f32, money: i32) -> bool {
        let mut list = self.difficulty_money.borrow_mut();
        match list.binary_search_by(|entry| Self::compare_difficulty(entry.0, difficulty)) {
            Ok(_) => false,
            Err(index) => {
                list.insert(index, (difficulty, money));
                true
            }
        }
    }
}
