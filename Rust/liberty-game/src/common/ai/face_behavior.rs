use crate::common::BaseWatcher;
use crate::common::EvaluateResult;
use crate::common::ObjectId;
use crate::common::ObjectType;
use crate::common::SpaceObject;
use crate::common::Watcher;
use crate::common::ai::AfterburnerIdea;
use crate::common::ai::BaseIdea;
use crate::common::ai::Behavior;
use crate::common::ai::BehaviorBase;
use crate::common::ai::BehaviorManager;
use crate::common::ai::BehaviorStatus;
use crate::common::ai::FaceIdea;
use crate::common::ai::FaceType;
use crate::common::ai::PilotState;
use crate::common::ai::TurnHelper;
use crate::common::ai::behavior_activate;
use crate::common::ai::behavior_deactivate;
use crate::common::ai::behavior_destruct;
use crate::server::ShipAiFaceDirective;
use crate::server::ShipAiOperation;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use std::any::Any;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct FaceBehavior {
    pub this: Weak<Self>,
    pub base: BehaviorBase,
    pub face_type: Cell<FaceType>,
    pub target: Rc<Watcher<Rc<dyn SpaceObject>>>,
    pub orientation: Cell<Matrix3>,
    pub position: Cell<Vector>,
    pub face: Rc<FaceIdea>,
    pub afterburner: Rc<AfterburnerIdea>,
    pub turning: Cell<bool>,
    pub turn_input: Cell<Vector>,
    pub engine_off_while_facing: Cell<bool>,
    pub engine_kill_facing: Cell<bool>,
    pub engine_kill_timer: Cell<f32>,
    pub throttle_changed: Cell<bool>,
    pub afterburner_timer: Cell<f32>,
}

impl FaceBehavior {
    pub fn new(
        owner: &Rc<dyn SpaceObject>,
        manager: &Rc<BehaviorManager>,
        pilot: &Rc<PilotState>,
    ) -> Rc<Self> {
        let target = Watcher::new(None);
        let base = BehaviorBase::new(owner.clone(), manager.clone(), pilot.clone());
        target.set_t(None);
        let face = FaceIdea::new(owner, pilot, manager);
        let afterburner = AfterburnerIdea::new(owner, pilot, manager);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            face_type: Cell::new(FaceType::None),
            target,
            orientation: Cell::new(Matrix3::default()),
            position: Cell::new(Vector::default()),
            face,
            afterburner,
            turning: Cell::new(false),
            turn_input: Cell::new(Vector::new(0.0, 0.0, 0.0)),
            engine_off_while_facing: Cell::new(true),
            engine_kill_facing: Cell::new(false),
            engine_kill_timer: Cell::new(0.0),
            throttle_changed: Cell::new(false),
            afterburner_timer: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Behavior for FaceBehavior {
    fn behavior_base(&self) -> &BehaviorBase {
        &self.base
    }
    fn behavior_rc(&self) -> Rc<dyn Behavior> {
        self.rc()
    }
    fn evaluate(&self) -> EvaluateResult {
        let pilot = &self.base.pilot;
        let mut status = EvaluateResult::Refused;
        if self.directed()
            && self.face_type.get() == FaceType::Object
            && self.target.get().is_some()
        {
            return EvaluateResult::Allowed;
        }
        if pilot.formation.is_following()
            || self.base.manager().pathfind_manager.is_avoiding_obstacle()
        {
            return status;
        }
        self.target.set_t(
            pilot
                .surroundings
                .find_threat(
                    pilot
                        .personality
                        .engine_kill
                        .engine_kill_max_target_distance
                        .get(),
                )
                .as_ref(),
        );
        if let Some(target) = self.target.get() {
            let mut r#type = ObjectType::None;
            target.query_object_type(&mut r#type);
            if r#type.is_fighter_or_freighter()
                && pilot.own_ship.get_velocity().magnitude_squared() > 2500.0
            {
                status = if !pilot.surroundings.engine_kill_face_active() {
                    EvaluateResult::Allowed
                } else {
                    EvaluateResult::Required
                };
            }
        }
        status
    }
    fn update(&self) -> BehaviorStatus {
        if self.throttle_changed.get() {
            self.throttle_changed.set(false);
            self.base.result.set(BehaviorStatus::Finished);
            return BehaviorStatus::Finished;
        }

        let pilot = &self.base.pilot;
        let owner = self.base.owner();
        let delta_time = self.base.delta_time.get();
        let mut result = BehaviorStatus::Failed;
        if !pilot.own_ship.is_player() {
            let engine_kill = pilot.personality.engine_kill.clone();
            if self.target.get().is_some()
                && engine_kill.engine_kill_use_afterburner.get()
                && self.afterburner_timer.get() < engine_kill.engine_kill_afterburner_time.get()
                && TurnHelper::get_angle(Some(&owner), self.target.get().as_ref()) as f64
                    > MathConstants::PI as f64 / 2.0
            {
                self.afterburner_timer
                    .set(self.afterburner_timer.get() + delta_time);
                self.afterburner.update(delta_time);
                self.face.turn(Vector::new(0.0, 0.0, 0.0));
                self.face.update(delta_time);
                self.base.result.set(BehaviorStatus::Committed);
                return BehaviorStatus::Committed;
            }
            self.afterburner.stop();
            if self.engine_kill_facing.get() {
                if self.engine_kill_timer.get() < engine_kill.engine_kill_face_time.get() {
                    result = BehaviorStatus::Committed;
                    self.engine_kill_timer
                        .set(self.engine_kill_timer.get() + delta_time);
                } else {
                    self.engine_kill_timer.set(0.0);
                    self.target.set_t(None);
                    result = BehaviorStatus::Finished;
                }
            } else if let Some(target) = self.target.get() {
                self.face_type.set(FaceType::Object);
                if TurnHelper::get_angle(Some(&target), Some(&owner)) as f64
                    > MathConstants::PI as f64 / 16.0
                {
                    if self.engine_kill_timer.get() < engine_kill.engine_kill_search_time.get() {
                        result = BehaviorStatus::Committed;
                        self.engine_kill_timer
                            .set(self.engine_kill_timer.get() + delta_time);
                    } else {
                        result = BehaviorStatus::Failed;
                    }
                } else {
                    self.engine_kill_facing.set(true);
                    self.engine_kill_timer.set(0.0);
                    result = BehaviorStatus::Running;
                    if TurnHelper::get_distance(&pilot.own_ship, &target)
                        > engine_kill.engine_kill_max_target_distance.get()
                    {
                        result = BehaviorStatus::Finished;
                    }
                }
            }
        }

        match self.face_type.get() {
            FaceType::Object => {
                if self.turning.get() {
                    self.face.turn(self.turn_input.get());
                } else {
                    self.face.face_object(self.target.get().as_ref());
                    if self.target.get().is_none() {
                        self.base.result.set(BehaviorStatus::Failed);
                        return BehaviorStatus::Failed;
                    }
                }
            }
            FaceType::Orientation => {
                self.face.face_orientation(self.orientation.get());
            }
            FaceType::Ahead => {
                self.face
                    .face_direction(-pilot.own_ship.get_orientation().get_k());
            }
            FaceType::Position => {
                if self.turning.get() {
                    if self.turn_input.get().magnitude_squared() > 0.0 {
                        self.face.turn(self.turn_input.get());
                    } else {
                        self.face
                            .face_direction(-pilot.own_ship.get_orientation().get_k());
                    }
                } else {
                    let to_position = self.position.get() - pilot.own_ship.get_center();
                    let mut orientation = self.orientation.get();
                    if pilot.thrust().get_level_status()
                        || !TurnHelper::try_build_level_orientation(
                            to_position,
                            &mut orientation,
                            0.999,
                            None,
                        )
                    {
                        orientation =
                            TurnHelper::get_orientation_orientation_direction_up_direction(
                                pilot.own_ship.get_orientation(),
                                to_position,
                                None,
                            );
                    }
                    self.orientation.set(orientation);
                    self.face.face_orientation(self.orientation.get());
                }
            }
            FaceType::None => {}
        }
        pilot
            .thrust()
            .set_engine(!self.engine_off_while_facing.get());
        self.face.update(delta_time);
        let result = if !pilot.own_ship.is_player() {
            result
        } else {
            BehaviorStatus::Running
        };
        self.base.result.set(result);
        result
    }
    fn set_directive(&self, directive: &Rc<dyn ShipAiOperation>) -> bool {
        let face_directive = (directive.clone() as Rc<dyn Any>)
            .downcast::<ShipAiFaceDirective>()
            .unwrap_or_else(|_| panic!("Unable to cast the directive to ShipAi.FaceDirective."));
        self.engine_off_while_facing
            .set(face_directive.engine_kill.get());
        self.face_type.set(face_directive.face_type.get());
        match self.face_type.get() {
            FaceType::Object => {
                self.target.set_t(
                    self.base
                        .pilot
                        .surroundings
                        .find(face_directive.target.get())
                        .as_ref(),
                );
                if self.target.get().is_some() {
                    self.set_directed(true);
                    return true;
                }
            }
            FaceType::Orientation => {
                self.orientation.set(face_directive.orientation);
                self.set_directed(true);
                return true;
            }
            FaceType::Position => {
                self.position.set(face_directive.position.get());
                self.set_directed(true);
                return true;
            }
            FaceType::Ahead => {
                self.set_directed(true);
                return true;
            }
            FaceType::None => {}
        }
        self.set_directed(false);
        false
    }
    fn update_direction(&self, direction: Vector) {
        let face_type = self.face_type.get();
        if face_type == FaceType::Position
            || (face_type == FaceType::Object && direction.magnitude_squared() > 0.0)
        {
            self.turning.set(true);
            let mut turn_input = self.turn_input.get();
            TurnHelper::get_input_turn_throttle(&self.base.manager(), direction, &mut turn_input);
            turn_input.z = direction.z;
            self.turn_input.set(turn_input);
        } else {
            self.turning.set(false);
        }
    }
    fn update_throttle(&self, _throttle: f32) {
        self.throttle_changed.set(true);
    }
    fn object_destroyed(&self, id: ObjectId) {
        if let Some(target) = self.target.get()
            && target.get_id() == id
        {
            self.target.set_t(None);
        }
    }
    fn destruct(&self) {
        self.face.delete();
        self.target.delete();
        behavior_destruct(self);
    }
    fn activate(&self) {
        behavior_activate(self);
        self.engine_kill_facing.set(false);
        self.engine_kill_timer.set(0.0);
        self.set_avoidance(false);
        self.base
            .pilot
            .thrust()
            .set_engine(!self.engine_off_while_facing.get());
        self.turning.set(false);
        self.turn_input.set(Vector::new(0.0, 0.0, 0.0));
        self.afterburner_timer.set(0.0);
    }
    fn deactivate(&self) {
        if !self.directed() {
            self.target.set_t(None);
        }
        self.face.stop();
        self.afterburner.stop();
        behavior_deactivate(self);
    }
    fn update_afterburner(&self, _engaged: bool) {}
}
