use crate::GameRandom;
use crate::common::NicknameId;
use crate::common::ReputationGroupId;
use crate::content::BonusLoot;
use crate::content::ContentModule;
use crate::content::CountedReference;
use crate::content::CriticalLoot;
use crate::content::Factions;
use crate::content::Formation;
use crate::content::KillableSolar;
use crate::content::MissionShip;
use crate::content::MissionSolar;
use crate::content::NpcReputationInfo;
use crate::content::ShipClasses;
use crate::content::SolarFormation;
use crate::content::SolarKind;
use crate::content::VectorSet;
use crate::content::encounters::BattleShipSpawner;
use crate::content::encounters::EncounterDescription;
use crate::content::encounters::EncounterObjectPart;
use crate::content::encounters::EncounterPartKind;
use crate::content::encounters::EncounterShipGroup;
use crate::content::encounters::EncounterShipRole;
use crate::content::encounters::EncounterShipSpawn;
use crate::content::encounters::EncounterSolarGroup;
use crate::content::encounters::LootGoal;
use crate::content::personalities::Pilots;
use crate::content::random_missions::FactionProperties;
use crate::content::random_missions::VignetteAssassinateStage;
use crate::content::random_missions::VignetteDestroySolarsStageBase;
use crate::content::random_missions::VignetteFinalStage;
use crate::content::random_missions::VignetteNode;
use crate::content::random_missions::VignetteParameters;
use crate::content::random_missions::VignetteShipChoice;
use crate::content::random_missions::VignetteWave;
use crate::content::systems::SystemInfo;
use liberty_engine::mathematics::Vector;
use liberty_platform::FloatConversion;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static VIGNETTE_STAGE_ID_RANDOM_MISSION: Cell<u32> = Cell::new(NicknameId::create(Some("random_mission")));
    static VIGNETTE_STAGE_ID_DESTROY_SOLARS: Cell<u32> = Cell::new(NicknameId::create(Some("destroy_solars_mission")));
    static VIGNETTE_STAGE_ID_ASSASSINATE: Cell<u32> = Cell::new(NicknameId::create(Some("assassinate_mission")));
    static VIGNETTE_STAGE_ID_DESTROY_SHIPS: Cell<u32> = Cell::new(NicknameId::create(Some("destroy_ships_mission")));
    static VIGNETTE_STAGE_ID_LOOT_ITEM: Cell<u32> = Cell::new(NicknameId::create(Some("loot_item_mission")));
    static VIGNETTE_STAGE_SOLAR_PILOTS: RefCell<Vec<String>> = RefCell::new(vec!["pilot_rm_solar_easiest".to_string(), "pilot_rm_solar_easy".to_string(), "pilot_rm_solar_hard".to_string(), "pilot_rm_solar_hardest".to_string()]);
    static VIGNETTE_STAGE_BRANCH_NODE_ID: Cell<u32> = Cell::new(NicknameId::create(Some("branch")));
}

pub type VignetteDecision<T> = (u32, Option<fn(&T)>);

#[derive(Clone, Copy)]
pub struct SolarTargets {
    pub big: bool,
    pub defensive: bool,
}

pub struct VignetteLeadShip<'a> {
    pub is_target: bool,
    pub role: EncounterShipRole,
    pub loot: Option<&'a Rc<EncounterObjectPart>>,
    pub name: Option<Rc<NpcReputationInfo>>,
}

#[derive(Default)]
pub struct VignetteStageBase {
    pub this: Weak<Self>,
    pub destroy_solars: Cell<bool>,
    pub assassinate: Cell<bool>,
    pub destroy_ships: Cell<bool>,
    pub loot_item: Cell<bool>,
}

impl VignetteStageBase {
    fn id_random_mission() -> u32 {
        VIGNETTE_STAGE_ID_RANDOM_MISSION.with(Cell::get)
    }
    fn id_destroy_solars() -> u32 {
        VIGNETTE_STAGE_ID_DESTROY_SOLARS.with(Cell::get)
    }
    fn id_assassinate() -> u32 {
        VIGNETTE_STAGE_ID_ASSASSINATE.with(Cell::get)
    }
    fn id_destroy_ships() -> u32 {
        VIGNETTE_STAGE_ID_DESTROY_SHIPS.with(Cell::get)
    }
    fn id_loot_item() -> u32 {
        VIGNETTE_STAGE_ID_LOOT_ITEM.with(Cell::get)
    }
    pub fn with_solar_pilots<R>(f: impl FnOnce(&RefCell<Vec<String>>) -> R) -> R {
        VIGNETTE_STAGE_SOLAR_PILOTS.with(f)
    }
    pub const SOLAR_ATTITUDE: f32 = -0.9;
    pub const PRE_BATTLE_DISTANCE: f32 = 6000.0;
    pub fn branch_node_id() -> u32 {
        VIGNETTE_STAGE_BRANCH_NODE_ID.with(Cell::get)
    }
    pub fn set_branch_node_id(value: u32) {
        VIGNETTE_STAGE_BRANCH_NODE_ID.with(|cell| cell.set(value));
    }
    pub fn new() -> Self {
        Self {
            this: Weak::new(),
            destroy_solars: Cell::new(Default::default()),
            assassinate: Cell::new(Default::default()),
            destroy_ships: Cell::new(Default::default()),
            loot_item: Cell::new(Default::default()),
        }
    }
    pub fn new_rc() -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new();
            value.this = this.clone();
            value
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn create_vignette_wave(
        parameters: &Rc<VignetteParameters>,
        spawner: &Rc<dyn BattleShipSpawner>,
        wave: &Rc<VignetteWave>,
        position: Vector,
        friendly: bool,
        target_name: Option<&Rc<NpcReputationInfo>>,
    ) -> bool {
        let spawner_base = spawner.battle_ship_spawner_base();
        spawner_base.base.active.set(true);
        let faction = if friendly {
            parameters.offer_group.get()
        } else {
            parameters.enemy_group.get()
        };
        let group = EncounterShipGroup::new();
        spawner_base.groups.base.borrow_mut().push(group.clone());
        group.required.set(wave.required.get());
        group
            .ends_ship_objectives
            .set(wave.ends_ship_objectives.get());
        group.spawn_kind.set(wave.spawn_kind.get());
        group.spawn_value.set(wave.spawn_value.get());
        let mut transform = group.transform.get();
        transform.translation = position;
        group.transform.set(transform);
        group.attitude.set(if friendly { 0.9 } else { -0.9 });
        *group.system.borrow_mut() = SystemInfo::get(parameters.system.get());
        let first_is_target = wave.must_kill.get() || wave.target.get();
        let others_are_targets = wave.must_kill.get() && !wave.target.get();
        let mut bonus: Option<Rc<BonusLoot>> = None;
        if !wave.critical_loot.get() && GameRandom::fraction() < BonusLoot::get_chance() as f64 {
            bonus = BonusLoot::pick(parameters.enemy_group.get(), parameters.difficulty.get());
        }
        let part = EncounterObjectPart::new();
        let mut loot: Option<Rc<EncounterObjectPart>> = None;
        if wave.critical_loot.get() || bonus.is_some() {
            part.base.loot.can_ai_tractor.set(false);
            if wave.critical_loot.get() {
                let Some(critical) = CriticalLoot::find(faction, wave.critical_loot_goal.get())
                else {
                    return false;
                };
                part.kind.set(EncounterPartKind::CriticalLoot);
                *part.critical_loot.borrow_mut() = Some(critical.clone());
                part.goal.set(wave.critical_loot_goal.get());
                part.base.loot.archetype_id.set(critical.archetype.get());
                part.base.loot.count.set(1);
                loot = Some(part.clone());
            } else if let Some(bonus) = &bonus {
                part.kind.set(EncounterPartKind::BonusLoot);
                *part.critical_loot.borrow_mut() = None;
                part.goal.set(LootGoal::None);
                part.base.loot.archetype_id.set(bonus.archetype.get());
                part.base.loot.count.set(GameRandom::range(
                    bonus.min_count.get(),
                    bonus.max_count.get(),
                ));
                loot = Some(part.clone());
            }
            part.base.relative_position.set(true);
            part.base.loot.system.set(parameters.system.get());
            part.base
                .loot
                .hit_points_fraction
                .set(GameRandom::fraction() as f32 * 0.7 + 0.3);
            part.base.relative_offset.set(Vector::default());
        }
        let first_role = if wave.target.get() {
            EncounterShipRole::Big
        } else {
            EncounterShipRole::Defensive
        };
        let lead = VignetteLeadShip {
            is_target: first_is_target,
            role: first_role,
            loot: loot.as_ref(),
            name: target_name.cloned(),
        };
        Self::add_vignette_ships(
            &group,
            faction,
            &wave.choice,
            lead,
            others_are_targets,
            EncounterShipRole::Defensive,
            !friendly,
        )
    }
    pub fn escort_wave(wave: &Rc<VignetteWave>) -> Rc<VignetteWave> {
        let escort = VignetteWave::duplicate(wave);
        if wave.choice.count.get() == 0 {
            if wave.choice.rank.get() == 0 {
                escort.choice.rank.set(1);
            }
            escort.choice.count.set(1);
        }
        escort
    }
    pub fn add_vignette_ships(
        group: &Rc<EncounterShipGroup>,
        faction: ReputationGroupId,
        choice: &Rc<VignetteShipChoice>,
        lead: VignetteLeadShip,
        others_are_targets: bool,
        role: EncounterShipRole,
        exact_rank: bool,
    ) -> bool {
        if choice.count.get() == 0 {
            return false;
        }
        let Some(properties) = FactionProperties::find(faction) else {
            return false;
        };
        let mut formation_name = group.formation.get();
        properties.get_formation(ShipClasses::fighters(), &mut formation_name.id);
        group.formation.set(formation_name);
        let Some(formation) = Formation::find(group.formation.get().id) else {
            return false;
        };
        let mut room = formation.positions.borrow().len() as i32;
        let classes = VectorSet::new();
        classes.add_unique(&ShipClasses::class_fighter());
        let rank = if choice.rank.get() == 0 {
            "D1".to_string()
        } else {
            format!("D{}", choice.rank.get())
        };
        classes.add_unique(&NicknameId::create(Some(&rank)));
        let Some(archetype) = Factions::pick_npc_ship_archetype(faction, &classes, -1) else {
            return false;
        };
        if exact_rank
            && (choice.rank.get() == 0
                || archetype
                    .level
                    .get()
                    .wrapping_sub(choice.rank.get())
                    .wrapping_abs()
                    >= 2)
        {
            return false;
        }
        let ship = EncounterShipSpawn::new();
        ship.base.random_name.set(true);
        ship.npc.affiliation.set(faction);
        ship.npc.npc_ship_archetype.set(archetype.nickname.get());
        for choice_index in 0..choice.count.get() {
            let available = room;
            room = room.wrapping_sub(1);
            if available <= 0 {
                break;
            }
            if choice_index == 0 {
                if let Some(loot) = lead.loot {
                    ship.parts.borrow_mut().push(loot.clone_default());
                }
                ship.is_target.set(lead.is_target);
                ship.role.set(lead.role);
                if lead.role == EncounterShipRole::Big {
                    ship.base.random_name.set(false);
                    *ship.name.borrow_mut() = lead.name.clone();
                }
            } else {
                ship.parts.borrow_mut().clear();
                ship.is_target.set(others_are_targets);
                ship.role.set(role);
                ship.base.random_name.set(true);
                *ship.name.borrow_mut() = None;
            }
            let module = ContentModule::current();
            let count = module.vignette_ship_count.get();
            module.vignette_ship_count.set(count.wrapping_add(1));
            let nickname = format!("Vignette_ship_{:X}", count);
            ship.set_nickname(nickname);
            group.ships.borrow_mut().push(ship.clone_default());
        }
        true
    }
    pub fn add_solar_groups(
        parameters: &Rc<VignetteParameters>,
        faction: ReputationGroupId,
        amount: f32,
        formation: &Rc<SolarFormation>,
        solars: &[(Rc<KillableSolar>, f32)],
        targets: SolarTargets,
        groups: &mut Vec<Rc<EncounterSolarGroup>>,
    ) {
        let count = formation.get_count();
        let mut total: f32 = 0.0;
        for (solar, weight) in solars {
            let weight = *weight;
            let mut sum: f32 = 0.0;
            let is_target = (solar.kind.get() == SolarKind::Big && targets.big)
                || (solar.kind.get() == SolarKind::Defensive && targets.defensive);
            for entry_index in 0..count {
                let entry = formation.entries.borrow()[entry_index as usize].clone();
                if solar.kind.get() == entry.kind && (sum == 0.0 || total < amount) {
                    let group = EncounterSolarGroup::new();
                    let module = ContentModule::current();
                    let solar_count = module.vignette_solar_count.get();
                    module.vignette_solar_count.set(solar_count.wrapping_add(1));
                    let nickname = format!("Vignette_solar_{:X}", solar_count);
                    group.set_name(nickname);
                    group.base.faction.set(faction);
                    let mut transform = group.base.transform.get();
                    transform.translation = parameters.position.get() + entry.transform.translation;
                    transform.orientation = entry.transform.orientation;
                    group.base.transform.set(transform);
                    group.base.archetype.set(solar.archetype.get());
                    group.base.loadout.set(solar.loadout.get());
                    let mut level = (weight - solar.min_difficulty.get())
                        / (solar.max_difficulty.get() - solar.min_difficulty.get());
                    if level >= 0.999 {
                        level = 0.999;
                    }
                    let mut pilot_index =
                        FloatConversion::float_to_int(solar.pilot_choices.get() as f32 * level);
                    pilot_index = pilot_index.clamp(0, 3);
                    let pilot_name = Self::with_solar_pilots(|pilots| {
                        pilots.borrow()[pilot_index as usize].clone()
                    });
                    let pilot = NicknameId::create(Some(&pilot_name));
                    Pilots::load_personality(pilot, &group.base.personality);
                    group.base.has_pilot.set(true);
                    group.attitude.set(Self::SOLAR_ATTITUDE);
                    group.system.set(parameters.system.get());
                    group.is_target.set(is_target);
                    group.hit_points.set(FloatConversion::float_to_int(
                        (solar.max_hit_points.get() - solar.min_hit_points.get()) * level
                            + solar.min_hit_points.get(),
                    ));
                    group.kind.set(solar.kind.get());
                    *group.solar.borrow_mut() = Some(solar.clone());
                    sum += weight;
                    groups.push(group);
                }
                if sum + total >= amount {
                    break;
                }
            }
            total += sum;
        }
    }
    pub fn critical_loot_goal(bring_back: bool, tractor_in: bool, destroy: bool) -> LootGoal {
        if bring_back {
            return LootGoal::Return;
        }
        if tractor_in {
            return LootGoal::Tractor;
        }
        if destroy {
            LootGoal::Destroy
        } else {
            LootGoal::None
        }
    }
}

pub trait VignetteStage: Any {
    fn vignette_stage_base(&self) -> &VignetteStageBase;
    fn vignette_stage_rc(&self) -> Rc<dyn VignetteStage>;
    fn destruct(&self) {
        vignette_stage_destruct(self)
    }
    fn delete(&self) {
        self.destruct();
    }
    fn copy_from(&self, other: &Rc<dyn VignetteStage>) {
        let own = self.vignette_stage_base();
        let other = other.vignette_stage_base();
        own.destroy_solars.set(other.destroy_solars.get());
        own.assassinate.set(other.assassinate.get());
        own.destroy_ships.set(other.destroy_ships.get());
        own.loot_item.set(other.loot_item.get());
    }
    fn decided(&self) -> bool {
        vignette_stage_decided(self)
    }
    fn select(&self, node: &Rc<VignetteNode>, takes_first_child: bool) -> bool {
        vignette_stage_select(self, node, takes_first_child)
    }
    fn next(&self) -> Rc<dyn VignetteStage> {
        vignette_stage_next(self)
    }
    fn create(
        &self,
        parameters: &Rc<VignetteParameters>,
        description: &Rc<CountedReference<dyn EncounterDescription>>,
    ) -> bool {
        vignette_stage_create(self, parameters, description)
    }
}

pub fn vignette_stage_destruct<This: VignetteStage + ?Sized>(_this: &This) {}

pub fn vignette_stage_decided<This: VignetteStage + ?Sized>(this: &This) -> bool {
    let base = this.vignette_stage_base();
    base.destroy_solars.get()
        || base.assassinate.get()
        || base.destroy_ships.get()
        || base.loot_item.get()
}

pub fn vignette_stage_select<This: VignetteStage + ?Sized>(
    this: &This,
    node: &Rc<VignetteNode>,
    takes_first_child: bool,
) -> bool {
    if !takes_first_child {
        return false;
    }
    let base = this.vignette_stage_base();
    let id = node.nickname.get().id;
    if id == VignetteStageBase::id_random_mission() {
    } else if id == VignetteStageBase::id_destroy_solars() {
        base.destroy_solars.set(true);
    } else if id == VignetteStageBase::id_assassinate() {
        base.assassinate.set(true);
    } else if id == VignetteStageBase::id_destroy_ships() {
        base.destroy_ships.set(true);
    } else if id == VignetteStageBase::id_loot_item() {
        base.loot_item.set(true);
    } else {
        return false;
    }
    true
}

pub fn vignette_stage_next<This: VignetteStage + ?Sized>(this: &This) -> Rc<dyn VignetteStage> {
    let base = this.vignette_stage_base();
    if base.destroy_solars.get() {
        return VignetteDestroySolarsStageBase::new_stage_rc(&this.vignette_stage_rc());
    }
    if base.assassinate.get() {
        return VignetteAssassinateStage::new(&this.vignette_stage_rc());
    }
    if base.destroy_ships.get() || base.loot_item.get() {
        return VignetteFinalStage::new();
    }
    panic!("No stage follows.");
}

pub fn vignette_stage_create<This: VignetteStage + ?Sized>(
    _this: &This,
    _parameters: &Rc<VignetteParameters>,
    description: &Rc<CountedReference<dyn EncounterDescription>>,
) -> bool {
    description.release();
    false
}

impl VignetteStage for VignetteStageBase {
    fn vignette_stage_base(&self) -> &VignetteStageBase {
        self
    }
    fn vignette_stage_rc(&self) -> Rc<dyn VignetteStage> {
        self.rc()
    }
}
