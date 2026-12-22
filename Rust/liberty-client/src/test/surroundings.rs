use crate::flight::ObjectKind;
use crate::flight::Space;
use crate::screens::Player;
use crate::test::Autopilot;
use crate::test::CollisionLog;
use crate::test::TestDriver;
use liberty_engine::mathematics::Vector;
use liberty_game::common::EngineObject;
use liberty_game::common::EquippedObject;
use liberty_game::common::GameObject;
use liberty_game::common::Hierarchy;
use liberty_game::common::ObjectId;
use liberty_game::common::ObjectType;
use liberty_game::common::PhysicsSystem;
use liberty_game::common::PhysicsSystemRayHit;
use liberty_game::common::Universe;
use liberty_game::common::UniverseStarSystemSystemObject;
use liberty_game::common::ai::BehaviorType;
use std::rc::Rc;

pub struct Surroundings;

impl Surroundings {
    const NEAR: f32 = 50.0;
    const AHEAD: f32 = 5000.0;
    pub fn report() {
        let (Some(player), Some(ship)) = (Space::get_player(), Autopilot::find_player_ship())
        else {
            return;
        };
        let at = player.get_position();
        let behavior = ship.get_behavior_interface();
        let current = behavior
            .as_ref()
            .map(|behavior| behavior.current_behavior.get());
        let named = current.map_or(String::new(), |current| format!("{current:?}"));
        let mut doing = format!(
            "ship at {:.0} {:.0} {:.0}, {:.0} m/s, behavior {named}",
            at.x,
            at.y,
            at.z,
            ship.get_velocity().magnitude()
        );
        if let Some(behavior) = behavior.filter(|_| current == Some(BehaviorType::Dock))
            && let Some(target) = behavior
                .dock()
                .target
                .get()
                .and_then(|target| target.get_common_object())
        {
            let dock = behavior.dock();
            let to_entry = dock.entry_point.position.get() - at;
            let facing =
                Vector::dot(Autopilot::forward(&ship), to_entry) / to_entry.magnitude().max(1.0);
            doing += &format!(
                ", dock step {:?} with {}; entry point {:.0} m away, facing {facing:.2}, steering {:?}",
                dock.dock_state.get(),
                Self::describe(&target, at),
                to_entry.magnitude(),
                behavior.pathfind_manager.steering_goal.mode.get()
            );
        }
        TestDriver::report(
            &(doing
                + if ship.equipped_object_base().control_exclusion.get().player() {
                    ", out of the player's control"
                } else {
                    ""
                }),
        );

        for contact in CollisionLog::contacts() {
            if let Some(other) = contact.other {
                TestDriver::report(&format!("colliding with {other}"));
            }
        }

        for kind in [
            ObjectKind::Ship,
            ObjectKind::Solar,
            ObjectKind::Guided,
            ObjectKind::Mine,
            ObjectKind::Countermeasure,
            ObjectKind::Loot,
        ] {
            for object in Autopilot::objects(kind) {
                if !Autopilot::same(&object, &player)
                    && let Some(near) = Autopilot::common_object(&object)
                    && (object.get_position() - at).magnitude()
                        - ship.get_radius()
                        - near.get_radius()
                        < Self::NEAR
                {
                    TestDriver::report(&format!("near {}", Self::describe(&near, at)));
                }
            }
        }

        let toward = match Autopilot::system_waypoint(0) {
            Some(next) => next.position.get() - at,
            None => Autopilot::forward(&ship) * Self::AHEAD,
        };
        let length = toward.magnitude();
        if length < 1.0 {
            return;
        }
        let hits: Vec<Rc<PhysicsSystemRayHit>> =
            (0..16).map(|_| PhysicsSystemRayHit::new()).collect();
        let count = PhysicsSystem::find_ray_collisions(
            Player::system(),
            at,
            at + toward * (length.min(Self::AHEAD) / length),
            &hits,
        );
        let mut seen: Vec<Rc<dyn GameObject>> = vec![ship];
        for hit in &hits[..count as usize] {
            let Some(found) = hit.object.borrow().clone() else {
                continue;
            };
            let root = Hierarchy::get_root(&found).unwrap_or(found);
            if !seen
                .iter()
                .any(|seen| CollisionLog::same(Some(seen), &root))
            {
                TestDriver::report(&format!("in the way: {}", Self::describe(&root, at)));
                seen.push(root);
            }
        }
    }
    pub fn describe(object: &Rc<dyn GameObject>, from: Vector) -> String {
        let simple = object.as_simple_object();
        let mut name = String::new();
        if let (Some(simple), Some(system)) = (&simple, Universe::get_system(Player::system())) {
            let entry = UniverseStarSystemSystemObject::new();
            for index in 0..system.get_object_count() as i32 {
                if system.get_object(index, &entry)
                    && ObjectId::from_nickname(Some(&entry.nickname.borrow())) == simple.get_id()
                {
                    name = format!(" {}", entry.nickname.borrow());
                    break;
                }
            }
        }
        format!(
            "{:?}{name} ({}, radius {:.0} m, {:.0} m away, {:.0} m/s)",
            simple.map_or(ObjectType::None, |simple| simple.get_object_type()),
            object
                .get_archetype()
                .archetype_root_base()
                .nickname
                .get()
                .get_string(),
            object.get_radius(),
            (object.get_position() - from).magnitude(),
            object.get_velocity().magnitude()
        )
    }
}
