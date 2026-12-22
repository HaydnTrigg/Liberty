use crate::Scenario;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_game::GameRandom;
use liberty_game::common::ArchetypeId;
use liberty_game::common::ClientId;
use liberty_game::common::DamageCause;
use liberty_game::common::GameMode;
use liberty_game::common::GoodId;
use liberty_game::common::NicknameId;
use liberty_game::common::ObjectId;
use liberty_game::common::ObjectType;
use liberty_game::common::ObjectTypeSet;
use liberty_game::common::Reputation;
use liberty_game::common::StringId;
use liberty_game::common::SystemId;
use liberty_game::common::TerminalType;
use liberty_game::common::Universe;
use liberty_game::common::ai::CombatState;
use liberty_game::content::ContentModule;
use liberty_game::content::ControlledObject;
use liberty_game::content::NpcDirectives;
use liberty_game::content::NpcDirectivesBase;
use liberty_game::content::NpcObjectInfo;
use liberty_game::content::NpcReputation;
use liberty_game::content::NpcReputationInfo;
use liberty_game::content::NpcShip;
use liberty_game::content::NpcShipInfo;
use liberty_game::content::PathDirection;
use liberty_game::content::ReputationInstance;
use liberty_game::content::VoiceFlags;
use liberty_game::content::VoiceProperties;
use liberty_game::content::comms::*;
use liberty_game::content::messages::AngerMessage;
use liberty_game::content::messages::CombatDriftMessage;
use liberty_game::content::messages::CombatStateMessage;
use liberty_game::content::messages::FleeMessage;
use liberty_game::content::messages::HelpMessage;
use liberty_game::content::messages::InsightsMessage;
use liberty_game::content::messages::NewLeaderMessage;
use liberty_game::content::meta_behaviors::MetaBehaviorParameters;
use liberty_game::content::meta_behaviors::MetaBehaviorType;
use liberty_game::content::systems::SystemInfo;
use liberty_game::server::ControllerMessage;
use liberty_game::server::ControllerMessageBase;
use liberty_game::server::Controllers;
use liberty_game::server::ControllersPriority;
use liberty_game::server::DestroyType;
use liberty_game::server::DockHostResponse;
use liberty_game::server::GameApi;
use liberty_game::server::ServerModule;
use liberty_game::server::ShipAiIContentCallbackFleeReason;
use liberty_game::server::StateGraphs;
use liberty_game::server::messages::CommCompleteMessage;
use liberty_game::server::messages::DamageMessage;
use liberty_game::server::messages::DeathFuseMessage;
use liberty_game::server::messages::HailMessage;
use liberty_game::server::messages::HeartbeatMessage;
use liberty_game::server::messages::ObjectDestroyedMessage;
use liberty_game::server::messages::PhantomEnterMessage;
use liberty_game::server::messages::SystemLoadedMessage;
use liberty_game::server::messages::SystemUnloadedMessage;
use liberty_game::server::messages::TimerExpiredMessage;
use liberty_game::server::space::ServerSpace;
use liberty_game::server::space::SpaceObjects;
use liberty_game::server::space::StarSystems;
use liberty_game::server::space::SystemDatabase;
use std::any::Any;
use std::any::TypeId;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;

type NamedMessage = (
    &'static str,
    Rc<dyn ControllerMessage>,
    Option<Rc<DeathFuseMessage>>,
);

const FACTIONS: bool = true;

fn f(value: f32) -> String {
    format!("{:08X}", value.to_bits())
}

fn b(value: bool) -> &'static str {
    if value { "True" } else { "False" }
}

fn v(value: Vector) -> String {
    format!("({} {} {})", f(value.x), f(value.y), f(value.z))
}

fn l(out: &mut String, text: &str) {
    out.push_str(text);
    out.push('\n');
}

fn p() -> String {
    f(GameRandom::next_single())
}

fn join<T: ToString>(values: &[T], separator: &str) -> String {
    values
        .iter()
        .map(|value| value.to_string())
        .collect::<Vec<_>>()
        .join(separator)
}

const NAMES: [&str; 100] = [
    "gcs_misc_ack",
    "gcs_misc_attentionallwingmen",
    "gcs_fidget_whatstatus",
    "gcs_combat_askforhelp",
    "gcs_combat_comingin_s",
    "gcs_combat_comingin_p",
    "gcs_combat_order_disengage",
    "gcs_combat_announce_allclear",
    "gcs_combat_engaging",
    "gcs_combat_announce_flee",
    "gcs_combat_fleereason_tough",
    "gcs_combat_fleereason_damaged",
    "gcs_combat_fleereason_noweapons",
    "gcs_combat_fleereason_other",
    "gcs_combat_inflicting_damage_worst",
    "gcs_combat_inflicting_damage",
    "gcs_combat_taking_damage_worst",
    "gcs_combat_taking_damage",
    "gcs_combat_order_noengage",
    "gcs_combat_noengaging",
    "gcs_combat_offerhelp",
    "gcs_combat_resume_trade",
    "gcs_combat_order_retreattowards",
    "gcs_combat_scream",
    "gcs_combat_takinglead",
    "gcs_dockrequest_nowcleared",
    "gcs_dockrequest_denied",
    "gcs_dockrequest_nofit",
    "gcs_dockrequest_granted",
    "gcs_dockrequest_proceed",
    "gcs_dockhail_dock_idreq",
    "gcs_dockhail_dock_hailmethod",
    "gcs_dhail_nopermission",
    "gcs_dhail_angry_response",
    "gcs_dockhail_hailee_datasubmit",
    "gcs_dockhail_dock_transreceived",
    "gcs_dockhail_dock_whereheaded",
    "gcs_dockrequest_responsehostile",
    "gcs_docklaunch_clear_berth",
    "gcs_docklaunch_clear_moor",
    "gcs_docklaunch_clear_ring",
    "gcs_misc_wellwish",
    "gcs_dockrequest_request",
    "gcs_dockrequest_standby",
    "gcs_dockrequest_delayedreason",
    "gcs_dockrequest_willbecleared",
    "gcs_misc_goingto_s",
    "gcs_misc_goingto_p",
    "gcs_dockrequest_jumpgatedelayed",
    "gcs_dockrequest_jumpgateopen",
    "gcs_dockrequest_goingto",
    "gcs_dockrequest_jumpgateopenafterdelay",
    "gcs_patrol_idhome_s",
    "gcs_patrol_idhome_p",
    "gcs_patrol_finished_s",
    "gcs_patrol_finished_p",
    "gcs_combat_attentionallunits",
    "gcs_combat_manturrets",
    "gcs_combat_announce_engage",
    "gcs_fidget_trade_ihear",
    "gcs_fidget_talkcargo",
    "gcs_trade_carrying_s",
    "gcs_trade_carrying_p",
    "gcs_trade_wanttoget_s",
    "gcs_trade_wanttoget_p",
    "gcs_trade_idhome_s",
    "gcs_trade_idhome_p",
    "gcs_dockrequest_tradelanestart",
    "gcs_dockrequest_thisourstop",
    "gcs_dockrequest_thankshelp",
    "gcs_fidget_patrol_wpremainquery",
    "gcs_scan_announce",
    "gcs_scan_angry",
    "gcs_combat_askengage",
    "gcs_combat_brag",
    "gcs_combat_announce_combatdrift",
    "gcs_combat_announce_enemysighted",
    "gcs_combat_order_engage",
    "gcs_combat_announce_ff",
    "gcs_combat_hasinsights",
    "gcs_combat_insights",
    "gcs_combat_resume_patrol",
    "gcs_fidget_patrolsimple",
    "gcs_phail_blowoff",
    "gcs_phail_combatblowoff",
    "gcs_fidget_patrolrumor",
    "gcs_scan_comply",
    "gcs_scan_happy",
    "gcs_scan_lootdestroyed",
    "gcs_scan_nothingfound",
    "gcs_scan_orderdrop",
    "gcs_scan_refuse",
    "gcs_fidget_traderumor",
    "gcs_fidget_trade_simple",
    "gcs_combat_deathsympathy",
    "gcs_fidget_saystatus_damagelarge",
    "gcs_fidget_saystatus_damagemedium",
    "gcs_fidget_saystatus_damagesmall",
    "gcs_fidget_saystatus_damagenone",
    "gcs_misc_not_a_line",
];

const TERMINALS: [TerminalType; 9] = [
    TerminalType::None,
    TerminalType::Berth,
    TerminalType::Unnamed,
    TerminalType::MoorSmall,
    TerminalType::MoorMedium,
    TerminalType::MoorLarge,
    TerminalType::Ring,
    TerminalType::Jump,
    TerminalType::Airlock,
];

const REASONS: [ShipAiIContentCallbackFleeReason; 5] = [
    ShipAiIContentCallbackFleeReason::SceneTooTough,
    ShipAiIContentCallbackFleeReason::LeaderFled,
    ShipAiIContentCallbackFleeReason::Damaged,
    ShipAiIContentCallbackFleeReason::NoWeapons,
    ShipAiIContentCallbackFleeReason::Other,
];

pub fn dump(out: &mut String, wanted: &dyn Fn(&str) -> bool) {
    let scenarios: [Scenario; 10] = [
        ("gcs-parts", parts),
        ("gcs-variants", variants),
        ("gcs-world", |out| {
            world(out, true);
        }),
        ("gcs-lines", lines),
        ("gcs-combat", combat),
        ("gcs-dock", dock),
        ("gcs-scan-talk", scan_talk),
        ("gcs-settings", settings),
        ("gcs-handlers", handlers),
        ("gcs-manager", manager),
    ];
    for (name, run) in scenarios {
        if wanted(name) {
            l(out, &format!("== {name}"));
            run(out);
        }
    }
}

fn parts(out: &mut String) {
    GameRandom::seed(20261221);
    for count in [0, 1, 2, 3, 4, 7, 10, 25] {
        let mut picks = String::new();
        for _ in 0..8 {
            picks.push_str(&format!(" {}", GcsLineParts::pick_variant(count)));
        }
        l(out, &format!("pick {count}:{picks}"));
    }
    for number in [0, 1, 7, 9, 10, 11, 20, 21, 99, 100, 101, 123, 4096, -5] {
        l(
            out,
            &format!(
                "number {} {} {} [{}] [{}]",
                number,
                GcsLineParts::number_text(number, "-"),
                GcsLineParts::number_text(number, ""),
                GcsLineParts::get_number_lines(number, "-").join(","),
                GcsLineParts::get_number_lines(number, "").join(",")
            ),
        );
    }
    l(
        out,
        &format!(
            "numberline {} {}",
            GcsLineParts::number_line("gcs_x", true, ""),
            GcsLineParts::number_line("gcs_x", false, "-")
        ),
    );
    for r#type in TERMINALS {
        l(
            out,
            &format!(
                "docktype {} '{}' '{}' '{}'",
                r#type as i32,
                GcsLineParts::dock_type_line(r#type, "-"),
                GcsLineParts::dock_type_line(r#type, "_number"),
                GcsLineParts::dock_type_line(r#type, "")
            ),
        );
    }
    l(out, &format!("probe {}", p()));
}

fn variants(out: &mut String) {
    GameRandom::seed(77);
    let mut voices: Vec<u32> = VoiceProperties::census()
        .iter()
        .map(|voice| voice.voice.get())
        .collect();
    voices.push(0);
    voices.push(12345);
    for voice in voices {
        let info = VoiceProperties::find_voice(voice);
        l(
            out,
            &format!(
                "voice {} flags {} lines {}",
                voice,
                info.as_ref().map_or(0, |info| info.flags.get().0),
                info.as_ref()
                    .map_or(-1, |info| info.lines.borrow().len() as i32)
            ),
        );
        let mut missing = 0;
        for name in NAMES {
            let (found, variant) = GcsLineParts::get_line_variant_variant(name, "-", voice);
            if found {
                let plus = GcsLineParts::get_line_variant(name, "+", voice);
                l(out, &format!("  {name} {variant} {plus}"));
            } else {
                missing += 1;
            }
        }
        let mut clears = String::new();
        for r#type in TERMINALS {
            clears.push(' ');
            clears.push_str(&GcsLineParts::dock_clear_line(r#type, voice));
        }
        let mut flees = String::new();
        for reason in REASONS {
            flees.push(' ');
            flees.push_str(&GcsLineParts::flee_reason_line(reason, voice));
        }
        l(
            out,
            &format!("  missing {missing} clear{clears} flee{flees}"),
        );
    }
    l(out, &format!("probe {}", p()));
}

struct World {
    system: Rc<SystemInfo>,
    ships: Vec<Rc<NpcShip>>,
    voices: Vec<u32>,
    station: ObjectId,
    ring: ObjectId,
    gate: ObjectId,
    planet: ObjectId,
    objects: u32,
    controllers: (u32, u32),
}

thread_local! {
    static WORLD: RefCell<Option<Rc<World>>> = const { RefCell::new(None) };
    static LOADED: Cell<bool> = const { Cell::new(false) };
}

type Spec = (
    &'static str,
    &'static str,
    i32,
    u32,
    i32,
    u32,
    u32,
    u32,
    i32,
    i32,
);

const SPECS: [Spec; 11] = [
    ("gcs_ship_a", "fc_lr_grp", 3, 0, -1, u32::MAX, 5, 3, 2, 2),
    ("gcs_ship_b", "li_lsf_grp", 4, 999, -1, u32::MAX, 9, 2, 0, 0),
    ("gcs_ship_c", "li_n_grp", 0, 0, 101, 0, 1, 1, 2, 1),
    ("gcs_ship_d", "li_n_grp", 1, 0, 101, 1, 1, 1, 4, 0),
    ("gcs_ship_e", "li_n_grp", 2, 0, 101, 2, 1, 1, 0, 0),
    ("gcs_ship_f", "li_n_grp", -1, 0, -1, u32::MAX, 2, 4, 0, 0),
    ("gcs_ship_g", "li_n_grp", 5, 999, -1, u32::MAX, 3, 1, 0, 0),
    ("gcs_ship_h", "fc_lr_grp", 5, 0, 102, 0, 7, 1, 4, 0),
    ("gcs_ship_i", "fc_lr_grp", 0, 0, 102, 1, 7, 1, 0, 0),
    ("gcs_ship_j", "li_n_grp", 2, 0, 103, 0, 4, 2, 3, 0),
    ("gcs_ship_k", "li_n_grp", 3, 0, 103, 1, 4, 2, 0, 0),
];

fn pop_count(flags: VoiceFlags) -> u32 {
    flags.0.count_ones()
}

fn build_world() -> Rc<World> {
    GameMode::set_multiplayer(true);
    GameMode::set_multiplayer_server(true);
    ServerModule::load();
    let file = StateGraphs::with_state_graph_file(|cell| cell.borrow().clone());
    StateGraphs::load_state_graphs(file.as_deref());
    SystemDatabase::startup();
    let id = Universe::get_system_id(Some("Li01"));
    let server = ServerSpace::find_star_system(id).expect("no system");
    server.startup();
    let system = SystemInfo::require(id);
    system.activate();

    let mut objects = vec![ObjectId::none(); 4096];
    let mut count = 0u32;
    StarSystems::scan_objects(
        id,
        &mut objects,
        4096,
        Vector::new(0.0, 0.0, 0.0),
        -1.0,
        ObjectTypeSet::all(),
        &mut count,
    );
    let (mut station, mut planet, mut ring, mut gate) = (
        ObjectId::none(),
        ObjectId::none(),
        ObjectId::none(),
        ObjectId::none(),
    );
    for object in objects.iter().take(count as usize).copied() {
        let mut r#type = ObjectType::None;
        SpaceObjects::get_type(object, &mut r#type);
        if station == ObjectId::none()
            && r#type == ObjectType::Station
            && system.find_object(object).is_some()
            && !GcsLineParts::get_destination_line(object).is_empty()
        {
            station = object;
        }
        if planet == ObjectId::none()
            && r#type == ObjectType::Planet
            && !GcsLineParts::get_destination_line(object).is_empty()
        {
            planet = object;
        }
        if ring == ObjectId::none() && r#type == ObjectType::TradelaneRing {
            ring = object;
        }
        if gate == ObjectId::none()
            && (r#type == ObjectType::JumpGate || r#type == ObjectType::JumpHole)
        {
            gate = object;
        }
    }

    let census = VoiceProperties::census();
    let mut order: Vec<usize> = (0..census.len()).collect();
    order.sort_by(|&first, &second| {
        pop_count(census[second].flags.get())
            .cmp(&pop_count(census[first].flags.get()))
            .then(first.cmp(&second))
    });
    let voices: Vec<u32> = order
        .iter()
        .take(6)
        .map(|&index| census[index].voice.get())
        .collect();

    let pop = Controllers::create(
        "A:\\content.dll",
        Some("SpacePop"),
        None,
        ControllersPriority::PriorityNormal,
    );
    let other = Controllers::create(
        "A:\\content.dll",
        Some("BasePop"),
        None,
        ControllersPriority::PriorityNormal,
    );
    GameRandom::seed(1);

    let mut center = Vector::new(0.0, 0.0, 0.0);
    SpaceObjects::get_location(station, &mut center);
    let mut ships = Vec::new();
    for (index, spec) in SPECS.iter().enumerate() {
        let (
            name,
            affiliation,
            voice,
            controller,
            leader,
            position,
            designation,
            number,
            behavior,
            good,
        ) = *spec;
        let info = NpcShipInfo::new();
        info.base
            .ship_archetype
            .set(ArchetypeId::from_nickname(Some("li_elite")));
        info.loadout
            .set(NicknameId::create(Some("li_n_li_elite_loadout01")));
        info.set_nickname(name.to_string());
        info.position
            .set(center + Vector::new(400.0 + 150.0 * index as f32, 50.0 * index as f32, 700.0));
        info.orientation.set(Matrix3::identity());
        info.voice.set(if voice >= 0 {
            voices[voice as usize]
        } else {
            0
        });
        info.base
            .controller
            .set(if controller == 0 { pop } else { other });
        info.base.leader.set(leader);
        info.base.formation_position.set(position);
        let reputation = NpcReputationInfo::new();
        reputation.affiliation.set(Reputation::get_id(affiliation));
        reputation.name.begin_mad_lib(StringId(0x3F17));
        reputation.name.append_string(StringId(1));
        reputation.name.append_string(StringId(2));
        reputation
            .name
            .append_string(StringId(197807 + designation));
        reputation.name.append_int(number);
        let mut instance: Option<Rc<dyn ReputationInstance>> = None;
        NpcReputation::create(&reputation, &mut instance);
        info.base.base.reputation.copy_from_other(instance.clone());
        if behavior != 0 {
            let kind = match behavior {
                1 => MetaBehaviorType::Nothing,
                2 => MetaBehaviorType::Trade,
                3 => MetaBehaviorType::PatrolPath,
                _ => MetaBehaviorType::Wander,
            };
            let parameters = MetaBehaviorParameters::new_type_owner(kind, None);
            if good == 1 {
                parameters.good.set(GoodId::from_nickname(Some(
                    "commodity_luxury_consumer_goods",
                )));
            }
            if good == 2 {
                parameters.wanted_good.set(GoodId::from_nickname(Some(
                    "commodity_luxury_consumer_goods",
                )));
            }
            parameters.set_route(
                station,
                planet,
                instance.as_ref().expect("no reputation").get_reputation(),
            );
            if behavior == 3 {
                let path = system.patrol_paths.borrow()[0].clone();
                let patrol = &parameters.route.patrol;
                *patrol.path.borrow_mut() = Some(path.clone());
                patrol.path_start.set(1);
                patrol.path_end.set(path.points.len() as i32 - 1);
                patrol.path_direction.set(PathDirection::Forward);
            }
            *info.behavior.borrow_mut() = Some(parameters);
            info.spawn_object.set(station);
        }
        let (_, ship) = system.create_ship(&info, ObjectId::none());
        info.delete();
        ships.push(ship.expect("no ship"));
    }
    Rc::new(World {
        system,
        ships,
        voices,
        station,
        ring,
        gate,
        planet,
        objects: count,
        controllers: (pop, other),
    })
}

#[allow(dead_code)]
pub fn live_system() -> Rc<SystemInfo> {
    world(&mut String::new(), false).system.clone()
}

#[allow(dead_code)]
pub fn live_ships() -> Vec<Rc<NpcShip>> {
    world(&mut String::new(), false).ships.clone()
}

fn world(out: &mut String, print: bool) -> Rc<World> {
    if !LOADED.with(Cell::get) {
        LOADED.with(|loaded| loaded.set(true));
        let built = build_world();
        WORLD.with(|cell| *cell.borrow_mut() = Some(built));
    }
    let world = WORLD.with(|cell| cell.borrow().clone()).expect("no world");
    if print {
        l(
            out,
            &format!(
                "objects {} station {} planet {} ring {} gate {} npcobjects {}",
                world.objects,
                world.station.value,
                world.planet.value,
                world.ring.value,
                world.gate.value,
                world.system.npc_objects.borrow().len()
            ),
        );
        l(
            out,
            &format!(
                "controllers {} {} pop {}",
                world.controllers.0,
                world.controllers.1,
                ContentModule::current().space_pop_controller()
            ),
        );
        let paths = world
            .system
            .patrol_paths
            .borrow()
            .iter()
            .map(|path| path.points.len().to_string())
            .collect::<Vec<_>>()
            .join(",");
        l(
            out,
            &format!(
                "paths {} {}",
                world.system.patrol_paths.borrow().len(),
                paths
            ),
        );
        l(out, &format!("voices [{}]", join(&world.voices, ",")));
        for ship in &world.ships {
            let mut voice = 0u32;
            SpaceObjects::get_voice_id(ship.get_id(), &mut voice);
            let mut designation = StringId::None;
            let mut number = 0;
            let has_designation = ship
                .get_ship_reputation()
                .try_get_formation_designation(&mut designation);
            let has_number = ship
                .get_ship_reputation()
                .try_get_formation_number(&mut number);
            let npc = ship.npc_directives_rc();
            l(
                out,
                &format!(
                    "ship {} {} voice {} pop {} group {} leader {} talker {} follower {} lead {} aff {} rep {} desig {} {} num {} {} pos {} found {}",
                    ship.get_id().value,
                    ship.controlled_object_base().nickname,
                    voice,
                    b(ship.is_space_pop()),
                    b(GcsSpeakers::in_group(&npc)),
                    b(GcsSpeakers::is_formation_leader(&npc)),
                    b(GcsSpeakers::is_talker(&npc)),
                    b(NpcDirectivesBase::is_follower(&npc)),
                    ship.get_leader().get_id().value,
                    ship.required_reputation().get_affiliation().value,
                    ship.required_reputation().get_reputation(),
                    b(has_designation),
                    designation.0,
                    b(has_number),
                    number,
                    v(ship.get_position()),
                    b(world.system.find_ship(ship.get_id()).is_some())
                ),
            );
        }
        l(
            out,
            &format!(
                "dest station '{}' planet '{}' ring '{}' gate '{}' ship '{}'",
                GcsLineParts::get_destination_line(world.station),
                GcsLineParts::get_destination_line(world.planet),
                GcsLineParts::get_destination_line(world.ring),
                GcsLineParts::get_destination_line(world.gate),
                GcsLineParts::get_destination_line(world.ships[0].get_id())
            ),
        );
        GameRandom::seed(5);
        for ship in &world.ships {
            let npc = ship.npc_directives_rc();
            let kind = GcsLineParts::get_call_sign_line(CallSignPart::Kind, &npc, None);
            let designation =
                GcsLineParts::get_call_sign_line(CallSignPart::Designation, &npc, None);
            let wing = GcsLineParts::get_call_sign_line(CallSignPart::Wing, &npc, None);
            let wing_suffix = GcsLineParts::get_call_sign_line(CallSignPart::Wing, &npc, Some("-"));
            let number = GcsLineParts::get_call_sign_line(CallSignPart::Number, &npc, None);
            let ship_line = GcsLineParts::get_ship_line(&npc);
            let health = GcsLineParts::health_line(ship.get_id(), world.voices[0]);
            l(
                out,
                &format!(
                    "callsign {} '{}' '{}' '{}' '{}' '{}' ship '{}' health '{}'",
                    ship.get_id().value,
                    kind,
                    designation,
                    wing,
                    wing_suffix,
                    number,
                    ship_line,
                    health
                ),
            );
        }
        l(
            out,
            &format!(
                "system '{}' '{}' good '{}'",
                GcsLineParts::get_system_line(world.system.get_id()),
                GcsLineParts::get_system_line(Universe::get_system_id(Some("Li02"))),
                GcsLineParts::get_good_line(GoodId::from_nickname(Some(
                    "commodity_luxury_consumer_goods"
                )))
            ),
        );
        l(out, &format!("probe {}", p()));
    }
    world
}

macro_rules! type_names {
    ($($type:ident),* $(,)?) => {
        fn type_name(any: &dyn Any) -> &'static str {
            let id = any.type_id();
            $(if id == TypeId::of::<$type>() {
                return stringify!($type);
            })*
            if id == TypeId::of::<GcsPlayerLineBase>() {
                return "GcsPlayerLine";
            }
            "?"
        }
    };
}

type_names!(
    GcsAcknowledge,
    GcsAskStatus,
    GcsSayStatus,
    GcsCombatAllClear,
    GcsCombatAskEngage,
    GcsCombatAskForHelp,
    GcsCombatBrag,
    GcsCombatComingIn,
    GcsCombatDeathSympathy,
    GcsCombatDisengage,
    GcsCombatDrift,
    GcsCombatEnemySighted,
    GcsCombatEngage,
    GcsCombatEngaging,
    GcsCombatFlee,
    GcsCombatFriendlyFire,
    GcsCombatHasInsights,
    GcsCombatInflictingDamage,
    GcsCombatInsights,
    GcsCombatNoEngage,
    GcsCombatNoEngaging,
    GcsCombatOfferHelp,
    GcsCombatResumePatrol,
    GcsCombatResumeTrade,
    GcsCombatRetreat,
    GcsCombatScream,
    GcsCombatTakingDamage,
    GcsCombatTakingLead,
    GcsDockCleared,
    GcsDockDenied,
    GcsDockGranted,
    GcsDockHail,
    GcsDockHailAngry,
    GcsDockHailAnswer,
    GcsDockHailReceived,
    GcsDockHostile,
    GcsDockLaunch,
    GcsDockRequest,
    GcsDockStandby,
    GcsFidgetPatrol,
    GcsGoingTo,
    GcsHailBlowoff,
    GcsHailCombatBlowoff,
    GcsJumpGateDelayed,
    GcsJumpGateOpen,
    GcsJumpGateReady,
    GcsPatrolHome,
    GcsPatrolRumor,
    GcsPatrolWaypoints,
    GcsScanAngry,
    GcsScanAnnounce,
    GcsScanComply,
    GcsScanHappy,
    GcsScanLootDestroyed,
    GcsScanNothingFound,
    GcsScanOrderDrop,
    GcsScanRefuse,
    GcsStationAllClear,
    GcsStationEngage,
    GcsTalkCargo,
    GcsThisIs,
    GcsTradeCargo,
    GcsTradeHome,
    GcsTradeLaneStart,
    GcsTradeLaneStop,
    GcsTradeRumor,
    GcsTradeSimple,
    GcsWaypointAnswer,
    GcsWaypointQuery,
    GcsCombatSequence,
    GcsDockSequence,
    GcsDockHailSequence,
    GcsLaunchSequence,
    GcsPlayerHailSequence,
    GcsScanSequence,
    GcsTalkSequence,
    GcsCombatHandler,
    GcsPhantomHandler,
    GcsChatterHandler,
);

fn id(world: &World, index: usize) -> ObjectId {
    world.ships[index].get_id()
}

fn s(line: &Rc<dyn GcsLine>) -> String {
    let base = line.gcs_line_base();
    let system = base
        .system
        .borrow()
        .as_ref()
        .map_or(0, |system| system.get_id().value);
    format!(
        "sys={} s={} r={} v={} c={} t={} n={} [{}] send={} len={}",
        system,
        base.sender.get().value,
        base.receiver.get().value,
        base.voice.get(),
        base.costume_id.get(),
        base.text_id.get().0,
        base.sender_name_id.get().0,
        join(&base.lines.borrow(), ","),
        b(line.can_send()),
        f(line.get_length())
    )
}

fn q(sequence: &Rc<dyn GcsSequence>) -> String {
    let lines = sequence.gcs_sequence_base().lines.borrow().clone();
    let mut text = format!(
        "valid={} done={} lines={}",
        b(sequence.is_valid()),
        b(sequence.is_done()),
        lines.len()
    );
    for line in &lines {
        let any: &dyn Any = &**line;
        text.push_str(&format!("\n    {} {}", type_name(any), s(line)));
    }
    text
}

fn show(out: &mut String, name: &str, line: Rc<dyn GcsLine>) {
    l(out, &format!("  {} {}", name, s(&line)));
    line.delete();
}

fn pairs(world: &World) -> Vec<(ObjectId, ObjectId)> {
    let i = |index| id(world, index);
    vec![
        (i(2), i(3)),
        (i(3), i(2)),
        (i(4), i(2)),
        (i(0), i(1)),
        (i(1), i(0)),
        (i(5), i(2)),
        (i(7), i(8)),
        (i(8), i(0)),
        (i(9), i(10)),
        (i(10), i(9)),
        (i(6), i(0)),
        (world.station, i(2)),
        (world.station, i(0)),
        (i(2), world.station),
        (i(1), world.station),
        (world.planet, i(7)),
        (world.ring, i(2)),
        (i(2), world.ring),
        (world.gate, i(0)),
        (ObjectId::none(), i(2)),
        (i(2), ObjectId::none()),
    ]
}

fn lines(out: &mut String) {
    let world = world(out, false);
    let system = world.system.clone();
    GameRandom::seed(31337);
    let li02 = Universe::get_system_id(Some("Li02"));
    let good = GoodId::from_nickname(Some("commodity_luxury_consumer_goods"));
    for (a, c) in pairs(&world) {
        l(out, &format!("pair {} {}", a.value, c.value));
        show(out, "Acknowledge", GcsAcknowledge::new(&system, a, c));
        show(out, "SayStatus", GcsSayStatus::new(&system, a, c));
        show(out, "CombatAllClear", GcsCombatAllClear::new(&system, a, c));
        show(
            out,
            "CombatAskEngage",
            GcsCombatAskEngage::new(&system, a, c),
        );
        show(out, "CombatBrag", GcsCombatBrag::new(&system, a, c));
        show(out, "CombatComingIn", GcsCombatComingIn::new(&system, a, c));
        show(
            out,
            "CombatDeathSympathy",
            GcsCombatDeathSympathy::new(&system, a),
        );
        show(
            out,
            "CombatDisengage",
            GcsCombatDisengage::new(&system, a, c),
        );
        show(out, "CombatDrift", GcsCombatDrift::new(&system, a, c));
        show(
            out,
            "CombatEnemySighted",
            GcsCombatEnemySighted::new(&system, a, c),
        );
        show(out, "CombatEngage", GcsCombatEngage::new(&system, a, c));
        for reason in REASONS {
            show(
                out,
                &format!("CombatFlee{}", reason as i32),
                GcsCombatFlee::new(&system, a, c, reason),
            );
        }
        show(
            out,
            "CombatFriendlyFire",
            GcsCombatFriendlyFire::new(&system, a, c),
        );
        show(
            out,
            "CombatHasInsights",
            GcsCombatHasInsights::new(&system, a, c),
        );
        for health in [0.1f32, 0.33, 0.4, 0.49, 0.9] {
            show(
                out,
                &format!("CombatInflictingDamage{}", f(health)),
                GcsCombatInflictingDamage::new(&system, a, c, health),
            );
            show(
                out,
                &format!("CombatTakingDamage{}", f(health)),
                GcsCombatTakingDamage::new(&system, a, c, health),
            );
        }
        show(out, "CombatInsights", GcsCombatInsights::new(&system, a, c));
        for state in [
            CombatState::Attacking,
            CombatState::TooHostile,
            CombatState::NoTarget,
        ] {
            show(
                out,
                &format!("CombatNoEngage{}", state as i32),
                GcsCombatNoEngage::new(&system, a, c, state),
            );
            show(
                out,
                &format!("CombatNoEngaging{}", state as i32),
                GcsCombatNoEngaging::new(&system, a, c, state),
            );
        }
        show(
            out,
            "CombatResumePatrol",
            GcsCombatResumePatrol::new(&system, a, c),
        );
        show(
            out,
            "CombatResumeTrade",
            GcsCombatResumeTrade::new(&system, a, c),
        );
        show(
            out,
            "CombatRetreat",
            GcsCombatRetreat::new(&system, a, c, ShipAiIContentCallbackFleeReason::Damaged),
        );
        show(out, "CombatScream", GcsCombatScream::new(&system, a, c));
        show(
            out,
            "CombatTakingLead",
            GcsCombatTakingLead::new(&system, a),
        );
        for r#type in [
            TerminalType::Berth,
            TerminalType::MoorMedium,
            TerminalType::Ring,
            TerminalType::Jump,
        ] {
            show(
                out,
                &format!("DockDenied{}", r#type as i32),
                GcsDockDenied::new(&system, a, c, r#type),
            );
            for index in [0, 3, 20, 21, 57, 123] {
                show(
                    out,
                    &format!("DockGranted{}_{}", r#type as i32, index),
                    GcsDockGranted::new(&system, a, c, r#type, index),
                );
            }
        }
        for attitude in [-0.9f32, -0.6, 0.0, 0.7] {
            show(
                out,
                &format!("DockHail{}", f(attitude)),
                GcsDockHail::new(&system, a, c, attitude),
            );
        }
        show(out, "DockHailAngry", GcsDockHailAngry::new(&system, a, c));
        show(out, "DockHostile", GcsDockHostile::new(&system, a, c));
        show(out, "DockStandby", GcsDockStandby::new(&system, a, c));
        show(out, "FidgetPatrol", GcsFidgetPatrol::new(&system, a, c));
        show(out, "GoingTo", GcsGoingTo::new(&system, a, c));
        show(out, "HailBlowoff", GcsHailBlowoff::new(&system, a, c));
        show(
            out,
            "HailCombatBlowoff",
            GcsHailCombatBlowoff::new(&system, a, c),
        );
        show(
            out,
            "JumpGateDelayed",
            GcsJumpGateDelayed::new(&system, a, c, li02),
        );
        show(
            out,
            "JumpGateOpen",
            GcsJumpGateOpen::new(&system, a, c, li02),
        );
        show(out, "JumpGateReady", GcsJumpGateReady::new(&system, a, c));
        show(out, "PatrolHome", GcsPatrolHome::new(&system, a, c));
        show(out, "PatrolRumor", GcsPatrolRumor::new(&system, a, c));
        show(
            out,
            "PatrolWaypoints",
            GcsPatrolWaypoints::new(&system, a, c),
        );
        show(out, "ScanAngry", GcsScanAngry::new(&system, a, c));
        show(out, "ScanComply", GcsScanComply::new(&system, a, c));
        show(out, "ScanHappy", GcsScanHappy::new(&system, a, c));
        show(
            out,
            "ScanLootDestroyed",
            GcsScanLootDestroyed::new(&system, a, c),
        );
        show(
            out,
            "ScanNothingFound",
            GcsScanNothingFound::new(&system, a, c),
        );
        show(out, "ScanOrderDrop", GcsScanOrderDrop::new(&system, a, c));
        show(out, "ScanRefuse", GcsScanRefuse::new(&system, a, c));
        show(
            out,
            "StationAllClear",
            GcsStationAllClear::new(&system, a, c),
        );
        show(out, "StationEngage", GcsStationEngage::new(&system, a, c));
        show(out, "TalkCargo", GcsTalkCargo::new(&system, a, c, good));
        let trader = system.find_npc_ship(a);
        if trader.as_ref().is_none_or(|trader| {
            trader.get_behavior().is_none() || trader.get_behavior_type() == MetaBehaviorType::Trade
        }) {
            show(out, "TradeCargo", GcsTradeCargo::new(&system, a, c));
        }
        show(out, "TradeHome", GcsTradeHome::new(&system, a, c));
        show(out, "TradeLaneStart", GcsTradeLaneStart::new(&system, a, c));
        show(out, "TradeLaneStop", GcsTradeLaneStop::new(&system, a, c));
        show(out, "TradeRumor", GcsTradeRumor::new(&system, a, c));
        show(out, "TradeSimple", GcsTradeSimple::new(&system, a, c));
        show(out, "WaypointAnswer", GcsWaypointAnswer::new(&system, a, c));
        if FACTIONS {
            show(out, "AskStatus", GcsAskStatus::new(&system, a, c));
            show(
                out,
                "CombatAskForHelp",
                GcsCombatAskForHelp::new(&system, a, c),
            );
            show(out, "CombatEngaging", GcsCombatEngaging::new(&system, a, c));
            show(
                out,
                "CombatOfferHelp",
                GcsCombatOfferHelp::new(&system, a, c),
            );
            for r#type in [
                TerminalType::Berth,
                TerminalType::MoorLarge,
                TerminalType::Ring,
            ] {
                show(
                    out,
                    &format!("DockCleared{}", r#type as i32),
                    GcsDockCleared::new(&system, a, c, r#type),
                );
                show(
                    out,
                    &format!("DockLaunch{}", r#type as i32),
                    GcsDockLaunch::new(&system, a, c, r#type),
                );
                show(
                    out,
                    &format!("DockRequest{}", r#type as i32),
                    GcsDockRequest::new(&system, a, c, r#type),
                );
            }
            show(out, "DockHailAnswer", GcsDockHailAnswer::new(&system, a, c));
            show(
                out,
                "DockHailReceived",
                GcsDockHailReceived::new(&system, a, c),
            );
            show(out, "ThisIs", GcsThisIs::new(&system, a, c));
            show(out, "WaypointQuery", GcsWaypointQuery::new(&system, a, c));
            show(out, "ScanAnnounce", GcsScanAnnounce::new(&system, a, c));
        }
    }
    let player = GcsPlayerLineBase::new_rc(Some(&system));
    let base = player.gcs_line_base();
    base.sender.set(id(&world, 2));
    base.receiver.set(id(&world, 3));
    base.voice.set(world.voices[0]);
    base.text_id.set(StringId(19002));
    base.sender_name_id.set(StringId(5));
    base.lines
        .borrow_mut()
        .push(GameApi::get_nickname_id(Some("gcs_misc_ack_01-")));
    base.lines.borrow_mut().push(7);
    player.clients.borrow_mut().push(ClientId::new(1));
    player.clients.borrow_mut().push(ClientId::new(5));
    let clients = |line: &Rc<dyn GcsPlayerLine>| {
        line.gcs_player_line_base()
            .clients
            .borrow()
            .iter()
            .map(|client| client.value.to_string())
            .collect::<Vec<_>>()
            .join(",")
    };
    let player_line: Rc<dyn GcsPlayerLine> = player.clone();
    l(
        out,
        &format!(
            "player {} clients {}",
            s(&player.gcs_line_rc()),
            clients(&player_line)
        ),
    );
    let copy = GcsPlayerLine::clone(&*player);
    l(
        out,
        &format!("copy {} clients {}", s(&copy.gcs_line_rc()), clients(&copy)),
    );
    let cloned = player.clone_line();
    let cloned_any: &dyn Any = &*cloned;
    l(
        out,
        &format!(
            "cloned {} {}",
            type_name(cloned_any),
            s(&cloned.gcs_line_rc())
        ),
    );
    copy.copy_from(&copy);
    l(
        out,
        &format!(
            "self {} clients {}",
            s(&copy.gcs_line_rc()),
            copy.gcs_player_line_base().clients.borrow().len()
        ),
    );
    let done = CommCompleteMessage::new();
    done.receiver.set(id(&world, 3));
    done.sender.set(id(&world, 2));
    done.line.set(7);
    done.system.set(system.get_id());
    l(out, &format!("done {}", b(player.is_done(&done))));
    player.send();
    l(out, &format!("sent {}", s(&player.gcs_line_rc())));
    l(out, &format!("probe {}", p()));
}

const COMBAT_KINDS: [GcsEventKind; 11] = [
    GcsEventKind::Damage,
    GcsEventKind::Kill,
    GcsEventKind::Insights,
    GcsEventKind::Engage,
    GcsEventKind::AllClear,
    GcsEventKind::NoEngagement,
    GcsEventKind::Help,
    GcsEventKind::CombatDrift,
    GcsEventKind::Flight,
    GcsEventKind::FriendlyFire,
    GcsEventKind::NewLeader,
];

fn combat(out: &mut String) {
    let world = world(out, false);
    let system = world.system.clone();
    GameRandom::seed(4242);
    for kind in COMBAT_KINDS {
        if !FACTIONS && (kind == GcsEventKind::Help || kind == GcsEventKind::Engage) {
            continue;
        }
        for (a, c) in pairs(&world) {
            for (round, &reason) in REASONS[..3].iter().enumerate() {
                let event = GcsCombatEvent::new(Some(&system), kind);
                event.base.sender.set(a);
                event.base.receiver.set(c);
                event.health.set(0.25 * round as f32);
                event.combat_state.set(if round == 1 {
                    CombatState::TooHostile
                } else {
                    CombatState::NoTarget
                });
                event.flee_reason.set(reason);
                let sequence: Rc<dyn GcsSequence> = GcsCombatSequence::new(&event);
                l(
                    out,
                    &format!(
                        "combat {} {} {} {} {}",
                        kind as i32,
                        a.value,
                        c.value,
                        round,
                        q(&sequence)
                    ),
                );
                sequence.delete();
            }
        }
    }
    l(out, &format!("probe {}", p()));
}

const RESPONSES: [DockHostResponse; 6] = [
    DockHostResponse::Hostile,
    DockHostResponse::AccessDenied,
    DockHostResponse::DockDenied,
    DockHostResponse::DockInUse,
    DockHostResponse::ProceedDock,
    DockHostResponse::Dock,
];

fn dock(out: &mut String) {
    let world = world(out, false);
    let system = world.system.clone();
    GameRandom::seed(99);
    let targets = if FACTIONS {
        vec![
            world.station,
            world.planet,
            world.ring,
            world.gate,
            id(&world, 0),
        ]
    } else {
        vec![world.ring, world.gate]
    };
    for target in targets {
        for ship in [0, 1, 2, 3, 5, 7, 9] {
            for response in RESPONSES {
                for cleared in [false, true] {
                    let event = GcsDockEvent::new_target_ship_response(
                        Some(&system),
                        target,
                        id(&world, ship),
                        response,
                    );
                    event.cleared.set(cleared);
                    event.dock_index.set(if cleared { 4 } else { 22 });
                    event.dock_type.set(if cleared {
                        TerminalType::Berth
                    } else {
                        TerminalType::MoorMedium
                    });
                    let sequence: Rc<dyn GcsSequence> = GcsDockSequence::new(&event);
                    l(
                        out,
                        &format!(
                            "dock {} {} {} {} {}",
                            target.value,
                            id(&world, ship).value,
                            response.0,
                            b(cleared),
                            q(&sequence)
                        ),
                    );
                    sequence.delete();
                }
            }
        }
    }
    if FACTIONS {
        for station in [world.station, world.planet, id(&world, 0), ObjectId::none()] {
            for ship in [0, 1, 2, 3, 5, 7, 9] {
                let hail = GcsStationHailEvent::new(Some(&system));
                hail.base.sender.set(station);
                hail.base.receiver.set(id(&world, ship));
                let hail: Rc<dyn GcsCommEvent> = hail;
                let sequence: Rc<dyn GcsSequence> = GcsDockHailSequence::new(&hail);
                l(
                    out,
                    &format!(
                        "hail {} {} {}",
                        station.value,
                        id(&world, ship).value,
                        q(&sequence)
                    ),
                );
                sequence.delete();

                let launch = GcsLaunchEvent::new(Some(&system));
                launch.base.sender.set(station);
                launch.base.receiver.set(id(&world, ship));
                launch.dock_type.set(TerminalType::Ring);
                let launched: Rc<dyn GcsSequence> = GcsLaunchSequence::new(&launch);
                l(
                    out,
                    &format!(
                        "launch {} {} {}",
                        station.value,
                        id(&world, ship).value,
                        q(&launched)
                    ),
                );
                launched.delete();
            }
        }
    }
    l(out, &format!("probe {}", p()));
}

const SCAN_KINDS: [GcsEventKind; 8] = [
    GcsEventKind::ScanAnnounced,
    GcsEventKind::ScanNothingFound,
    GcsEventKind::ScanCargoFound,
    GcsEventKind::ScanCargoDropped,
    GcsEventKind::ScanRefused,
    GcsEventKind::ScanAngry,
    GcsEventKind::ScanSilent,
    GcsEventKind::ScanCargoLost,
];

fn scan_talk(out: &mut String) {
    let world = world(out, false);
    let system = world.system.clone();
    GameRandom::seed(1001);
    for kind in SCAN_KINDS {
        if !FACTIONS && kind == GcsEventKind::ScanAnnounced {
            continue;
        }
        for (a, c) in pairs(&world) {
            let event =
                GcsScanEvent::new_target_loot_taker(Some(&system), kind, a, c, id(&world, 6));
            let sequence: Rc<dyn GcsSequence> = GcsScanSequence::new(&event);
            l(
                out,
                &format!(
                    "scan {} {} {} {}",
                    kind as i32,
                    a.value,
                    c.value,
                    q(&sequence)
                ),
            );
            sequence.delete();
        }
    }
    let empty = GcsScanEvent::new(None, GcsEventKind::ScanSilent, id(&world, 0));
    let none: Rc<dyn GcsSequence> = GcsScanSequence::new(&empty);
    l(out, &format!("scan-nosystem {}", q(&none)));
    for ship in &world.ships {
        for topic in [
            GcsChatterTopic::SmallTalk,
            GcsChatterTopic::WingStatus,
            GcsChatterTopic::Rumor,
        ] {
            let event = GcsChatterEvent::new(Some(&system), ship.clone());
            event.topic.set(topic);
            let sequence: Rc<dyn GcsSequence> = GcsTalkSequence::new(&event);
            l(
                out,
                &format!(
                    "talk {} {} {}",
                    ship.get_id().value,
                    topic as i32,
                    q(&sequence)
                ),
            );
            sequence.delete();
        }
    }
    l(out, &format!("probe {}", p()));
}

fn settings(out: &mut String) {
    let world = world(out, false);
    let system = world.system.clone();
    let module = ContentModule::current();
    GameRandom::seed(555);
    l(out, &format!("disabled {}", b(GcsSettings::is_disabled())));
    GcsSettings::set_disabled(true);
    l(
        out,
        &format!(
            "disabled {} send {}",
            b(GcsSettings::is_disabled()),
            b(GcsSettings::can_send_line(
                GcsEventKind::Damage,
                Some(&system),
                id(&world, 0),
                id(&world, 1)
            ))
        ),
    );
    GcsSettings::set_disabled(false);
    GcsSettings::set_default_interval(12.0);
    GcsSettings::set_interval(GcsEventKind::Damage, 4.0);
    GcsSettings::set_interval(GcsEventKind::Damage, 99.0);
    GcsSettings::set_chance(GcsEventKind::Damage, 0.5);
    GcsSettings::set_interval(GcsEventKind::Kill, 0.0);
    GcsSettings::set_chance(GcsEventKind::Kill, 0.4);
    GcsSettings::set_interval(GcsEventKind::Chatter, -1.0);
    GcsSettings::set_interval(GcsEventKind::Docking, 10.0);
    GcsSettings::add_sender_kind(GcsEventKind::Kill);
    GcsSettings::add_receiver_kind(GcsEventKind::Engage);
    let kinds = [
        GcsEventKind::Damage,
        GcsEventKind::Kill,
        GcsEventKind::Engage,
        GcsEventKind::Chatter,
        GcsEventKind::Docking,
        GcsEventKind::StationHail,
        GcsEventKind::Launch,
    ];
    for kind in kinds {
        l(
            out,
            &format!(
                "kind {} interval {} chance {}",
                kind as i32,
                f(GcsSettings::get_interval(kind)),
                f(GcsSettings::get_chance(kind))
            ),
        );
    }
    let pairs = pairs(&world);
    for step in 0..24 {
        module.game_time.set(100.0 + 1.75 * step as f64);
        let mut results = String::new();
        for kind in kinds {
            results.push(' ');
            for &(a, c) in &pairs {
                let send = GcsSettings::can_send_line(kind, Some(&system), a, c);
                results.push(if send { '1' } else { '0' });
                if send && (step + kind as i32) % 3 == 0 {
                    GcsSettings::add_history(kind, a, c);
                }
            }
        }
        l(out, &format!("step {step}{results}"));
    }
    for kind in kinds {
        let history = GcsSettings::get_history(kind);
        let entries: Vec<String> = history
            .iter()
            .map(|entry| format!("{}{}", f(entry.time.get()), v(entry.position.get())))
            .collect();
        l(
            out,
            &format!(
                "history {} {} {}",
                kind as i32,
                history.len(),
                entries.join(" ")
            ),
        );
    }
    module.game_time.set(0.0);
    l(out, &format!("probe {}", p()));
}

fn message<T: ControllerMessage>(message: Rc<T>) -> Rc<dyn ControllerMessage> {
    message
}

fn handlers(out: &mut String) {
    let world = world(out, false);
    let system = world.system.clone();
    let module = ContentModule::current();
    let manager = module.gcs_manager.clone();
    GameRandom::seed(8080);
    let combat = GcsHandlers::require(GcsHandlerKind::Combat);
    let phantom = (GcsHandlers::require(GcsHandlerKind::Phantom) as Rc<dyn Any>)
        .downcast::<GcsPhantomHandler>()
        .unwrap_or_else(|_| panic!("not a phantom handler"));
    let chatter = GcsHandlers::require(GcsHandlerKind::Chatter);
    let same = GcsHandlers::get_handler(GcsHandlerKind::Combat)
        .is_some_and(|other| Rc::ptr_eq(&other, &combat));
    let combat_any: &dyn Any = &*combat;
    let phantom_any: &dyn Any = &*phantom;
    let chatter_any: &dyn Any = &*chatter;
    l(
        out,
        &format!(
            "handlers same {} {} {} {}",
            b(same),
            type_name(combat_any),
            type_name(phantom_any),
            type_name(chatter_any)
        ),
    );

    let system_id = system.get_id();
    phantom.handle(&message(Rc::new_cyclic(|this| SystemLoadedMessage {
        this: this.clone(),
        base: ControllerMessageBase::new(),
        system: system_id,
    })));
    let phantoms = |phantom: &GcsPhantomHandler| {
        phantom
            .phantoms
            .borrow()
            .iter()
            .map(|(system, stations)| {
                format!(
                    "{}:{}",
                    system.value,
                    stations
                        .iter()
                        .map(|(_, id)| id.value.to_string())
                        .collect::<Vec<_>>()
                        .join(",")
                )
            })
            .collect::<Vec<_>>()
            .join(" ")
    };
    l(out, &format!("phantoms {}", phantoms(&phantom)));
    let stations = phantom
        .phantoms
        .borrow()
        .get(&system_id)
        .cloned()
        .unwrap_or_default();
    for (listener, station) in stations.iter().take(3) {
        for ship in [2, 0, 3, 7, 2] {
            let before = manager.sequences.borrow().len();
            phantom.handle(&message(PhantomEnterMessage::new(
                id(&world, ship),
                listener.clone(),
                system_id,
            )));
            let after = manager.sequences.borrow().len();
            l(
                out,
                &format!(
                    "enter {} {} pending {} sequences {}->{}",
                    station.value,
                    id(&world, ship).value,
                    phantom.pending.borrow().len(),
                    before,
                    after
                ),
            );
            let sequences = manager.sequences.borrow().clone();
            for sequence in sequences.iter().skip(before) {
                let any: &dyn Any = &**sequence;
                l(out, &format!("  {} {}", type_name(any), q(sequence)));
            }
        }
    }
    phantom.add_pending_hail(id(&world, 0), None, 30);
    l(
        out,
        &format!(
            "pending {} {} {}",
            b(phantom.is_pending(id(&world, 0), None)),
            b(phantom.is_pending(id(&world, 1), None)),
            phantom.pending.borrow().len()
        ),
    );
    for timer in [1, 2] {
        let expired = TimerExpiredMessage::new();
        expired.id.set(timer);
        phantom.handle(&message(expired));
    }
    l(
        out,
        &format!(
            "pending {} {}",
            b(phantom.is_pending(id(&world, 0), None)),
            phantom.pending.borrow().len()
        ),
    );
    phantom.handle(&message(Rc::new_cyclic(|this| SystemUnloadedMessage {
        this: this.clone(),
        base: ControllerMessageBase::new(),
        system: system_id,
    })));
    let counts: Vec<String> = phantom
        .phantoms
        .borrow()
        .iter()
        .map(|(system, stations)| format!("{}:{}", system.value, stations.len()))
        .collect();
    l(out, &format!("phantoms {}", counts.join(" ")));
    phantom.remove_phantoms(SystemId::none());
    l(
        out,
        &format!("phantoms {}", phantom.phantoms.borrow().len()),
    );
    chatter.handle(&message(HeartbeatMessage::new()));

    GcsSettings::set_interval(GcsEventKind::Damage, 4.0);
    GcsSettings::set_interval(GcsEventKind::Kill, 0.0);
    let mut messages: Vec<NamedMessage> = Vec::new();
    for (a, c) in pairs(&world) {
        for cause in [DamageCause::Gun, DamageCause::Collision] {
            let damage = DamageMessage::new();
            damage.object.set(c);
            damage.system.set(system_id);
            damage.inflictor.set(a);
            damage.cause.set(cause);
            damage.damage.set(10.0);
            messages.push(("DamageMessage", message(damage), None));
        }
        let fuse = DeathFuseMessage::new();
        fuse.system.set(system_id);
        fuse.object.set(c);
        messages.push(("DeathFuseMessage", message(fuse.clone()), Some(fuse)));
        let destroyed = ObjectDestroyedMessage::new();
        destroyed.system.set(system_id);
        destroyed.object.set(c);
        destroyed.killer.set(a);
        destroyed.r#type.set(DestroyType::Fuse);
        messages.push(("ObjectDestroyedMessage", message(destroyed), None));
        let drift = CombatDriftMessage::new();
        drift.base.ship.set(a);
        drift.base.system.set(system_id);
        messages.push(("CombatDriftMessage", message(drift), None));
        for state in [CombatState::NoTarget, CombatState::TooHostile] {
            let combat_state = CombatStateMessage::new();
            combat_state.r#type.set(state);
            combat_state.sender.set(a);
            combat_state.receiver.set(c);
            combat_state.system.set(system_id);
            messages.push(("CombatStateMessage", message(combat_state), None));
        }
        let insights = InsightsMessage::new();
        insights.base.ship.set(a);
        insights.base.object.set(c);
        insights.base.system.set(system_id);
        messages.push(("InsightsMessage", message(insights), None));
        let flee = FleeMessage::new();
        flee.ship.set(a);
        flee.reason.set(ShipAiIContentCallbackFleeReason::Damaged);
        flee.system.set(system_id);
        messages.push(("FleeMessage", message(flee), None));
        let anger = AngerMessage::new();
        anger.hostile.set(false);
        anger.player_ship.set(a);
        anger.object.set(c);
        anger.system.set(system_id);
        messages.push(("AngerMessage", message(anger), None));
        if FACTIONS {
            let attack = CombatStateMessage::new();
            attack.r#type.set(CombatState::Attacking);
            attack.sender.set(a);
            attack.receiver.set(c);
            attack.system.set(system_id);
            messages.push(("CombatStateMessage", message(attack), None));
            let help = HelpMessage::new();
            help.base.ship.set(a);
            help.base.object.set(c);
            help.base.system.set(system_id);
            messages.push(("HelpMessage", message(help), None));
        }
    }
    for (first, second) in [(2, 3), (7, 8), (9, 10)] {
        let ships = vec![world.ships[first].clone(), world.ships[second].clone()];
        messages.push((
            "NewLeaderMessage",
            message(Rc::new_cyclic(|this| NewLeaderMessage {
                this: this.clone(),
                base: ControllerMessageBase::new(),
                ships,
            })),
            None,
        ));
    }
    for (index, (name, sent, fuse)) in messages.iter().enumerate() {
        module.game_time.set(500.0 + 0.5 * index as f64);
        let before = manager.sequences.borrow().len();
        combat.handle(sent);
        let fuse = fuse.as_ref().map_or(String::new(), |fuse| {
            format!(" fuse {}", f(fuse.time.get()))
        });
        let after = manager.sequences.borrow().len();
        l(
            out,
            &format!("message {index} {name} sequences {before}->{after}{fuse}"),
        );
        let sequences = manager.sequences.borrow().clone();
        for sequence in sequences.iter().skip(before) {
            let any: &dyn Any = &**sequence;
            l(out, &format!("  {} {}", type_name(any), q(sequence)));
        }
    }
    let list = GcsHandlerList::new();
    list.add(GcsHandlerKind::Combat);
    list.add(GcsHandlerKind::Phantom);
    let listed = manager.sequences.borrow().len();
    let hail = HailMessage::new();
    hail.ship.set(id(&world, 2));
    hail.target.set(id(&world, 3));
    hail.system.set(system_id);
    list.receive(&message(hail));
    let drift = CombatDriftMessage::new();
    drift.base.ship.set(id(&world, 9));
    drift.base.system.set(system_id);
    list.receive(&message(drift));
    let expired = TimerExpiredMessage::new();
    expired.id.set(1);
    list.receive(&message(expired));
    l(
        out,
        &format!(
            "list {} sequences {}->{} pending {}",
            list.handlers.borrow().len(),
            listed,
            manager.sequences.borrow().len(),
            phantom.pending.borrow().len()
        ),
    );
    let sequences = manager.sequences.borrow().clone();
    for sequence in sequences {
        sequence.delete();
    }
    manager.sequences.borrow_mut().clear();
    manager.records.borrow_mut().clear();
    module.game_time.set(0.0);
    l(out, &format!("probe {}", p()));
}

fn manager(out: &mut String) {
    let world = world(out, false);
    let system = world.system.clone();
    let module = ContentModule::current();
    let manager = module.gcs_manager.clone();
    GameRandom::seed(1234567);
    module.game_time.set(1000.0);
    let mut events: Vec<(&str, Rc<dyn GcsEvent>)> = Vec::new();
    for (a, c) in pairs(&world) {
        for kind in [
            GcsEventKind::Kill,
            GcsEventKind::Damage,
            GcsEventKind::CombatDrift,
            GcsEventKind::Flight,
            GcsEventKind::FriendlyFire,
            GcsEventKind::NoEngagement,
            GcsEventKind::AllClear,
        ] {
            let event = GcsCombatEvent::new(Some(&system), kind);
            event.base.sender.set(a);
            event.base.receiver.set(c);
            event.health.set(0.3);
            event.combat_state.set(CombatState::TooHostile);
            events.push(("GcsCombatEvent", event));
        }
        events.push((
            "GcsScanEvent",
            GcsScanEvent::new_target_loot_taker(
                Some(&system),
                GcsEventKind::ScanCargoDropped,
                a,
                c,
                id(&world, 1),
            ),
        ));
        events.push((
            "GcsScanEvent",
            GcsScanEvent::new_target_loot_taker(
                Some(&system),
                GcsEventKind::ScanRefused,
                a,
                c,
                id(&world, 1),
            ),
        ));
        events.push((
            "GcsDockEvent",
            GcsDockEvent::new_target_ship_response(
                Some(&system),
                world.ring,
                a,
                DockHostResponse::ProceedDock,
            ),
        ));
        events.push((
            "GcsDockEvent",
            GcsDockEvent::new_target_ship_response(
                Some(&system),
                world.gate,
                a,
                DockHostResponse::DockInUse,
            ),
        ));
        events.push((
            "GcsChatterEvent",
            GcsChatterEvent::new(Some(&system), world.ships[2].clone()),
        ));
    }
    for (index, (name, event)) in events.iter().enumerate() {
        let result = manager.handle(event);
        l(
            out,
            &format!(
                "event {} {} {} result {} sequences {} records {}",
                index,
                name,
                event.get_event_type() as i32,
                f(result),
                manager.sequences.borrow().len(),
                manager.records.borrow().len()
            ),
        );
    }
    let records = manager.records.borrow().clone();
    for record in records {
        l(
            out,
            &format!(
                "record {} {} {} {} {} {}",
                record.system.value,
                record.sender.value,
                record.receiver.value,
                record.line,
                f(record.duration),
                f(record.elapsed.get())
            ),
        );
    }
    let mut tick = 0;
    while tick < 40
        && (!manager.records.borrow().is_empty() || !manager.sequences.borrow().is_empty())
    {
        let mut ended = Vec::new();
        let records = manager.records.borrow().clone();
        for record in records {
            if record.elapsed.get() + 0.75 >= record.duration {
                let done = CommCompleteMessage::new();
                done.receiver.set(record.receiver);
                done.sender.set(record.sender);
                done.line.set(record.line);
                done.system.set(record.system);
                ended.push(done);
            }
        }
        manager.update(0.75);
        for done in &ended {
            manager.comm_done(done);
        }
        let stray = CommCompleteMessage::new();
        stray.receiver.set(id(&world, 3));
        stray.sender.set(id(&world, 4));
        stray.line.set(1);
        stray.system.set(system.get_id());
        manager.comm_done(&stray);
        let mut states = String::new();
        let sequences = manager.sequences.borrow().clone();
        for sequence in &sequences {
            states.push_str(&format!(
                " {}{}",
                sequence.gcs_sequence_base().lines.borrow().len(),
                if sequence.is_done() { "d" } else { "" }
            ));
        }
        l(
            out,
            &format!(
                "tick {} ended {} records {} sequences {}:{}",
                tick,
                ended.len(),
                manager.records.borrow().len(),
                sequences.len(),
                states
            ),
        );
        tick += 1;
    }
    let sequences = manager.sequences.borrow().clone();
    for sequence in sequences {
        sequence.delete();
    }
    manager.sequences.borrow_mut().clear();
    manager.records.borrow_mut().clear();
    module.game_time.set(0.0);
    l(out, &format!("probe {}", p()));
}
