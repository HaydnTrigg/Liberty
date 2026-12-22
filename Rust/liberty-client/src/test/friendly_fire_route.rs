use crate::flight::ClientGameObject;
use crate::flight::Hud;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::flight::PlayerControls;
use crate::flight::Standing;
use crate::interface::UserCommand;
use crate::screens::NeuroNet;
use crate::test::Autopilot;
use crate::test::Patrol;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use liberty_engine::mathematics::Vector;
use liberty_game::common::ObjectId;
use liberty_game::common::ai::BehaviorType;
use std::rc::Rc;

pub struct FriendlyFireRoute {
    weapon: String,
    target: ObjectId,
    shot_at: Vec<ObjectId>,
    shots: i32,
    start: u64,
    last_shot: u64,
    last_status: u64,
}

impl FriendlyFireRoute {
    pub const ROUTE: TestRoute = TestRoute {
        skips_menu: true,
        ..TestRoute::new("friendly-fire", || Box::pin(Self::run()))
    };
    const SHOT_GAP: f32 = 400.0;
    const CLOSE_GAP: f32 = 150.0;
    const GOTO_GAP: f32 = 2000.0;
    const REACH: f32 = 1500.0;
    const FIRE_REACH: f32 = 2000.0;
    const IN_FRONT: f32 = 0.7;
    const DISRUPTOR_INTERVAL: u64 = 1500;
    const MISSILE_TIME: u64 = 20000;
    const ATTACK_TIME: u64 = 240000;
    const STATUS_INTERVAL: u64 = 5000;
    const MOST_DISRUPTORS: i32 = 8;
    async fn run() {
        let mut route = Self {
            weapon: TestDriver::variable("LIBERTY_TEST_WEAPON").unwrap_or_default(),
            target: TestDriver::variable("LIBERTY_TEST_TARGET")
                .map_or(ObjectId::none(), |target| {
                    ObjectId::from_nickname(Some(&target))
                }),
            shot_at: Vec::new(),
            shots: 0,
            start: 0,
            last_shot: 0,
            last_status: 0,
        };
        let mut patrol = (route.weapon == "disruptor").then(Patrol::start);
        RouteSteps::when(TestDriver::launch_and_fly).await;
        route.start = Autopilot::game_now();
        RouteSteps::every(|| {
            TestDriver::set_gun_aim(None);
            if !TestDriver::in_control_in_space() {
                return;
            }
            Autopilot::protect();
            let player = Autopilot::player_object();
            match &mut patrol {
                Some(patrol) => route.disrupt(&player, patrol),
                None => route.attack(&player),
            }
        })
        .await;
    }
    fn hostile(player: &Rc<dyn ClientGameObject>, object: &Rc<dyn ClientGameObject>) -> bool {
        NeuroNet::get_standing(Some(player), Some(object)) == Standing::Hostile
    }
    fn turned_hostile(&self) {
        TestDriver::report(&format!(
            "the target turned hostile after {} shot(s) of {}",
            self.shots, self.weapon
        ));
        TestDriver::finish(true, None);
    }
    fn count_shot(&mut self) {
        self.shots += 1;
        self.last_shot = Autopilot::game_now();
    }
    fn attack(&mut self, player: &Rc<dyn ClientGameObject>) {
        let now = Autopilot::game_now();
        let target = ObjectDatabase::find_by_id(self.target, ObjectKind::Any);
        if target
            .as_ref()
            .is_some_and(|target| Self::hostile(player, target))
        {
            if self.shots == 0 {
                TestDriver::finish(false, Some("the target was hostile before it was attacked"));
                return;
            }
            self.turned_hostile();
            return;
        }
        if now.wrapping_sub(self.start) > Self::ATTACK_TIME {
            TestDriver::finish(
                false,
                Some(&format!(
                    "the target did not turn hostile in {} seconds ({} shot(s))",
                    Self::ATTACK_TIME / 1000,
                    self.shots
                )),
            );
            return;
        }
        if self.weapon == "missile"
            && self.shots > 0
            && now.wrapping_sub(self.last_shot) > Self::MISSILE_TIME
        {
            TestDriver::finish(
                false,
                Some(&format!(
                    "the target did not turn hostile after {} shot(s) of {}",
                    self.shots, self.weapon
                )),
            );
            return;
        }
        let Some(target) = target else {
            PlayerControls::set_throttle(1.0);
            return;
        };
        let radius = Autopilot::common_object(&target)
            .expect("The target has no common object.")
            .get_radius();
        let gap = (target.get_position() - player.get_position()).magnitude() - radius;
        if now.wrapping_sub(self.last_status) >= Self::STATUS_INTERVAL {
            self.last_status = now;
            TestDriver::report(&format!(
                "the target is {gap:.0} m away; {} shot(s)",
                self.shots
            ));
        }
        if gap > Self::GOTO_GAP {
            Autopilot::order(
                target.get_id(),
                UserCommand::ManeuverGoto,
                BehaviorType::Goto,
            );
            return;
        }
        let (gap, center, facing) = Autopilot::approach(&target, Self::CLOSE_GAP, 0);
        TestDriver::set_gun_aim(Some(center));
        if !facing || gap > Self::SHOT_GAP {
            return;
        }
        let ship = Autopilot::player_ship();
        match self.weapon.as_str() {
            "guns" => {
                self.count_shot();
                Autopilot::shoot(&ship, center, Vector::default());
            }
            "missile"
                if self.shots == 0 && Autopilot::fire_launchers(&ship, center, false).0 > 0 =>
            {
                self.count_shot();
                TestDriver::report(&format!("launched a {}", self.weapon));
            }
            _ => {}
        }
    }
    fn disrupt(&mut self, player: &Rc<dyn ClientGameObject>, patrol: &mut Patrol) {
        let now = Autopilot::game_now();
        if self.shot_at.iter().any(|&shot| {
            ObjectDatabase::find_by_id(shot, ObjectKind::Ship)
                .is_some_and(|hit| Self::hostile(player, &hit))
        }) {
            self.turned_hostile();
            return;
        }
        if now.wrapping_sub(self.start) > Self::ATTACK_TIME
            || self.shots >= Self::MOST_DISRUPTORS
                && now.wrapping_sub(self.last_shot) > Self::MISSILE_TIME
        {
            TestDriver::finish(
                false,
                Some(&format!(
                    "no ship turned hostile after {} shot(s) of {}",
                    self.shots, self.weapon
                )),
            );
            return;
        }
        let wanted = |object: &Rc<dyn ClientGameObject>| {
            !Self::hostile(player, object) && !Self::in_lane(object)
        };
        let mut target =
            ObjectDatabase::find_by_id(self.target, ObjectKind::Ship).filter(|target| {
                wanted(target)
                    && (target.get_position() - player.get_position()).magnitude()
                        <= Self::FIRE_REACH
            });
        if target.is_none() {
            target = Autopilot::nearest(ObjectKind::Ship, Self::REACH, wanted);
            self.target = target
                .as_ref()
                .map_or(ObjectId::none(), |target| target.get_id());
        }
        let Some(target) = target.filter(|_| {
            !(Autopilot::in_gate() && Autopilot::player_behavior() == BehaviorType::Dock)
        }) else {
            patrol.fly();
            return;
        };
        Autopilot::set_routed(false);
        let (_, center, _) = Autopilot::approach(&target, Self::CLOSE_GAP, 0);
        let ship = Autopilot::player_ship();
        if ship
            .get_target()
            .is_none_or(|current| current.get_id() != target.get_id())
        {
            Hud::target_object(target.get_id(), 0);
        }
        let to_target = center - player.get_position();
        if self.shots < Self::MOST_DISRUPTORS
            && now.wrapping_sub(self.last_shot) >= Self::DISRUPTOR_INTERVAL
            && Vector::dot(Autopilot::forward(&ship), to_target)
                > Self::IN_FRONT * to_target.magnitude()
            && Autopilot::fire_launchers(&ship, center, true).0 > 0
        {
            self.count_shot();
            if !self.shot_at.contains(&target.get_id()) {
                self.shot_at.push(target.get_id());
            }
            TestDriver::report(&format!("launched a {}", self.weapon));
        }
    }
    fn in_lane(object: &Rc<dyn ClientGameObject>) -> bool {
        Autopilot::ship_of(object).is_some_and(|ship| ship.using_tradelane.get())
    }
}
