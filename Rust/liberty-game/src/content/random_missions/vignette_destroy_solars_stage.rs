use crate::GameRandom;
use crate::common::NicknameId;
use crate::common::ZoneProperties;
use crate::content::CountedReference;
use crate::content::IReferenceCounted;
use crate::content::KillableSolar;
use crate::content::MissionKind;
use crate::content::SolarKind;
use crate::content::VectorSet;
use crate::content::encounters::BattleEncounterDescription;
use crate::content::encounters::EncounterDescription;
use crate::content::encounters::EncounterKind;
use crate::content::encounters::MainBattleSolarSpawner;
use crate::content::encounters::ShipGroupSpawnKind;
use crate::content::random_missions::SolarTargets;
use crate::content::random_missions::VignetteCavalryStage;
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
    static VIGNETTE_DESTROY_SOLARS_STAGE_DECISIONS: RefCell<Vec<VignetteDecision<VignetteDestroySolarsStageBase>>> = RefCell::new(VignetteDestroySolarsStageBase::initial_decisions());
}

#[derive(Default)]
pub struct VignetteDestroySolarsStageBase {
    pub this: Weak<Self>,
    pub base: VignetteStageBase,
    pub big_solar: Cell<bool>,
    pub pk_big_solar: Cell<bool>,
    pub defensive_solars: Cell<bool>,
    pub pk_defensive_solars: Cell<bool>,
    pub cavalry: Cell<bool>,
    pub pk_hostile_ships: Cell<bool>,
    pub hostile_ships_at_installation: Cell<bool>,
    pub hostile_ships_after_30s: Cell<bool>,
    pub hostile_waves: Cell<bool>,
    pub friendly_ships_at_installation: Cell<bool>,
    pub friendly_ships_after_30s: Cell<bool>,
}

impl VignetteDestroySolarsStageBase {
    fn initial_decisions() -> Vec<VignetteDecision<VignetteDestroySolarsStageBase>> {
        vec![
            (
                NicknameId::create(Some("big_solar")),
                Some(|stage: &VignetteDestroySolarsStageBase| stage.big_solar.set(true)),
            ),
            (
                NicknameId::create(Some("pk_big_solar")),
                Some(|stage: &VignetteDestroySolarsStageBase| stage.pk_big_solar.set(true)),
            ),
            (
                NicknameId::create(Some("defensive_solars")),
                Some(|stage: &VignetteDestroySolarsStageBase| stage.defensive_solars.set(true)),
            ),
            (
                NicknameId::create(Some("pk_defensive_solars")),
                Some(|stage: &VignetteDestroySolarsStageBase| stage.pk_defensive_solars.set(true)),
            ),
            (
                NicknameId::create(Some("cavalry")),
                Some(|stage: &VignetteDestroySolarsStageBase| stage.cavalry.set(true)),
            ),
            (NicknameId::create(Some("hostile_ships")), None),
            (
                NicknameId::create(Some("pk_hostile_ships")),
                Some(|stage: &VignetteDestroySolarsStageBase| stage.pk_hostile_ships.set(true)),
            ),
            (
                NicknameId::create(Some("hostile_ships_at_installation")),
                Some(|stage: &VignetteDestroySolarsStageBase| {
                    stage.hostile_ships_at_installation.set(true)
                }),
            ),
            (
                NicknameId::create(Some("hostile_ships_after_30_s")),
                Some(|stage: &VignetteDestroySolarsStageBase| {
                    stage.hostile_ships_after_30s.set(true)
                }),
            ),
            (
                NicknameId::create(Some("hostile_waves")),
                Some(|stage: &VignetteDestroySolarsStageBase| stage.hostile_waves.set(true)),
            ),
            (NicknameId::create(Some("friendly_ships")), None),
            (
                NicknameId::create(Some("friendly_ships_at_installation")),
                Some(|stage: &VignetteDestroySolarsStageBase| {
                    stage.friendly_ships_at_installation.set(true)
                }),
            ),
            (
                NicknameId::create(Some("friendly_ships_after_30_s")),
                Some(|stage: &VignetteDestroySolarsStageBase| {
                    stage.friendly_ships_after_30s.set(true)
                }),
            ),
            (NicknameId::create(Some("friendly_waves")), None),
        ]
    }
    fn new_unclear() -> Self {
        Self {
            this: Weak::new(),
            base: VignetteStageBase::new(),
            big_solar: Cell::new(false),
            pk_big_solar: Cell::new(false),
            defensive_solars: Cell::new(false),
            pk_defensive_solars: Cell::new(false),
            cavalry: Cell::new(false),
            pk_hostile_ships: Cell::new(false),
            hostile_ships_at_installation: Cell::new(false),
            hostile_ships_after_30s: Cell::new(false),
            hostile_waves: Cell::new(false),
            friendly_ships_at_installation: Cell::new(false),
            friendly_ships_after_30s: Cell::new(false),
        }
    }
    pub fn clear_flags(&self) {
        self.big_solar.set(false);
        self.pk_big_solar.set(false);
        self.defensive_solars.set(false);
        self.pk_defensive_solars.set(false);
        self.cavalry.set(false);
        self.pk_hostile_ships.set(false);
        self.hostile_ships_at_installation.set(false);
        self.hostile_ships_after_30s.set(false);
        self.hostile_waves.set(false);
        self.friendly_ships_at_installation.set(false);
        self.friendly_ships_after_30s.set(false);
    }
    fn with_decisions<R>(
        f: impl FnOnce(&RefCell<Vec<VignetteDecision<VignetteDestroySolarsStageBase>>>) -> R,
    ) -> R {
        VIGNETTE_DESTROY_SOLARS_STAGE_DECISIONS.with(f)
    }
    pub fn new() -> Self {
        let value = Self::new_unclear();
        value.clear_flags();
        value
    }
    pub fn new_rc() -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new();
            value.this = this.clone();
            value
        })
    }
    pub fn new_stage(stage: &Rc<dyn VignetteStage>) -> Self {
        let value = Self::new_unclear();
        let own = &value.base;
        let other = stage.vignette_stage_base();
        own.destroy_solars.set(other.destroy_solars.get());
        own.assassinate.set(other.assassinate.get());
        own.destroy_ships.set(other.destroy_ships.get());
        own.loot_item.set(other.loot_item.get());
        value.clear_flags();
        value
    }
    pub fn new_stage_rc(stage: &Rc<dyn VignetteStage>) -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new_stage(stage);
            value.this = this.clone();
            value
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub trait VignetteDestroySolarsStage: VignetteStage {
    fn vignette_destroy_solars_stage_base(&self) -> &VignetteDestroySolarsStageBase;
    fn vignette_destroy_solars_stage_rc(&self) -> Rc<dyn VignetteDestroySolarsStage>;
    fn clear(&self) {
        self.vignette_destroy_solars_stage_base().clear_flags();
    }
    fn create_solars(
        &self,
        parameters: &Rc<VignetteParameters>,
        spawner: &Rc<MainBattleSolarSpawner>,
    ) -> bool {
        let base = self.vignette_destroy_solars_stage_base();
        spawner.position.set(parameters.position.get());
        spawner.base.active.set(true);
        let kinds = VectorSet::new();
        if base.big_solar.get() {
            kinds.add_unique(&SolarKind::Big);
        }
        if base.defensive_solars.get() {
            kinds.add_unique(&SolarKind::Defensive);
        }
        let Some(formation) = VignetteTables::pick_solar_formation(&kinds) else {
            return false;
        };
        let mut zone = ZoneProperties::None;
        StarSystems::get_nested_properties(
            parameters.system.get(),
            parameters.position.get(),
            &mut zone,
        );
        let mut solars: Vec<(Rc<KillableSolar>, f32)> = Vec::new();
        let kind_list = kinds.base.borrow().clone();
        for kind in kind_list {
            let mut difficulty = parameters.difficulty.get();
            match kind {
                SolarKind::Big => {
                    if base.hostile_ships_at_installation.get() {
                        difficulty *= 0.4;
                    }
                    if base.defensive_solars.get() {
                        difficulty *= 0.6;
                    }
                }
                SolarKind::Defensive => {
                    if base.hostile_ships_at_installation.get() {
                        difficulty *= 0.4;
                    }
                    if base.big_solar.get() {
                        difficulty *= 1.0f32 - 0.6f32;
                    }
                }
                _ => {}
            }
            let Some(solar) =
                KillableSolar::pick(parameters.enemy_group.get(), kind, zone, difficulty)
            else {
                return false;
            };
            solars.push((solar, difficulty));
        }
        VignetteStageBase::add_solar_groups(
            parameters,
            parameters.enemy_group.get(),
            parameters.difficulty.get(),
            &formation,
            &solars,
            SolarTargets {
                big: base.pk_big_solar.get(),
                defensive: base.pk_defensive_solars.get(),
            },
            &mut spawner.groups.borrow_mut(),
        );
        true
    }
}

pub fn vignette_destroy_solars_stage_decided<This: VignetteDestroySolarsStage + ?Sized>(
    this: &This,
) -> bool {
    this.vignette_destroy_solars_stage_base().cavalry.get()
}

pub fn vignette_destroy_solars_stage_select<This: VignetteDestroySolarsStage + ?Sized>(
    this: &This,
    node: &Rc<VignetteNode>,
    takes_first_child: bool,
) -> bool {
    if !takes_first_child {
        return false;
    }
    let id = node.nickname.get().id;
    let base = this.vignette_destroy_solars_stage_base();
    let set = VignetteDestroySolarsStageBase::with_decisions(|decisions| {
        decisions
            .borrow()
            .iter()
            .find(|(decision, _)| *decision == id)
            .map(|(_, set)| *set)
    });
    if let Some(set) = set {
        if let Some(set) = set {
            set(base);
        }
        return true;
    }
    id == VignetteStageBase::branch_node_id()
}

pub fn vignette_destroy_solars_stage_next<This: VignetteDestroySolarsStage + ?Sized>(
    this: &This,
) -> Rc<dyn VignetteStage> {
    if this.vignette_destroy_solars_stage_base().cavalry.get() {
        return VignetteCavalryStage::new();
    }
    panic!("No stage follows.");
}

pub fn vignette_destroy_solars_stage_create<This: VignetteDestroySolarsStage + ?Sized>(
    this: &This,
    parameters: &Rc<VignetteParameters>,
    description: &Rc<CountedReference<dyn EncounterDescription>>,
) -> bool {
    let base = this.vignette_destroy_solars_stage_base();
    let battle = CountedReference::new_target(Some(BattleEncounterDescription::new(
        EncounterKind::DestroySolars,
    )));
    battle.required().release();
    battle
        .required()
        .spawner
        .encounter_spawner_base()
        .active
        .set(true);
    battle
        .required()
        .base
        .mission_type
        .set(MissionKind::DestroyInstallation);
    let mut succeeded = this.create_solars(parameters, &battle.required().main_solars);
    let position = parameters.position.get();
    let spawner = battle.required().main_battle.clone();
    spawner.battle_ship_spawner_base().position.set(position);
    let waves = ((if base.hostile_ships_at_installation.get() {
        1
    } else {
        0
    }) + (if base.hostile_ships_after_30s.get() {
        1
    } else {
        0
    })) as f32
        + (if base.hostile_waves.get() { 1 } else { 0 }) as f32 * 0.5;
    let difficulty = 0.6 / (if 1.0 < waves { waves } else { 1.0 }) * parameters.difficulty.get();
    let half = difficulty * 0.5;
    if base.hostile_ships_at_installation.get() {
        let wave = VignetteWave::new();
        wave.required.set(base.pk_hostile_ships.get());
        wave.must_kill.set(base.pk_hostile_ships.get());
        VignetteTables::pick_ship_choice(&wave.choice, difficulty, parameters.enemy_group.get());
        succeeded &= VignetteStageBase::create_vignette_wave(
            parameters, &spawner, &wave, position, false, None,
        );
    }
    if base.friendly_ships_at_installation.get() {
        let wave = VignetteWave::new();
        wave.spawn_kind.set(ShipGroupSpawnKind::AfterStart);
        wave.spawn_value.set(1);
        VignetteTables::pick_ship_choice(&wave.choice, half, parameters.offer_group.get());
        succeeded &= VignetteStageBase::create_vignette_wave(
            parameters,
            &spawner,
            &VignetteStageBase::escort_wave(&wave),
            position,
            true,
            None,
        );
    }
    if base.hostile_ships_after_30s.get() {
        let wave = VignetteWave::new();
        wave.required.set(base.pk_hostile_ships.get());
        wave.must_kill.set(base.pk_hostile_ships.get());
        if base.hostile_ships_at_installation.get() {
            wave.spawn_kind.set(ShipGroupSpawnKind::ShipsLeft);
            wave.spawn_value.set(1);
        } else {
            wave.spawn_kind.set(ShipGroupSpawnKind::AfterStart);
            wave.spawn_value.set(8);
        }
        VignetteTables::pick_ship_choice(&wave.choice, difficulty, parameters.enemy_group.get());
        succeeded &= VignetteStageBase::create_vignette_wave(
            parameters, &spawner, &wave, position, false, None,
        );
    }
    if base.friendly_ships_after_30s.get() {
        let wave = VignetteWave::new();
        wave.spawn_kind.set(ShipGroupSpawnKind::AfterStart);
        wave.spawn_value.set(9);
        VignetteTables::pick_ship_choice(&wave.choice, half, parameters.offer_group.get());
        succeeded &= VignetteStageBase::create_vignette_wave(
            parameters,
            &spawner,
            &VignetteStageBase::escort_wave(&wave),
            position,
            true,
            None,
        );
    }
    if base.hostile_waves.get() {
        let wave = VignetteWave::new();
        wave.must_kill.set(base.pk_hostile_ships.get());
        if (base.hostile_ships_at_installation.get() || base.hostile_ships_after_30s.get())
            && GameRandom::next(2) != 0
        {
            wave.spawn_kind.set(ShipGroupSpawnKind::ShipsLeft);
            wave.spawn_value.set(1);
        } else {
            wave.spawn_kind.set(ShipGroupSpawnKind::AfterStart);
            wave.spawn_value.set(240);
        }
        VignetteTables::pick_ship_choice(&wave.choice, difficulty, parameters.enemy_group.get());
        succeeded &= VignetteStageBase::create_vignette_wave(
            parameters, &spawner, &wave, position, false, None,
        );
    }
    description.copy_from(&battle);
    battle.release();
    succeeded
}

impl VignetteStage for VignetteDestroySolarsStageBase {
    fn vignette_stage_base(&self) -> &VignetteStageBase {
        &self.base
    }
    fn vignette_stage_rc(&self) -> Rc<dyn VignetteStage> {
        self.rc()
    }
    fn decided(&self) -> bool {
        vignette_destroy_solars_stage_decided(self)
    }
    fn select(&self, node: &Rc<VignetteNode>, takes_first_child: bool) -> bool {
        vignette_destroy_solars_stage_select(self, node, takes_first_child)
    }
    fn next(&self) -> Rc<dyn VignetteStage> {
        vignette_destroy_solars_stage_next(self)
    }
    fn create(
        &self,
        parameters: &Rc<VignetteParameters>,
        description: &Rc<CountedReference<dyn EncounterDescription>>,
    ) -> bool {
        vignette_destroy_solars_stage_create(self, parameters, description)
    }
}

impl VignetteDestroySolarsStage for VignetteDestroySolarsStageBase {
    fn vignette_destroy_solars_stage_base(&self) -> &VignetteDestroySolarsStageBase {
        self
    }
    fn vignette_destroy_solars_stage_rc(&self) -> Rc<dyn VignetteDestroySolarsStage> {
        self.rc()
    }
}
