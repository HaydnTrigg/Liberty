use crate::GameRandom;
use crate::common::IdString;
use crate::common::ObjectId;
use crate::common::ReputationGroupId;
use crate::content::DirectiveList;
use crate::content::Factions;
use crate::content::Formation;
use crate::content::NameLimits;
use crate::content::NpcDespawnTime;
use crate::content::NpcNameInfo;
use crate::content::NpcNames;
use crate::content::NpcObjectInfo;
use crate::content::NpcReputation;
use crate::content::NpcReputationInfo;
use crate::content::NpcShipInfo;
use crate::content::ShipClasses;
use crate::content::SpaceGeometry;
use crate::content::VectorSet;
use crate::content::WeightedList;
use crate::content::WeightedShipClasses;
use crate::content::directives::NpcDirectiveBase;
use crate::content::directives::NpcDirectiveType;
use crate::content::directives::npc_goto_directive_of;
use crate::content::players::ContentPlayer;
use crate::content::space::NpcGroups;
use crate::content::systems::SystemInfo;
use crate::server::ShipAiDirectivePriority;
use crate::server::space::SpaceObjects;
use crate::server::space::SpaceObjectsPositionSelectionType;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Clone, Copy)]
pub struct ShipOrders<'a> {
    pub directives: &'a Rc<DirectiveList>,
    pub priority: ShipAiDirectivePriority,
}

pub struct RandomEncounterParametersBase {
    pub system: RefCell<Option<Rc<SystemInfo>>>,
    pub controller: Cell<u32>,
    pub player: RefCell<Option<Rc<ContentPlayer>>>,
    pub faction: Cell<ReputationGroupId>,
    pub pilot: Cell<IdString>,
    pub labels: RefCell<Vec<u32>>,
    pub spawns: Rc<WeightedList<Vector>>,
    pub ships_created: Cell<i32>,
    pub encounters: Cell<i32>,
    pub min_encounters: Cell<i32>,
    pub max_encounters: Cell<i32>,
    pub groups: Rc<WeightedList<Rc<RandomEncounterParametersShipGroup>>>,
    pub target_name: RefCell<String>,
    pub target: Cell<ObjectId>,
    pub target_ship: Cell<ObjectId>,
    pub launch_object: Cell<ObjectId>,
    pub spawn_angle: Cell<f32>,
    pub spawn_distance: Cell<f32>,
    pub empty_radius: Cell<i32>,
    pub ship_counter: Cell<i32>,
}

impl RandomEncounterParametersBase {
    pub fn new() -> Self {
        Self {
            system: RefCell::new(None),
            controller: Cell::new(0),
            player: RefCell::new(None),
            faction: Cell::new(ReputationGroupId::none()),
            pilot: Cell::new(IdString::new()),
            labels: RefCell::new(Vec::new()),
            spawns: WeightedList::new(),
            ships_created: Cell::new(0),
            encounters: Cell::new(0),
            min_encounters: Cell::new(0),
            max_encounters: Cell::new(0),
            groups: WeightedList::new(),
            target_name: RefCell::new(String::new()),
            target: Cell::new(ObjectId::default()),
            target_ship: Cell::new(ObjectId::default()),
            launch_object: Cell::new(ObjectId::default()),
            spawn_angle: Cell::new(MathConstants::PI / 2.0),
            spawn_distance: Cell::new(2500.0),
            empty_radius: Cell::new(7),
            ship_counter: Cell::new(0),
        }
    }
    fn delete_ships(ships: &[Rc<NpcShipInfo>]) {
        for ship in ships {
            ship.delete();
        }
    }
}

impl Default for RandomEncounterParametersBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait RandomEncounterParameters: Any {
    fn random_encounter_parameters_base(&self) -> &RandomEncounterParametersBase;
    fn random_encounter_parameters_rc(&self) -> Rc<dyn RandomEncounterParameters>;
    fn dump(&self, file: &mut String);
    fn get_ship_name(&self, name: &mut String, names: Option<&mut Vec<String>>) {
        let base = self.random_encounter_parameters_base();
        match names {
            None => {
                *name = format!("rand_enc_ship_{}", base.ship_counter.get());
                base.ship_counter
                    .set(base.ship_counter.get().wrapping_add(1));
            }
            Some(names) => {
                *name = NameLimits::cut(Some(&names[0]), NameLimits::NICKNAME).unwrap_or_default();
                names.remove(0);
            }
        }
    }
    fn required_system(&self) -> Rc<SystemInfo> {
        self.random_encounter_parameters_base()
            .system
            .borrow()
            .clone()
            .expect("The encounter has no system.")
    }
    fn required_player(&self) -> Rc<ContentPlayer> {
        self.random_encounter_parameters_base()
            .player
            .borrow()
            .clone()
            .expect("The encounter has no player.")
    }
    fn target_name(&self) -> String {
        self.random_encounter_parameters_base()
            .target_name
            .borrow()
            .clone()
    }
    fn set_target_name(&self, value: String) {
        *self
            .random_encounter_parameters_base()
            .target_name
            .borrow_mut() = NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
    fn create_ships(
        &self,
        spawn: Transform,
        count: i32,
        orders: ShipOrders,
        classes: Option<&[WeightedShipClasses]>,
        mut names: Option<&mut Vec<String>>,
        launch_object: ObjectId,
    ) {
        let base = self.random_encounter_parameters_base();
        let Some(system) = self.required_player().get_system() else {
            return;
        };
        let group_index = base.groups.pick();
        if group_index == -1 {
            return;
        }
        let ship_group = base.groups.base.borrow()[group_index as usize].0.clone();
        if count == -1 {
            ship_group.ship_count.set(GameRandom::range(
                ship_group.min_ships.get(),
                ship_group.max_ships.get(),
            ) as i32);
        } else {
            ship_group.ship_count.set(count);
        }
        let mut ships: Vec<Rc<NpcShipInfo>> = Vec::new();
        base.ships_created.set(
            base.ships_created
                .get()
                .wrapping_add(ship_group.ship_count.get()),
        );
        let faction = base.faction.get();
        let mut ship_index = 0;
        while ship_index < ship_group.ship_count.get() {
            let info = NpcShipInfo::new();
            let mut nickname = info.nickname();
            self.get_ship_name(&mut nickname, names.as_deref_mut());
            info.set_nickname(nickname);
            info.base.controller.set(base.controller.get());
            info.position.set(spawn.translation);
            info.orientation.set(spawn.orientation);
            info.despawn_time.set(if !launch_object.is_valid() {
                NpcDespawnTime::IN_WING
            } else {
                NpcDespawnTime::NEVER
            });
            info.base.priority.set(orders.priority);
            let labels = base.labels.borrow().clone();
            for id in labels {
                info.labels.borrow_mut().push(id);
            }

            let choice = match classes {
                None => {
                    let picked = ship_group.choices.pick();
                    if picked == -1 {
                        RandomEncounterParametersBase::delete_ships(&ships);
                        return;
                    }
                    let values = ship_group.choices.base.borrow()[picked as usize]
                        .0
                        .base
                        .borrow()
                        .clone();
                    VectorSet::new_values(&values)
                }
                Some(classes) => {
                    let values = classes[ship_index as usize].0.base.borrow().clone();
                    VectorSet::new_values(&values)
                }
            };
            let mut ship_class = IdString::new();
            let choice_values = choice.base.borrow().clone();
            ShipClasses::pick(&mut ship_class, &choice_values);
            let picked_classes = VectorSet::<u32>::new();
            picked_classes.add_unique(&ship_class.id);
            let mut ship_archetype =
                Factions::pick_npc_ship_archetype(faction, &picked_classes, -1);
            if ship_archetype.is_none() {
                ship_archetype = Factions::pick_npc_ship_archetype(faction, &choice, -1);
            }
            let Some(ship_archetype) = ship_archetype else {
                RandomEncounterParametersBase::delete_ships(&ships);
                return;
            };
            let reputation = NpcReputationInfo::new();
            NpcNames::pick_gender(faction, &reputation);
            if NpcNames::create(faction, NpcNameInfo::new(), &reputation, true) {
                NpcShipInfo::pick_looks(faction, reputation.gender.get(), &info);
                NpcShipInfo::apply_archetype(&info, Some(&ship_archetype), None, None);
                info.base.base.reputation.release();
                let mut object = info.base.base.reputation.object.borrow().clone();
                NpcReputation::create(&reputation, &mut object);
                *info.base.base.reputation.object.borrow_mut() = object;
            }
            info.level.set(ship_archetype.level.get());
            if ship_index == 0 {
                info.base.directives.copy_from(orders.directives);
            }
            ships.push(info);
            ship_index += 1;
        }
        let formation = ship_group.formation.borrow().clone();
        NpcGroups::form_up_ships(&ships, formation, spawn);
        system.create_ships(&ships, launch_object, None);
        RandomEncounterParametersBase::delete_ships(&ships);
    }
    fn spawn(&self, now: bool) {
        random_encounter_parameters_spawn(self, now)
    }
}

pub fn random_encounter_parameters_spawn<This: RandomEncounterParameters + ?Sized>(
    this: &This,
    _now: bool,
) {
    let base = this.random_encounter_parameters_base();
    let mut position = Vector::default();
    let mut orientation = Matrix3::default();
    base.ship_counter.set(0);
    base.ships_created.set(0);
    SpaceObjects::get_location_orientation(base.target_ship.get(), &mut position, &mut orientation);
    let choices = WeightedList::<Vector>::new();
    choices
        .base
        .borrow_mut()
        .extend(base.spawns.base.borrow().iter().copied());
    let mut turn = Matrix3::default();
    turn.set_y_rotation(MathConstants::PI);
    let directives = DirectiveList::new();
    let required = NpcDirectiveBase::require(NpcDirectiveType::GotoShip);
    let directive =
        npc_goto_directive_of(&required).unwrap_or_else(|| panic!("Specified cast is not valid."));
    directive.set_target(base.target.get(), 200.0, -1.0);
    directive
        .npc_goto_directive_base()
        .operation
        .force_cruise
        .set(false);
    directive
        .npc_goto_directive_base()
        .operation
        .keep_moving
        .set(true);
    directives.base.borrow_mut().push(required);
    let mut encounter_index = 0;
    while encounter_index < base.encounters.get() {
        let choice_index = choices.pick();
        let mut origin = Transform::identity();
        origin.translation = position;
        origin.orientation = orientation;
        let mut placement = Transform::identity();
        SpaceGeometry::get_random_placement(
            origin,
            base.spawn_angle.get(),
            base.spawn_distance.get(),
            &mut placement,
        );
        let system = this.required_player().get_system();
        if let Some(system) = system
            && base.empty_radius.get() > 0
        {
            let radius = base.empty_radius.get() as f32;
            let mut empty = true;
            SpaceObjects::is_position_empty(
                system.get_id(),
                placement.translation,
                radius,
                &mut empty,
            );
            if !empty {
                let mut translation = placement.translation;
                SpaceObjects::get_empty_position(
                    system.get_id(),
                    placement,
                    radius,
                    radius,
                    SpaceObjectsPositionSelectionType::Box,
                    &mut translation,
                );
                placement.translation = translation;
            }
        }
        let mut spawn_at = placement;
        if choice_index != -1 {
            choices.base.borrow_mut().remove(choice_index as usize);
        }
        spawn_at.orientation = turn * orientation;
        this.create_ships(
            spawn_at,
            -1,
            ShipOrders {
                directives: &directives,
                priority: ShipAiDirectivePriority::HoldFire,
            },
            None,
            None,
            base.launch_object.get(),
        );
        encounter_index += 1;
    }
    base.encounters.set(0);
}

pub struct RandomEncounterParametersShipGroup {
    pub this: Weak<Self>,
    pub formation: RefCell<Option<Rc<Formation>>>,
    pub name: Cell<IdString>,
    pub weight: Cell<f32>,
    pub min_ships: Cell<i32>,
    pub max_ships: Cell<i32>,
    pub ship_count: Cell<i32>,
    pub choices: Rc<WeightedList<Rc<VectorSet<u32>>>>,
}

impl RandomEncounterParametersShipGroup {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            formation: RefCell::new(None),
            name: Cell::new(IdString::new()),
            weight: Cell::new(0.0),
            min_ships: Cell::new(0),
            max_ships: Cell::new(0),
            ship_count: Cell::new(0),
            choices: WeightedList::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
