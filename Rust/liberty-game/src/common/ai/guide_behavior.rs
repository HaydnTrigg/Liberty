use crate::common::BaseWatcher;
use crate::common::EvaluateResult;
use crate::common::ObjectId;
use crate::common::SpaceObject;
use crate::common::Watcher;
use crate::common::ai::ArrivalStyle;
use crate::common::ai::Behavior;
use crate::common::ai::BehaviorBase;
use crate::common::ai::BehaviorManager;
use crate::common::ai::BehaviorStatus;
use crate::common::ai::BehaviorType;
use crate::common::ai::FollowBehavior;
use crate::common::ai::PilotState;
use crate::common::ai::TurnHelper;
use crate::common::ai::behavior_activate;
use crate::common::ai::behavior_deactivate;
use crate::common::ai::behavior_destruct;
use crate::server::GotoType;
use crate::server::ShipAiFollowDirective;
use crate::server::ShipAiGotoDirective;
use crate::server::ShipAiGuideDirective;
use crate::server::ShipAiIContentCallbackLeadProgressType;
use crate::server::ShipAiOperation;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Vector;
use std::any::Any;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct GuideBehavior {
    pub this: Weak<Self>,
    pub base: BehaviorBase,
    pub guided_ship: Rc<Watcher<Rc<dyn SpaceObject>>>,
    pub reach_range: Cell<f32>,
    pub lead: Cell<bool>,
    pub min_range: Cell<f32>,
    pub follow_range: Cell<f32>,
    pub goal: Cell<Vector>,
    pub arrive_range: Cell<f32>,
    pub closing_distance: Cell<f32>,
    pub heading_angle: Cell<f32>,
    pub goto_directive: Rc<ShipAiGotoDirective>,
    pub follow_directive: Rc<ShipAiFollowDirective>,
    pub goal_object: Rc<Watcher<Rc<dyn SpaceObject>>>,
    pub check_period: Cell<f32>,
    pub check_timer: Cell<f32>,
    pub last_goal_distance: Cell<f32>,
    pub min_closing: Cell<f32>,
    pub max_closing: Cell<f32>,
    pub max_angle: Cell<f32>,
    pub following_guided_ship: Cell<bool>,
}

impl GuideBehavior {
    pub fn new(
        owner: &Rc<dyn SpaceObject>,
        manager: &Rc<BehaviorManager>,
        pilot: &Rc<PilotState>,
    ) -> Rc<Self> {
        let guided_ship = Watcher::new(None);
        let goto_directive = ShipAiGotoDirective::new();
        let follow_directive = ShipAiFollowDirective::new();
        let goal_object = Watcher::new(None);
        let base = BehaviorBase::new(owner.clone(), manager.clone(), pilot.clone());
        goal_object.set_t(None);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            guided_ship,
            reach_range: Cell::new(0.0),
            lead: Cell::new(true),
            min_range: Cell::new(0.0),
            follow_range: Cell::new(0.0),
            goal: Cell::new(Vector::default()),
            arrive_range: Cell::new(0.0),
            closing_distance: Cell::new(0.0),
            heading_angle: Cell::new(0.0),
            goto_directive,
            follow_directive,
            goal_object,
            check_period: Cell::new(10.0),
            check_timer: Cell::new(0.0),
            last_goal_distance: Cell::new(0.0),
            min_closing: Cell::new(-10.0),
            max_closing: Cell::new(10.0),
            max_angle: Cell::new(MathConstants::PI / 8.0),
            following_guided_ship: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn follow(&self) -> Rc<FollowBehavior> {
        (self.base.manager().get(BehaviorType::Follow) as Rc<dyn Any>)
            .downcast::<FollowBehavior>()
            .unwrap_or_else(|_| panic!("Unable to cast the behavior to FollowBehavior."))
    }
}

impl Behavior for GuideBehavior {
    fn behavior_base(&self) -> &BehaviorBase {
        &self.base
    }
    fn behavior_rc(&self) -> Rc<dyn Behavior> {
        self.rc()
    }
    fn evaluate(&self) -> EvaluateResult {
        if !self.directed() {
            return EvaluateResult::Refused;
        }
        let Some(guided) = self.guided_ship.get() else {
            self.base.manager().set_behavior_result(BehaviorType::Guide);
            return EvaluateResult::Refused;
        };
        if TurnHelper::is_reachable(&self.base.pilot.own_ship, &guided, self.reach_range.get()) {
            EvaluateResult::Allowed
        } else {
            EvaluateResult::Required
        }
    }
    fn update(&self) -> BehaviorStatus {
        let pilot = &self.base.pilot;
        let manager = self.base.manager();
        let delta_time = self.base.delta_time.get();
        let set_result = |status: BehaviorStatus| {
            self.base.result.set(status);
            status
        };
        let Some(guided) = self.guided_ship.get() else {
            self.set_directed(false);
            return set_result(BehaviorStatus::Failed);
        };
        let goto_type = self.goto_directive.goto_type.get();
        if goto_type == GotoType::Object && self.goal_object.get().is_none() {
            self.set_directed(false);
            manager.set_behavior_result(BehaviorType::Guide);
            return set_result(BehaviorStatus::Finished);
        }
        if goto_type == GotoType::Object {
            self.goal
                .set(TurnHelper::get_center(self.goal_object.get().as_ref()));
        } else if goto_type == GotoType::Position {
            self.goal.set(self.goto_directive.position.get());
        }
        self.arrive_range.set(self.goto_directive.range.get());

        let goal = self.goal.get();
        let own_ship_id = pilot.own_ship.get_id();
        let guided_ship_id = guided.get_id();
        let guided_center = TurnHelper::get_center(Some(&guided));
        let distance = TurnHelper::get_distance(&pilot.own_ship, &guided);
        let clearance = TurnHelper::get_clearance(&pilot.own_ship, goal);
        let goal_distance = TurnHelper::get_distance_first_second(guided_center, goal);
        let mut goto_status = BehaviorStatus::Committed;
        let mut progress_checked = false;
        let mut guided_ship_follows_me = false;
        let guided_ship_nearer_goal = goal_distance < clearance;

        if guided.get_behavior_id() == BehaviorType::Formation {
            let mut leader: Option<Rc<dyn SpaceObject>> = None;
            guided.get_formation_leader(&mut leader);
            if let Some(leader) = leader
                && leader.get_id() == own_ship_id
            {
                self.following_guided_ship.set(false);
                guided_ship_follows_me = true;
            }
        }
        if pilot.formation.is_follower(guided_ship_id) {
            self.following_guided_ship.set(false);
        }

        if self.check_timer.get() > self.check_period.get() {
            self.check_timer.set(0.0);
            self.closing_distance
                .set(self.last_goal_distance.get() - goal_distance);
            self.heading_angle.set(f64::acos(TurnHelper::clamped_dot(
                -guided.get_orientation().get_k(),
                TurnHelper::normalized(goal - guided_center),
            ) as f64) as f32);
            self.last_goal_distance.set(goal_distance);
            progress_checked = true;
        } else {
            self.check_timer.set(self.check_timer.get() + delta_time);
        }

        if self.following_guided_ship.get() {
            if progress_checked {
                if self.closing_distance.get() < self.min_closing.get() {
                    if !guided_ship_nearer_goal {
                        manager.lead_object_event(
                            guided_ship_id,
                            ShipAiIContentCallbackLeadProgressType::FollowEndStopped,
                            distance,
                            goal,
                        );
                    }
                    self.following_guided_ship.set(false);
                } else if self.closing_distance.get() > self.max_closing.get() {
                    if self.heading_angle.get() > self.max_angle.get() {
                        if !guided_ship_nearer_goal {
                            manager.lead_object_event(
                                guided_ship_id,
                                ShipAiIContentCallbackLeadProgressType::FollowEndOffCourse,
                                distance,
                                goal,
                            );
                        }
                        self.following_guided_ship.set(false);
                    } else {
                        manager.lead_object_event(
                            guided_ship_id,
                            ShipAiIContentCallbackLeadProgressType::FollowOnCourse,
                            distance,
                            goal,
                        );
                    }
                } else if distance < self.follow_range.get() {
                    if !guided_ship_nearer_goal {
                        manager.lead_object_event(
                            guided_ship_id,
                            ShipAiIContentCallbackLeadProgressType::FollowEndClose,
                            distance,
                            goal,
                        );
                    }
                    self.following_guided_ship.set(false);
                }
            }
            if self.following_guided_ship.get() {
                let follow = self.follow();
                follow.behavior_base().delta_time.set(delta_time);
                follow.update();
            } else {
                self.follow().deactivate();
                let goto = manager.goto();
                let operation: Rc<dyn ShipAiOperation> = self.goto_directive.clone();
                goto.set_directive(&operation);
                goto.activate();
            }
        } else {
            if progress_checked {
                if guided_ship_follows_me {
                    manager.lead_object_event(
                        guided_ship_id,
                        ShipAiIContentCallbackLeadProgressType::KeepingUp,
                        distance,
                        goal,
                    );
                } else if self.closing_distance.get() < self.min_closing.get()
                    && !guided_ship_nearer_goal
                {
                    manager.lead_object_event(
                        guided_ship_id,
                        ShipAiIContentCallbackLeadProgressType::NotClosing,
                        distance,
                        goal,
                    );
                } else if self.closing_distance.get() > self.max_closing.get() {
                    if distance < self.min_range.get() {
                        if self.heading_angle.get() <= self.max_angle.get() {
                            manager.lead_object_event(
                                guided_ship_id,
                                ShipAiIContentCallbackLeadProgressType::FollowStartNear,
                                distance,
                                goal,
                            );
                            self.following_guided_ship.set(true);
                        }
                    } else if guided_ship_nearer_goal {
                        manager.lead_object_event(
                            guided_ship_id,
                            ShipAiIContentCallbackLeadProgressType::KeepingUp,
                            distance,
                            goal,
                        );
                    }
                } else if distance >= self.min_range.get() && !guided_ship_nearer_goal {
                    manager.lead_object_event(
                        guided_ship_id,
                        ShipAiIContentCallbackLeadProgressType::FollowStartFar,
                        distance,
                        goal,
                    );
                    self.following_guided_ship.set(true);
                }
            }
            if !self.following_guided_ship.get() {
                let goto = manager.goto();
                goto.behavior_base().delta_time.set(delta_time);
                goto_status = goto.update();
            } else {
                manager.goto().deactivate();
                let follow = self.follow();
                let operation: Rc<dyn ShipAiOperation> = self.follow_directive.clone();
                follow.set_directive(&operation);
                follow.activate();
            }
        }

        if (goto_status == BehaviorStatus::Finished
            || TurnHelper::get_clearance(&pilot.own_ship, self.goal.get())
                <= self.arrive_range.get())
            && TurnHelper::get_distance(&pilot.own_ship, &guided)
                <= self.goto_directive.pace_near_distance.get()
        {
            self.set_directed(false);
            manager.set_behavior_result(BehaviorType::Guide);
            return set_result(BehaviorStatus::Finished);
        }
        set_result(BehaviorStatus::Running)
    }
    fn set_directive(&self, directive: &Rc<dyn ShipAiOperation>) -> bool {
        let pilot = &self.base.pilot;
        let mut accepted = true;
        let guide = (directive.clone() as Rc<dyn Any>)
            .downcast::<ShipAiGuideDirective>()
            .unwrap_or_else(|_| panic!("Unable to cast the directive to ShipAi.GuideDirective."));
        BehaviorBase::copy_directive_goto_directive_goto_directive(
            &self.goto_directive,
            &guide.goto,
        );
        BehaviorBase::copy_directive_follow_directive_follow_directive(
            &self.follow_directive,
            &guide.follow,
        );
        self.goal_object.set_t(
            pilot
                .surroundings
                .find(self.goto_directive.target.get())
                .as_ref(),
        );
        self.check_period.set(guide.period.get());
        self.max_angle.set(guide.max_angle.get());
        self.max_closing.set(guide.max_closing.get());
        self.min_closing.set(guide.min_closing.get());
        if guide.goto.pace_object.get() != ObjectId::none() {
            self.guided_ship.set_t(
                pilot
                    .surroundings
                    .find(guide.goto.pace_object.get())
                    .as_ref(),
            );
            if self.guided_ship.get().is_some() {
                self.min_range.set(guide.goto.pace_near_distance.get());
                let offset = guide.follow.offset.get().magnitude();
                self.follow_range.set(if offset > 0.0 {
                    offset + 100.0
                } else {
                    guide.follow.distance.get()
                });
                let goto_operation: Rc<dyn ShipAiOperation> = self.goto_directive.clone();
                if !self.base.manager().goto().set_directive(&goto_operation) {
                    accepted = false;
                }
                let follow_operation: Rc<dyn ShipAiOperation> = self.follow_directive.clone();
                if !self.follow().set_directive(&follow_operation) {
                    accepted = false;
                }
            } else {
                accepted = false;
            }
        }
        self.reach_range.set(guide.range);
        self.lead.set(guide.lead.get());
        self.set_directed(accepted);
        accepted
    }
    fn object_destroyed(&self, id: ObjectId) {
        if let Some(guided) = self.guided_ship.get()
            && guided.get_id() == id
        {
            self.guided_ship.set_t(None);
        }
    }
    fn destruct(&self) {
        self.goal_object.delete();
        self.guided_ship.delete();
        behavior_destruct(self);
    }
    fn activate(&self) {
        behavior_activate(self);
        let goto = self.base.manager().goto();
        let goto_operation: Rc<dyn ShipAiOperation> = self.goto_directive.clone();
        goto.set_directive(&goto_operation);
        goto.activate();
        let follow = self.follow();
        let follow_operation: Rc<dyn ShipAiOperation> = self.follow_directive.clone();
        follow.set_directive(&follow_operation);
        follow.base.keep_throttle.set(true);
        follow.base.r#match.keep_throttle.set(true);
        follow
            .base
            .r#move
            .arrival_style
            .set(ArrivalStyle::KeepMoving);
        follow.activate();
        self.goal.set(self.goto_directive.position.get());
        self.arrive_range.set(self.goto_directive.range.get());
        self.check_timer.set(0.0);
        let target_to_goal =
            TurnHelper::get_center(self.guided_ship.get().as_ref()) - self.goal.get();
        self.following_guided_ship.set(self.lead.get());
        self.closing_distance.set(0.0);
        self.heading_angle.set(0.0);
        self.last_goal_distance.set(target_to_goal.magnitude());
    }
    fn deactivate(&self) {
        let goto = self.base.manager().goto();
        goto.deactivate();
        goto.finish();
        let follow = self.follow();
        follow.deactivate();
        follow.finish();
        behavior_deactivate(self);
    }
}
