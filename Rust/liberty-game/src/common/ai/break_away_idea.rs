use crate::common::BaseWatcher;
use crate::common::SpaceObject;
use crate::common::ThrottleType;
use crate::common::Watcher;
use crate::common::ai::BaseIdea;
use crate::common::ai::BaseIdeaBase;
use crate::common::ai::BehaviorManager;
use crate::common::ai::BreakAwayStyle;
use crate::common::ai::DirectionPickerState;
use crate::common::ai::IDirectionPicker;
use crate::common::ai::IdeaStatus;
use crate::common::ai::PickedDirection;
use crate::common::ai::PilotState;
use crate::common::ai::TurnHelper;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct BreakAwayIdea {
    pub this: Weak<Self>,
    pub base: BaseIdeaBase,
    pub target: Rc<Watcher<Rc<dyn SpaceObject>>>,
    pub is_threat: Cell<bool>,
    pub style: Cell<BreakAwayStyle>,
    pub break_distance: f32,
    pub throttle: Cell<f32>,
    pub time_trying_to_reverse: Cell<f32>,
    pub attempt_reverse_time: Cell<f32>,
    pub time_reversed: Cell<f32>,
    pub reverse_distance: Cell<f32>,
    pub max_reverse_time: f32,
    pub reversing: Cell<bool>,
    pub break_orientation: Cell<Matrix3>,
    pub time_since_direction_change: Cell<f32>,
    pub interval_time: Cell<f32>,
    pub afterburner_delay: Cell<f32>,
    pub afterburner_timer: Cell<f32>,
    pub turn_throttle: Cell<f32>,
    pub roll_throttle: Cell<f32>,
    pub direction_picker_state: Rc<DirectionPickerState>,
}

impl BreakAwayIdea {
    pub fn new(
        owner: &Rc<dyn SpaceObject>,
        pilot: &Rc<PilotState>,
        manager: &Rc<BehaviorManager>,
    ) -> Rc<Self> {
        let target = Watcher::new(None);
        target.set_t(None);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: BaseIdeaBase::new(owner.clone(), pilot.clone(), manager.clone()),
            target,
            is_threat: Cell::new(true),
            style: Cell::new(BreakAwayStyle::Sideways),
            break_distance: 350.0,
            throttle: Cell::new(1.0),
            time_trying_to_reverse: Cell::new(0.0),
            attempt_reverse_time: Cell::new(4.0),
            time_reversed: Cell::new(0.0),
            reverse_distance: Cell::new(100.0),
            max_reverse_time: 6.0,
            reversing: Cell::new(false),
            break_orientation: Cell::new(Matrix3::default()),
            time_since_direction_change: Cell::new(100000.0),
            interval_time: Cell::new(100000.0),
            afterburner_delay: Cell::new(0.0),
            afterburner_timer: Cell::new(0.0),
            turn_throttle: Cell::new(1.0),
            roll_throttle: Cell::new(1.0),
            direction_picker_state: DirectionPickerState::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        self.target.delete();
    }
    pub fn delete(&self) {
        self.destruct();
    }
    fn required_target(&self) -> Rc<dyn SpaceObject> {
        self.target.get().expect("The break away has no target.")
    }
    pub fn reverse(&self) -> IdeaStatus {
        if self.target.get().is_none() {
            return IdeaStatus::Blocked;
        }
        let pilot = &self.base.pilot;
        let owner = self.base.owner();
        let thrust = pilot.thrust();
        let mut clear = false;
        if !self.reversing.get() {
            clear =
                TurnHelper::is_clear(self.required_target().get_position(), Some(&owner), -0.9999);
            if clear {
                thrust.set_nudge_vector(Vector::new(1.0, 0.0, 0.0));
            } else {
                thrust.set_nudge_vector(Vector::new(0.0, 0.0, 0.0));
            }
        }
        thrust.set_axis_throttle(Vector::new(0.0, 0.0, 0.0));
        let target_distance = TurnHelper::get_distance(&pilot.own_ship, &self.required_target());
        if self.reversing.get()
            || (target_distance < self.reverse_distance.get()
                && TurnHelper::is_clear(
                    self.required_target().get_position(),
                    Some(&owner),
                    -0.707,
                )
                && !clear)
        {
            self.reversing.set(true);
            thrust.set_throttle(-1.0, ThrottleType::Engine);
            if self.target.get().is_some()
                && TurnHelper::is_facing(&pilot.own_ship, self.target.get().as_ref(), 0.0)
            {
                self.reversing.set(false);
                return IdeaStatus::Done;
            }
            return IdeaStatus::Running;
        }
        self.reversing.set(false);
        IdeaStatus::Blocked
    }
    pub fn set_target(&self, target: Option<&Rc<dyn SpaceObject>>) {
        self.target.set_t(target);
        self.is_threat.set(false);
    }
    pub fn set_threat(&self, threat: Option<&Rc<dyn SpaceObject>>) {
        self.target.set_t(threat);
        self.is_threat.set(true);
    }
    pub fn set_interval_time(&self, time: f32) {
        self.interval_time.set(time);
    }
    pub fn set_turn_throttle(&self, throttle: f32) {
        self.turn_throttle.set(throttle);
    }
    pub fn set_roll_throttle(&self, throttle: f32) {
        self.roll_throttle.set(throttle);
    }
    pub fn set_style(&self, style: BreakAwayStyle) {
        self.style.set(style);
    }
    pub fn set_throttle(&self, throttle: f32) {
        self.throttle.set(throttle);
    }
}

impl BaseIdea for BreakAwayIdea {
    fn base_idea_base(&self) -> &BaseIdeaBase {
        &self.base
    }
    fn base_idea_rc(&self) -> Rc<dyn BaseIdea> {
        self.rc()
    }
    fn update(&self, delta_time: f32) -> IdeaStatus {
        let pilot = &self.base.pilot;
        let manager = self.base.manager();
        let thrust = pilot.thrust();
        let mut zone_direction = Vector::default();
        if manager
            .pathfind_manager
            .get_zone_direction(&mut zone_direction)
        {
            let toward_zone = TurnHelper::get_orientation_orientation_direction_up_direction(
                pilot.own_ship.get_orientation(),
                zone_direction,
                None,
            );
            let mut zone_orientation =
                TurnHelper::get_random_orientation(toward_zone, MathConstants::PI / 16.0, 0.0);
            let (mut turn, angle) = TurnHelper::get_angular_throttle(
                pilot.own_ship.get_orientation(),
                zone_orientation,
            );
            if angle > MathConstants::PI / 16.0 {
                TurnHelper::add_roll(
                    &pilot.own_ship,
                    manager.get_ship_up_direction(),
                    &mut zone_orientation,
                    &mut turn,
                    true,
                );
                thrust.set_axis_throttle(turn);
            } else {
                thrust.set_axis_throttle(Vector::new(0.0, 0.0, 0.0));
            }
            thrust.set_throttle(1.0, ThrottleType::Engine);
            return IdeaStatus::Running;
        }

        self.time_since_direction_change
            .set(self.time_since_direction_change.get() + delta_time);
        if self.time_since_direction_change.get() >= self.interval_time.get() {
            let world_up = Vector::new(0.0, 1.0, 0.0);
            let mut break_orientation =
                TurnHelper::get_orientation_orientation_direction_up_direction(
                    pilot.own_ship.get_orientation(),
                    -pilot.own_ship.get_orientation().get_k(),
                    Some(world_up),
                );
            self.break_orientation.set(break_orientation);
            match self.pick_direction() {
                PickedDirection::Left => {
                    break_orientation.y_rotate_right(2.0 * MathConstants::PI / 3.0)
                }
                PickedDirection::Right => {
                    break_orientation.y_rotate_right(-(2.0 * MathConstants::PI / 3.0))
                }
                PickedDirection::Up => {
                    break_orientation.x_rotate_right(2.0 * MathConstants::PI / 3.0)
                }
                PickedDirection::Down => {
                    break_orientation.x_rotate_right(-2.0 * MathConstants::PI / 3.0)
                }
                PickedDirection::None => {}
            }
            self.break_orientation.set(break_orientation);
            self.time_since_direction_change.set(0.0);
        }

        match self.style.get() {
            BreakAwayStyle::Sideways => {
                thrust.set_axis_throttle(TurnHelper::rotate(
                    pilot.own_ship.get_orientation(),
                    0.0,
                    0.0,
                    self.roll_throttle.get(),
                ));
                thrust.set_throttle(self.throttle.get(), ThrottleType::Engine);
                self.afterburner_timer
                    .set(self.afterburner_timer.get() + delta_time);
                if self.afterburner_timer.get() >= self.afterburner_delay.get() {
                    thrust.engage_afterburner(true);
                }
                if self.target.get().is_none() {
                    return IdeaStatus::Running;
                }
                if !TurnHelper::is_reachable(
                    &pilot.own_ship,
                    &self.required_target(),
                    self.break_distance,
                ) {
                    return IdeaStatus::Done;
                }
            }
            BreakAwayStyle::Outrun => {
                thrust.set_throttle(self.throttle.get(), ThrottleType::Engine);
                let owner = self.base.owner();
                let mut away = -owner.get_orientation().get_k();
                if self.target.get().is_some() {
                    away = if self.is_threat.get() {
                        -self.required_target().get_orientation().get_k()
                    } else {
                        self.required_target().get_orientation().get_k()
                    };
                }
                if Vector::dot(pilot.own_ship.get_heading(), away) > 0.0 {
                    let (mut turn, _) = TurnHelper::get_angular_throttle(
                        pilot.own_ship.get_orientation(),
                        self.break_orientation.get(),
                    );
                    turn *= self.turn_throttle.get();
                    turn = TurnHelper::get_turn_throttle(
                        Some(&owner),
                        turn,
                        self.break_orientation.get(),
                        0.0,
                        1.0,
                        true,
                    );
                    let mut break_orientation = self.break_orientation.get();
                    TurnHelper::add_roll(
                        &pilot.own_ship,
                        manager.get_ship_up_direction(),
                        &mut break_orientation,
                        &mut turn,
                        false,
                    );
                    self.break_orientation.set(break_orientation);
                    thrust.set_axis_throttle(turn);
                    return IdeaStatus::Running;
                }
                thrust.set_axis_throttle(TurnHelper::rotate(
                    pilot.own_ship.get_orientation(),
                    0.0,
                    0.0,
                    self.roll_throttle.get(),
                ));
                self.afterburner_timer
                    .set(self.afterburner_timer.get() + delta_time);
                if self.afterburner_timer.get() >= self.afterburner_delay.get() {
                    thrust.engage_afterburner(true);
                }
                if !TurnHelper::is_reachable(
                    &pilot.own_ship,
                    &self.required_target(),
                    self.break_distance,
                ) {
                    return IdeaStatus::Done;
                }
            }
            BreakAwayStyle::Reverse => {
                if self.time_trying_to_reverse.get() < self.attempt_reverse_time.get() {
                    match self.reverse() {
                        IdeaStatus::Running => {
                            self.time_reversed
                                .set(self.time_reversed.get() + delta_time);
                            if self.time_reversed.get() > self.max_reverse_time {
                                self.time_reversed.set(0.0);
                                return IdeaStatus::Done;
                            }
                        }
                        IdeaStatus::Done => {
                            self.time_trying_to_reverse.set(0.0);
                            self.time_reversed.set(0.0);
                            return IdeaStatus::Done;
                        }
                        IdeaStatus::Blocked => {
                            self.reversing.set(false);
                            self.time_trying_to_reverse
                                .set(self.time_trying_to_reverse.get() + delta_time);
                        }
                        _ => {}
                    }
                } else {
                    self.time_trying_to_reverse.set(0.0);
                    self.time_reversed.set(0.0);
                    self.reversing.set(false);
                }
            }
        }
        IdeaStatus::Running
    }
    fn stop(&self) {
        self.time_since_direction_change.set(100000.0);
        self.afterburner_timer.set(0.0);
        let pilot = &self.base.pilot;
        pilot.thrust().set_axis_throttle(Vector::new(0.0, 0.0, 0.0));
        if !pilot.own_ship.is_player() {
            pilot.thrust().engage_afterburner(false);
        }
    }
}

impl IDirectionPicker for BreakAwayIdea {
    fn direction_picker_state(&self) -> Rc<DirectionPickerState> {
        self.direction_picker_state.clone()
    }
}
