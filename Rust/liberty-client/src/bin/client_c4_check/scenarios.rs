use crate::Setup;
use crate::more;
use crate::world::*;
use liberty_client::common::*;
use liberty_client::flight::*;
use liberty_client::screens::Player;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Quaternion;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_files::DataFolder;
use liberty_game::common::notifications::Notification;
use liberty_game::common::notifications::SystemGateNotification;
use liberty_game::common::*;
use liberty_game::server::BurnFusePacket;
use liberty_game::server::CreateGuidedPacket;
use liberty_game::server::CreateLootItem;
use liberty_game::server::CreateLootPacket;
use liberty_game::server::CreateMinePacket;
use liberty_game::server::DestroyObjectPacket;
use liberty_game::server::DestroyType;
use liberty_game::server::FireWeaponRequest;
use liberty_game::server::IClient;
use liberty_game::server::SimpleObjectUpdateInfo;
use liberty_game::server::SystemSwitchOutPacket;
use liberty_game::server::space::LootKind;
use std::rc::Rc;

pub const STEP: f32 = 1.0 / 30.0;

pub fn player_ship() -> Rc<ClientShip> {
    Space::get_player()
        .expect("a player")
        .require_client::<ClientShip>()
}

pub fn light_list() -> String {
    let mut lights = Vec::new();
    let mut light = GameLightBase::lights().head.borrow().clone();
    while let Some(current) = light {
        lights.push(light_text(Some(&*current)));
        light = current.game_light_base().next.borrow().clone();
    }
    lights.join(" ")
}

fn yaw_quaternion(yaw: f32) -> Quaternion {
    Quaternion::new((yaw * 0.5).cos(), 0.0, (yaw * 0.5).sin(), 0.0)
}

pub fn beam(client: &Rc<dyn ClientGameObject>, position: Vector, yaw: f32) {
    client.required_common_object().beam_object(
        position,
        Matrix3::from_quaternion(yaw_quaternion(yaw)),
        false,
    );
}

pub fn ids(equipped: &Rc<dyn EquippedObject>, types: EquipType) -> Vec<u16> {
    equipped
        .equipped_object_base()
        .equip_manager
        .equipment(types, false)
        .map(|equipment| equipment.get_id())
        .collect()
}

pub fn common(client: &Rc<dyn ClientGameObject>) -> Rc<dyn EquippedObject> {
    client
        .required_common_object()
        .as_equipped_object()
        .expect("an equipped object")
}

pub fn enter(setup: &Setup, system: &str, position: Vector) {
    load_system(setup, system);
    set_player("li_elite", "li_n_li_elite_loadout01");
    beam(&(player_ship() as Rc<dyn ClientGameObject>), position, 0.0);
    let cockpit = DataFolder::path("cockpits\\liberty\\l_elite.ini");
    let space = Space::instance();
    space.first_person.load(&cockpit);
    space.third_person.load(&cockpit);
    space.turret.load(&cockpit);
    space.rear_view.load(&cockpit);
    space.load_cameras();
    dump_sent();
}

pub fn play(ticks: i32, detail: bool, dump_every: i32, mut before: impl FnMut(i32)) {
    for number in 0..ticks {
        before(number);
        let dump = number % dump_every == 0;
        line(&format!("tick {number}"));
        tick(STEP, dump);
        dump_camera();
        dump_music();
        dump_lists();
        dump_sent();
        if dump {
            dump_objects(&MOVING, detail);
        }
    }
}

pub fn camera(camera: Rc<dyn GameCamera>) {
    Space::instance().switch_camera(Some(camera), false);
}

pub fn third_person() {
    camera(Space::instance().third_person.clone());
}

pub fn open_space() -> Vector {
    Vector::new(-30000.0, 2000.0, -25000.0)
}

pub fn join(values: &[u16]) -> String {
    values
        .iter()
        .map(u16::to_string)
        .collect::<Vec<_>>()
        .join(",")
}

pub fn find(id: u32, kind: ObjectKind) -> Option<Rc<dyn ClientGameObject>> {
    ObjectDatabase::find_by_id(ObjectId::new(id), kind)
}

pub fn run(setup: &Setup, scenario: &str) {
    match scenario {
        "solars" => {
            for system in ["li01", "li02", "br01"] {
                line(&format!("system {system}"));
                load_system(setup, system);
                let color = CurrentSystem::get_background_color();
                let ambient = CurrentSystem::get_ambient();
                line(&format!(
                    "color {},{},{} ambient {},{},{} far {} music {:08x} {:08x} {:08x}",
                    color.r,
                    color.g,
                    color.b,
                    ambient.r,
                    ambient.g,
                    ambient.b,
                    f(CameraDistances::static_far_distance()),
                    CurrentSystem::music_space(),
                    CurrentSystem::music_danger(),
                    CurrentSystem::music_battle()
                ));
                line(&format!(
                    "large {} solars {} lights {}",
                    large_count(),
                    ObjectDatabase::list(ObjectKind::Solar).count.get(),
                    light_list()
                ));
                dump_objects(&[ObjectKind::Solar], true);
                CurrentSystem::unload(None);
                line(&format!(
                    "left {} {}",
                    ObjectDatabase::list(ObjectKind::Solar).count.get(),
                    large_count()
                ));
            }
        }
        "ships" => ships(setup),
        "engine" => {
            enter(setup, "li01", open_space());
            third_person();
            play(260, true, 10, engine);
        }
        "combat" => combat(setup),
        "damage" => damage(setup),
        "cameras" => cameras(setup),
        "lanes" => lanes(setup),
        "jump" => jump(setup),
        "tour" => tour(setup),
        "unload" => {
            enter(setup, "li01", open_space());
            third_person();
            play(5, true, 1, |_| {});
            Space::set_pending_system(Universe::get_system_id(Some("li02")));
            Space::instance().switch_camera(None, false);
            CurrentSystem::unload(Space::get_player().as_ref());
            dump_objects(&[ObjectKind::Ship, ObjectKind::Solar], true);
        }
        _ => more::run(setup, scenario),
    }
}

fn large_count() -> usize {
    ObjectDatabase::with_large_objects(|objects| objects.borrow().len())
}

pub fn engine(tick: i32) {
    match tick {
        5 => PlayerControls::set_throttle(0.6),
        30 => PlayerControls::set_direction(0.5, -0.25, 0.1),
        60 => {
            PlayerControls::set_direction(0.0, 0.0, 0.0);
            PlayerControls::set_cruise(true);
        }
        200 => PlayerControls::set_cruise(false),
        210 => PlayerControls::set_afterburner(true),
        230 => {
            PlayerControls::set_afterburner(false);
            PlayerControls::strafe_burst(StrafeDirection::Left);
        }
        240 => PlayerControls::set_engine_engaged(false),
        _ => {}
    }
}

const SHIPS: [(&str, &str, &str); 10] = [
    ("li_fighter", "MSN01b_Epsilon", "li_n_grp"),
    ("pi_fighter", "fc_lr_pi_fighter_loadout01", "fc_lr_grp"),
    ("pi_freighter", "fc_lr_pi_freighter_loadout01", "fc_lr_grp"),
    ("bw_elite", "fc_ou_bw_elite_loadout02", "fc_ou_grp"),
    ("ku_elite", "ku_n_ku_elite_loadout01", "ku_n_grp"),
    ("li_cruiser", "li_n_li_cruiser", "li_n_grp"),
    ("li_dreadnought", "li_n_li_dreadnought", "li_n_grp"),
    ("ge_transport", "ge_transport", "co_ss_grp"),
    ("ge_train", "co_ge_train_loadout01", "co_ss_grp"),
    ("no_fighter", "no_fighter_loadout01", "fc_n_grp"),
];

fn ships(setup: &Setup) {
    load_system(setup, "li01");
    set_player("li_elite", "li_n_li_elite_loadout01");
    beam(
        &(player_ship() as Rc<dyn ClientGameObject>),
        open_space(),
        0.0,
    );
    let mut id = 0x200;
    for (ship, loadout, faction) in SHIPS {
        if Loadout::get(Loadout::get_id(Some(loadout))).is_none()
            || !Archetype::get_ship_id(IdString::new_name(Some(ship))).is_valid()
        {
            line(&format!("missing {ship} {loadout}"));
            continue;
        }
        create_ship(
            id,
            ship,
            loadout,
            faction,
            open_space() + Vector::new(0.0, 0.0, -200.0 * (id - 0x1ff) as f32),
            0.3,
        );
        id += 1;
    }
    dump_objects(&[ObjectKind::Ship], true);
    third_person();
    play(20, true, 5, |_| {});
}

fn equipment_id(name: &str) -> ArchetypeId {
    Archetype::get_equipment_id(IdString::new_name(Some(name)))
}

fn destroy(id: u32, destruction: DestroyType) {
    let packet = DestroyObjectPacket::new();
    packet.id.set(ObjectId::new(id));
    packet.destruction.set(destruction);
    client().send_destroy_object(Player::client_id(), &packet);
}

fn combat(setup: &Setup) {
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
    let enemy = find(0x201, ObjectKind::Ship).expect("the enemy");
    let friend = find(0x202, ObjectKind::Ship).expect("the friend");
    let guns = ids(
        &common(&(player.clone() as Rc<dyn ClientGameObject>)),
        EquipType::Gun,
    );
    let enemy_guns = ids(&common(&enemy), EquipType::Gun);
    line(&format!("guns {} | {}", join(&guns), join(&enemy_guns)));
    third_person();
    let missile = equipment_id("missile01_mark01_ammo");
    let mine = equipment_id("mine01_mark01_ammo");
    let flare = equipment_id("ge_s_cm_01_ammo");
    line(&format!(
        "ammo {}{}{}",
        b(missile.is_valid()),
        b(mine.is_valid()),
        b(flare.is_valid())
    ));
    play(220, true, 10, |tick| {
        if tick == 5 {
            let target: Rc<dyn SpaceObject> = enemy.clone();
            player.set_target(Some(&target), SubObjectIds::NONE, Player::client_id());
            for gun in &guns {
                player.toggle_item(*gun, true, Player::client_id());
            }
        }
        if (10..80).contains(&tick) && tick % 4 == 0 {
            player.fire_weapons(
                &guns,
                guns.len() as u32,
                Some(enemy.get_position()),
                Player::client_id(),
            );
        }
        if (30..90).contains(&tick) && tick % 6 == 0 {
            let request = FireWeaponRequest::new();
            request.object.set(enemy.get_id());
            request.target.set(player.get_position());
            request.hardpoint_ids.borrow_mut().extend(&enemy_guns);
            client().send_fire_weapon(Player::client_id(), &request);
        }
        if tick == 100 && missile.is_valid() {
            let packet = CreateGuidedPacket::new();
            packet.id.set(ObjectId::new(0x301));
            packet.archetype_id.set(missile);
            packet
                .position
                .set(enemy.get_position() + Vector::new(0.0, 0.0, 40.0));
            packet.orientation.set(Quaternion::new(0.0, 0.0, 1.0, 0.0));
            packet.target_id.set(player.get_id());
            packet.target_sub_object.set(SubObjectIds::ROOT);
            packet.owner_id.set(enemy.get_id());
            packet.launcher_id.set(enemy_guns[0]);
            client().send_create_guided(Player::client_id(), &packet);
        }
        if tick == 110 && mine.is_valid() {
            let packet = CreateMinePacket::new();
            packet.id.set(ObjectId::new(0x302));
            packet.archetype_id.set(mine);
            packet
                .position
                .set(friend.get_position() + Vector::new(0.0, 0.0, 30.0));
            packet.owner_id.set(friend.get_id());
            packet.velocity.set(Vector::new(0.0, 1.0, 0.0));
            client().send_create_mine(Player::client_id(), &packet);
        }
        if tick == 115 && flare.is_valid() {
            let packet = CreateMinePacket::new();
            packet.id.set(ObjectId::new(0x303));
            packet.archetype_id.set(flare);
            packet
                .position
                .set(player.get_position() + Vector::new(0.0, 0.0, 30.0));
            packet.owner_id.set(player.get_id());
            packet.velocity.set(Vector::new(0.0, -1.0, 5.0));
            client().send_create_counter_measure(Player::client_id(), &packet);
        }
        if tick == 120 {
            let update = SimpleObjectUpdateInfo::new();
            update.object_id.set(enemy.get_id());
            update
                .position
                .set(enemy.get_position() + Vector::new(5.0, 0.0, -40.0));
            update.direction.set(Quaternion::new(1.0, 0.0, 0.0, 0.0));
            update.timestamp.set(1.0);
            update.throttle.set(0.7);
            client().send_update_object(Player::client_id(), &update);
        }
        if tick == 160 {
            destroy(0x301, DestroyType::Fuse);
        }
        if tick == 170 {
            destroy(0x302, DestroyType::Fuse);
        }
        if tick == 180 {
            destroy(0x202, DestroyType::Vanish);
        }
    });
}

fn hit(target: &Rc<dyn ClientGameObject>, part: u16, health: f32, fate: DamageEntrySubObjectFate) {
    let list = DamageList::new();
    list.inflictor_id.set(Player::ship_id());
    list.inflictor_owner_player.set(Player::client_id());
    list.add_damage_entry(part, health, fate);
    client().send_damage_object(Player::client_id(), target.get_id(), &list);
}

fn damage(setup: &Setup) {
    enter(setup, "li01", open_space());
    create_ship(
        0x201,
        "li_elite",
        "li_n_li_elite_loadout01",
        "li_n_grp",
        open_space() + Vector::new(10.0, 0.0, -150.0),
        0.8,
    );
    create_ship(
        0x202,
        "li_cruiser",
        "li_n_li_cruiser",
        "li_n_grp",
        open_space() + Vector::new(-400.0, 20.0, -900.0),
        0.4,
    );
    let enemy = find(0x201, ObjectKind::Ship).expect("the enemy");
    create_ship(
        0x203,
        "li_elite",
        "li_n_li_elite_loadout01",
        "li_n_grp",
        open_space() + Vector::new(90.0, 0.0, -180.0),
        0.2,
    );
    let wreck = find(0x203, ObjectKind::Ship).expect("the wreck");
    let cruiser = find(0x202, ObjectKind::Ship).expect("the cruiser");
    third_person();
    let group_ids = |client: &Rc<dyn ClientGameObject>| -> Vec<u16> {
        common(client)
            .equipped_object_base()
            .collision_group_manager
            .groups
            .borrow()
            .keys()
            .copied()
            .collect()
    };
    let equipment = ids(&common(&enemy), EquipType::All);
    let groups = group_ids(&enemy);
    let cruiser_groups = group_ids(&cruiser);
    line(&format!(
        "equipment {} groups {} cruiser {}",
        join(&equipment),
        join(&groups),
        join(&cruiser_groups)
    ));
    play(260, true, 10, |tick| {
        if (5..60).contains(&tick) && tick % 5 == 0 && (tick / 5 - 1) * 2 < equipment.len() as i32 {
            hit(
                &enemy,
                equipment[((tick / 5 - 1) * 2) as usize],
                0.0,
                DamageEntrySubObjectFate::Destroyed,
            );
        }
        if (60..100).contains(&tick) && tick % 10 == 0 && tick / 10 - 6 < groups.len() as i32 {
            hit(
                &wreck,
                groups[(tick / 10 - 6) as usize],
                0.0,
                if tick % 20 == 0 {
                    DamageEntrySubObjectFate::Debris
                } else {
                    DamageEntrySubObjectFate::Destroyed
                },
            );
        }
        if (60..140).contains(&tick)
            && tick % 10 == 5
            && tick / 10 - 6 < cruiser_groups.len() as i32
        {
            hit(
                &cruiser,
                cruiser_groups[(tick / 10 - 6) as usize],
                0.0,
                DamageEntrySubObjectFate::Debris,
            );
        }
        if tick == 110 {
            hit(
                &enemy,
                SubObjectIds::ROOT,
                100.0,
                DamageEntrySubObjectFate::Alive,
            );
        }
        if tick == 115 || tick == 150 {
            let target = if tick == 115 { &enemy } else { &cruiser };
            let ignitions = common(target)
                .equipped_archetype()
                .archetype_equipped_object_base()
                .fuse_ignitions
                .base
                .borrow()
                .clone();
            for ignition in ignitions {
                line(&format!("burn {:08x}", ignition.fuse.get().id));
                let packet = BurnFusePacket::new();
                packet.object.set(target.get_id());
                packet.inflictor.set(Player::ship_id());
                packet.fuse_id.set(ignition.fuse.get().id);
                packet.sub_object.set(SubObjectIds::ROOT);
                packet.time.set(0.0);
                packet.lifetime.set(3.0);
                packet.ignite.set(true);
                client().send_burn_fuse(Player::client_id(), &packet);
            }
        }
        if tick == 140 {
            destroy(0x201, DestroyType::Fuse);
        }
        if tick == 145 {
            let contents = equipment_id("commodity_gold");
            let archetype = Archetype::get_equipment(contents).expect("gold");
            let item = CreateLootItem::new();
            item.id.set(ObjectId::new(0x401));
            item.contents_archetype_id.set(contents);
            item.contents_hit_points
                .set(archetype.archetype_root_base().hit_points.get());
            item.units.set(3);
            item.archetype_id.set(equipment_id("ammo_crate"));
            item.hit_points.set(500.0);
            item.position
                .set(player_ship().get_position() + Vector::new(0.0, -20.0, -80.0));
            item.orientation.set(Quaternion::identity());
            let packet = CreateLootPacket::new();
            packet.owner_id.set(Player::ship_id());
            packet.kind.set(LootKind::Jettisoned);
            packet.count.set(1);
            packet.items.borrow_mut().push(item);
            client().send_create_loot(Player::client_id(), &packet);
        }
        if tick == 160 {
            let player: Rc<dyn ClientGameObject> = player_ship();
            let tractors = ids(&common(&player), EquipType::Tractor);
            if let Some(tractor) = tractors.first()
                && let Some(loot) = find(0x401, ObjectKind::Loot)
            {
                player.tractor_objects(
                    *tractor,
                    &[loot as Rc<dyn SpaceObject>],
                    Player::client_id(),
                );
            }
        }
        if tick == 220 {
            destroy(0x401, DestroyType::Tractored);
            hit(
                &(player_ship() as Rc<dyn ClientGameObject>),
                SubObjectIds::ROOT,
                300.0,
                DamageEntrySubObjectFate::Alive,
            );
        }
    });
}

fn cameras(setup: &Setup) {
    enter(setup, "li01", open_space());
    create_ship(
        0x201,
        "pi_fighter",
        "fc_lr_pi_fighter_loadout01",
        "fc_lr_grp",
        open_space() + Vector::new(100.0, 30.0, -400.0),
        0.8,
    );
    let space = Space::instance();
    let all: [Rc<dyn GameCamera>; 7] = [
        space.first_person.clone(),
        space.third_person.clone(),
        space.turret.clone(),
        space.rear_view.clone(),
        space.death.clone(),
        space.static_camera.clone(),
        space.docking.clone(),
    ];
    for (start, view_camera) in all.into_iter().enumerate() {
        heading(&view_camera);
        let view = Transform::new(
            Matrix3::from_quaternion(Quaternion::new(0.8, 0.0, 0.6, 0.0)),
            player_ship().get_position() + Vector::new(20.0, 30.0, 100.0),
        );
        match start {
            4 => {
                space.death.set_transform(view);
                space.death.rotation.set(view.orientation);
                space.death.place.set(view.translation);
                space.death.time_left.set(space.death.duration);
                space.death.drift_factor.set(1.0);
            }
            5 => space.static_camera.set_transform(view),
            6 => space.docking.set_transform(view),
            _ => {}
        }
        camera(view_camera);
        play(70, false, 10, |tick| match tick {
            5 => {
                PlayerControls::set_throttle(if start % 2 == 0 { 0.9 } else { 0.3 });
                PlayerControls::set_direction(0.4, if start % 3 == 0 { 0.3 } else { -0.3 }, 0.0);
            }
            20 => player_ship().hull_hit.set(true),
            30 => {
                player_ship().shield_hit.set(true);
                PlayerControls::set_direction(-0.7, 0.1, 0.5);
            }
            40 if start == 6 => space.docking.fade_out(0.5),
            50 => PlayerControls::set_direction(0.0, 0.0, 0.0),
            _ => {}
        });
    }
}

pub fn find_solar(
    r#type: ObjectType,
    matches: impl Fn(&Rc<ClientSolar>) -> bool,
) -> Rc<ClientSolar> {
    each_object(ObjectKind::Solar)
        .into_iter()
        .map(|solar| solar.require_client::<ClientSolar>())
        .find(|solar| solar.get_object_type() == r#type && matches(solar))
        .expect("no such solar")
}

fn lanes(setup: &Setup) {
    enter(setup, "li01", open_space());
    let first = find_solar(ObjectType::TradelaneRing, |ring| {
        let mut following = ObjectId::none();
        ring.traverse_rings(&mut following, true) == ObjectResult::Ok
            && ring.traverse_rings(&mut following, false) != ObjectResult::Ok
    });
    let mut next = ObjectId::none();
    first.traverse_rings(&mut next, true);
    let second = ObjectDatabase::find_by_id(next, ObjectKind::Solar)
        .expect("the next ring")
        .require_client::<ClientSolar>();
    let first_object: Rc<dyn SpaceObject> = first.clone();
    line(&format!(
        "rings {:08x} {:08x} {} {}",
        first.get_id().value,
        second.get_id().value,
        v(TradeLane::lane_position(&first_object, true)),
        v(TradeLane::lane_position(&first_object, false))
    ));
    let mut direction = second.get_position() - first.get_position();
    direction.normalize();
    create_ship(
        0x201,
        "li_fighter",
        "MSN01b_Epsilon",
        "li_n_grp",
        TradeLane::lane_position(&first_object, true) - direction * 200.0,
        0.0,
    );
    beam(
        &(player_ship() as Rc<dyn ClientGameObject>),
        TradeLane::lane_position(&first_object, true) - direction * 250.0,
        0.0,
    );
    third_person();
    let ships: [Rc<dyn ClientGameObject>; 2] = [
        player_ship(),
        find(0x201, ObjectKind::Ship).expect("the other ship"),
    ];
    let first_client: Rc<dyn ClientGameObject> = first.clone();
    let second_client: Rc<dyn ClientGameObject> = second.clone();
    let advance = |distance: f32| {
        for each in &ships {
            each.required_common_object().beam_object(
                each.get_position() + direction * distance,
                each.get_orientation(),
                false,
            );
        }
    };
    let use_lane = |each: &Rc<dyn ClientGameObject>, using: bool| {
        each.required_common_object()
            .downcast::<Ship>()
            .expect("a ship")
            .use_tradelane(using)
    };
    play(160, true, 10, |tick| {
        if tick == 5 {
            for each in &ships {
                TradeLane::activate_ring(&first, each.get_id(), true);
            }
        }
        if (20..60).contains(&tick) {
            advance(8.0);
        }
        if tick == 60 {
            for each in &ships {
                use_lane(each, true);
                TradeLane::start_travel(Some(&first_client), Some(&second_client), each, false);
            }
        }
        if (60..130).contains(&tick) {
            advance(90.0);
        }
        if tick == 100 {
            TradeLane::set_ring_state(&second, false);
        }
        if tick == 120 {
            TradeLane::set_ring_state(&second, true);
        }
        if tick == 140 {
            for each in &ships {
                TradeLane::stop_travel(each);
                use_lane(each, false);
            }
        }
        if tick % 10 == 0 {
            line(&format!(
                "lanes {} {}",
                TradeLane::lanes().count.get(),
                TradeLane::free_lanes().count.get()
            ));
            dump_object(&first_client, true);
            dump_object(&second_client, true);
        }
    });
}

fn gate_notice(gate: &Rc<ClientSolar>, notice: SolarGateNotice) {
    let notification: Rc<dyn Notification> = SystemGateNotification::new(notice);
    gate.notify(&notification);
}

fn jump(setup: &Setup) {
    enter(setup, "li01", open_space());
    let gate = find_solar(ObjectType::JumpGate, |_| true);
    let gate_client: Rc<dyn ClientGameObject> = gate.clone();
    let orientation = gate.get_orientation();
    let ahead = gate.get_position() + orientation.get_k() * 1500.0;
    create_ship(
        0x201,
        "li_fighter",
        "MSN01b_Epsilon",
        "li_n_grp",
        ahead + Vector::new(100.0, 0.0, 0.0),
        0.0,
    );
    beam(&(player_ship() as Rc<dyn ClientGameObject>), ahead, 0.0);
    third_person();
    play(900, true, 15, |tick| {
        if tick == 5 {
            gate_notice(&gate, SolarGateNotice::Opening);
        }
        if tick == 20 {
            let packet = SystemSwitchOutPacket::new();
            packet.ship.set(ObjectId::new(0x201));
            packet.gate.set(gate.get_id());
            client().send_system_switch_out(Player::client_id(), &packet);
        }
        if tick == 60 {
            player_ship().jump_out(Some(&gate_client));
        }
        if tick == 200 {
            gate_notice(&gate, SolarGateNotice::Closing);
        }
        if tick == 400
            && player_ship().jump_state.get() != JumpState::None
            && player_ship().jump_effect.borrow().is_some()
        {
            player_ship().arrive_through_gate(ahead, orientation);
        }
        if tick % 15 == 0 {
            dump_object(&gate_client, true);
            let jump = player_ship().jump_effect.borrow().clone();
            if let Some(jump) = jump {
                line(&format!(
                    "jump {} {} {} {} {} {} {}",
                    f(jump.time_in_state.get()),
                    f(jump.get_shake()),
                    b(jump.tunnel.borrow().is_some()),
                    instance_text(&jump.out_effect),
                    instance_text(&jump.tunnel_effect),
                    instance_text(&jump.in_effect),
                    instance_text(&jump.done_effect)
                ));
                let tunnel = jump.tunnel.borrow().clone();
                if let Some(tunnel) = tunnel {
                    line(&format!(
                        "tunnel {} {} {} {} {} {} {}",
                        tunnel.state.get() as i32,
                        f(tunnel.progress.get()),
                        tunnel.current_span.get(),
                        f(tunnel.time_in_tunnel.get()),
                        v(tunnel.ship_position.get()),
                        m(tunnel.ship_orientation.get()),
                        light_text(
                            tunnel
                                .light
                                .borrow()
                                .as_ref()
                                .map(|light| &**light as &dyn EngineLight)
                        )
                    ));
                }
            }
        }
    });
}

fn tour(setup: &Setup) {
    enter(setup, "li01", open_space());
    third_person();
    for solar in each_object(ObjectKind::Solar) {
        let mut center = Vector::default();
        let radius = solar.get_radius(&mut center);
        beam(
            &(player_ship() as Rc<dyn ClientGameObject>),
            center + Vector::new(0.0, radius * 0.4, radius * 2.5 + 60.0),
            0.0,
        );
        line(&format!("solar {:08x}", solar.get_id().value));
        tick(STEP, false);
        tick(STEP, true);
        dump_lists();
    }
}
