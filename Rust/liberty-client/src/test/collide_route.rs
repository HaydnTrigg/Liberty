use crate::flight::ObjectKind;
use crate::flight::PlayerControls;
use crate::test::Autopilot;
use crate::test::CollisionLog;
use crate::test::FlyRoute;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::IInstanceHandler;
use liberty_game::common::GameObject;
use liberty_game::common::ObjectId;
use liberty_game::common::PhysicsSystem;
use liberty_game::common::PhysicsSystemRayHit;
use liberty_game::common::Ship;
use liberty_game::common::ai::BehaviorType;
use liberty_game::common::ai::FaceType;
use liberty_game::server::ShipAiFaceDirective;
use std::rc::Rc;

pub struct CollideRoute;

impl CollideRoute {
    pub const ROUTE: TestRoute = TestRoute::new("collide", || Box::pin(Self::run()));
    pub const FACING: f32 = 0.9995;
    pub const RAY_BEYOND: f32 = 1000.0;
    pub fn find_target(ship: &Rc<Ship>) -> Option<Vector> {
        let position = ship.get_position();
        let mut nearest_distance = 0.0;
        let mut found = None;
        for object in Autopilot::objects(ObjectKind::Solar) {
            let (mut minimum, mut maximum) = Default::default();
            let Some(solar) = Autopilot::solar_of(&object)
                .filter(|solar| solar.get_surface_extents(&mut minimum, &mut maximum))
            else {
                continue;
            };
            let offset = solar.get_position() - position;
            let distance = offset.magnitude();
            if found.is_some() && distance >= nearest_distance {
                continue;
            }
            let hit = [PhysicsSystemRayHit::new()];
            let end = position + offset * ((distance + Self::RAY_BEYOND) / distance);
            let center = solar.get_position();
            let solar: Rc<dyn GameObject> = solar;
            if PhysicsSystem::find_ray_intersect(&solar, position, end, &hit) > 0 {
                nearest_distance = distance;
                found = Some(center);
            }
        }
        found
    }
    pub fn ship_collided(ship: &Rc<Ship>) -> Option<Vector> {
        let ship: Rc<dyn GameObject> = ship.clone();
        CollisionLog::contacts()
            .iter()
            .find(|contact| {
                CollisionLog::same(contact.first_root.as_ref(), &ship)
                    || CollisionLog::same(contact.second_root.as_ref(), &ship)
            })
            .map(|contact| contact.normal)
    }
    fn face_target() -> Option<Vector> {
        let ship = Autopilot::player_ship();
        let Some(aim) = Self::find_target(&ship) else {
            TestDriver::finish(false, Some("no solar with a surface in line"));
            return None;
        };
        let face = ShipAiFaceDirective::new();
        face.face_type.set(FaceType::Position);
        face.target.set(ObjectId::none());
        face.position.set(aim);
        face.engine_kill.set(true);
        if !Autopilot::set_directive(&ship, BehaviorType::Face, Some(face)) {
            TestDriver::finish(false, Some("the ship did not take the face maneuver"));
            return None;
        }
        TestDriver::report(&format!(
            "turning to a solar {:.0} m away",
            (aim - ship.get_position()).magnitude()
        ));
        Some(aim)
    }
    async fn next_ship() -> Rc<Ship> {
        RouteSteps::next().await;
        match Autopilot::find_player_ship() {
            Some(ship) => ship,
            None => {
                TestDriver::finish(false, Some("the ship is gone"));
                std::future::pending().await
            }
        }
    }
    async fn run() {
        FlyRoute::start();
        RouteSteps::when(TestDriver::launch_and_fly).await;
        let Some(aim) = Self::face_target() else {
            return;
        };
        let mut last_velocity = loop {
            let ship = Self::next_ship().await;
            let mut to_aim = aim - ship.get_position();
            to_aim.normalize();
            if Vector::dot(Autopilot::forward(&ship), to_aim) > Self::FACING {
                Autopilot::set_directive(&ship, BehaviorType::FreeFlight, None);
                PlayerControls::set_throttle(1.0);
                TestDriver::report("facing it, full throttle");
                break ship.get_velocity();
            }
        };
        let mut collision: Option<(Vector, Vector)> = None;
        loop {
            let ship = Self::next_ship().await;
            let velocity = ship.get_velocity();
            if let Some(normal) = Self::ship_collided(&ship) {
                if collision.is_none() {
                    TestDriver::report(&format!(
                        "collided at {:.1} m/s",
                        last_velocity.magnitude()
                    ));
                }
                collision = Some((last_velocity, normal));
            }
            last_velocity = velocity;
            if let Some((before, normal)) = collision
                && (velocity.magnitude() < 0.5 * before.magnitude()
                    || Vector::dot(velocity, normal) * Vector::dot(before, normal) < 0.0)
            {
                TestDriver::report(&format!(
                    "{:.1} m/s after the collision",
                    velocity.magnitude()
                ));
                TestDriver::finish(true, None);
            }
        }
    }
}
