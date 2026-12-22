use crate::common::BaseWatcher;
use crate::common::DirectiveInfoKind;
use crate::common::DockCancelReason;
use crate::common::EquippedObjectBase;
use crate::common::MotionEstimateThrustEquipType;
use crate::common::ObjectId;
use crate::common::ReadOnlySpaceObject;
use crate::common::Ship;
use crate::common::SpaceObject;
use crate::common::Watcher;
use crate::common::ai::BehaviorManager;
use crate::common::ai::BehaviorType;
use crate::common::ai::FollowerOrder;
use crate::common::ai::FormationInfo;
use crate::common::ai::PilotState;
use crate::common::ai::SpeedLimit;
use crate::common::ai::TurnHelper;
use crate::server::ShipAiDirectivePriority;
use crate::server::space::ShipRequest;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct Formation {
    pub this: Weak<Self>,
    pub force_attack_cycle_time: Cell<f32>,
    pub exit_time: Cell<f32>,
    pub pilot: Weak<PilotState>,
    pub leader: Rc<Watcher<Rc<dyn SpaceObject>>>,
    pub follow_leader: Rc<Watcher<Rc<dyn SpaceObject>>>,
    pub followers: RefCell<Vec<Option<Rc<dyn SpaceObject>>>>,
    pub free_turn_angle: f32,
    pub slow_turn_angle: f32,
    pub lane_ring: Cell<ObjectId>,
    pub lane_next_ring: Cell<ObjectId>,
    pub in_lane: Cell<bool>,
    pub leader_gone: Cell<bool>,
    pub leader_docking: Cell<bool>,
    pub exiting: Cell<bool>,
    pub leader_holds_fire: Cell<bool>,
    pub lane_instant: Cell<bool>,
    pub force_attack: Cell<bool>,
    pub breaking_apart: Cell<bool>,
    pub leader_dying: Cell<bool>,
    pub left_formation: Cell<bool>,
}

impl Formation {
    pub const MAX_FOLLOWERS: i32 = 32;
    pub const LISTED_FOLLOWERS: i32 = 16;
    pub fn new(pilot: Weak<PilotState>) -> Rc<Self> {
        let formation = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            force_attack_cycle_time: Cell::new(0.0),
            exit_time: Cell::new(0.0),
            pilot,
            leader: Watcher::new(None),
            follow_leader: Watcher::new(None),
            followers: RefCell::new(vec![None; Self::MAX_FOLLOWERS as usize]),
            free_turn_angle: 0.1,
            slow_turn_angle: 0.2,
            lane_ring: Cell::new(ObjectId::none()),
            lane_next_ring: Cell::new(ObjectId::none()),
            in_lane: Cell::new(false),
            leader_gone: Cell::new(false),
            leader_docking: Cell::new(false),
            exiting: Cell::new(false),
            leader_holds_fire: Cell::new(false),
            lane_instant: Cell::new(false),
            force_attack: Cell::new(false),
            breaking_apart: Cell::new(false),
            leader_dying: Cell::new(false),
            left_formation: Cell::new(false),
        });
        formation.leader.set_t(None);
        formation.follow_leader.set_t(None);
        formation
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn pilot(&self) -> Rc<PilotState> {
        self.pilot.upgrade().expect("The pilot is gone.")
    }
    pub fn reset(&self) {
        self.in_lane.set(false);
        self.leader_gone.set(false);
        self.leader_docking.set(false);
        self.exiting.set(false);
        self.leader_holds_fire.set(false);
        self.lane_instant.set(false);
        self.force_attack.set(false);
        self.breaking_apart.set(false);
        self.leader_dying.set(false);
    }
    pub fn destruct(&self) {
        self.follow_leader.delete();
        self.leader.delete();
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn update_personality(&self) {
        self.force_attack
            .set(self.pilot().personality.job.force_attack_formation.get());
    }
    pub fn object_destroyed(&self, id: ObjectId) {
        if let Some(leader) = self.leader.get()
            && leader.get_id() == id
        {
            self.leader.set_t(None);
        }
        if let Some(follow_leader) = self.follow_leader.get()
            && follow_leader.get_id() == id
        {
            self.follow_leader.set_t(None);
        }
    }
    pub fn update(&self, delta_time: f32) {
        if self.in_lane.get() && !self.leader_dying.get() {
            let leader = if self.follow_leader.get().is_some() {
                self.follow_leader.get()
            } else {
                self.leader.get()
            };
            if let Some(leader) = leader {
                let mut lane = false;
                leader.is_using_tradelane(&mut lane);
                if !lane {
                    self.in_lane.set(false);
                }
            }
        }

        let pilot = self.pilot();
        let personality = pilot.personality.clone();
        if self.force_attack.get() {
            self.force_attack_cycle_time
                .set(self.force_attack_cycle_time.get() + delta_time);
            if self.force_attack_cycle_time.get()
                > personality
                    .formation
                    .force_attack_formation_unactive_time
                    .get()
                    + personality
                        .formation
                        .force_attack_formation_active_time
                        .get()
            {
                self.force_attack_cycle_time.set(0.0);
            }
        }
        if self.force_attack.get() && self.get_leader().is_some() {
            self.exiting.set(false);
        }

        let surroundings = pilot.surroundings.clone();
        if surroundings.break_formation.get().active
            && self.force_attack.get()
            && self.get_leader().is_some()
        {
            self.exiting.set(true);
        }
        if surroundings.is_missile_break_formation_time()
            && self.force_attack.get()
            && self.get_leader().is_some()
        {
            self.exiting.set(true);
        }

        if surroundings.break_apart_formation.get().active {
            if !self.breaking_apart.get() {
                self.breaking_apart.set(true);
                self.break_formation(
                    personality
                        .formation
                        .break_formation_damage_trigger_time
                        .get(),
                );
            }
        } else if surroundings.is_missile_break_apart_formation_time() {
            if !self.breaking_apart.get() {
                self.breaking_apart.set(true);
                self.break_formation(
                    personality
                        .formation
                        .break_apart_formation_missile_reaction_time
                        .get(),
                );
            }
        } else {
            self.breaking_apart.set(false);
        }

        if self.exiting.get() {
            self.exit_time.set(self.exit_time.get() + delta_time);
        } else {
            self.exit_time.set(0.0);
        }
    }
    pub fn get_speed_limit(&self, limit: &Rc<SpeedLimit>) -> bool {
        let pilot = self.pilot();
        if pilot.ship.get().is_none() {
            return false;
        }

        let mut cruise = false;
        pilot.required_ship().is_cruise_active(&mut cruise);
        let thrust = if cruise {
            MotionEstimateThrustEquipType::Cruise
        } else {
            MotionEstimateThrustEquipType::Normal
        };
        let mut speed = TurnHelper::get_speed(pilot.ship.get().as_ref(), 1.0, thrust);
        let mut turn_speed = f32::MAX;
        limit.speed.set(speed);
        limit.throttle.set(1.0);
        limit.followers_in_place.set(true);

        let ship_object = pilot.required_ship();
        let ship_object: &dyn ReadOnlySpaceObject = &*ship_object;
        let count = {
            let mut followers = self.followers.borrow().clone();
            let count = ship_object
                .require_common_object::<Ship>()
                .get_formation_followers(&mut followers, Self::MAX_FOLLOWERS as u32)
                as u32;
            *self.followers.borrow_mut() = followers;
            count
        };
        if count == 0 {
            return false;
        }

        let orientation = pilot.own_ship.get_orientation();
        let forward = TurnHelper::get_heading(pilot.ship.get().as_ref());
        let mut largest_lag = -10000.0f32;
        let mut smallest_alignment = 1.0f32;
        let followers = self.followers.borrow().clone();
        for follower_index in 0..count {
            let Some(follower) = followers[follower_index as usize].clone() else {
                continue;
            };

            let follower_speed = follower.get_speed(1.0, thrust);
            speed = if follower_speed < speed {
                follower_speed
            } else {
                speed
            };
            let follower_turn_speed = follower.get_angular_speed_xy(1.0, 0.0);
            turn_speed = if follower_turn_speed < turn_speed {
                follower_turn_speed
            } else {
                turn_speed
            };

            let mut offset = Vector::default();
            follower.get_formation_offset(&mut offset);
            let place = orientation * offset + pilot.own_ship.get_center();
            let to_place = place - TurnHelper::get_center(Some(&follower));
            let leader_heading = -pilot.own_ship.get_orientation().get_k();
            let cosine = TurnHelper::clamped_dot(TurnHelper::normalized(to_place), leader_heading);
            let lag = cosine * to_place.magnitude();
            largest_lag = if largest_lag < lag { lag } else { largest_lag };
            let follower_aligned =
                TurnHelper::clamped_dot(forward, TurnHelper::get_heading(Some(&follower)));
            smallest_alignment = if follower_aligned < smallest_alignment {
                follower_aligned
            } else {
                smallest_alignment
            };
        }

        if largest_lag > -20.0 {
            let full_slowdown_lag = if !cruise { 300.0 } else { 1000.0 };
            let mut slowdown = largest_lag / full_slowdown_lag;
            if largest_lag < 20.0 {
                slowdown = slowdown * slowdown;
                if slowdown < 0.01 {
                    slowdown = 0.0;
                }
            }
            let slowed = speed - slowdown * speed;
            let half_speed = speed * 0.5;
            let limited_speed = if slowed < half_speed {
                half_speed
            } else {
                slowed
            };
            limit.speed.set(limited_speed);
            limit.throttle.set(TurnHelper::get_projected_throttle(
                pilot.ship.get().as_ref(),
                limited_speed,
                thrust,
            ));

            let angle = smallest_alignment.acos();
            let mut turn_limit;
            if angle < self.free_turn_angle {
                turn_limit = f32::MAX;
            } else if angle < self.slow_turn_angle {
                let scaled = turn_speed / self.slow_turn_angle * (self.slow_turn_angle - angle);
                let half_turn = turn_speed * 0.5;
                turn_limit = if scaled < half_turn {
                    half_turn
                } else {
                    scaled
                };
            } else {
                turn_limit = turn_speed * 0.2;
            }
            turn_limit = if turn_speed < turn_limit {
                turn_speed
            } else {
                turn_limit
            };
            limit.turn_speed.set(turn_limit);
        } else {
            limit.speed.set(TurnHelper::get_speed(
                pilot.ship.get().as_ref(),
                1.0,
                thrust,
            ));
            limit.throttle.set(1.0);
            limit.turn_speed.set(TurnHelper::get_turn_speed(
                pilot.ship.get().as_ref(),
                1.0,
                1.0,
            ));
        }

        if !cruise {
            limit
                .followers_in_place
                .set(largest_lag < 20.0 && smallest_alignment > 0.995);
        }
        true
    }
    pub fn is_follower(&self, id: ObjectId) -> bool {
        let pilot = self.pilot();
        if pilot.ship.get().is_none() {
            return false;
        }
        let mut followers = self.followers.borrow().clone();
        let count = pilot
            .required_ship()
            .get_formation_followers(&mut followers, Self::MAX_FOLLOWERS as u32)
            as u32;
        *self.followers.borrow_mut() = followers.clone();
        for follower_index in 0..count {
            if let Some(follower) = &followers[follower_index as usize]
                && follower.get_id() == id
            {
                return true;
            }
        }
        false
    }
    pub fn set_formation_info(
        &self,
        new_in_lane: bool,
        new_ring: ObjectId,
        new_next_ring: ObjectId,
        new_instant: bool,
    ) {
        self.in_lane.set(new_in_lane);
        self.lane_ring.set(new_ring);
        self.lane_next_ring.set(new_next_ring);
        self.lane_instant.set(new_instant);
    }
    pub fn get_formation_info(&self, formation_info: &Rc<FormationInfo>) {
        formation_info.ring.set(self.lane_ring.get());
        formation_info.next_ring.set(self.lane_next_ring.get());
        formation_info.in_lane.set(self.in_lane.get());
        formation_info.instant.set(self.lane_instant.get());
    }
    pub fn set_leader_dying(&self) {
        self.leader_dying.set(true);
    }
    pub fn update_leader(&self) {
        let pilot = self.pilot();
        let mut leader: Option<Rc<dyn SpaceObject>> = None;
        if pilot.ship.get().is_some() {
            pilot.required_ship().get_formation_leader(&mut leader);
        }
        match leader.as_ref() {
            Some(current) if current.get_id() != pilot.own_ship.get_id() && !current.is_dying() => {
                self.set_leader(Some(current));

                self.leader_holds_fire.set(false);
                let leader_object: &dyn ReadOnlySpaceObject = &**current;
                let equipped = leader_object
                    .get_common_object()
                    .and_then(|object| EquippedObjectBase::cast_game_object(Some(&object)))
                    .expect("The space object has no EquippedObject.");
                if let Some(manager) = equipped.get_behavior_interface() {
                    let directive = manager.get_current_directive();
                    self.leader_holds_fire.set(
                        directive.kind.get() == DirectiveInfoKind::Behavior
                            && directive.fire_weapons.get() == ShipAiDirectivePriority::HoldFire,
                    );
                }
            }
            _ => {
                let dying = leader.as_ref().is_some_and(|leader| leader.is_dying());
                if dying
                    || (!self.left_formation.get()
                        && !self.leader_dying.get()
                        && self.leader.get().is_some()
                        && !self.leader_gone.get())
                {
                    pilot
                        .required_ship()
                        .request_dock_cancel(DockCancelReason::FormationLost);
                }
                self.set_leader(None);
            }
        }
        self.left_formation.set(false);
    }
    pub fn set_leader(&self, leader: Option<&Rc<dyn SpaceObject>>) {
        if let Some(leader) = leader {
            if leader.get_id() == self.pilot().own_ship.get_id() {
                return;
            }
            if let Some(old_leader) = self.leader.get()
                && old_leader.get_id() != leader.get_id()
            {
                self.leader_dying.set(false);
            }
            match self.leader.get() {
                Some(current_leader) if leader.get_id() == current_leader.get_id() => {}
                _ => self.reset(),
            }
        } else {
            self.leader_dying.set(false);
        }
        self.leader.set_t(leader);
    }
    pub fn set_follow_leader(&self, leader: Option<&Rc<dyn SpaceObject>>) {
        let pilot = self.pilot();
        if leader.is_some_and(|leader| leader.get_id() == pilot.own_ship.get_id()) {
            self.follow_leader.set_t(None);
        } else {
            if let Some(leader) = leader {
                if let Some(old_leader) = self.follow_leader.get()
                    && old_leader.get_id() != leader.get_id()
                {
                    self.leader_dying.set(false);
                }
                match self.follow_leader.get() {
                    Some(current_leader) if leader.get_id() == current_leader.get_id() => {}
                    _ => self.reset(),
                }
            } else {
                self.leader_dying.set(false);
            }
            self.follow_leader.set_t(leader);
        }
        pilot
            .required_ship()
            .set_follow_leader(self.follow_leader.get().as_ref());
    }
    pub fn get_leader(&self) -> Option<Rc<dyn SpaceObject>> {
        if self.leader_dying.get() {
            None
        } else {
            self.leader.get()
        }
    }
    pub fn get_follow_leader(&self) -> Option<Rc<dyn SpaceObject>> {
        if self.leader_dying.get() {
            None
        } else {
            self.follow_leader.get()
        }
    }
    pub fn get_formation_leader(&self) -> Option<Rc<dyn SpaceObject>> {
        if self.leader_dying.get() {
            return None;
        }
        if self.follow_leader.get().is_some() {
            self.follow_leader.get()
        } else {
            self.leader.get()
        }
    }
    pub fn is_following(&self) -> bool {
        let pilot = self.pilot();
        if pilot.own_ship.is_player() || !pilot.personality.job.force_attack_formation.get() {
            return false;
        }
        let Some(leader) = self.get_leader() else {
            return false;
        };
        if self.exiting.get() || !self.force_attack.get() {
            return pilot.manager().current_behavior.get() == BehaviorType::Formation
                && self.exiting.get()
                && self.exit_time.get()
                    < pilot.personality.formation.formation_exit_max_time.get();
        }
        let manager = BehaviorManager::get_or_create(Some(&leader));
        (manager.is_none()
            || manager.is_some_and(|manager| manager.current_behavior.get() != BehaviorType::Face))
            && self.force_attack_cycle_time.get()
                <= pilot
                    .personality
                    .formation
                    .force_attack_formation_active_time
                    .get()
    }
    pub fn is_exiting(&self) -> bool {
        let pilot = self.pilot();
        !pilot.own_ship.is_player()
            && self.exiting.get()
            && self.exit_time.get() < pilot.personality.formation.formation_exit_max_time.get()
    }
    pub fn break_formation(&self, time: f32) {
        let pilot = self.pilot();
        let mut leader: Option<Rc<dyn SpaceObject>> = None;
        pilot.required_ship().get_formation_leader(&mut leader);
        if let Some(leader) = leader {
            pilot
                .manager()
                .notify_followers(Some(&leader), FollowerOrder::EndForceAttack, 0.0);
            if time > 0.0 {
                pilot
                    .manager()
                    .notify_followers(Some(&leader), FollowerOrder::ForceAttack, time);
            }
        }
    }
    pub fn regroup(&self) {
        let pilot = self.pilot();
        let mut leader: Option<Rc<dyn SpaceObject>> = None;
        pilot.required_ship().get_formation_leader(&mut leader);
        if let Some(leader) = leader {
            pilot
                .manager()
                .notify_followers(Some(&leader), FollowerOrder::ForceAttack, 0.0);
        }
    }
    pub fn leave(&self) {
        let pilot = self.pilot();
        self.left_formation.set(true);
        let id = pilot.own_ship.get_id();
        pilot
            .required_ship()
            .request_cancel(ShipRequest::Formation, id);
    }
}
