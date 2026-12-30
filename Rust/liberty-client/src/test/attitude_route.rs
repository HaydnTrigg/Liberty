use crate::bases::ScriptSequence;
use crate::flight::ClientGameObject;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::flight::Space;
use crate::flight::Standing;
use crate::screens::NeuroNet;
use crate::screens::Player;
use crate::test::Autopilot;
use crate::test::FlyRoute;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use liberty_game::TestCommand;
use liberty_game::common::EquippedObject;
use liberty_game::common::ObjectId;
use liberty_game::common::Reputation;
use liberty_game::common::ReputationGroupId;
use liberty_game::common::ReputationVibe;
use std::rc::Rc;

pub struct AttitudeRoute;

impl AttitudeRoute {
    pub const ROUTE: TestRoute = TestRoute::new("attitudes", || Box::pin(Self::run()));
    pub const MULTIPLAYER: TestRoute =
        TestRoute::new("mp-attitudes", || Box::pin(Self::run_multiplayer()));
    pub const HOSTILE_FEELING: f32 = -0.75;
    pub const FRIENDLY_FEELING: f32 = 0.75;
    pub const ANSWER_TIME: u64 = 5000;
    pub const FEELING_TOLERANCE: f32 = 0.005;
    async fn run() {
        FlyRoute::start();
        Self::change_feelings().await;
    }
    async fn run_multiplayer() {
        ScriptSequence::set_transition_scripts(0.0);
        RouteSteps::join_server().await;
        Self::change_feelings().await;
    }
    fn vibe(object: &Rc<dyn ClientGameObject>) -> Option<i32> {
        match Autopilot::ship_of(object) {
            Some(ship) => Some(ship.get_vibe()),
            None => Autopilot::solar_of(object).map(|solar| solar.get_vibe()),
        }
    }
    fn affiliation(object: &Rc<dyn ClientGameObject>) -> ReputationGroupId {
        let mut affiliation = ReputationGroupId::none();
        if let Some(vibe) = Self::vibe(object) {
            ReputationVibe::get_affiliation(vibe, &mut affiliation, true);
        }
        affiliation
    }
    fn faction_objects(faction: ReputationGroupId) -> Vec<ObjectId> {
        let player = Space::get_player();
        [ObjectKind::Solar, ObjectKind::Ship]
            .into_iter()
            .flat_map(Autopilot::objects)
            .filter(|object| {
                player
                    .as_ref()
                    .is_none_or(|player| !Autopilot::same(object, player))
                    && Self::affiliation(object) == faction
            })
            .map(|object| object.get_id())
            .collect()
    }
    fn nearest_faction() -> ReputationGroupId {
        let position = Autopilot::player_object().get_position();
        Autopilot::objects(ObjectKind::Solar)
            .iter()
            .filter(|object| Self::affiliation(object) != ReputationGroupId::none())
            .min_by(|first, second| {
                let first = (first.get_position() - position).length();
                let second = (second.get_position() - position).length();
                first.total_cmp(&second)
            })
            .map_or(ReputationGroupId::none(), Self::affiliation)
    }
    fn own_feeling(faction: ReputationGroupId) -> f32 {
        let mut feeling = 0.0;
        ReputationVibe::get_group_feelings_towards(Player::reputation(), faction, &mut feeling);
        feeling
    }
    fn unchanged(
        faction: ReputationGroupId,
        feeling: f32,
        standing: Standing,
        objects: &[ObjectId],
    ) -> Vec<String> {
        let player = Space::get_player();
        let mut unchanged: Vec<String> = objects
            .iter()
            .filter_map(|&id| ObjectDatabase::find_by_id(id, ObjectKind::Any))
            .filter(|object| NeuroNet::get_standing(player.as_ref(), Some(object)) != standing)
            .map(|object| object.get_id().to_string())
            .collect();
        if (Self::own_feeling(faction) - feeling).abs() > Self::FEELING_TOLERANCE {
            unchanged.push("the player's own feelings".to_string());
        }
        unchanged
    }
    async fn expect(
        faction: ReputationGroupId,
        feeling: f32,
        standing: Standing,
        objects: &[ObjectId],
    ) {
        TestDriver::command(TestCommand::Feeling(faction, feeling));
        RouteSteps::until_why(
            || Self::unchanged(faction, feeling, standing, objects).is_empty(),
            Self::ANSWER_TIME,
            || {
                format!(
                    "the client did not follow the feeling {feeling}: {} still not {standing:?}",
                    Self::unchanged(faction, feeling, standing, objects).join(", ")
                )
            },
        )
        .await;
        TestDriver::report(&format!(
            "{} objects of the faction are {standing:?} at the feeling {feeling}",
            objects.len()
        ));
    }
    async fn change_feelings() {
        RouteSteps::when(TestDriver::launch_and_fly).await;
        Autopilot::protect();
        let faction = Self::nearest_faction();
        if faction == ReputationGroupId::none() {
            RouteSteps::fail::<()>("no solar of a faction is near").await;
        }
        let mut nickname = String::new();
        Reputation::get_nickname(&mut nickname, faction);
        let objects = Self::faction_objects(faction);
        TestDriver::report(&format!(
            "faction {nickname}, {} objects, feeling {}",
            objects.len(),
            Self::own_feeling(faction)
        ));
        Self::expect(faction, Self::HOSTILE_FEELING, Standing::Hostile, &objects).await;
        Self::expect(
            faction,
            Self::FRIENDLY_FEELING,
            Standing::Friendly,
            &objects,
        )
        .await;
        TestDriver::finish(true, None);
    }
}
