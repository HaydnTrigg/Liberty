use crate::GameRandom;
use crate::common::IdString;
use crate::common::IniText;
use crate::common::NicknameId;
use crate::common::ObjectId;
use crate::common::ReputationGroupId;
use crate::common::StringId;
use crate::common::SystemId;
use crate::common::WeightedVector;
use crate::content::ArrivalMethod;
use crate::content::Attitude;
use crate::content::ContentModule;
use crate::content::ControlledObject;
use crate::content::Factions;
use crate::content::Formation;
use crate::content::GameSupport;
use crate::content::GoodCount;
use crate::content::NpcDirectives;
use crate::content::NpcDirectivesInfo;
use crate::content::NpcNameInfo;
use crate::content::NpcNames;
use crate::content::NpcObjectInfo;
use crate::content::NpcRanges;
use crate::content::NpcReputation;
use crate::content::NpcReputationInfo;
use crate::content::NpcShip;
use crate::content::NpcShipArchetype;
use crate::content::NpcShipInfo;
use crate::content::ReputationScale;
use crate::content::SpacePop;
use crate::content::SystemZone;
use crate::content::TraderCargo;
use crate::content::VectorSet;
use crate::content::VectorSets;
use crate::content::comms::GcsHandlerKind;
use crate::content::comms::GcsHandlers;
use crate::content::comms::GcsPhantomHandler;
use crate::content::encounters::EncounterDensity;
use crate::content::encounters::EncounterFormation;
use crate::content::encounters::EncounterFormationReference;
use crate::content::encounters::FormationFeeling;
use crate::content::encounters::RerollFrequency;
use crate::content::meta_behaviors::MetaBehaviorInfo;
use crate::content::meta_behaviors::MetaBehaviorParameters;
use crate::content::meta_behaviors::MetaBehaviorRoute;
use crate::content::meta_behaviors::MetaBehaviorType;
use crate::content::players::PlayerShip;
use crate::content::random_missions::FactionProperties;
use crate::content::space::NpcArrivals;
use crate::content::space::NpcGroups;
use crate::content::space::SpaceSupport;
use crate::content::space::SpawnLocation;
use crate::content::systems::SystemInfo;
use crate::server::Reputations;
use glam::Affine3;
use liberty_files::ini::IniReader;
use liberty_platform::FloatConversion;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static ENCOUNTER_CLASS_FREIGHTER: Cell<u32> = Cell::new(NicknameId::create(Some("class_freighter")));
    static ENCOUNTER_CLASS_TRANSPORT: Cell<u32> = Cell::new(NicknameId::create(Some("class_transport")));
}

pub struct Encounter {
    pub this: Weak<Self>,
    pub system: Cell<SystemId>,
    pub zone: Cell<u32>,
    pub period: Cell<f32>,
    pub last_update_time: Cell<f32>,
    pub difficulty: Cell<i32>,
    pub permutations: Rc<WeightedVector<Vec<EncounterFormationReference>>>,
    pub permutation: Cell<i32>,
    pub formations: RefCell<Vec<Rc<EncounterFormation>>>,
    pub factions: Rc<WeightedVector<ReputationGroupId>>,
}

impl Encounter {
    fn class_freighter() -> u32 {
        ENCOUNTER_CLASS_FREIGHTER.with(Cell::get)
    }
    fn class_transport() -> u32 {
        ENCOUNTER_CLASS_TRANSPORT.with(Cell::get)
    }
    fn new_default() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            system: Cell::new(SystemId::default()),
            zone: Cell::new(0),
            period: Cell::new(0.0),
            last_update_time: Cell::new(0.0),
            difficulty: Cell::new(0),
            permutations: WeightedVector::new(),
            permutation: Cell::new(-1),
            formations: RefCell::new(Vec::new()),
            factions: WeightedVector::new(),
        })
    }
    pub fn new() -> Rc<Self> {
        let encounter = Self::new_default();
        encounter.last_update_time.set(-1.0);
        encounter.difficulty.set(-1);
        encounter
    }
    pub fn new_ini_system(ini: &mut IniReader, system: SystemId) -> Rc<Self> {
        let encounter = Self::new_default();
        encounter.system.set(system);
        encounter.last_update_time.set(-1.0);
        encounter.difficulty.set(-1);
        encounter.permutation.set(-1);
        encounter.read(ini);
        encounter
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        let formations = self.formations.borrow().clone();
        for formation in formations {
            formation.delete();
        }
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn duplicate(&self) -> Rc<Encounter> {
        let copy = Encounter::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<Encounter>) {
        if std::ptr::eq(self, Rc::as_ptr(other)) {
            return;
        }
        self.system.set(other.system.get());
        self.zone.set(other.zone.get());
        self.period.set(other.period.get());
        self.last_update_time.set(other.last_update_time.get());
        self.difficulty.set(other.difficulty.get());
        let permutations = other.permutations.base.borrow().clone();
        self.permutations.base.borrow_mut().clear();
        self.permutations.base.borrow_mut().extend(permutations);
        self.permutation.set(other.permutation.get());
        let formations: Vec<Rc<EncounterFormation>> = other
            .formations
            .borrow()
            .iter()
            .map(|formation| EncounterFormation::duplicate(formation))
            .collect();
        self.formations.borrow_mut().clear();
        self.formations.borrow_mut().extend(formations);
        self.factions.copy_from(&other.factions);
    }
    pub fn update_factions(&self, formation: &Rc<EncounterFormation>) {
        formation.factions.base.borrow_mut().clear();
        let mut class_factions: Rc<VectorSet<ReputationGroupId>> = VectorSet::new();

        let archetypes: Rc<VectorSet<u32>> = VectorSet::new();
        let mut have_archetype = false;
        let mut have_class = false;
        let ships = formation.ships.borrow().clone();
        for ship in ships {
            if ship.npc_ship_archetype.get().id != 0 {
                have_archetype = true;
                archetypes
                    .base
                    .borrow_mut()
                    .push(ship.npc_ship_archetype.get().id);
            } else {
                let factions: Rc<VectorSet<ReputationGroupId>> = VectorSet::new();
                Factions::find_with_classes(&ship.classes, &factions);
                if !have_class {
                    class_factions = factions;
                    have_class = true;
                } else {
                    class_factions = VectorSets::intersection(&class_factions, &factions);
                }
            }
        }
        let capable_factions: Rc<VectorSet<ReputationGroupId>> = if have_archetype {
            let archetype_factions: Rc<VectorSet<ReputationGroupId>> = VectorSet::new();
            Factions::find_with_ships(&archetypes, &archetype_factions);
            if have_class {
                VectorSets::intersection(&class_factions, &archetype_factions)
            } else {
                archetype_factions
            }
        } else {
            class_factions
        };
        if capable_factions.base.borrow().is_empty() {
            return;
        }
        Self::select_weights(&formation.factions, &self.factions, &capable_factions);
    }
    pub fn pick_faction(&self, formation: &Rc<EncounterFormation>) -> bool {
        if formation.factions.base.borrow().is_empty() {
            return false;
        }
        if formation.has_feeling_to_formation.get() {
            let choices: Rc<WeightedVector<ReputationGroupId>> = WeightedVector::new();
            let target = self.formations.borrow()[formation.target_formation_index.get() as usize]
                .faction
                .get();
            Self::select_factions(
                &choices,
                &formation.factions,
                formation.feeling.get(),
                target,
            );
            if choices.base.borrow().is_empty() {
                return false;
            }
            let choice = choices.pick();
            if choice != -1 {
                formation
                    .faction
                    .set(choices.base.borrow()[choice as usize].0);
                return true;
            }
        } else {
            let choice = formation.factions.pick();
            if choice != -1 {
                formation
                    .faction
                    .set(formation.factions.base.borrow()[choice as usize].0);
                return true;
            }
        }
        false
    }
    pub fn make_ships(
        &self,
        formation: &Rc<EncounterFormation>,
        ships: &mut Vec<Rc<NpcShipInfo>>,
        zone: &Rc<SystemZone>,
        controller: u32,
    ) {
        let formation_ships = formation.ships.borrow().clone();
        for (index, ship) in formation_ships.iter().enumerate() {
            let info = NpcShipInfo::new();
            info.npc_directives_info_base().controller.set(controller);
            let behavior = MetaBehaviorParameters::new();
            let behavior_info: Rc<dyn MetaBehaviorInfo> = behavior.clone();
            *info.behavior.borrow_mut() = Some(behavior_info);
            let archetype = ship.archetype.borrow().clone();
            info.level.set(
                archetype
                    .as_ref()
                    .expect("The formation's ship has no archetype.")
                    .level
                    .get(),
            );
            if index == 0 {
                *behavior.zone.borrow_mut() = Some(vec![zone.zone]);
                behavior.base.r#type.set(formation.behavior.get());
            } else {
                *info.behavior.borrow_mut() = None;
            }
            info.despawn_time.set(formation.longevity.get() as f32);
            info.despawn_timer
                .set(info.despawn_time.get() + info.despawn_time.get());
            let count = GameRandom::range(ship.min_count.get(), ship.max_count.get()) as i32;
            for ship_index in 0..count {
                let pilot = ship.pilot.get();
                NpcShipInfo::apply_archetype(
                    &info,
                    archetype.as_ref(),
                    None,
                    if pilot.is_empty() { None } else { Some(pilot) },
                );
                if ship_index > 0 {
                    *info.behavior.borrow_mut() = None;
                }
                let members = ship.make_class.base.borrow().clone();
                for member in members {
                    info.npc_directives_info_base().members.add_unique(&member);
                }
                ships.push(NpcShipInfo::duplicate(&info));
            }
            info.delete();
        }
    }
    pub fn create_ships(
        &self,
        spawn: &Rc<SpawnLocation>,
        placement: &Rc<MetaBehaviorRoute>,
        formation: &Rc<EncounterFormation>,
        ships: &mut Vec<Rc<NpcShipInfo>>,
    ) {
        let system = SystemInfo::require(self.system.get());
        let zone = system.require_zone(self.zone.get());
        self.make_ships(formation, ships, &zone, spawn.controller);
        if spawn.nearby && !ships.is_empty() {
            ships[0].despawn_timer.set(76.0);
        }
        if !NpcArrivals::arrive_encounter(spawn, &system, &zone, formation, placement, ships) {
            for info in ships.iter() {
                info.delete();
            }
            ships.clear();
            return;
        }
        Self::name_ships(ships, formation);
        NpcArrivals::set_npc_route(&system, placement, &ships[0]);
        let leader_behavior = ships[0].behavior.borrow().clone();
        if let Some(leader_behavior) = leader_behavior {
            let parameters = (leader_behavior.clone() as Rc<dyn Any>)
                .downcast::<MetaBehaviorParameters>()
                .unwrap_or_else(|_| panic!("Specified cast is not valid."));
            parameters.route.copy_from(placement);
            if leader_behavior.meta_behavior_info_base().r#type.get() == MetaBehaviorType::Trade {
                let cargo: Rc<WeightedVector<GoodCount>> = WeightedVector::new();
                TraderCargo::pick_cargo(&ships[0], &cargo);
                if !cargo.base.borrow().is_empty() {
                    for escort in ships.iter().skip(1) {
                        let members = &escort.npc_directives_info_base().members;
                        let is_freighter = members.base.borrow().contains(&Self::class_freighter());
                        if is_freighter || members.base.borrow().contains(&Self::class_transport())
                        {
                            {
                                let mut list = cargo.base.borrow_mut();
                                let (mut first, weight) = list[0];
                                first.count = 1;
                                list[0] = (first, weight);
                            }
                            TraderCargo::fit_cargo(
                                escort.npc_directives_info_base().ship_archetype.get(),
                                &cargo,
                            );
                            let goods = cargo.base.borrow().clone();
                            for (good, _) in goods {
                                escort.cargo.borrow_mut().push(good);
                            }
                        }
                    }
                }
            }
        }
        let start_position = ships[0].position.get();
        let start_orientation = ships[0].orientation.get();
        let start = Affine3::from_mat3_translation(start_orientation, start_position);
        let mut formation_id = IdString::new();
        if !formation.formation_by_class.get().is_empty() {
            FactionProperties::require(formation.faction.get())
                .get_formation(formation.formation_by_class.get().id, &mut formation_id.id);
        } else if !formation.formation.get().is_empty() {
            formation_id = formation.formation.get();
        }
        if !formation_id.is_empty() && ships.len() > 1 {
            NpcGroups::form_up_ships(ships, Some(Formation::require(formation_id.id)), start);
        }
        let player_ship = (spawn.player_ship() as Rc<dyn Any>)
            .downcast::<PlayerShip>()
            .unwrap_or_else(|_| panic!("Specified cast is not valid."));
        if SpacePop::clamps_attacks(&player_ship, spawn.transform.get().translation) {
            for info in ships.iter() {
                SpacePop::add_encounter_ship(&player_ship, info);
            }
        }
    }
    pub fn update(&self, time: f32) -> bool {
        let first_update = self.last_update_time.get() == -1.0;
        let reroll = first_update || time - self.last_update_time.get() >= self.period.get();
        let system = SystemInfo::require(self.system.get());
        let formations = self.formations.borrow().clone();
        if first_update {
            for formation in formations.iter() {
                self.update_factions(formation);
            }
        }
        let repicks = |formation: &Rc<EncounterFormation>| -> bool {
            match formation.reroll.get() {
                RerollFrequency::Once => first_update,
                RerollFrequency::Synch => reroll,
                RerollFrequency::Every => true,
            }
        };
        for formation in formations.iter() {
            let spawned = formation.spawned.borrow().clone();
            let kept: Vec<ObjectId> = spawned
                .into_iter()
                .filter(|ship| system.find_ship(*ship).is_some())
                .collect();
            *formation.spawned.borrow_mut() = kept;
            if reroll {
                formation.created_since_reroll.set(0);
            }
            if !formation.has_feeling_to_formation.get()
                && repicks(formation)
                && !self.pick_faction(formation)
            {
                return false;
            }
        }
        for formation in formations.iter() {
            if formation.has_feeling_to_formation.get()
                && repicks(formation)
                && !self.pick_faction(formation)
            {
                return false;
            }
        }
        if reroll {
            self.permutation.set(self.permutations.pick());
        }
        self.last_update_time.set(time);
        true
    }
    pub fn spawn(
        &self,
        spawn: &Rc<SpawnLocation>,
        forced: &mut bool,
        density: &[Rc<EncounterDensity>],
    ) -> i32 {
        let ship = (spawn.player_ship() as Rc<dyn Any>)
            .downcast::<PlayerShip>()
            .unwrap_or_else(|_| panic!("Specified cast is not valid."));
        let mut count = 0;
        let references = self.permutations.base.borrow()[self.permutation.get() as usize]
            .0
            .clone();
        let players = SpacePop::affected_players(&ship, spawn.transform.get().translation);
        for reference in references {
            let formation = self.formations.borrow()[reference.formation_index as usize].clone();
            if players.iter().any(|player| {
                let mut attitude = 0.0f32;
                Reputations::get_reputation_group_feelings(
                    player
                        .required_ship()
                        .required_reputation()
                        .get_reputation(),
                    formation.faction.get(),
                    &mut attitude,
                );
                !player.hostile_clamp_on.get() && attitude <= ReputationScale::HOSTILE
            }) {
                continue;
            }
            if ship.is_in_combat() {
                let zone_info =
                    SystemInfo::require(self.system.get()).require_zone(self.zone.get());
                if ship.threat_count.get() as u32
                    >= zone_info.population.max_battle_size.get() as u32
                {
                    continue;
                }
            } else {
                let peace_time = ship.peace_time.get();
                let seconds_in_peace = if peace_time == -1.0 {
                    -1.0f32
                } else {
                    (GameSupport::get_game_time() - peace_time) as f32
                };
                if seconds_in_peace > 0.0 {
                    if seconds_in_peace
                        < SystemInfo::require(self.system.get())
                            .require_zone(self.zone.get())
                            .population
                            .relief_time
                            .get()
                    {
                        continue;
                    }
                } else if peace_time != -1.0 {
                    continue;
                }
            }
            if reference.forced == *forced
                && (formation.allow_simultaneous.get() || formation.spawned.borrow().is_empty())
                && (formation.times_to_create.get() == -1
                    || formation.created_since_reroll.get() < formation.times_to_create.get())
                && formation.faction.get() != ReputationGroupId::none()
            {
                let mut archetypes_found = false;
                let formation_ships = formation.ships.borrow().clone();
                for formation_ship in formation_ships {
                    let archetype = if formation_ship.npc_ship_archetype.get().id == 0 {
                        Factions::pick_npc_ship_archetype(
                            formation.faction.get(),
                            &formation_ship.classes,
                            -1,
                        )
                    } else {
                        let module = ContentModule::current();
                        let archetypes = module.npc_ship_archetypes.borrow();
                        NpcShipArchetype::find(
                            formation_ship.npc_ship_archetype.get().id,
                            &archetypes,
                        )
                    };
                    archetypes_found = archetype.is_some();
                    *formation_ship.archetype.borrow_mut() = archetype;
                    if !archetypes_found {
                        break;
                    }
                }
                if archetypes_found {
                    formation
                        .created_since_reroll
                        .set(formation.created_since_reroll.get().wrapping_add(1));
                    if *forced || self.check_density(spawn.transform.get(), density, &formation) {
                        let mut ships: Vec<Rc<NpcShipInfo>> = Vec::new();
                        let mut created: Vec<Rc<NpcShip>> = Vec::new();
                        let placement = MetaBehaviorRoute::new();
                        self.create_ships(spawn, &placement, &formation, &mut ships);
                        if !ships.is_empty() {
                            let system = SystemInfo::require(self.system.get());
                            if placement.r#type.get() == ArrivalMethod::Object {
                                system.create_ships(
                                    &ships,
                                    placement.home.get(),
                                    Some(&mut created),
                                );
                            } else {
                                system.create_ships(&ships, ObjectId::none(), Some(&mut created));
                                if spawn.nearby {
                                    let handler = (GcsHandlers::require(GcsHandlerKind::Phantom)
                                        as Rc<dyn Any>)
                                        .downcast::<GcsPhantomHandler>()
                                        .unwrap_or_else(|_| panic!("Specified cast is not valid."));
                                    for npc in created.iter() {
                                        handler.add_pending_hail(
                                            npc.get_id(),
                                            SpaceSupport::ANY_PHANTOM.as_ref(),
                                            30,
                                        );
                                    }
                                }
                            }
                            for npc in created.iter() {
                                formation.spawned.borrow_mut().push(npc.get_id());
                            }
                        }
                        count = ships.len() as i32;
                        for info in ships.iter() {
                            info.delete();
                        }
                    }
                }
            }
            if count != 0 && !*forced {
                break;
            }
        }
        count
    }
    pub fn check_density(
        &self,
        spawn_transform: Affine3,
        density: &[Rc<EncounterDensity>],
        formation: &Rc<EncounterFormation>,
    ) -> bool {
        for restriction in density {
            let ship_class = restriction.ship_class.get().id;
            let mut count = 0;
            let ships = formation.ships.borrow().clone();
            for ship in ships {
                if ship.classes.base.borrow().contains(&ship_class)
                    || ship.make_class.base.borrow().contains(&ship_class)
                {
                    count += 1;
                } else if ship.npc_ship_archetype.get().id != 0 {
                    let archetype = {
                        let module = ContentModule::current();
                        let archetypes = module.npc_ship_archetypes.borrow();
                        NpcShipArchetype::require(ship.npc_ship_archetype.get().id, &archetypes)
                    };
                    if archetype.npc_class.base.borrow().contains(&ship_class) {
                        count += 1;
                    }
                }
            }
            let near_count = NpcGroups::count_ships_in_view(
                &SystemInfo::require(self.system.get()),
                spawn_transform,
                NpcRanges::DENSITY,
                NpcRanges::DENSITY_VIEW,
                &[ship_class],
            );
            if count >= 1 && near_count + count > restriction.most_ships.get() {
                return false;
            }
        }
        true
    }
    pub fn select_weights(
        result: &Rc<WeightedVector<ReputationGroupId>>,
        weights: &Rc<WeightedVector<ReputationGroupId>>,
        keys: &Rc<VectorSet<ReputationGroupId>>,
    ) {
        let entries = weights.base.borrow().clone();
        for entry in entries {
            if keys.base.borrow().contains(&entry.0) {
                result.base.borrow_mut().push(entry);
            }
        }
    }
    pub fn select_factions(
        result: &Rc<WeightedVector<ReputationGroupId>>,
        factions: &Rc<WeightedVector<ReputationGroupId>>,
        feeling: FormationFeeling,
        other: ReputationGroupId,
    ) {
        result.base.borrow_mut().clear();
        let entries = factions.base.borrow().clone();
        for entry in entries {
            let matched = if feeling == FormationFeeling::Same {
                entry.0 == other
            } else {
                (Factions::get_attitude(entry.0, other) & Attitude(feeling.0)).0 != 0
            };
            if matched {
                result.base.borrow_mut().push(entry);
            }
        }
    }
    pub fn name_ships(ships: &[Rc<NpcShipInfo>], formation: &Rc<EncounterFormation>) {
        let rank = match ships[0].behavior.borrow().as_ref() {
            Some(behavior) => behavior.meta_behavior_info_base().r#type.get() as u32,
            None => 0,
        };
        let mut name = NpcNameInfo::new_u32_i32_u32_string_id_u32(
            rank,
            ships.len() as i32,
            0,
            StringId::None,
            0,
        );
        let faction = formation.faction.get();
        for (index, ship) in ships.iter().enumerate() {
            name.level = ship.level.get();
            name.ship_archetype = ship.get_ship_archetype();
            let reputation = NpcReputationInfo::new();
            NpcNames::pick_gender(faction, &reputation);
            if NpcNames::create(faction, name, &reputation, true) {
                NpcShipInfo::pick_looks(faction, reputation.gender.get(), ship);
                let instance = &ship.npc_object_info_base().reputation;
                instance.release();
                let mut object = instance.object.borrow().clone();
                NpcReputation::create(&reputation, &mut object);
                *instance.object.borrow_mut() = object;
            }
            if index == 0 {
                NpcNames::get_formation_designation(&reputation.name, &mut name.first_name);
                let mut last_name = name.last_name as i32;
                NpcNames::get_formation_number(&reputation.name, &mut last_name);
                name.last_name = last_name as u32;
            }
            name.number = name.number.wrapping_add(1);
        }
    }
    pub fn set_difficulty(&self, level: i32) {
        if self.difficulty.get() != -1 {
            return;
        }
        self.difficulty.set(level);
        let formations = self.formations.borrow().clone();
        for formation in formations {
            let ships = formation.ships.borrow().clone();
            for ship in ships {
                if !ship.classes.base.borrow().is_empty() {
                    let ship_difficulty = ship.difficulty.get().wrapping_add(self.difficulty.get());
                    let name = format!(
                        "diff{}",
                        if ship_difficulty < 1 {
                            1
                        } else {
                            ship_difficulty
                        }
                    );
                    ship.classes.add_unique(&NicknameId::create(Some(&name)));
                }
            }
        }
    }
    pub fn read(&self, ini: &mut IniReader) {
        while ini.read_header() {
            if ini.is_header("EncounterFormation") {
                let formation = EncounterFormation::new_ini(ini);
                self.formations.borrow_mut().push(formation);
            } else if ini.is_header("Creation") {
                self.read_creation(ini);
            }
        }
        if self.permutations.base.borrow().is_empty() {
            let mut all = Vec::new();
            let formation_count = self.formations.borrow().len() as u32;
            for formation_index in 0..formation_count {
                let entry = EncounterFormationReference {
                    formation_index: formation_index as i32,
                    forced: false,
                };
                all.push(entry);
            }
            self.permutations.base.borrow_mut().push((all, 1.0));
        }
    }
    pub fn read_creation(&self, ini: &mut IniReader) {
        let mut formations: Vec<EncounterFormationReference> = Vec::new();
        let mut entry = EncounterFormationReference::default();
        let space = ' ' as u16;
        let plus = '+' as u16;
        let star = '*' as u16;
        let zero = '0' as u16;
        let nine = '9' as u16;
        while ini.read_value() {
            formations.clear();
            if !ini.is_value("permutation") {
                continue;
            }
            let text: Vec<u16> = ini.get_string(0).encode_utf16().collect();
            let length = text.len();
            let mut character_index = 0;
            while character_index < length && text[character_index] == space {
                character_index += 1;
            }
            entry.forced = false;
            entry.formation_index = FloatConversion::double_to_int(IniText::parse_number(
                &String::from_utf16_lossy(&text[character_index..]),
            ));
            formations.push(entry);
            while character_index < length
                && text[character_index] >= zero
                && text[character_index] <= nine
            {
                character_index += 1;
            }
            while character_index < length {
                while character_index < length
                    && (text[character_index] == space || text[character_index] == plus)
                {
                    character_index += 1;
                }
                if character_index == length {
                    break;
                }
                if text[character_index] == star {
                    if let Some(last) = formations.last_mut() {
                        last.forced = true;
                    }
                    character_index += 1;
                    continue;
                }
                if text[character_index] < zero || text[character_index] > nine {
                    character_index += 1;
                    continue;
                }
                entry.formation_index = FloatConversion::double_to_int(IniText::parse_number(
                    &String::from_utf16_lossy(&text[character_index..]),
                ));
                entry.forced = false;
                formations.push(entry);
                while character_index < length
                    && text[character_index] >= zero
                    && text[character_index] <= nine
                {
                    character_index += 1;
                }
            }
            let weight = ini.get_int(1) as f32;
            self.permutations
                .base
                .borrow_mut()
                .push((formations.clone(), weight));
            if !ini.is_empty(2) {
                self.period.set(ini.get_int(2) as f32);
            }
        }
    }
}
