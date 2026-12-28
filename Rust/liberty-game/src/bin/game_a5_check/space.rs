use crate::out::{Out, b, f, v};
use glam::{Affine3, Mat3, Vec3};
use liberty_files::ini::IniReader;
use liberty_game::GameRandom;
use liberty_game::common::{
    ArchetypeExplosion, ArchetypeFuseIgnition, ArchetypeFuseIgnitionList, ClientId, DamageCause,
    DamageEntrySubObjectFate, DamageList, ExplosionProcess, Fuse, FuseAction, GameObject,
    GameObjectBase, GameObjectClass, IdString, LinkedSpaceObject, ObjectId, ObjectTypeSet,
    SimpleObject, Solar, SpaceObject, StringId, SystemId,
};
use liberty_game::server::InvincibilityReason;
use liberty_game::server::ServerModule;
use liberty_game::server::StarSystem;
use liberty_game::server::space::{
    AsteroidFields, AsteroidFieldsAsteroidMine, DamageRootAction, DestroyRootAction,
    Invulnerability, LootLaunch, MakeInvincibleAction, ObjectList, ServerEquippedObject,
    ServerFuse, ServerFuseAction, ServerFuseActionBase, ServerObject, ServerObjectBase, ServerShip,
    ServerSolar, SpaceObjects, SpaceObjectsPositionSelectionType, StarSystems, TumbleAction,
};
use std::cell::{Cell, RefCell};
use std::rc::Rc;

#[path = "space_data.rs"]
mod space_data;

const CS_NAN: f32 = f32::from_bits(0xFFC0_0000);

pub fn run(out: &mut Out) {
    if out.scenario("space-explosion-thirds") {
        explosion_thirds(out);
    }
    if out.scenario("space-damaging-explosion") {
        damaging_explosion(out);
    }
    if out.scenario("space-fuse-helpers") {
        fuse_helpers(out);
    }
    if out.scenario("space-burn-fuses") {
        burn_fuses(out);
    }
    if out.scenario("space-loot-launch") {
        loot_launch(out);
    }
    if out.scenario("space-action-read") {
        action_read(out);
    }
    if out.scenario("space-fuse-burn-actions") {
        fuse_burn_actions(out);
    }
    if out.scenario("space-invulnerability") {
        invulnerability(out);
    }
    if out.scenario("space-flags") {
        flags(out);
    }
    if out.scenario("space-remove-duplicates") {
        remove_duplicates(out);
    }
    if out.scenario("space-object-list") {
        object_list(out);
    }
    if out.scenario("space-empty-position") {
        empty_position(out);
    }
    if out.scenario("space-asteroid-references") {
        asteroid_references(out);
    }
    if out.scenario("space-ship-invulnerability") {
        ship_invulnerability(out);
    }
    if out.scenario("space-fuse-read") {
        space_data::fuse_read(out);
    }
    if out.scenario("space-fuse-database") {
        space_data::fuse_database(out);
    }
    if out.scenario("space-cargo-loadout") {
        space_data::cargo_loadout(out);
    }
    if out.scenario("space-star-systems") {
        space_data::star_systems(out);
    }
    if out.scenario("space-zones") {
        space_data::zones(out);
    }
    if out.scenario("space-system-database") {
        space_data::system_database(out);
    }
}

fn id_string(id: u32) -> IdString {
    IdString { id }
}

fn explosion(radius: f32, impulse: f32, hull: f32, energy: f32) -> Rc<ArchetypeExplosion> {
    Rc::new_cyclic(|this| ArchetypeExplosion {
        this: this.clone(),
        id: Cell::new(id_string(0x1000_0001)),
        radius: Cell::new(radius),
        impulse: Cell::new(impulse),
        hull_damage: Cell::new(hull),
        energy_damage: Cell::new(energy),
        process: Cell::new(ExplosionProcess::Disappear),
        lifetime_min: Cell::new(0.0),
        lifetime_max: Cell::new(10000.0),
        effects: RefCell::new(Vec::new()),
        child_piece_count: Cell::new(0),
        debris_impulse: Cell::new(5.0),
        innards_debris_start_time: Cell::new(-1.0),
        innards_debris_count: Cell::new(0.0),
        innards_debris_radius: Cell::new(0.0),
        innards_debris_objects: RefCell::new(Vec::new()),
        debris_types: RefCell::new(Vec::new()),
    })
}

fn explosion_thirds(out: &mut Out) {
    let radii = [0.0, 1.0, 100.0, 2500.0, -50.0, CS_NAN, f32::MAX, 1.0e-3];
    let positions = [
        Vec3::new(0.0, 0.0, 0.0),
        Vec3::new(10.0, 0.0, 0.0),
        Vec3::new(33.0, 33.0, 0.0),
        Vec3::new(-60.0, 20.0, 5.0),
        Vec3::new(99.9, 0.0, 0.0),
        Vec3::new(CS_NAN, 0.0, 0.0),
    ];
    let centers = [Vec3::new(0.0, 0.0, 0.0), Vec3::new(5.0, -5.0, 2.0)];
    let object_radii = [0.0, 10.0, 200.0, -5.0, f32::INFINITY];
    for radius in radii {
        let explosion = explosion(radius, 0.0, 0.0, 0.0);
        let mut text = format!("r {}:", f(radius));
        for position in positions {
            for center in centers {
                for object_radius in object_radii {
                    text.push_str(&format!(
                        " {}",
                        ServerObjectBase::explosion_thirds(
                            &explosion,
                            position,
                            center,
                            object_radius
                        )
                    ));
                }
            }
        }
        out.line(&text);
    }
}

fn damaging_explosion(out: &mut Out) {
    out.line(&format!(
        "none {}",
        b(ServerObjectBase::is_damaging_explosion(None))
    ));
    let values = [0.0, 0.0001, 0.00011, 1.0, -1.0, CS_NAN];
    for radius in values {
        let mut text = format!("r {}:", f(radius));
        for impulse in values {
            for hull in [0.0, 0.0001, 5.0] {
                for energy in [0.0, 0.0002, CS_NAN] {
                    let explosion = explosion(radius, impulse, hull, energy);
                    text.push(
                        if ServerObjectBase::is_damaging_explosion(Some(&explosion)) {
                            '1'
                        } else {
                            '0'
                        },
                    );
                }
            }
        }
        out.line(&text);
    }
}

fn fuse_helpers(out: &mut Out) {
    let values: [Option<&str>; 9] = [
        None,
        Some("absolute"),
        Some("Absolute"),
        Some("ABSOLUTE"),
        Some("relative"),
        Some(""),
        Some("absolute "),
        Some("absolutE"),
        Some("abs"),
    ];
    for value in values {
        out.line(&format!(
            "relative {:?} {} {}",
            value,
            b(ServerFuseActionBase::is_relative(value, false)),
            b(ServerFuseActionBase::is_relative(value, true))
        ));
    }
    let fates: [Option<&str>; 8] = [
        None,
        Some("debris"),
        Some("disappear"),
        Some("loot"),
        Some("Loot"),
        Some("Debris"),
        Some(""),
        Some("alive"),
    ];
    for value in fates {
        for start in [
            DamageEntrySubObjectFate::Alive,
            DamageEntrySubObjectFate::Destroyed,
        ] {
            let mut without = start;
            ServerFuseActionBase::read_fate(value, &mut without, false);
            let mut with = start;
            ServerFuseActionBase::read_fate(value, &mut with, true);
            out.line(&format!(
                "fate {:?} {} {} {}",
                value, start.0, without.0, with.0
            ));
        }
    }
    for (inflictor, player) in [
        (0u32, 0u32),
        (17, 0),
        (0x8000_0001, 3),
        (u32::MAX, u32::MAX),
    ] {
        let damage =
            ServerFuseActionBase::fuse_damage(ObjectId::new(inflictor), ClientId::new(player));
        out.line(&format!(
            "damage {} {} {} {} {} {} {}",
            damage.cause.get().0,
            damage.inflictor_id.get().value,
            damage.inflictor_owner_player.get().value,
            b(damage.destroyed.get()),
            damage.damage_entries.borrow().len(),
            b(damage.is_inflictor_a_player()),
            b(damage.is_destroyed())
        ));
    }
}

fn ignition(hit_points: f32, start_time: f32, name: u32) -> Rc<ArchetypeFuseIgnition> {
    Rc::new_cyclic(|this| ArchetypeFuseIgnition {
        this: this.clone(),
        fuse: Cell::new(id_string(name)),
        start_time: Cell::new(start_time),
        hit_points: Cell::new(hit_points),
    })
}

fn burn_fuses(out: &mut Out) {
    let list = ArchetypeFuseIgnitionList::new();
    {
        let mut ignitions = list.base.borrow_mut();
        ignitions.push(ignition(100.0, 0.0, 11));
        ignitions.push(ignition(50.0, 0.25, 12));
        ignitions.push(ignition(0.0, 0.5, 13));
        ignitions.push(ignition(-1.0, 0.0, 14));
        ignitions.push(ignition(CS_NAN, 0.0, 15));
        ignitions.push(ignition(50.0, 0.75, 16));
    }
    let pairs = [
        (200.0, 40.0),
        (40.0, 200.0),
        (50.0, 50.0),
        (100.0, 0.0),
        (0.0, 100.0),
        (100.0, 100.0),
        (101.0, 100.0),
        (50.0, 49.0),
        (49.0, 50.0),
        (50.0, 51.0),
        (0.0, -1.0),
        (-1.0, -2.0),
        (CS_NAN, 10.0),
        (10.0, CS_NAN),
        (f32::INFINITY, f32::NEG_INFINITY),
        (f32::NEG_INFINITY, f32::INFINITY),
    ];
    for (hit_points, new_hit_points) in pairs {
        let log = RefCell::new(String::new());
        liberty_game::server::space::ServerEquippedObjectBase::burn_fuses(
            &list,
            hit_points,
            new_hit_points,
            &mut |fuse| {
                log.borrow_mut().push_str(&format!(
                    " L{}/{}",
                    fuse.fuse.get().id,
                    f(fuse.start_time.get())
                ))
            },
            &mut |fuse| {
                log.borrow_mut().push_str(&format!(
                    " U{}/{}",
                    fuse.fuse.get().id,
                    f(fuse.start_time.get())
                ))
            },
        );
        out.line(&format!(
            "{} {}:{}",
            f(hit_points),
            f(new_hit_points),
            log.borrow()
        ));
    }
}

fn loot_text(launch: &LootLaunch) -> String {
    format!(
        "{} {} {} {} {} {} {} {} {} {} {} {}",
        launch.id.get().value,
        f(launch.hit_points.get()),
        f(launch.contents_hit_points.get()),
        launch.units.get(),
        launch.flagged_client.get().value,
        launch.infocard.get().0,
        v(launch.velocity.get()),
        v(launch.position.get()),
        crate::out::m(launch.orientation.get()),
        v(launch.angular_velocity.get()),
        b(launch.can_ai_tractor.get()),
        b(launch.temporary.get())
    )
}

fn loot_launch(out: &mut Out) {
    let launch = LootLaunch::new();
    out.line(&format!("default {}", loot_text(&launch)));
    launch.id.set(ObjectId::new(0x1234));
    launch.hit_points.set(12.5);
    launch.contents_hit_points.set(CS_NAN);
    launch.units.set(u32::MAX);
    launch.flagged_client.set(ClientId::new(7));
    launch.infocard.set(StringId(461234));
    launch.velocity.set(Vec3::new(1.0, -2.0, 3.5));
    launch.position.set(Vec3::new(-1.0e6, 0.0, 1.0e-7));
    launch.orientation.set(Mat3::IDENTITY);
    launch.angular_velocity.set(Vec3::new(0.1, 0.2, 0.3));
    launch.can_ai_tractor.set(false);
    launch.temporary.set(true);
    let copy = LootLaunch::duplicate(&launch);
    out.line(&format!("copy {}", loot_text(&copy)));
    copy.units.set(5);
    copy.velocity.set(Vec3::new(9.0, 9.0, 9.0));
    out.line(&format!("original {}", loot_text(&launch)));
    out.line(&format!("changed {}", loot_text(&copy)));
    out.line(&format!("same {}", b(Rc::ptr_eq(&launch, &copy))));
}

pub fn reader(text: &str) -> IniReader {
    let mut ini = IniReader::new();
    let opened = ini.open_text(text.as_bytes());
    assert!(opened, "the test INI text did not open");
    ini.read_header();
    ini
}

pub fn action_times(action: &dyn FuseAction) -> String {
    format!(
        "{} {} {}",
        f(action.trigger_time()),
        f(action.fuse_action_base().trigger_time_max.get()),
        b(action.is_triggered())
    )
}

fn damage_root_text(action: &DamageRootAction) -> String {
    format!(
        "{} {} {}",
        action_times(action),
        action.hitpoints.get(),
        b(action.relative.get())
    )
}

fn invincible_text(action: &MakeInvincibleAction) -> String {
    format!("{} {}", action_times(action), b(action.turn_on.get()))
}

pub fn tumble_text(action: &TumbleAction) -> String {
    format!(
        "{} {} {} {} {} {} {}",
        action_times(action),
        f(action.angular_drag_scale.get()),
        v(action.turn_throttle_low.get()),
        v(action.turn_throttle_high.get()),
        f(action.throttle_low.get()),
        f(action.throttle_high.get()),
        b(action.engine_kill.get())
    )
}

fn action_read(out: &mut Out) {
    let damage_texts = [
        "[damage_root]\nhitpoints = 250\nat_t = 0.5\n",
        "[damage_root]\ndamage_type = absolute\nhitpoints = -3\nat_t = 0.25, 0.75\n",
        "[damage_root]\ndamage_type = ABSOLUTE\nat_t = 1\nhitpoints = 2147483647\n",
        "[damage_root]\ndamage_type = relative\nhitpoints = 1.9\nunknown = 4\n",
        "[damage_root]\n",
    ];
    for text in damage_texts {
        let action = DamageRootAction::new();
        let mut ini = reader(text);
        let read = action.read(&mut ini);
        out.line(&format!(
            "damage_root {} {}",
            b(read),
            damage_root_text(&action)
        ));
        let copy = FuseAction::clone(&*action);
        let copy = (copy as Rc<dyn std::any::Any>)
            .downcast::<DamageRootAction>()
            .expect("The clone is a damage root action.");
        out.line(&format!("damage_root clone {}", damage_root_text(&copy)));
    }

    let action = DestroyRootAction::new();
    let mut ini = reader("[destroy_root]\nat_t = 0.125, 0.5\nfate = debris\n");
    let read = action.read(&mut ini);
    out.line(&format!(
        "destroy_root {} {}",
        b(read),
        action_times(&*action)
    ));
    let copy = FuseAction::clone(&*action);
    out.line(&format!("destroy_root clone {}", action_times(&*copy)));

    for text in [
        "[make_invincible]\nturn_on = false\nat_t = 0.3\n",
        "[make_invincible]\nturn_on = true\n",
        "[make_invincible]\nat_t = 0\nturn_on = 0\n",
    ] {
        let action = MakeInvincibleAction::new();
        let mut ini = reader(text);
        let read = action.read(&mut ini);
        out.line(&format!(
            "make_invincible {} {}",
            b(read),
            invincible_text(&action)
        ));
        let copy = (FuseAction::clone(&*action) as Rc<dyn std::any::Any>)
            .downcast::<MakeInvincibleAction>()
            .expect("The clone is a make invincible action.");
        out.line(&format!("make_invincible clone {}", invincible_text(&copy)));
    }

    for text in [
        "[tumble]\nang_drag_scale = 0.25\nturn_throttle_x = -0.5, 0.5\nturn_throttle_y = -1, 1\nturn_throttle_z = 0.1, 0.2\nthrottle = 0, 1\nengine_kill = true\nat_t = 0.9\n",
        "[tumble]\nturn_throttle_y = 3\n",
        "[tumble]\n",
    ] {
        let action = TumbleAction::new();
        let mut ini = reader(text);
        let read = action.read(&mut ini);
        out.line(&format!("tumble {} {}", b(read), tumble_text(&action)));
        let copy = (FuseAction::clone(&*action) as Rc<dyn std::any::Any>)
            .downcast::<TumbleAction>()
            .expect("The clone is a tumble action.");
        out.line(&format!("tumble clone {}", tumble_text(&copy)));
    }
}

fn invulnerability_text(object: &dyn ServerObject) -> String {
    let base = object.server_object_base();
    let mut text = format!(
        "{} {} {}",
        b(base.invulnerable.get()),
        b(base.player_proof.get()),
        f(base.max_hit_points_loss.get())
    );
    for entry in base.invulnerabilities.borrow().iter() {
        text.push_str(&format!(
            " [{} {} {} {}]",
            entry.id.0,
            b(entry.invulnerable),
            b(entry.player_proof),
            f(entry.max_hit_points_loss)
        ));
    }
    text
}

fn fuse_burn_actions(out: &mut Out) {
    let owner = ServerSolar::new();
    let fuse = ServerFuse::new_id_string_f32(id_string(0x8000_1234), 2.0);
    let on = MakeInvincibleAction::new();
    on.read(&mut reader(
        "[make_invincible]\nturn_on = true\nat_t = 0.25\n",
    ));
    let off = MakeInvincibleAction::new();
    off.read(&mut reader(
        "[make_invincible]\nturn_on = false\nat_t = 0.75\n",
    ));
    let late = MakeInvincibleAction::new();
    late.read(&mut reader("[make_invincible]\nturn_on = true\nat_t = 1\n"));
    out.line(&format!(
        "add {}",
        fuse.add_action(off.trigger_time(), &(off.clone() as Rc<dyn FuseAction>))
    ));
    out.line(&format!(
        "add {}",
        fuse.add_action(on.trigger_time(), &(on.clone() as Rc<dyn FuseAction>))
    ));
    out.line(&format!(
        "add {}",
        fuse.add_action(late.trigger_time(), &(late.clone() as Rc<dyn FuseAction>))
    ));
    out.line(&format!(
        "root {} burning {} spent {}",
        b(fuse.destroys_root()),
        b(fuse.is_burning()),
        b(fuse.is_spent())
    ));

    let copy = ServerFuse::duplicate(&fuse);
    copy.set_owner(Some(owner.clone() as Rc<dyn ServerEquippedObject>));
    out.line(&format!(
        "copy {} {} {}",
        copy.get_name().id,
        f(copy.fuse_base().lifetime.get()),
        copy.fuse_base().actions.borrow().len()
    ));
    out.line(&format!(
        "ignite {}",
        b(copy.ignite_at(ObjectId::new(42), 1, 0.0))
    ));
    out.line(&format!(
        "ignite again {}",
        b(copy.ignite_at(ObjectId::new(42), 1, 0.0))
    ));
    out.line(&format!("start {}", invulnerability_text(&*owner)));
    for step in [0.6, 0.4, 0.6, 1.0, 1.0] {
        copy.burn(step);
        let burnings: Vec<String> = copy
            .fuse_base()
            .burnings
            .borrow()
            .iter()
            .map(|burning| format!("{}-{}", f(burning.low.get()), f(burning.high.get())))
            .collect();
        out.line(&format!(
            "burn {} {} spent {} {}",
            f(step),
            burnings.join(","),
            b(copy.is_spent()),
            invulnerability_text(&*owner)
        ));
    }
    out.line(&format!("unburn {}", b(copy.un_burn(1, 0.0))));
    out.line(&format!("unburn again {}", b(copy.un_burn(1, 0.0))));
    out.line(&format!(
        "original triggered {} {} {}",
        b(on.is_triggered()),
        b(off.is_triggered()),
        b(late.is_triggered())
    ));
}

fn invulnerability(out: &mut Out) {
    let object = ServerSolar::new();
    out.line(&format!("start {}", invulnerability_text(&*object)));
    let steps = [
        (InvincibilityReason::Launch, true, true, 0.0),
        (InvincibilityReason::Docking, false, true, 0.5),
        (InvincibilityReason::Launch, false, false, 1.0),
        (InvincibilityReason::Fuse, true, false, 0.25),
        (InvincibilityReason::Docking, false, false, 1.0),
        (InvincibilityReason::Fuse, false, false, CS_NAN),
        (InvincibilityReason::Launch, true, false, 0.75),
    ];
    let causes = [
        DamageCause::Admin,
        DamageCause::Gun,
        DamageCause::Fuse,
        DamageCause::NonCombat,
        DamageCause::Repair,
        DamageCause::Unknown,
    ];
    for (id, invulnerable, player_proof, loss) in steps {
        object.set_invulnerability(Invulnerability {
            id,
            invulnerable,
            player_proof,
            max_hit_points_loss: loss,
        });
        let mut text = format!("set {} | {} |", id.0, invulnerability_text(&*object));
        for cause in causes {
            for player in [ClientId::none(), ClientId::new(2)] {
                let damage = DamageList::new();
                damage.cause.set(cause);
                damage.inflictor_owner_player.set(player);
                text.push(if object.ignores_damage(&damage) {
                    '1'
                } else {
                    '0'
                });
            }
        }
        out.line(&text);
    }
    out.line(&format!(
        "accessors {} {} {} {} {}",
        b(object.is_invulnerable()),
        b(object.is_player_proof()),
        f(object.get_max_hit_points_loss()),
        b(object.is_applying_damage()),
        b(object.is_dead())
    ));
}

fn flags(out: &mut Out) {
    let object = ServerSolar::new();
    let steps = [
        (3u32, true),
        (5, true),
        (3, true),
        (7, true),
        (5, false),
        (9, false),
        (3, false),
        (3, true),
    ];
    for (client, flagged) in steps {
        object.set_flag(ClientId::new(client), flagged);
        let list: Vec<String> = object
            .server_object_base()
            .flagged_for
            .borrow()
            .iter()
            .map(|entry| entry.value.to_string())
            .collect();
        out.line(&format!(
            "flag {} {} -> [{}] {} {} {}",
            client,
            b(flagged),
            list.join(" "),
            b(object.has_flag(ClientId::new(3))),
            b(object.has_flag(ClientId::new(5))),
            b(object.has_flag(ClientId::new(7)))
        ));
    }
}

fn remove_duplicates(out: &mut Out) {
    let objects: Vec<Rc<ServerSolar>> = (0..5).map(|_| ServerSolar::new()).collect();
    let name = |object: &Option<Rc<dyn SpaceObject>>| -> String {
        match object {
            None => "-".to_string(),
            Some(object) => {
                let index = objects
                    .iter()
                    .position(|candidate| {
                        std::ptr::addr_eq(Rc::as_ptr(candidate), Rc::as_ptr(object))
                    })
                    .expect("The object is known.");
                ((b'a' + index as u8) as char).to_string()
            }
        }
    };
    let patterns: [(&str, u32); 9] = [
        ("abacbbd", 7),
        ("aaaa", 4),
        ("a-b-a-", 6),
        ("", 0),
        ("abcde", 5),
        ("abab", 2),
        ("aabbaa", 6),
        ("--a", 3),
        ("abcabcabc", 9),
    ];
    for (pattern, count) in patterns {
        let mut array: Vec<Option<Rc<dyn SpaceObject>>> = pattern
            .bytes()
            .map(|letter| {
                if letter == b'-' {
                    None
                } else {
                    Some(objects[(letter - b'a') as usize].clone() as Rc<dyn SpaceObject>)
                }
            })
            .collect();
        let kept = StarSystem::remove_duplicates(&mut array, count);
        let text: String = array.iter().map(&name).collect();
        out.line(&format!("{} {} -> {} {}", pattern, count, kept, text));
    }
}

fn object_list(out: &mut Out) {
    let module = ServerModule::load();
    let list = ObjectList::new();
    let ids = [0x0001_0010u32, 0x8000_0020, 0, 0x0001_0010];
    let objects: Vec<Rc<ServerSolar>> = ids
        .iter()
        .map(|id| {
            let object = ServerSolar::new();
            let solar = (GameObjectBase::alloc(GameObjectClass::Solar) as Rc<dyn std::any::Any>)
                .downcast::<Solar>()
                .expect("The allocated object is a solar.");
            solar.simple_object_base().id.set(ObjectId::new(*id));
            object
                .linked_space_object_base()
                .link
                .set_common_object(Some(solar.clone() as Rc<dyn GameObject>));
            solar.add_reference();
            object
        })
        .collect();
    let order = |list: &ObjectList| -> String {
        let mut text = String::new();
        for index in 0..list.count() {
            let object = list.get(index);
            let position = objects
                .iter()
                .position(|candidate| std::ptr::addr_eq(Rc::as_ptr(candidate), Rc::as_ptr(&object)))
                .expect("The object is known.");
            text.push((b'a' + position as u8) as char);
        }
        text
    };
    let state = |list: &Rc<ObjectList>| -> String {
        let mut text = String::new();
        for object in &objects {
            text.push(match object.server_object_base().list.borrow().as_ref() {
                None => '.',
                Some(found) if Rc::ptr_eq(found, list) => 'L',
                Some(_) => '?',
            });
        }
        let mut found = String::new();
        for id in [0x0001_0010u32, 0x8000_0020, 0, 7] {
            found.push(match list.find(ObjectId::new(id)) {
                None => '-',
                Some(object) => {
                    let position = objects
                        .iter()
                        .position(|candidate| {
                            std::ptr::addr_eq(Rc::as_ptr(candidate), Rc::as_ptr(&object))
                        })
                        .expect("The object is known.");
                    (b'a' + position as u8) as char
                }
            });
        }
        format!(
            "{} {} {} solar {} non-solar {}",
            text,
            found,
            list.count(),
            module.global_solar_map.borrow().len(),
            module.global_non_solar_map.borrow().len()
        )
    };
    for index in [0usize, 1, 2, 1, 3] {
        list.add_object(objects[index].clone() as Rc<dyn ServerObject>);
        out.line(&format!(
            "add {} -> {} {}",
            index,
            order(&list),
            state(&list)
        ));
    }
    for index in [1usize, 1, 0, 3, 2, 1] {
        let removed = list.remove(&(objects[index].clone() as Rc<dyn ServerObject>));
        out.line(&format!(
            "remove {} -> {} {} {}",
            index,
            b(removed),
            order(&list),
            state(&list)
        ));
    }
    module.global_solar_map.borrow_mut().clear();
    module.global_non_solar_map.borrow_mut().clear();
    module.free();
}

fn empty_position(out: &mut Out) {
    let module = ServerModule::load();
    GameRandom::seed(1234);
    let transforms = [
        Affine3::IDENTITY,
        Affine3::from_mat3_translation(Mat3::IDENTITY, Vec3::new(100.0, -200.0, 300.0)),
    ];
    let types = [
        SpaceObjectsPositionSelectionType::CircleXY,
        SpaceObjectsPositionSelectionType::CircleYZ,
        SpaceObjectsPositionSelectionType::CircleXZ,
        SpaceObjectsPositionSelectionType::Box,
    ];
    for transform in transforms {
        for r#type in types {
            for (radius, range) in [
                (10.0, 5.0),
                (0.0, 0.0),
                (1000.0, 1.0e6),
                (-1.0, 5.0),
                (10.0, -1.0),
                (CS_NAN, 1.0),
                (1.0e30, 0.0),
            ] {
                let mut position = Vec3::new(7.0, 7.0, 7.0);
                let found = SpaceObjects::get_empty_position(
                    SystemId::new(99),
                    transform,
                    radius,
                    range,
                    r#type,
                    &mut position,
                );
                out.line(&format!(
                    "{} {} {} {} {}",
                    r#type as i32,
                    f(radius),
                    f(range),
                    b(found),
                    v(position)
                ));
            }
        }
    }
    let mut empty = false;
    SpaceObjects::is_position_empty(
        SystemId::new(99),
        Vec3::new(0.0, 0.0, 0.0),
        50.0,
        &mut empty,
    );
    out.line(&format!("empty {}", b(empty)));
    let mut ids = vec![ObjectId::new(5); 4];
    let mut count = 77;
    StarSystems::scan_objects(
        SystemId::new(99),
        &mut ids,
        4,
        Vec3::new(0.0, 0.0, 0.0),
        100.0,
        ObjectTypeSet::all(),
        &mut count,
    );
    out.line(&format!(
        "scan {} {}",
        count,
        ids.iter()
            .map(|id| id.value.to_string())
            .collect::<Vec<_>>()
            .join(" ")
    ));
    out.line(&format!("next {}", GameRandom::next(1000)));
    module.free();
}

fn asteroid_references(out: &mut Out) {
    let module = ServerModule::load();
    let system = SystemId::new(77);
    let count = |module: &ServerModule| -> String {
        match module.asteroid_systems.borrow().get(&system) {
            None => "absent".to_string(),
            Some(fields) => format!(
                "{} {} {}",
                fields.reference_count.get(),
                fields.system_id.get().value,
                fields.fields.borrow().len()
            ),
        }
    };
    AsteroidFields::load(system, Some("missing_asteroid_fields.ini"));
    out.line(&format!("load {}", count(&module)));
    AsteroidFields::load(system, Some("missing_asteroid_fields.ini"));
    out.line(&format!("load {}", count(&module)));
    let added = AsteroidFields::add_asteroid_system(system);
    out.line(&format!(
        "add {} {}",
        count(&module),
        added.reference_count.get()
    ));
    for _ in 0..4 {
        AsteroidFields::unload(system);
        out.line(&format!("unload {}", count(&module)));
    }
    AsteroidFields::unload(SystemId::new(78));
    out.line(&format!(
        "unload other {}",
        module.asteroid_systems.borrow().len()
    ));
    let mine = AsteroidFieldsAsteroidMine::new();
    out.line(&format!(
        "mine {} {} {} {} {}",
        mine.ships_inside.get(),
        f(mine.time_since_explosion.get()),
        f(mine.recharge_time.get()),
        f(mine.explosion_offset.get()),
        v(mine.last_ship_direction.get())
    ));
    module.free();
}

fn ship_invulnerability(out: &mut Out) {
    let module = ServerModule::load();
    let ship = ServerShip::new();
    out.line(&format!(
        "new {} {} {} {} {} {} {} {}",
        ship.jump_gate.get().value,
        f(ship.jump_timer.get()),
        b(ship.request_pending.get()),
        f(ship.jettison_timer.get()),
        ship.open_bays.get(),
        b(ship.launch_invulnerable.get()),
        f(ship.pending_zone_damage.get()),
        f(ship.time_in_space.get())
    ));
    let steps: [&str; 7] = [
        "launch", "launch", "complete", "complete", "launch", "jump", "complete",
    ];
    for step in steps {
        match step {
            "launch" => ship.set_launch_invulnerable(),
            "complete" => ship.report_launch_complete(ObjectId::new(9)),
            _ => ship.report_jump_in_complete(SystemId::new(3)),
        }
        out.line(&format!(
            "{} {} | {}",
            step,
            b(ship.launch_invulnerable.get()),
            invulnerability_text(&*ship)
        ));
    }
    let fuse_action = MakeInvincibleAction::new();
    *fuse_action.base.owner.borrow_mut() = Some(ship.clone() as Rc<dyn ServerEquippedObject>);
    out.line(&format!(
        "inflictor {} found {}",
        fuse_action.get_inflictor_player(ObjectId::new(5)).value,
        b(fuse_action.find_in_owner_system(ObjectId::new(5)).is_some())
    ));
    fuse_action.trigger(ObjectId::new(5), 2);
    out.line(&format!(
        "trigger {} | {}",
        b(fuse_action.is_triggered()),
        invulnerability_text(&*ship)
    ));
    fuse_action.turn_on.set(false);
    fuse_action.trigger(ObjectId::new(5), 3);
    out.line(&format!(
        "trigger again {} | {}",
        b(fuse_action.is_triggered()),
        invulnerability_text(&*ship)
    ));
    module.free();
}
