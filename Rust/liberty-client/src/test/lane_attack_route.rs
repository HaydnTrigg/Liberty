use crate::flight::ObjectKind;
use crate::flight::PlayerControls;
use crate::flight::Space;
use crate::flight::Standing;
use crate::screens::NeuroNet;
use crate::test::Autopilot;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use glam::Vec3;
use liberty_game::TestCommand;
use liberty_game::common::GameObject;
use liberty_game::common::ObjectId;
use liberty_game::common::SimpleObject;
use liberty_game::common::ai::BehaviorType;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::collections::BTreeSet;

pub struct LaneAttackRoute;

#[derive(Clone, Copy, PartialEq)]
enum Motion {
    Moving,
    Toward,
}

impl LaneAttackRoute {
    pub const ROUTE: TestRoute = TestRoute {
        skips_menu: true,
        ..TestRoute::new("lane-attack", || Box::pin(Self::run()))
    };
    const ATTACK_RANGE: f32 = 8000.0;
    const SIGHT_RANGE: f32 = 30000.0;
    const SQUAD_RADIUS: f32 = 300.0;
    const STILL_SPEED: f32 = 1.0;
    const HOLD_DRIFT: f32 = 50.0;
    const MOVING_SPEED: f32 = 20.0;
    const MOVING_TIME: u64 = 2000;
    const LANE_TIME: u64 = 60000;
    const MOVE_TIME: u64 = 6000;
    const TOWARD_TIME: u64 = 12000;
    const DEATH_TIME: u64 = 10000;
    const KILLS: u32 = 2;
    fn attackers(squad: &BTreeSet<ObjectId>) -> BTreeMap<ObjectId, (f32, f32)> {
        Self::hostiles(Self::ATTACK_RANGE)
            .into_iter()
            .filter(|(id, _)| squad.contains(id))
            .map(|(id, (_, motion))| (id, motion))
            .collect()
    }
    fn hostiles(range: f32) -> BTreeMap<ObjectId, (Vec3, (f32, f32))> {
        let player = Space::get_player();
        let own = Autopilot::player_object();
        let position = own.get_position();
        Autopilot::objects(ObjectKind::Ship)
            .into_iter()
            .filter(|ship| {
                !Autopilot::same(ship, &own)
                    && ship.get_position().distance(position) < range
                    && NeuroNet::get_standing(player.as_ref(), Some(ship)) == Standing::Hostile
            })
            .filter_map(|ship| {
                let other =
                    Autopilot::ship_of(&ship).filter(|other| other.get_hit_points() > 0.0)?;
                let toward = (position - ship.get_position()).normalize_or_zero();
                let velocity = other.get_velocity();
                Some((
                    ship.get_id(),
                    (
                        ship.get_position(),
                        (velocity.dot(toward), velocity.length()),
                    ),
                ))
            })
            .collect()
    }
    fn names(ids: impl Iterator<Item = ObjectId>) -> String {
        ids.map(|id| format!("0x{:08x}", id.value))
            .collect::<Vec<_>>()
            .join(", ")
    }
    async fn squad_moves(
        round: u32,
        start: u64,
        motion: Motion,
        squad: &BTreeSet<ObjectId>,
    ) -> bool {
        let (time, done, not_done) = match motion {
            Motion::Moving => (Self::MOVE_TIME, "every attacker moved", "did not move"),
            Motion::Toward => (
                Self::TOWARD_TIME,
                "an attacker moved toward the player",
                "did not move toward the player (fled)",
            ),
        };
        let fled = Cell::new(false);
        let moves = RefCell::new(BTreeMap::<ObjectId, (Option<u64>, bool)>::new());
        let elapsed = || Autopilot::game_now().wrapping_sub(start);
        RouteSteps::when(|| {
            let now = Autopilot::game_now();
            let attackers = Self::attackers(squad);
            let mut moves = moves.borrow_mut();
            for (&id, &(approach, speed)) in &attackers {
                let (since, moved) = moves.entry(id).or_insert((None, false));
                let moving = match motion {
                    Motion::Moving => speed,
                    Motion::Toward => approach,
                } > Self::MOVING_SPEED;
                *since = moving.then(|| since.unwrap_or(now));
                *moved |= since.is_some_and(|since| now.wrapping_sub(since) >= Self::MOVING_TIME);
            }
            moves.retain(|id, _| attackers.contains_key(id));
            if moves.is_empty() {
                return true;
            }
            let still = || {
                moves
                    .iter()
                    .filter(|(_, (_, moved))| !*moved)
                    .map(|(id, _)| *id)
            };
            let passed = match motion {
                Motion::Moving => still().next().is_none(),
                Motion::Toward => moves.values().any(|(_, moved)| *moved),
            };
            if !passed && elapsed() > time {
                let why = format!(
                    "round {round}: {} {not_done} within {} s",
                    Self::names(still()),
                    time / 1000
                );
                if motion == Motion::Toward {
                    TestDriver::report(&why);
                    fled.set(true);
                    return true;
                }
                TestDriver::finish(false, Some(&why));
                return false;
            }
            passed
        })
        .await;
        let left = !moves.borrow().is_empty();
        if fled.get() {
            return left;
        }
        TestDriver::report(&format!(
            "round {round}: {} {:.1} s after the start",
            if left { done } else { "every attacker is gone" },
            elapsed() as f32 / 1000.0
        ));
        left
    }
    async fn run() {
        let Some(rings) = TestDriver::variable("LIBERTY_TEST_LANE").map(|lane| {
            lane.split(',')
                .map(str::trim)
                .filter(|ring| !ring.is_empty())
                .map(str::to_string)
                .collect::<Vec<_>>()
        }) else {
            RouteSteps::fail::<()>("LIBERTY_TEST_LANE is not set").await;
            return;
        };
        let early = TestDriver::variable("LIBERTY_TEST_EARLY_KILL").is_some();
        RouteSteps::when(TestDriver::in_control_in_space).await;
        Autopilot::protect();
        TestDriver::command(TestCommand::Seed(TestDriver::seed()));
        TestDriver::command(TestCommand::ForceTradeLaneAttacks);
        PlayerControls::set_throttle(0.0);
        if TestDriver::dock_with(ObjectId::from_nickname(Some(&rings[0]))) {
            TestDriver::report(&format!("in space, docking with {}", rings[0]));
        }
        RouteSteps::until(
            || Autopilot::player_ship().is_using_tradelane(),
            Self::LANE_TIME,
            "the ship did not enter the lane",
        )
        .await;
        let watched = RefCell::new(BTreeMap::<ObjectId, (Vec3, f32)>::new());
        let mut killed = !early;
        RouteSteps::when(|| {
            let mut watched = watched.borrow_mut();
            for (id, (position, (_, speed))) in Self::hostiles(Self::SIGHT_RANGE) {
                let member = watched.contains_key(&id)
                    || (speed < Self::STILL_SPEED
                        && (watched.is_empty()
                            || watched
                                .values()
                                .any(|(first, _)| first.distance(position) < Self::SQUAD_RADIUS)));
                if member {
                    let (first, drift) = watched.entry(id).or_insert((position, 0.0));
                    *drift = drift.max(first.distance(position));
                }
            }
            if !killed && !watched.is_empty() {
                killed = true;
                TestDriver::report(&format!(
                    "killing the leader in the lane, squad {}",
                    Self::names(watched.keys().copied())
                ));
                TestDriver::command(TestCommand::KillLaneAttackLeader);
            }
            TestDriver::in_control_in_space()
                && !Autopilot::player_ship().is_using_tradelane()
                && Autopilot::player_behavior() != BehaviorType::Dock
        })
        .await;
        PlayerControls::set_throttle(0.0);
        let out = Autopilot::game_now();
        let watched = watched.into_inner();
        if watched.is_empty() {
            RouteSteps::fail::<()>("no waiting squad was seen from the lane").await;
            return;
        }
        let squad: BTreeSet<ObjectId> = watched.keys().copied().collect();
        let alive = Self::hostiles(Self::SIGHT_RANGE);
        let waited: BTreeMap<ObjectId, f32> = watched
            .into_iter()
            .filter(|(id, _)| alive.contains_key(id))
            .map(|(id, (_, drift))| (id, drift))
            .collect();
        if let Some((id, drift)) = waited.iter().find(|(_, drift)| **drift > Self::HOLD_DRIFT) {
            RouteSteps::fail::<()>(&format!(
                "0x{:08x} moved {drift:.0} m before the player left the lane",
                id.value
            ))
            .await;
            return;
        }
        TestDriver::report(&format!(
            "out of the lane, squad {}, {} alive and held still",
            Self::names(squad.iter().copied()),
            waited.len()
        ));
        if waited.is_empty() {
            TestDriver::report("the squad died before the player arrived");
            TestDriver::finish(true, None);
            return;
        }
        if !Self::squad_moves(0, out, Motion::Moving, &squad).await
            || !Self::squad_moves(0, out, Motion::Toward, &squad).await
        {
            TestDriver::finish(true, None);
            return;
        }
        for round in 1..=Self::KILLS {
            let before = Self::attackers(&squad);
            if before.len() < 2 {
                TestDriver::report(&format!("round {round}: no follower left to lead"));
                break;
            }
            TestDriver::command(TestCommand::KillLaneAttackLeader);
            RouteSteps::until(
                || {
                    let now = Self::attackers(&squad);
                    before.keys().any(|id| !now.contains_key(id))
                },
                Self::DEATH_TIME,
                "the leader did not die",
            )
            .await;
            if !Self::squad_moves(round, Autopilot::game_now(), Motion::Moving, &squad).await {
                break;
            }
        }
        TestDriver::finish(true, None);
    }
}
