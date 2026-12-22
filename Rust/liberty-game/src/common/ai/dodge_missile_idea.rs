use crate::common::BaseWatcher;
use crate::common::SpaceObject;
use crate::common::ThrottleType;
use crate::common::Watcher;
use crate::common::ai::BaseIdea;
use crate::common::ai::BaseIdeaBase;
use crate::common::ai::BehaviorManager;
use crate::common::ai::DodgeMissileStyle;
use crate::common::ai::IdeaStatus;
use crate::common::ai::PilotState;
use crate::common::ai::TurnHelper;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct DodgeMissileIdea {
    pub this: Weak<Self>,
    pub base: BaseIdeaBase,
    pub missile: Rc<Watcher<Rc<dyn SpaceObject>>>,
    pub style: Cell<DodgeMissileStyle>,
}

impl DodgeMissileIdea {
    pub const EVADE_DOT_LIMIT: f32 = 0.7;
    pub fn new(
        owner: &Rc<dyn SpaceObject>,
        pilot: &Rc<PilotState>,
        manager: &Rc<BehaviorManager>,
    ) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: BaseIdeaBase::new(owner.clone(), pilot.clone(), manager.clone()),
            missile: Watcher::new(None),
            style: Cell::new(DodgeMissileStyle::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        self.missile.delete();
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn set_missile(&self, missile: Option<&Rc<dyn SpaceObject>>) {
        self.missile.set_t(missile);
    }
    pub fn set_style(&self, style: DodgeMissileStyle) {
        self.style.set(style);
    }
}

impl BaseIdea for DodgeMissileIdea {
    fn base_idea_base(&self) -> &BaseIdeaBase {
        &self.base
    }
    fn base_idea_rc(&self) -> Rc<dyn BaseIdea> {
        self.rc()
    }
    fn update(&self, _delta_time: f32) -> IdeaStatus {
        let Some(missile) = self.missile.get() else {
            return IdeaStatus::Done;
        };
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

        match self.style.get() {
            DodgeMissileStyle::Afterburner => {
                thrust.set_axis_throttle(Vector::new(0.0, 0.0, 0.0));
                thrust.set_throttle(1.0, ThrottleType::Engine);
                thrust.engage_afterburner(true);
            }
            DodgeMissileStyle::Turn => {
                let to_missile =
                    TurnHelper::normalized(missile.get_position() - pilot.own_ship.get_center());
                let mut side;
                if (Vector::dot(to_missile, pilot.own_ship.get_orientation().get_k()) as f64).abs()
                    < DodgeMissileIdea::EVADE_DOT_LIMIT as f64
                {
                    side = Vector::cross(to_missile, pilot.own_ship.get_orientation().get_k());
                } else {
                    side = Vector::cross(to_missile, pilot.own_ship.get_orientation().get_j());
                }
                side = TurnHelper::normalized(side);
                let ship_up = pilot.own_ship.get_orientation().get_j();
                let mut target_orientation =
                    TurnHelper::get_orientation_orientation_direction_up_direction(
                        pilot.own_ship.get_orientation(),
                        side,
                        Some(ship_up),
                    );
                let (mut turn, _) = TurnHelper::get_angular_throttle(
                    pilot.own_ship.get_orientation(),
                    target_orientation,
                );
                TurnHelper::add_roll(
                    &pilot.own_ship,
                    manager.get_ship_up_direction(),
                    &mut target_orientation,
                    &mut turn,
                    true,
                );
                thrust.set_axis_throttle(turn);
                thrust.set_throttle(1.0, ThrottleType::Engine);
                thrust.engage_afterburner(true);
            }
            DodgeMissileStyle::Nudge => {
                let missile_direction =
                    TurnHelper::normalized(missile.get_position() - pilot.own_ship.get_center());
                if (Vector::dot(missile_direction, pilot.own_ship.get_orientation().get_k()) as f64)
                    .abs()
                    > DodgeMissileIdea::EVADE_DOT_LIMIT as f64
                {
                    thrust.set_nudge_vector(TurnHelper::normalized(Vector::cross(
                        missile_direction,
                        pilot.own_ship.get_orientation().get_j(),
                    )));
                }
            }
            DodgeMissileStyle::None => {}
        }
        IdeaStatus::Running
    }
    fn stop(&self) {
        let thrust = self.base.pilot.thrust();
        thrust.set_nudge_vector(Vector::new(0.0, 0.0, 0.0));
        thrust.set_axis_throttle(Vector::new(0.0, 0.0, 0.0));
        thrust.engage_afterburner(false);
    }
}
