use crate::out::{Out, b, d, f, m, q, t, v};
use liberty_engine::mathematics::{Matrix3, Quaternion, Transform, Vector};
use liberty_engine::scene::{
    EngineInstance, HardpointInfo, IInstanceHandler, JointInfo, JointType, LocalInstanceHandler,
    PartName, SceneEngine,
};
use liberty_game::GameRandom;
use liberty_game::common::*;
use liberty_physics::world::{PhysicsBodyParameters, PhysicsGolemParameters};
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
    if out.scenario("sim-orientation") {
        orientation(out);
    }
    if out.scenario("sim-random-points") {
        random_points(out);
    }
    if out.scenario("sim-spline") {
        spline(out);
    }
    if out.scenario("sim-dead-reckoning") {
        dead_reckoning(out);
    }
    if out.scenario("sim-remote-simulation") {
        remote_simulation(out);
    }
    if out.scenario("sim-geometry-intersect") {
        geometry_intersect(out);
    }
    if out.scenario("sim-geometry-shapes") {
        geometry_shapes(out);
    }
    if out.scenario("sim-spatial") {
        spatial(out);
    }
    if out.scenario("sim-asteroid-cubes") {
        asteroid_cubes(out);
    }
    if out.scenario("sim-physics-statics") {
        physics_statics(out);
    }
    if out.scenario("sim-star-system") {
        star_system(out);
    }
    if out.scenario("sim-scene") {
        scene(out);
    }
    run_exclusion(out);
    run_objects(out);
}

fn orientation(out: &mut Out) {
    let mut random = Lcg::new(11);
    let special = [
        Vector::new(0.0, 0.0, 0.0),
        Vector::new(0.0, 0.0, 5.0),
        Vector::new(0.0, 5.0, 0.0),
        Vector::new(0.00001, 0.0, -3.0),
        Vector::new(1.0, 0.0, 0.0),
        Vector::new(0.0, -2.0, 0.0),
    ];
    for direction in special {
        out.line(&format!(
            "{} {} {}",
            v(direction),
            m(OrientationMatrices::look(direction)),
            m(OrientationMatrices::look_y_up(direction))
        ));
    }
    for _ in 0..200 {
        let direction = random.v(-10.0, 10.0);
        out.line(&format!(
            "look {} {}",
            m(OrientationMatrices::look(direction)),
            m(OrientationMatrices::look_y_up(direction))
        ));
        let transform = random.t(100.0);
        let target = random.v(-100.0, 100.0);
        out.line(&format!(
            "at {}",
            m(OrientationMatrices::look_at(transform, target))
        ));
        let along = transform.translation - transform.orientation.get_j() * 10.0;
        out.line(&format!(
            "at2 {} {}",
            m(OrientationMatrices::look_at(transform, along)),
            m(OrientationMatrices::look_at(
                transform,
                transform.translation
            ))
        ));
        let angles = random.v(-360.0, 360.0);
        out.line(&format!(
            "ypr {} {}",
            m(OrientationMatrices::from_yaw_pitch_roll(angles)),
            m(OrientationMatrices::from_euler_angles(angles))
        ));
    }
    out.line(&format!(
        "small {}",
        m(OrientationMatrices::from_yaw_pitch_roll(Vector::new(
            0.005, 0.02, -0.001
        )))
    ));
}

fn random_points(out: &mut Out) {
    let mut random = Lcg::new(23);
    GameRandom::seed(1234);
    for _ in 0..200 {
        let radius = random.f(1.0, 500.0);
        let height = random.f(1.0, 300.0);
        out.line(&format!(
            "{} {}",
            v(RandomPoints::on_unit_sphere()),
            v(RandomPoints::inside_sphere(radius))
        ));
        out.line(&format!(
            "{} {}",
            v(RandomPoints::inside_cylinder(radius, height)),
            v(RandomPoints::inside_ring(radius * 2.0, radius, height))
        ));
        let mut direction = random.v(-1.0, 1.0);
        direction.normalize();
        out.line(&format!(
            "{} {}",
            v(RandomPoints::in_cone(direction, 0.1, 0.8)),
            v(RandomPoints::in_cone(Vector::new(0.0, 0.0, 1.0), 0.0, 0.5))
        ));
        out.line(&format!(
            "{} {}",
            v(RandomPoints::vector_of_length(radius)),
            d(RandomPoints::random_up_to(radius as f64))
        ));
    }
}

fn spline(out: &mut Out) {
    let mut random = Lcg::new(37);
    for _ in 0..50 {
        let segment = CatmullRomSplineSegment::new();
        for index in 0..4 {
            let point = random.v(-1000.0, 1000.0);
            segment.points.borrow_mut()[index] = point;
        }
        out.line(&format!("length {}", f(segment.get_spline_length())));
        for step in 0..=10 {
            out.line(&v(segment.calculate_spline_vector(step as f32 * 0.1)));
        }
        let point = random.v(-1000.0, 1000.0);
        let start = random.f(0.0, 0.5);
        out.line(&format!(
            "near {} {}",
            f(segment.find_fraction_near_point(point, start, 0.01)),
            f(segment.find_fraction_near_point(segment.calculate_spline_vector(0.7), 0.0, 0.05))
        ));
    }
}

fn print_reckoned(out: &mut Out, vector: &Rc<DeadReckonedVector>) {
    out.line(&format!(
        "{} {} {} {} {} {} {} {}",
        v(vector.get_projected_position()),
        v(vector.tracked_position.get()),
        v(vector.velocity.get()),
        v(vector.acceleration.get()),
        v(vector.blend_velocity.get()),
        v(vector.blend_acceleration.get()),
        d(vector.converge_time.get()),
        d(vector.elapsed_time.get())
    ));
}

fn dead_reckoning(out: &mut Out) {
    let mut random = Lcg::new(41);
    for path in 0..6 {
        let vector = DeadReckonedVector::new();
        let mut time = 0.0f64;
        let mut position = random.v(-100.0, 100.0);
        let velocity = random.v(-50.0, 50.0);
        let mut curve = random.v(-5.0, 5.0);
        for step in 0..40 {
            let interval = if random.i(7) == 0 {
                0.0
            } else {
                random.f(0.05, 0.4) as f64
            };
            time += interval;
            match path % 3 {
                0 => position += velocity * interval as f32,
                1 => {
                    curve += random.v(-2.0, 2.0);
                    position += (velocity + curve) * interval as f32;
                }
                _ => {
                    position = if step % 2 == 0 {
                        position + velocity
                    } else {
                        position - velocity
                    }
                }
            }
            vector.add_sample(position, time);
            print_reckoned(out, &vector);
            let advance = random.f(0.0, 0.3) as f64;
            vector.advance(advance);
            print_reckoned(out, &vector);
            vector.normalize_projected_position();
            vector.normalize_tracked_position();
            let probe = random.v(-100.0, 100.0);
            out.line(&format!(
                "{} {} {} {}",
                d(vector.position_error(probe)),
                d(vector.angle_error(probe)),
                v(vector.project_velocity(advance)),
                v(vector.get_sample(step % 3))
            ));
        }
        vector.reset();
        vector.advance(0.5);
        print_reckoned(out, &vector);
    }
}

fn remote_simulation(out: &mut Out) {
    let mut random = Lcg::new(43);
    let state = RemotePhysicsSimulationState::new();
    let mut time = 0.0f64;
    let mut position = random.v(-500.0, 500.0);
    let velocity = random.v(-80.0, 80.0);
    for step in 0..80 {
        if step % 3 == 0 {
            time += random.f(0.05, 0.3) as f64;
            position = position + velocity * 0.2 + random.v(-1.0, 1.0);
            let orientation = random.q();
            state.remote_update(position, orientation, time);
        }
        state.advance(random.f(0.01, 0.1) as f64);
        out.line(&format!(
            "{} {} {} {} {} {}",
            v(state.predicted_position.get()),
            v(state.predicted_velocity.get()),
            q(state.predicted_orientation.get()),
            d(state.get_simulation_time()),
            state.get_sample_count(),
            v(state.get_latest_update())
        ));
        let observer = random.v(-2000.0, 2000.0);
        let probe = position + random.v(-3.0, 3.0);
        let orientation = random.q();
        out.line(&format!(
            "sync {} {}",
            b(state.check_for_sync(observer, probe, orientation)),
            d(state.sync_interval())
        ));
    }
    state.reset();
    out.line(&format!(
        "reset {} {}",
        v(state.predicted_velocity()),
        state.sample_count()
    ));
}

fn segment(random: &mut Lcg, range: f32) -> Rc<GeometrySegment> {
    let start = random.v(-range, range);
    let end = random.v(-range, range);
    GeometrySegment::new(start, end)
}

fn geometry_intersect(out: &mut Out) {
    let mut random = Lcg::new(47);
    for _ in 0..300 {
        let mut point = Vector::default();
        let sphere = GeometrySphere::new_sphere_center_sphere_radius(
            random.v(-50.0, 50.0),
            random.f(1.0, 60.0),
        );
        let hit = Geometry::intersect(sphere, &segment(&mut random, 100.0), &mut point);
        out.line(&format!("sphere {} {}", b(hit), v(point)));

        let transform = random.t(50.0);
        let ellipsoid = Rc::new(GeometryEllipsoid {
            this: Default::default(),
            transform,
            radii: std::cell::Cell::new(random.v(5.0, 60.0)),
        });
        let mut point = Vector::default();
        let hit =
            Geometry::intersect_ellipsoid(&ellipsoid, &segment(&mut random, 100.0), &mut point);
        out.line(&format!("ellipsoid {} {}", b(hit), v(point)));

        let transform = random.t(50.0);
        let radius = random.f(5.0, 60.0);
        let height = random.f(5.0, 120.0);
        let cylinder = Rc::new(GeometryCylinder {
            this: Default::default(),
            transform,
            radius,
            height,
        });
        let mut point = Vector::default();
        let hit = Geometry::intersect_cylinder(&cylinder, &segment(&mut random, 100.0), &mut point);
        out.line(&format!("cylinder {} {}", b(hit), v(point)));

        let transform = random.t(50.0);
        let inner = random.f(5.0, 40.0);
        let outer = inner + random.f(1.0, 40.0);
        let height = random.f(5.0, 120.0);
        let ring = Rc::new(GeometryRing {
            this: Default::default(),
            transform,
            outer,
            inner,
            height,
        });
        let mut point = Vector::default();
        let hit = Geometry::intersect_ring(&ring, &segment(&mut random, 100.0), &mut point);
        out.line(&format!("ring {} {}", b(hit), v(point)));

        let transform = random.t(50.0);
        let size = random.v(5.0, 100.0);
        let r#box = Rc::new(GeometryBox {
            this: Default::default(),
            transform,
            size,
        });
        let mut point = Vector::default();
        let hit = Geometry::intersect_box(&r#box, &segment(&mut random, 100.0), &mut point);
        out.line(&format!("box {} {}", b(hit), v(point)));
    }
}

fn geometry_shapes(out: &mut Out) {
    let mut random = Lcg::new(53);
    for _ in 0..150 {
        let oriented = GeometryOrientedBox::new(random.t(50.0), random.v(1.0, 40.0));
        let point = random.v(-80.0, 80.0);
        let mut closest = Vector::default();
        let local = random.v(-40.0, 40.0);
        let outside = oriented.closest_point(local, &mut closest);
        out.line(&format!(
            "obox {} {} {} {}",
            v(oriented.get_closest_point(point)),
            f(oriented.get_distance_squared(point)),
            b(outside),
            v(closest)
        ));

        let ellipsoid = GeometryScaledEllipsoid::new(random.t(50.0), random.v(1.0, 60.0));
        let mut direction = random.v(-1.0, 1.0);
        direction.normalize();
        let plane: Rc<dyn GeometryPlane> = GeometryPlaneBase::new_rc();
        plane.set(random.v(-50.0, 50.0), random.v(-1.0, 1.0));
        out.line(&format!(
            "ellipsoid {} {} {} {} {} {} {}",
            f(ellipsoid.get_min_radius()),
            f(ellipsoid.get_radius(direction)),
            f(ellipsoid.get_distance(point)),
            f(ellipsoid.get_distance(ellipsoid.transform.translation)),
            ellipsoid.classify(&plane) as i32,
            plane.classify(point, random.f(0.0, 30.0)) as i32,
            f(plane.distance(point))
        ));
        ellipsoid.set_radii(random.v(1.0, 60.0));
        out.line(&format!("scaled {}", m(ellipsoid.scaled.get())));

        let frustum = GeometryFrustum::new(
            random.t(100.0),
            random.f(0.3, 2.5),
            random.f(0.3, 2.0),
            random.f(50.0, 3000.0),
        );
        for side in 0..7 {
            let plane = frustum.get_plane(side);
            out.line(&format!(
                "plane {} {}",
                v(plane.geometry_plane_base().normal.get()),
                f(plane.geometry_plane_base().offset.get())
            ));
        }
        let sphere = GeometrySphere::new_sphere_center_sphere_radius(
            random.v(-500.0, 500.0),
            random.f(1.0, 300.0),
        );
        out.line(&format!(
            "cull {} {}",
            b(Geometry::frustum_cull_sphere(&frustum, sphere)),
            b(Geometry::frustum_cull_ellipsoid(&frustum, &ellipsoid))
        ));
        let near = GeometryScaledEllipsoid::new(
            Transform::new(
                frustum.transform.orientation,
                frustum.transform.translation
                    - frustum.transform.orientation.get_k() * frustum.far_distance,
            ),
            random.v(10.0, 400.0),
        );
        out.line(&format!(
            "cullfar {}",
            b(Geometry::frustum_cull_ellipsoid(&frustum, &near))
        ));

        let axis = random.v(-1.0, 1.0);
        let mut vector = random.v(-10.0, 10.0);
        out.line(&format!(
            "rotate {}",
            v(Geometry::rotate(vector, axis, random.f(-3.0, 3.0)))
        ));
        let normalized = Geometry::try_normalize(&mut vector);
        let mut tiny = Vector::new(0.00001, 0.0, 0.0);
        let tiny_normalized = Geometry::try_normalize(&mut tiny);
        out.line(&format!(
            "normalize {} {} {} {} {} {}",
            b(normalized),
            v(vector),
            b(tiny_normalized),
            v(tiny),
            f(Geometry::diagonal(axis.x, axis.y, axis.z)),
            f(Geometry::cylinder_bounding_radius(
                axis.x as f64 * 30.0,
                axis.y as f64 * 50.0
            ))
        ));
    }
}

fn index_of(objects: &[Rc<Csys>], object: &Rc<Csys>) -> i32 {
    objects
        .iter()
        .position(|other| Rc::ptr_eq(other, object))
        .map_or(-1, |index| index as i32)
}

fn print_query(
    out: &mut Out,
    label: &str,
    objects: &[Rc<Csys>],
    result: &Rc<SpatialPartitionQueryResult<Csys>>,
) {
    let mut text = format!("{} {}:", label, result.size());
    for index in 0..result.size() {
        text.push_str(&format!(" {}", index_of(objects, &result.require(index))));
    }
    out.line(&text);
    result.clear();
}

fn spatial_run(out: &mut Out, kind: &str, random: &mut Lcg, objects: &[Rc<Csys>]) {
    let partition = SpatialPartitionBase::<Csys>::create(Some(kind)).expect("partition");
    let result = SpatialPartitionQueryResult::<Csys>::new();
    let mut positions = Vec::new();
    for (index, object) in objects.iter().enumerate() {
        let position = if index % 5 == 0 {
            random.v(-50.0, 50.0)
        } else {
            random.v(-2000.0, 2000.0)
        };
        positions.push(position);
        let radius = random.f(1.0, 200.0);
        partition.add_object_position_radius(Some(object), position, radius);
        if index % 10 == 9 {
            out.line(&format!(
                "nodes {}",
                SpatialPartitionBspPartition::<Csys>::bsp_node_count()
            ));
        }
    }
    for query in 0..40 {
        let sphere = GeometrySphere::new_sphere_center_sphere_radius(
            random.v(-2000.0, 2000.0),
            random.f(10.0, 1500.0),
        );
        let count = partition.query(sphere, &result);
        print_query(out, &format!("query{} {}", query, count), objects, &result);
        if query % 4 == 0 {
            let removed = random.i(objects.len() as i32) as usize;
            partition.remove(Some(&objects[removed]));
            out.line(&format!("removed {}", removed));
        }
        if query % 7 == 0 {
            let frustum = GeometryFrustum::new(
                random.t(500.0),
                random.f(0.5, 2.0),
                random.f(0.5, 1.5),
                random.f(100.0, 4000.0),
            );
            partition.query_frustum(&frustum, &result);
            print_query(out, "frustum", objects, &result);
        }
    }
    let everything =
        GeometrySphere::new_sphere_center_sphere_radius(Vector::new(0.0, 0.0, 0.0), 100000.0);
    partition.query(everything, &result);
    print_query(out, "all", objects, &result);
    out.line(&format!(
        "nodes {}",
        SpatialPartitionBspPartition::<Csys>::bsp_node_count()
    ));
    SpatialPartitionBase::<Csys>::free(Some(&partition));
    out.line(&format!(
        "freed {}",
        SpatialPartitionBspPartition::<Csys>::bsp_node_count()
    ));

    let built = SpatialPartitionBase::<Csys>::create(Some(kind)).expect("partition");
    let entries: Vec<Rc<SpatialPartitionEntry<Csys>>> = objects
        .iter()
        .enumerate()
        .map(|(index, object)| {
            SpatialPartitionEntry::new_entry_object_position_radius(
                Some(object.clone()),
                positions[index],
                random.f(1.0, 100.0),
            )
        })
        .collect();
    built.build(&entries, entries.len() as u32);
    out.line(&format!(
        "built {}",
        SpatialPartitionBspPartition::<Csys>::bsp_node_count()
    ));
    for query in 0..20 {
        let sphere = GeometrySphere::new_sphere_center_sphere_radius(
            random.v(-2000.0, 2000.0),
            random.f(10.0, 1500.0),
        );
        built.query(sphere, &result);
        print_query(out, &format!("bquery{}", query), objects, &result);
    }
    built.add_object_position_radius(Some(&objects[0]), Vector::new(1.0, 2.0, 3.0), 5.0);
    built.query(
        GeometrySphere::new_sphere_center_sphere_radius(Vector::new(1.0, 2.0, 3.0), 1.0),
        &result,
    );
    print_query(out, "added", objects, &result);
    SpatialPartitionBase::<Csys>::free(Some(&built));
    out.line(&format!(
        "freed {}",
        SpatialPartitionBspPartition::<Csys>::bsp_node_count()
    ));
}

fn spatial(out: &mut Out) {
    let mut random = Lcg::new(59);
    let objects: Vec<Rc<Csys>> = (0..80).map(|_| Csys::new()).collect();
    out.line(&format!(
        "unknown {}",
        b(SpatialPartitionBase::<Csys>::create(Some("Octree")).is_none())
    ));
    spatial_run(out, "Linear", &mut random, &objects);
    spatial_run(out, "bsp", &mut random, &objects);
    let tree = SpatialPartitionBase::<Csys>::create_tree();
    for (index, object) in objects[..30].iter().enumerate() {
        tree.add_object_position_radius(
            Some(object),
            Vector::new(index as f32 * 3.0, 0.0, 0.0),
            1.0,
        );
    }
    out.line(&format!(
        "tree {}",
        SpatialPartitionBspPartition::<Csys>::bsp_node_count()
    ));
    let result = SpatialPartitionQueryResult::<Csys>::new();
    tree.query(
        GeometrySphere::new_sphere_center_sphere_radius(Vector::new(30.0, 0.0, 0.0), 10.0),
        &result,
    );
    print_query(out, "tree", &objects, &result);
    tree.delete();
    out.line(&format!(
        "tree {}",
        SpatialPartitionBspPartition::<Csys>::bsp_node_count()
    ));
}

fn print_field(out: &mut Out, field: &Rc<CommonAsteroidsAsteroidField>) {
    let entries = field.cubes.borrow().entries();
    let mut text = format!("cubes {}:", entries.len());
    for (id, cube) in entries.iter() {
        text.push_str(&format!(
            " {:X}/{}/{}/{}",
            id,
            cube.get_state() as i32,
            f(cube.time.get()),
            b(cube.empty.get())
        ));
    }
    out.line(&text);
}

fn asteroid_cubes(out: &mut Out) {
    let mut random = Lcg::new(61);
    for _ in 0..200 {
        let position = random.v(-200000.0, 200000.0);
        let small = random.v(-300.0, 300.0);
        out.line(&format!(
            "id {:X} {:X} {} {} {}",
            CommonAsteroids::compute_cube_id(position),
            CommonAsteroids::compute_cube_id(small),
            CommonAsteroids::round_coordinate(small.x),
            CommonAsteroids::round_coordinate(-small.y),
            CommonAsteroids::closest_cube_coordinate(
                random.i(100000) - 50000,
                random.i(1000) + 1,
                random.i(500)
            )
        ));
    }
    let rotations = CommonAsteroidsAxisRotations::new();
    let custom = CommonAsteroidsAxisRotations::new();
    for index in 0..4 {
        custom.x.borrow_mut()[index] = random.f(-3.0, 3.0);
        custom.y.borrow_mut()[index] = random.f(-3.0, 3.0);
        custom.z.borrow_mut()[index] = random.f(-3.0, 3.0);
    }
    for _ in 0..100 {
        let cube_id = random.next();
        let mut orientation = Matrix3::identity();
        let filled =
            CommonAsteroids::compute_cube_orientation(cube_id, &mut orientation, &rotations, -1.0);
        let mut custom_orientation = Matrix3::identity();
        let custom_filled = CommonAsteroids::compute_cube_orientation(
            cube_id,
            &mut custom_orientation,
            &custom,
            0.5,
        );
        out.line(&format!(
            "orientation {} {} {} {}",
            b(filled),
            m(orientation),
            b(custom_filled),
            m(custom_orientation)
        ));
    }

    let field = CommonAsteroidsAsteroidField::new();
    field.set_cube_size(random.i(300) + 200);
    field.empty_frequency.set(2.0);
    out.line(&format!(
        "field {} {} {} {}",
        b(field.near_field(Vector::new(1.0, 2.0, 3.0))),
        f(field.near_field_fraction(Vector::new(1.0, 2.0, 3.0), 0.0)),
        f(field.get_immersion(Vector::new(0.0, 0.0, 0.0))),
        b(field.get_changes().is_none())
    ));
    let mut position = random.v(-3000.0, 3000.0);
    let mut direction = random.v(-1.0, 1.0);
    direction.normalize();
    for frame in 0..60 {
        field.flush_changes();
        if frame % 9 == 0 {
            direction = random.v(-1.0, 1.0);
            direction.normalize();
        }
        position += direction * random.f(50.0, 400.0);
        out.line(&format!(
            "at {} {}",
            v(position),
            v(field.closest_cube_position(position))
        ));
        field.populate_asteroids(position, direction);
        field.update(0.5);
        print_field(out, &field);
        if frame % 10 == 5
            && let Some(cube) = field.find_cube(CommonAsteroids::compute_cube_id(
                field.closest_cube_position(position),
            ))
        {
            out.line(&format!(
                "found {} {}",
                m(cube.orientation.get()),
                b(cube.get_changes().is_none())
            ));
        }
    }
    field.delete();
    print_field(out, &field);
}

fn physics_statics(out: &mut Out) {
    out.line(&format!(
        "{} {} {} {} {} {} {} {} {}",
        f(PhysicsSystem::anomaly_limits_max_angular_velocity_per_psi()),
        v(PhysicsSystem::default_angular_damping()),
        v(PhysicsSystem::golem_child_angular_damping()),
        v(PhysicsSystem::golem_max_translation_force()),
        f(PhysicsSystem::range_manager_look_ahead_min_seconds_intra()),
        f(PhysicsSystem::range_manager_look_ahead_min_seconds_world()),
        PhysicsSystem::asteroid_group().value,
        PhysicsSystem::dynamic_asteroid_group().value,
        PhysicsSystem::collision_group_of(ObjectId { value: 12345 }).value
    ));
    out.line(&format!(
        "{} {} {} {}",
        d(PhysicsSystem::material_elasticity()),
        d(PhysicsSystem::material_friction()),
        d(PhysicsSystem::min_time_between_collisions()),
        PhysicsSystem::max_spawned_min_distance_count()
    ));
    let parameters = PhysicsSystemCreateParameters::new();
    out.line(&format!(
        "create {} {} {} {} {}",
        f(parameters.mass.get()),
        f(parameters.linear_damping.get()),
        v(parameters.angular_damping.get()),
        parameters.anim_technique.get(),
        b(parameters.collision_state.get())
    ));
    parameters.mass.set(42.0);
    parameters.has_inertia.set(true);
    parameters.moment_of_inertia.set(Vector::new(1.0, 2.0, 3.0));
    parameters
        .collision_group
        .set(PhysicsSystem::collision_group_of(ObjectId { value: 7 }));
    let copy = PhysicsSystemCreateParameters::duplicate(&parameters);
    let body = PhysicsSystem::body_parameters(&copy, true);
    let body_without = PhysicsSystem::body_parameters(&copy, false);
    out.line(&format!(
        "body {} {} {} {} {} {} {}",
        f(body.mass),
        f(body.linear_damping),
        v(body.angular_damping),
        b(body.has_inertia),
        v(body.inertia),
        body.group.value,
        b(body_without.has_inertia)
    ));
    let detach = PhysicsSystemDetachParameters::new();
    out.line(&format!(
        "detach {} {} {}",
        f(detach.mass.get()),
        f(detach.linear_damping.get()),
        v(detach.angular_damping.get())
    ));
    let phantom = PhysicsSystemPhantomParameters::new();
    phantom.position.set(Vector::new(5.0, 6.0, 7.0));
    phantom.unmovable.set(true);
    let template = PhysicsSystem::phantom_template(&phantom);
    out.line(&format!(
        "phantom {} {} {} {}",
        v(template.position),
        q(template.orientation),
        b(template.unmovable),
        b(template.full_collision)
    ));
    let mut random = Lcg::new(67);
    for _ in 0..50 {
        let impact = random.f(0.0, 1000.0);
        let mass = random.f(1.0, 100.0);
        let other = random.f(1.0, 100.0);
        out.line(&format!(
            "damage {} {}",
            f(Collision::compute_damage(impact, mass, other)),
            f(Steering::clamp(random.f(-3.0, 3.0), -1.0, 1.0))
        ));
    }
    let mut groups = SubObjectIdsCollisionGroupIdMaker::new();
    let mut shields = SubObjectIdsShieldIdMaker::new();
    let equipment = SubObjectIdsEquipmentIdMaker::new();
    let mut text = String::from("ids");
    for _ in 0..20 {
        text.push_str(&format!(
            " {} {} {}",
            groups.create_group_id(),
            shields.create_shield_id(),
            equipment.create_equipment_id()
        ));
    }
    let copied = equipment.clone();
    text.push_str(&format!(" {}", copied.create_equipment_id()));
    groups.reset();
    equipment.reset();
    text.push_str(&format!(
        " {} {}",
        groups.create_group_id(),
        equipment.create_equipment_id()
    ));
    out.line(&text);
    let mut text = String::from("kinds");
    for id in [0u16, 1, 2, 3, 32, 33, 100, 65519, 65520, 65534, 65535] {
        text.push_str(&format!(
            " {}{}{}",
            b(SubObjectIds::is_collision_group_id(id)),
            b(SubObjectIds::is_equipment_id(id)),
            b(SubObjectIds::is_shield_id(id))
        ));
    }
    out.line(&text);
}

fn print_body(out: &mut Out, label: &str, body: &Rc<liberty_physics::world::PhysicsBody>) {
    let (position, orientation) = body.get_transform();
    out.line(&format!(
        "{} {} {} {}",
        label,
        v(position),
        q(orientation),
        v(body.velocity())
    ));
}

fn star_system(out: &mut Out) {
    let mut random = Lcg::new(71);
    let system = SystemId { value: 77 };
    PhysicsSystem::startup(system);
    PhysicsSystem::startup(system);
    let system_physics = PhysicsSystem::with_systems(|systems| systems.borrow()[&system].clone());
    out.line(&format!(
        "startup {} {}",
        system_physics.startup_count.get(),
        b(PhysicsSystem::any_active())
    ));
    let parameters = PhysicsSystemCreateParameters::new();
    let mut body_parameters = PhysicsSystem::body_parameters(&parameters, false);
    let mut bodies = Vec::new();
    for index in 0..6 {
        body_parameters.mass = random.f(1.0, 50.0);
        let position = Vector::new(
            index as f32 * 12.0,
            random.f(-2.0, 2.0),
            random.f(-2.0, 2.0),
        );
        let body = system_physics.create_ball(
            position,
            random.m(),
            random.f(2.0, 7.0),
            body_parameters,
            None,
        );
        body.add_velocity(&random.v(-20.0, 20.0));
        bodies.push(body);
    }
    let golem_parameters = PhysicsGolemParameters {
        force_factor: 1.0,
        damp_factor: 1.0,
        torque_factor: 1.0,
        angular_damp_factor: 1.0,
        max_force: Vector::new(1.0e12, 1.0e12, 1.0e12),
        max_torque: 1.0e12,
        max_delta_position: PhysicsSystem::remote_control_max_delta_position(),
        max_delta_orientation: PhysicsSystem::remote_control_max_delta_orientation(),
        remote: true,
    };
    let remote_body = system_physics.create_ball(
        Vector::new(0.0, 100.0, 0.0),
        Matrix3::identity(),
        3.0,
        PhysicsBodyParameters {
            mass: 10.0,
            linear_damping: 1.0,
            angular_damping: Vector::new(2.0, 2.0, 2.0),
            ..Default::default()
        },
        None,
    );
    let mut remote_position = Vector::new(0.0, 100.0, 0.0);
    let remote_velocity = random.v(-30.0, 30.0);
    let controller = RemotePhysicsController::new(
        &remote_body,
        golem_parameters,
        remote_position,
        remote_velocity,
        Quaternion::identity(),
    );
    let mut remote_time = 0.0f64;

    let mut phantom: Option<Rc<PhysicsSystemPhantom>> = None;
    let phantom_parameters = PhysicsSystemPhantomParameters::new();
    phantom_parameters.system.set(system);
    phantom_parameters.position.set(Vector::new(30.0, 0.0, 0.0));
    PhysicsSystem::create_phantom(&phantom_parameters, 25.0, &mut phantom);
    let mut phantom_position = Vector::default();
    PhysicsSystem::get_phantom_position(phantom.as_ref(), &mut phantom_position);
    out.line(&format!(
        "phantom {} {}",
        v(phantom_position),
        b(PhysicsSystem::get_phantom_collision_state(phantom.as_ref()))
    ));
    PhysicsSystem::set_phantom_collision_state(phantom.as_ref(), true);
    PhysicsSystem::set_phantom_position(phantom.as_ref(), Vector::new(31.0, 1.0, 0.0));
    PhysicsSystem::get_phantom_position(phantom.as_ref(), &mut phantom_position);
    out.line(&format!(
        "phantom {} {}",
        v(phantom_position),
        b(PhysicsSystem::get_phantom_collision_state(phantom.as_ref()))
    ));

    let world = system_physics.world();
    for step in 0..60 {
        if step % 4 == 0 {
            remote_time += 0.12;
            remote_position = remote_position + remote_velocity * 0.12 + random.v(-0.5, 0.5);
            controller.remote_update(remote_position, random.q(), remote_time);
        }
        world.simulate(1.0 / 30.0);
        for (index, body) in bodies.iter().enumerate() {
            print_body(out, &format!("body{}", index), body);
        }
        print_body(out, "remote", &remote_body);
        let state = &controller.simulation_state;
        out.line(&format!(
            "predicted {} {} {} {}",
            v(state.predicted_position.get()),
            v(state.predicted_velocity.get()),
            q(state.predicted_orientation.get()),
            d(state.simulation_time.get())
        ));
        let mut found: Vec<Option<Rc<dyn GameObject>>> = vec![None; 8];
        let count = PhysicsSystem::find_sphere_collisions(
            system,
            Vector::new(30.0, 0.0, 0.0),
            30.0,
            &mut found,
        );
        out.line(&format!("sphere {}", count));
    }
    out.line(&format!(
        "collisions {}",
        PhysicsSystem::get_collisions(system).len()
    ));
    PhysicsSystem::clear_collisions(system);
    let hits: Vec<Rc<PhysicsSystemRayHit>> = (0..4).map(|_| PhysicsSystemRayHit::new()).collect();
    out.line(&format!(
        "ray {}",
        PhysicsSystem::find_ray_collisions(
            system,
            Vector::new(0.0, 5000.0, 0.0),
            Vector::new(10.0, 6000.0, 0.0),
            &hits
        )
    ));
    out.line(&format!(
        "ray {}",
        PhysicsSystem::find_ray_collisions(
            SystemId { value: 78 },
            Vector::new(0.0, 0.0, 0.0),
            Vector::new(10.0, 0.0, 0.0),
            &hits
        )
    ));
    PhysicsSystem::destroy_phantom(phantom.as_ref());
    controller.delete();
    for body in bodies.iter() {
        body.dispose();
    }
    remote_body.dispose();
    PhysicsSystem::shutdown(system);
    out.line(&format!(
        "shutdown {} {}",
        system_physics.startup_count.get(),
        b(PhysicsSystem::any_active())
    ));
    PhysicsSystem::shutdown(system);
    out.line(&format!(
        "shutdown {} {}",
        system_physics.startup_count.get(),
        b(PhysicsSystem::any_active())
    ));
}

fn joint(random: &mut Lcg, r#type: JointType) -> JointInfo {
    let mut info = JointInfo {
        r#type,
        ..Default::default()
    };
    info.parent_point = random.v(-10.0, 10.0);
    info.child_point = random.v(-10.0, 10.0);
    info.relative_orientation = random.m();
    info.axis = random.v(-1.0, 1.0);
    info.min0 = -10.0;
    info.max0 = 10.0;
    info
}

fn scene(out: &mut Out) {
    let mut random = Lcg::new(73);
    let engine = SceneEngine::new();
    let mut leases = Vec::new();
    let mut instances: Vec<Rc<EngineInstance>> = Vec::new();
    for index in 0..8 {
        let lease = engine.allocate_archetype(&PartName::from_name(&format!("part{}", index)));
        let handler: Rc<dyn IInstanceHandler> = Rc::new(LocalInstanceHandler::new());
        let instance = engine
            .create_instance(Some(lease.archetype()), Some(handler))
            .expect("instance");
        leases.push(lease);
        instances.push(instance);
    }
    let types = [
        JointType::Fixed,
        JointType::Revolute,
        JointType::Prismatic,
        JointType::Revolute,
        JointType::Fixed,
        JointType::Prismatic,
        JointType::Revolute,
    ];
    let parents = [0usize, 1, 1, 0, 3, 4, 2];
    for (index, r#type) in types.iter().enumerate() {
        let info = joint(&mut random, *r#type);
        let attached = instances[parents[index]].attach(Some(&instances[index + 1]), &info);
        out.line(&format!("attach {}", b(attached)));
    }
    instances[0].set_transform(random.t(100.0));
    for frame in 0..10 {
        for index in [2usize, 3, 4, 6, 7] {
            let state = [random.f(-2.0, 2.0)];
            instances[index].set_joint_state(&state);
        }
        if frame % 3 == 0 {
            instances[0].set_transform(random.t(100.0));
        }
        PhysicsSystem::update_joints(Some(&instances[0]), None);
        for (index, instance) in instances.iter().enumerate() {
            out.line(&format!("{} {}", index, t(instance.transform())));
        }
        for instance in &instances[1..8] {
            let mut away = Vector::default();
            let mut axis = Vector::default();
            let mut point = Vector::default();
            ExplosiveImpulses::compute(Some(instance), &mut away, &mut axis, &mut point);
            out.line(&format!("impulse {} {} {}", v(away), v(axis), v(point)));
        }
        let mut transform = instances[0].transform();
        PhysicsSystem::apply_joint(&mut transform, &instances[1]);
        out.line(&format!("apply {}", t(transform)));
    }
    let mut text = String::from("depth");
    for ancestor in 0..8 {
        for descendant in 0..8 {
            text.push_str(&format!(
                " {}",
                Hierarchy::get_depth(Some(&instances[ancestor]), Some(&instances[descendant]))
            ));
        }
    }
    out.line(&text);
    out.line(&format!(
        "descendant {} {} {}",
        b(Hierarchy::is_descendant(
            Some(&instances[0]),
            Some(&instances[7])
        )),
        b(Hierarchy::is_descendant(
            Some(&instances[3]),
            Some(&instances[7])
        )),
        Hierarchy::get_depth(None, Some(&instances[5]))
    ));
    out.line(&format!(
        "parts {} {} {}",
        CompoundInstances::self_and_parts(&instances[0]).len(),
        CompoundInstances::self_and_parts(&instances[1]).len(),
        b(CompoundInstances::find_first_name(&instances[0], Some("part3")).is_none())
    ));
    out.line(&format!(
        "child {}",
        b(Hierarchy::find_child(Some(&instances[0]), Some("x")).is_none())
    ));
    for index in 0..8 {
        let csys = Csys::from_engine_instance(Some(&instances[index]));
        let other = Csys::from_engine_instance(Some(&instances[(index + 3) % 8]));
        let point = random.v(-50.0, 50.0);
        let inverse = csys.get_inverse();
        let product = Csys::multiply(&csys, &other);
        let relative = csys.transform_to_frame_frame(&other);
        let blend = Csys::interpolate(&csys, &other, random.f(0.0, 1.0));
        out.line(&format!(
            "csys {} {} {} {} {} {} {}",
            v(csys.transform_from_frame(point)),
            v(csys.transform_to_frame(point)),
            t(inverse.get_transform()),
            t(product.get_transform()),
            t(relative.get_transform()),
            t(blend.get_transform()),
            m(csys.transform_to_frame_orientation(other.orientation.get()))
        ));
        let mut hardpoint = HardpointInfo {
            point: random.v(-5.0, 5.0),
            orientation: random.m(),
            ..Default::default()
        };
        Hierarchy::hardpoint_to_world(Some(&instances[index]), &mut hardpoint);
        out.line(&format!(
            "world {} {}",
            v(hardpoint.point),
            m(hardpoint.orientation)
        ));
        Hierarchy::hardpoint_to_object(Some(&instances[(index + 1) % 8]), &mut hardpoint);
        out.line(&format!(
            "object {} {}",
            v(hardpoint.point),
            m(hardpoint.orientation)
        ));
    }
    let identity = Csys::from_engine_instance(None);
    identity.set_identity();
    out.line(&format!("identity {}", t(identity.get_transform())));
}

struct TestZone {
    this: std::rc::Weak<TestZone>,
    base: UniverseZoneBase,
    id: u32,
    shape: ZoneShape,
    transform: Transform,
    size: Vector,
    edge_fraction: f32,
    lootable: std::cell::RefCell<Option<Rc<CommonAsteroidsLootableZone>>>,
}

impl TestZone {
    fn new(
        id: u32,
        shape: ZoneShape,
        transform: Transform,
        size: Vector,
        edge_fraction: f32,
    ) -> Rc<TestZone> {
        Rc::new_cyclic(|this| TestZone {
            this: this.clone(),
            base: UniverseZoneBase::new(),
            id,
            shape,
            transform,
            size,
            edge_fraction,
            lootable: std::cell::RefCell::new(None),
        })
    }
}

impl UniverseZoneImmersion for TestZone {
    fn universe_zone_immersion_base(&self) -> &UniverseZoneImmersionBase {
        &self.base.base
    }
    fn universe_zone_immersion_rc(&self) -> Rc<dyn UniverseZoneImmersion> {
        self.this.upgrade().unwrap()
    }
    fn get_immersion(&self, position: Vector) -> f32 {
        let distance = (position - self.transform.translation).magnitude();
        let radius = self.size.x;
        let inner = radius * 0.8;
        if distance < inner {
            return 1.0;
        }
        if distance < radius {
            return (radius - distance) / (radius * 0.2);
        }
        0.0
    }
}

impl UniverseZone for TestZone {
    fn universe_zone_base(&self) -> &UniverseZoneBase {
        &self.base
    }
    fn universe_zone_rc(&self) -> Rc<dyn UniverseZone> {
        self.this.upgrade().unwrap()
    }
    fn get_id(&self) -> u32 {
        self.id
    }
    fn get_system(&self) -> SystemId {
        SystemId { value: 1 }
    }
    fn get_transform(&self) -> Transform {
        self.transform
    }
    fn get_position(&self) -> Vector {
        self.transform.translation
    }
    fn get_orientation(&self) -> Matrix3 {
        self.transform.orientation
    }
    fn get_shape(&self) -> ZoneShape {
        self.shape
    }
    fn get_properties(&self) -> ZoneProperties {
        ZoneProperties::None
    }
    fn has_fog(&self) -> bool {
        false
    }
    fn get_fog_color(&self) -> Vector {
        Vector::default()
    }
    fn get_size(&self) -> Vector {
        self.size
    }
    fn get_radius(&self) -> f32 {
        self.size.x
    }
    fn in_zone(&self, _position: Vector, _radius: f32) -> bool {
        unreachable!()
    }
    fn in_zone_xz(&self, _position: Vector, _radius: f32) -> bool {
        unreachable!()
    }
    fn get_distance(&self, _position: Vector) -> f32 {
        unreachable!()
    }
    fn get_edge_distance(&self, direction: Vector) -> f32 {
        let x = direction.x / self.size.x;
        let y = direction.y / self.size.y;
        let z = direction.z / self.size.z;
        1.0 / (x * x + y * y + z * z).sqrt()
    }
    fn get_edge_point(&self, _position: Vector) -> Vector {
        unreachable!()
    }
    fn classify_point(&self, _position: Vector) -> f32 {
        unreachable!()
    }
    fn intersect(&self, _start: Vector, _end: Vector, _intersection: &mut Vector) -> bool {
        unreachable!()
    }
    fn get_edge_fraction(&self) -> f32 {
        self.edge_fraction
    }
    fn changes_flight(&self) -> bool {
        unreachable!()
    }
    fn get_drag_modifier(&self) -> f32 {
        unreachable!()
    }
    fn get_damage(&self) -> f32 {
        unreachable!()
    }
    fn get_interference(&self) -> f32 {
        unreachable!()
    }
    fn get_faction_count(&self) -> u32 {
        unreachable!()
    }
    fn get_faction(
        &self,
        _index: i32,
        _faction: &mut ReputationGroupId,
        _weight: &mut f32,
    ) -> bool {
        unreachable!()
    }
    fn get_population(&self) -> Option<Rc<WeightedVector<ReputationGroupId>>> {
        unreachable!()
    }
    fn has_path_label(&self) -> bool {
        unreachable!()
    }
    fn get_music(&self) -> IdString {
        unreachable!()
    }
    fn get_spacedust(&self, _spacedust: &mut CacheString, _max_particles: &mut i32) -> bool {
        unreachable!()
    }
    fn get_lootable(&self) -> Option<Rc<CommonAsteroidsLootableZone>> {
        self.lootable.borrow().clone()
    }
    fn get_visit(&self) -> VisitState {
        unreachable!()
    }
    fn get_name(&self) -> StringId {
        unreachable!()
    }
    fn get_ids_info(&self) -> StringId {
        unreachable!()
    }
    fn set_lootable(&self, loot: Option<Rc<CommonAsteroidsLootableZone>>) {
        *self.lootable.borrow_mut() = loot;
    }
    fn set_visit(&self, _visit: VisitState) {
        unreachable!()
    }
}

fn zone_order<T>(zones: &[Rc<T>], id: impl Fn(&Rc<T>) -> (u32, f32)) -> String {
    let mut text = String::new();
    for zone in zones {
        let (zone_id, distance) = id(zone);
        text.push_str(&format!(" {}/{}", zone_id, f(distance)));
    }
    text
}

pub fn run_exclusion(out: &mut Out) {
    if !out.scenario("sim-exclusion") {
        return;
    }
    let mut random = Lcg::new(79);
    let shapes = [
        ZoneShape::Sphere,
        ZoneShape::Ellipsoid,
        ZoneShape::Box,
        ZoneShape::Cylinder,
    ];
    let mut zones: Vec<Rc<dyn UniverseZone>> = Vec::new();
    for index in 0..16 {
        let shape = shapes[random.i(4) as usize];
        let transform = random.t(3000.0);
        let size = random.v(100.0, 1500.0);
        let zone: Rc<dyn UniverseZone> =
            TestZone::new(100 + index, shape, transform, size, random.f(0.1, 0.5));
        zones.push(zone);
    }
    let asteroid = ExclusionAsteroidExclusionZoneManager::new();
    for zone in zones.iter() {
        asteroid.push_back(zone, None);
        let back = asteroid.back();
        back.exclude_billboards.set(random.i(3) == 0);
        back.exclude_dynamic_asteroids.set(random.i(2) == 0);
        if random.i(2) == 0 {
            back.empty_cube_frequency.set(random.f(0.0, 1.0));
        }
        if random.i(2) == 0 {
            back.billboard_count.set(random.f(1.0, 50.0));
        }
    }
    asteroid.set_max_client_asteroid_exclusion_distance(random.f(500.0, 3000.0));
    asteroid.set_max_dynamic_asteroid_exclusion_distance(random.f(200.0, 1500.0));
    let types = [
        ExclusionExcludeObjectType::ClientAsteroids,
        ExclusionExcludeObjectType::Asteroids,
        ExclusionExcludeObjectType::Billboards,
        ExclusionExcludeObjectType::DynamicAsteroids,
        ExclusionExcludeObjectType::Nebula,
    ];
    for _ in 0..30 {
        let viewpoint = random.v(-3000.0, 3000.0);
        asteroid.sort(viewpoint);
        let order = zone_order(&asteroid.zones.borrow(), |zone| {
            (zone.zone.get_id(), zone.distance.get())
        });
        out.line(&format!("sorted{}", order));
        let mut text = String::from("excluded");
        for _ in 0..10 {
            let position = if random.i(2) == 0 {
                zones[random.i(16) as usize].get_position() + random.v(-300.0, 300.0)
            } else {
                viewpoint + random.v(-1500.0, 1500.0)
            };
            for r#type in types {
                let mut density = 7.0;
                let excluded = asteroid.is_excluded_density(position, r#type, &mut density);
                text.push_str(&format!(" {}{}", b(excluded), f(density)));
            }
            text.push_str(&format!(
                " {}",
                b(asteroid.is_excluded(position, ExclusionExcludeObjectType::Asteroids))
            ));
        }
        out.line(&text);
    }
    out.line(&format!(
        "billboards {}",
        asteroid.get_max_billboard_count()
    ));
    asteroid.normalize_billboard_density(40);
    out.line(&format!(
        "billboards {}{}",
        asteroid.get_max_billboard_count(),
        zone_order(&asteroid.zones.borrow(), |zone| (
            zone.zone.get_id(),
            zone.billboard_count.get()
        ))
    ));

    let with_id_strings = out.scenario("sim-exclusion-nebula");
    if with_id_strings {
        exclusion_nebula(out, &mut random);
    }
    exclusion_cull_and_field(out, &mut random, &zones, &asteroid, with_id_strings);
}

fn exclusion_nebula(out: &mut Out, random: &mut Lcg) {
    let nebula: Rc<dyn UniverseZone> = TestZone::new(
        1,
        ZoneShape::Sphere,
        Transform::identity(),
        Vector::new(100000.0, 100000.0, 100000.0),
        0.2,
    );
    let nebulae = ExclusionNebulaExclusionZoneManager::new();
    for index in 0..10 {
        let zone: Rc<dyn UniverseZone> = TestZone::new(
            200 + index,
            ZoneShape::Sphere,
            random.t(2000.0),
            random.v(100.0, 800.0),
            0.3,
        );
        nebulae.push_back(&zone, Some(&nebula));
        nebulae.back().set_zone_shell_name(None);
    }
    for _ in 0..30 {
        let viewpoint = random.v(-2500.0, 2500.0);
        nebulae.sort(viewpoint);
        let order = zone_order(&nebulae.zones.borrow(), |zone| {
            (zone.zone.get_id(), zone.distance.get())
        });
        out.line(&format!("nebula{}", order));
        let mut text = String::from("inside");
        for _ in 0..10 {
            let position = viewpoint + random.v(-500.0, 500.0);
            let mut found = None;
            let mut immersion = 0.0;
            let inside = nebulae.is_in_exclusion_zone(position, &mut found, &mut immersion, true);
            let mut found_any = None;
            let mut immersion_any = 0.0;
            let inside_any =
                nebulae.is_in_exclusion_zone(position, &mut found_any, &mut immersion_any, false);
            text.push_str(&format!(
                " {}{}{}/{}{}{}/{}{}",
                b(inside),
                found.map_or(0, |zone: Rc<ExclusionNebulaExclusionZone>| zone
                    .zone
                    .get_id()),
                f(immersion),
                b(inside_any),
                found_any.map_or(0, |zone: Rc<ExclusionNebulaExclusionZone>| zone
                    .zone
                    .get_id()),
                f(immersion_any),
                b(nebulae.is_excluded(position, ExclusionExcludeObjectType::Nebula)),
                b(nebulae.is_excluded(position, ExclusionExcludeObjectType::Asteroids))
            ));
        }
        out.line(&text);
    }

    nebulae.delete();
    out.line(&format!("deleted {}", nebulae.zones.borrow().len()));
}

fn exclusion_cull_and_field(
    out: &mut Out,
    random: &mut Lcg,
    zones: &[Rc<dyn UniverseZone>],
    asteroid: &Rc<ExclusionAsteroidExclusionZoneManager>,
    with_id_strings: bool,
) {
    for _ in 0..40 {
        let frustum = GeometryFrustum::new(
            random.t(3000.0),
            random.f(0.5, 2.0),
            random.f(0.5, 1.5),
            random.f(500.0, 6000.0),
        );
        let sphere = GeometrySphere::new_sphere_center_sphere_radius(
            random.v(-3000.0, 3000.0),
            random.f(10.0, 800.0),
        );
        let mut text = String::from("cull");
        for zone in zones {
            text.push_str(&format!(
                " {}{}",
                b(Geometry::frustum_cull(&frustum, Some(zone))),
                b(Geometry::sphere_cull(sphere, Some(zone)))
            ));
        }
        text.push_str(&format!(
            " {}{}",
            b(Geometry::frustum_cull(&frustum, None)),
            b(Geometry::sphere_cull(sphere, None))
        ));
        out.line(&text);
    }

    let field = CommonAsteroidsAsteroidField::new();
    field.set_cube_size(300);
    field.empty_frequency.set(2.0);
    let field_zone: Rc<dyn UniverseZone> = TestZone::new(
        300,
        ZoneShape::Ellipsoid,
        random.t(500.0),
        random.v(1500.0, 3000.0),
        0.2,
    );
    field.set_zone(Some(field_zone.clone()));
    *field.exclusion_manager.borrow_mut() = Some(asteroid.clone());
    if with_id_strings {
        out.line(&format!(
            "loot {}",
            b(field.get_lootable_zone(Vector::default()).is_none())
        ));
        field_zone.set_lootable(Some(CommonAsteroidsLootableZone::new()));
        out.line(&format!(
            "loot {}",
            field
                .get_lootable_zone(Vector::default())
                .map_or(0, |zone| zone.get_id())
        ));
    }
    let mut position = field_zone.get_position() + random.v(-2000.0, 2000.0);
    for frame in 0..40 {
        field.flush_changes();
        let mut direction = random.v(-1.0, 1.0);
        direction.normalize();
        position += direction * random.f(100.0, 600.0);
        out.line(&format!(
            "near {} {} {} {}",
            b(field.near_field(position)),
            f(field.near_field_fraction(position, 0.0)),
            f(field.near_field_fraction(position, 800.0)),
            f(field.get_immersion(position))
        ));
        if field.near_field(position) {
            field.populate_asteroids(position, direction);
        }
        field.update(0.75);
        if frame % 2 == 1 {
            print_field(out, &field);
        }
    }
    asteroid.delete();
    out.line(&format!("deleted {}", asteroid.zones.borrow().len()));
}

struct TestWatchable {
    id: i32,
    watchable_state: Rc<WatchableState>,
}

impl IWatchable for TestWatchable {
    fn watchable_state(&self) -> Rc<WatchableState> {
        self.watchable_state.clone()
    }
}

fn watchers(out: &mut Out) {
    let mut random = Lcg::new(83);
    let watchables: Vec<Rc<TestWatchable>> = (0..5)
        .map(|id| {
            Rc::new(TestWatchable {
                id,
                watchable_state: WatchableState::new(),
            })
        })
        .collect();
    let watchers: Vec<Rc<Watcher<Rc<TestWatchable>>>> = (0..8)
        .map(|index| {
            if index % 3 == 0 {
                Watcher::new(Some(&watchables[index % 5]))
            } else {
                Watcher::new(None)
            }
        })
        .collect();
    let start = WatchableState::gone_count();
    for step in 0..300 {
        let watcher = &watchers[random.i(8) as usize];
        let target = &watchables[random.i(5) as usize];
        let operation = random.i(10);
        let label = match operation {
            0..=3 => {
                watcher.set_t(Some(target));
                "set"
            }
            4 => {
                watcher.copy_from(Some(target));
                "copy"
            }
            5 | 6 => {
                watcher.clear();
                "clear"
            }
            7 => {
                watcher.copy_from(None);
                "none"
            }
            8 => {
                let watchable: Rc<dyn IWatchable> = target.clone();
                <dyn IWatchable>::destruct(&watchable);
                "gone"
            }
            _ => {
                watcher.delete();
                "delete"
            }
        };
        let mut text = format!(
            "{} {} {}",
            step,
            label,
            WatchableState::gone_count() - start
        );
        for watcher in watchers.iter() {
            text.push_str(&format!(
                " {}/{}",
                watcher.get().map_or(-1, |object| object.id),
                watcher.base.watch_index.get()
            ));
        }
        for watchable in watchables.iter() {
            text.push_str(&format!(" {}", watchable.watchable_state.watcher_count()));
        }
        out.line(&text);
    }
}

struct TestMessage {
    this: std::rc::Weak<TestMessage>,
    base: StateMachineMessageBase,
    value: std::cell::Cell<i32>,
}

impl TestMessage {
    fn new(value: i32) -> Rc<TestMessage> {
        Rc::new_cyclic(|this| TestMessage {
            this: this.clone(),
            base: StateMachineMessageBase::new(),
            value: std::cell::Cell::new(value),
        })
    }
}

impl StateMachineMessage for TestMessage {
    fn state_machine_message_base(&self) -> &StateMachineMessageBase {
        &self.base
    }
    fn state_machine_message_rc(&self) -> Rc<dyn StateMachineMessage> {
        self.this.upgrade().unwrap()
    }
    fn memberwise_clone(&self) -> Rc<dyn StateMachineMessage> {
        Rc::new_cyclic(|this| TestMessage {
            this: this.clone(),
            base: self.base.clone(),
            value: std::cell::Cell::new(self.value.get()),
        })
    }
    fn copy_owned_data(&self) {
        self.value.set(self.value.get() + 1000);
    }
}

type Log = Rc<std::cell::RefCell<Vec<String>>>;

struct TestRouter {
    this: std::rc::Weak<TestRouter>,
    base: MessageRouterBase,
    handlers: std::cell::RefCell<indexmap::IndexMap<u32, Rc<dyn IMessageHandler>>>,
    next_id: std::cell::Cell<u32>,
    pending: std::cell::RefCell<Vec<Rc<dyn StateMachineMessage>>>,
    now: std::cell::Cell<f32>,
    log: Log,
}

impl TestRouter {
    fn deliver(&self, message: &Rc<dyn StateMachineMessage>) {
        let handler = self.find_handler(message.receiver());
        match handler {
            Some(handler) => handler.receive_message(Some(message)),
            None => self.log.borrow_mut().push(format!(
                "lost {} {}",
                message.receiver(),
                describe(message)
            )),
        }
    }
    fn update(&self, now: f32) {
        self.now.set(now);
        loop {
            let due = self
                .pending
                .borrow()
                .iter()
                .position(|message| message.delivery_time() <= now);
            let Some(index) = due else {
                break;
            };
            let message = self.pending.borrow_mut().remove(index);
            self.deliver(&message);
        }
    }
}

fn describe(message: &Rc<dyn StateMachineMessage>) -> String {
    let any: Rc<dyn std::any::Any> = message.clone();
    let kind = match any.downcast::<TestMessage>() {
        Ok(test) => format!("v{}", test.value.get()),
        Err(_) => String::from("timeout"),
    };
    format!(
        "{} {}>{} s{} t{}",
        kind,
        message.sender(),
        message.receiver(),
        message.delivery_state(),
        f(message.delivery_time())
    )
}

impl MessageRouter for TestRouter {
    fn message_router_base(&self) -> &MessageRouterBase {
        &self.base
    }
    fn message_router_rc(&self) -> Rc<dyn MessageRouter> {
        self.this.upgrade().unwrap()
    }
    fn send_message(
        &self,
        message: &Rc<dyn StateMachineMessage>,
        delay: f32,
        receiver: u32,
        sender: u32,
        state: i32,
    ) {
        let copy = message.clone_message();
        copy.set_delivery_options(self.now.get() + delay, sender, receiver, state);
        self.log
            .borrow_mut()
            .push(format!("send {}", describe(&copy)));
        if delay == 0.0 {
            self.deliver(&copy);
        } else {
            self.pending.borrow_mut().push(copy);
        }
    }
    fn register_handler(&self, handler: &Rc<dyn IMessageHandler>) -> u32 {
        let id = self.next_id.get();
        self.next_id.set(id + 1);
        self.handlers.borrow_mut().insert(id, handler.clone());
        id
    }
    fn unregister_handler(&self, handler: &Rc<dyn IMessageHandler>) {
        let id = handler.get_id();
        self.handlers.borrow_mut().shift_remove(&id);
    }
    fn find_handler(&self, id: u32) -> Option<Rc<dyn IMessageHandler>> {
        self.handlers.borrow().get(&id).cloned()
    }
}

struct TestMachine {
    this: std::rc::Weak<TestMachine>,
    name: String,
    peer: std::cell::Cell<u32>,
    log: Log,
    machine_state: Rc<StateMachineState>,
    handler_state: Rc<MessageHandlerState>,
}

impl TestMachine {
    fn new(name: &str, router: &Rc<dyn MessageRouter>, log: &Log) -> Rc<TestMachine> {
        let machine = Rc::new_cyclic(|this| TestMachine {
            this: this.clone(),
            name: name.to_string(),
            peer: std::cell::Cell::new(0),
            log: log.clone(),
            machine_state: StateMachineState::new(),
            handler_state: MessageHandlerState::new(router),
        });
        let handler: Rc<dyn IStateMachineMessageHandler> = machine.clone();
        <dyn IStateMachineMessageHandler>::construct_i_state_machine_message_handler(&handler);
        machine
    }
    fn rc(&self) -> Rc<TestMachine> {
        self.this.upgrade().unwrap()
    }
}

fn event_message(event: &Rc<dyn StateMachineEvent>) -> Option<Rc<dyn StateMachineMessage>> {
    let any: Rc<dyn std::any::Any> = event.clone();
    any.downcast::<MessageEvent>()
        .ok()
        .and_then(|event| event.message.clone())
}

fn message_value(message: &Rc<dyn StateMachineMessage>) -> Option<i32> {
    let any: Rc<dyn std::any::Any> = message.clone();
    any.downcast::<TestMessage>()
        .ok()
        .map(|test| test.value.get())
}

impl IStateMachine for TestMachine {
    fn state_machine_state(&self) -> Rc<StateMachineState> {
        self.machine_state.clone()
    }
    fn delete(&self) {
        self.log.borrow_mut().push(format!("delete {}", self.name));
        let handler: Rc<dyn IStateMachineMessageHandler> = self.rc();
        <dyn IStateMachineMessageHandler>::destruct_i_state_machine_message_handler(&handler);
    }
    fn process(&self, event: &Rc<dyn StateMachineEvent>) {
        let machine: Rc<dyn IStateMachine> = self.rc();
        <dyn IStateMachine>::process_self(&machine, event);
    }
    fn handle_event(&self, event: &Rc<dyn StateMachineEvent>, state: i32) -> bool {
        let message = event_message(event);
        self.log.borrow_mut().push(format!(
            "{} {:?} s{} c{} {}",
            self.name,
            event.get_event_type(),
            state,
            self.current_state(),
            message.as_ref().map_or(String::from("-"), describe)
        ));
        let machine: Rc<dyn IStateMachine> = self.rc();
        let handler: Rc<dyn IStateMachineMessageHandler> = self.rc();
        let me: Rc<dyn IMessageHandler> = self.rc();
        if let Some(message) = message.as_ref()
            && message.delivery_state() != -1
            && message.delivery_state() != self.current_state()
        {
            self.log.borrow_mut().push(format!("{} stale", self.name));
            return true;
        }
        match state {
            0 => {
                if let Some(value) = message.as_ref().and_then(message_value) {
                    if value % 3 == 0 {
                        <dyn IStateMachine>::set_state(&machine, 1);
                    }
                    if value % 5 == 0 {
                        <dyn IMessageHandler>::send_immediate_message(
                            &me,
                            &(TestMessage::new(value + 1) as Rc<dyn StateMachineMessage>),
                            self.peer.get(),
                        );
                    }
                    if value % 7 == 0 {
                        <dyn IStateMachineMessageHandler>::send_delayed_message_to_me_i_state_machine_message_handler_state_machine_message_f32_sm_message_scope_i32(&handler, &(TestMessage::new(value + 2) as Rc<dyn StateMachineMessage>), 0.5, SmMessageScope::CurrentState, 0);
                    }
                    return true;
                }
                event.get_event_type() != StateMachineEventType::Message
            }
            1 => {
                if event.get_event_type() == StateMachineEventType::Enter {
                    <dyn IStateMachineMessageHandler>::send_delayed_message_to_me_i_state_machine_message_handler_state_machine_message_f32_sm_message_scope_i32(&handler, &(TimeoutStateMessage::new() as Rc<dyn StateMachineMessage>), 0.75, SmMessageScope::AnyState, 0);
                    return true;
                }
                if let Some(value) = message.as_ref().and_then(message_value) {
                    if value % 2 == 0 {
                        <dyn IStateMachine>::set_state(&machine, 2);
                        return true;
                    }
                    return false;
                }
                event.get_event_type() == StateMachineEventType::Exit
            }
            2 => {
                if event.get_event_type() == StateMachineEventType::Enter {
                    <dyn IStateMachine>::set_state(&machine, 0);
                    <dyn IStateMachineMessageHandler>::send_delayed_message_to_me_i_state_machine_message_handler_state_machine_message_f32_sm_message_scope_i32(&handler, &(TestMessage::new(14) as Rc<dyn StateMachineMessage>), 0.25, SmMessageScope::GivenState, 2);
                    return true;
                }
                false
            }
            _ => {
                if message.is_some() {
                    if message.as_ref().and_then(message_value).is_none() {
                        <dyn IStateMachine>::set_state(&machine, 0);
                    }
                    return true;
                }
                false
            }
        }
    }
    fn handle_state_change(&self) {
        let machine: Rc<dyn IStateMachine> = self.rc();
        <dyn IStateMachine>::handle_state_change_self(&machine);
    }
    fn get_state(&self) -> i32 {
        let machine: Rc<dyn IStateMachine> = self.rc();
        <dyn IStateMachine>::get_state_self(&machine)
    }
    fn start(&self) {
        let machine: Rc<dyn IStateMachine> = self.rc();
        <dyn IStateMachine>::start_self(&machine);
    }
}

impl IMessageHandler for TestMachine {
    fn message_handler_state(&self) -> Rc<MessageHandlerState> {
        self.handler_state.clone()
    }
    fn receive_message(&self, message: Option<&Rc<dyn StateMachineMessage>>) {
        let handler: Rc<dyn IStateMachineMessageHandler> = self.rc();
        <dyn IStateMachineMessageHandler>::receive_message_i_state_machine_message_handler_state_machine_message(&handler, message);
    }
    fn get_id(&self) -> u32 {
        let handler: Rc<dyn IMessageHandler> = self.rc();
        <dyn IMessageHandler>::get_id_self(&handler)
    }
}

impl IStateMachineMessageHandler for TestMachine {}

struct TestGroup {
    this: std::rc::Weak<TestGroup>,
    log: Log,
    machine_state: Rc<StateMachineState>,
    handler_state: Rc<MessageHandlerState>,
    group_state: Rc<StateMachineGroupState>,
}

impl TestGroup {
    fn new(router: &Rc<dyn MessageRouter>, log: &Log) -> Rc<TestGroup> {
        let group = Rc::new_cyclic(|this| TestGroup {
            this: this.clone(),
            log: log.clone(),
            machine_state: StateMachineState::new(),
            handler_state: MessageHandlerState::new(router),
            group_state: StateMachineGroupState::new(),
        });
        let this_group: Rc<dyn IStateMachineGroup> = group.clone();
        <dyn IStateMachineGroup>::construct_i_state_machine_group(&this_group);
        group
    }
    fn rc(&self) -> Rc<TestGroup> {
        self.this.upgrade().unwrap()
    }
}

impl IStateMachine for TestGroup {
    fn state_machine_state(&self) -> Rc<StateMachineState> {
        self.machine_state.clone()
    }
    fn delete(&self) {
        self.log.borrow_mut().push(String::from("delete group"));
        let group: Rc<dyn IStateMachineGroup> = self.rc();
        <dyn IStateMachineGroup>::destruct_i_state_machine_group(&group);
    }
    fn process(&self, event: &Rc<dyn StateMachineEvent>) {
        let group: Rc<dyn IStateMachineGroup> = self.rc();
        <dyn IStateMachineGroup>::process_i_state_machine_group_state_machine_event(&group, event);
    }
    fn handle_event(&self, event: &Rc<dyn StateMachineEvent>, state: i32) -> bool {
        let message = event_message(event);
        self.log.borrow_mut().push(format!(
            "group {:?} s{} {}",
            event.get_event_type(),
            state,
            message.as_ref().map_or(String::from("-"), describe)
        ));
        if let Some(value) = message.as_ref().and_then(message_value) {
            if value % 4 == 0 {
                let group: Rc<dyn IStateMachineGroup> = self.rc();
                <dyn IStateMachineGroup>::remove_state_machine_self_id(
                    &group,
                    (value / 4 % 5) as u32 + 2,
                );
            }
            return true;
        }
        state == -1
    }
    fn handle_state_change(&self) {
        let machine: Rc<dyn IStateMachine> = self.rc();
        <dyn IStateMachine>::handle_state_change_self(&machine);
    }
    fn get_state(&self) -> i32 {
        let machine: Rc<dyn IStateMachine> = self.rc();
        <dyn IStateMachine>::get_state_self(&machine)
    }
    fn start(&self) {
        let machine: Rc<dyn IStateMachine> = self.rc();
        <dyn IStateMachine>::start_self(&machine);
    }
}

impl IMessageHandler for TestGroup {
    fn message_handler_state(&self) -> Rc<MessageHandlerState> {
        self.handler_state.clone()
    }
    fn receive_message(&self, message: Option<&Rc<dyn StateMachineMessage>>) {
        let handler: Rc<dyn IStateMachineMessageHandler> = self.rc();
        <dyn IStateMachineMessageHandler>::receive_message_i_state_machine_message_handler_state_machine_message(&handler, message);
    }
    fn get_id(&self) -> u32 {
        let handler: Rc<dyn IMessageHandler> = self.rc();
        <dyn IMessageHandler>::get_id_self(&handler)
    }
}

impl IStateMachineMessageHandler for TestGroup {}

impl IStateMachineGroup for TestGroup {
    fn state_machine_group_state(&self) -> Rc<StateMachineGroupState> {
        self.group_state.clone()
    }
    fn remove_state_machine(&self, machine: Option<&Rc<dyn IStateMachineMessageHandler>>) {
        let group: Rc<dyn IStateMachineGroup> = self.rc();
        <dyn IStateMachineGroup>::remove_state_machine_self(&group, machine);
    }
    fn remove_dying_machines(&self) {
        let group: Rc<dyn IStateMachineGroup> = self.rc();
        <dyn IStateMachineGroup>::remove_dying_machines_self(&group);
    }
}

fn flush(out: &mut Out, log: &Log) {
    let lines: Vec<String> = log.borrow_mut().drain(..).collect();
    for line in lines {
        out.line(&line);
    }
}

fn state_machines(out: &mut Out) {
    let mut random = Lcg::new(89);
    let log: Log = Rc::new(std::cell::RefCell::new(Vec::new()));
    let router = Rc::new_cyclic(|this| TestRouter {
        this: this.clone(),
        base: MessageRouterBase::new(),
        handlers: Default::default(),
        next_id: std::cell::Cell::new(1),
        pending: Default::default(),
        now: std::cell::Cell::new(0.0),
        log: log.clone(),
    });
    let router_dyn: Rc<dyn MessageRouter> = router.clone();
    let group = TestGroup::new(&router_dyn, &log);
    let group_dyn: Rc<dyn IStateMachineGroup> = group.clone();
    let names = ["a", "b", "c", "d", "e"];
    let mut machines = Vec::new();
    for name in names {
        let machine = TestMachine::new(name, &router_dyn, &log);
        machines.push(machine);
    }
    for (index, machine) in machines.iter().enumerate() {
        machine.peer.set(((index + 1) % machines.len()) as u32 + 2);
        let handler: Rc<dyn IStateMachineMessageHandler> = machine.clone();
        <dyn IStateMachineGroup>::add_state_machine(&group_dyn, &handler);
    }
    group.start();
    flush(out, &log);
    let mut now = 0.0f32;
    for step in 0..120 {
        now += random.f(0.05, 0.3);
        router.update(now);
        let receiver = random.i(7) as u32 + 1;
        let value = random.i(60);
        let delay = if random.i(3) == 0 {
            random.f(0.1, 1.0)
        } else {
            0.0
        };
        router.send_message(
            &(TestMessage::new(value) as Rc<dyn StateMachineMessage>),
            delay,
            receiver,
            0,
            if random.i(5) == 0 { random.i(3) } else { -1 },
        );
        if step % 9 == 0 {
            let event: Rc<dyn StateMachineEvent> =
                StateMachineEventBase::new_rc(StateMachineEventType::User);
            group.process(&event);
            let machine_event = event.is_machine_event();
            log.borrow_mut().push(format!("user {}", b(machine_event)));
        }
        let mut text = format!("step {} {} states", step, f(now));
        for machine in machines.iter() {
            let handler: Rc<dyn IStateMachine> = machine.clone();
            text.push_str(&format!(
                " {}{}{}",
                machine.get_state(),
                <dyn IStateMachine>::get_next_state(&handler),
                b(<dyn IStateMachine>::is_state_change_pending(&handler))
            ));
        }
        text.push_str(&format!(
            " machines {} handlers {} pending {}",
            group.machines().len(),
            router.handlers.borrow().len(),
            router.pending.borrow().len()
        ));
        log.borrow_mut().push(text);
        flush(out, &log);
    }
    group.delete();
    flush(out, &log);
    out.line(&format!(
        "left {:?}",
        router.handlers.borrow().keys().collect::<Vec<_>>()
    ));
}

pub fn run_objects(out: &mut Out) {
    if out.scenario("so-watchers") {
        watchers(out);
    }
    if out.scenario("so-state-machines") {
        state_machines(out);
    }
    if out.scenario("obj-classes") {
        object_classes(out);
    }
    if out.scenario("obj-ship-motion") {
        ship_motion(out);
    }
    if out.scenario("obj-physics") {
        object_physics(out);
    }
    if out.scenario("obj-ship-state") {
        ship_state(out);
    }
    if out.scenario("obj-solar") {
        solar_gates(out);
    }
}

fn order_of(objects: &[Rc<dyn GameObject>], first: i64) -> String {
    let mut text = String::new();
    for object in objects {
        text.push_str(&format!(
            " {}/{:?}/{}",
            object.game_object_base().creation_order - first,
            object.game_object_base().object_class,
            object.game_object_base().reference_count.get()
        ));
    }
    text
}

fn object_classes(out: &mut Out) {
    let mut random = Lcg::new(97);
    let first = GameObjectBase::alloc(GameObjectClass::Object);
    let base = first.game_object_base().creation_order;
    let mut objects: Vec<Rc<dyn GameObject>> = vec![first];
    for index in 0..12 {
        let class = if index % 3 == 0 {
            GameObjectClass::Ship
        } else {
            GameObjectClass::Object
        };
        let object = GameObjectBase::alloc(class);
        if let Some(simple) = object.as_simple_object() {
            simple.simple_object_base().id.set(ObjectId {
                value: 1000 + index,
            });
        }
        objects.push(object);
    }
    out.line(&format!(
        "objects{}",
        order_of(&GameObjectBase::class_list(GameObjectClass::Object), base)
    ));
    out.line(&format!(
        "ships{}",
        order_of(&GameObjectBase::class_list(GameObjectClass::Ship), base)
    ));
    let order = GameObjectCreationOrder::instance();
    for _ in 0..20 {
        let left = &objects[random.i(13) as usize];
        let right = &objects[random.i(13) as usize];
        out.line(&format!(
            "compare {} {} {}",
            order.compare(Some(left), Some(right)),
            order.compare(None, Some(right)),
            order.compare(Some(left), None)
        ));
    }
    for id in [1000u32, 1003, 1006, 1001, 5] {
        let found = GameObjectBase::find(ObjectId { value: id }, GameObjectClass::Ship);
        out.line(&format!(
            "find {} {}",
            id,
            found.map_or(String::from("none"), |object| format!(
                "{}",
                object.game_object_base().creation_order - base
            ))
        ));
    }
    for _ in 0..30 {
        let object = objects[random.i(13) as usize].clone();
        if random.i(3) == 0 {
            object.add_reference();
            out.line(&format!(
                "add {}",
                object.game_object_base().creation_order - base
            ));
        } else if object.game_object_base().reference_count.get() > 0 {
            let count = object.release();
            out.line(&format!(
                "release {} {}",
                object.game_object_base().creation_order - base,
                count
            ));
        }
    }
    out.line(&format!(
        "objects{}",
        order_of(&GameObjectBase::class_list(GameObjectClass::Object), base)
    ));
    out.line(&format!(
        "ships{}",
        order_of(&GameObjectBase::class_list(GameObjectClass::Ship), base)
    ));
}

fn root_base(mass: f32, hit_points: f32) -> ArchetypeRootBase {
    let root = ArchetypeRootBase::default();
    root.mass.set(mass);
    root.hit_points.set(hit_points);
    root.explosion_resistance.set(1.0);
    root
}

fn test_ship_archetype(random: &mut Lcg) -> Rc<ArchetypeShip> {
    let archetype = Rc::new_cyclic(|this| ArchetypeShip {
        this: this.clone(),
        base: ArchetypeEquippedObjectBase {
            base: root_base(0.0, 0.0),
            collision_groups: Default::default(),
            shield_id_maker: Default::default(),
            shield_links: Default::default(),
            fuse_ignitions: ArchetypeFuseIgnitionList::new(),
            nomad: Default::default(),
            docking_camera: std::cell::Cell::new(true),
            dock_info: Default::default(),
        },
        bay_door_animation: Default::default(),
        bay_surface_hardpoint: Default::default(),
        bay_external_hardpoint: Default::default(),
        tractor_source_hardpoint: Default::default(),
        ids_info1: Default::default(),
        ids_info2: Default::default(),
        ids_info3: Default::default(),
        ship_class: Default::default(),
        exhaust_nozzle_count: std::cell::Cell::new(9),
        hold_size: Default::default(),
        linear_drag: Default::default(),
        angular_drag: Default::default(),
        steering_torque: Default::default(),
        nudge_force: Default::default(),
        strafe_force: Default::default(),
        strafe_power_usage: Default::default(),
        max_bank_angle: Default::default(),
        hardpoint_types: Default::default(),
        nanobot_limit: Default::default(),
        shield_battery_limit: Default::default(),
        comm_referrable_state: CommReferrableState::new(),
    });
    let root = &archetype.base.base;
    root.mass.set(random.f(50.0, 500.0));
    root.hit_points.set(random.f(500.0, 5000.0));
    root.r#type.set(ObjectType::Fighter);
    archetype.hold_size.set(random.f(10.0, 100.0));
    archetype.linear_drag.set(random.f(0.5, 3.0));
    archetype.angular_drag.set(random.v(5000.0, 40000.0));
    archetype.steering_torque.set(random.v(20000.0, 90000.0));
    archetype.nudge_force.set(random.f(10000.0, 60000.0));
    archetype.strafe_force.set(random.f(5000.0, 30000.0));
    archetype.strafe_power_usage.set(random.f(0.0, 5.0));
    archetype.max_bank_angle.set(random.f(10.0, 45.0));
    archetype.nanobot_limit.set(random.i(20));
    archetype.shield_battery_limit.set(random.i(20));
    archetype
}

fn equipment_base(volume: f32) -> ArchetypeEquipmentBase {
    let base = ArchetypeEquipmentBase {
        base: root_base(1.0, 1.0),
        ..Default::default()
    };
    base.volume.set(volume);
    base.units_per_container.set(1);
    base.lootable.set(true);
    base
}

fn test_engine(random: &mut Lcg) -> Rc<ArchetypeEngine> {
    let engine = Rc::new_cyclic(|this| ArchetypeEngine {
        this: this.clone(),
        base: equipment_base(0.0),
        ..Default::default()
    });
    engine.max_force.set(random.f(20000.0, 90000.0));
    engine.linear_drag.set(random.f(100.0, 900.0));
    engine.power_usage.set(random.f(0.0, 10.0));
    engine.cruise_power_usage.set(random.f(0.0, 10.0));
    engine.cruise_charge_time.set(random.f(1.0, 5.0));
    engine.reverse_fraction.set(random.f(0.1, 0.5));
    engine
}

fn test_thruster(random: &mut Lcg) -> Rc<ArchetypeThruster> {
    let thruster = Rc::new_cyclic(|this| ArchetypeThruster {
        this: this.clone(),
        base: ArchetypeAttachedEquipmentBase {
            base: equipment_base(0.0),
            ..Default::default()
        },
        ..Default::default()
    });
    thruster.max_force.set(random.f(10000.0, 80000.0));
    thruster.power_usage.set(random.f(10.0, 100.0));
    thruster
}

fn test_power(random: &mut Lcg) -> Rc<ArchetypePower> {
    let power = Rc::new_cyclic(|this| ArchetypePower {
        this: this.clone(),
        base: equipment_base(0.0),
        ..Default::default()
    });
    power.capacity.set(random.f(500.0, 5000.0));
    power.charge_rate.set(random.f(10.0, 100.0));
    power.thrust_capacity.set(random.f(100.0, 1000.0));
    power.thrust_charge_rate.set(random.f(10.0, 100.0));
    power
}

fn test_commodity(random: &mut Lcg) -> Rc<dyn ArchetypeEquipment> {
    let commodity = Rc::new_cyclic(|this| ArchetypeCommodity {
        this: this.clone(),
        base: equipment_base(random.f(0.5, 3.0)),
        ..Default::default()
    });
    commodity
        .base
        .base
        .nickname
        .set(IdString { id: random.next() });
    commodity
}

fn test_ship(random: &mut Lcg, system: SystemId, engines: i32, thrusters: i32) -> Rc<Ship> {
    let ship = GameObjectBase::alloc(GameObjectClass::Ship)
        .downcast::<Ship>()
        .expect("ship");
    let archetype = test_ship_archetype(random);
    *ship.game_object_base().archetype.borrow_mut() = Some(archetype.clone());
    ship.simple_object_base().r#type.set(ObjectType::Fighter);
    ship.set_position(random.v(-100.0, 100.0));
    ship.set_orientation(random.m());
    let parameters = PhysicsSystemCreateParameters::new();
    parameters.system.set(system);
    parameters.mass.set(archetype.base.base.mass.get());
    parameters.has_inertia.set(true);
    parameters.moment_of_inertia.set(random.v(100.0, 2000.0));
    parameters.linear_damping.set(random.f(0.0, 1.0));
    PhysicsSystem::make_physical_ball(ship.clone(), random.f(5.0, 20.0), &parameters);
    let owner: Rc<dyn EquippedObject> = ship.clone();
    let mut id = 34u16;
    for _ in 0..engines {
        let engine: Rc<dyn Equip> = EngineEquip::new(&ship, id, &test_engine(random), false);
        ship.base.equip_manager.add_new_equipment(&engine);
        id += 1;
    }
    for _ in 0..thrusters {
        let thruster: Rc<dyn Equip> = ThrusterEquip::new(&owner, id, &test_thruster(random), false);
        ship.base.equip_manager.add_new_equipment(&thruster);
        id += 1;
    }
    let power: Rc<dyn Equip> = PowerEquip::new(&owner, id, &test_power(random), false);
    ship.base.equip_manager.add_new_equipment(&power);
    for _ in 0..3 {
        id += 1;
        let cargo = CargoEquip::new(&owner, id, &test_commodity(random), false);
        cargo.set_count(random.i(10) as u32 + 1);
        let equip: Rc<dyn Equip> = cargo;
        ship.base.equip_manager.add_new_equipment(&equip);
    }
    ship
}

fn thrust_types() -> [MotionEstimateThrustEquipType; 5] {
    [
        MotionEstimateThrustEquipType::None,
        MotionEstimateThrustEquipType::Normal,
        MotionEstimateThrustEquipType::Thruster,
        MotionEstimateThrustEquipType::Nudge,
        MotionEstimateThrustEquipType::Cruise,
    ]
}

fn ship_motion(out: &mut Out) {
    let mut random = Lcg::new(101);
    let system = SystemId { value: 91 };
    PhysicsSystem::startup(system);
    for index in 0..6 {
        let ship = test_ship(&mut random, system, index % 3, index % 4);
        out.line(&format!(
            "ship {} {} {} {} {} {} {}",
            f(ship.get_mass()),
            v(ship.get_moment_of_inertia()),
            f(ship.get_linear_drag()),
            v(ship.get_angular_drag()),
            f(ship.get_cargo_hold_remaining()),
            f(ship.get_max_bank_angle()),
            f(ship.get_thrust_power_ratio())
        ));
        let mut text = String::from("equip");
        for equip in ship.base.equip_manager.equipment(EquipType::All, false) {
            text.push_str(&format!(
                " {}:{}:{}",
                equip.get_id(),
                equip.get_type().bits(),
                b(equip.is_active())
            ));
        }
        out.line(&text);
        ship.steering.activate(true);
        ship.steering.enable_controller();
        for _ in 0..12 {
            let throttle = random.f(-1.5, 1.5);
            let start = random.f(-10.0, 300.0);
            let end = random.f(-10.0, 300.0);
            let time = random.f(-1.0, 30.0);
            let mut text = format!("motion {} {} {} {}", f(throttle), f(start), f(end), f(time));
            for thrust in thrust_types() {
                text.push_str(&format!(
                    " {}/{}/{}/{}",
                    f(ship.get_time_to_accelerate(throttle, start, end, thrust)),
                    f(ship.get_distance_traveled(throttle, start, time, thrust)),
                    f(ship.get_projected_throttle(start, thrust)),
                    f(ship.get_speed(throttle, thrust))
                ));
            }
            out.line(&text);
            let x = random.f(-1.2, 1.2);
            let y = random.f(-1.2, 1.2);
            out.line(&format!(
                "angular {} {} {} {} {} {} {} {}",
                f(ship.get_time_to_accelerate_angularly(x, y, start * 0.01, end * 0.01)),
                f(ship.get_angular_distance_traveled_throttle_x_throttle_y(
                    x,
                    y,
                    start * 0.01,
                    time
                )),
                f(ship.get_angular_distance_traveled(x, start * 0.01, time)),
                f(ship.get_projected_axis_throttle_xy(start * 0.01)),
                f(ship.get_angular_speed_xy(x, y)),
                f(ship.get_angular_speed_z(y)),
                f(ship.get_initial_speed_to_coast_distance(start, true)),
                f(ship.get_initial_speed_to_coast_distance(end, false))
            ));
        }
    }
}

fn print_object(out: &mut Out, label: &str, object: &Rc<dyn GameObject>) {
    let mut linear = 0.0;
    let mut angular = Vector::default();
    PhysicsSystem::get_damping(object, &mut linear, &mut angular);
    let mut center = Vector::default();
    let radius = PhysicsSystem::get_bounding_radius(object, false, &mut center);
    out.line(&format!(
        "{} {} {} {} {} {} {} {} {} {}",
        label,
        v(object.get_position()),
        m(object.get_orientation()),
        v(object.required_physical().velocity()),
        v(PhysicsSystem::get_local_angular_velocity(object)),
        f(linear),
        v(angular),
        f(radius),
        v(center),
        b(PhysicsSystem::get_collision_state(object))
    ));
}

fn object_physics(out: &mut Out) {
    let mut random = Lcg::new(103);
    let system = SystemId { value: 92 };
    PhysicsSystem::startup(system);
    let system_physics = PhysicsSystem::with_systems(|systems| systems.borrow()[&system].clone());
    let mut objects: Vec<Rc<dyn GameObject>> = Vec::new();
    for index in 0..6 {
        let object = GameObjectBase::alloc(GameObjectClass::Object);
        object.set_position(Vector::new(
            index as f32 * 15.0,
            random.f(-3.0, 3.0),
            random.f(-3.0, 3.0),
        ));
        object.set_orientation(random.m());
        let parameters = PhysicsSystemCreateParameters::new();
        parameters.system.set(system);
        parameters.mass.set(random.f(1.0, 100.0));
        parameters.collision_state.set(true);
        PhysicsSystem::make_physical_ball(object.clone(), random.f(3.0, 8.0), &parameters);
        PhysicsSystem::set_collision_state(&object, index % 2 == 0);
        PhysicsSystem::add_to_velocity(&object, random.v(-15.0, 15.0));
        objects.push(object);
    }
    let ship = test_ship(&mut random, system, 1, 2);
    let ship_object: Rc<dyn GameObject> = ship.clone();
    ship.steering.activate(true);
    ship.nudge_engine.activate(true);
    ship.enable_controllers();
    ship.set_throttle(0.8);
    ship.thrust_power.set(500.0);
    ship.max_thrust_power.set(500.0);
    let world = system_physics.world();
    for step in 0..80 {
        match step % 20 {
            0 => ship.steering.set_axis_throttle(random.v(-1.0, 1.0)),
            5 => ship.nudge_engine.set_nudge_vector(random.v(-1.0, 1.0)),
            9 => ship.strafe_engine.set_strafe(StrafeDirection::Left),
            13 => ship.strafe_engine.set_strafe(StrafeDirection::Up),
            15 => ship.strafe_engine.set_strafe(StrafeDirection::None),
            17 => ship.set_throttle(random.f(-1.0, 1.0)),
            _ => {}
        }
        if step % 10 == 3 {
            let object = &objects[random.i(6) as usize];
            PhysicsSystem::add_impulse_at_point(
                object,
                random.v(-500.0, 500.0),
                object.get_position() + random.v(-2.0, 2.0),
            );
            PhysicsSystem::linear_impulse(object, random.v(-200.0, 200.0), random.f(0.5, 2.0));
            PhysicsSystem::add_to_local_angular_velocity(object, random.v(-1.0, 1.0));
            PhysicsSystem::set_damping(object, random.f(0.0, 2.0), random.v(0.0, 3.0));
        }
        if step % 25 == 7 {
            let object = &objects[random.i(6) as usize];
            PhysicsSystem::set_collision_state(object, !PhysicsSystem::get_collision_state(object));
        }
        if step == 40 {
            PhysicsSystem::beam_with_children(
                &objects[1],
                Vector::new(0.0, 50.0, 0.0),
                random.m(),
                false,
            );
        }
        world.simulate(1.0 / 30.0);
        let moving: Vec<Rc<dyn GameObject>> = system_physics
            .moving_objects
            .borrow()
            .values()
            .cloned()
            .collect();
        for object in moving.iter() {
            StarSystemPhysics::update_object(object);
        }
        let mut text = format!("step {} moving", step);
        for object in moving.iter() {
            text.push_str(&format!(
                " {}",
                objects
                    .iter()
                    .position(|other| Rc::ptr_eq(other, object))
                    .map_or(-1, |index| index as i32)
            ));
        }
        let collisions = PhysicsSystem::get_collisions(system);
        text.push_str(&format!(" collisions {}", collisions.len()));
        for collision in collisions.iter() {
            text.push_str(&format!(
                " {}/{}/{}",
                v(collision.position.get()),
                v(collision.normal.get()),
                v(collision.impulse.get())
            ));
        }
        PhysicsSystem::clear_collisions(system);
        out.line(&text);
        if step % 5 == 4 {
            for (index, object) in objects.iter().enumerate() {
                print_object(out, &format!("object{}", index), object);
            }
            print_object(out, "ship", &ship_object);
            out.line(&format!(
                "ship {} {} {} {}",
                v(ship.get_axis_throttle()),
                v(ship.get_nudge_vector()),
                ship.get_strafe_direction() as i32,
                f(ship.thrust_power.get())
            ));
        }
    }
    let mut found: Vec<Option<Rc<dyn GameObject>>> = vec![None; 10];
    let count = PhysicsSystem::find_sphere_collisions(
        system,
        Vector::new(40.0, 0.0, 0.0),
        60.0,
        &mut found,
    );
    out.line(&format!(
        "sphere {} {:?}",
        count,
        found
            .iter()
            .take(count as usize)
            .map(|object| object
                .as_ref()
                .and_then(|object| objects.iter().position(|other| Rc::ptr_eq(other, object)))
                .map_or(-1, |index| index as i32))
            .collect::<Vec<_>>()
    ));
    let hits: Vec<Rc<PhysicsSystemRayHit>> = (0..4).map(|_| PhysicsSystemRayHit::new()).collect();
    let count = PhysicsSystem::find_ray_collisions(
        system,
        Vector::new(-100.0, 0.0, 0.0),
        Vector::new(200.0, 0.0, 0.0),
        &hits,
    );
    out.line(&format!("ray {}", count));
    for hit in hits.iter().take(count as usize) {
        out.line(&format!(
            "hit {} {} {}",
            v(hit.position.get()),
            v(hit.normal.get()),
            hit.part.get()
        ));
    }
    for step in 0..24 {
        if step == 12 {
            GameMode::set_multiplayer(true);
        }
        PhysicsSystem::update(system, random.f(0.001, 0.25));
        out.line(&format!(
            "update {} {} {} {} {} {}",
            step,
            system_physics.moving_objects.borrow().len(),
            d(system_physics.unstepped_time.get()),
            PhysicsSystem::get_collisions(system).len(),
            v(objects[0].get_position()),
            v(PhysicsSystem::get_velocity(&ship_object))
        ));
    }
    GameMode::set_multiplayer(false);
    ship.disable_controllers();
    for object in objects.iter() {
        PhysicsSystem::deactivate_physics(object);
    }
    out.line(&format!(
        "left {}",
        system_physics.moving_objects.borrow().len()
    ));
}

fn ship_state(out: &mut Out) {
    let mut random = Lcg::new(107);
    let system = SystemId { value: 93 };
    PhysicsSystem::startup(system);
    let ship = test_ship(&mut random, system, 1, 2);
    ship.simple_object_base()
        .hit_points
        .set(random.f(100.0, 400.0));
    ship.base.max_power.set(random.f(100.0, 1000.0));
    ship.base.power.set(random.f(0.0, 100.0));
    for round in 0..6 {
        let mut text = format!(
            "hits {} {} {} {} {}",
            f(ship.get_hit_points()),
            f(ship.get_max_hit_points()),
            f(ship.get_relative_health()),
            f(ship.get_total_max_hit_points()),
            f(ship.get_power_ratio())
        );
        for id in [0u16, 1, 2, 3, 33, 34, 35, 36, 37, 38, 39, 40, 41] {
            let mut hit_points = 0.0;
            let found = ship.get_sub_object_hit_points(id, &mut hit_points);
            let mut max_hit_points = 0.0;
            ship.get_sub_object_max_hit_points(id, &mut max_hit_points);
            let mut health = 0.0;
            let relative = ship.get_sub_object_relative_health(id, &mut health);
            text.push_str(&format!(
                " {}:{}{}/{}/{}{}",
                id,
                b(found),
                f(hit_points),
                f(max_hit_points),
                b(relative),
                f(health)
            ));
        }
        out.line(&text);
        let id = random.i(10) as u16 + 33;
        let value = random.f(-0.5, 2.0);
        ship.set_sub_object_hit_points(id, value);
        out.line(&format!("set {} {} {}", round, id, f(value)));
    }
    let mut text = String::from("bay");
    for step in 0..12 {
        if random.i(2) == 0 || step < 2 {
            let remaining = ship.open_bay();
            text.push_str(&format!(
                " open{}/{}/{:?}",
                f(remaining),
                ship.bay_open_count.get(),
                ship.bay_state.get()
            ));
        } else {
            ship.close_bay();
            text.push_str(&format!(
                " close{}/{:?}",
                ship.bay_open_count.get(),
                ship.bay_state.get()
            ));
        }
    }
    out.line(&text);
    let mut text = String::from("activate");
    for equip in ship.base.equip_manager.equipment(EquipType::All, false) {
        let active = random.i(2) == 0;
        let result = equip.activate(active);
        text.push_str(&format!(
            " {}:{}{}{}",
            equip.get_id(),
            b(active),
            b(result),
            b(equip.is_active())
        ));
    }
    out.line(&text);
    out.line(&format!(
        "thrusters {} cruise {} {}",
        b(ship.any_thrusters_on()),
        b(ship.is_cruise_active()),
        f(ship.get_linear_drag())
    ));
    let mut text = format!(
        "cargo {} {} {}",
        f(ship.get_cargo_hold_remaining()),
        ship.get_repair_kit_capacity_remaining(),
        ship.get_shield_battery_capacity_remaining()
    );
    let mut archetypes: Vec<Rc<dyn ArchetypeEquipment>> = ship
        .base
        .equip_manager
        .equipment(EquipType::Cargo, false)
        .map(|equip| equip.get_archetype())
        .collect();
    archetypes.push(test_commodity(&mut random));
    for archetype in archetypes.iter() {
        text.push_str(&format!(
            " {}/{}",
            ship.get_space_for_cargo_type(archetype),
            ship.get_ammo_capacity_remaining(archetype)
        ));
    }
    out.line(&text);
    for step in 0..10 {
        let level = if step % 3 == 0 {
            UpdateLevel::Dumb
        } else {
            UpdateLevel::Full
        };
        let result = ship.update(random.f(0.05, 0.5), level);
        let mut linear = 0.0;
        let mut angular = Vector::default();
        let object: Rc<dyn GameObject> = ship.clone();
        PhysicsSystem::get_damping(&object, &mut linear, &mut angular);
        out.line(&format!(
            "update {} {} {} {} {} {}",
            result,
            f(ship.base.power.get()),
            f(ship.thrust_power.get()),
            f(linear),
            v(angular),
            f(ship.get_hit_points())
        ));
    }
}

struct TestNotify {
    log: Log,
}

impl INotify for TestNotify {
    fn notify(&self, notification: &Rc<dyn liberty_game::common::notifications::Notification>) {
        let any: Rc<dyn std::any::Any> = notification.clone();
        let text =
            match any.downcast::<liberty_game::common::notifications::SystemGateNotification>() {
                Ok(gate) => format!("gate {:?}", gate.notice),
                Err(_) => String::from("other"),
            };
        self.log.borrow_mut().push(text);
    }
}

fn test_solar(random: &mut Lcg, r#type: ObjectType) -> Rc<Solar> {
    let solar = GameObjectBase::alloc(GameObjectClass::Solar)
        .downcast::<Solar>()
        .expect("solar");
    let archetype = Rc::new_cyclic(|this| ArchetypeSolar {
        this: this.clone(),
        base: ArchetypeEquippedObjectBase {
            base: root_base(random.f(1000.0, 100000.0), random.f(1000.0, 100000.0)),
            collision_groups: Default::default(),
            shield_id_maker: Default::default(),
            shield_links: Default::default(),
            fuse_ignitions: ArchetypeFuseIgnitionList::new(),
            nomad: Default::default(),
            docking_camera: std::cell::Cell::new(true),
            dock_info: Default::default(),
        },
        destructible: Default::default(),
        solar_radius: std::cell::Cell::new(500.0),
        toughness: Default::default(),
        open_animation: Default::default(),
        jump_out_hardpoint: Default::default(),
        loadout_id: Default::default(),
    });
    archetype.base.base.r#type.set(r#type);
    *solar.game_object_base().archetype.borrow_mut() = Some(archetype);
    solar.simple_object_base().r#type.set(r#type);
    solar.set_position(random.v(-1000.0, 1000.0));
    solar.atmosphere_range.set(random.f(0.0, 800.0));
    solar
}

fn solar_gates(out: &mut Out) {
    let mut random = Lcg::new(109);
    let log: Log = Rc::new(std::cell::RefCell::new(Vec::new()));
    let types = [
        ObjectType::JumpGate,
        ObjectType::JumpHole,
        ObjectType::TradelaneRing,
        ObjectType::Waypoint,
        ObjectType::Planet,
        ObjectType::Sun,
        ObjectType::None,
    ];
    for r#type in types {
        let solar = test_solar(&mut random, r#type);
        out.line(&format!(
            "solar {} {} {} {} {} {:?}",
            r#type.0,
            b(solar.is_planetary()),
            b(solar.is_system_gate()),
            b(solar.is_waypoint()),
            b(solar.is_lane_ring()),
            solar.current_gate_state.get()
        ));
        let mut text = String::from("immersion");
        for _ in 0..8 {
            let probe = solar.get_position() + random.v(-900.0, 900.0);
            text.push_str(&format!(" {}", f(solar.get_atmosphere_immersion(probe))));
        }
        out.line(&text);
        let notify: Rc<dyn INotify> = Rc::new(TestNotify { log: log.clone() });
        *solar.base.notifier.borrow_mut() = Some(notify);
        for step in 0..40 {
            if step % 6 == 0 {
                let activate = random.i(3) != 0;
                let result = solar.activate(activate, 0);
                let mut states = Vec::new();
                let state = solar.get_activate_state(&mut states);
                log.borrow_mut().push(format!(
                    "activate {} {:?} {} {:?}",
                    b(activate),
                    result,
                    b(state),
                    states
                ));
            }
            solar.update(random.f(0.1, 1.5), UpdateLevel::Full);
            log.borrow_mut().push(format!(
                "step {} {:?} {}",
                step,
                solar.current_gate_state.get(),
                f(solar.gate_timer.get())
            ));
        }
        flush(out, &log);
    }
}
