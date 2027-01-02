use crate::GameRandom;
use crate::common::IdString;
use crate::common::ObjectId;
use crate::common::ReputationGroupId;
use crate::content::DirectiveList;
use crate::content::Factions;
use crate::content::NpcDespawnTime;
use crate::content::NpcDirectives;
use crate::content::NpcNameInfo;
use crate::content::NpcNames;
use crate::content::NpcObjectInfo;
use crate::content::NpcReputation;
use crate::content::NpcReputationInfo;
use crate::content::NpcShipInfo;
use crate::content::PathDirection;
use crate::content::RandomEncounterParameters;
use crate::content::RandomEncounterParametersBase;
use crate::content::ShipClasses;
use crate::content::SystemZone;
use crate::content::VectorSet;
use crate::content::WeightedList;
use crate::content::directives::NpcDelayDirective;
use crate::content::directives::NpcDirectiveBase;
use crate::content::directives::NpcDirectiveType;
use crate::content::meta_behaviors::MetaBehaviorInfo;
use crate::content::meta_behaviors::MetaBehaviorParameters;
use crate::content::meta_behaviors::MetaBehaviorRoute;
use crate::content::meta_behaviors::MetaBehaviorType;
use crate::content::players::format_fixed_6;
use crate::content::random_encounter_parameters_spawn;
use crate::content::space::NpcArrivals;
use crate::content::space::NpcGroups;
use crate::server::ShipAiDirectivePriority;
use crate::server::ShipAiSquadWait;
use crate::server::space::SpaceObjects;
use glam::{Affine3, Mat3, Vec3};
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::f32::consts::PI;
use std::rc::Rc;
use std::rc::Weak;

pub struct TradeLaneAttackParameters {
    pub this: Weak<Self>,
    pub base: RandomEncounterParametersBase,
    pub attack_chance: Cell<i32>,
    pub attack_chance_read_in: Cell<i32>,
    pub direction: Cell<PathDirection>,
    pub entry_ring: Cell<ObjectId>,
    pub next_ring: Cell<ObjectId>,
    pub target_ring: Cell<ObjectId>,
    pub zone: RefCell<Option<Rc<SystemZone>>>,
}

impl TradeLaneAttackParameters {
    pub const NAME: &str = "TLParams";
    pub const ARRIVAL_RANGE: f32 = 2000.0;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: RandomEncounterParametersBase::new(),
            attack_chance: Cell::new(20),
            attack_chance_read_in: Cell::new(20),
            direction: Cell::new(PathDirection::Forward),
            entry_ring: Cell::new(ObjectId::default()),
            next_ring: Cell::new(ObjectId::default()),
            target_ring: Cell::new(ObjectId::default()),
            zone: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn required_zone(&self) -> Rc<SystemZone> {
        self.zone.borrow().clone().expect("The attack has no zone.")
    }
    fn delete_ships(ships: &[Rc<NpcShipInfo>]) {
        for ship in ships {
            ship.delete();
        }
    }
    pub fn create_ships_transform_i32_directive_list_list_list(
        &self,
        spawn: Affine3,
        count: i32,
        directives: &Rc<DirectiveList>,
        classes: Option<&[Rc<VectorSet<u32>>]>,
        mut names: Option<&mut Vec<String>>,
    ) {
        let base = &self.base;
        let group_index = base.groups.pick();
        if group_index == -1 {
            return;
        }
        let group = base.groups.base.borrow()[group_index as usize].0.clone();
        let mut count = count;
        if count == -1 {
            count = GameRandom::range(group.min_ships.get(), group.max_ships.get()) as i32;
        }
        group.ship_count.set(count);
        let faction = base.faction.get();
        let mut ships: Vec<Rc<NpcShipInfo>> = Vec::new();
        let mut ship_index = 0;
        while ship_index < group.ship_count.get() {
            let info = NpcShipInfo::new();
            let mut nickname = info.nickname();
            self.get_ship_name(&mut nickname, names.as_deref_mut());
            info.set_nickname(nickname);
            info.base.controller.set(base.controller.get());
            info.position.set(spawn.translation);
            info.orientation.set(spawn.matrix3);
            info.despawn_time.set(NpcDespawnTime::IN_WING);
            let labels = base.labels.borrow().clone();
            for id in labels {
                info.labels.borrow_mut().push(id);
            }
            let choice = match classes {
                None => {
                    let choice_index = group.choices.pick();
                    if choice_index == -1 {
                        info.delete();
                        ship_index += 1;
                        continue;
                    }
                    group.choices.base.borrow()[choice_index as usize].0.clone()
                }
                Some(classes) => classes[ship_index as usize].clone(),
            };
            let Some(ship_archetype) = Factions::pick_npc_ship_archetype(faction, &choice, -1)
            else {
                info.delete();
                ship_index += 1;
                continue;
            };
            let reputation = NpcReputationInfo::new();
            NpcNames::pick_gender(faction, &reputation);
            if NpcNames::create(faction, NpcNameInfo::new(), &reputation, true) {
                NpcShipInfo::pick_looks(faction, reputation.gender.get(), &info);
                NpcShipInfo::apply_archetype(
                    &info,
                    Some(&ship_archetype),
                    Some(base.pilot.get()),
                    None,
                );
                info.personality.job.scan_chance.set(1.0);
                info.base.base.reputation.release();
                let mut object = info.base.base.reputation.object.borrow().clone();
                NpcReputation::create(&reputation, &mut object);
                *info.base.base.reputation.object.borrow_mut() = object;
            }
            info.level.set(ship_archetype.level.get());
            info.base.directives.copy_from(directives);
            ships.push(info);
            ship_index += 1;
        }
        let path = self.required_zone().get_path();
        let Some(path) = path.filter(|_| !ships.is_empty()) else {
            Self::delete_ships(&ships);
            return;
        };
        let mut segments = Vec::new();
        path.get_zone_segments(self.required_zone().zone, &mut segments);
        if segments.is_empty() {
            Self::delete_ships(&ships);
            return;
        }
        let segment = segments[GameRandom::index(segments.len() as i32) as usize];
        let route = MetaBehaviorRoute::new();
        *route.patrol.path.borrow_mut() = Some(path.clone());
        route
            .patrol
            .path_direction
            .set(if GameRandom::index(2) != 0 {
                PathDirection::Forward
            } else {
                PathDirection::Backward
            });
        route.patrol.path_start.set(
            if route.patrol.path_direction.get() == PathDirection::Forward {
                segment.1 as i32
            } else {
                segment.0 as i32
            },
        );
        let leader = ships[0].clone();
        let behavior = MetaBehaviorParameters::new_type_owner(MetaBehaviorType::PatrolPath, None);
        *leader.behavior.borrow_mut() = Some(behavior.clone() as Rc<dyn MetaBehaviorInfo>);
        behavior.route.copy_from(&route);
        *behavior.zone.borrow_mut() = Some(vec![self.required_zone().zone]);
        NpcArrivals::set_npc_route(&self.required_system(), &behavior.route, &leader);
        let formation = group.formation.borrow().clone();
        NpcGroups::form_up_ships(&ships, formation, spawn);
        let mut created = Vec::new();
        self.required_system()
            .create_ships(&ships, ObjectId::none(), Some(&mut created));
        for ship in &created {
            NpcDelayDirective::resume_squad_wait(&(ship.clone() as Rc<dyn NpcDirectives>));
        }
        #[cfg(feature = "testing")]
        crate::TestServer::lane_attackers(&created);
        Self::delete_ships(&ships);
    }
}

impl RandomEncounterParameters for TradeLaneAttackParameters {
    fn random_encounter_parameters_base(&self) -> &RandomEncounterParametersBase {
        &self.base
    }
    fn random_encounter_parameters_rc(&self) -> Rc<dyn RandomEncounterParameters> {
        self.rc()
    }
    fn dump(&self, file: &mut String) {
        file.push_str("encounter_type = TL_Attack\r\n");
        file.push_str(&format!(
            "tl_attack_chance = {}\r\n",
            self.attack_chance.get()
        ));
        file.push_str(&format!(
            "tl_attack_chance_read_in = {}\r\n",
            self.attack_chance_read_in.get()
        ));
        let groups = self.base.groups.base.borrow().clone();
        for (group, _) in &groups {
            file.push_str(&format!(
                "{} = {}, {}, {}, {}",
                "saved_formation",
                group.name.get().id,
                format_fixed_6(group.weight.get()),
                group.min_ships.get(),
                group.max_ships.get()
            ));
            let choices = group.choices.base.borrow().clone();
            for (classes, weight) in &choices {
                let mut ship_class = IdString::new();
                let values = classes.base.borrow().clone();
                ShipClasses::pick(&mut ship_class, &values);
                file.push_str(&format!(", {}, {}", ship_class.id, format_fixed_6(*weight)));
            }
            file.push_str("\r\n");
        }
        if self.base.min_encounters.get() != 0 {
            if self.base.max_encounters.get() == 0 {
                self.base.max_encounters.set(groups.len() as i32);
            }
            file.push_str(&format!(
                "num_forms = {}, {}\r\n",
                self.base.min_encounters.get(),
                self.base.max_encounters.get()
            ));
        }
        if self.target_ring.get() != ObjectId::none() {
            file.push_str(&format!(
                "target_tradelane = {}\r\n",
                self.target_ring.get()
            ));
        }
        let target_name = self.target_name();
        if !target_name.is_empty() {
            file.push_str(&format!("target_ship_name = {}\r\n", target_name));
        }
        if self.base.faction.get() != ReputationGroupId::none() {
            file.push_str(&format!("attacker_rep = {}\r\n", self.base.faction.get()));
        }
        if self.base.pilot.get().id != 0 {
            file.push_str(&format!("pilot_id = {}\r\n", self.base.pilot.get().id));
        }
    }
    fn spawn(&self, now: bool) {
        SpaceObjects::drain_shields(self.target_ring.get());
        if now {
            random_encounter_parameters_spawn(self, true);
            return;
        }
        let base = &self.base;
        let mut position = Vec3::default();
        let mut orientation = Mat3::default();
        base.ship_counter.set(0);
        SpaceObjects::get_location_orientation(
            base.target_ship.get(),
            &mut position,
            &mut orientation,
        );
        let choices = WeightedList::<Vec3>::new();
        choices
            .base
            .borrow_mut()
            .extend(base.spawns.base.borrow().iter().copied());
        let half_turn = Mat3::from_rotation_y(PI);
        let directives = DirectiveList::new();
        let required = NpcDirectiveBase::require(NpcDirectiveType::Delay);
        let directive = (required.clone() as Rc<dyn Any>)
            .downcast::<NpcDelayDirective>()
            .unwrap_or_else(|_| panic!("Specified cast is not valid."));
        directive.set_delay(25.0);
        *directive.operation.squad_wait.borrow_mut() =
            Some(ShipAiSquadWait::new(Self::ARRIVAL_RANGE));
        directive
            .operation
            .base
            .fire_weapons
            .set(ShipAiDirectivePriority::MayFight);
        directives.base.borrow_mut().push(required);
        let mut spawn_at = Affine3::IDENTITY;
        let mut encounter_index = 0;
        while encounter_index < base.encounters.get() {
            let choice = choices.pick();
            if choice == -1 {
                break;
            }
            let offset = choices.base.borrow()[choice as usize].0;
            spawn_at.translation = position + orientation * offset;
            choices.base.borrow_mut().remove(choice as usize);
            spawn_at.matrix3 = half_turn * orientation;
            self.create_ships_transform_i32_directive_list_list_list(
                spawn_at,
                -1,
                &directives,
                None,
                None,
            );
            encounter_index += 1;
        }
        base.encounters.set(0);
    }
}
