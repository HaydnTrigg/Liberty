use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::screens::Player;
use crate::test::Autopilot;
use crate::test::FlyRoute;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;

pub struct MissionBattleRoute;

impl MissionBattleRoute {
    pub const ROUTE: TestRoute = TestRoute::new("mission-battle", || Box::pin(Self::run()));
    pub const ENGAGE_RANGE: f32 = 300.0;
    async fn run() {
        FlyRoute::start();
        let mut in_space = false;
        let mut target_count = 0;
        RouteSteps::when(|| {
            if !TestDriver::in_control_in_space() {
                return false;
            }
            if !in_space {
                in_space = true;
                TestDriver::report(&format!(
                    "in space, {} objective(s)",
                    Player::get_objective_count()
                ));
            }
            Self::watch(&mut target_count)
        })
        .await;
        TestDriver::finish(true, None);
    }
    fn watch(target_count: &mut usize) -> bool {
        let player = Autopilot::player_object();
        let count = Autopilot::objects(ObjectKind::Ship)
            .iter()
            .filter(|object| !Autopilot::same(object, &player) && Autopilot::listed(object))
            .count();
        if count != *target_count {
            *target_count = count;
            TestDriver::report(&format!("{count} target(s)"));
        }

        for shot in [ObjectKind::Beam, ObjectKind::Guided]
            .into_iter()
            .flat_map(Autopilot::objects)
        {
            let owner = Autopilot::common_object(&shot)
                .and_then(|shot| shot.as_projectile())
                .and_then(|shot| ObjectDatabase::find_by_id(shot.get_owner(), ObjectKind::Ship));
            let Some(owner) = owner else {
                continue;
            };
            if !Autopilot::same(&owner, &player)
                && Autopilot::listed(&owner)
                && (shot.get_position() - player.get_position()).magnitude() < Self::ENGAGE_RANGE
            {
                TestDriver::report(&format!("a shot of target {} came near", owner.get_id()));
                return true;
            }
        }
        false
    }
}
