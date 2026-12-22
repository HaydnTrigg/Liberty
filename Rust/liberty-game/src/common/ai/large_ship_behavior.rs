use crate::common::EvaluateResult;
use crate::common::ObjectType;
use crate::common::Reputation;
use crate::common::SpaceObject;
use crate::common::ai::BaseIdea;
use crate::common::ai::Behavior;
use crate::common::ai::BehaviorBase;
use crate::common::ai::BehaviorManager;
use crate::common::ai::BehaviorStatus;
use crate::common::ai::FaceIdea;
use crate::common::ai::IntersectionTests;
use crate::common::ai::MoveEngine;
use crate::common::ai::MoveIdea;
use crate::common::ai::PilotState;
use crate::common::ai::ShipInfo;
use crate::common::ai::behavior_activate;
use crate::common::ai::behavior_deactivate;
use crate::common::ai::behavior_destruct;
use liberty_engine::mathematics::FastMath;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct LargeShipBehavior {
    pub this: Weak<Self>,
    pub base: BehaviorBase,
    pub r#move: Rc<MoveIdea>,
    pub face: Rc<FaceIdea>,
    pub move_timer: Cell<f32>,
    pub hold_timer: Cell<f32>,
    pub goal: Cell<Vector>,
}

impl LargeShipBehavior {
    pub const MOVE_INTERVAL: f32 = 5.0;
    pub const HOLD_TIME: f32 = 30.0;
    pub const THROTTLE: f32 = 0.6;
    pub const ARRIVE_DISTANCE: f32 = 250.0;
    pub const TARGET_DISTANCE: f32 = 500.0;
    pub fn new(
        owner: &Rc<dyn SpaceObject>,
        manager: &Rc<BehaviorManager>,
        pilot: &Rc<PilotState>,
    ) -> Rc<Self> {
        let base = BehaviorBase::new(owner.clone(), manager.clone(), pilot.clone());
        let r#move = MoveIdea::new(owner, pilot, manager);
        let face = FaceIdea::new(owner, pilot, manager);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            r#move,
            face,
            move_timer: Cell::new(0.0),
            hold_timer: Cell::new(0.0),
            goal: Cell::new(Vector::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Behavior for LargeShipBehavior {
    fn behavior_base(&self) -> &BehaviorBase {
        &self.base
    }
    fn behavior_rc(&self) -> Rc<dyn Behavior> {
        self.rc()
    }
    fn evaluate(&self) -> EvaluateResult {
        let mut status = EvaluateResult::Refused;
        let mut r#type = ObjectType::None;
        self.base.owner().query_object_type(&mut r#type);
        if r#type == ObjectType::Cruiser && self.base.pilot.targets.get_target().is_some() {
            status = EvaluateResult::Allowed;
        }
        status
    }
    fn update(&self) -> BehaviorStatus {
        let pilot = &self.base.pilot;
        let delta_time = self.base.delta_time.get();
        let Some(target) = pilot.targets.get_target() else {
            self.base.result.set(BehaviorStatus::Finished);
            return BehaviorStatus::Finished;
        };

        let target_info = ShipInfo::new(Some(&self.base.owner()), &target);
        let mut hold_over = false;
        self.hold_timer.set(self.hold_timer.get() - delta_time);
        if self.hold_timer.get() as f64 <= 0.0 {
            self.hold_timer.set(0.0);
            hold_over = true;
        }

        let target_type = target_info.get_object_type();
        if target_type == ObjectType::Capital
            || target_type == ObjectType::Cruiser
            || target_type == ObjectType::Station
        {
            let center = target_info.get_center();
            self.r#move.arrive_distance.set(Self::TARGET_DISTANCE);
            self.r#move.set_engine_mode(MoveEngine::Main);
            self.r#move.set_throttle(Self::THROTTLE);
            self.face.face_position(center);
            self.r#move.set_target_position(center);
            self.hold_timer.set(Self::HOLD_TIME);
            self.base.result.set(BehaviorStatus::Running);
            return BehaviorStatus::Running;
        }

        self.move_timer.set(self.move_timer.get() - delta_time);
        if self.move_timer.get() < 0.0 {
            self.move_timer.set(Self::MOVE_INTERVAL);
            let ship_position = pilot.required_ship().get_position();
            let own_id = pilot.required_ship().get_id();
            let mut hostile_center = Vector::default();
            let mut count = 0i32;
            let ships = pilot.surroundings.get_ships();
            for ship in &ships {
                let mut attitude = 0.0f32;
                let mut reverse = 0.0f32;
                ship.get_attitude(&mut attitude, &mut reverse);
                if attitude <= Reputation::HOSTILE_REPUTATION {
                    hostile_center += ship.get_transform().translation;
                    count = count.wrapping_add(1);
                }
            }

            let mut stop = count <= 0 || !hold_over;
            if !stop {
                hostile_center *= 1.0 / count as f32;
                let mut cluster_count = 0i32;
                let mut cluster = Vector::default();
                for ship in &ships {
                    if ship.get_id() != own_id
                        && (ship.get_object_type() == ObjectType::Cruiser
                            || ship.get_object_type() == ObjectType::Transport
                            || ship.get_object_type() == ObjectType::Capital)
                    {
                        let distance_squared =
                            (ship.get_transform().translation - ship_position).magnitude_squared();
                        if distance_squared * FastMath::inverse_square_root(distance_squared)
                            < 1500.0
                        {
                            cluster_count = cluster_count.wrapping_add(1);
                            cluster += ship.get_center();
                        }
                    }
                }
                let mut goal = if cluster_count > 1 {
                    let mut away = cluster * (1.0 / cluster_count as f32) - ship_position;
                    away.normalize();
                    hostile_center - away * 500.0
                } else {
                    hostile_center
                };

                if ship_position.y + 50.0 < goal.y {
                    goal.y = ship_position.y + 50.0;
                }
                if ship_position.y - 50.0 > goal.y {
                    goal.y = ship_position.y - 50.0;
                }
                self.goal.set(goal);

                let goal_distance_squared = (goal - ship_position).magnitude_squared();
                if goal_distance_squared * FastMath::inverse_square_root(goal_distance_squared)
                    >= 100.0
                {
                    let mut nearest_hit_distance = 0.0f32;
                    let mut goal_direction = goal - ship_position;
                    for ship in &ships {
                        if ship.get_id() != own_id
                            && (ship.get_object_type().is_solar()
                                || ship.get_object_type() == ObjectType::Capital)
                        {
                            goal_direction.normalize();
                            let radius = ship.get_radius() + 500.0;
                            let center_distance_squared =
                                (ship_position - ship.get_center()).magnitude_squared();
                            if center_distance_squared
                                * FastMath::inverse_square_root(center_distance_squared)
                                < radius
                            {
                                stop = true;
                            } else {
                                let (hit, hit_distance) = IntersectionTests::intersect_sphere(
                                    ship_position,
                                    goal_direction,
                                    ship.get_center(),
                                    radius,
                                );
                                if hit
                                    && (nearest_hit_distance as f64 == 0.0
                                        || hit_distance < nearest_hit_distance)
                                {
                                    nearest_hit_distance = hit_distance;
                                }
                            }
                        }
                    }
                    if nearest_hit_distance != 0.0 {
                        self.goal
                            .set(goal_direction * nearest_hit_distance + ship_position);
                    }

                    if !stop {
                        self.r#move.arrive_distance.set(Self::ARRIVE_DISTANCE);
                        self.r#move.set_engine_mode(MoveEngine::Main);
                        self.r#move.set_throttle(Self::THROTTLE);
                        self.face.face_position(self.goal.get());
                        self.r#move.set_target_position(self.goal.get());
                        self.hold_timer.set(Self::HOLD_TIME);
                    }
                }
            }
            if stop {
                self.r#move.stop();
                self.face.stop();
            }
        }
        self.face.update(delta_time);
        self.r#move.update(delta_time);
        self.base.result.set(BehaviorStatus::Running);
        BehaviorStatus::Running
    }
    fn destruct(&self) {
        self.face.delete();
        self.r#move.delete();
        behavior_destruct(self);
    }
    fn activate(&self) {
        behavior_activate(self);
        self.r#move.set_thrust_angle(MathConstants::PI);
        self.set_avoidance(false);
    }
    fn deactivate(&self) {
        self.face.stop();
        self.r#move.stop();
        behavior_deactivate(self);
    }
}
