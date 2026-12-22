use crate::common::BaseWatcher;
use crate::common::EvaluateResult;
use crate::common::ObjectId;
use crate::common::SpaceObject;
use crate::common::ThrottleType;
use crate::common::Watcher;
use crate::common::ai::AfterburnerIdea;
use crate::common::ai::BaseIdea;
use crate::common::ai::Behavior;
use crate::common::ai::BehaviorBase;
use crate::common::ai::BehaviorManager;
use crate::common::ai::BehaviorStatus;
use crate::common::ai::BreakAwayIdea;
use crate::common::ai::BreakAwayStyle;
use crate::common::ai::DodgeIdea;
use crate::common::ai::DodgeMissileIdea;
use crate::common::ai::DodgeMissileStyle;
use crate::common::ai::DodgeStyle;
use crate::common::ai::EvadeMode;
use crate::common::ai::Formation;
use crate::common::ai::IdeaStatus;
use crate::common::ai::PilotState;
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

pub struct EvadeBehavior {
    pub this: Weak<Self>,
    pub base: BehaviorBase,
    pub mode: Cell<EvadeMode>,
    pub dodge: Rc<DodgeIdea>,
    pub break_away: Rc<BreakAwayIdea>,
    pub dodge_missile: Rc<DodgeMissileIdea>,
    pub afterburner: Rc<AfterburnerIdea>,
    pub threat: Rc<Watcher<Rc<dyn SpaceObject>>>,
    pub dodge_time: Cell<f32>,
    pub break_time: Cell<f32>,
    pub evade_timer: Cell<f32>,
    pub forced_break: Cell<bool>,
    pub dodge_more: Cell<bool>,
    pub no_dodge: bool,
    pub no_break: bool,
    pub dodge_ahead_cosine: Cell<f32>,
    pub threat_ahead_cosine: f32,
}

impl EvadeBehavior {
    pub fn new(
        owner: &Rc<dyn SpaceObject>,
        manager: &Rc<BehaviorManager>,
        pilot: &Rc<PilotState>,
    ) -> Rc<Self> {
        let threat = Watcher::new(None);
        let base = BehaviorBase::new(owner.clone(), manager.clone(), pilot.clone());
        threat.set_t(None);
        let dodge = DodgeIdea::new(owner, pilot, manager);
        dodge.cone_angle.set(MathConstants::PI / 2.0);
        dodge.hold_distance.set(50.0);
        dodge.set_interval_time(6.0);
        let break_away = BreakAwayIdea::new(owner, pilot, manager);
        let dodge_missile = DodgeMissileIdea::new(owner, pilot, manager);
        let afterburner = AfterburnerIdea::new(owner, pilot, manager);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            mode: Cell::new(EvadeMode::None),
            dodge,
            break_away,
            dodge_missile,
            afterburner,
            threat,
            dodge_time: Cell::new(10.0),
            break_time: Cell::new(3.0),
            evade_timer: Cell::new(0.0),
            forced_break: Cell::new(false),
            dodge_more: Cell::new(false),
            no_dodge: false,
            no_break: false,
            dodge_ahead_cosine: Cell::new(0.0),
            threat_ahead_cosine: 0.707,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn required_threat(&self) -> Rc<dyn SpaceObject> {
        self.threat
            .get()
            .unwrap_or_else(|| panic!("The evade has no threat."))
    }
    pub fn pick_dodge_style(&self) -> DodgeStyle {
        let weights = self
            .base
            .pilot
            .personality
            .evade_dodge
            .evade_dodge_style_weight
            .borrow()
            .clone();
        let mut total = weights[DodgeStyle::Waggle as usize];
        total += weights[DodgeStyle::RandomTurn as usize];
        total += weights[DodgeStyle::Slide as usize];
        total += weights[DodgeStyle::Corkscrew as usize];
        let pick = GameRandom::next_single() * total;
        let mut sum = weights[DodgeStyle::Waggle as usize];
        if pick < sum {
            return DodgeStyle::Waggle;
        }
        sum += weights[DodgeStyle::RandomTurn as usize];
        if pick < sum {
            return DodgeStyle::RandomTurn;
        }
        sum += weights[DodgeStyle::Slide as usize];
        if pick < sum {
            return DodgeStyle::Slide;
        }
        DodgeStyle::Corkscrew
    }
}

impl Behavior for EvadeBehavior {
    fn behavior_base(&self) -> &BehaviorBase {
        &self.base
    }
    fn behavior_rc(&self) -> Rc<dyn Behavior> {
        self.rc()
    }
    fn evaluate(&self) -> EvaluateResult {
        let pilot = &self.base.pilot;
        let mut status = EvaluateResult::Refused;
        if pilot.personality.job.force_attack_formation.get()
            && pilot.surroundings.evade_break_active()
        {
            self.forced_break.set(true);
            self.evade_timer.set(self.dodge_time.get());
            status = EvaluateResult::Required;
        }
        if pilot.surroundings.is_missile_near() {
            return EvaluateResult::Required;
        }
        if pilot.formation.is_following() {
            return EvaluateResult::Refused;
        }

        self.threat.set_t(
            pilot
                .surroundings
                .find_threat(pilot.personality.evade_dodge.evade_activate_range.get())
                .as_ref(),
        );
        if self.threat.get().is_some() {
            let owner = self.base.owner();
            let mut target: Option<Rc<dyn SpaceObject>> = None;
            self.required_threat().get_target(&mut target);
            if let Some(target) = target {
                if TurnHelper::get_current_speed(self.threat.get().as_ref()) > 1.0
                    && TurnHelper::is_clear(
                        self.required_threat().get_position(),
                        Some(&owner),
                        self.threat_ahead_cosine,
                    )
                    && target.get_id() == pilot.own_ship.get_id()
                {
                    return EvaluateResult::Allowed;
                }
                let mut followers: Vec<Option<Rc<dyn SpaceObject>>> =
                    vec![None; Formation::LISTED_FOLLOWERS as usize];
                let count = owner
                    .get_formation_followers(&mut followers, Formation::LISTED_FOLLOWERS as u32);
                for follower_index in 0..count {
                    if let Some(follower) = &followers[follower_index as usize]
                        && TurnHelper::is_clear(
                            self.required_threat().get_position(),
                            Some(follower),
                            self.threat_ahead_cosine,
                        )
                        && target.get_id() == follower.get_id()
                    {
                        return EvaluateResult::Allowed;
                    }
                }
            }
        }
        status
    }
    fn update(&self) -> BehaviorStatus {
        let pilot = &self.base.pilot;
        let owner = self.base.owner();
        let delta_time = self.base.delta_time.get();
        let set_result = |status: BehaviorStatus| {
            self.base.result.set(status);
            status
        };
        if !pilot.own_ship.is_player()
            && (self.threat.get().is_none()
                || !TurnHelper::is_clear(
                    self.required_threat().get_position(),
                    Some(&owner),
                    self.threat_ahead_cosine,
                ))
        {
            return set_result(BehaviorStatus::Finished);
        }

        let old_mode = self.mode.get();
        if pilot.surroundings.is_missile_near() {
            self.mode.set(EvadeMode::Missile);
        } else if pilot.surroundings.brake_reverse_active() {
            self.mode.set(EvadeMode::BrakeReverse);
        } else if !self.no_dodge && self.evade_timer.get() < self.dodge_time.get() {
            self.mode.set(EvadeMode::Dodge);
        } else if !self.no_break
            && self.break_time.get() + self.dodge_time.get() > self.evade_timer.get()
        {
            self.mode.set(EvadeMode::Break);
        } else {
            return set_result(BehaviorStatus::Finished);
        }

        if old_mode != self.mode.get() {
            let formation = pilot.personality.formation.clone();
            if self.mode.get() == EvadeMode::Dodge {
                if formation.break_apart_formation_on_evade_dodge.get() {
                    pilot
                        .formation
                        .break_formation(formation.break_formation_on_evade_dodge_time.get());
                }
                if formation.regroup_formation_on_evade_dodge.get() {
                    pilot.formation.regroup();
                }
            }
            if self.mode.get() == EvadeMode::Break {
                if formation.break_apart_formation_on_evade_break.get() {
                    pilot
                        .formation
                        .break_formation(formation.break_formation_on_evade_break_time.get());
                }
                if formation.regroup_formation_on_evade_break.get() {
                    pilot.formation.regroup();
                }
            }
            self.deactivate();
        }

        self.evade_timer.set(self.evade_timer.get() + delta_time);
        match self.mode.get() {
            EvadeMode::Missile => {
                let mut style = DodgeMissileStyle::None;
                if pilot.surroundings.is_missile_break_time() {
                    style = DodgeMissileStyle::Turn;
                } else if pilot.surroundings.is_missile_slide_time() {
                    style = DodgeMissileStyle::Nudge;
                } else if pilot.surroundings.is_missile_afterburn_time() {
                    style = DodgeMissileStyle::Afterburner;
                }
                if style as i32 >= DodgeMissileStyle::Afterburner as i32 {
                    self.dodge_missile
                        .set_missile(pilot.surroundings.closest_missile.get().as_ref());
                    self.dodge_missile.set_style(style);
                    self.dodge_missile.update(delta_time);
                }
                set_result(BehaviorStatus::Running)
            }
            EvadeMode::BrakeReverse => {
                if self.threat.get().is_some()
                    && !TurnHelper::is_clear(
                        self.required_threat().get_position(),
                        Some(&owner),
                        0.7,
                    )
                {
                    return set_result(BehaviorStatus::Finished);
                }
                self.break_away.set_style(BreakAwayStyle::Reverse);
                set_result(
                    if self.break_away.update(delta_time) != IdeaStatus::Running {
                        BehaviorStatus::Finished
                    } else {
                        BehaviorStatus::Committed
                    },
                )
            }
            EvadeMode::Dodge => {
                if self.threat.get().is_some()
                    && !TurnHelper::is_clear(
                        self.required_threat().get_position(),
                        Some(&owner),
                        self.dodge_ahead_cosine.get(),
                    )
                {
                    pilot.thrust().set_axis_throttle(Vector::new(0.0, 0.0, 0.0));
                    pilot.thrust().set_nudge_vector(Vector::new(0.0, 0.0, 0.0));
                    pilot.thrust().set_throttle(1.0, ThrottleType::Engine);
                    return set_result(BehaviorStatus::Committed);
                }
                if self.dodge_more.get() {
                    let evade = pilot.personality.evade_dodge.clone();
                    self.dodge.cone_angle.set(
                        if MathConstants::PI / 2.0 < evade.evade_dodge_cone_angle.get() * 3.0 {
                            MathConstants::PI / 2.0
                        } else {
                            evade.evade_dodge_cone_angle.get() * 3.0
                        },
                    );
                    self.dodge.waggle_axis_cone_angle.set(
                        if MathConstants::PI / 2.0
                            < evade.evade_dodge_waggle_axis_cone_angle.get() * 3.0
                        {
                            MathConstants::PI / 2.0
                        } else {
                            evade.evade_dodge_waggle_axis_cone_angle.get() * 3.0
                        },
                    );
                    let interval = evade.evade_dodge_interval_time.get();
                    self.dodge.set_interval_time(if interval > 1.0 {
                        interval * 0.5
                    } else {
                        interval * 2.0
                    });
                    self.dodge.set_turn_throttle(1.0);
                    self.dodge.slide_throttle.set(1.0);
                }
                self.dodge.update(delta_time);
                if TurnHelper::is_reachable(&pilot.own_ship, &self.required_threat(), 50.0) {
                    self.afterburner.update(delta_time);
                } else {
                    self.afterburner.stop();
                }
                set_result(BehaviorStatus::Committed)
            }
            EvadeMode::Break => set_result(
                if self.break_away.update(delta_time) != IdeaStatus::Running {
                    BehaviorStatus::Finished
                } else {
                    BehaviorStatus::Committed
                },
            ),
            EvadeMode::None => set_result(BehaviorStatus::Finished),
        }
    }
    fn frame_update(&self) {
        let pilot = &self.base.pilot;
        self.forced_break.set(false);
        if pilot.personality.job.force_attack_formation.get() {
            self.forced_break
                .set(pilot.surroundings.evade_break_active());
        }
        if self.forced_break.get() {
            self.evade_timer.set(self.dodge_time.get());
        }
        if !self.dodge_more.get() {
            self.dodge_more
                .set(pilot.surroundings.evade_dodge_more_active());
        }
    }
    fn object_destroyed(&self, id: ObjectId) {
        if let Some(threat) = self.threat.get()
            && threat.get_id() == id
        {
            self.threat.set_t(None);
        }
    }
    fn destruct(&self) {
        self.threat.delete();
        self.dodge_missile.delete();
        self.break_away.delete();
        self.dodge.delete();
        behavior_destruct(self);
    }
    fn activate(&self) {
        behavior_activate(self);
        let pilot = &self.base.pilot;
        self.mode.set(EvadeMode::None);
        self.set_avoidance(true);
        self.evade_timer.set(0.0);
        self.dodge.set_threat(self.threat.get().as_ref());
        self.break_away.set_threat(self.threat.get().as_ref());
        if pilot.own_ship.is_player() {
            let mut throttle = 1.0f32;
            self.base.owner().get_throttle(&mut throttle);
            self.dodge.set_throttle(throttle);
            self.break_away.set_throttle(throttle);
        }

        let evade = pilot.personality.evade_dodge.clone();
        let evade_break = pilot.personality.evade_break.clone();
        self.dodge
            .cone_angle
            .set(evade.evade_dodge_cone_angle.get());
        self.dodge
            .cone_angle_variance
            .set(evade.evade_dodge_cone_angle_variance_percent.get());
        self.dodge
            .waggle_axis_cone_angle
            .set(evade.evade_dodge_waggle_axis_cone_angle.get());
        self.dodge
            .roll_angle
            .set(evade.evade_dodge_roll_angle.get());
        self.dodge
            .set_interval_time(evade.evade_dodge_interval_time.get());
        self.dodge
            .interval_variance
            .set(evade.evade_dodge_interval_time_variance_percent.get());
        self.dodge
            .hold_distance
            .set(evade.evade_dodge_distance.get());
        self.dodge_time.set(evade.evade_dodge_time.get());
        self.break_time.set(evade_break.evade_break_time.get());
        self.dodge
            .set_turn_throttle(evade.evade_dodge_turn_throttle.get());
        self.dodge
            .slide_throttle
            .set(evade.evade_dodge_slide_throttle.get());
        self.dodge
            .set_corkscrew_turn_throttle(evade.evade_dodge_corkscrew_turn_throttle.get());
        self.dodge
            .set_roll_throttle(evade.evade_dodge_corkscrew_roll_throttle.get());
        self.dodge
            .roll_flip
            .set(evade.evade_dodge_corkscrew_roll_flip_direction.get());
        self.dodge
            .direction_picker_state
            .weights
            .set(evade.evade_dodge_direction_weight.get());
        let dodge_style = self.pick_dodge_style();
        self.dodge.set_style(dodge_style);
        if dodge_style == DodgeStyle::Slide {
            self.dodge_ahead_cosine
                .set((-f64::cos((MathConstants::PI / 3.0) as f64)) as f32);
        }

        let weights = evade_break.evade_break_style_weight.borrow().clone();
        let mut total = weights[BreakAwayStyle::Outrun as usize];
        total += weights[BreakAwayStyle::Sideways as usize];
        total += weights[BreakAwayStyle::Reverse as usize];
        let pick = GameRandom::next_single() * total;
        let break_style = if pick < weights[BreakAwayStyle::Reverse as usize] {
            BreakAwayStyle::Reverse
        } else if pick
            < weights[BreakAwayStyle::Outrun as usize] + weights[BreakAwayStyle::Reverse as usize]
        {
            BreakAwayStyle::Sideways
        } else {
            BreakAwayStyle::Outrun
        };
        self.break_away.set_style(break_style);
        self.break_away
            .attempt_reverse_time
            .set(evade_break.evade_break_attempt_reverse_time.get());
        self.break_away
            .reverse_distance
            .set(evade_break.evade_break_reverse_distance.get());
        self.break_away
            .set_turn_throttle(evade_break.evade_break_turn_throttle.get());
        self.break_away
            .set_roll_throttle(evade_break.evade_break_roll_throttle.get());
        self.break_away
            .set_interval_time(evade_break.evade_break_interval_time.get());
        self.break_away
            .direction_picker_state
            .weights
            .set(evade_break.evade_break_direction_weight.get());
        let mut spread = evade_break.evade_break_afterburner_delay.get();
        spread *= evade_break
            .evade_break_afterburner_delay_variance_percent
            .get();
        let jitter = GameRandom::next_single() * spread;
        self.break_away
            .afterburner_delay
            .set(evade_break.evade_break_afterburner_delay.get() - jitter);
        if pilot.own_ship.is_player() {
            self.dodge
                .set_direction(-pilot.own_ship.get_orientation().get_k());
        }
    }
    fn deactivate(&self) {
        self.dodge_more.set(false);
        self.dodge.stop();
        self.break_away.stop();
        self.dodge_missile.stop();
        self.afterburner.stop();
        behavior_deactivate(self);
    }
}
