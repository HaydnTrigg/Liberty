use crate::common::EvaluateResult;
use crate::common::ObjectId;
use crate::common::RandomPoints;
use crate::common::SpaceObject;
use crate::common::ai::AfterburnerIdea;
use crate::common::ai::ArrivalStyle;
use crate::common::ai::BaseIdea;
use crate::common::ai::Behavior;
use crate::common::ai::BehaviorBase;
use crate::common::ai::BehaviorManager;
use crate::common::ai::BehaviorStatus;
use crate::common::ai::BreakAwayIdea;
use crate::common::ai::BreakAwayStyle;
use crate::common::ai::BuzzState;
use crate::common::ai::DodgeIdea;
use crate::common::ai::DodgeStyle;
use crate::common::ai::FaceIdea;
use crate::common::ai::HeadTowardStyle;
use crate::common::ai::IdeaStatus;
use crate::common::ai::MoveEngine;
use crate::common::ai::MoveIdea;
use crate::common::ai::PassByStyle;
use crate::common::ai::PilotState;
use crate::common::ai::ShipInfo;
use crate::common::ai::TurnHelper;
use crate::common::ai::behavior_activate;
use crate::common::ai::behavior_deactivate;
use crate::common::ai::behavior_destruct;
use crate::game_random::GameRandom;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct BuzzBehavior {
    pub this: Weak<Self>,
    pub base: BehaviorBase,
    pub r#move: Rc<MoveIdea>,
    pub face: Rc<FaceIdea>,
    pub afterburner: Rc<AfterburnerIdea>,
    pub dodge: Rc<DodgeIdea>,
    pub break_away: Rc<BreakAwayIdea>,
    pub fly_along_timer: Cell<f32>,
    pub fly_along_time: Cell<f32>,
    pub aligned_timer: Cell<f32>,
    pub afterburner_delay: f32,
    pub buzz_state: Cell<BuzzState>,
    pub head_toward_style: Cell<HeadTowardStyle>,
    pub pass_by_style: Cell<PassByStyle>,
    pub head_toward_distance: Cell<f32>,
    pub pass_by_distance: Cell<f32>,
    pub pass_by_time: Cell<f32>,
    pub pass_by_timer: Cell<f32>,
    pub head_away_time: Cell<f32>,
    pub head_away_timer: Cell<f32>,
    pub fly_along_distance: Cell<f32>,
    pub pass_by_roll_throttle: Cell<f32>,
    pub engine_throttle: Cell<f32>,
    pub turn_throttle: Cell<f32>,
}

impl BuzzBehavior {
    pub fn new(
        owner: &Rc<dyn SpaceObject>,
        manager: &Rc<BehaviorManager>,
        pilot: &Rc<PilotState>,
    ) -> Rc<Self> {
        let base = BehaviorBase::new(owner.clone(), manager.clone(), pilot.clone());
        let r#move = MoveIdea::new(owner, pilot, manager);
        r#move.arrival_style.set(ArrivalStyle::KeepMoving);
        r#move.set_thrust_angle(MathConstants::PI);
        r#move.set_engine_mode(MoveEngine::Main);
        r#move.arrive_distance.set(0.0);
        let face = FaceIdea::new(owner, pilot, manager);
        let afterburner = AfterburnerIdea::new(owner, pilot, manager);
        let dodge = DodgeIdea::new(owner, pilot, manager);
        let break_away = BreakAwayIdea::new(owner, pilot, manager);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            r#move,
            face,
            afterburner,
            dodge,
            break_away,
            fly_along_timer: Cell::new(0.0),
            fly_along_time: Cell::new(0.0),
            aligned_timer: Cell::new(0.0),
            afterburner_delay: 1.5,
            buzz_state: Cell::new(BuzzState::HeadToward),
            head_toward_style: Cell::new(HeadTowardStyle::Straight),
            pass_by_style: Cell::new(PassByStyle::BreakAway),
            head_toward_distance: Cell::new(500.0),
            pass_by_distance: Cell::new(100.0),
            pass_by_time: Cell::new(3.0),
            pass_by_timer: Cell::new(0.0),
            head_away_time: Cell::new(6.0),
            head_away_timer: Cell::new(0.0),
            fly_along_distance: Cell::new(0.0),
            pass_by_roll_throttle: Cell::new(0.0),
            engine_throttle: Cell::new(1.0),
            turn_throttle: Cell::new(1.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn head_away(&self) {
        let pilot = &self.base.pilot;
        let delta_time = self.base.delta_time.get();
        let target = pilot
            .targets
            .get_target()
            .unwrap_or_else(|| panic!("The pilot has no target."));
        self.face.set_target_object(target.get_id());
        self.face.set_throttle(self.turn_throttle.get());
        self.face.face_object(Some(&target));
        if pilot.surroundings.roll_active() {
            self.face.set_up_direction(Vector::new(0.0, 0.0, 1.0));
        }
        self.face.update(delta_time);
        if TurnHelper::is_facing(&pilot.own_ship, Some(&target), 0.0) {
            self.afterburner.update(delta_time);
            self.r#move.set_throttle(1.0);
        } else {
            self.afterburner.stop();
            self.r#move.set_throttle(self.engine_throttle.get());
        }
        self.r#move.set_target_object(target.get_id());
        self.r#move
            .set_direction(-pilot.own_ship.get_orientation().get_k());
        self.r#move.update(delta_time);
    }
}

impl Behavior for BuzzBehavior {
    fn behavior_base(&self) -> &BehaviorBase {
        &self.base
    }
    fn behavior_rc(&self) -> Rc<dyn Behavior> {
        self.rc()
    }
    fn evaluate(&self) -> EvaluateResult {
        let pilot = &self.base.pilot;
        let mut status = EvaluateResult::Refused;
        if self.head_away_timer.get() >= self.head_away_time.get() {
            self.head_away_timer.set(0.0);
        } else if !pilot.formation.is_following()
            && let Some(target) = pilot.targets.get_target()
            && TurnHelper::get_object_type(Some(&target)).is_fighter_or_freighter()
        {
            status = EvaluateResult::Allowed;
        }
        status
    }
    fn update(&self) -> BehaviorStatus {
        let pilot = &self.base.pilot;
        let delta_time = self.base.delta_time.get();
        let Some(target) = pilot.targets.get_target() else {
            self.base.result.set(BehaviorStatus::Failed);
            return BehaviorStatus::Failed;
        };
        let target_info = ShipInfo::new(Some(&self.base.owner()), &target);

        let head = pilot.personality.buzz_head_toward.clone();
        let formation = pilot.personality.formation.clone();
        let mut result = BehaviorStatus::Running;
        if self.buzz_state.get() != BuzzState::HeadAway
            && TurnHelper::is_closing(&pilot.own_ship, &target_info, 0.0)
            && TurnHelper::get_distance_other(&pilot.own_ship, &target_info)
                < self.fly_along_distance.get()
        {
            let target_orientation = target_info.get_orientation();
            self.face.face_orientation(target_orientation);
            self.face.tolerance.set(MathConstants::PI / 8.0);
            self.face.set_throttle(1.0);
            if self.face.update(delta_time) == IdeaStatus::Done {
                if self.aligned_timer.get() > self.afterburner_delay {
                    self.afterburner.update(delta_time);
                }
                self.aligned_timer
                    .set(self.aligned_timer.get() + delta_time);
            } else {
                self.aligned_timer.set(0.0);
            }
            self.r#move.set_direction_orientation(target_orientation);
            self.r#move.set_throttle(1.0);
            self.r#move.update(delta_time);
            self.fly_along_timer
                .set(self.fly_along_timer.get() + delta_time);
            result = if self.fly_along_timer.get() > self.fly_along_time.get() {
                BehaviorStatus::Committed
            } else {
                BehaviorStatus::Running
            };
        } else {
            self.fly_along_timer.set(0.0);
            let target_center = target_info.get_center();

            if self.buzz_state.get() == BuzzState::HeadToward {
                if !TurnHelper::is_within(
                    &pilot.own_ship,
                    &target_info,
                    self.head_toward_distance.get(),
                ) {
                    self.afterburner.stop();
                    self.face.stop();
                    self.r#move.stop();
                    self.buzz_state.set(BuzzState::PassBy);
                    if formation.break_apart_formation_on_buzz_head_toward.get() {
                        pilot.formation.break_formation(
                            formation.break_formation_on_buzz_head_toward_time.get(),
                        );
                    }
                    if formation.regroup_formation_on_buzz_head_toward.get() {
                        pilot.formation.regroup();
                    }
                } else {
                    match self.head_toward_style.get() {
                        HeadTowardStyle::Straight => {
                            if head.buzz_head_toward_roll_throttle.get() == 0.0 {
                                self.afterburner.update(delta_time);
                                self.r#move.set_throttle(1.0);
                                self.r#move
                                    .set_direction(-pilot.own_ship.get_orientation().get_k());
                                self.r#move.update(delta_time);
                                self.face
                                    .face_direction(pilot.own_ship.get_center() - target_center);
                                self.face.set_throttle(1.0);
                                if pilot.surroundings.roll_active() {
                                    self.face.set_up_direction(Vector::new(0.0, 0.0, 1.0));
                                }
                                self.face.update(delta_time);
                            } else {
                                self.afterburner.update(delta_time);
                                self.dodge.set_style(DodgeStyle::Corkscrew);
                                self.dodge
                                    .set_interval_time(head.buzz_dodge_interval_time.get());
                                self.dodge
                                    .interval_variance
                                    .set(head.buzz_dodge_interval_time_variance_percent.get());
                                self.dodge.update(delta_time);
                            }
                        }
                        HeadTowardStyle::Slide => {
                            self.afterburner.update(delta_time);
                            self.dodge.set_style(DodgeStyle::Slide);
                            self.dodge
                                .set_interval_time(head.buzz_slide_interval_time.get());
                            self.dodge
                                .interval_variance
                                .set(head.buzz_slide_interval_time_variance_percent.get());
                            self.dodge.update(delta_time);
                        }
                        HeadTowardStyle::Waggle => {
                            self.afterburner.update(delta_time);
                            self.dodge.set_style(DodgeStyle::Waggle);
                            self.dodge
                                .set_interval_time(head.buzz_dodge_interval_time.get());
                            self.dodge
                                .interval_variance
                                .set(head.buzz_dodge_interval_time_variance_percent.get());
                            self.dodge.update(delta_time);
                        }
                    }
                    self.head_away_timer
                        .set(self.head_away_timer.get() + delta_time);
                    result = if self.head_away_timer.get() < self.head_away_time.get() {
                        BehaviorStatus::Running
                    } else {
                        BehaviorStatus::Finished
                    };
                }
            }

            if self.buzz_state.get() == BuzzState::PassBy {
                if TurnHelper::is_within(&pilot.own_ship, &target_info, self.pass_by_distance.get())
                {
                    self.face.stop();
                    self.r#move.stop();
                    if pilot.surroundings.afterburner_active() {
                        self.afterburner.update(delta_time);
                    } else {
                        self.afterburner.stop();
                    }
                    self.buzz_state.set(BuzzState::HeadAway);
                    if formation.break_apart_formation_on_buzz_pass_by.get() {
                        pilot
                            .formation
                            .break_formation(formation.break_formation_on_buzz_pass_by_time.get());
                    }
                    if formation.regroup_formation_on_buzz_pass_by.get() {
                        pilot.formation.regroup();
                    }
                    if pilot
                        .personality
                        .buzz_pass_by
                        .buzz_drop_bomb_on_pass_by
                        .get()
                    {
                        pilot.weapons.drop_mines();
                    }
                } else if !TurnHelper::is_within(
                    &pilot.own_ship,
                    &target_info,
                    self.head_toward_distance.get(),
                ) {
                    self.engine_throttle.set(1.0);
                    self.turn_throttle.set(1.0);
                    self.head_away();
                    self.engine_throttle
                        .set(head.buzz_head_toward_engine_throttle.get());
                    self.turn_throttle
                        .set(head.buzz_head_toward_turn_throttle.get());
                    result = BehaviorStatus::Committed;
                } else {
                    let angle = TurnHelper::get_angle_orientation_target_from(
                        pilot.own_ship.get_orientation(),
                        pilot.own_ship.get_center(),
                        target_info.get_center(),
                    );
                    match self.head_toward_style.get() {
                        HeadTowardStyle::Straight => {
                            if angle < MathConstants::PI / 8.0
                                && head.buzz_head_toward_roll_throttle.get() != 0.0
                            {
                                self.dodge.set_style(DodgeStyle::Corkscrew);
                                self.dodge
                                    .set_interval_time(head.buzz_dodge_interval_time.get());
                                self.dodge
                                    .interval_variance
                                    .set(head.buzz_dodge_interval_time_variance_percent.get());
                                self.dodge.update(delta_time);
                            } else {
                                self.head_away();
                            }
                        }
                        HeadTowardStyle::Slide => {
                            if angle < MathConstants::PI / 16.0 {
                                self.dodge.set_style(DodgeStyle::Slide);
                                self.dodge
                                    .set_interval_time(head.buzz_slide_interval_time.get());
                                self.dodge
                                    .interval_variance
                                    .set(head.buzz_slide_interval_time_variance_percent.get());
                                self.dodge.update(delta_time);
                            } else {
                                self.head_away();
                            }
                        }
                        HeadTowardStyle::Waggle => {
                            if angle < MathConstants::PI / 2.0 {
                                self.dodge.set_style(DodgeStyle::Waggle);
                                self.dodge
                                    .set_interval_time(head.buzz_dodge_interval_time.get());
                                self.dodge
                                    .interval_variance
                                    .set(head.buzz_dodge_interval_time_variance_percent.get());
                                self.dodge.set_direction(
                                    target_info.get_center() - pilot.own_ship.get_center(),
                                );
                                self.dodge.update(delta_time);
                            } else {
                                self.head_away();
                            }
                        }
                    }
                    result = BehaviorStatus::Committed;
                }
            }

            if self.buzz_state.get() == BuzzState::HeadAway {
                self.pass_by_timer
                    .set(self.pass_by_timer.get() + delta_time);
                if self.pass_by_timer.get() < self.pass_by_time.get() {
                    match self.pass_by_style.get() {
                        PassByStyle::BreakAway => {
                            self.break_away.set_turn_throttle(
                                pilot
                                    .personality
                                    .buzz_pass_by
                                    .buzz_break_turn_throttle
                                    .get(),
                            );
                            self.break_away.set_style(BreakAwayStyle::Outrun);
                            self.break_away.set_target(Some(&target_info.get_ship()));
                            self.break_away.update(delta_time);
                        }
                        PassByStyle::FlyStraight => {
                            self.face.set_target_object(ObjectId::none());
                            self.face
                                .turn(Vector::new(0.0, 0.0, self.pass_by_roll_throttle.get()));
                            self.face.update(delta_time);
                            self.r#move.set_target_object(ObjectId::none());
                            self.r#move.set_throttle(1.0);
                            self.r#move
                                .set_direction(-pilot.own_ship.get_orientation().get_k());
                            self.r#move.update(delta_time);
                        }
                        PassByStyle::EngineKill => {
                            pilot.thrust().set_engine(false);
                            self.face.face_object(Some(&target_info.get_ship()));
                            self.face.set_throttle(1.0);
                            self.face.update(delta_time);
                        }
                    }
                    result = BehaviorStatus::Committed;
                } else {
                    self.pass_by_timer.set(0.0);
                    self.head_away_timer.set(0.0);
                    self.buzz_state.set(BuzzState::HeadToward);
                    result = BehaviorStatus::Finished;
                }
            }
        }

        if pilot.surroundings.evade_break_active() {
            result = BehaviorStatus::Finished;
        }
        self.base.result.set(result);
        result
    }
    fn destruct(&self) {
        self.break_away.delete();
        self.dodge.delete();
        self.face.delete();
        self.r#move.delete();
        behavior_destruct(self);
    }
    fn activate(&self) {
        behavior_activate(self);
        let pilot = &self.base.pilot;
        self.set_avoidance(true);
        self.fly_along_distance.set(300.0);
        self.fly_along_timer.set(0.0);
        RandomPoints::vector_of_length(1.0);
        self.fly_along_time.set(5.0);
        self.aligned_timer.set(0.0);
        self.buzz_state.set(BuzzState::HeadToward);
        self.pass_by_timer.set(0.0);
        self.head_away_timer.set(0.0);

        let head = pilot.personality.buzz_head_toward.clone();
        let pass = pilot.personality.buzz_pass_by.clone();

        let head_weights = head.buzz_head_toward_style_weight.borrow().clone();
        let mut total = head_weights[HeadTowardStyle::Slide as usize];
        total += head_weights[HeadTowardStyle::Waggle as usize];
        total += head_weights[HeadTowardStyle::Straight as usize];
        let mut pick = GameRandom::next_single() * total;
        if pick < head_weights[HeadTowardStyle::Slide as usize] {
            self.head_toward_style.set(HeadTowardStyle::Slide);
        } else if pick
            < head_weights[HeadTowardStyle::Waggle as usize]
                + head_weights[HeadTowardStyle::Slide as usize]
        {
            self.head_toward_style.set(HeadTowardStyle::Waggle);
        } else {
            self.head_toward_style.set(HeadTowardStyle::Straight);
        }

        let pass_weights = pass.buzz_pass_by_style_weight.borrow().clone();
        total = pass_weights[PassByStyle::FlyStraight as usize];
        total += pass_weights[PassByStyle::EngineKill as usize];
        total += pass_weights[PassByStyle::BreakAway as usize];
        pick = GameRandom::next_single() * total;
        if pick < pass_weights[PassByStyle::FlyStraight as usize] {
            self.pass_by_style.set(PassByStyle::FlyStraight);
        } else if pick
            < pass_weights[PassByStyle::EngineKill as usize]
                + pass_weights[PassByStyle::FlyStraight as usize]
        {
            self.pass_by_style.set(PassByStyle::EngineKill);
        } else {
            self.pass_by_style.set(PassByStyle::BreakAway);
        }

        self.head_toward_distance
            .set(head.buzz_min_distance_to_head_toward.get());
        pick = GameRandom::next_single();
        let spread = pick * 2.0 - 1.0;
        self.head_toward_distance.set(
            self.head_toward_distance.get()
                * (spread * head.buzz_min_distance_to_head_toward_variance_percent.get() + 1.0),
        );
        self.head_away_time
            .set(head.buzz_max_time_to_head_away.get());
        self.pass_by_distance
            .set(pass.buzz_distance_to_pass_by.get());
        self.pass_by_time.set(pass.buzz_pass_by_time.get());
        self.engine_throttle
            .set(head.buzz_head_toward_engine_throttle.get());
        self.turn_throttle
            .set(head.buzz_head_toward_turn_throttle.get());

        self.dodge.set_throttle(self.engine_throttle.get());
        self.dodge.cone_angle.set(head.buzz_dodge_cone_angle.get());
        self.dodge
            .cone_angle_variance
            .set(head.buzz_dodge_cone_angle_variance_percent.get());
        self.dodge
            .waggle_axis_cone_angle
            .set(head.buzz_dodge_waggle_axis_cone_angle.get());
        self.dodge.roll_angle.set(head.buzz_dodge_roll_angle.get());
        self.dodge
            .set_turn_throttle(head.buzz_dodge_turn_throttle.get());
        self.dodge
            .direction_picker_state
            .weights
            .set(head.buzz_dodge_direction_weight.get());
        self.dodge
            .set_roll_throttle(head.buzz_head_toward_roll_throttle.get());
        self.dodge
            .roll_flip
            .set(head.buzz_head_toward_roll_flip_direction.get());
        self.dodge
            .slide_throttle
            .set(head.buzz_slide_throttle.get());
        self.break_away
            .direction_picker_state
            .weights
            .set(pass.buzz_break_direction_weight.get());
        self.pass_by_roll_throttle
            .set(pass.buzz_pass_by_roll_throttle.get());
    }
    fn deactivate(&self) {
        self.face.stop();
        self.r#move.stop();
        self.afterburner.stop();
        self.dodge.stop();
        self.break_away.stop();
        behavior_deactivate(self);
    }
}
