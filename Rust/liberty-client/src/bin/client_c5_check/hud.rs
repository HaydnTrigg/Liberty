use crate::Setup;
use crate::more::dump_messages;
use crate::scenarios::{STEP, beam, common, enter, ids, player_ship};
use crate::window_dump;
use crate::world::{
    append, b, client, create_ship, dump_sent, f, fnv, line, make_vibe, seed, start_game, t,
    take_output, v,
};
use liberty_client::ClientConfig;
use liberty_client::PerformanceOptions;
use liberty_client::common::*;
use liberty_client::flight::*;
use liberty_client::interface::*;
use liberty_client::screens::{
    Chat, MissionObjective, MissionObjectives, NeuroNet, Player, ToolTip,
};
use liberty_client::test::TestDriver;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::{Quaternion, Vector};
use liberty_files::DataFolder;
use liberty_files::file_systems::FileSystem;
use liberty_game::common::ai::{BehaviorType, DockingPortKind};
use liberty_game::common::*;
use liberty_game::content::MissionKind;
use liberty_game::server::space::*;
use liberty_game::server::*;
use liberty_graphics::{BuffersInfo, ColorDepth, DrawTrace};
use liberty_platform::WindowMessage;
use liberty_platform::interop::Point;
use liberty_platform::interop::Rect;
use liberty_platform::interop::gdi;
use liberty_rendering::interop::RenderHost;
use std::any::Any;
use std::cell::RefCell;
use std::rc::Rc;

const LINES: [ObjectTextLines; 3] = [
    ObjectTextLines::Name,
    ObjectTextLines::Details,
    ObjectTextLines::Both,
];

fn number(text: &str) -> f32 {
    text.parse().expect("a number")
}

fn integer<T: std::str::FromStr>(text: &str) -> T {
    text.parse().ok().expect("an integer")
}

fn vector(a: &[&str], start: usize) -> Vector {
    Vector::new(number(a[start]), number(a[start + 1]), number(a[start + 2]))
}

fn hex(text: &str) -> u32 {
    u32::from_str_radix(text, 16).expect("a hexadecimal number")
}

fn named(name: &str) -> ObjectId {
    if name == "me" {
        player_ship().get_id()
    } else if let Some(id) = name.strip_prefix('#') {
        ObjectId::new(hex(id))
    } else {
        ObjectId::new(NicknameId::create(Some(name)))
    }
}

fn object(name: &str) -> Rc<dyn ClientGameObject> {
    ObjectDatabase::find_by_id(named(name), ObjectKind::Any)
        .unwrap_or_else(|| panic!("no object {name}"))
}

fn ship_of(name: &str) -> Rc<Ship> {
    object(name).require_client::<ClientShip>().common_ship()
}

fn equipment_id(name: &str) -> ArchetypeId {
    Archetype::get_equipment_id(IdString::new_name(Some(name)))
}

fn text_block(ids: u32) -> Rc<FormattedText> {
    let text = FormattedText::new();
    if ids != 0 {
        text.begin_mad_lib(StringId(ids));
    }
    text
}

pub fn run(setup: &Setup, scenario: &str, out: &mut String) {
    let result = std::panic::catch_unwind(std::panic::AssertUnwindSafe(|| {
        start_game(setup);
        seed(1234);
        liberty_graphics::testing::set_vertex_trace(true);
        TestDriver::set_gun_aim(Some(Vector::new(0.0, 0.0, 0.0)));
        HudCameraBase::set_visit_timer(-1.0e9);
        let size = std::env::var("C5_SIZE").unwrap_or_else(|_| "1024x768".to_string());
        let (width, height) = size.split_once('x').expect("a size");
        std::env::set_current_dir(&setup.exe).expect("cannot enter the exe folder");
        start_interface(setup, integer(width), integer(height));
        let folder = std::env::var("C5_SCENARIOS").expect("C5_SCENARIOS is set");
        let commands =
            FileSystem::read_all_bytes(&FileSystem::join(&folder, &format!("{scenario}.txt")))
                .expect("the scenario");
        for text in String::from_utf8(commands).expect("text").lines() {
            if text.is_empty() || text.starts_with(';') {
                continue;
            }
            line(&format!("> {text}"));
            let words: Vec<&str> = text.split(' ').collect();
            command(setup, scenario, words[0], &words[1..]);
        }
        dump_sent();
    }));
    out.push_str(&take_output());
    if result.is_err() {
        FileSystem::write_all_bytes(&setup.path(&format!("{scenario}.txt")), out.as_bytes())
            .expect("cannot write the dump");
        std::process::exit(1);
    }
}

fn start_interface(setup: &Setup, width: i32, height: i32) {
    let requested = BuffersInfo {
        width: width as u32,
        height: height as u32,
        color_depth: ColorDepth::Bits32,
        depth_bits: 24,
        stencil_bits: 8,
        presentation_interval: 0,
        buffer_count: 2,
        flip: true,
        ..Default::default()
    };
    assert!(
        RenderHost::pipeline().borrow_mut().create_buffers(
            0,
            &requested,
            &mut BuffersInfo::default()
        ),
        "the buffers are made"
    );
    DisplayManager::set_screen_width(width);
    DisplayManager::set_screen_height(height);
    let config = ClientConfig::current();
    config.display.width.set(width as u32);
    config.display.height.set(height as u32);
    config.debug_option_values.borrow_mut().fill(1);
    gdi::set_font_folder(&DataFolder::path("FONTS"));
    for file in setup.values("fonts") {
        Font::read_file(Some(&file));
    }
    for file in setup.values("rich_fonts") {
        RichText::load_fonts(Some(&file));
    }
    RichText::add_text_module("Text\\Resources.txt");
    Chat::register_styles();
    WindowManager::initialize(width, height);
    InterfaceSound::startup();
    RichTextLayout::initialize(height);
    RichTextLayout::reinitialize_fonts();
    GdiTextContext::set_image_root("..\\DATA".to_string());
    Hud::set_file(Some(&DataFolder::path(&setup.values("HUD")[0])));
    Mouse::set_is_enabled(true);
}

fn put_mouse(x: f32, y: f32) {
    Mouse::set_position(Point {
        x: (x + 0.5).floor() as i32,
        y: (y + 0.5).floor() as i32,
    });
}

fn mouse_text() -> String {
    format!("{} {}", Mouse::position().x, Mouse::position().y)
}

fn attached(name: &str, types: EquipType) -> Vec<Rc<dyn Equip>> {
    common(&object(name))
        .equipped_object_base()
        .equip_manager
        .equipment(types, false)
        .collect()
}

fn own_scanner() -> Option<Rc<ScannerEquip>> {
    ScannerEquip::cast(
        player_ship()
            .common_ship()
            .equipped_object_base()
            .equip_manager
            .find_first(EquipType::Scanner)
            .as_ref(),
    )
}

fn command(setup: &Setup, scenario: &str, command: &str, a: &[&str]) {
    let me = || player_ship();
    let own_client = Player::client_id();
    match command {
        "enter" => {
            enter(setup, a[0], vector(a, 1));
            Space::instance().active.set(true);
            StarEffects::load_shapes();
            Hud::load();
            HudCameraBase::set_visit_timer(0.0);
            TestDriver::set_gun_aim(None);
        }
        "view" => Space::set_view(a[0]),
        "unload" => Hud::unload(),
        "mode" => GameMode::set_multiplayer(a[0] == "multi"),
        "option" => {
            ClientConfig::current().debug_option_values.borrow_mut()[integer::<usize>(a[0])] =
                integer(a[1])
        }
        "perf" => PerformanceOptions::require_callback(a[0])
            .performance_options_callback_class_base()
            .applied
            .set(number(a[1])),
        "enum" => PerformanceOptions::with_enum_values(|values| {
            values.borrow_mut()[integer::<usize>(a[0])] = number(a[1])
        }),
        "ship" => create_ship(
            hex(a[0]),
            a[1],
            a[2],
            a[3],
            me().get_position() + vector(a, 4),
            number(a[7]),
        ),
        "place" => beam(&object(a[0]), vector(a, 1), number(a[4])),
        "near" => beam(
            &object(a[0]),
            object(a[1]).get_position() + vector(a, 2),
            number(a[5]),
        ),
        "look" => {
            let common = object(a[0]).required_common_object();
            common.beam_object(
                common.get_position(),
                OrientationMatrices::look_at(common.get_transform(), object(a[1]).get_position()),
                false,
            );
        }
        "human" => {
            let ship = ship_of(a[0]);
            ship.set_owner_player(ClientId::new(integer(a[1])));
            ship.player.set(true);
            ship.player_group_id.set(integer(a[2]));
            ReputationVibe::set_name(
                ship.get_vibe(),
                &FormattedText::new(),
                &FormattedText::new(),
                Some(a[3]),
            );
        }
        "pilot" => ReputationVibe::set_name(
            ship_of(a[0]).get_vibe(),
            &text_block(integer(a[1])),
            &text_block(integer(a[2])),
            None,
        ),
        "faction" => {
            make_vibe(ship_of(a[0]).get_vibe(), a[1]);
        }
        "attitude" => {
            ReputationVibe::set_attitude_towards_player(ship_of(a[0]).get_vibe(), number(a[1]))
        }
        "target" => me().target_object(
            Some(&object(a[0]).space_object_rc()),
            a.get(1).map_or(SubObjectIds::NONE, |part| integer(part)),
        ),
        "untarget" => {
            me().set_target(None, SubObjectIds::NONE, own_client);
        }
        "aims" => {
            object(a[0]).set_target(
                a.get(1).map(|name| object(name).space_object_rc()).as_ref(),
                SubObjectIds::NONE,
                own_client,
            );
        }
        "listed" => object(a[0])
            .require_client_simple()
            .client_simple_base()
            .listed
            .set(a[1] == "1"),
        "visit" => Player::set_visited_state(named(a[0]).value, VisitState(integer(a[1])), false),
        "visit-all" => {
            for solar in crate::world::each_object(ObjectKind::Solar) {
                Player::set_visited_state(solar.get_id().value, VisitState::Seen, false);
            }
        }
        "watch" => NeuroNet::watch(Some(&object(a[0]).require_client_simple())),
        "unwatch" => NeuroNet::unwatch(Some(&object(a[0]).require_client_simple())),
        "mouse" => {
            Mouse::set_position(Point {
                x: (number(a[0]) * DisplayManager::screen_width() as f32) as i32,
                y: (number(a[1]) * DisplayManager::screen_height() as f32) as i32,
            });
            send_event(UserCommand::Move, true, false);
        }
        "over" => {
            let control = hud_control(a[0]).unwrap_or_else(|| panic!("no control {}", a[0]));
            let mut at = control.mouse_area_transform().translation;
            let any: Rc<dyn Any> = control.clone();
            if let Ok(text) = any.downcast::<TextControlBase>() {
                let mut half = Vector::default();
                text.get_half_size(&mut half);
                at = control.get_position() + Vector::new(half.x, -half.y, 0.0);
            }
            let (mut x, mut y, mut depth) = (0.0, 0.0, 0.0);
            WindowManager::camera().point_to_screen(&mut x, &mut y, &mut depth, at);
            put_mouse(x, y);
            line(&format!("mouse {}", mouse_text()));
            send_event(UserCommand::Move, true, false);
        }
        "over-object" => {
            let mut screen = Vector::default();
            let visible = EngineCameraBase::current_engine_camera()
                .expect("a camera")
                .vector_to_screen(&mut screen, object(a[0]).get_position());
            put_mouse(screen.x, screen.y);
            line(&format!("mouse {} {}", b(visible), mouse_text()));
            send_event(UserCommand::Move, true, false);
        }
        "over-mark" => {
            let screen = HudTargetableObjects::required().lead_marks.borrow()
                [integer::<usize>(a[0])]
            .screen_position
            .get();
            put_mouse(screen.x, screen.y);
            line(&format!("mouse {}", mouse_text()));
            send_event(UserCommand::Move, true, false);
        }
        "over-edge" => {
            let places = HudTargetableObjects::required();
            let (world, reach_x, reach_y) = match a[0] {
                "waypoint" => (
                    places.waypoint_place.world_position.get(),
                    HudTargetableObjects::EDGE_ARROW_REACH,
                    HudTargetableObjects::EDGE_ARROW_REACH,
                ),
                "objective" => (
                    places.objective_place.world_position.get(),
                    HudTargetableObjects::EDGE_ARROW_REACH,
                    HudTargetableObjects::EDGE_ARROW_REACH,
                ),
                name => (
                    object(name).get_center_of_mass(),
                    HudTargetableObjects::OBJECT_ARROW_REACH_X,
                    HudTargetableObjects::OBJECT_ARROW_REACH_Y,
                ),
            };
            let camera = EngineCameraBase::current_engine_camera().expect("a camera")
                as Rc<dyn IRenderCamera>;
            let edge = HudTargetableObjects::edge_point(
                HudTargetableObjects::camera_transform(&camera).inverse_rotate_translate(world),
                HudTargetableObjects::ARROW_DEPTH,
                reach_x,
                reach_y,
            );
            let (mut x, mut y, mut depth) = (0.0, 0.0, 0.0);
            WindowManager::camera().point_to_screen(&mut x, &mut y, &mut depth, edge);
            put_mouse(x, y);
            line(&format!("mouse {}", mouse_text()));
            send_event(UserCommand::Move, true, false);
        }
        "right" => {
            Mouse::set_right_down(a[0] == "1");
            line(&format!(
                "fire {}",
                b(KeyMap::is_command_key_down(UserCommand::FireWeapons))
            ));
        }
        "turret" => {
            HudStatus::required().turret_view.set(a[0] == "1");
            HudStatus::required().show_mode_texts();
        }
        "rear" => {
            HudStatus::required().rear_view.set(a[0] == "1");
            HudStatus::required().show_mode_texts();
        }
        "exclusion" => me()
            .common_ship()
            .equipped_object_base()
            .control_exclusion
            .set(ControlExclusion::new(false, false, a[0] == "1")),
        "keymap" => KeyMap::activate_map(Some(a[0])),
        "left" => Mouse::set_left_down(a[0] == "1"),
        "wheel" => Mouse::set_wheel(integer(a[0])),
        "left-message" => Hud::window_message(WindowMessage::LeftButtonDown),
        "event" => send_event(
            UserCommand(integer(a[0])),
            a.get(1).is_none_or(|down| *down == "1"),
            false,
        ),
        "click" => {
            send_event(UserCommand::Button0, true, false);
            send_event(UserCommand::Button0, false, false);
        }
        "double" => send_event(UserCommand::Button0, true, true),
        "tick" => {
            let step = a.get(1).map_or(STEP, |step| number(step));
            for _ in 0..integer::<i32>(a[0]) {
                frame(step);
                state();
            }
            trees();
        }
        "loot" => {
            let contents = equipment_id(a[1]);
            let item = CreateLootItem::new();
            item.id.set(ObjectId::new(hex(a[0])));
            item.contents_archetype_id.set(contents);
            item.contents_hit_points.set(
                Archetype::get_equipment(contents)
                    .expect("the contents")
                    .archetype_root_base()
                    .hit_points
                    .get(),
            );
            item.units.set(integer(a[2]));
            item.archetype_id.set(equipment_id("ammo_crate"));
            item.hit_points.set(500.0);
            item.position.set(me().get_position() + vector(a, 3));
            item.orientation.set(Quaternion::identity());
            let packet = CreateLootPacket::new();
            packet.owner_id.set(Player::ship_id());
            packet.kind.set(LootKind::Jettisoned);
            packet.count.set(1);
            packet.items.borrow_mut().push(item);
            client().send_create_loot(own_client, &packet);
        }
        "guided" => {
            let packet = CreateGuidedPacket::new();
            packet.id.set(ObjectId::new(hex(a[0])));
            packet.archetype_id.set(equipment_id(a[1]));
            packet.position.set(me().get_position() + vector(a, 4));
            packet.orientation.set(Quaternion::new(1.0, 0.0, 0.0, 0.0));
            packet.target_id.set(named(a[3]));
            packet.target_sub_object.set(SubObjectIds::ROOT);
            packet.owner_id.set(named(a[2]));
            packet
                .launcher_id
                .set(ids(&common(&object(a[2])), EquipType::Gun)[0]);
            client().send_create_guided(own_client, &packet);
        }
        "destroy" => {
            let packet = DestroyObjectPacket::new();
            packet.id.set(named(a[0]));
            packet.destruction.set(DestroyType::Vanish);
            client().send_destroy_object(own_client, &packet);
        }
        "health" => {
            let simple = object(a[0])
                .required_common_object()
                .as_simple_object()
                .expect("a simple object");
            simple.set_hit_points(simple.get_max_hit_points() * number(a[1]));
        }
        "part-health" => {
            for equipment in attached(a[0], EquipType::Attached) {
                if equipment.get_id() % 3 == 0 {
                    equipment.set_hit_points(equipment.get_max_hit_points() * number(a[1]));
                }
            }
            let groups = CollisionGroupTraverser::new();
            while let Some(group) = common(&object(a[0]))
                .equipped_object_base()
                .collision_group_manager
                .traverse(&groups)
            {
                group.set_hit_points(group.get_max_hit_points() * number(a[1]));
            }
        }
        "shield" => {
            for equipment in attached(a[0], EquipType::Shield) {
                equipment.set_hit_points(equipment.get_max_hit_points() * number(a[1]));
            }
        }
        "guns" => {
            for gun in ids(&common(&object("me")), EquipType::Gun) {
                me().toggle_item(gun, a[0] == "1", own_client);
            }
        }
        "waypoint" => Player::add_waypoint(
            vector(a, 1),
            Universe::get_system_id(Some(a[0])),
            a.get(4).map_or(ObjectId::none(), |name| named(name)),
        ),
        "waypoint-here" => Player::add_waypoint(
            me().get_position() + vector(a, 0),
            Player::system(),
            ObjectId::none(),
        ),
        "clear-waypoints" => Player::clear_waypoints(),
        "show-waypoint" => HudContactList::show_waypoint(integer(a[0])),
        "show-objective" => HudContactList::show_objective(integer(a[0])),
        "objective" => {
            let objectives = Player::with_mission_objectives_by_id(|missions| {
                missions
                    .borrow_mut()
                    .entry(1)
                    .or_insert_with(|| {
                        let objectives = MissionObjectives::new();
                        objectives.mission_type.set(MissionKind(1));
                        objectives
                    })
                    .clone()
            });
            let objective = MissionObjective::new();
            objective.state.set(ObjectiveState::from_number(1));
            objective.text.begin_mad_lib(StringId(1100));
            if a[0] == "object" {
                objective
                    .text
                    .append_reputation_instance(common(&object(a[1])).get_vibe());
            } else {
                let marker = FormattedTextNavigationMarker::new();
                marker.system.set(Universe::get_system_id(Some(a[0])));
                marker.ids_name.set(StringId::None);
                marker.position.set(me().get_position() + vector(a, 1));
                objective.text.append_navigation_marker(&marker);
            }
            objectives.objectives.borrow_mut().push(objective);
            HudContactList::set_objectives_changed(true);
        }
        "clear-objectives" => Player::clear_objectives(),
        "formation" => {
            Player::clear_formation();
            for member in a {
                Player::add_formation_ship(named(member));
            }
        }
        "follow" => {
            ship_of(a[0])
                .formation_leader
                .copy_from(Some(&object(a[1]).space_object_rc()));
            ship_of(a[1]).add_formation_follower(Some(&object(a[0]).space_object_rc()));
        }
        "group" => me().common_ship().player_group_id.set(integer(a[0])),
        "tradelane" => ship_of(a[0]).use_tradelane(a[1] == "1"),
        "cruise" => PlayerControls::set_cruise(a[0] == "1"),
        "cruise-time" => {
            let engine = EngineEquip::cast(
                me().common_ship()
                    .equipped_object_base()
                    .equip_manager
                    .find_first(EquipType::Engine)
                    .as_ref(),
            )
            .expect("an engine");
            engine.cruise_charge_time_elapsed.set(number(a[0]));
        }
        "throttle" => PlayerControls::set_throttle(number(a[0])),
        "port" => {
            let behavior = me().common_ship().required_behavior_interface();
            let mut port = behavior.port.get();
            port.steerable = a[0] == "1";
            port.kind = [
                DockingPortKind::None,
                DockingPortKind::Dock,
                DockingPortKind::TradeLaneRing,
            ][integer::<usize>(a[1])];
            behavior.port.set(port);
        }
        "maneuver" => line(&format!(
            "started {}",
            b(HudManeuvers::required().start_maneuver(BehaviorType(integer(a[0])), a.len() > 1))
        )),
        "formation-answer" => {
            HudManeuvers::required().formation_response(FormationRequestResult(integer(a[0])));
        }
        "letterbox" => Letterbox::set(number(a[0]), 100.0),
        "damage" => {
            let indicator = HudDamageIndicator::instance().expect("the damage indicator");
            let position = me().get_position() + vector(a, 1);
            match a[0] {
                "munition" => indicator.add_munition_hit(position, vector(a, 4)),
                "collision" => indicator.add_collision(position),
                _ => indicator.add_explosion(position),
            }
        }
        "say" => {
            let voice = VoiceProfile::find(NicknameId::create(Some(a[2]))).expect("the voice");
            let mut costume = Costume::new();
            if a[3] != "-" {
                costume.body = NicknameId::create(Some(a[3]));
                costume.head = NicknameId::create(Some(a[4]));
            }
            let lines: Vec<u32> = voice
                .lines
                .borrow()
                .keys()
                .copied()
                .skip(integer(a[5]))
                .take(integer(a[6]))
                .collect();
            let speaker = |name: &str| {
                if name == "-" {
                    ObjectId::none()
                } else {
                    named(name)
                }
            };
            let comm = CommMessage {
                sender: speaker(a[0]),
                receiver: speaker(a[1]),
                voice: voice.nickname.get().id,
                costume,
                name: StringId(integer(a[7])),
                lines: &lines,
                line_count: lines.len() as i32,
                r#type: StringId::None,
                radio_silence: 0.5,
            };
            client().send_comm(own_client, &comm, false);
        }
        "cargo" => {
            let item = EquipmentItem::new();
            item.id.set(integer(a[0]));
            item.archetype_id.set(match a[1] {
                "nanobots" => RepairItems::nanobots_id(),
                "batteries" => RepairItems::batteries_id(),
                name => equipment_id(name),
            });
            item.count.set(integer(a[2]));
            item.status.set(1.0);
            Player::add_item(&item);
        }
        "solar-factions" => {
            for solar in crate::world::each_object(ObjectKind::Solar) {
                make_vibe(common(&solar).get_vibe(), a[0]);
            }
        }
        "no-faction" => {
            ReputationVibe::set_affiliation(
                common(&object(a[0])).get_vibe(),
                ReputationGroupId::none(),
                false,
            );
        }
        "cloak" => common(&object(a[0]))
            .equipped_object_base()
            .cloak_percentage
            .set(number(a[1])),
        "scanner" => {
            *item::<HudContactList>().scanner.borrow_mut() =
                if a[0] == "1" { own_scanner() } else { None }
        }
        "radar" => own_scanner()
            .expect("a scanner")
            .scanner_archetype()
            .range
            .set(number(a[0])),
        "neuronet" => NeuroNet::create(true),
        "close" => NeuroNet::close_window(),
        "hud-file" => {
            Hud::set_file(Some(&FileSystem::join(
                &std::env::var("C5_SCENARIOS").expect("C5_SCENARIOS is set"),
                a[0],
            )));
            Hud::load();
        }
        "hit-flags" => {
            me().hull_hit.set(a[0] == "1");
            me().shield_hit.set(a[1] == "1");
        }
        "firing" => {
            HudCameraBase::set_firing(a[0] == "1");
            HudCameraBase::set_firing_started(a[1] == "1");
        }
        "suspend" => FrameTiming::suspend(a[0] == "1"),
        "preload" => {
            let mut costume = Costume::new();
            costume.body = NicknameId::create(Some(a[0]));
            costume.head = NicknameId::create(Some(a[1]));
            HudReceiver::preload_head(&costume);
        }
        "shown-speaker" => line(&format!(
            "speaker {} {}",
            b(HudReceiver::is_speaker_shown()),
            b(HudReceiver::is_speaker(named(a[0])))
        )),
        "static" => {
            HudReceiver::set_static_blend(StaticBlendMode(integer(a[0])));
            HudReceiver::draw_static(Rect {
                left: 10,
                top: 20,
                right: 110,
                bottom: 90,
            });
        }
        "scroll" => {
            let control = hud_control(a[0]).expect("the control");
            control.set_scroll_position(integer(a[1]));
            let parent = control
                .window3_d_base()
                .parent()
                .and_then(|parent| parent.as_control())
                .expect("the parent");
            parent.handle_message(
                ControlNotification::ScrollChanged,
                Some(&control),
                integer(a[1]),
            );
        }
        "wide" => DisplayManager::set_screen_width(integer(a[0])),
        "waypoints-cleared" => HudWaypoint::on_waypoints_cleared(),
        "current-waypoint" => {
            let (mut own, mut index) = (false, -1);
            let found = HudWaypoint::required().get_waypoint(&mut own, &mut index);
            let shown = if Hud::get_object_count() == 0 {
                "-".to_string()
            } else {
                nick(Some(Hud::get_object(0).space_object_rc()))
            };
            line(&format!(
                "current {} {} {index} {} {shown}",
                b(found),
                b(own),
                Hud::get_object_count()
            ));
        }
        "dock-target" => common(&object(a[0]))
            .equipped_object_base()
            .dock_target
            .set(BaseId::from_nickname(Some(a[1]))),
        "fuse" => {
            let packet = BurnFusePacket::new();
            packet.object.set(named(a[0]));
            packet.inflictor.set(Player::ship_id());
            packet.fuse_id.set(NicknameId::create(Some(a[1])));
            packet.sub_object.set(SubObjectIds::ROOT);
            packet.time.set(0.0);
            packet.lifetime.set(number(a[2]));
            packet.ignite.set(a[3] == "1");
            client().send_burn_fuse(own_client, &packet);
        }
        "texts" => texts(),
        "census" => {
            let file = setup.path(&format!("{scenario}-census.tmp"));
            let census = CensusWriter::create(&file).expect("the census opens");
            Hud::write_census(&census);
            census.close();
            for text in
                String::from_utf8_lossy(&FileSystem::read_all_bytes(&file).expect("the census"))
                    .lines()
            {
                line(&format!("census {text}"));
            }
            FileSystem::delete_file(&file).expect("the census is deleted");
        }
        "warnings" => {
            for entry in Universe::require_system(Player::system()).get_zones() {
                beam(&object("me"), entry.zone.get_position(), 0.0);
                HudWarnings::update(3.0);
                let state = HudWarnings::state();
                line(&format!(
                    "zone {:08x} {:x} {} {:08x}",
                    entry.zone.get_id(),
                    state.last_zone_flags.get().0,
                    b(HudWarnings::in_radiation()),
                    state.anomaly_id.get().value
                ));
                dump_messages();
            }
        }
        _ => panic!("no command {command}"),
    }
}

fn items() -> Vec<Rc<dyn IHudItem>> {
    std::iter::successors(Hud::with_first_item(|cell| cell.borrow().clone()), |item| {
        item.next()
    })
    .collect()
}

fn item<T: 'static>() -> Rc<T> {
    items()
        .into_iter()
        .find_map(|item| (item as Rc<dyn Any>).downcast::<T>().ok())
        .expect("the HUD item")
}

fn window_of(item: &Rc<dyn IHudItem>) -> Option<Rc<dyn Window3D>> {
    fn cast<T: Window3D>(item: &Rc<dyn IHudItem>) -> Option<Rc<dyn Window3D>> {
        (item.clone() as Rc<dyn Any>)
            .downcast::<T>()
            .ok()
            .map(|window| window as Rc<dyn Window3D>)
    }
    cast::<HudButton>(item)
        .or_else(|| cast::<HudReceiver>(item))
        .or_else(|| cast::<HudContactList>(item))
        .or_else(|| cast::<HudCore>(item))
        .or_else(|| cast::<HudCruiseProgress>(item))
        .or_else(|| cast::<HudDamageIndicator>(item))
        .or_else(|| cast::<HudManeuvers>(item))
        .or_else(|| cast::<HudStatus>(item))
        .or_else(|| cast::<HudTarget>(item))
        .or_else(|| cast::<HudTargetableObjects>(item))
        .or_else(|| cast::<HudWaypoint>(item))
}

fn hud_control(name: &str) -> Option<Rc<dyn WindowControl>> {
    fn find(window: &Rc<dyn Window3D>, name: &str) -> Option<Rc<dyn WindowControl>> {
        if window.window3_d_base().name().as_deref() == Some(name) {
            return window.as_control();
        }
        window
            .window3_d_base()
            .children()
            .iter()
            .find_map(|child| find(child, name))
    }
    items()
        .iter()
        .filter_map(window_of)
        .find_map(|window| find(&window, name))
}

fn send_event(event: UserCommand, down: bool, doubled: bool) {
    let state = KeyMap::state();
    state.zero();
    state.key_map_state_base().down.set(down);
    state.key_map_state_base().double_click.set(doubled);
    line(&format!(
        "event {} {} {}",
        event.0,
        b(down),
        b(KeyMap::send_event(event, true))
    ));
    dump_sent();
}

fn frame(delta: f32) {
    FrameTiming::set_clamped_delta(delta as f64);
    FrameTiming::set_total_time(FrameTiming::total_time() + delta as f64);
    FrameTiming::set_frame_count(FrameTiming::frame_count() + 1);
    Letterbox::tick(delta);
    WindowManager::update(delta as f64);
    ObjectDatabase::update(delta);
    AnimationDatabase::update(delta);
    PhysicsSystem::update(CurrentSystem::get_id(), delta);
    ObjectDatabase::move_beams(delta);
    CollisionPass::update();
    TradeLane::update_all(delta);
    GameLightBase::update_lights(delta);
    GameLightBase::build_tree();
    let camera = Space::instance().camera.borrow().clone();
    if let Some(camera) = camera {
        camera.update(delta);
    }
    CurrentSystem::update(delta);
    ModelLibraryRegister::update(delta);

    let pipeline = RenderHost::pipeline();
    let trace = Rc::new(RefCell::new(DrawTrace::new()));
    pipeline.borrow_mut().set_trace(Some(trace.clone()));
    pipeline.borrow_mut().begin_scene();
    WireControls::begin();
    ButtonIcons::load();
    Hud::update_mouse_steering();
    HudTargetableObjects::hide_indicators_in_letterbox();
    let camera = Space::instance().camera.borrow().clone();
    if let Some(camera) = camera {
        camera.setup();
        camera.render();
    }
    let scene = trace.borrow().lines().len();
    WireControls::flush();
    ButtonIcons::flush();
    Font::flush();
    WindowManager::draw();
    pipeline.borrow_mut().end_scene();
    pipeline.borrow_mut().present();
    pipeline.borrow_mut().set_trace(None);
    let trace = trace.borrow();
    if std::env::var("C5_TRACE").is_ok() {
        for entry in trace.lines() {
            line(&format!("draw: {entry}"));
        }
    }
    line(&format!(
        "draws {} {scene} {:016x}",
        trace.lines().len(),
        fnv(&trace.lines().join("\n"))
    ));
    ObjectDatabase::remove_gone();
    ObjectDatabase::update_remote(delta);
    dump_sent();
    dump_messages();
}

fn nick(value: Option<Rc<dyn SpaceObject>>) -> String {
    value.map_or("-".to_string(), |value| {
        format!("{:08x}", value.get_id().value)
    })
}

fn joined<T>(values: impl IntoIterator<Item = T>, text: impl Fn(T) -> String) -> String {
    values.into_iter().map(text).collect::<Vec<_>>().join(" ")
}

fn place_text(place: &Rc<TargetablePlace>) -> String {
    format!(
        "{:x}:{}:{}:{:08x}:{}:{}:{}{}{}{}{}{}{}",
        place.r#type.get().0,
        v(place.position.get()),
        v(place.world_position.get()),
        place.id.get().value,
        f(place.radius.get()),
        f(place.distance.get()),
        b(place.under_mouse.get()),
        b(place.listed.get()),
        b(place.on_screen.get()),
        b(place.player_ship.get()),
        b(place.in_system.get()),
        b(place.objective.get()),
        b(place.waypoint.get())
    )
}

fn block_text(block: &Rc<TextBlock>) -> String {
    format!("[{}]", block.text.value.borrow().as_deref().unwrap_or(""))
}

fn base_text(base: &HudTargetBaseBase, scaler: &Rc<ButtonScalerState>) -> String {
    let mover = &base.button_mover_state;
    format!(
        "{}{}{} {} {} picked {} shown {} model {} {} set {} camera {}",
        b(base.is_open.get()),
        b(mover.moving.get()),
        b(scaler.scaling.get()),
        f(mover.elapsed.get()),
        f(scaler.elapsed.get()),
        base.picked_sub_object.get(),
        nick(base.shown_object.get()),
        f(base.model_radius.get()),
        v(base.model_center.get()),
        b(base.view_set.get()),
        t(base.camera.engine_camera_base().transform.get())
    )
}

fn state() {
    status_state();
    target_state();
    contact_state();
    object_state();
    other_state();
    channel_state();
}

fn status_state() {
    let status = HudStatus::required();
    line(&format!(
        "status {} list {}{} first {} views {}{} fire {} refresh {} mode {} lane [{}]",
        base_text(&status.base, &status.button_scaler_state),
        b(status.weapon_list_shown.get()),
        b(status.rows_show_weapon_list.get()),
        status.first_weapon.get(),
        b(status.turret_view.get()),
        b(status.rear_view.get()),
        status.fire_all_group.get(),
        f(status.seconds_since_refresh.get()),
        b(status.mode_text_shown.get()),
        status
            .trade_lane_name
            .value
            .borrow()
            .as_deref()
            .unwrap_or("")
    ));
    let weapon_text = |weapon: &Rc<WeaponEntry>| {
        format!(
            "{}:{}:{}:{}:{}:{}",
            weapon.sub_object,
            weapon.ammo,
            weapon.ids_name.0,
            b(weapon.active),
            weapon.hardpoint,
            weapon.group
        )
    };
    line(&format!(
        "weapons {}",
        joined(status.weapons.borrow().iter(), weapon_text)
    ));
}

fn target_state() {
    let target = HudTarget::required();
    let parts: Vec<String> = target
        .parts
        .borrow()
        .keys()
        .map(|id| id.to_string())
        .collect();
    line(&format!(
        "target {} mode {} {} {} timer {} parts {}/{} {} hardpoints {} scan {} {} {}{} {} {} {} trail {} rank {} {} {}{}{} flash {} {} {}",
        base_text(&target.base, &target.button_scaler_state),
        target.mode.get() as i32,
        target.shown_mode.get() as i32,
        target.get_mode(false) as i32,
        f(target.details_timer.get()),
        target.part_index.get(),
        target.part_count.get(),
        parts.join(","),
        target.hardpoints.borrow().len(),
        target.scan_point_count.get(),
        target.scan_next_hardpoint.get(),
        b(target.scanner_open.get()),
        b(target.scan_restart.get()),
        v(target.scan_from.get()),
        v(target.scan_to.get()),
        f(target.scan_time.get()),
        target.scan_trail_count.get(),
        f(target.rank.get()),
        f(target.rank_shown.get()),
        b(target.hostile.get()),
        b(target.had_object.get()),
        b(target.formation_shown.get()),
        target.flash.sub_object.get(),
        f(target.flash.time_left.get()),
        Hud::interface_state().0
    ));
}

fn contact_state() {
    let list = item::<HudContactList>();
    let entry_text = |entry: &Rc<ContactEntry>| {
        format!(
            "{}:{:08x}:{}:{}:{}",
            entry.kind as i32,
            entry.object_id.get().value,
            f(entry.distance.get()),
            entry.waypoint_or_objective_index,
            b(entry.watched.get())
        )
    };
    line(&format!(
        "contacts {} {} {} {} {} {} {}",
        list.filter.get() as i32,
        list.first_row.get(),
        f(list.seconds_since_refresh.get()),
        f(list.seconds_since_name_refresh.get()),
        b(list.rebuild_pending.get()),
        list.shown_target_mode.get() as i32,
        joined(list.entries.borrow().iter(), entry_text)
    ));
}

fn object_state() {
    let objects = HudTargetableObjects::required();
    let picked = objects
        .picked_object
        .borrow()
        .clone()
        .and_then(|picked| {
            ObjectDatabase::find_kind(Some(&picked.game_object_rc()), ObjectKind::Any)
        })
        .map(|picked| picked.space_object_rc());
    line(&format!(
        "places {} {} picked {} waypoint {} objective {} {}",
        objects.hover_index.get(),
        f(objects.hover_size.get()),
        nick(picked),
        place_text(&objects.waypoint_place),
        place_text(&objects.objective_place),
        joined(objects.places.borrow().iter(), place_text)
    ));
    line(&format!(
        "aim {} {} {} last {:08x} zoom {} click {:08x} {} {} hover {:08x} {} marks {}",
        v(objects.aim.get()),
        b(objects.aim_at_mark.get()),
        objects.aim_standing.get() as i32,
        objects.last_target_id.get().value,
        f(objects.zoom_time.get()),
        objects.click_target_id.get().value,
        objects.click_target_sub_object.get(),
        b(objects.click_taken.get()),
        HudTargetableObjects::hover_object_id().value,
        b(HudTargetableObjects::with_hover_place(|place| place
            .borrow()
            .is_some())),
        joined(objects.lead_marks.borrow().iter(), |mark| format!(
            "{}:{}:{}",
            nick(mark.object.get()),
            v(mark.lead),
            v(mark.screen_position.get())
        ))
    ));
    line(&format!(
        "alarms {} {} {} {} {} {} {}{}{}{}{} name {:08x} {} {} {} rank {} {} {} {} {}",
        f(objects.alarm_time.get()),
        f(objects.alarm_period.get()),
        f(objects.trail_time.get()),
        f(objects.trail_period.get()),
        f(objects.radiation_time.get()),
        f(objects.lag_time.get()),
        b(objects.alarm_off.get()),
        b(objects.trail_off.get()),
        b(objects.radiation_off.get()),
        b(objects.lag_off.get()),
        b(objects.alarm_said.get()),
        objects.name_object_id.get().value,
        objects.name_units.get(),
        objects.name_visited.get(),
        f(objects.name_time.get()),
        objects.rank.get(),
        block_text(&objects.name_label),
        block_text(&objects.player_name_label),
        block_text(&objects.rank_label),
        joined(
            objects.player_labels.borrow().iter(),
            |(id, label)| format!("{:08x}{}", id.value, block_text(label))
        )
    ));
}

fn other_state() {
    let maneuvers = HudManeuvers::required();
    let (frame, tab) = (maneuvers.frame_size.get(), maneuvers.tab_size.get());
    line(&format!(
        "maneuvers {} {} {} {} {} {} {} {} {} {} behavior {} throttle {} cruise {}",
        maneuvers.formation_request_state.get() as i32,
        nick(maneuvers.formation_target.get()),
        f(maneuvers.trail_distance.get()),
        maneuvers.frame_button_count.get(),
        maneuvers.tab_model.get(),
        f(maneuvers.throttle_rate.get()),
        f(frame.x),
        f(frame.y),
        f(tab.x),
        f(tab.y),
        HudManeuvers::existing_player_behavior()
            .map_or(-2, |behavior| behavior.current_behavior.get().0),
        f(PlayerControls::get_throttle()),
        b(PlayerControls::is_cruise_engaged())
    ));
    let waypoint = HudWaypoint::required();
    line(&format!(
        "waypoint {} {} {} {}{}{} {} {} {} count {}",
        nick(waypoint.get_object().map(|solar| solar.space_object_rc())),
        waypoint.next_solar_number.get(),
        f(waypoint.angle.get()),
        b(waypoint.is_player_waypoint.get()),
        b(waypoint.reached.get()),
        b(waypoint.targeted.get()),
        waypoint.waypoint_index.get(),
        f(waypoint.fade.get()),
        waypoint.waypoint_number.get(),
        Player::waypoint_count()
    ));
    let damage = HudDamageIndicator::instance().expect("the damage indicator");
    let core = item::<HudCore>();
    let warnings = HudWarnings::state();
    let cursor = Mouse::with_current_cursor(|cursor| {
        cursor
            .borrow()
            .as_ref()
            .map_or("-".to_string(), |cursor| cursor.name.borrow().clone())
    });
    line(&format!(
        "others {} {} {} {} cruise {} core {} {} hud {}{}{}{} {} {} {} shake {} visit {} look {} {} warn {:x} {} {} cursor {} tip {} over {}",
        f(damage.top.light_left.get()),
        f(damage.bottom.light_left.get()),
        f(damage.left.light_left.get()),
        f(damage.right.light_left.get()),
        b(item::<HudCruiseProgress>().charge_shown.get()),
        core.shown_speed.get(),
        core.shown_thrust_percent.get(),
        b(Hud::hidden()),
        b(Hud::steering()),
        b(Hud::left_button_pressed()),
        b(Hud::static_buttons_shown()),
        f(Hud::steer_time()),
        f(Hud::steer_start_x()),
        f(Hud::steer_start_y()),
        f(HudCameraBase::shake_angle()),
        f(HudCameraBase::visit_timer()),
        f(HudCameraBase::look_ramp()),
        v(HudCameraBase::last_look()),
        warnings.last_zone_flags.get().0,
        f(warnings.time_since_zone_check.get()),
        b(HudWarnings::in_radiation()),
        cursor,
        b(ToolTip::is_requested()),
        WindowManager::mouse_over()
            .and_then(|window| window.window3_d_base().name())
            .unwrap_or("-".to_string())
    ));
}

fn channel_state() {
    let receiver = HudReceiver::instance().expect("There is no receiver.");
    for channel in [&receiver.player_channel, &receiver.other_channel] {
        let speaker = &channel.speaker;
        let view = &speaker.view;
        let rect = view.static_rect.get();
        line(&format!(
            "channel {} {} {} speaker {:08x} {:08x} {:08x} {}{}{} {} {} {} {} {}{} {} view {}{}{}{} {} {} {} {} {}",
            channel.priority.get(),
            b(channel.playing.get()),
            channel.inbox.count.get(),
            speaker.sender.get().value,
            speaker.receiver.get().value,
            speaker.last_line.get(),
            b(speaker.speaking.get()),
            b(speaker.no_head.get()),
            b(speaker.head.borrow().is_some()),
            speaker.message_name_ids.get().0,
            f(speaker.silence_left.get()),
            f(speaker.base.volume.get()),
            f(speaker.base.ducking_level.get()),
            b(speaker.base.holds_ducking.get()),
            b(speaker.base.panned.get()),
            speaker.base.current_line_index.get(),
            b(view.shown.get()),
            b(view.opening.get()),
            b(view.closing.get()),
            b(view.show_static.get()),
            f(view.progress.get()),
            rect.left,
            rect.top,
            rect.right,
            rect.bottom
        ));
    }
}

fn trees() {
    for item in items() {
        let mut text = format!(
            "item {} {}\n",
            item.tool_tip_ids().0,
            nick(item.item_state().target.get())
        );
        if let Some(window) = window_of(&item) {
            window_dump::tree(&window, 1, &mut text);
        }
        append(&text);
    }
}

fn texts() {
    let list = item::<HudContactList>();
    for kind in [ObjectKind::Ship, ObjectKind::Solar, ObjectKind::Loot] {
        for client in crate::world::each_object(kind) {
            let Some(simple) = client.required_common_object().as_simple_object() else {
                continue;
            };
            let mut text = format!(
                "text {:08x} {} {} {} {} {} {}",
                client.get_id().value,
                HudObjectInfo::get_type_name(&simple).0,
                b(HudObjectInfo::is_unvisited_solar(&simple)),
                HudObjectInfo::get_visit_state(Some(&simple)).0,
                HudObjectText::type_name(simple.simple_object_base().r#type.get()).0,
                b(HudContactList::is_nomad(Some(&simple))),
                list.get_kind(Some(&simple)) as i32
            );
            for lines in LINES {
                for faction in [false, true] {
                    let value = WString::new();
                    let found = HudObjectText::get(&simple, &value, lines, faction);
                    text += &format!(
                        " {}[{}]",
                        b(found),
                        value
                            .value
                            .borrow()
                            .as_deref()
                            .unwrap_or("")
                            .replace('\n', "|")
                    );
                }
            }
            if let Some(equipped) = client.required_common_object().as_equipped_object() {
                let (capacity, strength, active) = HudObjectInfo::get_shield_points(&equipped);
                text += &format!(" shield {} {} {}", f(capacity), f(strength), b(active));
            }
            line(&text);
        }
    }
}
