use crate::common::BaseWatcher;
use crate::common::MotionEstimateThrustEquipType;
use crate::common::RandomPoints;
use crate::common::SpaceObject;
use crate::common::ThrottleType;
use crate::common::Watcher;
use crate::common::ai::BaseIdea;
use crate::common::ai::BaseIdeaBase;
use crate::common::ai::BehaviorManager;
use crate::common::ai::DirectionPickerState;
use crate::common::ai::DodgeStyle;
use crate::common::ai::IDirectionPicker;
use crate::common::ai::IdeaStatus;
use crate::common::ai::PickedDirection;
use crate::common::ai::PilotState;
use crate::common::ai::SteeringMode;
use crate::common::ai::TurnHelper;
use crate::game_random::GameRandom;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct DodgeIdea {
    pub this: Weak<Self>,
    pub base: BaseIdeaBase,
    pub threat: Rc<Watcher<Rc<dyn SpaceObject>>>,
    pub has_threat: Cell<bool>,
    pub interval_time: Cell<f32>,
    pub interval_variance: Cell<f32>,
    pub cone_angle: Cell<f32>,
    pub cone_angle_variance: Cell<f32>,
    pub waggle_axis_cone_angle: Cell<f32>,
    pub roll_angle: Cell<f32>,
    pub hold_distance: Cell<f32>,
    pub distance_factor: Cell<f32>,
    pub distance_variance: f32,
    pub dodge_direction: Cell<Vector>,
    pub has_direction: Cell<bool>,
    pub dodge_orientation: Cell<Matrix3>,
    pub time_to_next_dodge: Cell<f32>,
    pub turn_throttle: Cell<f32>,
    pub throttle: Cell<f32>,
    pub style: Cell<DodgeStyle>,
    pub slide_direction: Cell<Vector>,
    pub slide_throttle: Cell<f32>,
    pub corkscrew_throttle: Cell<Vector>,
    pub roll_flip: Cell<bool>,
    pub afterburner_engaged: Cell<bool>,
    pub speed_factor: f32,
    pub direction_picker_state: Rc<DirectionPickerState>,
}

impl DodgeIdea {
    pub fn new(
        owner: &Rc<dyn SpaceObject>,
        pilot: &Rc<PilotState>,
        manager: &Rc<BehaviorManager>,
    ) -> Rc<Self> {
        let threat = Watcher::new(None);
        let this = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: BaseIdeaBase::new(owner.clone(), pilot.clone(), manager.clone()),
            threat,
            has_threat: Cell::new(false),
            interval_time: Cell::new(5.0),
            interval_variance: Cell::new(0.0),
            cone_angle: Cell::new(MathConstants::PI / 3.0),
            cone_angle_variance: Cell::new(0.0),
            waggle_axis_cone_angle: Cell::new(0.0),
            roll_angle: Cell::new(0.0),
            hold_distance: Cell::new(150.0),
            distance_factor: Cell::new(0.0),
            distance_variance: 0.2,
            dodge_direction: Cell::new(Vector::default()),
            has_direction: Cell::new(false),
            dodge_orientation: Cell::new(Matrix3::default()),
            time_to_next_dodge: Cell::new(0.0),
            turn_throttle: Cell::new(1.0),
            throttle: Cell::new(0.0),
            style: Cell::new(DodgeStyle::RandomTurn),
            slide_direction: Cell::new(Vector::new(0.0, 0.0, 0.0)),
            slide_throttle: Cell::new(1.0),
            corkscrew_throttle: Cell::new(Vector::new(0.1, 0.0, 1.0)),
            roll_flip: Cell::new(false),
            afterburner_engaged: Cell::new(false),
            speed_factor: 1.0,
            direction_picker_state: DirectionPickerState::new(),
        });
        this.threat.set_t(None);
        this
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        self.threat.delete();
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn set_direction(&self, direction: Vector) {
        self.dodge_direction.set(direction);
        self.has_direction.set(true);
    }
    pub fn set_threat(&self, threat: Option<&Rc<dyn SpaceObject>>) {
        self.threat.set_t(threat);
        self.has_threat.set(true);
    }
    pub fn set_turn_throttle(&self, throttle: f32) {
        self.turn_throttle.set(throttle);
    }
    pub fn set_style(&self, style: DodgeStyle) {
        self.style.set(style);
    }
    pub fn set_corkscrew_turn_throttle(&self, throttle: f32) {
        let mut corkscrew_throttle = self.corkscrew_throttle.get();
        corkscrew_throttle.x = throttle;
        self.corkscrew_throttle.set(corkscrew_throttle);
    }
    pub fn set_roll_throttle(&self, throttle: f32) {
        let mut corkscrew_throttle = self.corkscrew_throttle.get();
        corkscrew_throttle.z = throttle;
        self.corkscrew_throttle.set(corkscrew_throttle);
    }
    pub fn set_interval_time(&self, time: f32) {
        self.interval_time.set(time);
    }
    pub fn set_throttle(&self, throttle: f32) {
        self.throttle.set(throttle);
    }
}

impl BaseIdea for DodgeIdea {
    fn base_idea_base(&self) -> &BaseIdeaBase {
        &self.base
    }
    fn base_idea_rc(&self) -> Rc<dyn BaseIdea> {
        self.rc()
    }
    fn update(&self, delta_time: f32) -> IdeaStatus {
        let pilot = &self.base.pilot;
        let manager = self.base.manager();
        let owner = self.base.owner();
        let avoid = manager.pathfind_manager.steering_goal.clone();
        self.time_to_next_dodge
            .set(self.time_to_next_dodge.get() - delta_time);
        if self.time_to_next_dodge.get() <= 0.0 {
            let interval_random = GameRandom::next_single();
            self.time_to_next_dodge.set(
                self.interval_time.get()
                    - self.interval_variance.get() * self.interval_time.get() * interval_random,
            );
            self.distance_factor
                .set(GameRandom::next_single() * self.distance_variance + 1.0);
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
                self.dodge_orientation
                    .set(TurnHelper::get_random_orientation(
                        toward_zone,
                        MathConstants::PI / 16.0,
                        0.0,
                    ));
            } else {
                match self.style.get() {
                    DodgeStyle::Slide => {
                        let random_direction = RandomPoints::vector_of_length(1.0);
                        if Vector::dot(random_direction, self.slide_direction.get()) > 0.7 {
                            self.slide_direction.set(-random_direction);
                        } else {
                            self.slide_direction.set(random_direction);
                        }
                    }
                    DodgeStyle::RandomTurn => {
                        let cone = (1.0
                            - GameRandom::next_single() * self.cone_angle_variance.get())
                            * self.cone_angle.get();

                        let dodge_frame = if self.has_direction.get() {
                            TurnHelper::get_orientation_orientation_direction_up_direction(
                                pilot.own_ship.get_orientation(),
                                self.dodge_direction.get(),
                                None,
                            )
                        } else {
                            let mut away = -pilot.own_ship.get_orientation().get_k();
                            if self.threat.get().is_some() {
                                let heading = TurnHelper::get_heading(self.threat.get().as_ref());
                                away = if self.has_threat.get() {
                                    heading
                                } else {
                                    -heading
                                };
                            }
                            TurnHelper::get_orientation_orientation_direction_up_direction(
                                pilot.own_ship.get_orientation(),
                                away,
                                None,
                            )
                        };
                        if pilot.own_ship.is_player() {
                            let mut level = Matrix3::default();
                            if pilot.thrust().get_level_status()
                                && TurnHelper::try_build_level_orientation(
                                    self.dodge_direction.get(),
                                    &mut level,
                                    0.999,
                                    None,
                                )
                            {
                                self.dodge_orientation
                                    .set(TurnHelper::get_random_orientation(level, cone, 0.0));
                            } else {
                                self.dodge_orientation
                                    .set(TurnHelper::get_random_orientation(
                                        pilot.own_ship.get_orientation(),
                                        cone,
                                        self.roll_angle.get(),
                                    ));
                            }
                        } else {
                            self.dodge_orientation
                                .set(TurnHelper::get_random_orientation(
                                    dodge_frame,
                                    cone,
                                    self.roll_angle.get(),
                                ));
                        }
                    }
                    DodgeStyle::Waggle => {
                        let cone = (1.0
                            - GameRandom::next_single() * self.cone_angle_variance.get())
                            * self.cone_angle.get();
                        let roll_random = GameRandom::next_single();
                        let roll = roll_random * self.waggle_axis_cone_angle.get() * 2.0
                            - self.waggle_axis_cone_angle.get();
                        let world_up = Vector::new(0.0, 1.0, 0.0);
                        let ahead = if self.has_direction.get() {
                            self.dodge_direction.get()
                        } else {
                            -pilot.own_ship.get_orientation().get_k()
                        };
                        let mut dodge_orientation =
                            TurnHelper::get_orientation_orientation_direction_up_direction(
                                pilot.own_ship.get_orientation(),
                                ahead,
                                Some(world_up),
                            );
                        self.dodge_orientation.set(dodge_orientation);
                        match self.pick_direction() {
                            PickedDirection::Left => {
                                dodge_orientation.y_rotate_right(cone);
                                dodge_orientation.x_rotate_right(roll);
                            }
                            PickedDirection::Right => {
                                dodge_orientation.y_rotate_right(-cone);
                                dodge_orientation.x_rotate_right(roll);
                            }
                            PickedDirection::Up => {
                                dodge_orientation.x_rotate_right(cone);
                                dodge_orientation.y_rotate_right(roll);
                            }
                            PickedDirection::Down => {
                                dodge_orientation.x_rotate_right(-cone);
                                dodge_orientation.y_rotate_right(roll);
                            }
                            PickedDirection::None => {}
                        }
                        self.dodge_orientation.set(dodge_orientation);
                    }
                    DodgeStyle::Corkscrew => {
                        if self.roll_flip.get() {
                            let mut corkscrew_throttle = self.corkscrew_throttle.get();
                            corkscrew_throttle.z = -corkscrew_throttle.z;
                            self.corkscrew_throttle.set(corkscrew_throttle);
                        }
                    }
                }
            }
        }

        if avoid.mode.get() == SteeringMode::Point {
            self.dodge_orientation.set(
                TurnHelper::get_orientation_orientation_direction_up_direction(
                    pilot.own_ship.get_orientation(),
                    avoid.point.get() - pilot.own_ship.get_center(),
                    None,
                ),
            );
        }

        let mut throttle = self.throttle.get();
        if let Some(threat) = self.threat.get()
            && !pilot.own_ship.is_player()
        {
            let threat_distance = TurnHelper::get_distance(&pilot.own_ship, &threat);
            if self.has_threat.get() {
                let mut speed = TurnHelper::get_speed(
                    Some(&threat),
                    1.0,
                    MotionEstimateThrustEquipType::Normal,
                );
                let scaled_hold_distance = self.distance_factor.get() * self.hold_distance.get();
                if threat_distance as f64 > scaled_hold_distance as f64 + 5.0 {
                    speed *= self.speed_factor;
                } else if (threat_distance as f64) < scaled_hold_distance as f64 - 5.0 {
                    speed = TurnHelper::get_speed(
                        Some(&owner),
                        1.0,
                        MotionEstimateThrustEquipType::Normal,
                    );
                }
                if (speed as f64) < 50.0 {
                    speed = 50.0;
                }
                throttle = TurnHelper::get_projected_throttle(
                    Some(&owner),
                    speed,
                    MotionEstimateThrustEquipType::Normal,
                );
            }
        }

        let thrust = pilot.thrust();
        if pilot.surroundings.afterburner_active() {
            self.afterburner_engaged.set(true);
            thrust.engage_afterburner(true);
            throttle = 1.0;
        } else {
            if self.afterburner_engaged.get() {
                thrust.engage_afterburner(false);
            }
            self.afterburner_engaged.set(false);
        }
        thrust.set_throttle(throttle, ThrottleType::Engine);

        match self.style.get() {
            DodgeStyle::Slide => {
                if avoid.mode.get() == SteeringMode::None {
                    let slide_direction = self.slide_direction.get();
                    if (Vector::dot(pilot.own_ship.get_orientation().get_k(), slide_direction)
                        as f64)
                        .abs()
                        < 0.9999f32 as f64
                    {
                        let side = Vector::cross(
                            slide_direction,
                            pilot.own_ship.get_orientation().get_k(),
                        );
                        thrust.ramp_nudge_vector(
                            self.slide_throttle.get() * TurnHelper::normalized(side),
                            delta_time,
                        );
                    } else {
                        thrust.set_nudge_vector(pilot.own_ship.get_orientation().get_i());
                    }
                    let mut level = TurnHelper::get_level_orientation(
                        pilot.own_ship.get_orientation(),
                        -pilot.own_ship.get_orientation().get_k(),
                        Vector::new(0.0, 1.0, 0.0),
                    );
                    let (mut turn, _angle) =
                        TurnHelper::get_angular_throttle(pilot.own_ship.get_orientation(), level);
                    TurnHelper::add_roll(
                        &pilot.own_ship,
                        manager.get_ship_up_direction(),
                        &mut level,
                        &mut turn,
                        true,
                    );
                    turn = TurnHelper::get_turn_throttle(
                        pilot.ship.get().as_ref(),
                        turn,
                        level,
                        0.0,
                        MathConstants::PI / 8.0,
                        true,
                    );
                    if pilot.surroundings.roll_active() {
                        turn = TurnHelper::rotate(pilot.own_ship.get_orientation(), 0.0, 0.0, 1.0);
                    }
                    thrust.set_axis_throttle(turn);
                }
            }
            DodgeStyle::Waggle | DodgeStyle::RandomTurn => {
                let (mut turn, _angle) = TurnHelper::get_angular_throttle(
                    pilot.own_ship.get_orientation(),
                    self.dodge_orientation.get(),
                );
                turn *= self.turn_throttle.get();
                let mut dodge_orientation = self.dodge_orientation.get();
                TurnHelper::add_roll(
                    &pilot.own_ship,
                    manager.get_ship_up_direction(),
                    &mut dodge_orientation,
                    &mut turn,
                    true,
                );
                self.dodge_orientation.set(dodge_orientation);
                turn = TurnHelper::get_turn_throttle(
                    pilot.ship.get().as_ref(),
                    turn,
                    self.dodge_orientation.get(),
                    0.0,
                    MathConstants::PI / 8.0,
                    true,
                );
                if pilot.surroundings.roll_active() {
                    turn = TurnHelper::rotate(pilot.own_ship.get_orientation(), 0.0, 0.0, 1.0);
                }
                thrust.set_axis_throttle(turn);
            }
            DodgeStyle::Corkscrew => {
                let corkscrew_throttle = self.corkscrew_throttle.get();
                thrust.set_axis_throttle(TurnHelper::rotate(
                    pilot.own_ship.get_orientation(),
                    corkscrew_throttle.x,
                    corkscrew_throttle.y,
                    corkscrew_throttle.z,
                ));
            }
        }
        IdeaStatus::Running
    }
    fn stop(&self) {
        self.time_to_next_dodge.set(0.0);
        let thrust = self.base.pilot.thrust();
        thrust.set_nudge_vector(Vector::new(0.0, 0.0, 0.0));
        thrust.set_axis_throttle(Vector::new(0.0, 0.0, 0.0));
        thrust.engage_afterburner(false);
        self.distance_factor.set(0.0);
    }
}

impl IDirectionPicker for DodgeIdea {
    fn direction_picker_state(&self) -> Rc<DirectionPickerState> {
        self.direction_picker_state.clone()
    }
}
