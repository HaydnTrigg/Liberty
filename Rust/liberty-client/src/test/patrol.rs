use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::flight::PlayerControls;
use crate::interface::KeyMap;
use crate::interface::UserCommand;
use crate::screens::Player;
use crate::test::Autopilot;
use crate::test::TestDriver;
use liberty_engine::mathematics::Vector;
use liberty_game::common::ObjectId;
use liberty_game::common::Timing;
use liberty_game::common::ai::BehaviorType;

struct PatrolPlace {
    object: ObjectId,
    position: Vector,
    name: String,
}

pub struct Patrol {
    places: Vec<PatrolPlace>,
    next: usize,
    pause_end: f64,
}

impl Patrol {
    const PLACE_WAIT: f64 = 60.0;
    const REACHED: f32 = 1000.0;
    pub fn start() -> Self {
        Autopilot::set_no_cruise(true);
        let text = TestDriver::variable("LIBERTY_TEST_LOOP").unwrap_or_default();
        let places = text
            .split(';')
            .filter(|place| !place.is_empty())
            .map(|place| {
                let (name, at) = place
                    .split_once('@')
                    .expect("A place of the patrol has no position.");
                let position = Autopilot::parse_position(at)
                    .expect("A place of the patrol has a wrong position.");
                PatrolPlace {
                    object: ObjectId::from_nickname(Some(name)),
                    position,
                    name: name.to_string(),
                }
            })
            .collect();
        Self {
            places,
            next: 0,
            pause_end: 0.0,
        }
    }
    pub fn fly(&mut self) {
        if self.places.is_empty() || Timing::get_global_time() < self.pause_end {
            PlayerControls::set_throttle(0.0);
            return;
        }
        let PatrolPlace {
            object,
            position,
            name,
        } = &self.places[self.next];
        let place = ObjectDatabase::find_by_id(*object, ObjectKind::Solar);
        let reached = place.as_ref().is_some_and(|place| {
            let radius = || {
                Autopilot::common_object(place)
                    .expect("The place has no common object.")
                    .get_radius()
            };
            !Autopilot::in_gate()
                && (place.get_position() - Autopilot::player_object().get_position()).magnitude()
                    - radius()
                    < Self::REACHED
        });
        if reached {
            TestDriver::report(&format!(
                "reached {name}, sitting still for {:.0} seconds",
                Self::PLACE_WAIT
            ));
            self.pause_end = Timing::get_global_time() + Self::PLACE_WAIT;
            KeyMap::send_event(UserCommand::ManeuverFreeFlight, false);
            self.next = (self.next + 1) % self.places.len();
            Autopilot::set_routed(false);
        } else if Autopilot::fly_to(*object, *position, Player::system()) && place.is_some() {
            Autopilot::order(*object, UserCommand::ManeuverGoto, BehaviorType::Goto);
        }
    }
}
