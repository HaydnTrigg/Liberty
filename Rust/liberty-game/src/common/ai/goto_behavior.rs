use crate::common::BaseWatcher;
use crate::common::CatmullRomSplineSegment;
use crate::common::DockCancelReason;
use crate::common::EvaluateResult;
use crate::common::MotionEstimateThrustEquipType;
use crate::common::ObjectId;
use crate::common::ObjectResult;
use crate::common::ObjectType;
use crate::common::SpaceObject;
use crate::common::StrafeDirection;
use crate::common::ThrottleType;
use crate::common::Watcher;
use crate::common::ai::ArrivalStyle;
use crate::common::ai::BaseIdea;
use crate::common::ai::Behavior;
use crate::common::ai::BehaviorBase;
use crate::common::ai::BehaviorManager;
use crate::common::ai::BehaviorStatus;
use crate::common::ai::BehaviorType;
use crate::common::ai::FaceIdea;
use crate::common::ai::IdeaStatus;
use crate::common::ai::MoveEngine;
use crate::common::ai::MoveIdea;
use crate::common::ai::PaceKeeper;
use crate::common::ai::PilotState;
use crate::common::ai::SpeedLimit;
use crate::common::ai::SplineMoveIdea;
use crate::common::ai::TurnHelper;
use crate::common::ai::behavior_activate;
use crate::common::ai::behavior_deactivate;
use crate::common::ai::behavior_destruct;
use crate::server::GotoType;
use crate::server::ShipAiGotoDirective;
use crate::server::ShipAiOperation;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Vector;
use std::any::Any;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct GotoBehaviorBase {
    pub this: Weak<Self>,
    pub base: BehaviorBase,
    pub r#move: Rc<MoveIdea>,
    pub face: Rc<FaceIdea>,
    pub spline: Rc<SplineMoveIdea>,
    pub turn_input: Cell<Vector>,
    pub player_throttle: Cell<f32>,
    pub player_cruise: Cell<bool>,
    pub engine_engaged: Cell<bool>,
    pub turning: Cell<bool>,
    pub brake_reverse: Cell<bool>,
    pub goto_mode: Cell<GotoType>,
    pub destination: Cell<Vector>,
    pub target_position: Cell<Vector>,
    pub target: Rc<Watcher<Rc<dyn SpaceObject>>>,
    pub path: Rc<CatmullRomSplineSegment>,
    pub arrive_distance: Cell<f32>,
    pub directive_throttle: Cell<f32>,
    pub far_target: Cell<bool>,
    pub first_update: Cell<bool>,
    pub keep_moving: Cell<bool>,
    pub cruise_engaged: Cell<bool>,
    pub force_cruise: Cell<bool>,
    pub no_cruise: Cell<bool>,
    pub wait_for_facing: Cell<bool>,
    pub pace: Rc<PaceKeeper>,
    pub directive: Rc<ShipAiGotoDirective>,
}

impl GotoBehaviorBase {
    pub const TARGET_SPEED_LIMIT_SQUARED: f32 = 25.0;
    pub const CRUISE_DISTANCE: f32 = 1750.0;
    pub fn new(
        owner: &Rc<dyn SpaceObject>,
        manager: &Rc<BehaviorManager>,
        pilot: &Rc<PilotState>,
    ) -> Self {
        let target = Watcher::new(None);
        let path = CatmullRomSplineSegment::new();
        let pace = PaceKeeper::new();
        let directive = ShipAiGotoDirective::new();
        let base = BehaviorBase::new(owner.clone(), manager.clone(), pilot.clone());
        target.set_t(None);
        let r#move = MoveIdea::new(owner, pilot, manager);
        let face = FaceIdea::new(owner, pilot, manager);
        let spline = SplineMoveIdea::new(owner, pilot, manager);
        Self {
            this: Weak::new(),
            base,
            r#move,
            face,
            spline,
            turn_input: Cell::new(Vector::default()),
            player_throttle: Cell::new(0.0),
            player_cruise: Cell::new(false),
            engine_engaged: Cell::new(true),
            turning: Cell::new(false),
            brake_reverse: Cell::new(false),
            goto_mode: Cell::new(GotoType::None),
            destination: Cell::new(Vector::default()),
            target_position: Cell::new(Vector::default()),
            target,
            path,
            arrive_distance: Cell::new(200.0),
            directive_throttle: Cell::new(1.0),
            far_target: Cell::new(false),
            first_update: Cell::new(true),
            keep_moving: Cell::new(false),
            cruise_engaged: Cell::new(false),
            force_cruise: Cell::new(false),
            no_cruise: Cell::new(false),
            wait_for_facing: Cell::new(true),
            pace,
            directive,
        }
    }
    pub fn new_rc(
        owner: &Rc<dyn SpaceObject>,
        manager: &Rc<BehaviorManager>,
        pilot: &Rc<PilotState>,
    ) -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new(owner, manager, pilot);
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

pub trait GotoBehavior: Behavior {
    fn goto_behavior_base(&self) -> &GotoBehaviorBase;
    fn goto_behavior_rc(&self) -> Rc<dyn GotoBehavior>;
    fn get_directive(&self, copy: &Rc<ShipAiGotoDirective>) -> bool {
        BehaviorBase::copy_directive_goto_directive_goto_directive(
            copy,
            &self.goto_behavior_base().directive,
        );
        self.directed()
    }
}

pub fn goto_behavior_allow_steering<This: GotoBehavior + ?Sized>(_this: &This) -> bool {
    true
}

pub fn goto_behavior_object_destroyed<This: GotoBehavior + ?Sized>(this: &This, id: ObjectId) {
    let goto = this.goto_behavior_base();
    if let Some(target) = goto.target.get()
        && target.get_id() == id
    {
        goto.target.set_t(None);
    }
    if let Some(pace_object) = goto.pace.paced_object.get()
        && pace_object.get_id() == id
    {
        goto.pace.paced_object.set_t(None);
    }
}

pub fn goto_behavior_destruct<This: GotoBehavior + ?Sized>(this: &This) {
    let goto = this.goto_behavior_base();
    goto.pace.delete();
    goto.target.delete();
    goto.spline.delete();
    goto.face.delete();
    goto.r#move.delete();
    behavior_destruct(this);
}

pub fn goto_behavior_activate<This: GotoBehavior + ?Sized>(this: &This) {
    behavior_activate(this);
    let goto = this.goto_behavior_base();
    let mut cruise_engaged = goto.cruise_engaged.get();
    let error = goto.base.owner().is_cruise_active(&mut cruise_engaged);
    goto.cruise_engaged.set(cruise_engaged);
    goto.r#move
        .set_engine_mode(if goto.cruise_engaged.get() && error == ObjectResult::Ok {
            MoveEngine::Cruise
        } else {
            MoveEngine::Main
        });
    goto.first_update.set(true);
    goto.wait_for_facing.set(true);
    goto.r#move.set_thrust_angle(MathConstants::PI);
    goto.player_throttle.set(goto.directive_throttle.get());
    goto.turning.set(false);
    goto.brake_reverse.set(false);
    this.set_avoidance(true);
    if goto.base.pilot.own_ship.is_player() {
        this.update_cruise(true);
    }
}

pub fn goto_behavior_deactivate<This: GotoBehavior + ?Sized>(this: &This) {
    let goto = this.goto_behavior_base();
    goto.face.stop();
    if goto.base.pilot.own_ship.is_player() && goto.goto_mode.get() == GotoType::Object {
        goto.r#move.arrival_style.set(ArrivalStyle::KeepMoving);
    }
    goto.r#move.stop();
    goto.base
        .pilot
        .thrust()
        .set_strafe_direction(StrafeDirection::None);
    behavior_deactivate(this);
}

pub fn goto_behavior_evaluate<This: GotoBehavior + ?Sized>(this: &This) -> EvaluateResult {
    if !this.directed() {
        return EvaluateResult::Refused;
    }
    EvaluateResult::Allowed
}

pub fn goto_behavior_evaluate_for_player<This: GotoBehavior + ?Sized>(
    this: &This,
) -> EvaluateResult {
    let owner = this.goto_behavior_base().base.owner();
    let mut current_target: Option<Rc<dyn SpaceObject>> = None;
    owner.get_target(&mut current_target);
    let Some(current_target) = current_target else {
        return EvaluateResult::Allowed;
    };

    let mut using_lane = false;
    owner.is_using_tradelane(&mut using_lane);
    if using_lane {
        return EvaluateResult::Refused;
    }
    current_target.is_using_tradelane(&mut using_lane);
    if using_lane {
        return EvaluateResult::Refused;
    }

    let mut r#type = ObjectType::None;
    if current_target.query_object_type(&mut r#type) == ObjectResult::Ok && r#type.is_ship() {
        let behavior = current_target.get_behavior_id();
        if behavior == BehaviorType::Guide
            || behavior == BehaviorType::Follow
            || behavior == BehaviorType::Launch
        {
            return EvaluateResult::Refused;
        }
    }
    if r#type == ObjectType::Loot {
        return EvaluateResult::Allowed;
    }
    if current_target.get_velocity().magnitude_squared()
        > GotoBehaviorBase::TARGET_SPEED_LIMIT_SQUARED
    {
        return EvaluateResult::Refused;
    }
    EvaluateResult::Allowed
}

fn goto_behavior_end<This: GotoBehavior + ?Sized>(this: &This) {
    let goto = this.goto_behavior_base();
    goto.cruise_engaged.set(false);
    this.set_finished(true);
    this.deactivate();
    this.set_directed(false);
    goto.base.manager().set_behavior_result(BehaviorType::Goto);
}

pub fn goto_behavior_update<This: GotoBehavior + ?Sized>(this: &This) -> BehaviorStatus {
    let goto = this.goto_behavior_base();
    let base = &goto.base;
    if this.finished() {
        base.result.set(BehaviorStatus::Finished);
        return BehaviorStatus::Finished;
    }
    if !this.directed() {
        base.result.set(BehaviorStatus::Failed);
        return BehaviorStatus::Failed;
    }

    let owner = base.owner();
    let pilot = &base.pilot;
    let manager = base.manager();
    let mut cruising = false;
    let mut status = BehaviorStatus::Failed;
    owner.is_cruise_active(&mut cruising);
    goto.destination.set(pilot.own_ship.get_center());
    let mut throttle = goto.directive_throttle.get();
    let mut distance = 0.0f32;
    if pilot.own_ship.is_player() {
        throttle = if goto.player_cruise.get() && !goto.no_cruise.get() {
            1.0
        } else {
            goto.player_throttle.get()
        };
    }

    match goto.goto_mode.get() {
        GotoType::Object => {
            let Some(target) = goto.target.get() else {
                if pilot.own_ship.is_player() {
                    owner.request_dock_cancel(DockCancelReason::TargetLost);
                }
                goto_behavior_end(this);
                base.result.set(BehaviorStatus::Failed);
                return BehaviorStatus::Failed;
            };
            if pilot.own_ship.is_player()
                && target.get_velocity().magnitude_squared()
                    > GotoBehaviorBase::TARGET_SPEED_LIMIT_SQUARED
            {
                owner.request_dock_cancel(DockCancelReason::TargetTooFast);
                goto_behavior_end(this);
                base.result.set(BehaviorStatus::Failed);
                return BehaviorStatus::Failed;
            }
            goto.destination.set(TurnHelper::get_center(Some(&target)));
            distance = TurnHelper::get_distance(&pilot.own_ship, &target);
            if goto.turning.get() {
                let heading = -pilot.own_ship.get_orientation().get_k();

                goto.face.turn(goto.turn_input.get());
                goto.r#move.set_direction(heading);
                if distance < goto.arrive_distance.get() {
                    goto_behavior_end(this);
                    base.result.set(BehaviorStatus::Finished);
                    return BehaviorStatus::Finished;
                }
            } else {
                goto.r#move.set_target(Some(&target));
                goto.face.face_object(Some(&target));
            }
        }
        GotoType::Position => {
            distance = TurnHelper::get_clearance(&pilot.own_ship, goto.target_position.get());
            if goto.turning.get() {
                let heading = -pilot.own_ship.get_orientation().get_k();
                let ahead =
                    heading * GotoBehaviorBase::CRUISE_DISTANCE + pilot.own_ship.get_center();

                if goto.turn_input.get().magnitude_squared() > 0.0 {
                    goto.face.turn(goto.turn_input.get());
                } else {
                    goto.face.face_position(ahead);
                }
                goto.r#move.arrival_style.set(ArrivalStyle::KeepMoving);
                goto.r#move.set_direction(heading);
                goto.keep_moving.set(true);
                if distance < goto.arrive_distance.get() {
                    goto_behavior_end(this);
                    base.result.set(BehaviorStatus::Finished);
                    return BehaviorStatus::Finished;
                }
            } else {
                goto.face.face_position(goto.target_position.get());
                goto.r#move.set_target_position(goto.target_position.get());
            }
            goto.destination.set(goto.target_position.get());
        }
        GotoType::None => {
            status = BehaviorStatus::Failed;
        }
        GotoType::Spline => {}
    }

    goto.pace.update(pilot, goto.destination.get());
    goto.pace
        .report_pace_events(pilot, &manager, goto.destination.get());

    let goto_mode = goto.goto_mode.get();
    if goto_mode == GotoType::Position || goto_mode == GotoType::Object {
        goto.r#move.arrival_style.set(if goto.keep_moving.get() {
            ArrivalStyle::KeepMoving
        } else {
            ArrivalStyle::Brake
        });
        if goto.first_update.get() {
            goto.far_target
                .set(distance > GotoBehaviorBase::CRUISE_DISTANCE);
            goto.first_update.set(false);
        }

        let mut use_cruise = if pilot.own_ship.is_player() {
            goto.player_cruise.get() && goto.far_target.get()
        } else {
            goto.far_target.get()
        };
        if use_cruise {
            use_cruise = manager.pathfind_manager.is_clear();
        }
        if goto.force_cruise.get() {
            use_cruise = true;
        }
        if goto.no_cruise.get() {
            use_cruise = false;
        }

        let limit = SpeedLimit::new();
        if pilot.formation.get_speed_limit(&limit) {
            goto.r#move.set_thrust_angle(MathConstants::PI);
            if limit.throttle.get() < throttle {
                throttle = limit.throttle.get();
            }
            goto.r#move.set_throttle(throttle);
            goto.face.set_speed_limit(limit.turn_speed.get());
            if !limit.followers_in_place.get() {
                use_cruise = false;
            }
        } else {
            goto.face.set_throttle(1.0);
        }

        let mut pace_cruise = false;
        if let Some(paced) = goto.pace.paced_object.get() {
            paced.is_cruise_active(&mut pace_cruise);
        }
        if !goto.force_cruise.get()
            && goto.pace.paced_object.get().is_some()
            && !pace_cruise
            && !pilot.formation.is_follower(goto.pace.get_object_id())
        {
            use_cruise = false;
        }

        if use_cruise != goto.cruise_engaged.get() {
            if use_cruise {
                goto.r#move.set_engine_mode(MoveEngine::Cruise);
                goto.cruise_engaged.set(true);
            } else {
                goto.r#move.arrive_distance.set(goto.arrive_distance.get());
                goto.r#move.set_engine_mode(MoveEngine::Main);
                goto.cruise_engaged.set(false);
            }
        }

        if goto.pace.paced_object.get().is_some() {
            let speed = goto.pace.get_speed(
                Some(&owner),
                pilot,
                if goto.cruise_engaged.get() {
                    MotionEstimateThrustEquipType::Cruise
                } else {
                    MotionEstimateThrustEquipType::Normal
                },
                goto.directive_throttle.get(),
            );
            if goto.cruise_engaged.get() && pace_cruise {
                if TurnHelper::get_speed(
                    Some(&owner),
                    throttle,
                    MotionEstimateThrustEquipType::Cruise,
                ) > speed
                {
                    throttle = TurnHelper::get_projected_throttle(
                        Some(&owner),
                        speed,
                        MotionEstimateThrustEquipType::Cruise,
                    );
                }
            } else if TurnHelper::get_speed(
                Some(&owner),
                throttle,
                MotionEstimateThrustEquipType::Normal,
            ) > speed
            {
                throttle = TurnHelper::get_projected_throttle(
                    Some(&owner),
                    speed,
                    MotionEstimateThrustEquipType::Normal,
                );
            }
        }

        let face_result = goto.face.update(base.delta_time.get());
        let mut move_result = IdeaStatus::Running;
        if pilot.own_ship.is_player() {
            if goto.brake_reverse.get() {
                pilot.thrust().set_throttle(-1.0, ThrottleType::Engine);
            } else if goto.engine_engaged.get() {
                goto.r#move.set_throttle(throttle);
                move_result = goto.r#move.update(base.delta_time.get());
            } else {
                pilot.thrust().set_engine(false);
            }
        } else {
            goto.r#move.set_throttle(throttle);
            move_result = goto.r#move.update(base.delta_time.get());
        }

        match move_result {
            IdeaStatus::Running => {
                status = BehaviorStatus::Running;
            }
            IdeaStatus::Done => {
                let face_done = face_result == IdeaStatus::Done || !goto.wait_for_facing.get();
                if (owner.is_player() && !use_cruise && !face_done)
                    || (goto.pace.paced_object.get().is_some()
                        && !goto.pace.zone.get().near
                        && !goto.keep_moving.get())
                {
                    status = BehaviorStatus::Running;
                } else {
                    status = BehaviorStatus::Finished;
                }
            }
            IdeaStatus::Blocked | IdeaStatus::Failed => {
                status = BehaviorStatus::Failed;
            }
        }
    } else if goto_mode == GotoType::Spline {
        goto.destination.set(goto.path.points.borrow()[2]);
        goto.spline.set_throttle(throttle);
        if goto.pace.paced_object.get().is_some() {
            let speed = goto.pace.get_speed(
                Some(&owner),
                pilot,
                MotionEstimateThrustEquipType::Normal,
                goto.directive_throttle.get(),
            );
            if TurnHelper::get_speed(
                Some(&owner),
                throttle,
                MotionEstimateThrustEquipType::Normal,
            ) > speed
            {
                goto.spline.set_speed_limit(speed);
            }
        }

        status = match goto.spline.update(base.delta_time.get()) {
            IdeaStatus::Running => BehaviorStatus::Running,
            IdeaStatus::Done => {
                if goto.pace.paced_object.get().is_some()
                    && !goto.pace.zone.get().near
                    && !goto.keep_moving.get()
                {
                    BehaviorStatus::Running
                } else {
                    BehaviorStatus::Finished
                }
            }
            _ => BehaviorStatus::Failed,
        };
    }

    if status == BehaviorStatus::Finished || status == BehaviorStatus::Failed {
        goto_behavior_end(this);
    }
    base.result.set(status);
    status
}

pub fn goto_behavior_set_directive<This: GotoBehavior + ?Sized>(
    this: &This,
    directive: &Rc<dyn ShipAiOperation>,
) -> bool {
    let goto = this.goto_behavior_base();
    let pilot = &goto.base.pilot;
    let goto_directive = (directive.clone() as Rc<dyn Any>)
        .downcast::<ShipAiGotoDirective>()
        .unwrap_or_else(|_| panic!("Unable to cast the directive to ShipAi.GotoDirective."));

    BehaviorBase::copy_directive_goto_directive_goto_directive(&goto.directive, &goto_directive);
    this.set_finished(false);
    goto.goto_mode.set(goto_directive.goto_type.get());
    match goto.goto_mode.get() {
        GotoType::Object => {
            goto.target.set_t(
                pilot
                    .surroundings
                    .find(goto_directive.target.get())
                    .as_ref(),
            );
            goto.r#move.arrive_distance.set(goto.arrive_distance.get());
            goto.r#move.set_target(goto.target.get().as_ref());
            goto.face.face_object(goto.target.get().as_ref());
        }
        GotoType::Position => {
            goto.target_position.set(goto_directive.position.get());
            goto.r#move.set_target_position(goto.target_position.get());
            goto.face.face_position(goto.target_position.get());
        }
        GotoType::Spline => {
            {
                let source = goto_directive.spline.points.borrow();
                let mut points = goto.path.points.borrow_mut();
                points[0] = source[2];
                points[1] = source[0];
                points[2] = source[1];
                points[3] = source[3];
            }
            goto.spline.start(goto.path.clone());
            goto.spline
                .set_cruise_engine(goto_directive.force_cruise.get());
            goto.destination.set(goto.path.points.borrow()[2]);
        }
        _ => {
            this.set_directed(false);
            return false;
        }
    }

    goto.arrive_distance.set(goto_directive.range.get());
    goto.r#move.arrive_distance.set(goto_directive.range.get());
    if goto_directive.thrust.get() as f64 <= 0.00001 {
        goto.directive_throttle.set(1.0);
    } else {
        goto.directive_throttle
            .set(TurnHelper::get_projected_throttle(
                Some(&goto.base.owner()),
                goto_directive.thrust.get(),
                MotionEstimateThrustEquipType::Normal,
            ));
    }
    goto.keep_moving.set(goto_directive.keep_moving.get());
    goto.r#move.arrival_style.set(if goto.keep_moving.get() {
        ArrivalStyle::KeepMoving
    } else {
        ArrivalStyle::Brake
    });
    goto.spline
        .end_arrival_style
        .set(if goto.keep_moving.get() {
            ArrivalStyle::KeepMoving
        } else {
            ArrivalStyle::Brake
        });
    this.set_avoidance(!goto_directive.no_avoidance.get());
    goto.force_cruise.set(goto_directive.force_cruise.get());
    goto.no_cruise.set(goto_directive.no_cruise.get());

    let mut escort: Option<Rc<dyn SpaceObject>> = None;
    let mut far_distance = 0.0f32;
    let mut near_distance = 0.0f32;
    let mut ratio = 0.0f32;
    if goto_directive.pace_object.get() != ObjectId::none() {
        escort = pilot.surroundings.find(goto_directive.pace_object.get());
        near_distance = goto_directive.pace_near_distance.get();
        far_distance = goto_directive.pace_far_distance.get();
        ratio = goto_directive.pace_speed_ratio.get();
    }
    goto.pace
        .initialize(pilot, escort.as_ref(), near_distance, far_distance, ratio);
    this.set_directed(true);
    goto.turning.set(false);
    true
}

pub fn goto_behavior_update_direction<This: GotoBehavior + ?Sized>(this: &This, direction: Vector) {
    let goto = this.goto_behavior_base();
    let goto_mode = goto.goto_mode.get();
    if goto_mode == GotoType::Position
        || (goto_mode == GotoType::Object && direction.magnitude_squared() > 0.0)
    {
        goto.turning.set(true);
        let mut turn_input = goto.turn_input.get();
        TurnHelper::get_input_turn_throttle(&goto.base.manager(), direction, &mut turn_input);
        turn_input.z = -direction.z;
        goto.turn_input.set(turn_input);
    } else {
        goto.turning.set(false);
    }
}

pub fn goto_behavior_update_throttle<This: GotoBehavior + ?Sized>(this: &This, throttle: f32) {
    let goto = this.goto_behavior_base();
    goto.player_throttle.set(throttle);
    goto.engine_engaged.set(true);
}

pub fn goto_behavior_update_cruise<This: GotoBehavior + ?Sized>(this: &This, cruise: bool) {
    let goto = this.goto_behavior_base();
    if cruise {
        goto.player_throttle.set(goto.directive_throttle.get());
    } else {
        if goto.player_cruise.get() {
            goto.player_throttle.set(goto.directive_throttle.get());
        }
        goto.base.pilot.thrust().engage_cruise(false);
    }
    goto.player_cruise.set(cruise);
    goto.engine_engaged.set(true);
}

pub fn goto_behavior_update_brake_reverse<This: GotoBehavior + ?Sized>(this: &This, brake: bool) {
    this.goto_behavior_base().brake_reverse.set(brake);
}

impl Behavior for GotoBehaviorBase {
    fn behavior_base(&self) -> &BehaviorBase {
        &self.base
    }
    fn behavior_rc(&self) -> Rc<dyn Behavior> {
        self.rc()
    }
    fn evaluate(&self) -> EvaluateResult {
        goto_behavior_evaluate(self)
    }
    fn update(&self) -> BehaviorStatus {
        goto_behavior_update(self)
    }
    fn set_directive(&self, directive: &Rc<dyn ShipAiOperation>) -> bool {
        goto_behavior_set_directive(self, directive)
    }
    fn allow_steering(&self) -> bool {
        goto_behavior_allow_steering(self)
    }
    fn update_direction(&self, direction: Vector) {
        goto_behavior_update_direction(self, direction)
    }
    fn update_throttle(&self, throttle: f32) {
        goto_behavior_update_throttle(self, throttle)
    }
    fn update_cruise(&self, cruise: bool) {
        goto_behavior_update_cruise(self, cruise)
    }
    fn update_brake_reverse(&self, brake: bool) {
        goto_behavior_update_brake_reverse(self, brake)
    }
    fn object_destroyed(&self, id: ObjectId) {
        goto_behavior_object_destroyed(self, id)
    }
    fn destruct(&self) {
        goto_behavior_destruct(self)
    }
    fn activate(&self) {
        goto_behavior_activate(self)
    }
    fn deactivate(&self) {
        goto_behavior_deactivate(self)
    }
    fn evaluate_for_player(&self) -> EvaluateResult {
        goto_behavior_evaluate_for_player(self)
    }
}

impl GotoBehavior for GotoBehaviorBase {
    fn goto_behavior_base(&self) -> &GotoBehaviorBase {
        self
    }
    fn goto_behavior_rc(&self) -> Rc<dyn GotoBehavior> {
        self.rc()
    }
}
