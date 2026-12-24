use crate::out::Out;
use crate::out::b;
use crate::out::f;
use crate::out::m;
use crate::out::v;
use glam::{Affine3, Mat3, Quat, Vec3};
use liberty_engine::components::EngineHost;
use liberty_engine::meshes::MeshBoundsComponent;
use liberty_engine::scene::EngineArchetypeRef;
use liberty_engine::scene::EngineInstanceRef;
use liberty_engine::scene::IEngineComponent;
use liberty_engine::scene::SceneEngine;
use liberty_files::DataFolder;
use liberty_files::file_systems::FileSystem;
use liberty_files::ini::IniReader;
use liberty_files::utf::UtfEntry;
use liberty_game::GameRandom;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeId;
use liberty_game::common::BaseDataList;
use liberty_game::common::Beam;
use liberty_game::common::CostumeDescriptions;
use liberty_game::common::EquippedObjectBase;
use liberty_game::common::FormattedText;
use liberty_game::common::GameConstants;
use liberty_game::common::GameMode;
use liberty_game::common::GoodId;
use liberty_game::common::GoodList;
use liberty_game::common::Loadout;
use liberty_game::common::NicknameId;
use liberty_game::common::ObjectId;
use liberty_game::common::ObjectResult;
use liberty_game::common::ObjectType;
use liberty_game::common::ObjectTypeSet;
use liberty_game::common::PhysicsSystem;
use liberty_game::common::ReadOnlySpaceObject;
use liberty_game::common::Reputation;
use liberty_game::common::ScanList;
use liberty_game::common::SpaceObject;
use liberty_game::common::Universe;
use liberty_game::common::ai::BehaviorManager;
use liberty_game::common::ai::BehaviorType;
use liberty_game::common::ai::FaceType;
use liberty_game::common::ai::TargetManager;
use liberty_game::server::AiFlag;
use liberty_game::server::GotoType;
use liberty_game::server::NewShipInfo;
use liberty_game::server::Reputations;
use liberty_game::server::ServerModule;
use liberty_game::server::ShipAi;
use liberty_game::server::ShipAiCancelDirective;
use liberty_game::server::ShipAiDelayDirective;
use liberty_game::server::ShipAiDirectivePriority;
use liberty_game::server::ShipAiDockDirective;
use liberty_game::server::ShipAiFaceDirective;
use liberty_game::server::ShipAiFollowDirective;
use liberty_game::server::ShipAiFormationDirective;
use liberty_game::server::ShipAiGotoDirective;
use liberty_game::server::ShipAiGuideDirective;
use liberty_game::server::ShipAiIdleDirective;
use liberty_game::server::ShipAiInstantTradelaneDirective;
use liberty_game::server::ShipAiOperation;
use liberty_game::server::ShipAiOperationBase;
use liberty_game::server::ShipAiOperationType;
use liberty_game::server::ShipAiPersonality;
use liberty_game::server::ShipAiSetFlagParameters;
use liberty_game::server::ShipAiSetPersonalityParameters;
use liberty_game::server::ShipAiSetZoneBehaviorParameters;
use liberty_game::server::ShipAiStrafeDirective;
use liberty_game::server::ShipAiTrailDirective;
use liberty_game::server::ShipAiWaitForPlayerManeuverDirective;
use liberty_game::server::StarSystem;
use liberty_game::server::StateGraphs;
use liberty_game::server::StateGraphsGraphType;
use liberty_game::server::UserZoneType;
use liberty_game::server::ZoneMode;
use liberty_game::server::space::ServerObject;
use liberty_game::server::space::ServerShip;
use liberty_game::server::space::ServerSpace;
use liberty_game::server::space::SystemDatabase;
use liberty_platform::Log;
use liberty_platform::LogSeverity;
use std::any::Any;
use std::cell::Cell;
use std::rc::Rc;

const EXE: &str = "A:\\Liberty\\Exe-rustref-game-a3-x64-Release";
const STEP: f32 = 1.0 / 30.0;

struct ServerRenderManager {
    bounds: MeshBoundsComponent,
}

impl IEngineComponent for ServerRenderManager {
    fn create_archetype(&self, archetype: &EngineArchetypeRef, root: &UtfEntry) {
        self.bounds.create_archetype(archetype, root);
    }
    fn destroy_archetype(&self, archetype: &EngineArchetypeRef) {
        self.bounds.destroy_archetype(archetype);
    }
    fn create_instance(&self, instance: &EngineInstanceRef) {
        self.bounds.create_instance(instance);
    }
}

thread_local! {
    static LOADED: Cell<bool> = const { Cell::new(false) };
    static NEXT_ID: Cell<u32> = const { Cell::new(900001) };
}

fn ensure_data() {
    if LOADED.with(Cell::get) {
        return;
    }
    LOADED.with(|loaded| loaded.set(true));
    Log::set_max_severity(LogSeverity::Fatal);
    GameMode::set_multiplayer(true);
    GameMode::set_multiplayer_server(true);
    DataFolder::open("A:/Liberty/DATA");
    let engine = SceneEngine::new();
    engine.add_component(Rc::new(ServerRenderManager {
        bounds: MeshBoundsComponent::new(),
    }));
    EngineHost::set_engine(engine);
    let mut ini = IniReader::new();
    if !ini.open(&FileSystem::join(EXE, "Liberty.ini")) {
        panic!("cannot open Liberty.ini");
    }
    while ini.read_header() {
        if !ini.is_header("Data") {
            continue;
        }
        while ini.read_value() {
            let value = ini.value();
            if ini.is_value("universe") {
                Universe::startup(Some(&value));
            } else if ini.is_value("constants") {
                GameConstants::read(Some(&value));
            } else if ini.is_value("equipment") {
                Archetype::load_equipment(&DataFolder::path(&value), false, None);
            } else if ini.is_value("solar") {
                Archetype::load_solar(&DataFolder::path(&value), false, None);
            } else if ini.is_value("ships") {
                Archetype::load_ships(&DataFolder::path(&value), false, None);
            } else if ini.is_value("loadouts") {
                Loadout::load(&DataFolder::path(&value));
            } else if ini.is_value("bodyparts") {
                CostumeDescriptions::load_bodypart_file(&DataFolder::path(&value));
            } else if ini.is_value("costumes") {
                CostumeDescriptions::load_costume_file(&DataFolder::path(&value));
            } else if ini.is_value("bases") {
                BaseDataList::load_bases();
            } else if ini.is_value("goods") {
                GoodList::load(Some(&value));
            } else if ini.is_value("markets") {
                BaseDataList::load_markets(Some(&value));
            } else if ini.is_value("Groups") {
                Reputation::startup(&DataFolder::path(&value));
            }
        }
    }
    ServerModule::load();
    let file = StateGraphs::with_state_graph_file(|cell| cell.borrow().clone());
    StateGraphs::load_state_graphs(file.as_deref());
    SystemDatabase::startup();
}

fn start_system(nickname: &str) -> Rc<StarSystem> {
    let system =
        ServerSpace::find_star_system(Universe::get_system_id(Some(nickname))).expect("no system");
    system.startup();
    system
}

fn make_ship(
    out: &mut Out,
    system: &Rc<StarSystem>,
    archetype: &str,
    loadout: &str,
    reputation: &str,
    placement: Affine3,
    enemy: Option<&str>,
) -> Rc<ServerShip> {
    let info = NewShipInfo::new();
    let id = NEXT_ID.with(|next| {
        let id = next.get();
        next.set(id + 1);
        id
    });
    let base = &info.info.base;
    base.id.set(ObjectId::new(id));
    base.archetype_id
        .set(ArchetypeId::from_nickname(Some(archetype)));
    base.loadout.set(NicknameId::create(Some(loadout)));
    base.position.set(placement.translation);
    base.orientation.set(Quat::from_mat3(&placement.matrix3));
    let mut vibe = 0;
    Reputations::alloc(&mut vibe, &FormattedText::new(), &FormattedText::new());
    Reputations::set_affiliation(vibe, Reputation::get_id(reputation));
    if let Some(enemy) = enemy {
        Reputations::set_reputation(vibe, Reputation::get_id(enemy), -0.9);
    }
    base.vibe.set(vibe);
    let ship = system.create_ship(&info);
    let object: Rc<dyn SpaceObject> = ship.clone();
    BehaviorManager::require(&object);
    let parameters = ShipAiSetPersonalityParameters::new();
    parameters.state_graph.set(StateGraphs::get_state_graph(
        Some("FIGHTER"),
        StateGraphsGraphType::Leader,
    ));
    parameters.personality_valid.set(true);
    personality(&parameters.personality);
    let operation: Rc<dyn ShipAiOperation> = parameters.clone();
    ShipAi::submit_state(ship.get_id(), &operation);
    let graph = BehaviorManager::require(&object)
        .state_graph
        .borrow()
        .as_ref()
        .map(|graph| graph.name.borrow().clone())
        .unwrap_or_else(|| "-".to_string());
    out.line(&format!(
        "ship {} graph {} {}",
        ship.get_id().value,
        parameters.state_graph.get(),
        graph
    ));
    ship
}

fn personality(personality: &Rc<ShipAiPersonality>) {
    personality.gun.gun_fire_accuracy_cone_angle.set(0.0001);
    personality.gun.gun_fire_accuracy_power.set(1.0);
    personality.gun.gun_fire_accuracy_power_npc.set(1.0);
    personality.gun.gun_range_threshold.set(1.0);
    personality.gun.gun_target_point_switch_time.set(1.0);
    personality.gun.gun_fire_interval_time.set(0.1);
    personality.gun.gun_fire_burst_interval_time.set(2.0);
    personality.gun.gun_fire_no_burst_interval_time.set(1.0);
    personality.missile.missile_launch_range.set(800.0);
    personality.missile.missile_launch_interval_time.set(3.0);
    personality.missile.missile_launch_cone_angle.set(0.1);
    personality
        .countermeasure
        .countermeasure_active_time
        .set(5.0);
    personality
        .countermeasure
        .countermeasure_unactive_time
        .set(1.0);
    personality
        .missile_reaction
        .evade_missile_distance
        .set(800.0);
    personality
        .missile_reaction
        .evade_break_missile_reaction_time
        .set(1.0);
    personality
        .damage_reaction
        .evade_break_damage_trigger_percent
        .set(0.2);
    personality
        .repair
        .use_hull_repair_at_damage_percent
        .set(0.3);
}

fn print(out: &mut Out, tick: i32, ship: &Rc<ServerShip>) {
    let manager = ship
        .get_common_object()
        .and_then(|object| EquippedObjectBase::cast_game_object(Some(&object)))
        .and_then(|equipped| equipped.get_behavior_interface());
    let Some(manager) = manager else {
        out.line(&format!("{} gone", tick));
        return;
    };
    let mut throttle = 0.0f32;
    ship.get_throttle(&mut throttle);
    let mut axis = Vec3::default();
    ship.get_axis_throttle(&mut axis);
    let mut nudge = Vec3::default();
    ship.get_nudge_vector(&mut nudge);
    let mut cruise = false;
    let mut charging = false;
    ship.is_cruise_active_charging(&mut cruise, &mut charging);
    let mut target: Option<Rc<dyn SpaceObject>> = None;
    ship.get_target(&mut target);
    let mut hit = 0.0f32;
    ship.get_status(&mut hit);
    out.line(&format!(
        "{} {} b={} p={} o={} v={} w={} t={} a={} n={} c={}{} tg={} m={} h={}",
        tick,
        ship.get_id().value,
        manager.current_behavior.get().0,
        v(ship.get_position()),
        m(ship.get_orientation()),
        v(ship.get_velocity()),
        v(ship.get_angular_velocity()),
        f(throttle),
        v(axis),
        v(nudge),
        b(cruise),
        b(charging),
        target.map(|target| target.get_id().value).unwrap_or(0),
        manager.pilot.targets.mode.get() as i32,
        f(hit)
    ));
}

fn run_ticks(
    out: &mut Out,
    system: &Rc<StarSystem>,
    ships: &[Rc<ServerShip>],
    ticks: i32,
    every: i32,
) {
    for tick in 0..ticks {
        system.update(STEP);
        let bullets = system.bullets.borrow().clone();
        let mut list_index = 0;
        while list_index < bullets.count() {
            let any: Rc<dyn Any> = bullets.get(list_index).common_simple_object();
            any.downcast::<Beam>()
                .unwrap_or_else(|_| panic!("Unable to cast the bullet to Beam."))
                .r#move(STEP);
            list_index += 1;
        }
        PhysicsSystem::update(system.get_id(), STEP);
        system.process_collisions();
        if tick % every == 0 || tick == ticks - 1 {
            out.line(&format!(
                "{} bullets {} guided {} mines {} cm {}",
                tick,
                system.bullets.borrow().count(),
                system.guided.borrow().count(),
                system.mines.borrow().count(),
                system.counter_measures.borrow().count()
            ));
            for ship in ships {
                print(out, tick, ship);
            }
        }
    }
}

pub fn run(out: &mut Out) {
    if out.scenario("ai-goto") {
        goto_scenario(out);
    }
    if out.scenario("ai-goto-cruise") {
        goto_cruise_scenario(out);
    }
    if out.scenario("ai-attack") {
        attack_scenario(out);
    }
    if out.scenario("ai-follow") {
        follow_scenario(out);
    }
    if out.scenario("ai-dock") {
        dock_scenario(out);
    }
    if out.scenario("ai-formation") {
        formation_scenario(out);
    }
    if out.scenario("ai-trail") {
        trail_scenario(out);
    }
    if out.scenario("ai-face") {
        face_scenario(out);
    }
    if out.scenario("ai-strafe") {
        strafe_scenario(out);
    }
    if out.scenario("ai-delay") {
        delay_scenario(out);
    }
    if out.scenario("ai-battle") {
        battle_scenario(out);
    }
    if out.scenario("ai-shipai") {
        ship_ai_scenario(out);
    }
    if out.scenario("ai-guide") {
        guide_scenario(out);
    }
    if out.scenario("ai-tradelane") {
        tradelane_scenario(out);
    }
}

fn yaw(cosine: f32, sine: f32) -> Mat3 {
    Mat3::from_cols(
        Vec3::new(cosine, 0.0, -sine),
        Vec3::new(0.0, 1.0, 0.0),
        Vec3::new(sine, 0.0, cosine),
    )
}

fn goto_directive(position: Vec3, range: f32, thrust: f32) -> Rc<dyn ShipAiOperation> {
    let directive = ShipAiGotoDirective::new();
    directive.goto_type.set(GotoType::Position);
    directive.position.set(position);
    directive.range.set(range);
    directive.thrust.set(thrust);
    directive
}

fn goto_scenario(out: &mut Out) {
    ensure_data();
    GameRandom::seed(31);
    let system = start_system("Li01");
    let ship = make_ship(
        out,
        &system,
        "li_elite",
        "li_n_li_elite_loadout01",
        "li_n_grp",
        Affine3::from_mat3_translation(Mat3::IDENTITY, Vec3::new(-30000.0, 0.0, -25000.0)),
        None,
    );
    let operation = goto_directive(Vec3::new(-30000.0, 400.0, -28000.0), 100.0, 1.0);
    out.line(&format!(
        "submit {}",
        ShipAi::submit_directive(ship.get_id(), &operation) as i32
    ));
    run_ticks(out, &system, &[ship], 600, 10);
}

fn goto_cruise_scenario(out: &mut Out) {
    ensure_data();
    GameRandom::seed(32);
    let system = start_system("Li01");
    let ship = make_ship(
        out,
        &system,
        "li_elite",
        "li_n_li_elite_loadout01",
        "li_n_grp",
        Affine3::from_mat3_translation(yaw(0.6, 0.8), Vec3::new(-30000.0, 0.0, -25000.0)),
        None,
    );
    let operation = goto_directive(Vec3::new(-36000.0, 200.0, -31000.0), 200.0, 1.0);
    out.line(&format!(
        "submit {}",
        ShipAi::submit_directive(ship.get_id(), &operation) as i32
    ));
    run_ticks(out, &system, &[ship], 900, 15);
}

fn attack_scenario(out: &mut Out) {
    ensure_data();
    GameRandom::seed(33);
    let system = start_system("Li01");
    let first = make_ship(
        out,
        &system,
        "li_elite",
        "li_n_li_elite_loadout01",
        "li_n_grp",
        Affine3::from_mat3_translation(Mat3::IDENTITY, Vec3::new(-34000.0, 0.0, -20000.0)),
        Some("fc_lr_grp"),
    );
    let second = make_ship(
        out,
        &system,
        "li_elite",
        "li_n_li_elite_loadout01",
        "fc_lr_grp",
        Affine3::from_mat3_translation(yaw(-0.8, 0.6), Vec3::new(-34000.0, 50.0, -20600.0)),
        Some("li_n_grp"),
    );
    let mut attitude = 0.0f32;
    let other: Rc<dyn ReadOnlySpaceObject> = second.clone();
    first.get_attitude_towards(&mut attitude, Some(&other));
    let mut list: Option<Rc<ScanList>> = None;
    let scan: ObjectResult = first.get_scanlist(&mut list, ObjectTypeSet::ships(), false);
    out.line(&format!(
        "attitude {} scan {} {}",
        f(attitude),
        scan as i32,
        list.as_ref().map(|list| list.count.get()).unwrap_or(-1)
    ));
    run_ticks(out, &system, &[first, second], 1200, 5);
}

fn follow_scenario(out: &mut Out) {
    ensure_data();
    GameRandom::seed(34);
    let system = start_system("Li01");
    let leader = make_ship(
        out,
        &system,
        "li_elite",
        "li_n_li_elite_loadout01",
        "li_n_grp",
        Affine3::from_mat3_translation(Mat3::IDENTITY, Vec3::new(-38000.0, 0.0, -22000.0)),
        None,
    );
    let follower = make_ship(
        out,
        &system,
        "li_elite",
        "li_n_li_elite_loadout01",
        "li_n_grp",
        Affine3::from_mat3_translation(yaw(0.8, 0.6), Vec3::new(-38200.0, 30.0, -21800.0)),
        None,
    );
    let operation = goto_directive(Vec3::new(-38000.0, 0.0, -25000.0), 100.0, 60.0);
    out.line(&format!(
        "submit {}",
        ShipAi::submit_directive(leader.get_id(), &operation) as i32
    ));
    let follow = ShipAiFollowDirective::new();
    follow.target.set(leader.get_id());
    follow.offset.set(Vec3::new(-60.0, 0.0, 40.0));
    follow.distance.set(100.0);
    let operation: Rc<dyn ShipAiOperation> = follow;
    out.line(&format!(
        "submit {}",
        ShipAi::submit_directive(follower.get_id(), &operation) as i32
    ));
    run_ticks(out, &system, &[leader, follower], 900, 10);
}

fn dock_scenario(out: &mut Out) {
    ensure_data();
    GameRandom::seed(35);
    let system = start_system("Li01");
    let solars = system.solars.borrow().clone();
    out.line(&format!(
        "solars {} single {}",
        solars.count(),
        b(GameMode::is_single_player())
    ));
    let mut ring: Option<Rc<dyn ServerObject>> = None;
    for index in 0..solars.count() {
        let mut r#type = ObjectType::None;
        let solar = solars.get(index);
        solar.query_object_type(&mut r#type);
        if r#type == ObjectType::DockingRing {
            ring = Some(solar);
            break;
        }
    }
    let ring_id = ring.as_ref().map(|ring| ring.get_id().value).unwrap_or(0);
    let ring_position = ring
        .as_ref()
        .map(|ring| v(ring.get_position()))
        .unwrap_or_default();
    out.line(&format!("ring {} {}", ring_id, ring_position));
    let Some(ring) = ring else {
        return;
    };
    let ship = make_ship(
        out,
        &system,
        "li_elite",
        "li_n_li_elite_loadout01",
        "li_n_grp",
        Affine3::from_mat3_translation(
            yaw(-0.6, 0.8),
            ring.get_position() + Vec3::new(1500.0, 200.0, 1200.0),
        ),
        None,
    );
    let directive = ShipAiDockDirective::new();
    directive.target.set(ring.get_id());
    let operation: Rc<dyn ShipAiOperation> = directive;
    out.line(&format!(
        "submit {}",
        ShipAi::submit_directive(ship.get_id(), &operation) as i32
    ));
    run_ticks(out, &system, &[ship], 4500, 30);
}

fn submit(out: &mut Out, ship: &Rc<ServerShip>, operation: Rc<dyn ShipAiOperation>) {
    out.line(&format!(
        "submit {}",
        ShipAi::submit_directive(ship.get_id(), &operation) as i32
    ));
}

fn formation_scenario(out: &mut Out) {
    ensure_data();
    GameRandom::seed(36);
    let system = start_system("Li01");
    let leader = make_ship(
        out,
        &system,
        "li_elite",
        "li_n_li_elite_loadout01",
        "li_n_grp",
        Affine3::from_mat3_translation(Mat3::IDENTITY, Vec3::new(-26000.0, 0.0, -22000.0)),
        None,
    );
    let left = make_ship(
        out,
        &system,
        "li_elite",
        "li_n_li_elite_loadout01",
        "li_n_grp",
        Affine3::from_mat3_translation(Mat3::IDENTITY, Vec3::new(-26150.0, 0.0, -21900.0)),
        None,
    );
    let right = make_ship(
        out,
        &system,
        "li_elite",
        "li_n_li_elite_loadout01",
        "li_n_grp",
        Affine3::from_mat3_translation(yaw(0.8, -0.6), Vec3::new(-25850.0, 20.0, -21850.0)),
        None,
    );
    submit(
        out,
        &leader,
        goto_directive(Vec3::new(-24000.0, 300.0, -26000.0), 150.0, 1.0),
    );
    ShipAi::update_formation_state(left.get_id(), leader.get_id(), Vec3::new(-50.0, 0.0, 30.0));
    ShipAi::update_formation_state(right.get_id(), leader.get_id(), Vec3::new(50.0, 0.0, 30.0));
    submit(out, &left, ShipAiFormationDirective::new());
    submit(out, &right, ShipAiFormationDirective::new());
    run_ticks(out, &system, &[leader, left, right], 900, 10);
}

fn trail_scenario(out: &mut Out) {
    ensure_data();
    GameRandom::seed(37);
    let system = start_system("Li01");
    let leader = make_ship(
        out,
        &system,
        "li_elite",
        "li_n_li_elite_loadout01",
        "li_n_grp",
        Affine3::from_mat3_translation(Mat3::IDENTITY, Vec3::new(-22000.0, 0.0, -18000.0)),
        None,
    );
    let trailer = make_ship(
        out,
        &system,
        "li_elite",
        "li_n_li_elite_loadout01",
        "li_n_grp",
        Affine3::from_mat3_translation(yaw(0.6, -0.8), Vec3::new(-22300.0, 0.0, -17600.0)),
        None,
    );
    submit(
        out,
        &leader,
        goto_directive(Vec3::new(-20000.0, -200.0, -21000.0), 150.0, 1.0),
    );
    let trail = ShipAiTrailDirective::new();
    trail.target.set(leader.get_id());
    trail.distance.set(200.0);
    submit(out, &trailer, trail);
    run_ticks(out, &system, &[leader, trailer], 900, 10);
}

fn face_scenario(out: &mut Out) {
    ensure_data();
    GameRandom::seed(38);
    let system = start_system("Li01");
    let ship = make_ship(
        out,
        &system,
        "li_elite",
        "li_n_li_elite_loadout01",
        "li_n_grp",
        Affine3::from_mat3_translation(yaw(0.6, 0.8), Vec3::new(-18000.0, 0.0, -18000.0)),
        None,
    );
    let face = ShipAiFaceDirective::new();
    face.face_type.set(FaceType::Position);
    face.position.set(Vec3::new(-19000.0, 500.0, -17000.0));
    submit(out, &ship, face);
    run_ticks(out, &system, &[ship], 300, 3);
}

fn strafe_scenario(out: &mut Out) {
    ensure_data();
    GameRandom::seed(39);
    let system = start_system("Li01");
    let first = make_ship(
        out,
        &system,
        "li_elite",
        "li_n_li_elite_loadout01",
        "li_n_grp",
        Affine3::from_mat3_translation(Mat3::IDENTITY, Vec3::new(-16000.0, 0.0, -14000.0)),
        Some("fc_lr_grp"),
    );
    let second = make_ship(
        out,
        &system,
        "li_elite",
        "li_n_li_elite_loadout01",
        "fc_lr_grp",
        Affine3::from_mat3_translation(yaw(-1.0, 0.0), Vec3::new(-16000.0, 0.0, -14800.0)),
        Some("li_n_grp"),
    );
    let target = second.get_id();
    let strafe = Rc::new_cyclic(|this| ShipAiStrafeDirective {
        this: this.clone(),
        base: ShipAiOperationBase::new(ShipAiOperationType::DirectiveStrafe),
        target: Cell::new(target),
    });
    submit(out, &first, strafe);
    run_ticks(out, &system, &[first, second], 900, 5);
}

fn delay_scenario(out: &mut Out) {
    ensure_data();
    GameRandom::seed(40);
    let system = start_system("Li01");
    let ship = make_ship(
        out,
        &system,
        "li_elite",
        "li_n_li_elite_loadout01",
        "li_n_grp",
        Affine3::from_mat3_translation(Mat3::IDENTITY, Vec3::new(-14000.0, 0.0, -10000.0)),
        None,
    );
    let delay = ShipAiDelayDirective::new();
    delay.time.set(2.5);
    submit(out, &ship, delay);
    run_ticks(out, &system, std::slice::from_ref(&ship), 150, 5);
    submit(out, &ship, ShipAiIdleDirective::new());
    run_ticks(out, &system, &[ship], 60, 5);
}

fn guide_scenario(out: &mut Out) {
    ensure_data();
    GameRandom::seed(41);
    let system = start_system("Li01");
    let guide = make_ship(
        out,
        &system,
        "li_elite",
        "li_n_li_elite_loadout01",
        "li_n_grp",
        Affine3::from_mat3_translation(Mat3::IDENTITY, Vec3::new(-12000.0, 0.0, -8000.0)),
        None,
    );
    let guided = make_ship(
        out,
        &system,
        "li_elite",
        "li_n_li_elite_loadout01",
        "li_n_grp",
        Affine3::from_mat3_translation(Mat3::IDENTITY, Vec3::new(-12100.0, 0.0, -7800.0)),
        None,
    );
    let directive = ShipAiGuideDirective::new();
    directive.goto.goto_type.set(GotoType::Position);
    directive
        .goto
        .position
        .set(Vec3::new(-12000.0, 0.0, -11000.0));
    directive.goto.range.set(150.0);
    directive.goto.thrust.set(1.0);
    directive.follow.target.set(guided.get_id());
    submit(out, &guide, directive);
    submit(
        out,
        &guided,
        goto_directive(Vec3::new(-12000.0, 0.0, -11000.0), 150.0, 0.5),
    );
    run_ticks(out, &system, &[guide, guided], 900, 10);
}

fn tradelane_scenario(out: &mut Out) {
    ensure_data();
    GameRandom::seed(42);
    let system = start_system("Li01");
    let solars = system.solars.borrow().clone();
    let mut first: Option<Rc<dyn ServerObject>> = None;
    let mut second: Option<Rc<dyn ServerObject>> = None;
    for index in 0..solars.count() {
        let mut r#type = ObjectType::None;
        let solar = solars.get(index);
        solar.query_object_type(&mut r#type);
        if r#type == ObjectType::TradelaneRing {
            if first.is_none() {
                first = Some(solar);
            } else if second.is_none() {
                second = Some(solar);
            }
        }
    }
    out.line(&format!(
        "rings {} {}",
        first.as_ref().map(|ring| ring.get_id().value).unwrap_or(0),
        second.as_ref().map(|ring| ring.get_id().value).unwrap_or(0)
    ));
    let (Some(first), Some(second)) = (first, second) else {
        return;
    };
    out.line(&format!(
        "ring {} {}",
        v(first.get_position()),
        v(second.get_position())
    ));
    let ship = make_ship(
        out,
        &system,
        "li_elite",
        "li_n_li_elite_loadout01",
        "li_n_grp",
        Affine3::from_mat3_translation(
            yaw(0.6, 0.8),
            first.get_position() + Vec3::new(600.0, 100.0, 900.0),
        ),
        None,
    );
    let directive = ShipAiInstantTradelaneDirective::new();
    directive.target.set(first.get_id());
    directive.next_ring.set(second.get_id());
    submit(out, &ship, directive);
    run_ticks(out, &system, &[ship], 900, 10);
}

fn battle_scenario(out: &mut Out) {
    ensure_data();
    GameRandom::seed(43);
    let system = start_system("Li01");
    let mut first = Vec::new();
    let mut second = Vec::new();
    for index in 0..3 {
        first.push(make_ship(
            out,
            &system,
            "li_elite",
            "li_n_li_elite_loadout01",
            "li_n_grp",
            Affine3::from_mat3_translation(
                Mat3::IDENTITY,
                Vec3::new(-8000.0 + index as f32 * 80.0, index as f32 * 20.0, -6000.0),
            ),
            Some("fc_lr_grp"),
        ));
        second.push(make_ship(
            out,
            &system,
            "li_elite",
            "li_n_li_elite_loadout01",
            "fc_lr_grp",
            Affine3::from_mat3_translation(
                yaw(-1.0, 0.0),
                Vec3::new(
                    -8000.0 + index as f32 * 90.0,
                    -(index as f32) * 25.0,
                    -7200.0,
                ),
            ),
            Some("li_n_grp"),
        ));
    }
    let ships: Vec<Rc<ServerShip>> = vec![
        first[0].clone(),
        first[1].clone(),
        first[2].clone(),
        second[0].clone(),
        second[1].clone(),
        second[2].clone(),
    ];
    run_ticks(out, &system, &ships, 1800, 3);
}

fn state(ship: &Rc<ServerShip>) -> String {
    let manager = ship
        .get_common_object()
        .and_then(|object| EquippedObjectBase::cast_game_object(Some(&object)))
        .and_then(|equipped| equipped.get_behavior_interface());
    let Some(manager) = manager else {
        return "gone".to_string();
    };
    let directive = manager.get_current_directive();
    format!(
        "cur={} kind={} fire={} beh={} id={} graph={} locked={} zone={} path={} forced={}",
        manager.current_behavior.get().0,
        directive.kind.get() as i32,
        directive.fire_weapons.get().0,
        directive.behavior.get().0,
        ShipAi::get_behavior_id(ship.get_id()).0,
        ShipAi::get_state_graph_id(ship.get_id()),
        b(manager.maneuvers_locked.get()),
        b(manager.pathfind_manager.has_user_zone.get()),
        b(manager.pathfind_manager.enabled.get()),
        manager.pilot.targets.forced_target_count.get()
    )
}

fn submitted(ship: &Rc<ServerShip>, operation: Rc<dyn ShipAiOperation>) -> i32 {
    ShipAi::submit_directive(ship.get_id(), &operation) as i32
}

fn ship_ai_scenario(out: &mut Out) {
    ensure_data();
    GameRandom::seed(44);
    let system = start_system("Li01");
    let ship = make_ship(
        out,
        &system,
        "li_elite",
        "li_n_li_elite_loadout01",
        "li_n_grp",
        Affine3::from_mat3_translation(Mat3::IDENTITY, Vec3::new(-6000.0, 0.0, -4000.0)),
        Some("fc_lr_grp"),
    );
    let other = make_ship(
        out,
        &system,
        "li_elite",
        "li_n_li_elite_loadout01",
        "fc_lr_grp",
        Affine3::from_mat3_translation(Mat3::IDENTITY, Vec3::new(-6000.0, 0.0, -5500.0)),
        Some("li_n_grp"),
    );
    out.line(&format!("start {}", state(&ship)));
    for name in [
        Some("Goto"),
        Some("dock"),
        Some("Large Ship (move)"),
        Some("nope"),
        None,
    ] {
        let wait = ShipAiWaitForPlayerManeuverDirective::new();
        *wait.maneuver.borrow_mut() = name.map(str::to_string);
        let result = submitted(&ship, wait);
        out.line(&format!(
            "wait {} {} {}",
            name.unwrap_or("null"),
            result,
            state(&ship)
        ));
        let result = submitted(&ship, ShipAiCancelDirective::new());
        out.line(&format!("cancel {} {}", result, state(&ship)));
    }
    let result = submitted(
        &ship,
        goto_directive(Vec3::new(-6000.0, 0.0, -2000.0), 100.0, 1.0),
    );
    out.line(&format!("goto {} {}", result, state(&ship)));
    let result = submitted(
        &ship,
        goto_directive(Vec3::new(-6000.0, 0.0, -1000.0), 100.0, 1.0),
    );
    out.line(&format!("busy {} {}", result, state(&ship)));
    ShipAi::set_directive_priority(ship.get_id(), ShipAiDirectivePriority::MayFight);
    out.line(&format!("priority {}", state(&ship)));
    let enabled = ShipAi::enable_maneuver(ship.get_id(), BehaviorType::Evade, false);
    let locked = ShipAi::lock_maneuvers(ship.get_id(), true);
    out.line(&format!(
        "enable {} lock {} {}",
        b(enabled),
        b(locked),
        state(&ship)
    ));
    ShipAi::submit_forced_target(ship.get_id(), other.get_id());
    ShipAi::submit_forced_target(ship.get_id(), other.get_id());
    out.line(&format!("forced {}", state(&ship)));
    out.line(&format!(
        "scan {}",
        ShipAi::get_scan_response(other.get_id(), ship.get_id(), GoodId::none()) as i32
    ));
    let zone = ShipAiSetZoneBehaviorParameters::new();
    zone.zone_type.set(UserZoneType::Sphere);
    zone.mode.set(ZoneMode::KeepIn);
    zone.position.set(Vec3::new(-6000.0, 0.0, -4000.0));
    zone.radius.set(3000.0);
    let operation: Rc<dyn ShipAiOperation> = zone;
    ShipAi::submit_state(ship.get_id(), &operation);
    let flag = ShipAiSetFlagParameters::new();
    flag.flag.set(AiFlag::PathFinder);
    flag.value.set(false);
    let operation: Rc<dyn ShipAiOperation> = flag;
    ShipAi::submit_state(ship.get_id(), &operation);
    out.line(&format!("state {}", state(&ship)));
    run_ticks(out, &system, &[ship.clone(), other.clone()], 300, 10);
    ShipAi::lock_maneuvers(ship.get_id(), false);
    ShipAi::clear_forced_targets(ship.get_id());
    ShipAi::set_player_enemy_clamp(ship.get_id(), 1, 3);
    out.line(&format!(
        "cleared {} clamp {} {}",
        state(&ship),
        TargetManager::player_enemy_clamp_minimum(),
        TargetManager::player_enemy_clamp_maximum()
    ));
    let result = submitted(&ship, ShipAiCancelDirective::new());
    out.line(&format!("cancel {} {}", result, state(&ship)));
    run_ticks(out, &system, &[ship, other], 300, 10);
}
