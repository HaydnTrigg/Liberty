use crate::Arrays;
use crate::GameRandom;
use crate::common::ObjectId;
use crate::common::ObjectType;
use crate::common::ObjectTypeSet;
use crate::common::RandomPoints;
use crate::common::SystemId;
use crate::content::PathDirection;
use crate::content::SpacePop;
use crate::content::SpawnObstacle;
use crate::content::SystemZone;
use crate::content::systems::SystemInfo;
use crate::server::space::SpaceObjects;
use crate::server::space::StarSystems;
use crate::server::space::Zones;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Vector;
use liberty_platform::FloatConversion;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;

thread_local! {
    static SPAWN_PLACES_WANDER_DIRECTIONS: RefCell<Vec<Vector>> = RefCell::new(SpawnPlaces::make_wander_directions());
    static SPAWN_PLACES_SHIPS_AND_SOLARS: Cell<ObjectTypeSet> = Cell::new(ObjectTypeSet::ships().union(ObjectTypeSet::solars()));
    static SPAWN_PLACES_SPHERE_DIRECTIONS: RefCell<Vec<Vec<Vector>>> = RefCell::new(SpawnPlaces::make_sphere_directions());
}

#[derive(Clone, Copy)]
pub struct SpawnArea<'a> {
    pub system: &'a Rc<SystemInfo>,
    pub avoid: Option<&'a [Rc<SpawnObstacle>]>,
    pub within: Option<&'a [Rc<SpawnObstacle>]>,
    pub exclusions: Option<&'a [Rc<SystemZone>]>,
    pub zones: Option<&'a [Rc<SystemZone>]>,
    pub max_distance: f32,
}

#[derive(Clone, Copy)]
pub struct SpawnCylinder {
    pub center: Vector,
    pub radius: f32,
    pub height: f32,
}

pub struct SpawnPlaces;

impl SpawnPlaces {
    fn with_wander_directions<R>(f: impl FnOnce(&RefCell<Vec<Vector>>) -> R) -> R {
        SPAWN_PLACES_WANDER_DIRECTIONS.with(f)
    }
    pub const SPAWN_SOLAR_CLEARANCE: f32 = 400.0;
    pub const SPAWN_SHIP_CLEARANCE: f32 = 600.0;
    pub const SPAWN_SOLAR_MARGIN: f32 = 200.0;
    pub const SPAWN_SCAN_RANGE: f32 = 200.0;
    pub const PATH_SPAWN_STEP: f32 = 200.0;
    pub const PATH_SPAWN_STEPS: i32 = 15;
    pub fn ships_and_solars() -> ObjectTypeSet {
        SPAWN_PLACES_SHIPS_AND_SOLARS.with(Cell::get)
    }
    pub fn set_ships_and_solars(value: ObjectTypeSet) {
        SPAWN_PLACES_SHIPS_AND_SOLARS.with(|cell| cell.set(value));
    }
    fn with_sphere_directions<R>(f: impl FnOnce(&RefCell<Vec<Vec<Vector>>>) -> R) -> R {
        SPAWN_PLACES_SPHERE_DIRECTIONS.with(f)
    }
    const DIRECTION_COUNT: i32 = 16;
    const RING_COUNT: i32 = 16;
    pub fn get_segment_distance(
        point: Vector,
        start: Vector,
        end: Vector,
        nearest: &mut Vector,
    ) -> f32 {
        let offset = point - start;
        let segment = end - start;
        let segment_fraction = (offset.x * segment.x + offset.y * segment.y + offset.z * segment.z)
            / segment.magnitude_squared();
        if segment_fraction > 1.0 {
            *nearest = end;
        } else if segment_fraction < 0.0 {
            *nearest = start;
        } else {
            *nearest = segment * segment_fraction + start;
        }
        (point - *nearest).magnitude_squared()
    }
    pub fn is_way_clear(origin: Vector, destination: Vector, system: &Rc<SystemInfo>) -> bool {
        if !SpacePop::get_rpop_solar_detection() {
            return true;
        }
        let way = destination - origin;
        let mut length = way.magnitude();
        if length * 0.5 < Self::SPAWN_SOLAR_CLEARANCE + Self::SPAWN_SHIP_CLEARANCE {
            length = (Self::SPAWN_SOLAR_CLEARANCE + Self::SPAWN_SHIP_CLEARANCE) * 2.0;
        }
        let middle = way * 0.5 + origin;
        const MAX_OBJECTS: usize = 32;
        let mut objects = [ObjectId::default(); MAX_OBJECTS];
        let mut count: u32 = 0;
        StarSystems::scan_objects(
            system.get_id(),
            &mut objects,
            MAX_OBJECTS as u32,
            middle,
            length,
            ObjectTypeSet::solars(),
            &mut count,
        );
        for &object in &objects[..count as usize] {
            let mut radius = 0.0f32;
            let mut center = Vector::default();
            let mut r#type = ObjectType::None;
            let mut nearest = Vector::default();
            SpaceObjects::get_radius(object, &mut radius, &mut center);
            SpaceObjects::get_type(object, &mut r#type);
            if r#type == ObjectType::Moon || r#type == ObjectType::Planet {
                radius += Self::SPAWN_SOLAR_MARGIN + Self::SPAWN_SOLAR_CLEARANCE;
            }
            if Self::get_segment_distance(center, origin, destination, &mut nearest)
                < radius * radius
            {
                return false;
            }
        }
        true
    }
    pub fn find_near_object(
        system: SystemId,
        position: Vector,
        radius: f32,
        nearest: &mut Vector,
    ) -> bool {
        const MAX_OBJECTS: usize = 32;
        let mut objects = [ObjectId::default(); MAX_OBJECTS];
        let mut count: u32 = 0;
        let mut found = [Vector::default(); 32];
        let mut found_count: i32 = 0;
        StarSystems::scan_objects(
            system,
            &mut objects,
            MAX_OBJECTS as u32,
            position,
            (Self::SPAWN_SHIP_CLEARANCE + Self::SPAWN_SOLAR_CLEARANCE + radius) * 0.5,
            ObjectTypeSet::solars(),
            &mut count,
        );
        for &object in &objects[..count as usize] {
            let mut reach = 0.0f32;
            let mut center = Vector::default();
            let mut r#type = ObjectType::None;
            SpaceObjects::get_radius(object, &mut reach, &mut center);
            SpaceObjects::get_type(object, &mut r#type);
            if r#type == ObjectType::Moon || r#type == ObjectType::Planet {
                reach += Self::SPAWN_SOLAR_CLEARANCE;
            }
            reach += radius * 0.5;
            if (position - center).magnitude_squared() < reach * reach {
                found[found_count as usize] = center;
                found_count += 1;
            }
        }
        *nearest = Vector::new(0.0, 0.0, 0.0);
        if found_count > 0 {
            let scale = 1.0 / found_count as f32;
            for &point in &found[..found_count as usize] {
                *nearest += point * scale;
            }
        }
        found_count > 0
    }
    fn make_wander_directions() -> Vec<Vector> {
        let mut unit = vec![Vector::default(); Self::DIRECTION_COUNT as usize];
        for direction_index in 0..Self::DIRECTION_COUNT {
            let angle =
                direction_index as f32 * (MathConstants::PI / (Self::DIRECTION_COUNT / 2) as f32);
            unit[direction_index as usize] = Vector::new(angle.cos(), 0.0, angle.sin());
        }
        unit
    }
    pub fn get_wander_points(
        center: Vector,
        min_radius: f32,
        max_radius: f32,
        points: &mut [Vector],
    ) {
        for (direction_index, point) in points[..Self::DIRECTION_COUNT as usize]
            .iter_mut()
            .enumerate()
        {
            let direction =
                Self::with_wander_directions(|directions| directions.borrow()[direction_index]);
            *point = direction * GameRandom::between(min_radius, max_radius) + center;
        }
    }
    pub fn check_obstacles(
        position: Vector,
        obstacles: Option<&[Rc<SpawnObstacle>]>,
        all: bool,
        inside: bool,
    ) -> bool {
        let Some(obstacles) = obstacles else {
            return true;
        };
        let mut inside_count = 0;
        let mut result = 0;
        for obstacle in obstacles {
            if (position - obstacle.position.get()).magnitude() < obstacle.radius.get() {
                inside_count += 1;
            } else {
                result += 1;
            }
        }
        if all {
            return (if inside { inside_count } else { result }) == obstacles.len() as i32;
        }
        (if inside { inside_count } else { result }) > 0
    }
    pub fn find_path_spawn_place(
        area: SpawnArea,
        position: Vector,
        origin: Vector,
        destination: Vector,
        place: &mut Vector,
        target: &mut Vector,
        direction: &mut PathDirection,
    ) -> bool {
        let SpawnArea {
            system,
            avoid,
            within,
            exclusions,
            zones,
            max_distance,
        } = area;
        let mut nearest = Vector::default();
        let mut step = destination - origin;
        Self::get_segment_distance(position, origin, destination, &mut nearest);
        step.normalize();
        let turn;
        if GameRandom::index(2) != 0 {
            *direction = PathDirection::Backward;
            *target = origin;
            turn = destination;
            step *= Self::PATH_SPAWN_STEP;
        } else {
            *direction = PathDirection::Forward;
            *target = destination;
            turn = origin;
            step *= -Self::PATH_SPAWN_STEP;
        }
        for pass in 0..=2 {
            if pass == 1 {
                step *= -1.0;
                *target = turn;
                *direction = PathDirection(direction.0.wrapping_neg());
            }
            for step_index in 0..Self::PATH_SPAWN_STEPS {
                *place = nearest + step * step_index as f32;
                let mut on_path = Vector::default();
                Self::get_segment_distance(*place, origin, destination, &mut on_path);
                if on_path.equal(origin, 0.1) || on_path.equal(destination, 0.1) {
                    break;
                }
                if !Self::check_obstacles(*place, within, true, true)
                    || !Self::check_obstacles(*place, avoid, true, false)
                    || !Self::is_within_zones(zones, max_distance, *place)
                {
                    continue;
                }
                if Self::is_excluded(exclusions, *place)
                    || (SpacePop::get_rpop_solar_detection()
                        && Self::has_objects_near(system, *place))
                {
                    continue;
                }
                if Self::is_clear_of_objects(*place, system) {
                    return true;
                }
            }
        }
        false
    }
    pub fn find_open_spawn_place(
        area: SpawnArea,
        position: Vector,
        radius: f32,
        cylinder: SpawnCylinder,
        place: &mut Vector,
        target: &mut Vector,
    ) -> bool {
        let SpawnArea {
            system,
            avoid,
            within,
            exclusions,
            zones,
            max_distance,
        } = area;
        let SpawnCylinder {
            center: toward,
            radius: cylinder_radius,
            height: cylinder_height,
        } = cylinder;
        let mut points =
            vec![Vector::default(); (Self::RING_COUNT * Self::DIRECTION_COUNT) as usize];
        Self::get_sphere_points(position, radius, &mut points);
        let mut candidates: Vec<i32> = Vec::with_capacity(256);
        let half_height = cylinder_height as f64 * 0.5;
        for ring_index in 0..Self::RING_COUNT {
            for direction_index in 0..Self::DIRECTION_COUNT {
                let point = points[(ring_index * Self::DIRECTION_COUNT + direction_index) as usize];
                let in_height = point.y as f64 <= toward.y as f64 + half_height
                    && point.y as f64 >= toward.y as f64 - half_height;
                let in_within = Self::check_obstacles(point, within, true, true);
                if Self::check_obstacles(point, avoid, true, false) && in_height && in_within {
                    candidates.push(ring_index * Self::DIRECTION_COUNT + direction_index);
                }
            }
        }
        let mut found = false;
        while !candidates.is_empty() && !found {
            let pick = FloatConversion::double_to_int(
                (GameRandom::next_single() as f64 * (candidates.len() as i32 - 1) as f64 + 0.5)
                    .floor(),
            );
            *place = points[candidates[pick as usize] as usize];
            candidates.remove(pick as usize);
            if !Self::is_within_zones(zones, max_distance, *place)
                || Self::is_excluded(exclusions, *place)
            {
                continue;
            }
            let mut attempt = 1;
            while !found && attempt < 3 {
                let mut tries: u32 = 0;
                loop {
                    *target =
                        toward + RandomPoints::inside_cylinder(cylinder_radius, cylinder_height);
                    target.y = place.y;
                    tries += 1;
                    if !(SpacePop::get_rpop_solar_detection()
                        && Self::has_objects_near(system, *target)
                        && tries <= 3)
                    {
                        break;
                    }
                }
                found = tries <= 3
                    && Self::is_way_clear(*target, *place, system)
                    && Self::is_clear_of_objects(*place, system);
                attempt += 1;
            }
        }
        found
    }
    pub fn has_objects_near(system: &Rc<SystemInfo>, place: Vector) -> bool {
        const MAX_OBJECTS: usize = 32;
        let mut objects = [ObjectId::default(); MAX_OBJECTS];
        let mut count: u32 = 0;
        StarSystems::scan_objects(
            system.get_id(),
            &mut objects,
            MAX_OBJECTS as u32,
            place,
            Self::SPAWN_SCAN_RANGE,
            Self::ships_and_solars(),
            &mut count,
        );
        count != 0
    }
    pub fn is_within_zones(
        zones: Option<&[Rc<SystemZone>]>,
        max_distance: f32,
        place: Vector,
    ) -> bool {
        let Some(zones) = zones else {
            return true;
        };
        if max_distance == -1.0 {
            return true;
        }
        for zone in zones {
            if Zones::get_distance(zone.zone, place) > max_distance {
                return false;
            }
        }
        true
    }
    pub fn is_excluded(exclusions: Option<&[Rc<SystemZone>]>, place: Vector) -> bool {
        if let Some(exclusions) = exclusions {
            for exclusion in exclusions {
                if Zones::classify_point(exclusion.zone, place) as f64 <= 1.0 {
                    return true;
                }
            }
        }
        false
    }
    pub fn is_clear_of_objects(position: Vector, system: &Rc<SystemInfo>) -> bool {
        const RANGE: f32 = 300.0;
        const MAX_OBJECTS: usize = 64;
        let mut objects = [ObjectId::default(); MAX_OBJECTS];
        let mut count: u32 = 0;
        StarSystems::scan_objects(
            system.get_id(),
            &mut objects,
            MAX_OBJECTS as u32,
            position,
            RANGE,
            ObjectTypeSet::ships(),
            &mut count,
        );
        for &object in &objects[..count as usize] {
            let mut radius = 0.0f32;
            let mut center = Vector::default();
            if SpaceObjects::get_radius(object, &mut radius, &mut center)
                && (position - center).magnitude_squared() < radius * radius + RANGE * RANGE
            {
                return false;
            }
        }
        true
    }
    fn make_sphere_directions() -> Vec<Vec<Vector>> {
        let mut unit = Arrays::jagged::<Vector>(Self::RING_COUNT, Self::DIRECTION_COUNT);
        for ring_index in 0..Self::RING_COUNT {
            let theta = (ring_index as f32 * (MathConstants::PI / Self::RING_COUNT as f32)) as f64;
            let sine = theta.sin();
            for direction_index in 0..Self::DIRECTION_COUNT {
                let phi = direction_index as f64
                    * (MathConstants::PI as f64 / (Self::DIRECTION_COUNT as f64 / 2.0));
                unit[direction_index as usize][ring_index as usize] = Vector::new(
                    (phi.cos() * sine) as f32,
                    (phi.sin() * sine) as f32,
                    theta.cos() as f32,
                );
            }
        }
        unit
    }
    pub fn get_sphere_points(center: Vector, radius: f32, points: &mut [Vector]) {
        Self::with_sphere_directions(|directions| {
            let directions = directions.borrow();
            for ring_index in 0..Self::RING_COUNT {
                for direction_index in 0..Self::DIRECTION_COUNT {
                    points[(ring_index * Self::DIRECTION_COUNT + direction_index) as usize] =
                        directions[ring_index as usize][direction_index as usize] * radius + center;
                }
            }
        });
    }
}
