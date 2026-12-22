use crate::f;
use crate::scenario::Scenario;
use crate::state::number;
use crate::v;
use crate::window_dump;
use liberty_client::GameClient;
use liberty_client::PerformanceOptions;
use liberty_client::bases::LocationController;
use liberty_client::bases::MissionBriefing;
use liberty_client::bases::RoomObject;
use liberty_client::common::FormattedStringExtensionsTrait;
use liberty_client::common::Mouse;
use liberty_client::common::OpenGl;
use liberty_client::flight::CurrentSystem;
use liberty_client::flight::Space;
use liberty_client::interface::ControlNotification;
use liberty_client::interface::KeyMap;
use liberty_client::interface::Window3D;
use liberty_client::interface::WindowCast;
use liberty_client::interface::WindowEvent;
use liberty_client::interface::WindowEventType;
use liberty_client::interface::WindowManager;
use liberty_client::screens::InfocardMap;
use liberty_client::screens::KnowledgeMap;
use liberty_client::screens::MissionObjective;
use liberty_client::screens::MissionObjectives;
use liberty_client::screens::NeuroNet;
use liberty_client::screens::NeuroNetMissionMessage;
use liberty_client::screens::NeuroNetMissionVendor;
use liberty_client::screens::NeuroNetNavMap;
use liberty_client::screens::NeuroNetNavMapNavMapObject;
use liberty_client::screens::NeuroNetNews;
use liberty_client::screens::NeuroNetOfferDialog;
use liberty_client::screens::NeuroNetStoryStar;
use liberty_client::screens::OfferDialogMode;
use liberty_client::screens::Player;
use liberty_client::screens::ToolTip;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeId;
use liberty_game::common::BaseId;
use liberty_game::common::CacheString;
use liberty_game::common::EquipmentItemList;
use liberty_game::common::FormattedText;
use liberty_game::common::FormattedTextNavigationMarker;
use liberty_game::common::GoodId;
use liberty_game::common::IdString;
use liberty_game::common::Loadout;
use liberty_game::common::MissionVendorAcceptance;
use liberty_game::common::MissionVendorProperties;
use liberty_game::common::NewsBroadcastProperties;
use liberty_game::common::NewsIcon;
use liberty_game::common::NicknameId;
use liberty_game::common::ObjectId;
use liberty_game::common::OfferResponseType;
use liberty_game::common::PhysicsSystem;
use liberty_game::common::Reputation;
use liberty_game::common::ReputationVibe;
use liberty_game::common::StringId;
use liberty_game::common::SystemId;
use liberty_game::common::Universe;
use liberty_game::common::UniverseStarSystem;
use liberty_game::common::UniverseStarSystemSystemObject;
use liberty_game::common::VisitState;
use liberty_game::content::MissionKind;
use liberty_game::server::BestPath;
use liberty_game::server::BestPathWaypoint;
use liberty_game::server::DialogButtons;
use liberty_game::server::GroupPosition;
use liberty_game::server::IClient;
use liberty_game::server::MissionLogData;
use liberty_game::server::MissionMessageType;
use liberty_game::server::MissionVendorEmptyReason;
use liberty_game::server::ObjectiveState;
use liberty_graphics::DrawTrace;
use liberty_platform::interop::Point;
use liberty_rendering::interop::RenderHost;
use std::cell::RefCell;
use std::rc::Rc;

const MISSION_MESSAGES: [MissionMessageType; 9] = [
    MissionMessageType::Failed,
    MissionMessageType::Succeeded,
    MissionMessageType::Failure,
    MissionMessageType::Success,
    MissionMessageType::ShipLost,
    MissionMessageType::Objective,
    MissionMessageType::History,
    MissionMessageType::ObjectiveHistory,
    MissionMessageType::Start,
];
const OFFER_MODES: [OfferDialogMode; 5] = [
    OfferDialogMode::Mission,
    OfferDialogMode::Bribe,
    OfferDialogMode::Rumor,
    OfferDialogMode::InformationOffer,
    OfferDialogMode::Information,
];

fn position(arguments: &[&str]) -> Vector {
    Vector::new(
        number(arguments[0]),
        number(arguments[1]),
        number(arguments[2]),
    )
}

fn hex(text: &str) -> u32 {
    u32::from_str_radix(text, 16).unwrap_or_else(|_| panic!("{text} is not a hexadecimal number"))
}

fn flags(text: &str) -> VisitState {
    VisitState(hex(text) as u8)
}

fn id(nickname: &str) -> u32 {
    NicknameId::create(Some(nickname))
}

fn system(nickname: &str) -> SystemId {
    SystemId::from_nickname(Some(nickname))
}

fn set_visited(id: u32, state: VisitState) {
    Player::with_visited_states(|states| states.borrow_mut().insert(id, state));
}

fn window<T: WindowCast + ?Sized>(scenario: &Scenario, name: &str) -> Rc<T> {
    T::cast_window(&scenario.window(name)).expect("the window has another type")
}

fn map(scenario: &Scenario) -> Rc<NeuroNetNavMap> {
    window(scenario, "NeuroNetNavMap")
}

fn bits(values: &[bool]) -> String {
    values
        .iter()
        .map(|&value| if value { '1' } else { '0' })
        .collect()
}

pub fn run(scenario: &Scenario, command: &str, a: &[&str]) -> bool {
    match command {
        "trace-draw" => trace_draw(scenario),
        "open-gl" => OpenGl::init(),
        "space" => load_system(a[0]),
        "ship" => {
            Player::set_ship_id(ObjectId::new(0x101));
            Player::set_ship_archetype(Archetype::get_ship_id(IdString::new_name(Some(a[0]))));
            Player::set_hull_status(1.0);
            Player::set_reputation(make_vibe(1, "li_n_grp"));
            Player::set_equipment(EquipmentItemList::new_source(
                &Loadout::get(Loadout::get_id(Some(a[1])))
                    .expect("no such loadout")
                    .equipment,
            ));
            Space::instance().create_player_ship();
        }
        "option" => PerformanceOptions::require_callback(a[0])
            .performance_options_callback_class_base()
            .applied
            .set(number(a[1])),
        "briefing" => MissionBriefing::instance().opening_map.set(a[0] == "1"),
        "player" => player_operation(scenario, a),
        "mouse-enabled" => Mouse::set_is_enabled(a[0] == "1"),
        "vibe" => {
            make_vibe(number(a[0]), a[1]);
        }
        "vibe-name" => {
            ReputationVibe::set_name(number(a[0]), &text(a[1]), &text(a[2]), a.get(3).copied())
        }
        "tip" => {
            let tip = ToolTip::with_window(|window| window.borrow().clone())
                .expect("there is no tool tip");
            let shown = &tip.shown_tip;
            let visible = tip.window3_d_base().visible.get();
            scenario.line(&format!(
                "tip {} {} [{}] {} {} {} {}",
                shown.id.get(),
                shown.text_id.get().0,
                shown.text.value.borrow().as_deref().unwrap_or("null"),
                v(shown.position.get()),
                bits(&[
                    shown.has_position.get(),
                    tip.was_shown.get(),
                    visible,
                    tip.dismissed.get(),
                    tip.requested.get()
                ]),
                f(tip.hover_time.get()),
                f(tip.instant_show_time_left.get())
            ));
        }
        "undock" => Player::set_base_id(BaseId::none()),
        "system" => Player::set_system(system(a[0])),
        "place" => Player::set_position(position(a)),
        "turn" => {
            let mut orientation = Matrix3::identity();
            orientation.set_y_rotation(number(a[0]));
            Player::set_orientation(orientation);
        }
        "room" => {
            let base = Player::get_base();
            let room = RoomObject::new();
            room.base_2.set(base);
            let controller = LocationController::instance();
            controller
                .current_room
                .set(controller.location_id(base, Some(a[0])));
            *controller
                .require_room(controller.current_room.get())
                .control
                .borrow_mut() = Some(room);
        }
        "visit" => Player::set_visited_state(id(a[0]), flags(a[1]), true),
        "visit-exact" => set_visited(id(a[0]), flags(a[1])),
        "forget-visit" => {
            Player::with_visited_states(|states| states.borrow_mut().shift_remove(&id(a[0])));
        }
        "visit-system" => visit_system(a[0], flags(a[1])),
        "visited" => {
            let mut visited: Vec<(u32, VisitState)> = Player::with_visited_states(|states| {
                states
                    .borrow()
                    .iter()
                    .map(|(&id, &state)| (id, state))
                    .collect()
            });
            visited.sort_by_key(|entry| entry.0);
            for (id, state) in visited {
                scenario.line(&format!("visited {id:08x} {:02x}", state.0));
            }
        }
        "best-path" => {
            let path = BestPath::new();
            path.failed.set(a[0] == "failed");
            for waypoint in a[1..].as_chunks::<5>().0 {
                let object = if waypoint[1] == "-" {
                    ObjectId::none()
                } else {
                    ObjectId::from_nickname(Some(waypoint[1]))
                };
                path.waypoints.borrow_mut().push(BestPathWaypoint {
                    system: system(waypoint[0]),
                    object,
                    position: position(&waypoint[2..]),
                });
            }
            GameClient::instance().send_request_best_path(Player::client_id(), &path);
        }
        "waypoints" => {
            for index in 0..Player::waypoint_count() {
                let waypoint = Player::get_route_waypoint(index);
                scenario.line(&format!(
                    "waypoint {} {:08x} {:08x} {}",
                    waypoint.number.get(),
                    waypoint.system_id.get().value,
                    waypoint.object_id.get().value,
                    v(waypoint.position.get())
                ));
            }
        }
        "group" => {
            let positions: Vec<GroupPosition> = a
                .as_chunks::<6>()
                .0
                .iter()
                .map(|member| GroupPosition {
                    reputation: number(member[0]),
                    system: system(member[1]),
                    base_2: if member[2] == "-" {
                        BaseId::none()
                    } else {
                        BaseId::from_nickname(Some(member[2]))
                    },
                    position: position(&member[3..]),
                })
                .collect();
            NeuroNetNavMap::set_group_positions(&positions);
        }
        "reputation" => Player::set_reputation(number(a[0])),
        "pending" => NeuroNetNavMap::set_pending_system_nickname_id_is_zone(id(a[0]), a.len() > 1),
        "mouse-object" => point_at(scenario, find_object(scenario, a[0]).position.get()),
        "mouse-at" => point_at(scenario, position(a)),
        "mouse" => Mouse::set_position(Point {
            x: number(a[0]),
            y: number(a[1]),
        }),
        "left" => Mouse::set_left_down(a[0] == "down"),
        "map-button" => {
            let event = WindowEvent::new();
            event.key.set(KeyMap::KEY_BUTTON0);
            event.r#type.set(match a[0] {
                "pressed" => WindowEventType::Pressed,
                "double" => WindowEventType::DoubleClicked,
                _ => WindowEventType::Released,
            });
            scenario.line(&format!(
                "button {}",
                map(scenario).on_mouse_button(&event) as i32
            ));
        }
        "map" => dump_map(scenario, &map(scenario)),
        "map-lines" => dump_lines(scenario, &map(scenario)),
        "map-list" => {
            let map = map(scenario);
            let text = |names: &RefCell<Vec<Rc<liberty_client::common::WString>>>, index: i32| {
                names.borrow()[index as usize]
                    .value
                    .borrow()
                    .clone()
                    .unwrap_or_default()
            };
            for entry in map.entries.borrow().iter() {
                let name = text(&map.entry_names, entry.name_index);
                let system_name = text(&map.entry_system_names, entry.system_name_index);
                scenario.line(&format!(
                    "entry {:08x} {} {name} | {system_name}",
                    entry.system_id.value,
                    v(entry.position)
                ));
            }
        }
        "mission" => {
            let objectives = MissionObjectives::new();
            objectives.mission_type.set(MissionKind(number(a[0])));
            objectives.title.copy_from(&text(a[1]));
            objectives.text.copy_from(&text(a[2]));
            Player::clear_objectives();
            Player::with_mission_objectives_by_id(|missions| {
                missions.borrow_mut().insert(1, objectives)
            });
        }
        "objective" => {
            let objective = MissionObjective::new();
            objective.state.set(ObjectiveState::from_number(hex(a[0])));
            objective.text.copy_from(&text(a[1]));
            Player::with_mission_objectives_by_id(|missions| {
                missions.borrow()[&1]
                    .objectives
                    .borrow_mut()
                    .push(objective)
            });
        }
        "objective-state" => Player::require_objective(number(a[0]))
            .state
            .set(ObjectiveState::from_number(hex(a[1]))),
        "clear-objectives" => Player::clear_objectives(),
        "show-changed" => NeuroNetStoryStar::show_changed_objectives(),
        "mission-message" => NeuroNetStoryStar::set_mission_message(
            &text(a[1]),
            MISSION_MESSAGES[number::<usize>(a[0])],
        ),
        "mission-log" => {
            let log = MissionLogData::new();
            for spec in a {
                log.entries.borrow_mut().push(text(spec));
            }
            NeuroNetStoryStar::set_mission_log(&log);
        }
        "next-objective" => NeuroNetStoryStar::show_next_objective(),
        "requeue" => NeuroNetStoryStar::requeue_last_objective(),
        "forget-objective" => NeuroNetStoryStar::forget_last_objective(),
        "new-rank" => NeuroNetStoryStar::set_new_rank(number(a[0])),
        "keep-objectives" => NeuroNet::set_keep_story_objectives(a[0] == "1"),
        "story" => dump_story(scenario),
        "news" => {
            let controller = LocationController::instance();
            let news = NewsBroadcastProperties::new();
            news.id.set(number(a[0]));
            news.base_2.set(controller.current_base.get());
            news.icon.set(NewsIcon(number(a[1])));
            news.breaking.set(a[2].contains('b'));
            news.autoselect.set(a[2].contains('a'));
            *news.logo.borrow_mut() = if a[3] == "-" {
                String::new()
            } else {
                a[3].to_string()
            };
            news.headline.copy_from(&text(a[4]));
            news.text.copy_from(&text(a[5]));
            controller.update_news_broadcast(&news);
        }
        "news-state" => {
            let news: Rc<NeuroNetNews> = window(scenario, "NN_News");
            scenario.line(&format!(
                "news {} {} {} {} {} {} {} {}",
                news.first_row.get(),
                news.shown_story.get(),
                news.news_count.get(),
                news.hovered_story.get(),
                news.selected_row.get(),
                news.video_logo.borrow().as_deref().unwrap_or("null"),
                f(news.ticker_shift.get()),
                news.ticker_first_character.get()
            ));
            scenario.line(&format!("ticker {}", news.ticker_text.borrow()));
            scenario.line(&format!("shown {}", news.ticker_shown_text.borrow()));
        }
        "vendor-mission" => {
            let controller = LocationController::instance();
            let mission = MissionVendorProperties::new();
            mission.id.set(number(a[0]));
            mission.base_2.set(controller.current_base.get());
            mission.offer_id.set(number::<u32>(a[0]) + 100);
            mission.response_type.set(response_type(a[1]));
            mission.mission_type.set(MissionKind(number(a[2])));
            mission.reward.set(number(a[3]));
            mission.destination.copy_from(&text(a[4]));
            mission.title.copy_from(&text(a[5]));
            mission.text.copy_from(&text(a[6]));
            controller.update_mission_computer(&mission);
        }
        "empty-reason" => {
            NeuroNetMissionVendor::set_empty_reason(MissionVendorEmptyReason(number(a[0])))
        }
        "acceptance" => {
            let acceptance = MissionVendorAcceptance::new();
            acceptance.accepted.set(a[0] == "1");
            acceptance.text.copy_from(&text(a[1]));
            NeuroNetMissionVendor::acceptance(&acceptance);
        }
        "vendor-state" => {
            let vendor: Rc<NeuroNetMissionVendor> = window(scenario, "NN_MissionVendor");
            scenario.line(&format!(
                "vendor {} {} {} {} {} {} {}",
                vendor.first_row.get(),
                vendor.selected_mission.get(),
                vendor.mission_count.get(),
                vendor.hover_row.get(),
                vendor.selected_row.get(),
                bits(&[vendor.no_missions.get(), vendor.mission_accepted.get()]),
                vendor.video_name.borrow()
            ));
        }
        "offer" => {
            let out = scenario.out.clone();
            let answered = move |answer| {
                out.borrow_mut()
                    .push_str(&format!("answer {}\n", answer as i32))
            };
            let dialog: Rc<NeuroNetOfferDialog> = window(scenario, "NN_OfferDialog");
            dialog.open(
                OFFER_MODES[number::<usize>(a[0])],
                &text(a[2]),
                a[1] == "1",
                Some(Rc::new(answered)),
            );
        }
        "scan" => NeuroNetMissionMessage::scan_notify(
            ObjectId::new(hex(a[0])),
            GoodId::from_nickname(Some(a[1])),
        ),
        "popup" => {
            let buttons = DialogButtons {
                yes: a[0].contains('y'),
                no: a[0].contains('n'),
                later: a[0].contains('l'),
                close: a[0].contains('c'),
            };
            NeuroNetMissionMessage::show_pop_up(&text(a[1]), &text(a[2]), buttons);
        }
        "over" => {
            let window = scenario.window(a[0]);
            let message = if a[2] == "enter" {
                ControlNotification::MouseEnter
            } else {
                ControlNotification::MouseLeave
            };
            let handled = window.as_control().expect("not a control").handle_message(
                message,
                Some(&scenario.control(&window, a[1])),
                0,
            );
            scenario.line(&format!("over {}", handled as i32));
        }
        "knowledge-create" => {
            KnowledgeMap::create();
            InfocardMap::create();
        }
        "knowledge-learn" => KnowledgeMap::learn_text(&text(a[0])),
        "knowledge-find" => {
            let mut id = 0;
            let mut visit = VisitState::default();
            let found = KnowledgeMap::find_object(&text(a[0]), &mut id, &mut visit);
            scenario.line(&format!("found {} {id:08x} {:02x}", found as i32, visit.0));
        }
        "knowledge" => {
            let knowledge = KnowledgeMap::with_map(|map| map.borrow().clone())
                .expect("there is no knowledge map");
            for (ids, entries) in knowledge.entries() {
                let entries: String = entries
                    .iter()
                    .map(|entry| format!(" {:08x}/{:02x}", entry.id.get(), entry.visit.get().0))
                    .collect();
                scenario.line(&format!("knowledge {}{entries}", ids.0));
            }
        }
        "infocard-map" => {
            let map = InfocardMap::with_map(|map| map.borrow().clone())
                .expect("there is no infocard map");
            for (ids, entry) in map {
                scenario.line(&format!(
                    "infocard {} {} {} {} {}",
                    ids.0,
                    entry.infocard.get().0,
                    entry.trades_equipment.get(),
                    entry.trades_goods.get(),
                    entry.trades_ships.get()
                ));
            }
        }
        "format" => {
            let text = text(a[0]);
            let mut plain = String::new();
            let count = text.format(&mut plain, 4096);
            scenario.line(&format!("plain {count} {}", escape(&plain)));
            let resolved = FormattedText::duplicate(&text);
            NeuroNetStoryStar::resolve_text(&resolved);
            for markers in [false, true] {
                let mut buffer = [0u16; 300];
                let size = a.get(1).map_or(300, |size| number(size));
                let count =
                    NeuroNetStoryStar::format_text(&resolved, &mut buffer, 0, size, markers);
                scenario.line(&format!(
                    "story {count} {}",
                    escape(&NeuroNetStoryStar::text_of(&buffer, 0))
                ));
            }
        }
        _ => return false,
    }
    true
}

fn player_operation(scenario: &Scenario, a: &[&str]) {
    let archetype = |index: usize| ArchetypeId::from_nickname(Some(a[index]));
    let hardpoint = |index: usize| CacheString::new_text(Some(a[index]));
    match a[0] {
        "modify" => Player::request_modify_item(
            number(a[1]),
            &hardpoint(2),
            number(a[3]),
            number(a[4]),
            a[5] == "1",
        ),
        "find" => {
            let cargo = Player::find_cargo(archetype(1))
                .map_or("null".to_string(), |item| item.id.get().to_string());
            let equipment = Player::find_equipment(number(a[2]))
                .map_or("null".to_string(), |item| item.count.get().to_string());
            scenario.line(&format!(
                "cargo {cargo} {equipment} {} {}",
                f(Player::get_cargo_capacity()),
                f(Player::get_cargo_space_occupied())
            ));
        }
        "set-cash" => {
            Player::request_set_cash(number(a[1]));
            Player::set_cash_i32_bool(number(a[1]), a[2] == "1");
        }
        "add-cash" => {
            Player::request_add_cash(number(a[1]));
            Player::request_remove_cash(number(a[1]));
        }
        "system" => Player::set_system_system_id(system(a[1])),
        "rank" => Player::request_rank_level(),
        "formation" => Player::add_formation_ship(ObjectId::new(hex(a[1]))),
        "clear-formation" => {
            Player::clear_formation();
            Player::clear_group_mission();
        }
        "reset" => Player::reset(),
        "archetype" => {
            Player::request_ship_archetype(archetype(1));
            Player::set_ship_archetype_archetype_id(archetype(1));
        }
        "groups" => {
            Player::request_collision_groups(&Player::collision_groups());
            Player::set_collision_group_health(number(a[1]), number(a[2]));
            Player::set_collision_groups_list(&Player::collision_groups());
        }
        "hull" => {
            Player::request_hull_status(number(a[1]));
            Player::request_equipment(&Player::equipment());
        }
        "remove" => Player::request_remove_item(number(a[1]), number(a[2])),
        "mount" => {
            Player::request_mount_item(archetype(1), &hardpoint(2), 1.0);
            Player::request_add_internal_item(archetype(1), 0.5);
            Player::request_add_cargo(archetype(1), 7, 0.25);
        }
        name => panic!("there is no player operation {name}"),
    }
    let groups: Vec<String> = Player::collision_groups()
        .iter()
        .map(|group| format!("{}:{}", group.id, f(group.health)))
        .collect();
    let count = Player::equipment().equip.borrow().len();
    scenario.line(&format!(
        "player {} {:08x} {} {} {:x} {:x} {:08x} {} {} {count} {}",
        Player::cash(),
        Player::system().value,
        Player::rank_level(),
        Player::get_formation_count(),
        Player::get_formation_ship(0).value,
        Player::get_formation_ship(9).value,
        Player::ship_archetype().value,
        Player::equipment_version(),
        Player::collision_groups_version(),
        groups.join(",")
    ));
}

fn make_vibe(id: i32, faction: &str) -> i32 {
    ReputationVibe::ensure_exists(id);
    ReputationVibe::set_affiliation(id, Reputation::get_id(faction), false);
    ReputationVibe::set_rank(id, 5);
    id
}

fn load_system(name: &str) {
    let id = Universe::get_system_id(Some(name));
    Player::set_system(id);
    CurrentSystem::set_system(Universe::get_system(id));
    let file = format!("A:/LibertyWork/rust/client-c4-cs/systems/{name}.ini");
    CurrentSystem::preload_solars(&file);
    PhysicsSystem::with_collision_filter(|cell| {
        *cell.borrow_mut() = Some(Rc::new(CurrentSystem::collision_filter))
    });
    PhysicsSystem::startup(id);
    CurrentSystem::load_file(&file);
    let mut archetypes = CurrentSystem::with_solar_archetypes(RefCell::take);
    CurrentSystem::release_list(&mut archetypes);
}

fn fnv(text: &str) -> u64 {
    text.bytes().fold(0xcbf29ce484222325, |hash, byte| {
        (hash ^ byte as u64).wrapping_mul(0x100000001b3)
    })
}

fn trace_draw(scenario: &Scenario) {
    let pipeline = RenderHost::pipeline();
    let trace = Rc::new(RefCell::new(DrawTrace::new()));
    pipeline.borrow_mut().set_trace(Some(trace.clone()));
    pipeline.borrow_mut().begin_scene();
    WindowManager::draw();
    pipeline.borrow_mut().end_scene();
    pipeline.borrow_mut().present();
    pipeline.borrow_mut().set_trace(None);
    let full = std::env::var("C6_TRACE").is_ok();
    for line in trace.borrow().lines() {
        scenario.line(&if full {
            format!("draw: {line}")
        } else {
            format!("draw {:016x}", fnv(line))
        });
    }
}

fn response_type(text: &str) -> OfferResponseType {
    match text {
        "0" => OfferResponseType::None,
        "1" => OfferResponseType::Character,
        _ => OfferResponseType::Vendor,
    }
}

fn escape(text: &str) -> String {
    text.replace('\n', "\\n").replace('\r', "\\r")
}

fn text(spec: &str) -> Rc<FormattedText> {
    let text = FormattedText::new();
    let mut parts = spec.split(',');
    text.begin_mad_lib(StringId(number(parts.next().expect("no string id"))));
    for part in parts {
        let value = &part[2..];
        match part.as_bytes()[0] {
            b'S' => text.append_system(system(value)),
            b'B' => text.append_base(BaseId::from_nickname(Some(value))),
            b's' => text.append_string(StringId(number(value))),
            b'G' => text.append_good(GoodId::from_nickname(Some(value))),
            b'd' => text.append_int(number(value)),
            b'R' => text.append_reputation_instance(number(value)),
            b'F' => text.append_reputation_group(Reputation::get_id(value)),
            b'Z' => text.append_zone_id(id(value)),
            b'z' => text.append_zone_id(number(value)),
            b'I' => text.append_installation(number(value)),
            b'L' => text.append_loot(number(value)),
            b'!' => text.append_formatted_text(&self::text(&value.replace(';', ","))),
            b'N' => {
                let values: Vec<&str> = value.split('/').collect();
                let marker = FormattedTextNavigationMarker::new();
                marker.system.set(system(values[0]));
                marker.ids_name.set(StringId(number(values[1])));
                marker.position.set(position(&values[2..]));
                text.append_navigation_marker(&marker);
            }
            _ => panic!("there is no argument {part}"),
        }
    }
    text
}

fn visit_system(nickname: &str, visit: VisitState) {
    let system = Universe::get_system(system(nickname)).expect("no such system");
    set_visited(system.get_id().value, visit);
    let item = UniverseStarSystemSystemObject::new();
    for index in 0..system.get_object_count() {
        if system.get_object(index as i32, &item) {
            set_visited(id(&item.nickname.borrow()), visit);
        }
    }
    for entry in system.get_zones() {
        set_visited(entry.zone.get_id(), visit);
    }
}

fn find_object(scenario: &Scenario, name: &str) -> Rc<NeuroNetNavMapNavMapObject> {
    let map = map(scenario);
    if let Some((kind, index)) = name.split_once(':') {
        let marks = if kind == "waypoint" {
            &map.waypoint_marks
        } else {
            &map.objective_marks
        };
        return marks.borrow()[number::<usize>(index)]
            .clone()
            .expect("no such mark");
    }
    let id = id(name);
    let objects = map.objects.borrow();
    let is_named = |item: &&Rc<NeuroNetNavMapNavMapObject>| {
        item.object_id.get().value == id
            || (item.object_id.get() == ObjectId::none()
                && item
                    .system
                    .borrow()
                    .as_ref()
                    .is_some_and(|system| system.get_id().value == id))
    };
    objects
        .iter()
        .find(is_named)
        .cloned()
        .unwrap_or_else(|| panic!("there is no map object {name}"))
}

fn point_at(scenario: &Scenario, position: Vector) {
    let map = map(scenario);
    let place = map.to_map(&map.get_frame(), position);
    let (mut x, mut y, mut depth) = (0.0, 0.0, 0.0);
    map.map_camera.point_to_screen(
        &mut x,
        &mut y,
        &mut depth,
        Vector::new(place.x, place.y, NeuroNetNavMap::OVERLAY_DEPTH),
    );
    let point = Point {
        x: (x + 0.5).floor() as i32,
        y: (y + 0.5).floor() as i32,
    };
    Mouse::set_position(point);
    scenario.line(&format!("mouse {} {}", point.x, point.y));
}

fn system_text(system: Option<&Rc<dyn UniverseStarSystem>>) -> String {
    system.map_or("-".to_string(), |system| {
        format!("{:08x}", system.get_id().value)
    })
}

fn dump_map(scenario: &Scenario, m: &Rc<NeuroNetNavMap>) {
    let state = bits(&[
        m.moving.get(),
        m.fading.get(),
        m.dragging.get(),
        m.dragged.get(),
        m.popup_open.get(),
        m.drawn.get(),
        m.layout_pending.get(),
        m.blink.get(),
        m.panels_shown.get(),
        m.show_objectives.get(),
        m.marker_held.get(),
        NeuroNetNavMap::labels_shown(),
        m.list_sorted_by_name.get(),
        m.is_briefing_map.get(),
    ]);
    scenario.line(&format!(
        "map {} {} {} {} {} {state} {} {}",
        m.view.get() as i32,
        m.next_view.get() as i32,
        NeuroNetNavMap::map_mode() as i32,
        NeuroNetNavMap::reputation_filter().0,
        m.previous_mode.get() as i32,
        system_text(m.shown_system.borrow().as_ref()),
        system_text(m.requested_system.borrow().as_ref())
    ));
    scenario.line(&format!(
        "  view {} {} {} {} {} {} {} {} {}",
        f(m.zoom.get()),
        v(m.pan.get()),
        f(m.nav_map_scale.get()),
        f(m.move_progress.get()),
        f(m.move_time.get()),
        f(m.move_duration.get()),
        v(m.move_delta.get()),
        v(m.move_start_pan.get()),
        f(m.move_start_reach.get())
    ));
    scenario.line(&format!(
        "  pixels {} {} {} {} {} {}",
        v(m.map_pixel_corner.get()),
        v(m.map_pixel_size.get()),
        v(m.popup_system_point.get()),
        v(m.popup_window_point.get()),
        f(m.zoom_target_across.get()),
        f(m.zoom_target_down.get())
    ));
    scenario.line(&format!(
        "  rows {} {} {} {} {} {} {} {} {} {} {}",
        m.hovered_row.get(),
        m.first_row_entry.get(),
        m.first_list_entry.get(),
        m.listed_waypoint_count.get(),
        m.lane_frame.get(),
        f(m.lane_time.get()),
        f(m.blink_time.get()),
        m.unlit_system_index.get(),
        f(m.unlit_pick_time.get()),
        f(m.no_best_path_time.get()),
        f(m.group_request_time.get())
    ));
    for (index, o) in m.objects.borrow().iter().enumerate() {
        let transform = o
            .model
            .instance()
            .map_or(Transform::identity(), |instance| instance.transform());
        let mark = o
            .mark_number
            .get()
            .map_or("null".to_string(), |mark| mark.to_string());
        let color = &o.model.color;
        scenario.line(&format!(
            "  object {index} {} {} {:08x} {} {} {} {} {:02x} {mark} {} {} {} {} {} {} {} {} {} {} {} {} {}",
            o.kind.get() as i32,
            o.r#type.get().0,
            o.object_id.get().value,
            system_text(o.system.borrow().as_ref()),
            o.name_ids.get().0,
            o.infocard_ids.get().0,
            bits(&[o.shown.get(), o.marked.get(), o.label_marked.get()]),
            o.visit.get().0,
            o.waypoint_number.get(),
            v(o.position.get()),
            f(o.radius.get()),
            f(o.base_radius.get()),
            f(o.angle.get()),
            o.pulse_color.get().0,
            f(o.pulse.get()),
            f(o.pulse_speed.get()),
            f(color.r.get()),
            f(color.g.get()),
            f(color.b.get()),
            f(color.alpha.get()),
            window_dump::t(transform)
        ));
    }
    for zone in m.field_zones.borrow().iter() {
        scenario.line(&format!(
            "  zone {:08x} {:08x} {:02x}",
            zone.get_id(),
            zone.get_properties().0,
            NeuroNetNavMap::get_zone_visit(zone).0
        ));
    }
    for zone in m.objective_zones.borrow().iter() {
        scenario.line(&format!("  objective zone {zone:08x}"));
    }
}

fn join(indices: &[u16]) -> String {
    indices
        .iter()
        .map(u16::to_string)
        .collect::<Vec<_>>()
        .join(" ")
}

fn dump_lines(scenario: &Scenario, m: &Rc<NeuroNetNavMap>) {
    for lane in m.lanes.borrow().iter() {
        scenario.line(&format!("  lane {} {}", v(lane.start), v(lane.end)));
    }
    for jump in m.jumps.borrow().iter() {
        let (from, destination) = (
            system_text(jump.from.system.borrow().as_ref()),
            system_text(jump.destination.system.borrow().as_ref()),
        );
        scenario.line(&format!(
            "  jump {from} {destination} {}",
            jump.route.get() as i32
        ));
    }
    for label in m.labels.borrow().iter() {
        let index = m
            .objects
            .borrow()
            .iter()
            .position(|object| Rc::ptr_eq(object, &label.object))
            .map_or(-1, |index| index as i32);
        scenario.line(&format!(
            "  label {index} {} {} {} {}",
            f(label.x),
            f(label.y),
            f(label.width),
            f(label.height)
        ));
    }
    for (name, vertices, indices) in [
        ("lane", &m.lane_vertices, &m.lane_indices),
        ("field", &m.field_vertices, &m.field_indices),
    ] {
        if name == "field" {
            for batch in m.field_batches.borrow().iter() {
                scenario.line(&format!(
                    "  field batch {} {} {}",
                    batch.texture, batch.start, batch.index_count
                ));
            }
        }
        for vertex in vertices.borrow().iter() {
            scenario.line(&format!(
                "  {name} vertex {} {:08x} {} {}",
                v(vertex.position),
                vertex.color,
                f(vertex.texture_u),
                f(vertex.texture_v)
            ));
        }
        scenario.line(&format!("  {name} indices {}", join(&indices.borrow())));
    }
    for vertex in m.zone_shape_vertices.borrow().iter() {
        scenario.line(&format!(
            "  shape vertex {} {:08x}",
            v(vertex.position),
            vertex.color
        ));
    }
    scenario.line(&format!(
        "  shape indices {}",
        join(&m.zone_shape_indices.borrow())
    ));
}

fn dump_story(scenario: &Scenario) {
    scenario.line(&format!(
        "story {} {} {}",
        bits(&[
            NeuroNetStoryStar::last_objective_kept(),
            NeuroNetStoryStar::objective_shown_queued(),
            NeuroNet::keep_story_objectives()
        ]),
        f(NeuroNetStoryStar::quiet_time()),
        NeuroNetStoryStar::static_new_rank()
    ));
    dump_texts(scenario, "log", &NeuroNetStoryStar::mission_log());
    dump_texts(scenario, "objective", &NeuroNetStoryStar::objectives());
    dump_texts(scenario, "last", &[NeuroNetStoryStar::last_objective()]);
}

fn dump_texts(scenario: &Scenario, name: &str, texts: &[Rc<FormattedText>]) {
    for text in texts {
        let mut buffer = vec![0u16; NeuroNet::BUFFER_SIZE as usize];
        NeuroNetStoryStar::format_text(text, &mut buffer, 0, NeuroNet::BUFFER_SIZE, true);
        scenario.line(&format!(
            "  {name} {} {}",
            text.string_id.get().0,
            escape(&NeuroNetStoryStar::text_of(&buffer, 0))
        ));
    }
}
