use crate::common::ArchetypeClassType;
use crate::common::ArchetypeId;
use crate::common::BaseWatcher;
use crate::common::EquipType;
use crate::common::EquipmentValue;
use crate::common::EquipmentValueType;
use crate::common::EquippedObject;
use crate::common::EvaluateResult;
use crate::common::Loot;
use crate::common::LootPreference;
use crate::common::ObjectResult;
use crate::common::ObjectType;
use crate::common::ObjectTypeSet;
use crate::common::ReadOnlySpaceObject;
use crate::common::ScanList;
use crate::common::Ship;
use crate::common::SpaceObject;
use crate::common::SubObjectIds;
use crate::common::Watcher;
use crate::common::ai::BaseIdea;
use crate::common::ai::Behavior;
use crate::common::ai::BehaviorBase;
use crate::common::ai::BehaviorManager;
use crate::common::ai::BehaviorStatus;
use crate::common::ai::BehaviorType;
use crate::common::ai::CombatState;
use crate::common::ai::FaceIdea;
use crate::common::ai::IdeaStatus;
use crate::common::ai::MoveIdea;
use crate::common::ai::PilotState;
use crate::common::ai::behavior_activate;
use crate::common::ai::behavior_deactivate;
use crate::common::ai::behavior_destruct;
use crate::server::ShipAiOperation;
use crate::server::ShipAiTractorBeamDirective;
use liberty_engine::mathematics::FastMath;
use std::any::Any;
use std::rc::Rc;
use std::rc::Weak;

pub struct LootBehavior {
    pub this: Weak<Self>,
    pub base: BehaviorBase,
    pub r#move: Rc<MoveIdea>,
    pub face: Rc<FaceIdea>,
    pub has_tractor: bool,
    pub tractor_range: f32,
    pub target: Rc<LootBehaviorLootTarget>,
}

impl LootBehavior {
    pub fn new(
        owner: &Rc<dyn SpaceObject>,
        manager: &Rc<BehaviorManager>,
        pilot: &Rc<PilotState>,
    ) -> Rc<Self> {
        let target = LootBehaviorLootTarget::new();
        let base = BehaviorBase::new(owner.clone(), manager.clone(), pilot.clone());
        target.clear();
        let r#move = MoveIdea::new(owner, pilot, manager);
        let face = FaceIdea::new(owner, pilot, manager);
        let mut has_tractor = false;
        let mut tractor_range = 0.0f32;

        let mut ids = [SubObjectIds::NONE];
        if pilot
            .required_ship()
            .find_equipment(&mut ids, 1, EquipType::Tractor)
            == ObjectResult::Ok
        {
            has_tractor = true;
            let mut range = EquipmentValue::default();
            if pilot.required_ship().get_equipment_value(
                &mut range,
                ids[0],
                EquipmentValueType::Range,
                0.0,
            ) == ObjectResult::Ok
            {
                tractor_range = (range.as_float as f64 * 0.75) as f32;
            }
        }
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            r#move,
            face,
            has_tractor,
            tractor_range,
            target,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn is_wanted(&self, equipment: ArchetypeId) -> bool {
        let job = &self.base.pilot.personality.job;
        for cargo_index in 0..job.wanted_cargo_count.get() {
            if job.wanted_cargo.borrow()[cargo_index as usize] == equipment {
                return true;
            }
        }
        false
    }
    pub fn is_free(&self, candidate: &Rc<dyn SpaceObject>) -> bool {
        let pilot = &self.base.pilot;
        let candidate_object: &dyn ReadOnlySpaceObject = &**candidate;
        if candidate_object.require_common_object::<Loot>().units.get() <= 1 {
            let mut list: Option<Rc<ScanList>> = None;
            pilot
                .surroundings
                .get_scan_list(&mut list, ObjectTypeSet::ships());
            let Some(list) = list else {
                return false;
            };
            for ship_index in 0..list.count.get() {
                let other = Self::require_listed(&list, ship_index);
                if pilot
                    .ship
                    .get()
                    .is_some_and(|ship| std::ptr::addr_eq(Rc::as_ptr(&ship), Rc::as_ptr(&other)))
                {
                    continue;
                }
                let mut r#type = ObjectType::None;
                other.query_object_type(&mut r#type);
                if !r#type.is_ship() {
                    continue;
                }
                if let Some(ship) = Ship::cast_game_object_2(other.get_common_object().as_ref())
                    && let Some(manager) = ship.get_behavior_interface()
                    && manager.current_behavior.get() == BehaviorType::Loot
                {
                    let loot = (manager.get(BehaviorType::Loot) as Rc<dyn Any>)
                        .downcast::<LootBehavior>()
                        .unwrap_or_else(|_| panic!("Unable to cast the behavior to LootBehavior."));
                    if loot.target.object.get().is_some_and(|object| {
                        std::ptr::addr_eq(Rc::as_ptr(candidate), Rc::as_ptr(&object))
                    }) {
                        return false;
                    }
                }
            }
        }
        true
    }
    pub fn has_room(&self) -> bool {
        let ship_object = self.base.pilot.required_ship();
        let ship_object: &dyn ReadOnlySpaceObject = &*ship_object;
        let ship = ship_object.require_common_object::<Ship>();
        let archetype = ship.ship_archetype();
        let mut room = 0.0f32;
        if archetype.hold_size.get() as f64 > 0.0 {
            room = ship.get_cargo_hold_remaining() / archetype.hold_size.get();
        }
        room as f64 > 0.2
    }
    pub fn find_loot(&self, found: &Rc<LootBehaviorLootTarget>) {
        let pilot = &self.base.pilot;
        let job = pilot.personality.job.clone();
        if job.loot_preference.get() == LootPreference::none() {
            return;
        }
        if !self.has_room() {
            return;
        }

        let ship_position = pilot.own_ship.get_transform().translation;
        let mut nearest: Option<Rc<dyn SpaceObject>> = None;
        let mut nearest_distance = 3.402_823_5e38_f32;
        let mut list: Option<Rc<ScanList>> = None;
        pilot
            .surroundings
            .get_scan_list(&mut list, ObjectTypeSet::create(&[ObjectType::Loot]));
        let Some(list) = list else {
            return;
        };

        for loot_index in 0..list.count.get() {
            let candidate = Self::require_listed(&list, loot_index);
            let mut r#type = ObjectType::None;
            candidate.query_object_type(&mut r#type);
            if r#type != ObjectType::Loot {
                continue;
            }

            let candidate_object: &dyn ReadOnlySpaceObject = &*candidate;
            let loot_object = candidate_object.require_common_object::<Loot>();
            if !loot_object.can_ai_tractor() {
                continue;
            }
            let kind = loot_object.required_contents().get_class_type();
            if kind == ArchetypeClassType::Commodity {
                if !job.loot_preference.get().commodities {
                    continue;
                }
                if job.wanted_cargo_count.get() > 0
                    && !self.is_wanted(loot_object.required_contents().get_id())
                {
                    continue;
                }
            } else if (kind == ArchetypeClassType::RepairKit
                || kind == ArchetypeClassType::ShieldBattery)
                && !job.loot_preference.get().potions
            {
                continue;
            }

            if loot_object.units.get() == 0 {
                continue;
            }
            if !self.is_free(&candidate) {
                continue;
            }

            let offset = candidate.get_transform().translation - ship_position;
            let distance_squared = offset.magnitude_squared();
            let distance = distance_squared * FastMath::inverse_square_root(distance_squared);
            if distance < nearest_distance {
                nearest_distance = distance;
                nearest = Some(candidate);
            }
        }
        found.object.set_t(nearest.as_ref());
    }
    fn require_listed(list: &Rc<ScanList>, index: i32) -> Rc<dyn SpaceObject> {
        list.objects[index as usize]
            .get()
            .unwrap_or_else(|| panic!("A scanned object is gone."))
    }
}

impl Behavior for LootBehavior {
    fn behavior_base(&self) -> &BehaviorBase {
        &self.base
    }
    fn behavior_rc(&self) -> Rc<dyn Behavior> {
        self.rc()
    }
    fn evaluate(&self) -> EvaluateResult {
        if self.has_tractor && self.base.pilot.targets.mode.get() == CombatState::NoTarget {
            if self.target.object.get().is_none() {
                self.find_loot(&self.target);
            }
            if self.target.object.get().is_some() {
                return EvaluateResult::Required;
            }
        }
        EvaluateResult::Refused
    }
    fn update(&self) -> BehaviorStatus {
        let pilot = &self.base.pilot;
        let delta_time = self.base.delta_time.get();
        let set_result = |status: BehaviorStatus| {
            self.base.result.set(status);
            status
        };
        let Some(loot_item) = self.target.object.get() else {
            return set_result(BehaviorStatus::Finished);
        };
        if !self.has_room() {
            self.target.clear();
            return set_result(BehaviorStatus::Finished);
        }

        if !pilot.own_ship.get_object_type().is_fighter_or_freighter() {
            let offset = pilot.required_ship().get_position() - loot_item.get_position();
            let distance_squared = offset.magnitude_squared();
            if distance_squared * FastMath::inverse_square_root(distance_squared)
                < self.tractor_range
            {
                self.r#move.stop();
                if !pilot.tractor.tractor_in(Some(&loot_item)) && !pilot.tractor.is_pulling() {
                    self.target.clear();
                    return set_result(BehaviorStatus::Finished);
                }
            } else {
                self.target.clear();
                return set_result(BehaviorStatus::Finished);
            }
        } else {
            self.r#move.set_target(Some(&loot_item));
            self.r#move.arrive_distance.set(self.tractor_range);
            if self.r#move.update(delta_time) == IdeaStatus::Done {
                self.r#move.stop();
                self.face.face_object(Some(&loot_item));
                if self.face.update(delta_time) == IdeaStatus::Done
                    && !pilot.tractor.tractor_in(Some(&loot_item))
                    && !pilot.tractor.is_pulling()
                {
                    self.target.clear();
                    return set_result(BehaviorStatus::Finished);
                }
            } else {
                self.face.face_object(Some(&loot_item));
                self.face.update(delta_time);
            }
        }
        set_result(BehaviorStatus::Running)
    }
    fn set_directive(&self, directive: &Rc<dyn ShipAiOperation>) -> bool {
        let tractor = (directive.clone() as Rc<dyn Any>)
            .downcast::<ShipAiTractorBeamDirective>()
            .unwrap_or_else(|_| {
                panic!("Unable to cast the directive to ShipAi.TractorBeamDirective.")
            });
        self.target.object.set_t(
            self.base
                .pilot
                .surroundings
                .find(tractor.target.get())
                .as_ref(),
        );
        if self.target.object.get().is_some() {
            self.set_directed(true);
            return true;
        }
        self.set_directed(false);
        false
    }
    fn destruct(&self) {
        self.target.delete();
        self.face.delete();
        self.r#move.delete();
        behavior_destruct(self);
    }
    fn activate(&self) {
        behavior_activate(self);
    }
    fn deactivate(&self) {
        self.target.clear();
        self.r#move.stop();
        self.face.stop();
        self.base.pilot.tractor.stop();
        behavior_deactivate(self);
    }
}

pub struct LootBehaviorLootTarget {
    pub this: Weak<Self>,
    pub object: Rc<Watcher<Rc<dyn SpaceObject>>>,
}

impl LootBehaviorLootTarget {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            object: Watcher::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn clear(&self) {
        self.object.set_t(None);
    }
    pub fn destruct(&self) {
        self.object.delete();
    }
    pub fn delete(&self) {
        self.destruct();
    }
}
