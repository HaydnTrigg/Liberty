use crate::out::Out;
use crate::out::b;
use crate::out::d;
use crate::out::f;
use crate::out::m;
use crate::out::t;
use crate::out::v;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::IInstanceHandler;
use liberty_files::ini::IniReader;
use liberty_game::GameRandom;
use liberty_game::common::*;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub fn run(out: &mut Out) {
    if out.scenario("eq-damage-list") {
        damage_list(out);
    }
    if out.scenario("eq-collision-groups") {
        collision_groups(out);
    }
    if out.scenario("eq-gun-maths") {
        gun_maths(out);
    }
    if out.scenario("eq-cargo-stack") {
        cargo_stack(out);
    }
    if out.scenario("eq-cloak") {
        cloak(out);
    }
    if out.scenario("eq-shield") {
        shield(out);
    }
    if out.scenario("eq-equip-status") {
        equip_status(out);
    }
    if out.scenario("eq-equip-manager") {
        equip_manager(out);
    }
    if out.scenario("eq-small-types") {
        small_types(out);
    }
    if out.scenario("ob-fuse") {
        fuses(out);
    }
    if out.scenario("ob-projectiles") {
        projectiles(out);
    }
    if out.scenario("ob-seeker") {
        seeker(out);
    }
    if out.scenario("ob-loot-asteroid") {
        loot_asteroid(out);
    }
    if out.scenario("eqobj-ship") {
        eqobj_ship(out);
    }
    if out.scenario("eqobj-solar-groups") {
        eqobj_solar_groups(out);
    }
    if out.scenario("eqobj-attached") {
        eqobj_attached(out);
    }
    if out.scenario("eqobj-tractor") {
        eqobj_tractor(out);
    }
}

fn fate_name(fate: DamageEntrySubObjectFate) -> String {
    fate.0.to_string()
}

fn print_damage_list(out: &mut Out, label: &str, list: &Rc<DamageList>) {
    let entries = list.damage_entries.borrow().clone();
    out.line(&format!(
        "{} count={} destroyed={} cause={} inflictor={} player={} is_player={}",
        label,
        entries.len(),
        b(list.is_destroyed()),
        list.cause.get().0,
        list.inflictor_id.get().value,
        list.inflictor_owner_player.get().value,
        b(list.is_inflictor_a_player())
    ));
    for entry in &entries {
        out.line(&format!(
            "  {} {} {}",
            entry.sub_object_id,
            f(entry.health),
            fate_name(entry.fate)
        ));
    }
}

fn damage_list(out: &mut Out) {
    let entry = DamageEntry::new();
    out.line(&format!(
        "default {} {} {}",
        entry.sub_object_id,
        f(entry.health),
        fate_name(entry.fate)
    ));
    let left = DamageEntry::new_sub_object_id_health_fate(4, 2.5, DamageEntrySubObjectFate::Debris);
    let same = DamageEntry::new_sub_object_id_health_fate(4, 2.5, DamageEntrySubObjectFate::Debris);
    let other = DamageEntry::new_sub_object_id_health_fate(4, 2.5, DamageEntrySubObjectFate::Loot);
    out.line(&format!(
        "equal {} {} {}",
        b(left == same),
        b(left == other),
        b(left != other)
    ));
    let list = DamageList::new();
    let adds: [(u16, f32, DamageEntrySubObjectFate); 11] = [
        (1, 50.0, DamageEntrySubObjectFate::Alive),
        (5, 30.0, DamageEntrySubObjectFate::Debris),
        (5, 40.0, DamageEntrySubObjectFate::Destroyed),
        (5, 10.0, DamageEntrySubObjectFate::Alive),
        (7, -1.5, DamageEntrySubObjectFate::Loot),
        (40, 0.125, DamageEntrySubObjectFate::LootSilent),
        (7, -1.75, DamageEntrySubObjectFate::Disappear),
        (1, 0.0, DamageEntrySubObjectFate::Alive),
        (1, 3.0, DamageEntrySubObjectFate::Debris),
        (65521, 1e-30, DamageEntrySubObjectFate::Destroyed),
        (12, -0.0, DamageEntrySubObjectFate::Alive),
    ];
    for (index, (sub_object_id, health, fate)) in adds.iter().enumerate() {
        list.add_damage_entry(*sub_object_id, *health, *fate);
        print_damage_list(out, &format!("add{}", index), &list);
    }
    for id in [1u16, 5, 7, 9, 12, 40] {
        out.line(&format!("left {} {}", id, f(list.get_hit_points_left(id))));
    }
    list.cause.set(DamageCause::Missile);
    list.inflictor_id.set(ObjectId::new(0x12345));
    list.inflictor_owner_player.set(ClientId::new(3));
    let copy = DamageList::duplicate(&list);
    print_damage_list(out, "clone", &copy);
    let other_list = DamageList::new();
    other_list.add_damage_entry(9, 9.0, DamageEntrySubObjectFate::Alive);
    other_list.copy_from(&list);
    print_damage_list(out, "copy", &other_list);
    list.copy_from(&list);
    print_damage_list(out, "self", &list);
    let root_only = DamageList::new();
    root_only.add_damage_entry(1, -0.0, DamageEntrySubObjectFate::Alive);
    print_damage_list(out, "root", &root_only);
    out.line(&format!(
        "cause {}",
        DamageList::damage_cause_to_string().unwrap_or_default()
    ));
}

fn collision_group(
    id: u16,
    hit_points: i32,
    r#type: CollisionGroupType,
    part: &str,
) -> Rc<ArchetypeCollisionGroup> {
    Rc::new_cyclic(|this| ArchetypeCollisionGroup {
        this: this.clone(),
        next: RefCell::new(None),
        id: Cell::new(id),
        part: RefCell::new(CacheString {
            value: part.to_string(),
        }),
        r#type: Cell::new(r#type),
        hit_points: Cell::new(hit_points),
        separable: Cell::new(false),
        destroy_parent: Cell::new(false),
        root_health_proxy: Cell::new(false),
        parent_impulse: Cell::new(0.0),
        child_impulse: Cell::new(0.0),
        mass: Cell::new(1.0),
        has_rotation_inertia: Cell::new(false),
        rotation_inertia: Cell::new(Vector::default()),
        separation_explosion: Cell::new(IdString::default()),
        debris_type: Cell::new(IdString::default()),
        explosion_resistance: Cell::new(1.0),
        parent_damage_objects: ArchetypeDamageObjectInfoList::new(),
        group_damage_objects: ArchetypeDamageObjectInfoList::new(),
        fuses: ArchetypeFuseIgnitionList::new(),
        linked_equipment_type: Cell::new(EquipType::None),
        linked_equipment_damage: Cell::new(0.0),
    })
}

fn group_instance(
    group: Rc<ArchetypeCollisionGroup>,
    hit_points: f32,
    state: CollisionGroupStatus,
) -> Rc<CollisionGroupInstance> {
    Rc::new_cyclic(|this| CollisionGroupInstance {
        this: this.clone(),
        owner: None,
        group,
        root_instance: RefCell::new(None),
        hit_points: Cell::new(hit_points),
        state: Cell::new(state),
        fate: Cell::new(DamageEntrySubObjectFate::Alive),
        debris_object: RefCell::new(None),
        sphere_cached: Cell::new(false),
        sphere_radius: Cell::new(0.0),
        sphere_center: Cell::new(Vector::default()),
    })
}

fn group_manager() -> Rc<CollisionGroupManager> {
    Rc::new_cyclic(|this| CollisionGroupManager {
        this: this.clone(),
        owner: None,
        groups: RefCell::new(Default::default()),
    })
}

fn print_group(out: &mut Out, group: &Rc<CollisionGroupInstance>) {
    let mut state = CollisionGroupState::default();
    group.get_collision_group_state(&mut state);
    out.line(&format!(
        "group {} hp={} max={} rel={} dead={} destroyed={} engine={} type={} root={} state=({} {}) fate={}",
        group.get_id(),
        f(group.get_hit_points()),
        f(group.get_max_hit_points()),
        f(group.get_relative_health()),
        b(group.is_dead()),
        b(group.is_destroyed()),
        b(group.is_engine()),
        group.get_collision_group_type() as u32,
        b(group.get_root_instance().is_some()),
        state.id,
        f(state.health),
        fate_name(group.fate.get())
    ));
}

fn traverse_all(
    out: &mut Out,
    label: &str,
    manager: &Rc<CollisionGroupManager>,
    traverser: &Rc<CollisionGroupTraverser>,
    steps: i32,
) {
    let mut text = label.to_string();
    for _ in 0..steps {
        match manager.traverse(traverser) {
            Some(group) => text.push_str(&format!(" {}", group.get_id())),
            None => text.push_str(" -"),
        }
        text.push_str(&format!(
            "[{}{}]",
            traverser.current.get(),
            if traverser.restart_pending.get() {
                "r"
            } else {
                ""
            }
        ));
    }
    out.line(&text);
}

fn collision_groups(out: &mut Out) {
    let manager = group_manager();
    let specs: [(
        u16,
        i32,
        CollisionGroupType,
        &str,
        f32,
        CollisionGroupStatus,
    ); 6] = [
        (
            7,
            100,
            CollisionGroupType::Engine,
            "part7",
            100.0,
            CollisionGroupStatus::Alive,
        ),
        (
            3,
            50,
            CollisionGroupType::PortWing,
            "part3",
            12.5,
            CollisionGroupStatus::Alive,
        ),
        (
            12,
            0,
            CollisionGroupType::TopEngine,
            "part12",
            0.0,
            CollisionGroupStatus::Dead,
        ),
        (
            5,
            7,
            CollisionGroupType::BottomEngine,
            "part5",
            3.0,
            CollisionGroupStatus::Alive,
        ),
        (
            20,
            33,
            CollisionGroupType::Spoiler,
            "part20",
            1.0,
            CollisionGroupStatus::Destroyed,
        ),
        (
            14,
            9,
            CollisionGroupType::Component,
            "part5",
            9.0,
            CollisionGroupStatus::Alive,
        ),
    ];
    let traverser = CollisionGroupTraverser::new();
    traverse_all(out, "empty", &manager, &traverser, 3);
    for (id, hit_points, r#type, part, current, state) in specs {
        let group = group_instance(
            collision_group(id, hit_points, r#type, part),
            current,
            state,
        );
        manager.add_group(&group);
    }
    for group in manager.groups.borrow().values() {
        print_group(out, group);
    }
    traverse_all(out, "walk", &manager, &traverser, 15);
    traverser.restart_pending.set(false);
    traverser.current.set(6);
    traverse_all(out, "from6", &manager, &traverser, 3);
    traverser.restart_pending.set(false);
    traverser.current.set(20);
    traverse_all(out, "from20", &manager, &traverser, 2);
    traverser.restart_pending.set(false);
    traverser.current.set(0);
    traverse_all(out, "from0", &manager, &traverser, 2);
    out.line(&format!("living {}", manager.count_living()));
    out.line(&format!(
        "find5 {} find6 {}",
        b(manager.find_by_id(5).is_some()),
        b(manager.find_by_id(6).is_some())
    ));
    for name in ["part5", "part12", "part7", "nothing"] {
        let found = manager.find_by_name(&CacheString {
            value: name.to_string(),
        });
        out.line(&format!(
            "name {} {}",
            name,
            found.map_or(-1, |group| group.get_id() as i32)
        ));
    }
    out.line(&format!(
        "instance {}",
        manager.instance_to_sub_object_id(None)
    ));
    let group = manager.find_by_id(7).unwrap();
    group.set_relative_health(0.25);
    print_group(out, &group);
    group.set_relative_health(1.3);
    print_group(out, &group);
    group.set_hit_points(140.0);
    print_group(out, &group);
    group.set_hit_points(0.0);
    print_group(out, &group);
    let group = manager.find_by_id(3).unwrap();
    group.kill(DamageEntrySubObjectFate::Debris);
    print_group(out, &group);
    out.line(&format!("living {}", manager.count_living()));
    let debris = group.take_debris_object();
    out.line(&format!("debris {}", b(debris.is_some())));
    let mut radius = 5.0;
    group.get_radius(&mut radius);
    let mut velocity = Vector::new(1.0, 2.0, 3.0);
    let has_velocity = group.get_velocity(&mut velocity);
    let mut center = Vector::new(1.0, 2.0, 3.0);
    let has_center = group.get_center_of_mass(&mut center);
    out.line(&format!(
        "geometry {} {} {} {} {}",
        f(radius),
        b(has_velocity),
        v(velocity),
        b(has_center),
        v(center)
    ));
    let second = group_manager();
    second.add_group(&group_instance(
        collision_group(4, 10, CollisionGroupType::Fin, "a"),
        10.0,
        CollisionGroupStatus::Destroyed,
    ));
    second.add_group(&group_instance(
        collision_group(9, 10, CollisionGroupType::Tail, "b"),
        4.0,
        CollisionGroupStatus::Alive,
    ));
    second.add_group(&group_instance(
        collision_group(31, 10, CollisionGroupType::PortArm, "c"),
        6.0,
        CollisionGroupStatus::Destroyed,
    ));
    let damage = DamageList::new();
    damage.add_damage_entry(4, 0.0, DamageEntrySubObjectFate::Debris);
    damage.add_damage_entry(9, 2.0, DamageEntrySubObjectFate::Alive);
    damage.add_damage_entry(1, 0.0, DamageEntrySubObjectFate::Destroyed);
    damage.add_damage_entry(40, 0.0, DamageEntrySubObjectFate::Debris);
    damage.add_damage_entry(31, 0.0, DamageEntrySubObjectFate::Loot);
    second.destroy_groups(&damage);
    for group in second.groups.borrow().values() {
        print_group(out, group);
    }
    out.line(&format!("living2 {}", second.count_living()));
    out.line(&format!(
        "clear {} {}",
        manager.clear(),
        manager.groups.borrow().len()
    ));
    out.line(&format!("living {}", manager.count_living()));
    let fresh = CollisionGroupTraverser::new();
    traverse_all(out, "cleared", &manager, &fresh, 2);
}

fn gun_maths(out: &mut Out) {
    let cases: [(Vector, Vector, f32); 10] = [
        (
            Vector::new(100.0, 0.0, 0.0),
            Vector::new(0.0, 0.0, 0.0),
            50.0,
        ),
        (
            Vector::new(0.0, 0.0, -500.0),
            Vector::new(10.0, 5.0, 0.0),
            900.0,
        ),
        (
            Vector::new(300.0, -200.0, 50.0),
            Vector::new(-40.0, 30.0, 10.0),
            600.0,
        ),
        (
            Vector::new(10.0, 0.0, 0.0),
            Vector::new(100.0, 0.0, 0.0),
            50.0,
        ),
        (
            Vector::new(0.0, 0.0, 0.0),
            Vector::new(0.0, 0.0, 0.0),
            100.0,
        ),
        (
            Vector::new(1000.0, 0.0, 0.0),
            Vector::new(-50.0, 0.0, 0.0),
            0.0,
        ),
        (
            Vector::new(-250.0, 125.0, 900.0),
            Vector::new(20.0, -15.0, 60.0),
            1000000000.0,
        ),
        (
            Vector::new(1234.5, -678.25, 91.125),
            Vector::new(-310.0, 120.5, 77.75),
            333.3,
        ),
        (
            Vector::new(-50.0, 20.0, 0.0),
            Vector::new(60.0, 10.0, 0.0),
            61.0,
        ),
        (
            Vector::new(400.0, 0.0, 0.0),
            Vector::new(-100.0, 0.0, 0.0),
            100.0,
        ),
    ];
    for (position, velocity, speed) in cases {
        let mut time = 7.0;
        let result = GunEquip::compute_time_to_target(position, velocity, speed, &mut time);
        out.line(&format!(
            "time {} {} {} -> {} {}",
            v(position),
            v(velocity),
            f(speed),
            b(result),
            f(time)
        ));
    }
    for (low, high) in [
        (0.5f32, -0.5f32),
        (7.0, -7.0),
        (-1.0, 1.0),
        (0.0, 0.0),
        (13.0, -20.0),
        (0.0001, -0.0001),
    ] {
        let mut wrapped_low = low;
        let mut wrapped_high = high;
        GunEquip::wrap_limits(&mut wrapped_low, &mut wrapped_high);
        out.line(&format!(
            "wrap {} {} -> {} {}",
            f(low),
            f(high),
            f(wrapped_low),
            f(wrapped_high)
        ));
    }
    out.line(&format!(
        "aim {} valid {}",
        f(GunEquip::AIM_TOLERANCE),
        f(GunEquip::TARGET_POINT_VALID_TIME)
    ));
    let channel = GunEquipJointChannel::new();
    out.line(&format!(
        "channel {} {} {} {} {}",
        b(channel.limited.get()),
        b(channel.settled.get()),
        f(channel.target.get()),
        f(channel.current.get()),
        b(channel.get_instance().is_some())
    ));
    channel.set_target_angle(1.0);
    out.line(&format!(
        "target {} aligned {}",
        f(channel.target.get()),
        b(channel.is_aligned(0.01))
    ));
    let updates: [(bool, f32, f32, f32); 7] = [
        (false, 3.0, -3.0, 0.1),
        (false, 3.5, 0.0, 0.25),
        (true, -3.3, 2.0, 0.5),
        (false, -3.3, 2.0, 0.5),
        (true, 0.00005, 0.0, 1.0),
        (true, 1.0, 1.0, 0.0),
        (false, 6.5, -6.5, 0.016),
    ];
    for (limited, current, target, delta) in updates {
        channel.limited.set(limited);
        channel.current.set(current);
        channel.target.set(target);
        AnimationDatabaseManualChannel::update(&*channel, delta);
        out.line(&format!(
            "update {} {} {} {} -> {} {}",
            b(limited),
            f(current),
            f(target),
            f(delta),
            f(channel.current.get()),
            b(channel.settled.get())
        ));
    }
    let mut low = -0.5;
    let mut high = 0.5;
    channel.add_limits(&mut low, &mut high);
    channel.lose();
    out.line(&format!(
        "limits {} {} lost {} {} {} {}",
        f(low),
        f(high),
        b(channel.limited.get()),
        b(channel.settled.get()),
        f(channel.target.get()),
        f(channel.current.get())
    ));
}

fn equip_base(r#type: EquipType, id: u16, archetype: Rc<dyn ArchetypeEquipment>) -> EquipBase {
    EquipBase {
        owner: None,
        id,
        archetype,
        active: Cell::new(false),
        destroyed: Cell::new(false),
        temporary: false,
        r#type,
        server_equip: RefCell::new(None),
        client_equip: RefCell::new(None),
    }
}

fn external_base(
    r#type: EquipType,
    id: u16,
    archetype: Rc<dyn ArchetypeEquipment>,
) -> ExternalEquipBase {
    ExternalEquipBase {
        base: equip_base(r#type, id, archetype),
        parent_hardpoint_name: RefCell::new(CacheString::default()),
        parent_connector: RefCell::new(None),
    }
}

fn attached_base(
    r#type: EquipType,
    id: u16,
    archetype: Rc<dyn ArchetypeEquipment>,
) -> AttachedEquipBase {
    AttachedEquipBase {
        base: external_base(r#type, id, archetype),
        attachment: RefCell::new(None),
        debris_object: RefCell::new(None),
        hit_points: Cell::new(0.0),
        fate: Cell::new(DamageEntrySubObjectFate::Alive),
        sphere_cached: Cell::new(false),
        sphere_radius: Cell::new(0.0),
        sphere_center: Cell::new(Vector::default()),
    }
}

fn internal_base(
    r#type: EquipType,
    id: u16,
    archetype: Rc<dyn ArchetypeEquipment>,
) -> InternalEquipBase {
    InternalEquipBase {
        base: equip_base(r#type, id, archetype),
    }
}

fn armor_archetype(hit_points: f32) -> Rc<ArchetypeArmor> {
    let archetype = Rc::new_cyclic(|this: &Weak<ArchetypeArmor>| ArchetypeArmor {
        this: this.clone(),
        ..Default::default()
    });
    archetype.base.base.hit_points.set(hit_points);
    archetype
}

fn cargo(archetype: Rc<dyn ArchetypeEquipment>, hit_points: f32, count: u32) -> Rc<CargoEquip> {
    Rc::new_cyclic(|this| CargoEquip {
        this: this.clone(),
        base: internal_base(EquipType::Cargo, 40, archetype),
        container: RefCell::new(None),
        hit_points: Cell::new(hit_points),
        count: Cell::new(count),
    })
}

fn print_cargo(out: &mut Out, label: &str, cargo: &Rc<CargoEquip>) {
    out.line(&format!(
        "{} count={} hp={} rel={} destroyed={}",
        label,
        cargo.get_count(),
        f(cargo.get_hit_points()),
        f(cargo.get_relative_health()),
        b(cargo.is_destroyed())
    ));
}

fn cargo_stack(out: &mut Out) {
    let archetype: Rc<dyn ArchetypeEquipment> = armor_archetype(40.0);
    let stack = cargo(archetype, 40.0, 5);
    print_cargo(out, "start", &stack);
    let steps: [(char, u32, f32); 12] = [
        ('a', 3, 1.0),
        ('h', 0, 30.0),
        ('a', 2, 0.5),
        ('a', 1, 0.6),
        ('a', 4, 1.0),
        ('a', 3, 0.15),
        ('r', 6, 0.0),
        ('a', 2, 0.999),
        ('h', 0, 13.7),
        ('a', 1, 0.33),
        ('r', 100, 0.0),
        ('a', 0, 0.0),
    ];
    for (index, (kind, units, value)) in steps.iter().enumerate() {
        match kind {
            'a' => stack.add_to_stack(*units, *value),
            'r' => stack.remove_from_stack(*units),
            _ => stack.set_hit_points(*value),
        }
        print_cargo(out, &format!("step{}{}", index, kind), &stack);
    }
    stack.set_count(7);
    print_cargo(out, "count7", &stack);
    let broken: Rc<dyn ArchetypeEquipment> = armor_archetype(0.0);
    let empty = cargo(broken, 0.0, 2);
    print_cargo(out, "zero", &empty);
    empty.add_to_stack(3, 0.3);
    print_cargo(out, "zero-add", &empty);
    empty.add_to_stack(1, 1.5);
    print_cargo(out, "zero-add2", &empty);
}

fn cloak_archetype(cloakin_time: f32, cloakout_time: f32) -> Rc<ArchetypeCloakingDevice> {
    let archetype =
        Rc::new_cyclic(
            |this: &Weak<ArchetypeCloakingDevice>| ArchetypeCloakingDevice {
                this: this.clone(),
                ..Default::default()
            },
        );
    archetype.cloakin_time.set(cloakin_time);
    archetype.cloakout_time.set(cloakout_time);
    archetype
}

fn cloaking_device(archetype: Rc<ArchetypeCloakingDevice>) -> Rc<CloakingDeviceEquip> {
    Rc::new_cyclic(|this| CloakingDeviceEquip {
        this: this.clone(),
        base: attached_base(EquipType::CloakingDevice, 37, archetype),
        timer: Cell::new(0.0),
        cloaking: Cell::new(false),
        cloaked: Cell::new(false),
    })
}

fn print_cloak(out: &mut Out, label: &str, device: &Rc<CloakingDeviceEquip>) {
    out.line(&format!(
        "{} active={} cloaking={} cloaked={} timer={} percent={}",
        label,
        b(device.is_active()),
        b(device.cloaking.get()),
        b(device.cloaked.get()),
        f(device.timer.get()),
        f(device.cloak_percent())
    ));
}

fn cloak(out: &mut Out) {
    let device = cloaking_device(cloak_archetype(2.0, 3.0));
    for (cloaking, cloaked, timer) in [
        (false, false, 0.0f32),
        (true, true, 0.0),
        (true, false, 1.2),
        (false, true, 0.7),
        (true, false, 5.0),
        (false, true, 2.9),
    ] {
        device.cloaking.set(cloaking);
        device.cloaked.set(cloaked);
        device.timer.set(timer);
        print_cloak(out, "percent", &device);
    }
    device.cloaking.set(false);
    device.cloaked.set(false);
    device.timer.set(0.0);
    let result = device.activate(true);
    print_cloak(out, &format!("on {}", b(result)), &device);
    let result = device.activate(true);
    print_cloak(out, &format!("on-again {}", b(result)), &device);
    device.timer.set(1.5);
    let result = device.activate(false);
    print_cloak(out, &format!("off {}", b(result)), &device);
    device.timer.set(0.37);
    let result = device.activate(true);
    print_cloak(out, &format!("on-mid {}", b(result)), &device);
    device.cloaked.set(true);
    device.cloaking.set(true);
    let result = device.activate(false);
    print_cloak(out, &format!("off-cloaked {}", b(result)), &device);
    let result = device.update(0.5, UpdateLevel::Full);
    print_cloak(
        out,
        &format!(
            "update {} destroyed={}",
            b(result),
            b(device.is_destroyed())
        ),
        &device,
    );
    let quick = cloaking_device(cloak_archetype(0.0005, 0.001));
    quick.cloaking.set(true);
    quick.timer.set(0.25);
    print_cloak(out, "quick", &quick);
    quick.cloaking.set(false);
    quick.cloaked.set(true);
    print_cloak(out, "quick2", &quick);
    quick.equip_base().active.set(true);
    let result = quick.activate(false);
    print_cloak(out, &format!("quick-off {}", b(result)), &quick);
}

fn generator_archetype(
    toughness: i32,
    capacity: f32,
    threshold: f32,
    rebuild: f32,
) -> Rc<ArchetypeShieldGenerator> {
    let archetype =
        Rc::new_cyclic(
            |this: &Weak<ArchetypeShieldGenerator>| ArchetypeShieldGenerator {
                this: this.clone(),
                ..Default::default()
            },
        );
    archetype.base.toughness.set(toughness);
    archetype.max_capacity.set(capacity);
    archetype.offline_threshold.set(threshold);
    archetype.offline_rebuild_time.set(rebuild);
    archetype
}

fn generator(id: u16, archetype: Rc<ArchetypeShieldGenerator>) -> Rc<ShieldGeneratorEquip> {
    Rc::new_cyclic(|this| ShieldGeneratorEquip {
        this: this.clone(),
        base: attached_base(EquipType::ShieldGenerator, id, archetype),
        shield: RefCell::new(None),
        last_update_time: Cell::new(0.0),
    })
}

fn shield_equip() -> Rc<ShieldEquip> {
    let archetype = Rc::new_cyclic(|this: &Weak<ArchetypeShield>| ArchetypeShield {
        this: this.clone(),
        ..Default::default()
    });
    Rc::new_cyclic(|this| ShieldEquip {
        this: this.clone(),
        base: attached_base(EquipType::Shield, 50, archetype),
        online: Cell::new(false),
        shield_hit_points: Cell::new(0.0),
        rebuild_end_time: Cell::new(0.0),
        generators: RefCell::new(Vec::new()),
        generator_archetype: RefCell::new(None),
        offline_threshold: Cell::new(0.0),
        offline_rebuild_time: Cell::new(0.0),
        max_hit_points: Cell::new(0.0),
    })
}

fn print_shield(out: &mut Out, label: &str, shield: &Rc<ShieldEquip>) {
    let toughness = shield
        .shield_generator_archetype()
        .map_or(-1, |archetype| archetype.base.toughness.get());
    out.line(&format!(
        "{} hp={} max={} rel={} threshold={} rebuild={} end={} toughness={} generators={} online={} functioning={} lootable={}",
        label,
        f(shield.get_hit_points()),
        f(shield.get_max_hit_points()),
        f(shield.get_relative_health()),
        f(shield.offline_threshold.get()),
        f(shield.offline_rebuild_time.get()),
        d(shield.rebuild_end_time.get()),
        toughness,
        shield.generators.borrow().len(),
        b(shield.online.get()),
        b(shield.is_functioning()),
        b(shield.is_lootable())
    ));
}

fn shield(out: &mut Out) {
    let shield = shield_equip();
    print_shield(out, "start", &shield);
    let first = generator(51, generator_archetype(3, 1000.0, 0.2, 6.0));
    let second = generator(52, generator_archetype(7, 250.5, 0.35, 3.0));
    let third = generator(53, generator_archetype(5, 333.3, 0.1, 9.5));
    first.link_shield(shield.clone());
    print_shield(out, "add1", &shield);
    out.line(&format!(
        "linked {} {} functioning {}",
        b(first.is_linked()),
        b(second.is_linked()),
        b(first.is_functioning())
    ));
    shield.add_generator(&second);
    print_shield(out, "add2", &shield);
    shield.add_generator(&third);
    print_shield(out, "add3", &shield);
    shield.set_hit_points(5000.0);
    print_shield(out, "clamp", &shield);
    shield.set_hit_points(-3.0);
    print_shield(out, "negative", &shield);
    shield.rebuild_end_time.set(12.5);
    shield.shield_battery_boost(123.4);
    print_shield(out, "boost", &shield);
    shield.set_fate(DamageEntrySubObjectFate::Debris);
    out.line(&format!(
        "fate {}",
        fate_name(shield.attached_equip_base().fate.get())
    ));
    shield.destroy();
    print_shield(out, "destroyed", &shield);
    out.line(&format!(
        "unlinked {} {}",
        b(first.is_linked()),
        b(third.is_linked())
    ));
    let single = shield_equip();
    let only = generator(54, generator_archetype(2, 80.0, 0.5, 1.25));
    only.link_shield(single.clone());
    single.shield_battery_boost(30.0);
    print_shield(out, "single", &single);
    only.unlink_shield();
    print_shield(out, "unlinked", &single);
    out.line(&format!("only {}", b(only.is_linked())));
    let empty = shield_equip();
    empty.shield_battery_boost(30.0);
    print_shield(out, "empty-boost", &empty);
}

fn print_status(out: &mut Out, label: &str, equip: &dyn Equip) {
    let mut status = EquipStatus::default();
    equip.get_status(&mut status);
    out.line(&format!(
        "{} status=({} {} {} {} {} {}) functioning={} rel={} hp={} max={} temporary={} type={}",
        label,
        b(status.active),
        b(status.destroyed),
        b(status.disabled),
        b(status.refire_ready),
        b(status.no_ammo),
        b(status.powered),
        b(equip.is_functioning()),
        f(equip.get_relative_health()),
        f(equip.get_hit_points()),
        f(equip.get_max_hit_points()),
        b(equip.is_temporary()),
        equip.get_type().0
    ));
}

fn power_equip(id: u16, hit_points: f32) -> Rc<PowerEquip> {
    let archetype = Rc::new_cyclic(|this: &Weak<ArchetypePower>| ArchetypePower {
        this: this.clone(),
        ..Default::default()
    });
    archetype.base.base.hit_points.set(hit_points);
    archetype.capacity.set(500.0);
    archetype.charge_rate.set(25.5);
    archetype.thrust_charge_rate.set(7.25);
    let power = Rc::new_cyclic(|this| PowerEquip {
        this: this.clone(),
        base: internal_base(EquipType::Power, id, archetype),
    });
    equip_activate(&*power, true);
    power
}

fn armor_equip(id: u16, hit_points: f32) -> Rc<ArmorEquip> {
    let armor = Rc::new_cyclic(|this| ArmorEquip {
        this: this.clone(),
        base: internal_base(EquipType::Armor, id, armor_archetype(hit_points)),
    });
    equip_activate(&*armor, true);
    armor
}

fn engine_equip(indestructible: bool) -> Rc<EngineEquip> {
    let archetype = Rc::new_cyclic(|this: &Weak<ArchetypeEngine>| ArchetypeEngine {
        this: this.clone(),
        ..Default::default()
    });
    archetype.base.base.hit_points.set(2.0);
    archetype.max_force.set(60000.0);
    archetype.linear_drag.set(1.5);
    archetype.power_usage.set(0.75);
    archetype.reverse_fraction.set(0.3);
    archetype.cruise_power_usage.set(4.5);
    archetype.cruise_charge_time.set(5.0);
    archetype.indestructible.set(indestructible);
    Rc::new_cyclic(|this| EngineEquip {
        this: this.clone(),
        base: internal_base(EquipType::Engine, 41, archetype),
        nozzles: RefCell::new(Vec::new()),
        last_throttle: Cell::new(0.0),
        cruise_acceleration_time_elapsed: Cell::new(0.0),
        cruise_charge_time_elapsed: Cell::new(0.0),
        cruise_engaged: Cell::new(false),
        switchable_controller_state: SwitchableControllerState::new(),
        controller_state: PhysicsSystemControllerState::new(),
    })
}

fn equip_status(out: &mut Out) {
    let power = power_equip(33, 0.0);
    print_status(out, "power", &*power);
    out.line(&format!(
        "rates {} {} {}",
        f(power.get_charge_rate()),
        f(power.get_capacity()),
        f(power.get_thrust_charge_rate())
    ));
    let result = power.activate(false);
    print_status(out, &format!("power-off {}", b(result)), &*power);
    let result = power.activate(true);
    print_status(out, &format!("power-on {}", b(result)), &*power);
    power.equip_base().destroyed.set(true);
    print_status(out, "power-destroyed", &*power);
    out.line(&format!(
        "rates {} {} {} delete={}",
        f(power.get_charge_rate()),
        f(power.get_capacity()),
        f(power.get_thrust_charge_rate()),
        b(power.equip_base().destroyed.get())
    ));
    let armor = armor_equip(34, 64.0);
    print_status(out, "armor", &*armor);
    let droid_archetype =
        Rc::new_cyclic(|this: &Weak<ArchetypeRepairDroid>| ArchetypeRepairDroid {
            this: this.clone(),
            ..Default::default()
        });
    droid_archetype.base.base.hit_points.set(50.0);
    let droid = Rc::new_cyclic(|this| RepairDroidEquip {
        this: this.clone(),
        base: internal_base(EquipType::RepairDroid, 38, droid_archetype),
        hit_points: Cell::new(0.0),
    });
    print_status(out, "droid", &*droid);
    droid.activate(true);
    droid.set_hit_points(12.5);
    print_status(out, "droid-hp", &*droid);
    droid.set_hit_points(-1.0);
    print_status(out, "droid-dead", &*droid);
    for indestructible in [true, false] {
        let engine = engine_equip(indestructible);
        out.line(&format!(
            "engine {} drag={} cruise_drag={} charge={} cruise_power={} engaged={} draw={}",
            b(indestructible),
            f(engine.get_linear_drag()),
            f(engine.get_cruise_drag()),
            f(engine.get_cruise_charge_time()),
            f(engine.get_cruise_power_draw()),
            b(engine.is_cruise_engaged()),
            f(engine.get_power_draw(0.5))
        ));
        for throttle in [1.0f32, 0.5, -1.0, -0.25, 0.0, 0.333] {
            out.line(&format!(
                "thrust {} {}",
                f(throttle),
                f(engine.get_thrust(throttle))
            ));
        }
        engine.equip_base().active.set(true);
        print_status(out, "engine", &*engine);
        out.line(&format!(
            "controller {} draw={}",
            b(Equip::is_controller_enabled(&*engine)),
            f(engine.get_power_draw(0.5))
        ));
    }
    out.line(&format!(
        "constants {} {} {} {}",
        f(EngineConstants::cruise_drag()),
        f(EngineConstants::cruising_speed()),
        f(EngineConstants::cruise_acceleration_time()),
        f(EngineConstants::cruise_disrupt_time())
    ));
}

fn walk_ids(manager: &Rc<EquipManager>, types: EquipType, include_destroyed: bool) -> String {
    let mut text = String::new();
    for equip in manager.equipment(types, include_destroyed) {
        text.push_str(&format!(" {}", equip.get_id()));
    }
    text
}

fn equip_manager(out: &mut Out) {
    let manager = EquipManager::new();
    let power = power_equip(33, 10.0);
    let armor = armor_equip(34, 20.0);
    let lane_archetype =
        Rc::new_cyclic(
            |this: &Weak<ArchetypeTradeLaneEquip>| ArchetypeTradeLaneEquip {
                this: this.clone(),
                ..Default::default()
            },
        );
    let lane = Rc::new_cyclic(|this| TradeLaneEquip {
        this: this.clone(),
        base: internal_base(EquipType::TradeLaneEquip, 35, lane_archetype),
    });
    let light_archetype = Rc::new_cyclic(|this: &Weak<ArchetypeLight>| ArchetypeLight {
        this: this.clone(),
        ..Default::default()
    });
    let light = Rc::new_cyclic(|this| LightEquip {
        this: this.clone(),
        base: external_base(EquipType::Light, 36, light_archetype),
    });
    let droid_archetype =
        Rc::new_cyclic(|this: &Weak<ArchetypeRepairDroid>| ArchetypeRepairDroid {
            this: this.clone(),
            ..Default::default()
        });
    let droid = Rc::new_cyclic(|this| RepairDroidEquip {
        this: this.clone(),
        base: internal_base(EquipType::RepairDroid, 38, droid_archetype),
        hit_points: Cell::new(0.0),
    });
    let broken = armor_equip(39, 5.0);
    broken.equip_base().destroyed.set(true);
    let equips: [Rc<dyn Equip>; 6] = [power, armor, lane, light, droid, broken];
    for equip in &equips {
        manager.add_new_equipment(equip);
    }
    out.line(&format!(
        "size {} main {} passive {} decaying {}",
        manager.size(),
        manager.main_equipment.count(),
        manager.passive_equipment.count(),
        b(manager.has_decaying_cargo())
    ));
    let walks: [(&str, EquipType); 10] = [
        ("all", EquipType::All),
        ("passive", EquipType::Passive),
        ("external", EquipType::External),
        ("internal", EquipType::Internal),
        ("attached", EquipType::Attached),
        ("power-armor", EquipType::Power | EquipType::Armor),
        ("light", EquipType::Light),
        ("none", EquipType::None),
        (
            "lane-droid",
            EquipType::TradeLaneEquip | EquipType::RepairDroid,
        ),
        ("not-passive", !EquipType::Passive),
    ];
    for (label, types) in walks {
        out.line(&format!(
            "walk {} [{}] [{}]",
            label,
            walk_ids(&manager, types, false),
            walk_ids(&manager, types, true)
        ));
    }
    out.line(&format!(
        "find {} {} {}",
        manager
            .find_by_id(35)
            .map_or(-1, |equip| equip.get_id() as i32),
        manager
            .find_by_id(36)
            .map_or(-1, |equip| equip.get_id() as i32),
        manager
            .find_by_id(99)
            .map_or(-1, |equip| equip.get_id() as i32)
    ));
    out.line(&format!(
        "first {} {} {}",
        manager
            .find_first(EquipType::Armor)
            .map_or(-1, |equip| equip.get_id() as i32),
        manager
            .find_first(EquipType::Light)
            .map_or(-1, |equip| equip.get_id() as i32),
        manager
            .find_first(EquipType::Passive)
            .map_or(-1, |equip| equip.get_id() as i32)
    ));
    out.line(&format!("require {}", manager.require_by_id(39).get_id()));
    out.line(&format!(
        "instance {}",
        manager.instance_to_sub_object_id(None)
    ));
    let mut walk = manager.equipment(EquipType::All, true);
    let mut text = String::new();
    while walk.move_next() {
        text.push_str(&format!(" {}", walk.current().get_id()));
    }
    out.line(&format!("move-next{}", text));
    manager.clear();
    out.line(&format!(
        "cleared size {} destroyed {}",
        manager.size(),
        equips
            .iter()
            .map(|equip| if equip.equip_base().destroyed.get() {
                "1"
            } else {
                "0"
            })
            .collect::<String>()
    ));
}

fn small_types(out: &mut Out) {
    let nozzle = ExhaustNozzleInfo::new();
    let mut frame = Transform::identity();
    let result = nozzle.get_object_space_frame(&mut frame);
    out.line(&format!("nozzle {} {}", b(result), t(frame)));
    nozzle.sub_object_id.set(5);
    nozzle.orientation.set(Matrix3::new(
        [0.0, 1.0, 0.0],
        [-1.0, 0.0, 0.0],
        [0.0, 0.0, 1.0],
    ));
    nozzle.position.set(Vector::new(1.5, -2.25, 30.0));
    let result = nozzle.get_object_space_frame(&mut frame);
    out.line(&format!("nozzle {} {}", b(result), t(frame)));
    let launch = ProjectileLaunchInfo::new();
    out.line(&format!(
        "launch {} {} {} {} {}",
        v(launch.position.get()),
        m(launch.orientation.get()),
        v(launch.velocity.get()),
        b(launch.target.borrow().is_some()),
        launch.target_sub_object_id.get()
    ));
    out.line(&format!(
        "times {} {} {} {} {}",
        f(LaunchTimes::LAUNCH_COAST_TIME),
        f(LaunchTimes::LAUNCH_DECELERATION_TIME),
        f(LaunchTimes::LAUNCH_SPEED),
        f(LaunchTimes::LAUNCH_DECELERATION),
        f(LaunchTimes::LAUNCH_OFFSET)
    ));
    let ring = Launch::launch_exclusion_ring();
    let directive = Launch::launch_exclusion_directive();
    out.line(&format!(
        "exclusion {} {} {} / {} {} {}",
        b(ring.behavior),
        b(ring.scripted),
        b(ring.player),
        b(directive.behavior),
        b(directive.scripted),
        b(directive.player)
    ));
    let mut text = String::new();
    for r#type in ScannerEquip::types_to_scan().get_enumerator() {
        text.push_str(&format!(" {}", r#type.0));
    }
    out.line(&format!("scan{}", text));
    let mut text = String::new();
    for r#type in ScannerEquip::static_solar_scanned_types().get_enumerator() {
        text.push_str(&format!(" {}", r#type.0));
    }
    out.line(&format!("static{}", text));
    let list = ScanList::new();
    out.line(&format!(
        "scanlist {} {} {}",
        list.count.get(),
        list.capacity.get(),
        list.objects.len()
    ));
    list.count.set(5);
    list.capacity.set(9);
    list.reset();
    out.line(&format!(
        "reset {} {}",
        list.count.get(),
        list.capacity.get()
    ));
    let summary = HardpointSummary::new();
    summary.analyze_instance(None);
    out.line(&format!(
        "summary {} {} {} {} {}",
        summary.get_count(),
        summary.find_name(Some("HpFire01")),
        summary.find_name(None),
        b(summary.find_name_instance(Some("HpFire01")).is_some()),
        b(summary.get_info_by_name(None).is_some())
    ));
    summary.destroy();
    out.line(&format!("summary {}", summary.get_count()));
    let traverser = CollisionGroupTraverser::new();
    out.line(&format!(
        "traverser {} {}",
        b(traverser.restart_pending.get()),
        traverser.current.get()
    ));
    traverser.restart_pending.set(false);
    traverser.restart();
    out.line(&format!("traverser {}", b(traverser.restart_pending.get())));
}

thread_local! {
    static FUSE_LOG: RefCell<String> = const { RefCell::new(String::new()) };
}

fn fuse_log(text: &str) {
    FUSE_LOG.with(|log| {
        let mut log = log.borrow_mut();
        log.push(' ');
        log.push_str(text);
    });
}

fn take_fuse_log() -> String {
    FUSE_LOG.with(|log| std::mem::take(&mut *log.borrow_mut()))
}

struct TestFuse {
    this: Weak<Self>,
    base: FuseBase,
}

impl Fuse for TestFuse {
    fn fuse_base(&self) -> &FuseBase {
        &self.base
    }
    fn fuse_rc(&self) -> Rc<dyn Fuse> {
        self.this.upgrade().unwrap()
    }
}

fn test_fuse(lifetime: f32) -> Rc<TestFuse> {
    Rc::new_cyclic(|this| TestFuse {
        this: this.clone(),
        base: FuseBase::new_name_lifetime(IdString::default(), lifetime),
    })
}

struct TestAction {
    this: Weak<Self>,
    base: FuseActionBase,
    name: String,
}

impl FuseAction for TestAction {
    fn fuse_action_base(&self) -> &FuseActionBase {
        &self.base
    }
    fn fuse_action_rc(&self) -> Rc<dyn FuseAction> {
        self.this.upgrade().unwrap()
    }
    fn clone(&self) -> Rc<dyn FuseAction> {
        let copy = test_action(&format!("{}'", self.name), -1.0, -1.0);
        copy.copy_archetype_properties(&self.fuse_action_rc());
        copy
    }
    fn read(&self, _ini: &mut IniReader) -> bool {
        false
    }
    fn trigger(&self, object_id: ObjectId, sub_object: u16) {
        fuse_log(&format!(
            "T{}:{}:{}",
            self.name, object_id.value, sub_object
        ));
        fuse_action_trigger(self, object_id, sub_object);
    }
    fn untrigger(&self, sub_object: u16) {
        fuse_log(&format!("U{}:{}", self.name, sub_object));
        fuse_action_untrigger(self, sub_object);
    }
}

fn test_action(name: &str, time: f32, max: f32) -> Rc<TestAction> {
    let action = Rc::new_cyclic(|this| TestAction {
        this: this.clone(),
        base: FuseActionBase::new(),
        name: name.to_string(),
    });
    action.set_trigger_time(time);
    action.base.trigger_time_max.set(max);
    action
}

fn action_name(action: &Rc<dyn FuseAction>) -> String {
    let any: Rc<dyn std::any::Any> = action.clone();
    any.downcast::<TestAction>()
        .map(|action| action.name.clone())
        .unwrap_or_default()
}

fn print_fuse(out: &mut Out, label: &str, fuse: &Rc<TestFuse>) {
    let mut text = format!(
        "{} burning={} spent={} lifetime={} actions",
        label,
        b(fuse.is_burning()),
        b(fuse.is_spent()),
        f(fuse.base.lifetime.get())
    );
    for (time, action) in fuse.base.actions.borrow().iter() {
        let subs = action
            .fuse_action_base()
            .triggered_sub_objects
            .borrow()
            .iter()
            .map(|value| value.to_string())
            .collect::<Vec<_>>()
            .join(",");
        text.push_str(&format!(
            " {}@{}/{}/{}[{}]{}",
            action_name(action),
            f(*time),
            f(action.trigger_time()),
            b(action.is_triggered()),
            subs,
            action.fuse_action_base().load_count.get()
        ));
    }
    text.push_str(" burnings");
    for burning in fuse.base.burnings.borrow().iter() {
        text.push_str(&format!(
            " {}:{}:{}:{}:{}",
            burning.id.get().value,
            burning.sub_object.get(),
            f(burning.start.get()),
            f(burning.low.get()),
            f(burning.high.get())
        ));
    }
    out.line(&text);
    out.line(&format!("  log{}", take_fuse_log()));
}

fn fuses(out: &mut Out) {
    let fuse = test_fuse(2.0);
    let actions: [(&str, f32, f32); 7] = [
        ("A", 0.1, -1.0),
        ("B", 0.5, -1.0),
        ("C", 0.5, -1.0),
        ("D", 0.9, -1.0),
        ("E", 0.0, -1.0),
        ("F", 1.0, -1.0),
        ("G", 0.3, 0.7),
    ];
    for (name, time, max) in actions {
        let action: Rc<dyn FuseAction> = test_action(name, time, max);
        let index = fuse.add_action(time, &action);
        out.line(&format!("add {} {}", name, index));
    }
    for time in [0.5f32, 0.0, 1.0, 0.25, 2.0, -1.0] {
        out.line(&format!(
            "bounds {} {} {}",
            f(time),
            fuse.lower_bound(time),
            fuse.upper_bound(time)
        ));
    }
    print_fuse(out, "start", &fuse);
    out.line(&format!(
        "ignite {} {} {} {}",
        b(fuse.ignite_at(ObjectId::new(77), 1, 0.4)),
        b(fuse.ignite_at(ObjectId::new(77), 1, 0.4)),
        b(fuse.ignite_at(ObjectId::new(78), 2, 0.0)),
        b(fuse.ignite_at(ObjectId::new(77), 1, 0.6))
    ));
    fuse.override_lifetime(5.0);
    print_fuse(out, "ignited", &fuse);
    for (index, time) in [0.1f32, 0.3, 0.25, 1.0, 0.7].iter().enumerate() {
        fuse.burn(*time);
        print_fuse(out, &format!("burn{}", index), &fuse);
    }
    out.line(&format!(
        "unburn {} {} {}",
        b(fuse.un_burn(1, 0.4)),
        b(fuse.un_burn(9, 0.0)),
        b(fuse.un_burn(1, 0.4))
    ));
    print_fuse(out, "unburned", &fuse);
    fuse.load();
    fuse.load();
    fuse.un_load();
    GameRandom::seed(1234);
    fuse.randomize_actions();
    print_fuse(out, "not-randomized", &fuse);
    fuse.base.randomize.set(true);
    fuse.randomize_actions();
    print_fuse(out, "randomized", &fuse);
    fuse.base.randomize.set(true);
    let late: Rc<dyn FuseAction> = test_action("H", 0.05, 0.95);
    fuse.add_action(0.05, &late);
    let early: Rc<dyn FuseAction> = test_action("I", 0.6, 0.65);
    fuse.add_action(0.6, &early);
    fuse.randomize_actions();
    print_fuse(out, "randomized2", &fuse);
    out.line(&format!("random {}", f(GameRandom::next_single())));
    let fuse_rc: Rc<dyn Fuse> = fuse.clone();
    let copy = Rc::new_cyclic(|this| TestFuse {
        this: this.clone(),
        base: FuseBase::new_other(&fuse_rc),
    });
    print_fuse(out, "copy", &copy);
    while fuse.is_burning() {
        let burning = fuse.base.burnings.borrow()[0].clone();
        fuse.un_burn(burning.sub_object.get(), burning.start.get());
    }
    fuse.override_lifetime(5.0);
    fuse.free_actions();
    print_fuse(out, "freed", &fuse);
    let quick = test_fuse(0.0);
    let action: Rc<dyn FuseAction> = test_action("Q", 0.8, -1.0);
    quick.add_action(0.8, &action);
    let action: Rc<dyn FuseAction> = test_action("R", 0.2, -1.0);
    quick.add_action(0.2, &action);
    quick.ignite_at(ObjectId::new(5), 3, 0.5);
    quick.burn(0.0);
    print_fuse(out, "quick0", &quick);
    quick.burn(0.1);
    print_fuse(out, "quick1", &quick);
    let actions = quick.base.actions.borrow().clone();
    for (_, action) in &actions {
        out.line(&format!(
            "action {} {} {} {}",
            action_name(action),
            b(action.is_triggered_sub_object(3)),
            b(action.is_triggered_sub_object(4)),
            b(action.should_randomize())
        ));
    }
}

fn print_projectile(out: &mut Out, label: &str, projectile: &dyn Projectile) {
    out.line(&format!(
        "{} alive={} safe={} lifetime={} safe_time={} owner={} class={}",
        label,
        b(projectile.is_alive()),
        b(projectile.is_owner_safe()),
        f(projectile.projectile_base().lifetime.get()),
        f(projectile.projectile_base().owner_safe_time.get()),
        projectile.get_owner().value,
        projectile.game_object_base().object_class as i32
    ));
}

fn projectiles(out: &mut Out) {
    let beam = Beam::new(GameObjectClass::Beam);
    beam.projectile_base().owner.set(ObjectId::new(0x1234));
    beam.projectile_base().lifetime.set(1.0);
    beam.projectile_base().owner_safe_time.set(0.25);
    beam.set_position(Vector::new(10.0, -5.0, 2.5));
    beam.set_velocity(Vector::new(300.0, 0.5, -1200.0));
    out.line(&format!(
        "beam {} {} {} {} {}",
        v(beam.get_last_position()),
        v(Beam::get_velocity(&*beam)),
        f(Beam::get_mass(&*beam)),
        b(beam.moved.get()),
        beam.collision_group.get().value
    ));
    for (index, delta) in [0.1f32, 0.1, 0.0625, 0.5, 0.3, 0.1].iter().enumerate() {
        beam.r#move(*delta);
        let result = GameObject::update(&*beam, *delta, UpdateLevel::Full);
        print_projectile(out, &format!("beam{} {}", index, result), &*beam);
        out.line(&format!(
            "  {} {} {}",
            v(beam.get_position()),
            v(beam.get_last_position()),
            beam.collision_group.get().value
        ));
    }
    beam.collision_group
        .set(liberty_physics::world::CollisionGroup::new(9));
    beam.expire_safe_time();
    out.line(&format!("expired {}", beam.collision_group.get().value));
    let mine = Mine::new(GameObjectClass::Mine);
    mine.projectile_base().lifetime.set(0.2);
    mine.projectile_base().owner_safe_time.set(-1.0);
    let counter = CounterMeasure::new(GameObjectClass::Countermeasure);
    counter.projectile_base().lifetime.set(-0.5);
    counter.projectile_base().owner_safe_time.set(0.0);
    let guided = Guided::new(GameObjectClass::Guided);
    guided.projectile_base().lifetime.set(3.0);
    guided.projectile_base().owner_safe_time.set(-0.125);
    for (index, delta) in [0.05f32, 0.15, 0.0, 0.333].iter().enumerate() {
        GameObject::update(&*mine, *delta, UpdateLevel::Full);
        GameObject::update(&*counter, *delta, UpdateLevel::Dumb);
        GameObject::update(&*guided, *delta, UpdateLevel::Full);
        print_projectile(out, &format!("mine{}", index), &*mine);
        print_projectile(out, &format!("counter{}", index), &*counter);
        print_projectile(
            out,
            &format!("guided{} age={}", index, f(guided.age.get())),
            &*guided,
        );
    }
    out.line(&format!(
        "guided sub={} motor={} target={}",
        guided.sub_target.get(),
        b(guided.get_motor().is_some()),
        b(guided.get_target().is_some())
    ));
    let objects: [Rc<dyn GameObject>; 4] =
        [beam.clone(), mine.clone(), counter.clone(), guided.clone()];
    for object in &objects {
        out.line(&format!(
            "cast beam={} mine={} counter={} guided={} projectile={} munition={} simple={}",
            b(Beam::cast_game_object_3(Some(object)).is_some()),
            b(Mine::cast_game_object_2(Some(object)).is_some()),
            b(CounterMeasure::cast_game_object_2(Some(object)).is_some()),
            b(Guided::cast_game_object_3(Some(object)).is_some()),
            b(ProjectileBase::cast_game_object(Some(object)).is_some()),
            b(MunitionBase::cast_game_object_2(Some(object)).is_some()),
            b(SimpleObjectBase::cast(Some(object)).is_some())
        ));
    }
}

fn munition_archetype(range: f32, cosine: f32) -> Rc<ArchetypeMunition> {
    let archetype = Rc::new_cyclic(|this: &Weak<ArchetypeMunition>| ArchetypeMunition {
        this: this.clone(),
        ..Default::default()
    });
    archetype.seeker_range.set(range);
    archetype.seeker_fov_cosine.set(cosine);
    archetype
}

fn seeker(out: &mut Out) {
    let munition = munition_archetype(1000.0, 0.7);
    let cases: [(Vector, Vector, Vector); 8] = [
        (
            Vector::new(0.0, 0.0, 0.0),
            Vector::new(0.0, 0.0, -500.0),
            Vector::new(0.0, 0.0, -1.0),
        ),
        (
            Vector::new(0.0, 0.0, 0.0),
            Vector::new(0.0, 0.0, -1500.0),
            Vector::new(0.0, 0.0, -1.0),
        ),
        (
            Vector::new(0.0, 0.0, 0.0),
            Vector::new(500.0, 0.0, -500.0),
            Vector::new(0.0, 0.0, -1.0),
        ),
        (
            Vector::new(0.0, 0.0, 0.0),
            Vector::new(600.0, 0.0, -500.0),
            Vector::new(0.0, 0.0, -1.0),
        ),
        (
            Vector::new(10.0, 20.0, 30.0),
            Vector::new(10.0, 20.0, 30.0),
            Vector::new(0.0, 1.0, 0.0),
        ),
        (
            Vector::new(100.0, -50.0, 25.0),
            Vector::new(-200.0, 300.0, -400.0),
            Vector::new(-0.4, 0.5, -0.7),
        ),
        (
            Vector::new(0.0, 0.0, 0.0),
            Vector::new(1000.0, 0.0, 0.0),
            Vector::new(1.0, 0.0, 0.0),
        ),
        (
            Vector::new(0.0, 0.0, 0.0),
            Vector::new(999.9, 0.0, 0.0),
            Vector::new(0.70710677, 0.70710677, 0.0),
        ),
    ];
    for (seeker_position, target_position, heading) in cases {
        out.line(&format!(
            "seek {} {} {} {}",
            v(seeker_position),
            v(target_position),
            v(heading),
            b(Guided::seeker_can_see_vector_vector_vector_munition(
                seeker_position,
                target_position,
                heading,
                &munition
            ))
        ));
    }
    let guided = Guided::new(GameObjectClass::Guided);
    let root: Rc<dyn ArchetypeRoot> = munition_archetype(800.0, 0.9);
    *guided.game_object_base().archetype.borrow_mut() = Some(root);
    guided.set_position(Vector::new(5.0, 5.0, 5.0));
    let mut orientation = Matrix3::identity();
    orientation.set_y_rotation(0.5);
    guided.set_orientation(orientation);
    for target in [
        Vector::new(5.0, 5.0, -500.0),
        Vector::new(-300.0, 5.0, -500.0),
        Vector::new(-200.0, 5.0, -600.0),
        Vector::new(5.0, 5.0, 500.0),
    ] {
        out.line(&format!(
            "instance {} {}",
            v(target),
            b(guided.seeker_can_see(target))
        ));
    }
}

fn loot_asteroid(out: &mut Out) {
    let loot = Loot::new(GameObjectClass::Loot);
    out.line(&format!(
        "loot type={} tractor={} contents={} units={} safe={} class={} targetable={}",
        loot.simple_object_base().r#type.get().0,
        b(loot.can_ai_tractor()),
        b(loot.contents_archetype().is_some()),
        loot.units.get(),
        f(loot.owner_safe_time.get()),
        loot.game_object_base().object_class as i32,
        b(loot.simple_object_base().targetable.get())
    ));
    loot.ids_name.set(StringId(12345));
    out.line(&format!("name {}", Loot::get_name(&*loot).0));
    loot.owner_safe_time.set(2.0);
    for delta in [0.5f32, 0.25, 1.0] {
        let result = GameObject::update(&*loot, delta, UpdateLevel::Full);
        out.line(&format!(
            "loot-update {} {} zone={}",
            result,
            f(loot.owner_safe_time.get()),
            f(loot.simple_object_base().zone_immersion_factor.get())
        ));
    }
    out.line(&format!(
        "cast {} {}",
        b(Loot::cast_game_object(Some(&(loot.clone() as Rc<dyn GameObject>))).is_some()),
        b(ProjectileBase::cast_game_object(Some(&(loot.clone() as Rc<dyn GameObject>))).is_some())
    ));
    let asteroid = Asteroid::new();
    asteroid.set_system(SystemId::new(42));
    asteroid.asteroid_id.set(7);
    asteroid.mine.set(true);
    out.line(&format!(
        "asteroid id={} mine={} kill={} system={} velocity={} class={} type={}",
        asteroid.get_asteroid_id(),
        b(asteroid.is_mine()),
        b(asteroid.is_instant_kill()),
        asteroid.asteroid_system.get().value,
        v(Asteroid::get_velocity(&*asteroid)),
        asteroid.game_object_base().object_class as i32,
        asteroid.simple_object_base().r#type.get().0
    ));
    out.line(&format!(
        "asteroid-update {}",
        GameObject::update(&*asteroid, 0.5, UpdateLevel::Full)
    ));
    let dynamic = DynamicAsteroid::new();
    out.line(&format!(
        "dynamic class={} update={} cast={}",
        dynamic.game_object_base().object_class as i32,
        GameObject::update(&*dynamic, 0.5, UpdateLevel::Full),
        b(DynamicAsteroid::cast(Some(&(dynamic.clone() as Rc<dyn GameObject>))).is_some())
    ));
    let equipment = EquipmentObject::new(GameObjectClass::EquipmentObject);
    out.line(&format!(
        "equipment class={} anim={}",
        equipment.game_object_base().object_class as i32,
        equipment.game_object_base().anim_technique.get()
    ));
    let behavior = ScriptBehavior::new();
    out.line(&format!("behavior key={} place={} autoplay={} skip={} bind={} characters={} fixtures={} lines={} types={} kind={} response={}", behavior.get_key(), b(behavior.place_entities.get()), b(behavior.autoplay.get()), b(behavior.skippable.get()), b(behavior.bind_character.get()), behavior.characters.borrow().len(), behavior.fixtures.borrow().len(), behavior.script_lines.borrow().len(), behavior.script_line_types.borrow().len(), behavior.offer_kind.get() as i32, behavior.response_type.get() as i32));
}

struct TestNotify {
    label: String,
}

impl INotify for TestNotify {
    fn notify(&self, notification: &Rc<dyn liberty_game::common::notifications::Notification>) {
        fuse_log(&format!(
            "{}:{}",
            self.label,
            notification_name(notification)
        ));
    }
}

fn test_notify(label: &str) -> Rc<dyn INotify> {
    Rc::new(TestNotify {
        label: label.to_string(),
    })
}

fn notification_name(
    notification: &Rc<dyn liberty_game::common::notifications::Notification>,
) -> &'static str {
    use liberty_game::common::notifications::*;
    let any: &dyn std::any::Any = notification.as_ref();
    if any.is::<EquipActivatedNotification>() {
        "EquipActivatedNotification"
    } else if any.is::<EquipDeactivatedNotification>() {
        "EquipDeactivatedNotification"
    } else if any.is::<EquipDisconnectingNotification>() {
        "EquipDisconnectingNotification"
    } else if any.is::<EquipDecayedNotification>() {
        "EquipDecayedNotification"
    } else if any.is::<CargoDecayedNotification>() {
        "CargoDecayedNotification"
    } else if any.is::<CollisionGroupDamagedNotification>() {
        "CollisionGroupDamagedNotification"
    } else if any.is::<CollisionGroupDestroyedNotification>() {
        "CollisionGroupDestroyedNotification"
    } else if any.is::<CollisionGroupDetachedNotification>() {
        "CollisionGroupDetachedNotification"
    } else if any.is::<CollisionGroupVanishedNotification>() {
        "CollisionGroupVanishedNotification"
    } else if any.is::<DockAnimationNotification>() {
        "DockAnimationNotification"
    } else if any.is::<TractorRefusedNotification>() {
        "TractorRefusedNotification"
    } else if any.is::<TractorArmFailedNotification>() {
        "TractorArmFailedNotification"
    } else if any.is::<TractorArmHoldingNotification>() {
        "TractorArmHoldingNotification"
    } else if any.is::<TractoredLootArrivedNotification>() {
        "TractoredLootArrivedNotification"
    } else {
        "Other"
    }
}

fn equipped_archetype_base(hit_points: f32) -> ArchetypeEquippedObjectBase {
    let root = ArchetypeRootBase::default();
    root.hit_points.set(hit_points);
    ArchetypeEquippedObjectBase {
        base: root,
        collision_groups: RefCell::new(None),
        shield_id_maker: Cell::new(Default::default()),
        shield_links: RefCell::new(Vec::new()),
        fuse_ignitions: ArchetypeFuseIgnitionList::new(),
        nomad: Cell::new(false),
        docking_camera: Cell::new(false),
        dock_info: RefCell::new(Vec::new()),
    }
}

fn ship_archetype(hit_points: f32) -> Rc<ArchetypeShip> {
    Rc::new_cyclic(|this| ArchetypeShip {
        this: this.clone(),
        base: equipped_archetype_base(hit_points),
        bay_door_animation: RefCell::new(CacheString::default()),
        bay_surface_hardpoint: RefCell::new(CacheString::default()),
        bay_external_hardpoint: RefCell::new(CacheString::default()),
        tractor_source_hardpoint: RefCell::new(CacheString::default()),
        ids_info1: Cell::new(StringId::None),
        ids_info2: Cell::new(StringId::None),
        ids_info3: Cell::new(StringId::None),
        ship_class: Cell::new(0),
        exhaust_nozzle_count: Cell::new(0),
        hold_size: Cell::new(0.0),
        linear_drag: Cell::new(0.0),
        angular_drag: Cell::new(Vector::default()),
        steering_torque: Cell::new(Vector::default()),
        nudge_force: Cell::new(0.0),
        strafe_force: Cell::new(0.0),
        strafe_power_usage: Cell::new(0.0),
        max_bank_angle: Cell::new(0.0),
        hardpoint_types: RefCell::new(Vec::new()),
        nanobot_limit: Cell::new(0),
        shield_battery_limit: Cell::new(0),
        comm_referrable_state: CommReferrableState::new(),
    })
}

fn solar_archetype(hit_points: f32) -> Rc<ArchetypeSolar> {
    Rc::new_cyclic(|this| ArchetypeSolar {
        this: this.clone(),
        base: equipped_archetype_base(hit_points),
        destructible: Cell::new(true),
        solar_radius: Cell::new(0.0),
        toughness: Cell::new(0),
        open_animation: RefCell::new(CacheString::default()),
        jump_out_hardpoint: RefCell::new(CacheString::default()),
        loadout_id: Cell::new(IdString::default()),
    })
}

fn power_archetype(hit_points: f32, capacity: f32) -> Rc<ArchetypePower> {
    let archetype = Rc::new_cyclic(|this: &Weak<ArchetypePower>| ArchetypePower {
        this: this.clone(),
        ..Default::default()
    });
    archetype.base.base.hit_points.set(hit_points);
    archetype.capacity.set(capacity);
    archetype.charge_rate.set(10.0);
    archetype
}

fn light_archetype(hit_points: f32, always_on: bool) -> Rc<ArchetypeLight> {
    let archetype = Rc::new_cyclic(|this: &Weak<ArchetypeLight>| ArchetypeLight {
        this: this.clone(),
        ..Default::default()
    });
    archetype.base.base.hit_points.set(hit_points);
    archetype.always_on.set(always_on);
    archetype
}

fn sub_object_line(owner: &Rc<dyn EquippedObject>, id: u16) -> String {
    let mut hit_points = 7.0;
    let has_hit_points = owner.get_sub_object_hit_points(id, &mut hit_points);
    let mut max_hit_points = 7.0;
    owner.get_sub_object_max_hit_points(id, &mut max_hit_points);
    let mut health = 7.0;
    let has_health = owner.get_sub_object_relative_health(id, &mut health);
    format!(
        "sub {} {} {} {} {} {}",
        id,
        b(has_hit_points),
        f(hit_points),
        f(max_hit_points),
        b(has_health),
        f(health)
    )
}

fn walk_line(owner: &Rc<dyn EquippedObject>, types: EquipType, include_destroyed: bool) -> String {
    walk_ids(
        &owner.equipped_object_base().equip_manager,
        types,
        include_destroyed,
    )
}

fn eqobj_ship(out: &mut Out) {
    let ship = Ship::new();
    let archetype: Rc<dyn ArchetypeRoot> = ship_archetype(1200.0);
    *ship.game_object_base().archetype.borrow_mut() = Some(archetype);
    ship.simple_object_base().hit_points.set(900.0);
    let owner: Rc<dyn EquippedObject> = ship.clone();
    let power = PowerEquip::new(&owner, 33, &power_archetype(50.0, 400.0), false);
    let second_power = PowerEquip::new(&owner, 34, &power_archetype(20.0, 250.5), true);
    let armor_archetype = armor_archetype(80.0);
    let armor = ArmorEquip::new(&owner, 35, &armor_archetype, false);
    let droid_archetype =
        Rc::new_cyclic(|this: &Weak<ArchetypeRepairDroid>| ArchetypeRepairDroid {
            this: this.clone(),
            ..Default::default()
        });
    droid_archetype.base.base.hit_points.set(60.0);
    let droid = RepairDroidEquip::new(&owner, 36, &droid_archetype, false);
    let lane_archetype =
        Rc::new_cyclic(
            |this: &Weak<ArchetypeTradeLaneEquip>| ArchetypeTradeLaneEquip {
                this: this.clone(),
                ..Default::default()
            },
        );
    lane_archetype.base.base.hit_points.set(5.0);
    let lane = TradeLaneEquip::new(&owner, 37, &lane_archetype, false);
    let scanner_archetype = Rc::new_cyclic(|this: &Weak<ArchetypeScanner>| ArchetypeScanner {
        this: this.clone(),
        ..Default::default()
    });
    scanner_archetype.base.base.hit_points.set(15.0);
    let scanner = ScannerEquip::new(&owner, 38, &scanner_archetype, false);
    let light = LightEquip::new(&owner, 40, &light_archetype(25.0, true), false);
    let dark = LightEquip::new(&owner, 42, &light_archetype(26.0, false), false);
    let fx_archetype =
        Rc::new_cyclic(
            |this: &Weak<ArchetypeAttachedFxEquip>| ArchetypeAttachedFxEquip {
                this: this.clone(),
                ..Default::default()
            },
        );
    fx_archetype.base.base.hit_points.set(3.0);
    let fx = AttachedFxEquip::new(&owner, 41, &fx_archetype, false);
    let equips: [Rc<dyn Equip>; 9] = [
        power.clone(),
        second_power.clone(),
        armor.clone(),
        droid.clone(),
        lane.clone(),
        scanner.clone(),
        light.clone(),
        dark.clone(),
        fx.clone(),
    ];
    for equip in &equips {
        owner
            .equipped_object_base()
            .equip_manager
            .add_new_equipment(equip);
    }
    for equip in &equips {
        out.line(&format!(
            "equip {} type={} active={} destroyed={} temporary={} functioning={}",
            equip.get_id(),
            equip.get_type().0,
            b(equip.is_active()),
            b(equip.is_destroyed()),
            b(equip.is_temporary()),
            b(equip.is_functioning())
        ));
    }
    out.line(&format!(
        "size {} all [{}] internal [{}] external [{}] passive [{}] power [{}]",
        owner.equipped_object_base().equip_manager.size(),
        walk_line(&owner, EquipType::All, true),
        walk_line(&owner, EquipType::Internal, false),
        walk_line(&owner, EquipType::External, true),
        walk_line(&owner, EquipType::Passive, true),
        walk_line(&owner, EquipType::Power, false)
    ));
    let base = owner.equipped_object_base();
    base.max_power.set(0.0);
    for equip in base.equip_manager.equipment(EquipType::Power, false) {
        let plant = equip.downcast::<PowerEquip>().unwrap();
        base.max_power
            .set(base.max_power.get() + plant.get_capacity());
    }
    out.line(&format!("power ratio0={}", f(owner.get_power_ratio())));
    base.power.set(base.max_power.get());
    out.line(&format!(
        "power {} {} ratio={}",
        f(base.power.get()),
        f(base.max_power.get()),
        f(owner.get_power_ratio())
    ));
    base.power.set(123.25);
    out.line(&format!("power ratio={}", f(owner.get_power_ratio())));
    out.line(&format!(
        "total {} max={} rel={}",
        f(owner.get_total_max_hit_points()),
        f(owner.get_max_hit_points()),
        f(owner.get_relative_health())
    ));
    for id in [1u16, 2, 33, 34, 35, 36, 37, 38, 40, 41, 42, 99, 5] {
        out.line(&sub_object_line(&owner, id));
    }
    owner.set_sub_object_hit_points(36, 12.5);
    owner.set_sub_object_hit_points(35, 5.0);
    owner.set_sub_object_hit_points(1, 2.0);
    owner.set_sub_object_hit_points(99, 2.0);
    for id in [1u16, 35, 36] {
        out.line(&sub_object_line(&owner, id));
    }
    for cloak in [0.0f32, 0.5, 0.999, 1.0, 1.5] {
        base.cloak_percentage.set(cloak);
        out.line(&format!(
            "cloak {} cloaked={} targetable={}",
            f(cloak),
            b(owner.is_cloaked()),
            b(owner.is_targetable())
        ));
    }
    owner.set_targetable(false);
    base.cloak_percentage.set(0.0);
    out.line(&format!("untargetable {}", b(owner.is_targetable())));
    owner.set_targetable(true);
    let mut states = Vec::new();
    let any = owner.get_activate_state(&mut states);
    out.line(&format!(
        "activate {:?} {:?} {:?} state={} {}",
        EquippedObject::activate(&*owner, true, 0),
        EquippedObject::activate(&*owner, false, u32::MAX),
        EquippedObject::activate(&*owner, true, 3),
        b(any),
        states.len()
    ));
    out.line(&format!(
        "instance {} {} {}",
        owner.instance_to_sub_object_id(None),
        b(owner.sub_object_id_to_instance(99).is_some()),
        b(owner.sub_object_id_to_instance(5).is_some())
    ));
    let mut velocity = Vector::new(1.0, 1.0, 1.0);
    let has_velocity = owner.get_sub_object_velocity(40, &mut velocity);
    let mut center = Vector::new(1.0, 1.0, 1.0);
    let has_center = owner.get_sub_object_center_of_mass(40, &mut center);
    let mut group_center = Vector::new(2.0, 2.0, 2.0);
    let has_group_center = owner.get_sub_object_center_of_mass(9, &mut group_center);
    out.line(&format!(
        "motion {} {} {} {} {} {}",
        b(has_velocity),
        v(velocity),
        b(has_center),
        v(center),
        b(has_group_center),
        v(group_center)
    ));
    owner.connect_i_notify(Some(test_notify("ship")));
    droid.connect_server_equip(Some(test_notify("droid")));
    light.connect_client_equip(Some(test_notify("light")));
    armor.connect_server_equip(Some(test_notify("armor")));
    let damage = DamageList::new();
    damage.cause.set(DamageCause::Decay);
    damage.add_damage_entry(36, 0.0, DamageEntrySubObjectFate::Destroyed);
    damage.add_damage_entry(35, 3.0, DamageEntrySubObjectFate::Alive);
    damage.add_damage_entry(40, 0.0, DamageEntrySubObjectFate::Debris);
    damage.add_damage_entry(99, 0.0, DamageEntrySubObjectFate::Loot);
    damage.add_damage_entry(1, 10.0, DamageEntrySubObjectFate::Alive);
    owner.destroy_sub_objects(&damage, false);
    out.line(&format!("destroy log{}", take_fuse_log()));
    out.line(&format!(
        "after all [{}] live [{}]",
        walk_line(&owner, EquipType::All, true),
        walk_line(&owner, EquipType::All, false)
    ));
    let second = DamageList::new();
    second.add_damage_entry(37, 0.0, DamageEntrySubObjectFate::Disappear);
    second.add_damage_entry(35, 0.0, DamageEntrySubObjectFate::Destroyed);
    owner.destroy_sub_objects(&second, true);
    out.line(&format!("destroy2 log{}", take_fuse_log()));
    owner.equipped_object_base().equip_manager.clean_up();
    out.line(&format!(
        "cleaned size={} all [{}] log{}",
        owner.equipped_object_base().equip_manager.size(),
        walk_line(&owner, EquipType::All, true),
        take_fuse_log()
    ));
    out.line(&format!("total {}", f(owner.get_total_max_hit_points())));
    owner.disable_controllers();
    owner.disconnect_default();
    armor.activate(false);
    out.line(&format!("silent log{}", take_fuse_log()));
    out.line(&format!(
        "vibe {} base={} dock={}",
        owner.get_vibe(),
        b(owner.is_base()),
        owner.get_dock_target().value
    ));
}

fn eqobj_solar_groups(out: &mut Out) {
    let solar = Solar::new(GameObjectClass::Solar);
    let archetype: Rc<dyn ArchetypeRoot> = solar_archetype(5000.0);
    *solar.game_object_base().archetype.borrow_mut() = Some(archetype);
    solar.simple_object_base().hit_points.set(4000.0);
    let owner: Rc<dyn EquippedObject> = solar.clone();
    owner.connect_i_notify(Some(test_notify("solar")));
    let light = LightEquip::new(&owner, 40, &light_archetype(25.0, false), false);
    light.connect_server_equip(Some(test_notify("light")));
    let light_equip: Rc<dyn Equip> = light.clone();
    owner
        .equipped_object_base()
        .equip_manager
        .add_new_equipment(&light_equip);
    let specs: [(u16, i32, CollisionGroupType); 4] = [
        (7, 200, CollisionGroupType::Engine),
        (3, 100, CollisionGroupType::Fin),
        (12, 50, CollisionGroupType::Tail),
        (20, 75, CollisionGroupType::PortWing),
    ];
    for (id, hit_points, r#type) in specs {
        let group = CollisionGroupInstance::new(
            collision_group(id, hit_points, r#type, &format!("group{}", id)),
            owner.clone(),
        );
        owner
            .equipped_object_base()
            .collision_group_manager
            .add_group(&group);
    }
    let mut states = Vec::new();
    owner.get_collision_group_states(&mut states);
    out.line(&format!(
        "states {}",
        states
            .iter()
            .map(|state| format!("{}:{}", state.id, f(state.health)))
            .collect::<Vec<_>>()
            .join(" ")
    ));
    out.line(&format!("total {}", f(owner.get_total_max_hit_points())));
    for id in [3u16, 7, 12, 20, 9, 1] {
        out.line(&sub_object_line(&owner, id));
    }
    owner.set_sub_object_hit_points(7, 150.0);
    owner.set_sub_object_hit_points(7, 180.0);
    owner.set_sub_object_hit_points(12, 0.0);
    owner.set_sub_object_hit_points(3, 99.5);
    owner.set_sub_object_hit_points(20, -5.0);
    out.line(&format!("set log{}", take_fuse_log()));
    for id in [3u16, 7, 12, 20] {
        out.line(&sub_object_line(&owner, id));
    }
    let mut states = Vec::new();
    owner.get_collision_group_states(&mut states);
    out.line(&format!(
        "states {}",
        states
            .iter()
            .map(|state| format!("{}:{}", state.id, f(state.health)))
            .collect::<Vec<_>>()
            .join(" ")
    ));
    let damage = DamageList::new();
    damage.add_damage_entry(3, 0.0, DamageEntrySubObjectFate::Debris);
    damage.add_damage_entry(12, 0.0, DamageEntrySubObjectFate::Disappear);
    damage.add_damage_entry(7, 100.0, DamageEntrySubObjectFate::Alive);
    damage.add_damage_entry(40, 0.0, DamageEntrySubObjectFate::Destroyed);
    owner.destroy_sub_objects(&damage, true);
    out.line(&format!("destroy log{}", take_fuse_log()));
    for group in owner
        .equipped_object_base()
        .collision_group_manager
        .groups
        .borrow()
        .values()
    {
        out.line(&format!(
            "group {} dead={} destroyed={} fate={}",
            group.get_id(),
            b(group.is_dead()),
            b(group.is_destroyed()),
            fate_name(group.fate.get())
        ));
    }
    out.line(&format!(
        "total {} living={}",
        f(owner.get_total_max_hit_points()),
        owner
            .equipped_object_base()
            .collision_group_manager
            .count_living()
    ));
    let mut states = Vec::new();
    owner.get_collision_group_states(&mut states);
    out.line(&format!(
        "states {}",
        states
            .iter()
            .map(|state| format!("{}:{}", state.id, f(state.health)))
            .collect::<Vec<_>>()
            .join(" ")
    ));
    let mut velocity = Vector::new(1.0, 1.0, 1.0);
    let has_velocity = owner.get_sub_object_velocity(3, &mut velocity);
    let mut center = Vector::new(1.0, 1.0, 1.0);
    let has_center = owner.get_sub_object_center_of_mass(7, &mut center);
    out.line(&format!(
        "motion {} {} {} {}",
        b(has_velocity),
        v(velocity),
        b(has_center),
        v(center)
    ));
    owner.equipped_object_base().equip_manager.clean_up();
    out.line(&format!(
        "cleaned size={} can_delete={} destroyed={}",
        owner.equipped_object_base().equip_manager.size(),
        b(light.can_delete()),
        b(light.is_destroyed())
    ));
    let mut states = Vec::new();
    let any = owner.get_activate_state(&mut states);
    out.line(&format!(
        "activate {:?} {}",
        EquippedObject::activate(&*owner, true, 0),
        b(any)
    ));
}

fn test_ship(hit_points: f32) -> Rc<Ship> {
    let ship = Ship::new();
    let archetype = ship_archetype(hit_points);
    archetype.hold_size.set(10.0);
    let root: Rc<dyn ArchetypeRoot> = archetype;
    *ship.game_object_base().archetype.borrow_mut() = Some(root);
    ship.simple_object_base().hit_points.set(hit_points);
    ship
}

fn eqobj_attached(out: &mut Out) {
    let ship = test_ship(800.0);
    let owner: Rc<dyn EquippedObject> = ship.clone();
    let cloak_archetype = cloak_archetype(2.0, 3.0);
    cloak_archetype.base.base.base.hit_points.set(40.0);
    let pod_archetype = Rc::new_cyclic(|this: &Weak<ArchetypeCargoPod>| ArchetypeCargoPod {
        this: this.clone(),
        ..Default::default()
    });
    pod_archetype.base.base.base.hit_points.set(30.0);
    let specs: [(u16, Rc<dyn ArchetypeEquipment>); 6] = [
        (50, cloak_archetype.clone()),
        (51, pod_archetype.clone()),
        (52, power_archetype(10.0, 100.0)),
        (53, armor_archetype(70.0)),
        (54, light_archetype(5.0, true)),
        (
            55,
            Rc::new_cyclic(|this: &Weak<ArchetypeScanner>| ArchetypeScanner {
                this: this.clone(),
                ..Default::default()
            }) as Rc<dyn ArchetypeEquipment>,
        ),
    ];
    for (id, archetype) in &specs {
        let equip = owner
            .alloc_equip(*id, archetype, *id == 52)
            .expect("The equipment was allocated.");
        out.line(&format!(
            "alloc {} type={} active={} destroyed={} temporary={} references={}",
            equip.get_id(),
            equip.get_type().0,
            b(equip.is_active()),
            b(equip.is_destroyed()),
            b(equip.is_temporary()),
            archetype.archetype_root_base().reference_count.get()
        ));
        owner
            .equipped_object_base()
            .equip_manager
            .add_new_equipment(&equip);
    }
    let cloak = owner
        .equipped_object_base()
        .equip_manager
        .find_by_id(50)
        .unwrap()
        .downcast::<CloakingDeviceEquip>()
        .unwrap();
    out.line(&format!(
        "cloak timer={} cloaking={} cloaked={} percent={}",
        f(cloak.timer.get()),
        b(cloak.cloaking.get()),
        b(cloak.cloaked.get()),
        f(cloak.cloak_percent())
    ));
    let cargo = CargoEquip::new(
        &owner,
        60,
        &(armor_archetype(16.0) as Rc<dyn ArchetypeEquipment>),
        false,
    );
    cargo.initialize(0.5, 12, &CacheString::default());
    let cargo_equip: Rc<dyn Equip> = cargo.clone();
    owner
        .equipped_object_base()
        .equip_manager
        .add_new_equipment(&cargo_equip);
    out.line(&format!(
        "cargo count={} hp={} rel={} decaying={} active={}",
        cargo.get_count(),
        f(cargo.get_hit_points()),
        f(cargo.get_relative_health()),
        b(owner
            .equipped_object_base()
            .equip_manager
            .has_decaying_cargo()),
        b(cargo.is_active())
    ));
    let pod = owner
        .equipped_object_base()
        .equip_manager
        .find_by_id(51)
        .unwrap()
        .downcast::<CargoPodEquip>()
        .unwrap();
    out.line(&format!(
        "pod lootable={} contents={}",
        b(pod.is_lootable()),
        b(pod.get_contents().is_some())
    ));
    pod.fill_pod(cargo.clone());
    out.line(&format!(
        "pod lootable={} contents={} container={}",
        b(pod.is_lootable()),
        b(pod.get_contents().is_some()),
        b(cargo.container.borrow().is_some())
    ));
    out.line(&format!(
        "total {} max={}",
        f(owner.get_total_max_hit_points()),
        f(owner.get_max_hit_points())
    ));
    for id in [50u16, 51, 52, 53, 54, 55, 60] {
        out.line(&sub_object_line(&owner, id));
    }
    owner.set_sub_object_hit_points(50, 3.5);
    owner.set_sub_object_hit_points(51, 45.0);
    owner.set_sub_object_hit_points(60, 4.0);
    for id in [50u16, 51, 60] {
        out.line(&sub_object_line(&owner, id));
    }
    cloak.connect_server_equip(Some(test_notify("cloak")));
    pod.connect_server_equip(Some(test_notify("pod")));
    cargo.connect_server_equip(Some(test_notify("cargo")));
    owner.connect_i_notify(Some(test_notify("ship")));
    let damage = DamageList::new();
    damage.cause.set(DamageCause::Decay);
    damage.add_damage_entry(50, 0.0, DamageEntrySubObjectFate::Debris);
    damage.add_damage_entry(60, 0.0, DamageEntrySubObjectFate::Destroyed);
    owner.destroy_sub_objects(&damage, false);
    out.line(&format!(
        "destroy log{} cloak_fate={} pod_contents={} cargo_container={}",
        take_fuse_log(),
        fate_name(cloak.attached_equip_base().fate.get()),
        b(pod.get_contents().is_some()),
        b(cargo.container.borrow().is_some())
    ));
    let second = DamageList::new();
    second.add_damage_entry(51, 0.0, DamageEntrySubObjectFate::Loot);
    owner.destroy_sub_objects(&second, true);
    out.line(&format!(
        "destroy2 log{} pod_fate={}",
        take_fuse_log(),
        fate_name(pod.attached_equip_base().fate.get())
    ));
    let update = cloak.update(0.5, UpdateLevel::Full);
    out.line(&format!("update {} {}", b(update), f(cloak.timer.get())));
    owner.equipped_object_base().equip_manager.clean_up();
    out.line(&format!(
        "cleaned size={} all [{}] log{} references={} {}",
        owner.equipped_object_base().equip_manager.size(),
        walk_line(&owner, EquipType::All, true),
        take_fuse_log(),
        cloak_archetype.base.base.base.reference_count.get(),
        pod_archetype.base.base.base.reference_count.get()
    ));
}

fn test_loot(id: u32, position: Vector, units: u32, volume: f32) -> Rc<Loot> {
    let loot = Loot::new(GameObjectClass::Loot);
    loot.simple_object_base().id.set(ObjectId::new(id));
    loot.set_position(position);
    loot.units.set(units);
    let contents = armor_archetype(10.0);
    contents.base.volume.set(volume);
    let contents: Rc<dyn ArchetypeEquipment> = contents;
    *loot.contents.borrow_mut() = Some(contents);
    loot
}

fn eqobj_tractor(out: &mut Out) {
    let ship = test_ship(500.0);
    ship.set_position(Vector::new(100.0, 0.0, 0.0));
    let tractor_archetype = Rc::new_cyclic(|this: &Weak<ArchetypeTractor>| ArchetypeTractor {
        this: this.clone(),
        ..Default::default()
    });
    tractor_archetype.max_length.set(400.0);
    tractor_archetype.reach_speed.set(150.0);
    let tractor = TractorEquip::new(&ship, 70, &tractor_archetype, false);
    let tractor_equip: Rc<dyn Equip> = tractor.clone();
    ship.equipped_object_base()
        .equip_manager
        .add_new_equipment(&tractor_equip);
    tractor.connect_server_equip(Some(test_notify("tractor")));
    out.line(&format!(
        "tractor range={} source={} active={} arms={}",
        f(tractor.get_range()),
        v(tractor.get_source_position()),
        b(tractor.is_active()),
        tractor.count_active_arms()
    ));
    let near = test_loot(1001, Vector::new(100.0, 50.0, -200.0), 3, 2.0);
    let far = test_loot(1002, Vector::new(900.0, 0.0, 0.0), 1, 1.0);
    let empty = test_loot(1003, Vector::new(110.0, 0.0, 0.0), 0, 1.0);
    let bulky = test_loot(1004, Vector::new(120.0, 0.0, 0.0), 1, 50.0);
    let second = test_loot(1005, Vector::new(160.0, 10.0, 0.0), 2, 1.5);
    out.line(&format!(
        "verify {:?} {:?} {:?} {:?} {:?} {:?}",
        tractor.verify_target(None),
        tractor.verify_target(Some(&near)),
        tractor.verify_target(Some(&far)),
        tractor.verify_target(Some(&empty)),
        tractor.verify_target(Some(&bulky)),
        tractor.verify_target(Some(&second))
    ));
    out.line(&format!(
        "add {:?} {:?} {:?} log{}",
        tractor.add_target(Some(&far)),
        tractor.add_target(Some(&near)),
        tractor.add_target(Some(&second)),
        take_fuse_log()
    ));
    out.line(&format!(
        "arms={} active={} hold={}",
        tractor.count_active_arms(),
        b(tractor.is_active()),
        f(ship.get_cargo_hold_remaining())
    ));
    for step in 0..12 {
        let result = tractor.update(0.25, UpdateLevel::Full);
        let mut text = format!(
            "step{} {} arms={} active={}",
            step,
            b(result),
            tractor.count_active_arms(),
            b(tractor.is_active())
        );
        for arm in tractor.arms.borrow().iter() {
            text.push_str(&format!(
                " [{:?} {} {} {} {:?}]",
                arm.mode.get(),
                v(arm.reach.get()),
                f(arm.hold_time_left.get()),
                v(arm.get_tip_position()),
                arm.error_code.get()
            ));
        }
        out.line(&text);
        out.line(&format!("  log{}", take_fuse_log()));
        if step == 5 {
            second.units.set(0);
        }
    }
    out.line(&format!(
        "found {} {}",
        b(tractor.get_tractor_arm(ObjectId::new(1001)).is_some()),
        b(tractor.get_tractor_arm(ObjectId::new(1005)).is_some())
    ));
    tractor.remove_target(ObjectId::new(1001));
    out.line(&format!(
        "removed arms={} active={} log{}",
        tractor.count_active_arms(),
        b(tractor.is_active()),
        take_fuse_log()
    ));
}
