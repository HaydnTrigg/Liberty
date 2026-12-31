use crate::GameRandom;
use crate::common::Gender;
use crate::common::NicknameId;
use crate::common::RandomPoints;
use crate::common::ZoneProperties;
use crate::content::CountedReference;
use crate::content::IReferenceCounted;
use crate::content::KillableSolar;
use crate::content::MissionKind;
use crate::content::NpcNameInfo;
use crate::content::NpcNames;
use crate::content::NpcReputationInfo;
use crate::content::SolarKind;
use crate::content::VectorSet;
use crate::content::encounters::BattleEncounterDescription;
use crate::content::encounters::BattleShipSpawner;
use crate::content::encounters::EncounterDescription;
use crate::content::encounters::EncounterKind;
use crate::content::encounters::MainBattleSolarSpawner;
use crate::content::encounters::PreBattleEnd;
use crate::content::encounters::PreBattleSpawner;
use crate::content::encounters::ShipGroupSpawnKind;
use crate::content::random_missions::FactionNames;
use crate::content::random_missions::SolarTargets;
use crate::content::random_missions::VignetteDecision;
use crate::content::random_missions::VignetteNode;
use crate::content::random_missions::VignetteParameters;
use crate::content::random_missions::VignetteStage;
use crate::content::random_missions::VignetteStageBase;
use crate::content::random_missions::VignetteTables;
use crate::content::random_missions::VignetteWave;
use crate::server::space::StarSystems;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static VIGNETTE_ASSASSINATE_STAGE_DECISIONS: RefCell<Vec<VignetteDecision<VignetteAssassinateStage>>> = RefCell::new(VignetteAssassinateStage::initial_decisions());
}

#[derive(Default)]
pub struct VignetteAssassinateStage {
    pub this: Weak<Self>,
    pub base: VignetteStageBase,
    pub assassinate_ship: Cell<bool>,
    pub target_drops_critical_loot: Cell<bool>,
    pub bring_back_loot: Cell<bool>,
    pub tractor_in_loot: Cell<bool>,
    pub destroy_loot: Cell<bool>,
    pub pre_battle: Cell<bool>,
    pub target_spawns_at_pre_battle: Cell<bool>,
    pub pre_battle_non_target_wave: Cell<bool>,
    pub pre_battle_wave_runs: Cell<bool>,
    pub defensive_solars_at_main_battle: Cell<bool>,
    pub target_spawns_at_main_battle: Cell<bool>,
    pub main_battle_non_target_wave: Cell<bool>,
    pub wave_just_after_main_battle_starts: Cell<bool>,
    pub continuous_reenforcements: Cell<bool>,
    pub pk_all_ships: Cell<bool>,
    pub pre_battle_wave2: Cell<bool>,
    pub main_battle_wave1: Cell<bool>,
    pub main_battle_wave2: Cell<bool>,
    pub friendly_ships_at_main_battle: Cell<bool>,
    pub friendly_ships_after_30s: Cell<bool>,
    pub friendly_ships_come_in_to_whoop_up: Cell<bool>,
}

impl VignetteAssassinateStage {
    fn initial_decisions() -> Vec<VignetteDecision<VignetteAssassinateStage>> {
        vec![
            (
                NicknameId::create(Some("assassinate_ship")),
                Some(|stage: &VignetteAssassinateStage| stage.assassinate_ship.set(true)),
            ),
            (NicknameId::create(Some("assassinate_solar")), None),
            (
                NicknameId::create(Some("target_drops_critical_loot")),
                Some(|stage: &VignetteAssassinateStage| stage.target_drops_critical_loot.set(true)),
            ),
            (
                NicknameId::create(Some("bring_back_loot")),
                Some(|stage: &VignetteAssassinateStage| stage.bring_back_loot.set(true)),
            ),
            (
                NicknameId::create(Some("tractor_in_loot")),
                Some(|stage: &VignetteAssassinateStage| stage.tractor_in_loot.set(true)),
            ),
            (
                NicknameId::create(Some("destroy_loot")),
                Some(|stage: &VignetteAssassinateStage| stage.destroy_loot.set(true)),
            ),
            (NicknameId::create(Some("target_spawns_with_wave")), None),
            (
                NicknameId::create(Some("pre_battle")),
                Some(|stage: &VignetteAssassinateStage| stage.pre_battle.set(true)),
            ),
            (
                NicknameId::create(Some("target_spawns_at_pre_battle")),
                Some(|stage: &VignetteAssassinateStage| {
                    stage.target_spawns_at_pre_battle.set(true)
                }),
            ),
            (
                NicknameId::create(Some("pre_battle_non_target_wave")),
                Some(|stage: &VignetteAssassinateStage| stage.pre_battle_non_target_wave.set(true)),
            ),
            (
                NicknameId::create(Some("pre_battle_wave_runs")),
                Some(|stage: &VignetteAssassinateStage| stage.pre_battle_wave_runs.set(true)),
            ),
            (NicknameId::create(Some("pk_pre_battle_wave")), None),
            (NicknameId::create(Some("target_runs_to_main_battle")), None),
            (NicknameId::create(Some("main_battle")), None),
            (
                NicknameId::create(Some("defensive_solars_at_main_battle")),
                Some(|stage: &VignetteAssassinateStage| {
                    stage.defensive_solars_at_main_battle.set(true)
                }),
            ),
            (
                NicknameId::create(Some("target_spawns_at_main_battle")),
                Some(|stage: &VignetteAssassinateStage| {
                    stage.target_spawns_at_main_battle.set(true)
                }),
            ),
            (
                NicknameId::create(Some("main_battle_non_target_wave")),
                Some(|stage: &VignetteAssassinateStage| {
                    stage.main_battle_non_target_wave.set(true)
                }),
            ),
            (
                NicknameId::create(Some("wave_just_after_main_battle_starts")),
                Some(|stage: &VignetteAssassinateStage| {
                    stage.wave_just_after_main_battle_starts.set(true)
                }),
            ),
            (
                NicknameId::create(Some("continuous_reenforcements")),
                Some(|stage: &VignetteAssassinateStage| stage.continuous_reenforcements.set(true)),
            ),
            (
                NicknameId::create(Some("pk_all_ships")),
                Some(|stage: &VignetteAssassinateStage| stage.pk_all_ships.set(true)),
            ),
            (NicknameId::create(Some("pre_battle_wave_1")), None),
            (
                NicknameId::create(Some("pre_battle_wave_2")),
                Some(|stage: &VignetteAssassinateStage| stage.pre_battle_wave2.set(true)),
            ),
            (
                NicknameId::create(Some("main_battle_wave_1")),
                Some(|stage: &VignetteAssassinateStage| stage.main_battle_wave1.set(true)),
            ),
            (
                NicknameId::create(Some("main_battle_wave_2")),
                Some(|stage: &VignetteAssassinateStage| stage.main_battle_wave2.set(true)),
            ),
            (
                NicknameId::create(Some("friendly_ships_at_main_battle")),
                Some(|stage: &VignetteAssassinateStage| {
                    stage.friendly_ships_at_main_battle.set(true)
                }),
            ),
            (
                NicknameId::create(Some("friendly_ships_after_30_s")),
                Some(|stage: &VignetteAssassinateStage| stage.friendly_ships_after_30s.set(true)),
            ),
            (
                NicknameId::create(Some("friendly_ships_come_in_to_whoop_up")),
                Some(|stage: &VignetteAssassinateStage| {
                    stage.friendly_ships_come_in_to_whoop_up.set(true)
                }),
            ),
        ]
    }
    fn with_decisions<R>(
        f: impl FnOnce(&RefCell<Vec<VignetteDecision<VignetteAssassinateStage>>>) -> R,
    ) -> R {
        VIGNETTE_ASSASSINATE_STAGE_DECISIONS.with(f)
    }
    pub fn new(stage: &Rc<dyn VignetteStage>) -> Rc<Self> {
        let value = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: VignetteStageBase::new(),
            assassinate_ship: Cell::new(false),
            target_drops_critical_loot: Cell::new(false),
            bring_back_loot: Cell::new(false),
            tractor_in_loot: Cell::new(false),
            destroy_loot: Cell::new(false),
            pre_battle: Cell::new(false),
            target_spawns_at_pre_battle: Cell::new(false),
            pre_battle_non_target_wave: Cell::new(false),
            pre_battle_wave_runs: Cell::new(false),
            defensive_solars_at_main_battle: Cell::new(false),
            target_spawns_at_main_battle: Cell::new(false),
            main_battle_non_target_wave: Cell::new(false),
            wave_just_after_main_battle_starts: Cell::new(false),
            continuous_reenforcements: Cell::new(false),
            pk_all_ships: Cell::new(false),
            pre_battle_wave2: Cell::new(false),
            main_battle_wave1: Cell::new(false),
            main_battle_wave2: Cell::new(false),
            friendly_ships_at_main_battle: Cell::new(false),
            friendly_ships_after_30s: Cell::new(false),
            friendly_ships_come_in_to_whoop_up: Cell::new(false),
        });
        value.copy_from(stage);
        value.clear();
        value
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn clear(&self) {
        self.assassinate_ship.set(false);
        self.target_drops_critical_loot.set(false);
        self.bring_back_loot.set(false);
        self.tractor_in_loot.set(false);
        self.destroy_loot.set(false);
        self.pre_battle.set(false);
        self.target_spawns_at_pre_battle.set(false);
        self.pre_battle_non_target_wave.set(false);
        self.pre_battle_wave_runs.set(false);
        self.defensive_solars_at_main_battle.set(false);
        self.target_spawns_at_main_battle.set(false);
        self.main_battle_non_target_wave.set(false);
        self.wave_just_after_main_battle_starts.set(false);
        self.continuous_reenforcements.set(false);
        self.pk_all_ships.set(false);
        self.pre_battle_wave2.set(false);
        self.main_battle_wave1.set(false);
        self.main_battle_wave2.set(false);
        self.friendly_ships_at_main_battle.set(false);
        self.friendly_ships_after_30s.set(false);
        self.friendly_ships_come_in_to_whoop_up.set(false);
    }
    pub fn add_defensive_solars(
        &self,
        parameters: &Rc<VignetteParameters>,
        spawner: &Rc<MainBattleSolarSpawner>,
    ) -> bool {
        let count = GameRandom::next_minimum_limit(1, 4);
        spawner.base.active.set(true);
        spawner.position.set(parameters.position.get());
        let kinds = VectorSet::new();
        kinds.add_unique(&SolarKind::Defensive);
        let Some(formation) = VignetteTables::pick_solar_formation(&kinds) else {
            return false;
        };
        let mut zone = ZoneProperties::None;
        StarSystems::get_nested_properties(
            parameters.system.get(),
            parameters.position.get(),
            &mut zone,
        );
        let amount = parameters.difficulty.get() * 0.25;
        let weight = amount / count as f32;
        let Some(solar) = KillableSolar::pick(
            parameters.enemy_group.get(),
            SolarKind::Defensive,
            zone,
            weight,
        ) else {
            return false;
        };
        let solars = vec![(solar, weight)];
        VignetteStageBase::add_solar_groups(
            parameters,
            parameters.enemy_group.get(),
            amount,
            &formation,
            &solars,
            SolarTargets {
                big: false,
                defensive: false,
            },
            &mut spawner.groups.borrow_mut(),
        );
        true
    }
    pub fn create_pre_battle(
        &self,
        parameters: &Rc<VignetteParameters>,
        spawner: &Rc<PreBattleSpawner>,
        difficulty: f32,
        target_name: Option<&Rc<NpcReputationInfo>>,
    ) -> bool {
        let mut succeeded = true;
        let mut end_kind = PreBattleEnd::None;
        let mut end_value = -1;
        let position = parameters.position.get()
            + RandomPoints::inside_ring(
                VignetteStageBase::PRE_BATTLE_DISTANCE,
                VignetteStageBase::PRE_BATTLE_DISTANCE - 500.0,
                300.0,
            );
        spawner.base.position.set(position);
        let ship_spawner: Rc<dyn BattleShipSpawner> = spawner.clone();
        if self.pk_all_ships.get() {
            if self.pre_battle_wave_runs.get() {
                end_kind = PreBattleEnd::ShipCount;
                end_value = 1;
            }
            let wave = VignetteWave::new_bool_bool_bool_bool_bool(true, false, true, false, false);
            VignetteTables::pick_ship_choice(
                &wave.choice,
                difficulty,
                parameters.enemy_group.get(),
            );
            succeeded = VignetteStageBase::create_vignette_wave(
                parameters,
                &ship_spawner,
                &wave,
                position,
                false,
                None,
            );
            if self.pre_battle_wave2.get() {
                wave.spawn_kind.set(ShipGroupSpawnKind::ShipsLeft);
                wave.spawn_value.set(1);
                VignetteTables::pick_ship_choice(
                    &wave.choice,
                    difficulty,
                    parameters.enemy_group.get(),
                );
                succeeded &= VignetteStageBase::create_vignette_wave(
                    parameters,
                    &ship_spawner,
                    &wave,
                    position,
                    false,
                    None,
                );
            }
        } else {
            if self.pre_battle_non_target_wave.get() {
                let wave =
                    VignetteWave::new_bool_bool_bool_bool_bool(true, false, true, false, false);
                if !self.target_spawns_at_pre_battle.get() {
                    if self.pre_battle_wave_runs.get() {
                        end_kind = PreBattleEnd::ShipCount;
                        end_value = 1;
                    } else {
                        end_kind = PreBattleEnd::None;
                    }
                }
                VignetteTables::pick_ship_choice(
                    &wave.choice,
                    difficulty,
                    parameters.enemy_group.get(),
                );
                succeeded = VignetteStageBase::create_vignette_wave(
                    parameters,
                    &ship_spawner,
                    &wave,
                    position,
                    false,
                    None,
                );
            }
            if self.target_spawns_at_pre_battle.get() {
                let wave = VignetteWave::new_bool_bool_bool_bool_bool(
                    true,
                    true,
                    false,
                    true,
                    self.target_drops_critical_loot.get(),
                );
                if self.target_drops_critical_loot.get() {
                    wave.critical_loot_goal
                        .set(VignetteStageBase::critical_loot_goal(
                            self.bring_back_loot.get(),
                            self.tractor_in_loot.get(),
                            self.destroy_loot.get(),
                        ));
                }
                if self.pre_battle_non_target_wave.get() {
                    let last = spawner
                        .base
                        .groups
                        .base
                        .borrow()
                        .last()
                        .cloned()
                        .expect("Index was out of range.");
                    if last.ships.borrow().len() > 1 {
                        wave.spawn_kind.set(ShipGroupSpawnKind::ShipsLeft);
                        wave.spawn_value.set(1);
                    } else {
                        wave.spawn_kind.set(ShipGroupSpawnKind::AfterPrevious);
                        wave.spawn_value.set(8);
                    }
                } else {
                    wave.spawn_kind.set(ShipGroupSpawnKind::WithPrevious);
                }
                end_kind = PreBattleEnd::BigShipHealth;
                end_value = 99;
                VignetteTables::pick_ship_choice(
                    &wave.choice,
                    difficulty * 1.5,
                    parameters.enemy_group.get(),
                );
                succeeded &= VignetteStageBase::create_vignette_wave(
                    parameters,
                    &ship_spawner,
                    &wave,
                    position,
                    false,
                    target_name,
                );
            }
        }
        spawner.end_kind.set(end_kind);
        spawner.end_value.set(end_value);
        succeeded
    }
    pub fn create_main_battle(
        &self,
        parameters: &Rc<VignetteParameters>,
        spawner: &Rc<dyn BattleShipSpawner>,
        difficulty: f32,
        solars: &Rc<MainBattleSolarSpawner>,
        target_name: Option<&Rc<NpcReputationInfo>>,
    ) -> bool {
        let mut succeeded = true;
        let position = parameters.position.get();
        if self.defensive_solars_at_main_battle.get() {
            succeeded = self.add_defensive_solars(parameters, solars);
        }
        let half = difficulty * 0.5;
        spawner
            .battle_ship_spawner_base()
            .position
            .set(parameters.position.get());
        if self.pk_all_ships.get() {
            let wave = VignetteWave::new_bool_bool_bool_bool_bool(true, false, true, false, false);
            let escort =
                VignetteWave::new_bool_bool_bool_bool_bool(false, false, false, false, false);
            escort.spawn_kind.set(ShipGroupSpawnKind::AfterPrevious);
            escort.spawn_value.set(1);
            if self.main_battle_wave1.get() {
                VignetteTables::pick_ship_choice(
                    &wave.choice,
                    difficulty,
                    parameters.enemy_group.get(),
                );
                succeeded &= VignetteStageBase::create_vignette_wave(
                    parameters, spawner, &wave, position, false, None,
                );
            }
            if self.friendly_ships_at_main_battle.get() {
                VignetteTables::pick_ship_choice(
                    &escort.choice,
                    half,
                    parameters.offer_group.get(),
                );
                succeeded &= VignetteStageBase::create_vignette_wave(
                    parameters,
                    spawner,
                    &VignetteStageBase::escort_wave(&escort),
                    position,
                    true,
                    None,
                );
            }
            if self.main_battle_wave2.get() {
                if self.main_battle_wave1.get() {
                    wave.spawn_kind.set(ShipGroupSpawnKind::ShipsLeft);
                    wave.spawn_value.set(1);
                } else {
                    wave.spawn_kind.set(ShipGroupSpawnKind::AfterStart);
                    wave.spawn_value.set(8);
                }
                VignetteTables::pick_ship_choice(
                    &wave.choice,
                    difficulty,
                    parameters.enemy_group.get(),
                );
                succeeded &= VignetteStageBase::create_vignette_wave(
                    parameters, spawner, &wave, position, false, None,
                );
            }
            if self.friendly_ships_after_30s.get() {
                escort.spawn_kind.set(ShipGroupSpawnKind::AfterStart);
                escort.spawn_value.set(60);
                VignetteTables::pick_ship_choice(
                    &escort.choice,
                    half,
                    parameters.offer_group.get(),
                );
                succeeded &= VignetteStageBase::create_vignette_wave(
                    parameters,
                    spawner,
                    &VignetteStageBase::escort_wave(&escort),
                    position,
                    true,
                    None,
                );
            }
            if self.continuous_reenforcements.get() {
                wave.required.set(false);
                wave.must_kill.set(true);
                wave.spawn_kind.set(ShipGroupSpawnKind::AfterPrevious);
                wave.spawn_value.set(240);
                VignetteTables::pick_ship_choice(
                    &wave.choice,
                    difficulty,
                    parameters.enemy_group.get(),
                );
                succeeded &= VignetteStageBase::create_vignette_wave(
                    parameters, spawner, &wave, position, false, None,
                );
                return succeeded;
            }
            if self.friendly_ships_come_in_to_whoop_up.get() {
                escort.spawn_kind.set(ShipGroupSpawnKind::AfterPrevious);
                escort.spawn_value.set(9);
                VignetteTables::pick_ship_choice(
                    &escort.choice,
                    half,
                    parameters.offer_group.get(),
                );
                succeeded &= VignetteStageBase::create_vignette_wave(
                    parameters,
                    spawner,
                    &VignetteStageBase::escort_wave(&escort),
                    position,
                    true,
                    None,
                );
                escort.spawn_value.set(25);
                succeeded &= VignetteStageBase::create_vignette_wave(
                    parameters,
                    spawner,
                    &VignetteStageBase::escort_wave(&escort),
                    position,
                    true,
                    None,
                );
                succeeded &= VignetteStageBase::create_vignette_wave(
                    parameters,
                    spawner,
                    &VignetteStageBase::escort_wave(&escort),
                    position,
                    true,
                    None,
                );
            }
            return succeeded;
        }
        if self.main_battle_non_target_wave.get() {
            let wave = VignetteWave::new();
            wave.required.set(self.target_spawns_at_main_battle.get());
            wave.must_kill.set(self.target_spawns_at_main_battle.get());
            VignetteTables::pick_ship_choice(
                &wave.choice,
                difficulty,
                parameters.enemy_group.get(),
            );
            succeeded &= VignetteStageBase::create_vignette_wave(
                parameters, spawner, &wave, position, false, None,
            );
        }
        if self.target_spawns_at_main_battle.get() {
            let wave = VignetteWave::new_bool_bool_bool_bool_bool(true, true, false, true, false);
            if self.main_battle_non_target_wave.get() {
                wave.spawn_kind.set(ShipGroupSpawnKind::AfterPrevious);
                wave.spawn_value.set(45);
            } else {
                wave.spawn_kind.set(ShipGroupSpawnKind::WithPrevious);
            }
            wave.critical_loot
                .set(self.target_drops_critical_loot.get());
            if self.target_drops_critical_loot.get() {
                wave.critical_loot_goal
                    .set(VignetteStageBase::critical_loot_goal(
                        self.bring_back_loot.get(),
                        self.tractor_in_loot.get(),
                        self.destroy_loot.get(),
                    ));
            }
            let mut target_difficulty = difficulty * 1.5;
            if !self.main_battle_non_target_wave.get() {
                target_difficulty *= 1.3;
            }
            VignetteTables::pick_ship_choice(
                &wave.choice,
                target_difficulty,
                parameters.enemy_group.get(),
            );
            succeeded &= VignetteStageBase::create_vignette_wave(
                parameters,
                spawner,
                &wave,
                position,
                false,
                target_name,
            );
        }
        if self.wave_just_after_main_battle_starts.get() {
            let wave = VignetteWave::new();
            wave.spawn_kind.set(ShipGroupSpawnKind::AfterPrevious);
            wave.spawn_value.set(240);
            VignetteTables::pick_ship_choice(
                &wave.choice,
                difficulty,
                parameters.enemy_group.get(),
            );
            succeeded &= VignetteStageBase::create_vignette_wave(
                parameters, spawner, &wave, position, false, None,
            );
        }
        if self.continuous_reenforcements.get() {
            let wave = VignetteWave::new();
            wave.spawn_kind.set(ShipGroupSpawnKind::AfterPrevious);
            wave.spawn_value.set(120);
            VignetteTables::pick_ship_choice(
                &wave.choice,
                difficulty,
                parameters.enemy_group.get(),
            );
            succeeded &= VignetteStageBase::create_vignette_wave(
                parameters, spawner, &wave, position, false, None,
            );
        }
        succeeded
    }
}

impl VignetteStage for VignetteAssassinateStage {
    fn vignette_stage_base(&self) -> &VignetteStageBase {
        &self.base
    }
    fn vignette_stage_rc(&self) -> Rc<dyn VignetteStage> {
        self.rc()
    }
    fn decided(&self) -> bool {
        false
    }
    fn select(&self, node: &Rc<VignetteNode>, takes_first_child: bool) -> bool {
        if !takes_first_child {
            return false;
        }
        let id = node.nickname.get().id;
        let set = Self::with_decisions(|decisions| {
            decisions
                .borrow()
                .iter()
                .find(|(decision, _)| *decision == id)
                .map(|(_, set)| *set)
        });
        if let Some(set) = set {
            if let Some(set) = set {
                set(self);
            }
            return true;
        }
        id == VignetteStageBase::branch_node_id()
    }
    fn next(&self) -> Rc<dyn VignetteStage> {
        panic!("No stage follows.");
    }
    fn create(
        &self,
        parameters: &Rc<VignetteParameters>,
        description: &Rc<CountedReference<dyn EncounterDescription>>,
    ) -> bool {
        let kind = if self.assassinate_ship.get() {
            EncounterKind::AssassinateShip
        } else {
            EncounterKind::AssassinateSolar
        };
        let battle = CountedReference::new_target(Some(BattleEncounterDescription::new(kind)));
        battle.required().release();
        let required = battle.required();
        required.spawner.encounter_spawner_base().active.set(true);
        if self.assassinate_ship.get() {
            if self.bring_back_loot.get() {
                required.base.mission_type.set(MissionKind::CapturePrisoner);
            } else if self.tractor_in_loot.get() {
                required.base.mission_type.set(MissionKind::TractorLoot);
            } else if self.destroy_loot.get() {
                required
                    .base
                    .mission_type
                    .set(MissionKind::DestroyContraband);
            } else {
                required.base.mission_type.set(MissionKind::Assassinate);
            }
        } else {
            required.base.mission_type.set(MissionKind::KillShips);
        }
        let parameters_copy = VignetteParameters::duplicate(parameters);
        if self.target_drops_critical_loot.get() && self.bring_back_loot.get() {
            parameters_copy
                .difficulty
                .set(parameters_copy.difficulty.get() * 0.9);
        }
        if self.assassinate_ship.get() {
            let names = FactionNames::find(parameters_copy.enemy_group.get());
            if names.is_none_or(|names| names.male_names.empty()) {
                battle.release();
                return false;
            }
            required.npc.gender.set(Gender::Male);
            if !NpcNames::create(
                parameters_copy.enemy_group.get(),
                NpcNameInfo::new(),
                &required.npc,
                true,
            ) {
                battle.release();
                return false;
            }
        }
        let mut pre_waves = 0;
        if self.pre_battle.get() {
            if self.pk_all_ships.get() {
                pre_waves = (if self.pre_battle_wave2.get() { 1 } else { 0 }) + 1;
            } else {
                pre_waves = (if self.pre_battle_non_target_wave.get() {
                    1
                } else {
                    0
                }) + (if self.target_spawns_at_pre_battle.get() {
                    1
                } else {
                    0
                });
            }
        }
        let main_waves = if self.pk_all_ships.get() {
            (if self.continuous_reenforcements.get() {
                1
            } else {
                0
            }) + (if self.main_battle_wave2.get() { 1 } else { 0 }) * 2
        } else {
            (if self.continuous_reenforcements.get() {
                1
            } else {
                0
            }) + (if self.wave_just_after_main_battle_starts.get() {
                1
            } else {
                0
            }) + (if self.main_battle_non_target_wave.get() {
                1
            } else {
                0
            }) + (if self.target_spawns_at_main_battle.get() {
                1
            } else {
                0
            })
        };
        let waves = pre_waves + main_waves;
        let mut difficulty: f32 = 0.0;
        if waves != 0 {
            difficulty = parameters_copy.difficulty.get() / ((waves as f32 + 1.0) * 0.5);
        }
        let mut succeeded = true;
        if self.pre_battle.get() {
            succeeded &= self.create_pre_battle(
                &parameters_copy,
                &required.pre_battle,
                difficulty,
                Some(&required.npc),
            );
        }
        succeeded &= self.create_main_battle(
            &parameters_copy,
            &required.main_battle,
            difficulty,
            &required.main_solars,
            Some(&required.npc),
        );
        description.copy_from(&battle);
        battle.release();
        succeeded
    }
}
