use crate::arrays::Arrays;
use crate::common::EvaluateResult;
use crate::common::MotionEstimateThrustEquipType;
use crate::common::ObjectId;
use crate::common::ObjectResult;
use crate::common::ObjectType;
use crate::common::PhysicsSystem;
use crate::common::PhysicsSystemRayHit;
use crate::common::RandomPoints;
use crate::common::SpaceObject;
use crate::common::SubObjectIds;
use crate::common::ai::AfterburnerIdea;
use crate::common::ai::ArrivalStyle;
use crate::common::ai::BaseIdea;
use crate::common::ai::Behavior;
use crate::common::ai::BehaviorBase;
use crate::common::ai::BehaviorManager;
use crate::common::ai::BehaviorStatus;
use crate::common::ai::FaceIdea;
use crate::common::ai::MoveIdea;
use crate::common::ai::PilotState;
use crate::common::ai::StrafeState;
use crate::common::ai::TurnHelper;
use crate::common::ai::behavior_activate;
use crate::common::ai::behavior_deactivate;
use crate::common::ai::behavior_destruct;
use crate::server::ShipAiOperation;
use crate::server::ShipAiStrafeDirective;
use liberty_engine::mathematics::FastMath;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Vector;
use std::any::Any;
use std::cell::Cell;
use std::cmp::Ordering;
use std::rc::Rc;
use std::rc::Weak;

pub struct StrafeBehavior {
    pub this: Weak<Self>,
    pub base: BehaviorBase,
    pub turn_distance: Cell<f32>,
    pub run_away_distance: Cell<f32>,
    pub run_away_direction: Cell<Vector>,
    pub nose_z: Cell<f32>,
    pub strafe_state: Cell<StrafeState>,
    pub strafe_position: Cell<Vector>,
    pub attack_throttle: Cell<f32>,
    pub turn_throttle: Cell<f32>,
    pub r#move: Rc<MoveIdea>,
    pub face: Rc<FaceIdea>,
    pub afterburner: Rc<AfterburnerIdea>,
}

impl StrafeBehavior {
    pub fn new(
        owner: &Rc<dyn SpaceObject>,
        manager: &Rc<BehaviorManager>,
        pilot: &Rc<PilotState>,
    ) -> Rc<Self> {
        let base = BehaviorBase::new(owner.clone(), manager.clone(), pilot.clone());
        let face = FaceIdea::new(owner, pilot, manager);
        let r#move = MoveIdea::new(owner, pilot, manager);
        let afterburner = AfterburnerIdea::new(owner, pilot, manager);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            turn_distance: Cell::new(0.0),
            run_away_distance: Cell::new(0.0),
            run_away_direction: Cell::new(Vector::default()),
            nose_z: Cell::new(0.0),
            strafe_state: Cell::new(StrafeState::NotStarted),
            strafe_position: Cell::new(Vector::default()),
            attack_throttle: Cell::new(0.0),
            turn_throttle: Cell::new(0.0),
            r#move,
            face,
            afterburner,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn can_strafe(&self, target: &Rc<dyn SpaceObject>) -> bool {
        let target_type = TurnHelper::get_object_type(Some(target));
        if target_type == ObjectType::Fighter
            || target_type == ObjectType::Freighter
            || target_type == ObjectType::Gunboat
        {
            return false;
        }
        let own_type = self.base.pilot.own_ship.get_object_type();
        if !(own_type == ObjectType::Fighter
            || own_type == ObjectType::Freighter
            || own_type == ObjectType::Gunboat)
        {
            return false;
        }
        if target.get_velocity().magnitude_squared() > 400.0 {
            return false;
        }
        true
    }
    pub fn set_strafe_state(&self, new_state: StrafeState, target: &Rc<dyn SpaceObject>) {
        let pilot = &self.base.pilot;
        match new_state {
            StrafeState::Approach => {
                self.strafe_position
                    .set(TurnHelper::get_center(Some(target)));
                let mut subtarget_center = Vector::default();
                if pilot.own_ship.get_subtarget() != SubObjectIds::NONE
                    && pilot.required_ship().get_sub_object_center_of_mass(
                        pilot.own_ship.get_subtarget(),
                        &mut subtarget_center,
                    ) == ObjectResult::Ok
                {
                    let mut subtarget_to_target = target.get_center_of_mass() - subtarget_center;
                    subtarget_to_target.normalize();
                    if Vector::dot(subtarget_to_target, pilot.own_ship.get_heading()) as f64 > 0.2 {
                        self.strafe_position.set(subtarget_center);
                    }
                }
                self.r#move.arrival_style.set(ArrivalStyle::KeepMoving);
                self.r#move.arrive_distance.set(1.0);
                self.r#move.set_target_position(self.strafe_position.get());
                self.face.face_position(self.strafe_position.get());
            }
            StrafeState::RunAway => {
                let ship_position = pilot.required_ship().get_position();
                let target_position = target.get_position();
                let radius = TurnHelper::get_radius(target);
                let distance = (ship_position - target_position).magnitude();
                let mut to_target = target_position - ship_position;
                to_target.normalize();
                let mut run_away_direction;
                if distance < radius {
                    run_away_direction =
                        RandomPoints::in_cone(to_target, 0.0, MathConstants::PI / 20.0);
                } else {
                    run_away_direction = Vector::cross(to_target, Vector::new(0.0, 1.0, 0.0));
                    run_away_direction.normalize();
                    run_away_direction =
                        RandomPoints::in_cone(run_away_direction, 0.0, MathConstants::PI / 9.0);
                }
                run_away_direction.y = 0.0;
                run_away_direction.normalize();
                self.run_away_direction.set(run_away_direction);
                self.strafe_position
                    .set(run_away_direction * self.run_away_distance.get() + ship_position);
                self.r#move.set_target_position(self.strafe_position.get());
                self.face.face_position(self.strafe_position.get());
                self.r#move
                    .arrive_distance
                    .set((pilot.own_ship.get_radius() as f64 * 5.0) as f32);
            }
            _ => {}
        }
        self.strafe_state.set(new_state);
    }
}

impl Behavior for StrafeBehavior {
    fn behavior_base(&self) -> &BehaviorBase {
        &self.base
    }
    fn behavior_rc(&self) -> Rc<dyn Behavior> {
        self.rc()
    }
    fn evaluate(&self) -> EvaluateResult {
        let pilot = &self.base.pilot;
        let mut status = EvaluateResult::Refused;
        if pilot.formation.is_following() {
            return status;
        }
        if let Some(target) = pilot.targets.get_target()
            && self.can_strafe(&target)
        {
            status = EvaluateResult::Allowed;
        }
        status
    }
    fn update(&self) -> BehaviorStatus {
        let pilot = &self.base.pilot;
        let mut result = BehaviorStatus::Failed;
        if let Some(target) = pilot.targets.get_target() {
            self.r#move.set_target_object(target.get_id());
            if !self.can_strafe(&target) {
                self.base.result.set(BehaviorStatus::Failed);
                return BehaviorStatus::Failed;
            }

            result = BehaviorStatus::Running;
            let center = pilot.own_ship.get_center();
            match self.strafe_state.get() {
                StrafeState::RunAway => {
                    let mut to_target = target.get_position() - center;
                    let distance_squared = to_target.magnitude_squared();
                    let distance =
                        FastMath::inverse_square_root(distance_squared) * distance_squared;
                    to_target /= distance;
                    if (Vector::dot(
                        to_target,
                        -pilot.own_ship.get_transform().orientation.get_k(),
                    ) as f64)
                        < 0.0
                    {
                        let limit = TurnHelper::get_radius(&target) + self.run_away_distance.get();
                        if distance > limit {
                            self.set_strafe_state(StrafeState::Approach, &target);
                        }
                    }
                }
                StrafeState::Approach => {
                    let owner = self.base.owner();
                    self.r#move.set_throttle(
                        if (TurnHelper::get_angle(Some(&owner), Some(&target)) as f64)
                            < MathConstants::PI as f64 / 8.0
                        {
                            self.attack_throttle.get()
                        } else {
                            self.turn_throttle.get()
                        },
                    );
                    let nose = Vector::new(0.0, 0.0, (self.nose_z.get() as f64 * 1.2) as f32);
                    let ray_start = pilot.own_ship.get_transform().rotate_translate(nose);
                    let ray_end =
                        ray_start + -pilot.own_ship.get_transform().orientation.get_k() * 10000.0;
                    let hits = Arrays::new_make(1, &mut || PhysicsSystemRayHit::new());
                    let distance_squared = if PhysicsSystem::find_ray_collisions(
                        pilot
                            .manager()
                            .required_database()
                            .required_system()
                            .get_id(),
                        ray_start,
                        ray_end,
                        &hits,
                    ) > 0
                    {
                        (ray_start - hits[0].position.get()).magnitude_squared()
                    } else {
                        (center - target.get_position()).magnitude_squared()
                    };
                    if FastMath::inverse_square_root(distance_squared) * distance_squared
                        < self.turn_distance.get()
                    {
                        self.set_strafe_state(StrafeState::RunAway, &target);
                    }
                    result = BehaviorStatus::Committed;
                }
                StrafeState::NotStarted => {
                    self.set_strafe_state(StrafeState::Approach, &target);
                }
            }
            self.r#move.update(self.base.delta_time.get());
            self.face.update(self.base.delta_time.get());
        }
        self.base.result.set(result);
        result
    }
    fn set_directive(&self, directive: &Rc<dyn ShipAiOperation>) -> bool {
        let strafe = (directive.clone() as Rc<dyn Any>)
            .downcast::<ShipAiStrafeDirective>()
            .unwrap_or_else(|_| panic!("Unable to cast the directive to ShipAi.StrafeDirective."));
        if self
            .base
            .pilot
            .surroundings
            .find(strafe.target.get())
            .is_some()
        {
            self.set_directed(true);
            return true;
        }
        self.set_directed(false);
        false
    }
    fn destruct(&self) {
        self.face.delete();
        self.r#move.delete();
        behavior_destruct(self);
    }
    fn activate(&self) {
        behavior_activate(self);
        self.set_avoidance(true);
        let owner = self.base.owner();
        let pilot = &self.base.pilot;
        let mut time = 0.1f32;
        let mut angle;
        loop {
            angle = TurnHelper::get_angular_distance_traveled(Some(&owner), 1.0, 0.0, 0.0, time);
            time += 0.1;
            if time as f64 > 10.0 {
                break;
            }
            if (angle as f64)
                .partial_cmp(&(MathConstants::PI as f64 / 2.0))
                .is_none_or(Ordering::is_gt)
            {
                break;
            }
        }
        self.turn_distance.set(
            (TurnHelper::get_speed(Some(&owner), 1.0, MotionEstimateThrustEquipType::Normal) as f64
                * (time as f64 + 1.0)) as f32,
        );
        let mut low_corner = Vector::default();
        let mut high_corner = Vector::default();
        pilot
            .required_ship()
            .get_archetype_extents(&mut low_corner, &mut high_corner);
        self.nose_z.set(low_corner.z);
        self.run_away_direction
            .set(-pilot.own_ship.get_orientation().get_k());
        self.run_away_distance
            .set(pilot.personality.strafe.strafe_run_away_distance.get());
        self.attack_throttle
            .set(pilot.personality.strafe.strafe_attack_throttle.get());
        self.turn_throttle
            .set(pilot.personality.strafe.strafe_turn_throttle.get());
        self.strafe_state.set(StrafeState::NotStarted);
    }
    fn deactivate(&self) {
        self.r#move.set_target_object(ObjectId::none());
        self.r#move.stop();
        self.face.stop();
        self.afterburner.stop();
        behavior_deactivate(self);
    }
}
