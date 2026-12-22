use crate::Setup;
use crate::extras;
use crate::parts;
use crate::scenarios::*;
use crate::world::*;
use liberty_client::common::*;
use liberty_client::flight::*;
use liberty_client::interface::UserCommand;
use liberty_client::screens::Messaging;
use liberty_client::screens::Player;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Quaternion;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_game::common::notifications::*;
use liberty_game::common::*;
use liberty_game::server::DockHostResponse;
use liberty_game::server::space::ShipRequest;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;

struct Callback {
    answers: Cell<i32>,
}

impl Callback {
    fn answer(&self) -> bool {
        let answers = self.answers.get();
        self.answers.set(answers - 1);
        answers > 0
    }
}

impl IRequestCallback for Callback {
    fn dock_response(&self, r#type: ShipRequest, response: DockHostResponse, port: i32) -> bool {
        line(&format!("dock {} {} {port}", r#type.0, response.0));
        self.answer()
    }
    fn formation_response(&self, response: FormationRequestResult) -> bool {
        line(&format!("formation {}", response.0));
        self.answer()
    }
}

pub fn dump_messages() {
    let messages = Messaging::with_static_messages(RefCell::take).unwrap_or_default();
    if !messages.is_empty() {
        line(&format!(
            "said {}",
            messages
                .iter()
                .map(|message| format!("{:08x}", message.line))
                .collect::<Vec<_>>()
                .join(" ")
        ));
    }
}

fn key(command: UserCommand, equipment: u16, mode: ActivateMode, target: ObjectId) {
    let key = ShipKeyCommand::new();
    key.event.set(command);
    key.equipment.set(equipment);
    key.mode.set(mode);
    key.target.set(target);
    key.sub_target.set(SubObjectIds::NONE);
    line(&format!(
        "key {} {}",
        command.0,
        b(Space::handle_key_command(&key))
    ));
    dump_sent();
    dump_messages();
}

fn key_only(command: UserCommand) {
    key(command, 0, ActivateMode::Off, ObjectId::none());
}

pub fn run(setup: &Setup, scenario: &str) {
    match scenario {
        "control" => control(setup),
        "notices" => notices(setup),
        "land" => land(setup),
        "views" => views(setup),
        "parts" => parts::run(setup),
        "asteroids" => asteroids(setup),
        "music" => music(setup),
        _ => extras::run(setup, scenario),
    }
}

fn group_text() {
    line(&format!(
        "group [{}]",
        WeaponGroups::instance()
            .server_text
            .borrow()
            .replace('\n', "|")
    ));
}

fn same(first: Option<Rc<dyn ClientGameObject>>, second: &Rc<dyn ClientGameObject>) -> i32 {
    b(same_client_object(first.as_ref(), Some(second)))
}

fn control(setup: &Setup) {
    enter(setup, "li01", open_space());
    create_ship(
        0x201,
        "pi_fighter",
        "fc_lr_pi_fighter_loadout01",
        "fc_lr_grp",
        open_space() + Vector::new(10.0, 0.0, -300.0),
        0.0,
    );
    create_ship(
        0x202,
        "li_fighter",
        "MSN01b_Epsilon",
        "li_n_grp",
        open_space() + Vector::new(-150.0, 20.0, -200.0),
        0.4,
    );
    let player = player_ship();
    let player_client: Rc<dyn ClientGameObject> = player.clone();
    let enemy = find(0x201, ObjectKind::Ship).expect("the enemy");
    let friend_client = find(0x202, ObjectKind::Ship).expect("the friend");
    let friend = friend_client.require_client::<ClientShip>();
    let all = ids(&common(&player_client), EquipType::All);
    let guns = ids(&common(&player_client), EquipType::Gun);
    Space::instance().active.set(true);
    third_person();
    let groups = WeaponGroups::instance();
    let player_object: Rc<dyn SpaceObject> = player.clone();
    let friend_object: Rc<dyn SpaceObject> = friend.clone();
    groups.set_ship(Some(&player_object));
    let modes = [
        ActivateMode::Off,
        ActivateMode::On,
        ActivateMode::Toggle,
        ActivateMode::Alone,
    ];
    play(150, true, 25, |tick| {
        dump_messages();
        if tick < all.len() as i32 {
            key(
                UserCommand::ActivateItem,
                all[tick as usize],
                modes[tick as usize % 4],
                ObjectId::none(),
            );
        }
        match tick {
            40 => key(UserCommand::SetTarget, 0, ActivateMode::Off, enemy.get_id()),
            41 => key_only(UserCommand::FireForward),
            42 => key_only(UserCommand::NextItem),
            43 => key_only(UserCommand::PreviousItem),
            44 => key_only(UserCommand::None),
            45 => key_only(UserCommand::Radio),
            46 => player.fire_failed(),
            47 => line(&format!(
                "nearest {}",
                player
                    .find_nearest_enemy()
                    .map_or("-".to_string(), |nearest| format!(
                        "{:08x}",
                        nearest.get_id().value
                    ))
            )),
            48 => {
                groups.store(1);
                for gun in &guns {
                    player.toggle_item(*gun, false, Player::client_id());
                }
                groups.store(2);
                line(&format!(
                    "found {} {} {}",
                    groups.find(1),
                    groups.find(2),
                    groups.find(3)
                ));
                group_text();
            }
            49 => {
                groups.activate(1);
                groups.add_weapon(2, "HpWeapon09");
                groups.add_weapon(2, "hpweapon09");
                groups.add_weapon(7, "HpWeapon09");
                group_text();
                groups.remove_weapon(Some("HPWEAPON01"));
                group_text();
                let mut found = [0; 8];
                let count = groups.get_weapons(1, &mut found, 8);
                let text = join(&found);
                line(&format!(
                    "weapons {count} {text} {} {}",
                    groups.get_weapons(1, &mut found, 2),
                    groups.get_weapons(9, &mut found, 8)
                ));
            }
            50 => {
                for text in [
                    "wg = 1, HpWeapon01\nwg = 1, HpWeapon02\nwg = 12, HpTurret01\n\n",
                    "",
                    "wg=3,HpA b\r\nwg = 3 , HpB\n",
                    "\nwg = 1, x",
                    "wg = 4",
                    "wg = 99999999999, HpC\nabc",
                    "wg = 5, \nwg = 6, Hp\n",
                ] {
                    groups.set_from_server_text(text);
                    let entries: Vec<String> = groups
                        .groups
                        .borrow()
                        .iter()
                        .map(|group| {
                            format!("{}:{}", group.id.get(), group.hardpoints.borrow().join(","))
                        })
                        .collect();
                    line(&format!("text {}", entries.join(";")));
                }
                groups.clear();
            }
            51 => {
                *player.request_callback.borrow_mut() = Some(Rc::new(Callback {
                    answers: Cell::new(20),
                }));
                for r#type in [ShipRequest::Dock, ShipRequest::Lane, ShipRequest::Formation] {
                    for response in [
                        DockHostResponse::Hostile,
                        DockHostResponse::AccessDenied,
                        DockHostResponse::DockDenied,
                        DockHostResponse::DockInUse,
                        DockHostResponse::ProceedDock,
                        DockHostResponse::Dock,
                    ] {
                        player.dock_returned(r#type, response, response.0);
                        dump_messages();
                    }
                }
            }
            52 => {
                for response in [
                    FormationRequestResult::Joined,
                    FormationRequestResult::AlreadyMember,
                    FormationRequestResult::ShipNotFound,
                    FormationRequestResult::LeaderNotFound,
                    FormationRequestResult::NoFreePosition,
                    FormationRequestResult::Refused,
                    FormationRequestResult::LeaderDocking,
                ] {
                    player.formation_returned(response);
                }
            }
            53 => {
                player.request_event(
                    ShipRequest::Dock,
                    enemy.get_id(),
                    friend.get_id(),
                    true,
                    Some(Rc::new(Callback {
                        answers: Cell::new(0),
                    })),
                );
                player.request_cancel(ShipRequest::Dock, enemy.get_id());
                player.report_launch_complete(friend.get_id());
                player.report_jump_in_complete(CurrentSystem::get_id());
                player.request_dock_cancel(DockCancelReason::GaveUp);
                player.play_jettison_sound();
            }
            54 => {
                let cargo = ids(&common(&player_client), EquipType::Cargo);
                line(&format!("cargo {}", join(&cargo)));
                if let Some(first) = cargo.first() {
                    player.jettison_cargo(*first, 2, Player::client_id());
                    line(&format!(
                        "use {}",
                        player.use_item(*first, 1, Player::client_id()) as i32
                    ));
                }
            }
            55 => {
                player.set_formation_leader(Some(&friend_object));
                player.set_formation_offset(Vector::new(10.0, 5.0, 0.0));
                friend.add_formation_follower(Some(&player_object));
                friend.remove_formation_follower(Some(&player_object));
                player.set_formation_leader(None);
                player.set_nudge_vector(Vector::new(0.0, 0.5, 0.0));
                player.set_strafe_direction(StrafeDirection::Right);
            }
            60 => {
                PlayerControls::set_throttle(2.0);
                line(&format!(
                    "controls {} {}{}",
                    f(PlayerControls::get_throttle()),
                    b(PlayerControls::is_cruise_engaged()),
                    b(PlayerControls::is_engine_active())
                ));
                PlayerControls::set_auto_level(false);
                PlayerControls::set_auto_avoidance(false);
                PlayerControls::set_turn_sensitivity(0.4);
                PlayerControls::set_direction(1.0, 0.5, 0.0);
            }
            80 => {
                PlayerControls::set_brake_reverse(true);
                PlayerControls::reset_direction();
            }
            90 => {
                PlayerControls::set_brake_reverse(false);
                PlayerControls::set_throttle(0.0);
                line(&format!(
                    "standing {} {} {} text {}",
                    enemy.get_standing() as i32,
                    friend.get_standing() as i32,
                    enemy.get_standing() as i32,
                    b(player.text_valid())
                ));
                player.set_text_valid(true);
                let enemy_reader: Rc<dyn ReadOnlySpaceObject> = enemy.clone();
                line(&format!(
                    "text {} found {} {} {} {} {}",
                    b(player.text_valid()),
                    same(
                        ObjectDatabase::find_by_reputation(0x201, ObjectKind::Any),
                        &enemy
                    ),
                    b(ObjectDatabase::find_by_reputation(0x201, ObjectKind::Solar).is_none()),
                    same(
                        ObjectDatabase::find_kind(
                            Some(&enemy.required_common_object()),
                            ObjectKind::Any
                        ),
                        &enemy
                    ),
                    b(
                        ObjectDatabase::find_object_kind(Some(&enemy_reader), ObjectKind::Solar)
                            .is_none()
                    ),
                    b(same_client_object(
                        ObjectDatabase::instance()
                            .find_object(ObjectId::new(0x202))
                            .as_ref(),
                        Some(&friend_client)
                    ))
                ));
                let name = WString::new();
                let simple = enemy.required_common_object().as_simple_object();
                line(&format!(
                    "names {} {} {} {}",
                    ObjectNames::get_name_resource_id(simple.as_ref()).0,
                    ObjectNames::get_name_resource_id(None).0,
                    ObjectNames::get_pilot_name(simple.as_ref(), &name),
                    name.required_text()
                ));
            }
            95 => {
                ContactEntry::set_list_position(player.get_position());
                ContactEntry::set_list_target_id(enemy.get_id());
                for each in [&enemy, &friend_client, &player_client] {
                    let object: Rc<dyn SpaceObject> = each.clone();
                    let entry = ContactEntry::new(
                        ContactKind::default(),
                        Some(&object),
                        5.0,
                        ObjectId::none(),
                        0,
                    );
                    line(&format!(
                        "contact {} {:08x} {} {}",
                        f(entry.distance.get()),
                        entry.object_id.get().value,
                        b(ContactEntry::list_target_found()),
                        b(ContactEntry::matches(&entry, enemy.get_id(), true))
                    ));
                    entry.delete();
                }
                let object: Rc<dyn SpaceObject> = enemy.clone();
                let mark = LeadMark::new(
                    Some(&object),
                    Vector::new(1.0, 2.0, 3.0),
                    Vector::new(4.0, 5.0, 0.0),
                );
                line(&format!(
                    "mark {:08x} {} {}",
                    mark.required_object().get_id().value,
                    v(mark.lead),
                    v(mark.screen_position.get())
                ));
                mark.delete();
            }
            100 => {
                let mut ring = ObjectId::none();
                let first = find_solar(ObjectType::TradelaneRing, |solar| {
                    let mut next = ObjectId::none();
                    solar.traverse_rings(&mut next, true) == ObjectResult::Ok
                });
                first.traverse_rings(&mut ring, true);
                let entrance: Rc<dyn ReadOnlySpaceObject> = first;
                let exit = ObjectDatabase::find_by_id(ring, ObjectKind::Solar)
                    .map(|solar| solar as Rc<dyn ReadOnlySpaceObject>);
                line(&format!(
                    "lane {}",
                    player.go_tradelane(Some(&entrance), exit.as_ref(), true) as i32
                ));
            }
            101 => player.stop_tradelane(),
            110 => {
                let ignitions = common(&friend_client)
                    .equipped_archetype()
                    .archetype_equipped_object_base()
                    .fuse_ignitions
                    .base
                    .borrow()
                    .clone();
                for ignition in ignitions {
                    friend.light_fuse(
                        player.get_id(),
                        ignition.fuse.get(),
                        SubObjectIds::ROOT,
                        0.0,
                        20.0,
                    );
                    line(&format!("burning {}", b(friend.is_fuse_burning())));
                    friend.unlight_fuse(ignition.fuse.get(), SubObjectIds::ROOT, 0.5);
                    line(&format!("burning {}", b(friend.is_fuse_burning())));
                }
            }
            _ => {}
        }
    });
}

fn notices(setup: &Setup) {
    enter(setup, "li01", open_space());
    create_ship(
        0x201,
        "pi_fighter",
        "fc_lr_pi_fighter_loadout01",
        "fc_lr_grp",
        open_space() + Vector::new(10.0, 0.0, -300.0),
        0.0,
    );
    let ships = [
        player_ship() as Rc<dyn ClientEquippedObject>,
        find(0x201, ObjectKind::Ship)
            .expect("the enemy")
            .require_client_equipped_object(),
    ];
    third_person();
    let notices: [Rc<dyn Notification>; 21] = [
        EquipActivatedNotification::new(),
        EquipDeactivatedNotification::new(),
        EquipActivatedNotification::new(),
        ShieldOfflineNotification::new(),
        UpdateShieldHealthNotification::new(),
        SetShieldInternalNotification::new(false),
        SetShieldInternalNotification::new(true),
        NotEnoughPowerNotification::new(),
        CountermeasureAutoFireNotification::new(),
        EquipDecayedNotification::new(),
        CargoDecayedNotification::new(),
        BayDoorsNotification::new(true),
        BayDoorsNotification::new(false),
        TractorRefusedNotification::new(TractorFailureCode::Ok),
        TractorRefusedNotification::new(TractorFailureCode::NoTarget),
        TractorRefusedNotification::new(TractorFailureCode::OutOfRange),
        CruiseStateNotification::new(EngineEquipCruiseState::Disrupted),
        CruiseStateNotification::new(EngineEquipCruiseState::Charging),
        CruiseStateNotification::new(EngineEquipCruiseState::Charged),
        CruiseStateNotification::new(EngineEquipCruiseState::Off),
        RemoveShieldGeneratorNotification::new(),
    ];
    let count = notices.len() as i32;
    play(count * 4 + 40, true, 8, |tick| {
        if tick % 4 != 0 || tick / 4 >= count {
            return;
        }
        let notice = &notices[(tick / 4) as usize];
        line(&format!("notice {}", tick / 4));
        for ship in &ships {
            ship.notify(notice);
            let equipment = ship
                .client_equipped_object_base()
                .client_equipment
                .borrow()
                .clone();
            for equipment in equipment {
                equipment.notify(notice);
            }
        }
        dump_messages();
        dump_sent();
    });
}

fn land(setup: &Setup) {
    enter(setup, "li01", open_space());
    let station = find_solar(ObjectType::Station, |solar| solar.has_dock_hardpoints());
    let station_client: Rc<dyn ClientGameObject> = station.clone();
    create_ship(
        0x201,
        "li_fighter",
        "MSN01b_Epsilon",
        "li_n_grp",
        station.get_position() + Vector::new(0.0, 200.0, 900.0),
        0.0,
    );
    beam(
        &(player_ship() as Rc<dyn ClientGameObject>),
        station.get_position() + Vector::new(300.0, 100.0, 1200.0),
        0.0,
    );
    let other = find(0x201, ObjectKind::Ship)
        .expect("the other ship")
        .require_client::<ClientShip>();
    HudStatus::set_unset_instance();
    let space = Space::instance();
    space.active.set(true);
    third_person();
    let mut home = BaseId::none();
    station.get_dock_target(&mut home);
    let mut view = Transform::identity();
    for dock in 0..4 {
        let found = ClientShip::get_dock_camera(&station_client, dock, &mut view);
        line(&format!(
            "station {:08x} base {:08x} camera {dock} {} {}",
            station.get_id().value,
            home.value,
            b(found),
            t(view)
        ));
    }
    play(330, true, 15, |tick| {
        if tick == 5 {
            player_ship().land(Some(&station_client), home);
            other.land(Some(&station_client), home);
        }
        if (91..105).contains(&tick) {
            line(&format!(
                "pending {:08x} letterbox {} docking {}",
                space.pending_base.get().value,
                b(Letterbox::is_on()),
                b(Space::is_docking_view())
            ));
        }
        if tick == 150 {
            player_ship().launch(Some(&station_client), 0);
        }
        if tick == 250 {
            player_ship().arrive_from_airlock(
                open_space(),
                Matrix3::from_quaternion(Quaternion::new(0.8, 0.0, 0.6, 0.0)),
            );
            let gate: Rc<dyn ClientGameObject> = find_solar(ObjectType::JumpGate, |_| true);
            player_ship().leave_through(&gate);
            line(&format!("leave {:08x}", space.pending_system.get().value));
            space.pending_system.set(SystemId::none());
        }
    });
}

const VIEWS: [&str; 10] = [
    "first_person",
    "third_person",
    "turret",
    "rearview",
    "player",
    "death",
    "static",
    "docking",
    "nowhere",
    "player",
];

fn views(setup: &Setup) {
    enter(setup, "li01", open_space());
    create_ship(
        0x201,
        "pi_fighter",
        "fc_lr_pi_fighter_loadout01",
        "fc_lr_grp",
        open_space() + Vector::new(100.0, 30.0, -400.0),
        0.8,
    );
    HudStatus::set_unset_instance();
    let space = Space::instance();
    space.active.set(true);
    Space::set_view("player");
    let view = Transform::new(
        Matrix3::from_quaternion(Quaternion::new(0.8, 0.0, 0.6, 0.0)),
        player_ship().get_position() + Vector::new(20.0, 30.0, 100.0),
    );
    play(420, false, 20, |tick| {
        if tick % 10 == 0 && tick / 10 < VIEWS.len() as i32 {
            let name = VIEWS[(tick / 10) as usize];
            Space::set_view(name);
            line(&format!(
                "view {name} {}{} {} {}",
                b(Space::is_inside()),
                b(Space::is_docking_view()),
                b(Mouse::is_enabled()),
                space.last_inside_view.get() as i32
            ));
        }
        match tick {
            110 => Space::set_static_camera(view),
            120 => {
                Space::set_docking_camera(view);
                Space::set_camera_cut();
            }
            125 => Space::fade_out_docking_camera(0.2),
            140 => {
                let object =
                    find(0x201, ObjectKind::Ship).map(|object| object as Rc<dyn SpaceObject>);
                Space::set_script_camera(
                    object.as_ref(),
                    Some(view),
                    Some("missions\\m01a\\m01a_01.thn"),
                );
                line(&format!(
                    "script {} {}{}",
                    b(Space::is_script_camera_set()),
                    b(space.script.camera_entity.borrow().is_some()),
                    b(space.script.object_entity.borrow().is_some())
                ));
            }
            300 => {
                Space::set_view("player");
                space.update_docking();
                space.launch_hold.set(true);
                space.script_camera_set.set(false);
                space.update_docking();
                use liberty_client::bases::GameEnvironment;
                space.refresh_view();
                assert!(
                    space
                        .required_camera()
                        .game_camera_base()
                        .base
                        .screen_pane
                        .get()
                        == liberty_client::common::DisplayManager::window_pane()
                );
            }
            310 => {
                Space::set_view("first_person");
                Space::start_death_view();
                let exclusion = common(&(player_ship() as Rc<dyn ClientGameObject>))
                    .equipped_object_base()
                    .control_exclusion
                    .get();
                line(&format!(
                    "dying {} {} {}{}{}",
                    f(space.death.max_speed.get()),
                    f(space.death.time_left.get()),
                    b(exclusion.behavior()),
                    b(exclusion.scripted()),
                    b(exclusion.player())
                ));
            }
            _ => {}
        }
    });
}

fn music(setup: &Setup) {
    enter(setup, "li01", open_space());
    create_ship(
        0x202,
        "li_fighter",
        "MSN01b_Epsilon",
        "li_n_grp",
        open_space() + Vector::new(-150.0, 20.0, -200.0),
        0.4,
    );
    third_person();
    GameConstants::set_music_cross_fade_delay(1.0);
    let hurt = |target: u32, inflictor: u32| {
        let list = DamageList::new();
        list.inflictor_id.set(ObjectId::new(inflictor));
        CurrentSystem::on_ship_damaged(&find(target, ObjectKind::Ship).expect("the target"), &list);
    };
    for number in 0..700 {
        match number {
            60 => create_ship(
                0x201,
                "pi_fighter",
                "fc_lr_pi_fighter_loadout01",
                "fc_lr_grp",
                open_space() + Vector::new(10.0, 0.0, -300.0),
                0.0,
            ),
            200 => hurt(0x101, 0x201),
            210 => hurt(0x202, 0x101),
            260 => hurt(0x201, 0x101),
            350 => CurrentSystem::set_music_override(1, 2, 3, 0, 0.5, true),
            420 => CurrentSystem::set_music_override(1, 2, 3, 4, 0.5, false),
            500 => CurrentSystem::clear_music_override(),
            560 => {
                CurrentSystem::on_player_fired(ObjectId::new(0x101));
                let target =
                    find(0x201, ObjectKind::Ship).map(|object| object as Rc<dyn SpaceObject>);
                player_ship().set_target(target.as_ref(), SubObjectIds::NONE, Player::client_id());
            }
            600 => {
                CurrentSystem::on_player_fired(ObjectId::new(0x101));
                CurrentSystem::on_player_fired(ObjectId::new(0x202));
            }
            640 => {
                let voice = NicknameId::create(Some("NNVoice"));
                let voice_line = NicknameId::create(Some("dock_granted"));
                CurrentSystem::preload_voice_line(voice, voice_line);
                line(&format!(
                    "voice {}{}",
                    b(CurrentSystem::is_voice_line_preloaded(voice, voice_line)),
                    b(CurrentSystem::is_voice_line_preloaded(voice, 5))
                ));
                CurrentSystem::release_archetypes();
                line(&format!(
                    "voice {}",
                    b(CurrentSystem::is_voice_line_preloaded(voice, voice_line))
                ));
                CurrentSystem::set_collision_delay(3.0);
                let ship = player_ship().required_common_object();
                let collide = || {
                    line(&format!(
                        "collide {}{}",
                        b(CurrentSystem::collision_filter(Some(&ship), None)),
                        b(CurrentSystem::collision_filter(None, None))
                    ))
                };
                collide();
                FrameTiming::set_total_time(FrameTiming::total_time() + 5.0);
                collide();
            }
            _ => {}
        }
        tick(STEP, false);
        dump_music();
    }
    dump_sent();
}

fn asteroids(setup: &Setup) {
    enter(setup, "li01", open_space());
    third_person();
    let mut asteroids: Vec<Rc<ClientAsteroidDynamicAsteroid>> = Vec::new();
    for archetype in every(Archetype::enumerate_dynamic_asteroids)
        .into_iter()
        .take(6)
    {
        archetype.load();
        let asteroid = ClientAsteroidDynamicAsteroid::new(None);
        asteroid.make_common_object(&archetype);
        archetype.required_client_object().load();
        MaterialHookups::hook_up_instance(asteroid.get_instance().as_ref());
        let parameters = Rc::new_cyclic(|this| DynamicAsteroidCreateParameters {
            this: this.clone(),
            system: CurrentSystem::get_id(),
        });
        asteroid
            .required_common_object()
            .downcast::<DynamicAsteroid>()
            .expect("a dynamic asteroid")
            .initialize(&parameters);
        asteroid.on_created();
        asteroid.start_effect(&archetype);
        asteroid.place(
            player_ship().get_position()
                + Vector::new(30.0 * asteroids.len() as f32 - 60.0, 5.0, -120.0),
            5.0,
            1.0,
        );
        asteroid.alive.set(true);
        asteroid.set_strength(0.7);
        ObjectDatabase::add(&(asteroid.clone() as Rc<dyn ClientGameObject>));
        asteroids.push(asteroid);
        line(&format!(
            "asteroid {:08x}",
            archetype.archetype_root_base().nickname.get().id
        ));
    }
    let guns = ids(
        &common(&(player_ship() as Rc<dyn ClientGameObject>)),
        EquipType::Gun,
    );
    play(120, false, 10, |tick| {
        if tick == 2 {
            for gun in &guns {
                player_ship().toggle_item(*gun, true, Player::client_id());
            }
        }
        if (5..60).contains(&tick) && tick % 5 == 0 && !asteroids.is_empty() {
            player_ship().fire_weapons(
                &guns,
                guns.len() as u32,
                Some(asteroids[tick as usize / 5 % asteroids.len()].get_position()),
                Player::client_id(),
            );
        }
        if tick == 70
            && let Some(first) = asteroids.first()
        {
            first.explode(None);
        }
        if tick % 10 == 0 {
            for asteroid in &asteroids {
                dump_object(&(asteroid.clone() as Rc<dyn ClientGameObject>), false);
                line(&format!(
                    "  alive {} {}",
                    b(asteroid.alive.get()),
                    instance_text(&asteroid.effect)
                ));
            }
        }
    });
}

pub fn every(enumerate: fn(&Rc<dyn ArchetypeIArchetypeEnumerator>)) -> Vec<Rc<dyn ArchetypeRoot>> {
    let list = Rc::new(RefCell::new(Vec::new()));
    let target = list.clone();
    ClientArchetypeCensus::for_each_archetype(
        enumerate,
        Rc::new(move |archetype| target.borrow_mut().push(archetype.clone())),
    );
    list.take()
}
