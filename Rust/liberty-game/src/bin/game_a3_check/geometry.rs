use crate::out::Out;
use crate::out::b;
use crate::out::f;
use crate::out::m;
use crate::out::q;
use crate::out::v;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Quaternion;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_game::GameRandom;
use liberty_game::common::ai::BoxExtents;
use liberty_game::common::ai::DirectionPickerState;
use liberty_game::common::ai::DirectionWeights;
use liberty_game::common::ai::IDirectionPicker;
use liberty_game::common::ai::IntersectionTests;
use liberty_game::common::ai::PaceKeeper;
use liberty_game::common::ai::PaceZone;
use liberty_game::common::ai::PathfindManager;
use liberty_game::common::ai::PathfindManagerBox;
use liberty_game::common::ai::PathfindManagerCapsule;
use liberty_game::common::ai::PathfindManagerSphere;
use liberty_game::common::ai::PathfindManagerTimer;
use liberty_game::common::ai::PathfindRay;
use liberty_game::common::ai::PathfindRayMemory;
use liberty_game::common::ai::TurnHelper;
use std::rc::Rc;

struct Lcg {
    state: u32,
}

impl Lcg {
    fn new(seed: u32) -> Lcg {
        Lcg { state: seed }
    }
    fn next(&mut self) -> u32 {
        self.state = self.state.wrapping_mul(1664525).wrapping_add(1013904223);
        self.state
    }
    fn f(&mut self, low: f32, high: f32) -> f32 {
        let unit = (self.next() >> 8) as f32 / 16777216.0;
        low + (high - low) * unit
    }
    fn v(&mut self, low: f32, high: f32) -> Vector {
        let x = self.f(low, high);
        let y = self.f(low, high);
        let z = self.f(low, high);
        Vector::new(x, y, z)
    }
    fn i(&mut self, count: i32) -> i32 {
        ((self.next() >> 8) % count as u32) as i32
    }
    fn q(&mut self) -> Quaternion {
        let w = self.f(-1.0, 1.0);
        let x = self.f(-1.0, 1.0);
        let y = self.f(-1.0, 1.0);
        let z = self.f(-1.0, 1.0);
        let mut quaternion = Quaternion::new(w, x, y, z);
        quaternion.normalize();
        quaternion
    }
    fn m(&mut self) -> Matrix3 {
        Matrix3::from_quaternion(self.q())
    }
    fn t(&mut self, range: f32) -> Transform {
        let orientation = self.m();
        Transform::new(orientation, self.v(-range, range))
    }
}

pub fn run(out: &mut Out) {
    if out.scenario("geo-intersection") {
        intersection(out);
    }
    if out.scenario("geo-turn-helper") {
        turn_helper(out);
    }
    if out.scenario("geo-pathfind-shapes") {
        pathfind_shapes(out);
    }
    if out.scenario("geo-direction-picker") {
        direction_picker(out);
    }
    if out.scenario("geo-pace-keeper") {
        pace_keeper(out);
    }
}

fn extents(lcg: &mut Lcg) -> BoxExtents {
    let low = lcg.v(-150.0, 50.0);
    let size = lcg.v(-20.0, 250.0);
    let high = low + size;
    BoxExtents {
        low_x: low.x,
        high_x: high.x,
        low_y: low.y,
        high_y: high.y,
        low_z: low.z,
        high_z: high.z,
    }
}

fn intersection(out: &mut Out) {
    let mut lcg = Lcg::new(1);
    for i in 0..300 {
        let origin = lcg.v(-600.0, 600.0);
        let mut direction = lcg.v(-1.0, 1.0);
        direction.normalize();

        let center = lcg.v(-400.0, 400.0);
        let radius = lcg.f(1.0, 500.0);
        let (sphere_hit, distance) =
            IntersectionTests::intersect_sphere(origin, direction, center, radius);
        out.line(&format!("sphere {} {} {}", i, b(sphere_hit), f(distance)));

        let transform = lcg.t(300.0);
        let box_extents = extents(&mut lcg);
        let box_origin_point = if i % 6 == 0 {
            transform.rotate_translate(Vector::new(
                (box_extents.low_x + box_extents.high_x) * 0.5,
                (box_extents.low_y + box_extents.high_y) * 0.5,
                (box_extents.low_z + box_extents.high_z) * 0.5,
            ))
        } else {
            origin
        };
        let mut box_point = Vector::default();
        let (box_hit, inside) = IntersectionTests::intersect_box(
            box_origin_point,
            direction,
            transform,
            box_extents,
            &mut box_point,
        );
        out.line(&format!(
            "box {} {} {} {}",
            i,
            b(box_hit),
            b(inside),
            v(box_point)
        ));

        let other_transform = lcg.t(300.0);
        let other_extents = extents(&mut lcg);
        let collide = IntersectionTests::boxes_collide(
            transform,
            box_extents,
            other_transform,
            other_extents,
        );
        out.line(&format!("collide {} {}", i, b(collide)));

        let capsule = PathfindManagerCapsule::new();
        let capsule_radius = lcg.f(5.0, 300.0);
        capsule.radius.set(capsule_radius);
        let start = lcg.v(-300.0, 300.0);
        capsule.axis.start.set(start);
        let delta = lcg.v(-300.0, 300.0);
        capsule.axis.delta.set(delta);
        let capsule_direction = if i % 7 == 0 {
            let mut aligned = delta;
            aligned.normalize();
            aligned
        } else {
            direction
        };
        let capsule_origin = if i % 5 == 0 {
            start + delta * 0.5
        } else {
            origin
        };
        let mut capsule_point = Vector::default();
        let capsule_hit = IntersectionTests::intersect_capsule(
            capsule_origin,
            capsule_direction,
            &capsule,
            &mut capsule_point,
        );
        let mut parameters = [0.0f32; 2];
        let count = IntersectionTests::find_capsule_intersections(
            capsule_origin,
            capsule_direction,
            &capsule,
            &mut parameters,
        );
        let point = lcg.v(-400.0, 400.0);
        let in_capsule = IntersectionTests::in_capsule(point, &capsule);
        out.line(&format!(
            "capsule {} {} {} {} {} {} {} {}",
            i,
            b(capsule_hit),
            v(capsule_point),
            count,
            f(parameters[0]),
            f(parameters[1]),
            b(in_capsule),
            v(capsule.get_center())
        ));

        let denominator = if i % 5 == 0 { 0.0 } else { lcg.f(-2.0, 2.0) };
        let numerator = lcg.f(-3.0, 3.0);
        let mut entry = lcg.f(-1.0, 1.0);
        let span = lcg.f(0.0, 3.0);
        let mut exit = entry + span;
        let slab = IntersectionTests::clip_to_slab(denominator, numerator, &mut entry, &mut exit);
        out.line(&format!("slab {} {} {} {}", i, b(slab), f(entry), f(exit)));

        let half_x = lcg.f(1.0, 100.0);
        let half_y = lcg.f(1.0, 100.0);
        let half_z = lcg.f(1.0, 100.0);
        let half = [half_x, half_y, half_z];
        let box_origin = lcg.v(-150.0, 150.0);
        let mut line_entry = 0.0f32;
        let mut line_exit = f32::MAX;
        let clipped = IntersectionTests::clip_line_to_box(
            box_origin,
            direction,
            &half,
            &mut line_entry,
            &mut line_exit,
        );
        out.line(&format!(
            "clip {} {} {} {}",
            i,
            b(clipped),
            f(line_entry),
            f(line_exit)
        ));

        let mut axis = lcg.v(-5.0, 5.0);
        let mut first = Vector::default();
        let mut second = Vector::default();
        IntersectionTests::generate_orthonormal_basis(&mut first, &mut second, &mut axis, false);
        out.line(&format!(
            "basis {} {} {} {}",
            i,
            v(first),
            v(second),
            v(axis)
        ));
    }
}

fn turn_helper(out: &mut Out) {
    let mut lcg = Lcg::new(2);
    GameRandom::seed(77);
    for i in 0..200 {
        let a = lcg.v(-2.0, 2.0);
        let c = lcg.v(-2.0, 2.0);
        out.line(&format!(
            "dot {} {} {}",
            i,
            f(TurnHelper::clamped_dot(a, c)),
            v(TurnHelper::project(a, c))
        ));

        let first_radius = lcg.f(1.0, 50.0);
        let first_start = lcg.v(-200.0, 200.0);
        let first_end = lcg.v(-200.0, 200.0);
        let second_radius = lcg.f(1.0, 50.0);
        let second_start = lcg.v(-200.0, 200.0);
        let second_end = if i % 6 == 0 {
            second_start + (first_end - first_start)
        } else {
            lcg.v(-200.0, 200.0)
        };
        let mut fraction = 0.0f32;
        let collides = TurnHelper::get_collision_time(
            first_radius,
            first_start,
            first_end,
            second_radius,
            second_start,
            second_end,
            &mut fraction,
        );
        out.line(&format!("collision {} {} {}", i, b(collides), f(fraction)));

        let orientation = lcg.m();
        let target = lcg.v(-500.0, 500.0);
        let from = lcg.v(-500.0, 500.0);
        out.line(&format!(
            "angle {} {}",
            i,
            f(TurnHelper::get_angle_orientation_target_from(
                orientation,
                target,
                from
            ))
        ));

        let direction = if i % 9 == 0 {
            Vector::new(0.0, 0.00001, 0.0)
        } else {
            lcg.v(-1.0, 1.0)
        };
        let up = if i % 8 == 0 {
            direction
        } else {
            lcg.v(-1.0, 1.0)
        };
        let with_up = TurnHelper::get_orientation_orientation_direction_up_direction(
            orientation,
            direction,
            Some(up),
        );
        let without_up = TurnHelper::get_orientation_orientation_direction_up_direction(
            orientation,
            direction,
            None,
        );
        out.line(&format!("orient {} {} {}", i, m(with_up), m(without_up)));

        let target_orientation = lcg.m();
        let (throttle, angle) = TurnHelper::get_angular_throttle(orientation, target_orientation);
        out.line(&format!("angular {} {} {}", i, v(throttle), f(angle)));
        out.line(&format!(
            "rotate {} {}",
            i,
            v(TurnHelper::rotate(orientation, a.x, a.y, a.z))
        ));

        let mut level = lcg.m();
        let cosine = lcg.f(0.3, 1.0);
        let built = TurnHelper::try_build_level_orientation(
            direction,
            &mut level,
            cosine,
            if i % 2 == 0 { Some(up) } else { None },
        );
        let level_orientation = TurnHelper::get_level_orientation(orientation, direction, up);
        out.line(&format!(
            "level {} {} {} {}",
            i,
            b(built),
            m(level),
            m(level_orientation)
        ));

        let mut value = lcg.f(-3.0, 3.0);
        TurnHelper::clamp(&mut value, -1.0, 1.0);
        out.line(&format!(
            "clamp {} {} {}",
            i,
            f(value),
            f(TurnHelper::get_distance_first_second(a, c))
        ));

        let mut rolled = orientation;
        let roll_angle = lcg.f(-3.2, 3.2);
        TurnHelper::roll_orientation(&mut rolled, roll_angle);
        let error = lcg.f(0.0, 3.0);
        let range = lcg.f(-0.5, 2.0);
        out.line(&format!(
            "roll {} {} {}",
            i,
            m(rolled),
            f(TurnHelper::get_roll_ratio(error, range))
        ));

        let scale = if i % 4 == 0 { 0.001f32 } else { 1.0 };
        out.line(&format!(
            "normalized {} {}",
            i,
            v(TurnHelper::normalized(a * scale))
        ));

        let cone = lcg.f(0.0, 1.5);
        let roll = if i % 3 == 0 { 0.0 } else { lcg.f(0.0, 1.0) };
        out.line(&format!(
            "random {} {}",
            i,
            m(TurnHelper::get_random_orientation(orientation, cone, roll))
        ));

        let mut from_unit = a;
        from_unit.normalize();
        let mut to_unit = c;
        to_unit.normalize();
        if i % 11 == 0 {
            to_unit = from_unit;
        } else if i % 13 == 0 {
            to_unit = -from_unit;
        }
        let turn_fraction = lcg.f(0.0, 1.0);
        let toward = PathfindManager::turn_toward(from_unit, to_unit, turn_fraction);
        let rotated = PathfindManager::rotate_toward(from_unit, to_unit, turn_fraction);
        out.line(&format!("toward {} {} {}", i, v(toward), v(rotated)));
        let rotation_angle = turn_fraction * 3.0;
        out.line(&format!(
            "rotation {} {}",
            i,
            q(PathfindRay::get_rotation(a, rotation_angle))
        ));
    }
}

fn pathfind_shapes(out: &mut Out) {
    let mut lcg = Lcg::new(3);
    GameRandom::seed(99);
    let memory = PathfindRayMemory::new();
    for i in 0..150 {
        let r#box = PathfindManagerBox::new();
        let box_transform = lcg.t(200.0);
        r#box.transform.set(box_transform);
        let half_extents = lcg.v(1.0, 150.0);
        r#box.half_extents.set(half_extents);
        let point = lcg.v(-300.0, 300.0);
        let local = lcg.v(-200.0, 200.0);
        let mut closest = Vector::default();
        let outside = r#box.get_closest_point(local, &mut closest);
        out.line(&format!(
            "box {} {} {} {} {}",
            i,
            b(outside),
            v(closest),
            f(r#box.get_distance_squared(point)),
            b(r#box.contains(point))
        ));

        let sphere = PathfindManagerSphere::new();
        let sphere_center = lcg.v(-300.0, 300.0);
        sphere.center.set(sphere_center);
        let sphere_radius = lcg.f(1.0, 300.0);
        sphere.radius.set(sphere_radius);
        out.line(&format!("sphere {} {}", i, f(sphere.get_distance(point))));

        let mut timer = PathfindManagerTimer::new();
        let period = lcg.f(0.05, 2.0);
        timer.set(period);
        let mut fired = String::new();
        for _ in 0..5 {
            let interval = lcg.f(0.0, 1.0);
            let due = timer.update(interval);
            fired.push_str(&format!(" {} {}", b(due), f(timer.time)));
        }
        out.line(&format!("timer {} {}{}", i, f(timer.period), fired));

        let claims = lcg.i(4);
        for _ in 0..claims {
            let hit = memory.claim_hit();
            let position = lcg.v(-500.0, 500.0);
            hit.position.set(position);
            let normal = lcg.v(-1.0, 1.0);
            hit.normal.set(normal);
            let seconds = lcg.f(0.1, 3.0);
            hit.seconds_left.set(seconds);
        }
        let elapsed = lcg.f(0.0, 1.0);
        memory.update(elapsed);
        let memory_transform = lcg.t(300.0);
        let mut away = Vector::default();
        let found = memory.get_direction(memory_transform, &mut away);
        out.line(&format!(
            "memory {} {} {} {}",
            i,
            memory.search_start.get(),
            b(found),
            v(away)
        ));
    }
}

struct Picker {
    state: Rc<DirectionPickerState>,
}

impl IDirectionPicker for Picker {
    fn direction_picker_state(&self) -> Rc<DirectionPickerState> {
        self.state.clone()
    }
}

fn direction_picker(out: &mut Out) {
    let mut lcg = Lcg::new(4);
    GameRandom::seed(5);
    let picker = Picker {
        state: DirectionPickerState::new(),
    };
    let initial = picker.weights();
    out.line(&format!(
        "initial {} {} {} {} {}",
        f(initial.left),
        f(initial.right),
        f(initial.up),
        f(initial.down),
        picker.last_direction() as i32
    ));
    for round in 0..40 {
        let left = if round % 5 == 1 { 0.0 } else { lcg.f(0.0, 2.0) };
        let right = lcg.f(0.0, 2.0);
        let up = if round % 7 == 3 { 0.0 } else { lcg.f(0.0, 2.0) };
        let down = lcg.f(0.0, 2.0);
        picker
            .state
            .weights
            .set(DirectionWeights::new(left, right, up, down));
        let mut picks = String::new();
        for _ in 0..6 {
            picks.push_str(&format!(" {}", picker.pick_direction() as i32));
        }
        out.line(&format!(
            "pick {}{} {}",
            round,
            picks,
            picker.last_direction() as i32
        ));
    }
}

fn pace_keeper(out: &mut Out) {
    let mut lcg = Lcg::new(5);
    let keeper = PaceKeeper::new();
    out.line(&format!(
        "initial {} {} {}",
        f(keeper.near_distance.get()),
        f(keeper.far_distance.get()),
        f(keeper.speed_ratio.get())
    ));
    for i in 0..50 {
        let near = lcg.f(0.0, 2000.0);
        keeper.near_distance.set(near);
        let far = lcg.f(0.0, 5000.0);
        keeper.far_distance.set(far);
        let ratio = lcg.f(1.0, 10.0);
        keeper.speed_ratio.set(ratio);
        out.line(&format!(
            "distances {} {} {} {} {}",
            i,
            f(keeper.get_near_distance(false)),
            f(keeper.get_near_distance(true)),
            f(keeper.get_far_distance(false)),
            f(keeper.get_far_distance(true))
        ));
        let bits = lcg.i(64);
        let zone = PaceZone::new(bits & 1 != 0, bits & 2 != 0, bits & 4 != 0);
        let other = PaceZone::new(bits & 8 != 0, bits & 16 != 0, bits & 32 != 0);
        let union = zone.union(other);
        out.line(&format!(
            "zone {} {} {} {}",
            i,
            b(union.within_clearance),
            b(union.near),
            b(union.far)
        ));
    }
}
