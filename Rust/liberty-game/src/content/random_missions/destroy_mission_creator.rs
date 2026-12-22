use crate::GameRandom;
use crate::common::ClientId;
use crate::common::FormattedText;
use crate::common::MissionVendorOfferDescription;
use crate::common::ObjectId;
use crate::common::ReputationGroupId;
use crate::common::StringId;
use crate::common::SystemId;
use crate::common::WeightedVector;
use crate::content::ContentModule;
use crate::content::CountedReference;
use crate::content::IReferenceCounted;
use crate::content::MissionCreationResult;
use crate::content::MissionCreator;
use crate::content::MissionCreatorBase;
use crate::content::MissionParameters;
use crate::content::VectorSet;
use crate::content::bases::BaseInfo;
use crate::content::docking::GateLocks;
use crate::content::encounters::EncounterDescription;
use crate::content::mission_creator_destruct;
use crate::content::players::ContentPlayer;
use crate::content::random_missions::DestroyMissionInfo;
use crate::content::random_missions::FactionLegality;
use crate::content::random_missions::FactionProperties;
use crate::content::random_missions::MissionBoard;
use crate::content::random_missions::RandomMissionInfo;
use crate::content::random_missions::VignetteParameters;
use crate::content::random_missions::VignetteTables;
use crate::content::random_missions::ZoneList;
use crate::content::systems::SystemInfo;
use crate::content::systems::SystemPaths;
use crate::server::ConnectionType;
use crate::server::ControllersCreateParameters;
use crate::server::GameApi;
use crate::server::Reputations;
use crate::server::space::StarSystems;
use crate::server::space::StarSystemsZoneEnumerator;
use crate::server::space::Zones;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use std::any::Any;
use std::rc::Rc;
use std::rc::Weak;

pub struct DestroyMissionCreator {
    pub this: Weak<Self>,
    pub base: MissionCreatorBase,
    info: Rc<CountedReference<DestroyMissionInfo>>,
}

impl DestroyMissionCreator {
    pub const TRAVEL_SPEED: f32 = 300.0;
    pub const ZONE_TIME: f32 = 10.0;
    pub const LANE_TIME: f32 = 10.0;
    pub const JUMP_TIME: f32 = 45.0;
    pub const BASE_RANGE: f32 = 90.0;
    pub const RANGE_PER_PLAYER: f32 = 30.0;
    pub const MAX_RANGE: f32 = 300.0;
    pub const ENEMY_RADIUS: f32 = 7500.0;
    pub const ENEMY_REPUTATION: f32 = -0.2;
    pub const REWARD_REPUTATION: f32 = 0.15;
    pub const HIT_REPUTATION: f32 = -0.15;
    pub const NO_POSITION: f32 = 1.0e10;
    pub const IDS_OFFER_SYSTEM: StringId = StringId(1844);
    pub const IDS_OFFER_FACTION: StringId = StringId(1834);
    pub const IDS_UNREACHABLE: StringId = StringId(1856);
    pub const MAX_ZONES: u32 = 256;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: MissionCreatorBase::new(),
            info: CountedReference::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn new_info(&self) {
        self.info.release();
        *self.info.object.borrow_mut() = Some(DestroyMissionInfo::new());
    }
    fn finish(&self) -> MissionCreationResult {
        let info = self.info.required();
        let parameters = VignetteParameters::new();
        parameters.offer_group.set(info.base.offer_group.get());
        parameters.enemy_group.set(info.base.enemy_group.get());
        parameters.reward.set(info.base.reward.get());
        parameters
            .reputation_reward
            .set(info.base.reputation_reward.get());
        parameters
            .reputation_hit
            .set(info.base.reputation_hit.get());
        parameters.offer_base.set(info.base.offer_base.get());
        parameters.difficulty.set(info.base.difficulty.get());
        parameters.zone.set(info.objective_zone.get());
        parameters.position.set(info.objective_position.get());
        parameters.player.set(info.base.player.get());
        parameters.system.set(info.base.system.get());
        let encounter: Rc<CountedReference<dyn EncounterDescription>> = CountedReference::new();
        GameRandom::seed(info.random_seed.get());
        let generator = ContentModule::current()
            .vignette_generator
            .borrow()
            .clone()
            .expect("The content module has no vignette generator.");
        if generator.create(&parameters, &encounter, &info.tree_path) {
            info.encounters
                .borrow_mut()
                .push(CountedReference::new_target(Some(encounter.required())));
            info.base
                .text
                .copy_from(&encounter.required().encounter_description_base().title);
        }
        let result = if info.encounters.borrow().is_empty() {
            MissionCreationResult::NoEncounter
        } else {
            MissionCreationResult::Created
        };
        encounter.release();
        result
    }
    fn is_blocked(&self, origin: SystemId, destination: SystemId, player: ClientId) -> bool {
        if origin == destination {
            return false;
        }
        if origin == SystemId::none()
            || destination == SystemId::none()
            || player == ClientId::none()
        {
            return true;
        }
        let locked = VectorSet::new();
        GateLocks::get_locked_gates(player, &locked);
        let mut system = origin;
        while system != destination {
            let gate = SystemPaths::get_next_jump(
                system,
                destination,
                self.info.required().base.jump_preference.get(),
            );
            if gate == ObjectId::none() || locked.contains(&gate) {
                return true;
            }
            SystemPaths::get_jump_destination(system, gate, &mut system);
        }
        false
    }
    fn find_zones(
        &self,
        system: &Rc<SystemInfo>,
        position: Vector,
        range: f32,
        zones: &Rc<VectorSet<u32>>,
    ) {
        if range <= 0.0 {
            return;
        }
        let mut found = vec![0u32; Self::MAX_ZONES as usize];
        let mut count: u32 = 0;
        StarSystems::in_zones(
            system.get_id(),
            position,
            Self::TRAVEL_SPEED * range,
            &mut found,
            Self::MAX_ZONES,
            &mut count,
        );
        for zone_index in 0..count {
            let zone = system.find_zone(found[zone_index as usize]);
            if let Some(zone) = zone
                && (zone.lawful_missions.get() || zone.unlawful_missions.get())
            {
                zones.add_unique(&found[zone_index as usize]);
            }
        }
    }
    fn find_lane_zones(
        &self,
        player: ClientId,
        system: &Rc<SystemInfo>,
        position: Vector,
        range: f32,
        zones: &Rc<VectorSet<u32>>,
    ) {
        if range <= Self::LANE_TIME {
            return;
        }
        let lanes = VectorSet::new();
        system.find_lanes(position, Self::TRAVEL_SPEED * range, &lanes);
        let lanes = lanes.base.borrow().clone();
        for lane in lanes {
            let start_distance = (lane.start.get() - position).magnitude_squared();
            let end_distance = (lane.end.get() - position).magnitude_squared();

            let (distance, exit) = if start_distance < end_distance {
                (start_distance.sqrt(), lane.end.get())
            } else {
                (end_distance.sqrt(), lane.start.get())
            };
            if distance > 0.0 {
                let time_left = range - distance / Self::TRAVEL_SPEED - Self::LANE_TIME;
                if time_left > 0.0 {
                    self.find_reachable_zones(player, system, exit, time_left, zones);
                }
            }
        }
    }
    fn find_gate_zones(
        &self,
        player: ClientId,
        system: &Rc<SystemInfo>,
        position: Vector,
        range: f32,
        zones: &Rc<VectorSet<u32>>,
    ) {
        if range <= Self::JUMP_TIME {
            return;
        }
        let preference = FactionProperties::require(self.info.required().base.offer_group.get())
            .jump_preference
            .get();
        let connections = system.connections.borrow().clone();
        for connection in connections {
            let distance = (position - connection.position.get()).magnitude();
            if distance <= 0.0
                || (preference != ConnectionType::Any && preference != connection.r#type.get())
            {
                continue;
            }
            let time_left = range - distance / Self::TRAVEL_SPEED - Self::JUMP_TIME;
            if time_left <= 0.0 || GateLocks::is_gate_locked(player, connection.destination.get()) {
                continue;
            }
            let destination = SystemInfo::require(connection.system.get());
            MissionBoard::load_pending_system(destination.get_id());
            let gates = destination.connections.borrow().clone();
            for gate in gates {
                if gate.object.get() == connection.destination.get() {
                    let exit = gate.position.get();
                    if exit.x != Self::NO_POSITION
                        && exit.y != Self::NO_POSITION
                        && exit.z != Self::NO_POSITION
                    {
                        self.find_reachable_zones(player, &destination, exit, time_left, zones);
                    }
                    break;
                }
            }
        }
    }
    fn find_reachable_zones(
        &self,
        player: ClientId,
        system: &Rc<SystemInfo>,
        position: Vector,
        range: f32,
        zones: &Rc<VectorSet<u32>>,
    ) {
        let range = range - Self::ZONE_TIME;
        self.find_zones(system, position, range, zones);
        self.find_lane_zones(player, system, position, range, zones);
        self.find_gate_zones(player, system, position, range, zones);
    }
    fn find_objective_zone(
        &self,
        player: ClientId,
        system: &Rc<SystemInfo>,
        position: Vector,
        range: f32,
    ) -> u32 {
        MissionBoard::load_pending_system(system.get_id());
        let zones = VectorSet::new();
        self.find_reachable_zones(player, system, position, range, &zones);
        let candidates = zones.base.borrow().clone();
        let mut kept = Vec::new();
        for id in candidates {
            let zone = SystemInfo::require(Zones::get_system(id)).require_zone(id);
            let legality = FactionProperties::require(self.info.required().base.offer_group.get())
                .legality
                .get();
            let remove = !(!ContentModule::current().objective_zones.contains(&id)
                && ((legality == FactionLegality::Lawful && zone.lawful_missions.get())
                    || (legality == FactionLegality::Unlawful && zone.unlawful_missions.get())));
            if !remove {
                kept.push(id);
            }
        }
        if kept.is_empty() {
            *zones.base.borrow_mut() = kept;
            return 0;
        }
        let objective_zone = kept[GameRandom::element_index(&kept) as usize];
        *zones.base.borrow_mut() = kept;
        if self.is_blocked(system.get_id(), Zones::get_system(objective_zone), player) {
            return 0;
        }
        objective_zone
    }
    fn find_enemy_group(
        &self,
        system: &Rc<SystemInfo>,
        position: Vector,
        group: ReputationGroupId,
    ) -> ReputationGroupId {
        MissionBoard::load_pending_system(system.get_id());
        let groups = VectorSet::new();
        let mut found = vec![0u32; Self::MAX_ZONES as usize];
        let mut count: u32 = 0;
        StarSystems::in_zones(
            system.get_id(),
            position,
            Self::ENEMY_RADIUS,
            &mut found,
            Self::MAX_ZONES,
            &mut count,
        );
        for zone_index in 0..count {
            Self::add_enemy_groups(
                &Self::require_population(found[zone_index as usize]),
                group,
                &groups,
            );
        }
        if groups.base.borrow().is_empty() {
            let zones = ZoneList::new();
            let enumerator: Rc<dyn StarSystemsZoneEnumerator> = zones.clone();
            StarSystems::enumerate_zones(system.get_id(), &enumerator);
            let list = zones.zones.borrow().clone();
            for zone in list {
                Self::add_enemy_groups(&Self::require_population(zone), group, &groups);
            }
        }
        let groups = groups.base.borrow().clone();
        if groups.is_empty() {
            ReputationGroupId::none()
        } else {
            groups[GameRandom::element_index(&groups) as usize]
        }
    }
    fn require_population(zone: u32) -> Rc<WeightedVector<ReputationGroupId>> {
        let mut population = None;
        Zones::get_population(zone, &mut population);
        population.unwrap_or_else(|| panic!("The zone {} is not known.", zone))
    }
    pub fn add_enemy_groups(
        population: &Rc<WeightedVector<ReputationGroupId>>,
        group: ReputationGroupId,
        groups: &Rc<VectorSet<ReputationGroupId>>,
    ) {
        let entries = population.base.borrow().clone();
        for (faction, _) in entries {
            if faction == ReputationGroupId::nomads() {
                continue;
            }
            let mut reputation: f32 = 0.0;
            Reputations::get_reputation_group_other_feelings(group, faction, &mut reputation);
            if reputation <= Self::ENEMY_REPUTATION {
                groups.add_unique(&faction);
            }
        }
    }
}

impl MissionCreator for DestroyMissionCreator {
    fn mission_creator_base(&self) -> &MissionCreatorBase {
        &self.base
    }
    fn mission_creator_rc(&self) -> Rc<dyn MissionCreator> {
        self.rc()
    }
    fn create(
        &self,
        parameters: MissionParameters,
        create_parameters: &mut Option<Rc<dyn ControllersCreateParameters>>,
    ) -> MissionCreationResult {
        let mut result = MissionCreationResult::NoZone;
        self.new_info();
        let info = self.info.required();
        info.random_seed.set(GameRandom::next(i32::MAX));
        GameRandom::seed(info.random_seed.get());
        info.base.player.set(parameters.client);
        info.base.offer_base.set(parameters.base_2);
        info.base.offer_group.set(parameters.faction);
        info.base.difficulty.set(parameters.difficulty);
        info.base.reward.set(VignetteTables::get_mission_reward(
            info.base.difficulty.get(),
        ));
        info.base.reputation_reward.set(Self::REWARD_REPUTATION);
        info.base.reputation_hit.set(Self::HIT_REPUTATION);
        let mut position = Vector::default();
        BaseInfo::require(info.base.offer_base.get()).find_dock_object(&mut position);
        let system = ContentPlayer::require(info.base.player.get()).required_system();
        MissionBoard::load_pending_system(system.get_id());
        let mut range = Self::BASE_RANGE;
        if !GameApi::single_player() {
            let others = (ContentPlayer::require(info.base.player.get())
                .required_system()
                .get_players()
                .base
                .borrow()
                .len() as i32)
                .wrapping_sub(1);
            range = others as f32 * Self::RANGE_PER_PLAYER + Self::BASE_RANGE;
            if range > Self::MAX_RANGE {
                range = Self::MAX_RANGE;
            }
        }
        let zone = self.find_objective_zone(info.base.player.get(), &system, position, range);
        if zone != 0 {
            ContentModule::current().objective_zones.add_unique(&zone);
            info.base.system.set(Zones::get_system(zone));
            let destination = SystemInfo::require(info.base.system.get());
            info.objective_zone.set(zone);
            info.objective_position.set(Zones::get_position(zone));
            info.base.enemy_group.set(self.find_enemy_group(
                &destination,
                info.objective_position.get(),
                info.base.offer_group.get(),
            ));
            if info.base.enemy_group.get() == ReputationGroupId::none() {
                let mut base_system = SystemId::none();
                GameApi::get_system(&mut base_system, info.base.offer_base.get());
                let home = SystemInfo::get(base_system);
                if let Some(home) = home {
                    info.base.enemy_group.set(self.find_enemy_group(
                        &home,
                        Vector::new(0.0, 0.0, 0.0),
                        info.base.offer_group.get(),
                    ));
                }
            }
            result = if info.base.enemy_group.get() != ReputationGroupId::none() {
                self.finish()
            } else {
                MissionCreationResult::NoEnemyFaction
            };
        }
        *create_parameters = self
            .info
            .object
            .borrow()
            .clone()
            .map(|object| object as Rc<dyn ControllersCreateParameters>);
        result
    }
    fn load(
        &self,
        ini: &mut IniReader,
        parameters: &mut Option<Rc<dyn ControllersCreateParameters>>,
        player: ClientId,
    ) -> bool {
        let mut loaded = false;
        let position = ini.position();
        ini.reset();
        self.new_info();
        self.info.required().base.player.set(player);
        while ini.read_header() {
            if ini.is_header("RandomMission") {
                while ini.read_value() {
                    self.info.required().read_value(ini);
                }
                loaded = self.finish() == MissionCreationResult::Created;
            }
        }
        ini.set_position(position);
        *parameters = self
            .info
            .object
            .borrow()
            .clone()
            .map(|object| object as Rc<dyn ControllersCreateParameters>);
        loaded
    }
    fn destroy_parameters(&self) {}
    fn describe(
        &self,
        parameters: Option<&Rc<dyn ControllersCreateParameters>>,
        description: &Rc<MissionVendorOfferDescription>,
    ) {
        let offer = parameters
            .cloned()
            .map(|parameters| {
                (parameters as Rc<dyn Any>)
                    .downcast::<DestroyMissionInfo>()
                    .unwrap_or_else(|_| panic!("Specified cast is not valid."))
            })
            .expect("There is no mission to describe.");
        description.base_2.set(offer.base.offer_base.get());
        let first = offer.encounters.borrow()[0].clone();
        description.mission_type.set(
            first
                .required()
                .encounter_description_base()
                .mission_type
                .get(),
        );
        description
            .destination
            .begin_mad_lib(Self::IDS_OFFER_SYSTEM);
        description
            .destination
            .append_system(self.info.required().base.system.get());
        let mut name = StringId::None;
        description.title.begin_mad_lib(Self::IDS_OFFER_FACTION);
        Reputations::get_group_name(offer.base.offer_group.get(), &mut name);
        description.title.append_string(name);
        description.text.copy_from(&offer.base.text);
        description.reward.set(offer.base.reward.get() as u32);
        description.client.set(offer.base.player.get());
    }
    fn accept(&self, text: &Rc<FormattedText>) -> bool {
        let mut system = SystemId::none();
        GameApi::get_system(&mut system, self.info.required().base.offer_base.get());
        let info = self.info.required();
        if system != info.base.system.get()
            && self.is_blocked(system, info.base.system.get(), info.base.player.get())
        {
            text.begin_mad_lib(Self::IDS_UNREACHABLE);
            return false;
        }
        true
    }
    fn destruct(&self) {
        self.info.release();
        mission_creator_destruct(self);
    }
}

impl IReferenceCounted for DestroyMissionCreator {
    fn reference_count(&self) -> i32 {
        crate::content::mission_creator_eference_count(self)
    }
    fn set_reference_count(&self, value: i32) {
        crate::content::mission_creator_set_reference_count(self, value)
    }
    fn delete(&self) {
        crate::content::mission_creator_delete(self)
    }
}
