use crate::common::BehaviorEvent;
use crate::common::EvaluateResult;
use crate::common::ObjectId;
use crate::common::ReadOnlySpaceObject;
use crate::common::SpaceObject;
use crate::common::StrafeDirection;
use crate::common::ai::BaseFollowerBehavior;
use crate::common::ai::BaseFollowerBehaviorBase;
use crate::common::ai::BaseIdea;
use crate::common::ai::Behavior;
use crate::common::ai::BehaviorBase;
use crate::common::ai::BehaviorManager;
use crate::common::ai::BehaviorStatus;
use crate::common::ai::PilotState;
use crate::common::ai::TurnHelper;
use crate::common::ai::base_follower_behavior_activate;
use crate::common::ai::base_follower_behavior_deactivate;
use crate::server::ShipAiFollowDirective;
use crate::server::ShipAiOperation;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use std::any::Any;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct FollowBehavior {
    pub this: Weak<Self>,
    pub base: BaseFollowerBehaviorBase,
    pub follow_distance: Cell<f32>,
    pub offset_length: Cell<f32>,
    pub look_ahead_time: f32,
    pub max_range: Cell<f32>,
}

impl FollowBehavior {
    pub fn new(
        owner: &Rc<dyn SpaceObject>,
        manager: &Rc<BehaviorManager>,
        pilot: &Rc<PilotState>,
    ) -> Rc<Self> {
        let base = BaseFollowerBehaviorBase::new(owner, manager, pilot);
        base.in_lane.set(false);
        base.left_lane.set(false);
        base.offset.set(Vector::new(0.0, 0.0, 0.0));
        base.leader_left_system.set(false);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            follow_distance: Cell::new(150.0),
            offset_length: Cell::new(0.0),
            look_ahead_time: 2.0,
            max_range: Cell::new(400.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Behavior for FollowBehavior {
    fn behavior_base(&self) -> &BehaviorBase {
        &self.base.base
    }
    fn behavior_rc(&self) -> Rc<dyn Behavior> {
        self.rc()
    }
    fn evaluate(&self) -> EvaluateResult {
        if self.directed()
            && let Some(leader) = self.base.leader.get()
        {
            return if TurnHelper::is_reachable(
                &self.base.base.pilot.own_ship,
                &leader,
                self.max_range.get(),
            ) {
                EvaluateResult::Allowed
            } else {
                EvaluateResult::Required
            };
        }
        EvaluateResult::Refused
    }
    fn update(&self) -> BehaviorStatus {
        crate::common::ai::base_follower_behavior_update(self)
    }
    fn frame_update(&self) {
        crate::common::ai::base_follower_behavior_frame_update(self)
    }
    fn set_directive(&self, directive: &Rc<dyn ShipAiOperation>) -> bool {
        let follower = &self.base;
        let pilot = &follower.base.pilot;
        let follow = (directive.clone() as Rc<dyn Any>)
            .downcast::<ShipAiFollowDirective>()
            .unwrap_or_else(|_| panic!("Unable to cast the directive to ShipAi.FollowDirective."));
        follower
            .leader
            .set_t(pilot.surroundings.find(follow.target.get()).as_ref());
        if follower.leader.get().is_some() {
            follower.offset.set(follow.offset.get());
            self.offset_length.set(follower.offset.get().magnitude());
            self.follow_distance.set(follow.distance.get());
            follower
                .base
                .owner()
                .set_follow_offset(follower.offset.get());
            pilot
                .formation
                .set_follow_leader(follower.leader.get().as_ref());
            self.set_directed(true);
            return true;
        }
        self.max_range.set(follow.max_range.get());
        self.set_directed(false);
        false
    }
    fn object_destroyed(&self, id: ObjectId) {
        crate::common::ai::base_follower_behavior_object_destroyed(self, id)
    }
    fn notify(&self, event: &Rc<dyn BehaviorEvent>) {
        crate::common::ai::base_follower_behavior_notify(self, event)
    }
    fn destruct(&self) {
        crate::common::ai::base_follower_behavior_destruct(self)
    }
    fn activate(&self) {
        base_follower_behavior_activate(self);
        if let Some(leader) = self.base.leader.get() {
            leader.add_follow_follower(&self.base.base.owner());
            self.base
                .base
                .pilot
                .formation
                .set_follow_leader(Some(&leader));
        }
    }
    fn deactivate(&self) {
        base_follower_behavior_deactivate(self);
        if let Some(leader) = self.base.leader.get() {
            leader.remove_follow_follower(Some(&self.base.base.owner()));
            self.base.base.pilot.formation.set_follow_leader(None);
        }
    }
    fn update_afterburner(&self, engaged: bool) {
        crate::common::ai::base_follower_behavior_update_afterburner(self, engaged)
    }
    fn evaluate_for_player(&self) -> EvaluateResult {
        let owner = self.base.base.owner();
        let mut target: Option<Rc<dyn SpaceObject>> = None;
        owner.get_target(&mut target);
        if target.is_some() {
            let mut using_lane = false;
            owner.is_using_tradelane(&mut using_lane);
            if !using_lane && TurnHelper::get_object_type(target.as_ref()).is_ship() {
                return EvaluateResult::Allowed;
            }
        }
        EvaluateResult::Refused
    }
    fn update_slide_strafe_burst(&self, direction: StrafeDirection) {
        crate::common::ai::base_follower_behavior_update_slide_strafe_burst(self, direction)
    }
}

impl BaseFollowerBehavior for FollowBehavior {
    fn base_follower_behavior_base(&self) -> &BaseFollowerBehaviorBase {
        &self.base
    }
    fn base_follower_behavior_rc(&self) -> Rc<dyn BaseFollowerBehavior> {
        self.rc()
    }
    fn fly_to_leader(&self) {
        let follower = &self.base;
        let Some(leader) = follower.leader.get() else {
            return;
        };
        let pilot = &follower.base.pilot;
        let delta_time = follower.base.delta_time.get();
        let mut leader_orientation = TurnHelper::get_orientation(&leader);
        let mut range = self.follow_distance.get();
        let center = TurnHelper::get_center(Some(&leader));
        let follow_point;
        let mut behind = false;
        let offset = follower.offset.get();
        if offset.equal(Vector::new(0.0, 0.0, 0.0), 0.0) {
            let mut follow = Transform::identity();
            let owner: Rc<dyn ReadOnlySpaceObject> = follower.base.owner();
            if leader.generate_follow_offset(Some(&owner), &mut follow) {
                follow_point = follow.translation;
                leader_orientation = follow.orientation;
                range = 50.0;
            } else {
                follow_point = leader_orientation * offset + center;
                behind = true;
            }
        } else {
            follow_point = leader_orientation * offset + center;
        }

        let mut update_match = true;
        if behind {
            follower.r#match.set_target_distance(&leader, range);
            follower.face.face_object(Some(&leader));
        } else {
            follower.r#match.set_target(&leader, follow_point);
            if TurnHelper::get_distance(&pilot.own_ship, &leader) < self.offset_length.get() + 100.0
            {
                let mut speed = TurnHelper::get_current_speed(Some(&leader));
                if speed < 1.0 {
                    speed = 1.0;
                    update_match = false;
                    follower.r#match.keep_throttle.set(false);
                    follower.r#match.stop();
                    follower
                        .r#match
                        .keep_throttle
                        .set(follower.keep_throttle.get());
                }
                let along = TurnHelper::project(
                    pilot.own_ship.get_center() - follow_point,
                    leader_orientation.get_k(),
                )
                .magnitude();
                let ahead = -leader_orientation.get_k()
                    * (speed * self.look_ahead_time + pilot.own_ship.get_radius() + along);
                follower.face.face_position(follow_point + ahead);
            } else {
                follower.face.face_position(follow_point);
            }
        }
        if update_match {
            follower.r#match.update(delta_time);
        }
        follower.face.update(delta_time);
    }
    fn get_leader_offset(&self, leader: &Rc<dyn SpaceObject>) -> Vector {
        TurnHelper::get_orientation(leader) * self.base.offset.get()
    }
}
