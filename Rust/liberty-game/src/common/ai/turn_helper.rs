use crate::common::MotionEstimateThrustEquipType;
use crate::common::ObjectResult;
use crate::common::ObjectType;
use crate::common::RandomPoints;
use crate::common::SpaceObject;
use crate::common::ai::BehaviorManager;
use crate::common::ai::BoxExtents;
use crate::common::ai::IntersectionTests;
use crate::common::ai::ShipInfo;
use crate::game_random::GameRandom;
use liberty_engine::mathematics::FastMath;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Quaternion;
use liberty_engine::mathematics::Vector;
use std::rc::Rc;

pub struct TurnHelper;

impl TurnHelper {
    pub const COAST_TIME: f32 = 1000.0;
    pub const LEVEL_COSINE: f32 = 0.707;
    pub fn clamped_dot(first: Vector, second: Vector) -> f32 {
        Vector::dot(first, second).clamp(-1.0, 1.0)
    }
    pub fn project(vector: Vector, onto: Vector) -> Vector {
        let unit_vector = TurnHelper::normalized(vector);
        let unit_onto = TurnHelper::normalized(onto);
        unit_onto * (vector.magnitude() * TurnHelper::clamped_dot(unit_vector, unit_onto))
    }
    pub fn get_collision_time(
        first_radius: f32,
        first_start: Vector,
        first_end: Vector,
        second_radius: f32,
        second_start: Vector,
        second_end: Vector,
        fraction: &mut f32,
    ) -> bool {
        let first_move = first_end - first_start;
        let second_move = second_end - second_start;
        let start_offset = second_start - first_start;
        let relative_move = second_move - first_move;
        let touch_distance = first_radius + second_radius;
        let quadratic_a = Vector::dot(relative_move, relative_move);
        let quadratic_b = 2.0 * Vector::dot(relative_move, start_offset);
        let quadratic_c = Vector::dot(start_offset, start_offset);
        if quadratic_c <= touch_distance * touch_distance {
            *fraction = 0.0;
            return true;
        }
        let discriminant = quadratic_b * quadratic_b
            - 4.0 * quadratic_a * (quadratic_c - touch_distance * touch_distance);
        if discriminant >= 0.0 && quadratic_a * quadratic_a >= 0.01 {
            let root = discriminant.sqrt();
            let inverse_denominator = 1.0 / (2.0 * quadratic_a);
            let plus_root = (root - quadratic_b) * inverse_denominator;
            let minus_root = (-quadratic_b - root) * inverse_denominator;
            *fraction = if plus_root > minus_root {
                minus_root
            } else {
                plus_root
            };
            return *fraction >= 0.0;
        }
        *fraction = -1.0;
        false
    }
    pub fn get_angle(
        from: Option<&Rc<dyn SpaceObject>>,
        target: Option<&Rc<dyn SpaceObject>>,
    ) -> f32 {
        let (Some(from), Some(target)) = (from, target) else {
            return 0.0;
        };
        let to_center = TurnHelper::get_center(Some(target));
        let from_center = TurnHelper::get_center(Some(from));
        TurnHelper::get_angle_orientation_target_from(
            from.get_orientation(),
            from_center,
            to_center,
        )
    }
    pub fn get_angle_game_object_position(
        game_object: Option<&Rc<dyn SpaceObject>>,
        position: Vector,
    ) -> f32 {
        let Some(game_object) = game_object else {
            return 0.0;
        };
        TurnHelper::get_angle_orientation_target_from(
            game_object.get_orientation(),
            TurnHelper::get_center(Some(game_object)),
            position,
        )
    }
    pub fn get_angle_orientation_target_from(
        orientation: Matrix3,
        target: Vector,
        from: Vector,
    ) -> f32 {
        let direction = TurnHelper::normalized(target - from);
        TurnHelper::clamped_dot(direction, orientation.get_k())
            .acos()
            .abs()
    }
    pub fn get_orientation_orientation_direction_up_direction(
        orientation: Matrix3,
        direction: Vector,
        up_direction: Option<Vector>,
    ) -> Matrix3 {
        let mut axis_k = -direction;
        let result = Matrix3::default();
        if axis_k.magnitude_squared() < 0.0001 {
            return result;
        }
        let mut axis_i;
        let mut axis_j;
        axis_k = TurnHelper::normalized(axis_k);
        if let Some(up_vector) = up_direction
            && TurnHelper::clamped_dot(up_vector, axis_k).abs() < 0.999
        {
            axis_i = TurnHelper::normalized(Vector::cross(up_vector, axis_k));
            axis_j = Vector::cross(axis_k, axis_i);
            return Matrix3::new(
                [axis_i.x, axis_j.x, axis_k.x],
                [axis_i.y, axis_j.y, axis_k.y],
                [axis_i.z, axis_j.z, axis_k.z],
            );
        }
        axis_i = orientation.get_i();
        axis_j = orientation.get_j();
        let cosine_i = TurnHelper::clamped_dot(axis_i, axis_k);
        let cosine_j = TurnHelper::clamped_dot(axis_j, axis_k);
        if cosine_j.abs() < 0.9999 {
            axis_j -= axis_k * cosine_j;
            axis_j = TurnHelper::normalized(axis_j);
            axis_i = TurnHelper::normalized(Vector::cross(axis_j, axis_k));
            if Vector::dot(axis_i, orientation.get_i()) < 0.0 {
                axis_i *= -1.0;
                axis_j = TurnHelper::normalized(Vector::cross(axis_k, axis_i));
            }
        } else {
            axis_i -= axis_k * cosine_i;
            axis_i = TurnHelper::normalized(axis_i);
            axis_j = TurnHelper::normalized(Vector::cross(axis_k, axis_i));
            if Vector::dot(axis_j, orientation.get_j()) < 0.0 {
                axis_i *= -1.0;
                axis_j *= -1.0;
            }
        }
        Matrix3::new(
            [axis_i.x, axis_j.x, axis_k.x],
            [axis_i.y, axis_j.y, axis_k.y],
            [axis_i.z, axis_j.z, axis_k.z],
        )
    }
    pub fn get_random_orientation(
        orientation: Matrix3,
        cone_angle: f32,
        roll_angle: f32,
    ) -> Matrix3 {
        let start_rotation = Quaternion::from_matrix(orientation);
        let cone_rotation =
            Quaternion::from_axis_angle(RandomPoints::vector_of_length(1.0), cone_angle);
        let mut result = Matrix3::from_quaternion(start_rotation * cone_rotation);
        if roll_angle > 0.0 {
            let up_direction = orientation.get_j();
            result = TurnHelper::get_orientation_orientation_direction_up_direction(
                result,
                -result.get_k(),
                Some(up_direction),
            );

            let angle = if GameRandom::next_single() < 0.5 {
                -roll_angle
            } else {
                roll_angle
            };
            TurnHelper::roll_orientation(&mut result, angle);
        } else {
            let up_direction = Vector::new(0.0, 1.0, 0.0);
            result = TurnHelper::get_orientation_orientation_direction_up_direction(
                result,
                -result.get_k(),
                Some(up_direction),
            );
        }
        result
    }
    pub fn get_angular_throttle(orientation: Matrix3, target: Matrix3) -> (Vector, f32) {
        let delta = target * orientation.transpose();
        let rotation = Quaternion::from_matrix(delta);

        let mut angle = 2.0 * rotation.w.clamp(-1.0, 1.0).acos();

        let mut axis = Vector::new(
            rotation.x.clamp(-1.0, 1.0).asin(),
            rotation.y.clamp(-1.0, 1.0).asin(),
            rotation.z.clamp(-1.0, 1.0).asin(),
        );
        let length_squared = axis.magnitude_squared();
        if length_squared > 1e-5 {
            axis /= length_squared.sqrt();
        }

        let mut throttle = Matrix3::transpose_multiply(orientation, axis);
        let throttle_x = throttle.x.abs();
        let throttle_y = throttle.y.abs();
        let biggest = (if throttle_x < throttle_y {
            throttle_y
        } else {
            throttle_x
        }) as f64;
        if biggest > 0.001 {
            let scale = (1.0 / biggest) as f32;
            throttle.x *= scale;
            throttle.y *= scale;
        }
        if throttle.z.abs() > 0.1 {
            throttle.z = if throttle.z > 0.0 { 1.0 } else { -1.0 };
        }

        let mut result = orientation * throttle;
        if angle > MathConstants::PI {
            result = -result;
            angle = 2.0 * MathConstants::PI - angle;
        } else if angle < -MathConstants::PI {
            result = -result;
            angle += 2.0 * MathConstants::PI;
        }

        (result, angle)
    }
    pub fn rotate(orientation: Matrix3, x: f32, y: f32, z: f32) -> Vector {
        orientation * Vector::new(x, y, z)
    }
    pub fn get_turn_throttle(
        ship: Option<&Rc<dyn SpaceObject>>,
        throttle: Vector,
        target: Matrix3,
        target_angular_speed: f32,
        ease_angle: f32,
        with_roll: bool,
    ) -> Vector {
        let Some(ship) = ship else {
            return throttle;
        };

        let orientation = ship.get_orientation();
        let pitch_axis = TurnHelper::project(throttle, orientation.get_i());
        let yaw_axis = TurnHelper::project(throttle, orientation.get_j());
        let mut roll_axis = TurnHelper::project(throttle, orientation.get_k());
        let angle_k = TurnHelper::clamped_dot(target.get_k(), orientation.get_k()).acos();
        let angle_j = TurnHelper::clamped_dot(target.get_j(), orientation.get_j()).acos();

        let mut max_throttle = 1.0f32;
        let mut spin = Matrix3::transpose_multiply(orientation, ship.get_angular_velocity());
        spin.z = 0.0;
        let mut speed = spin.magnitude();
        if speed < 0.01 {
            speed = 0.0;
        }
        let stop_time = TurnHelper::get_time_to_accelerate_angularly(
            Some(ship),
            0.0,
            0.0,
            speed,
            target_angular_speed,
        );
        let mut stop_angle =
            TurnHelper::get_angular_distance_traveled(Some(ship), 0.0, 0.0, speed, stop_time)
                * 0.98;
        if stop_angle < 0.001 {
            stop_angle = 0.001;
        }
        if angle_k < stop_angle {
            max_throttle = if target_angular_speed == 0.0 {
                0.0
            } else {
                ship.get_projected_axis_throttle_xy(target_angular_speed)
            };
        }

        let mut scale = if angle_k < ease_angle {
            angle_k / ease_angle
        } else {
            1.0
        };

        let mut current = Vector::new(0.0, 0.0, 0.0);
        ship.get_axis_throttle(&mut current);
        let requested_turn = (pitch_axis + yaw_axis).magnitude();
        let current_j = TurnHelper::project(current, orientation.get_j());
        let current_i = TurnHelper::project(current, orientation.get_i());
        let current_turn = (current_i + current_j).magnitude();
        if requested_turn + 0.4 > current_turn && scale > current_turn + 0.4 {
            scale = current_turn + 0.4;
        }
        if scale > max_throttle {
            scale = max_throttle;
        }

        let mut roll_scale = 1.0f32;
        if with_roll {
            if roll_axis.magnitude_squared() > 0.01 {
                roll_axis = TurnHelper::normalized(roll_axis);
            }
            if angle_j < MathConstants::PI / 8.0 {
                let fraction = angle_j * (8.0 / MathConstants::PI);
                roll_scale = fraction * fraction * 0.5;
            } else {
                roll_scale = if angle_j < MathConstants::PI * 0.5 {
                    0.5
                } else {
                    1.0
                };
            }
        }
        (pitch_axis + yaw_axis) * scale + roll_axis * roll_scale
    }
    pub fn try_build_level_orientation(
        direction: Vector,
        orientation: &mut Matrix3,
        cosine: f32,
        up_direction: Option<Vector>,
    ) -> bool {
        if direction.magnitude_squared() < 0.00001 {
            return false;
        }
        let axis_k = TurnHelper::normalized(-direction);
        let up_vector = up_direction.unwrap_or(Vector::new(0.0, 1.0, 0.0));
        if TurnHelper::clamped_dot(axis_k, up_vector).abs() < cosine {
            let axis_i = TurnHelper::normalized(Vector::cross(up_vector, axis_k));
            orientation.set_i(axis_i);
            orientation.set_j(Vector::cross(axis_k, axis_i));
            orientation.set_k(axis_k);
            return true;
        }
        false
    }
    pub fn get_level_orientation(
        orientation: Matrix3,
        direction: Vector,
        up_direction: Vector,
    ) -> Matrix3 {
        let mut level = Matrix3::default();
        if TurnHelper::try_build_level_orientation(direction, &mut level, 0.999, Some(up_direction))
        {
            let level_up = level.get_j();
            return TurnHelper::get_orientation_orientation_direction_up_direction(
                orientation,
                direction,
                Some(level_up),
            );
        }
        TurnHelper::get_orientation_orientation_direction_up_direction(orientation, direction, None)
    }
    pub fn add_roll(
        ship: &Rc<ShipInfo>,
        up_direction: Vector,
        target: &mut Matrix3,
        throttle: &mut Vector,
        check: bool,
    ) {
        if !ship.get_object_type().is_fighter_or_freighter() {
            return;
        }

        let mut turn;
        if check {
            if Vector::dot(ship.get_orientation().get_k(), target.get_k()) >= 0.98 {
                return;
            }
            turn = Matrix3::transpose_multiply(ship.get_orientation(), *throttle);
        } else {
            turn = *throttle;
        }

        let mut roll_target = *target;
        let ship_orientation = ship.get_orientation();
        let nose_up_cosine = Vector::dot(ship_orientation.get_k(), up_direction).abs();
        let upright = Vector::dot(ship_orientation.get_j(), up_direction);
        if !(nose_up_cosine > 0.999 || (upright < 0.0 && !ship.is_player())) {
            let mut side = turn.y;
            let mut roll = 0.0f32;
            let mut level = Matrix3::default();
            if TurnHelper::try_build_level_orientation(
                -ship_orientation.get_k(),
                &mut level,
                TurnHelper::LEVEL_COSINE,
                Some(up_direction),
            ) {
                let level_side = Matrix3::transpose_multiply(ship_orientation, level.get_i());
                let along = -TurnHelper::clamped_dot(
                    level_side,
                    TurnHelper::normalized(Vector::new(-turn.y, turn.x, 0.0)),
                );
                roll = (along * turn.magnitude()).clamp(-1.0, 1.0);
            }

            let mut bank = 0.0f32;
            let amount = roll.abs();
            let ship_object = ship.get_ship();
            if amount > 0.01 {
                let mut engine_throttle = 0.0f32;
                ship_object.get_throttle(&mut engine_throttle);
                let absolute_throttle = engine_throttle.abs();
                engine_throttle = if absolute_throttle < 0.4 {
                    0.4
                } else {
                    absolute_throttle
                };
                bank = ship_object.get_max_bank_angle() * engine_throttle * amount;
                if roll < 0.0 {
                    bank = -bank;
                }
            }
            let cosine = bank.abs().cos();

            if Vector::dot(ship_orientation.get_k(), up_direction).abs() < 0.9999 && amount > 0.01 {
                let side_i =
                    TurnHelper::normalized(Vector::cross(up_direction, ship_orientation.get_k()));
                let side_cosine = TurnHelper::clamped_dot(
                    TurnHelper::normalized(side_i),
                    ship_orientation.get_i(),
                );
                roll_target.set_i(side_i);
                roll_target.set_j(TurnHelper::normalized(Vector::cross(
                    ship_orientation.get_k(),
                    side_i,
                )));
                roll_target.set_k(ship_orientation.get_k());
                TurnHelper::roll_orientation(&mut roll_target, bank);
                let error =
                    TurnHelper::clamped_dot(roll_target.get_i(), ship_orientation.get_i()).acos();

                let mut up_side = 0.0f32;
                if Vector::dot(ship_orientation.get_j(), up_direction).abs() < 0.9999 {
                    up_side = Vector::dot(
                        Vector::cross(ship_orientation.get_j(), up_direction),
                        ship_orientation.get_k(),
                    );
                }

                let mut flip = false;
                if up_side > 0.0 && roll > 0.0 {
                    flip = true;
                    side = 1.0;
                } else if up_side < 0.0 && roll < 0.0 {
                    flip = true;
                    side = -1.0;
                } else if side_cosine > cosine {
                    flip = true;
                } else {
                    side = if up_side > 0.0 { -1.0 } else { 1.0 };
                }

                let speed = ship_object.get_angular_speed_z(1.0);
                let range =
                    ship_object.get_angular_distance_traveled(0.0, speed, TurnHelper::COAST_TIME);
                let roll_rate = TurnHelper::get_roll_ratio(error, range) * side;
                turn.z = if flip { roll_rate } else { -roll_rate };
            } else {
                turn.z = -Vector::dot(ship_orientation.get_i(), up_direction);
                TurnHelper::try_build_level_orientation(
                    -ship_orientation.get_k(),
                    &mut roll_target,
                    TurnHelper::LEVEL_COSINE,
                    Some(up_direction),
                );
            }
        }

        let roll_target_up = roll_target.get_j();
        *target = TurnHelper::get_orientation_orientation_direction_up_direction(
            ship.get_orientation(),
            -target.get_k(),
            Some(roll_target_up),
        );
        *throttle = TurnHelper::rotate(ship.get_orientation(), turn.x, turn.y, turn.z);
    }
    pub fn is_within(ship: &Rc<ShipInfo>, other: &Rc<ShipInfo>, distance: f32) -> bool {
        let separation = if ship.get_object_type().is_fighter_or_freighter()
            && other.get_object_type().is_fighter_or_freighter()
        {
            let other_radius = other.get_radius();
            let other_center = other.get_center();
            TurnHelper::get_surface_distance(ship, other_center, other_radius)
        } else {
            TurnHelper::get_box_distance(ship, &other.get_ship())
        };
        separation <= distance
    }
    pub fn is_reachable(ship: &Rc<ShipInfo>, target: &Rc<dyn SpaceObject>, range: f32) -> bool {
        TurnHelper::get_distance(ship, target) <= range
    }
    pub fn get_box_distance(ship: &Rc<ShipInfo>, target: &Rc<dyn SpaceObject>) -> f32 {
        let transform = ship.get_transform();
        let mut direction = target.get_position() - transform.translation;
        direction.normalize();
        let surface_point = transform.translation + direction * ship.get_radius();
        let mut low_corner = Vector::default();
        let mut high_corner = Vector::default();
        target.get_archetype_extents(&mut low_corner, &mut high_corner);
        let extents = BoxExtents {
            low_x: low_corner.x,
            low_y: low_corner.y,
            low_z: low_corner.z,
            high_x: high_corner.x,
            high_y: high_corner.y,
            high_z: high_corner.z,
        };
        let mut hit = Vector::default();
        let (intersects, inside) = IntersectionTests::intersect_box(
            surface_point,
            direction,
            target.get_transform(),
            extents,
            &mut hit,
        );
        if !intersects {
            let mut radius = 0.0f32;
            let mut center = Vector::default();
            target.get_physical_radius(&mut radius, &mut center);
            return FastMath::length(center - transform.translation);
        }
        if inside {
            return 0.0;
        }
        FastMath::length(hit - surface_point)
    }
    pub fn get_distance(ship: &Rc<ShipInfo>, target: &Rc<dyn SpaceObject>) -> f32 {
        let mut r#type = ObjectType::None;
        target.query_object_type(&mut r#type);
        if (ship.get_object_type().is_fighter_or_freighter() && r#type.is_fighter_or_freighter())
            || r#type == ObjectType::Moon
            || r#type == ObjectType::Planet
            || r#type == ObjectType::Sun
            || r#type == ObjectType::Waypoint
        {
            let mut radius = 0.0f32;
            let mut center = Vector::default();
            target.get_physical_radius(&mut radius, &mut center);
            return TurnHelper::get_surface_distance(ship, center, radius);
        }
        TurnHelper::get_box_distance(ship, target)
    }
    pub fn get_distance_other(ship: &Rc<ShipInfo>, other: &Rc<ShipInfo>) -> f32 {
        if ship.get_object_type().is_fighter_or_freighter()
            && other.get_object_type().is_fighter_or_freighter()
        {
            let other_radius = other.get_radius();
            let other_center = other.get_center();
            return TurnHelper::get_surface_distance(ship, other_center, other_radius);
        }
        TurnHelper::get_box_distance(ship, &other.get_ship())
    }
    pub fn get_clearance(ship: &Rc<ShipInfo>, position: Vector) -> f32 {
        (ship.get_center() - position).magnitude() - ship.get_radius()
    }
    pub fn get_distance_first_second(first: Vector, second: Vector) -> f32 {
        (first - second).magnitude()
    }
    pub fn is_closing(ship: &Rc<ShipInfo>, other: &Rc<ShipInfo>, cosine: f32) -> bool {
        let other_heading = other.get_heading();
        let ship_heading = ship.get_heading();
        let heading_cosine = Vector::dot(ship_heading, other_heading);
        let other_center = other.get_center();
        let ship_center = ship.get_center();
        let to_ship = TurnHelper::normalized(ship_center - other_center);
        heading_cosine > 0.0 && TurnHelper::clamped_dot(to_ship, other.get_heading()) < cosine
    }
    pub fn is_facing(
        ship: &Rc<ShipInfo>,
        other: Option<&Rc<dyn SpaceObject>>,
        cosine: f32,
    ) -> bool {
        let other_heading = TurnHelper::get_heading(other);
        let ship_heading = ship.get_heading();
        let heading_cosine = Vector::dot(ship_heading, other_heading);
        let other_center = TurnHelper::get_center(other);
        let ship_center = ship.get_center();
        let to_ship = TurnHelper::normalized(ship_center - other_center);
        heading_cosine > 0.0
            && TurnHelper::clamped_dot(to_ship, TurnHelper::get_heading(other)) < cosine
    }
    pub fn is_clear(
        position: Vector,
        game_object: Option<&Rc<dyn SpaceObject>>,
        cosine: f32,
    ) -> bool {
        let to_position = TurnHelper::normalized(position - TurnHelper::get_center(game_object));
        TurnHelper::clamped_dot(to_position, TurnHelper::get_heading(game_object)) < cosine
    }
    pub fn get_away_direction(
        ship: &Rc<ShipInfo>,
        obstacle: Option<&Rc<dyn SpaceObject>>,
    ) -> Vector {
        let mut result = Vector::new(0.0, 0.0, 0.0);
        let Some(obstacle) = obstacle else {
            return result;
        };
        let mut radius = 0.0f32;
        let mut center = Vector::default();
        obstacle.get_physical_radius(&mut radius, &mut center);
        let mut local_center = ship
            .get_ship()
            .get_transform()
            .inverse_rotate_translate(center);
        let distance_squared = local_center.magnitude_squared();
        if FastMath::inverse_square_root(distance_squared) * distance_squared < 0.00001 {
            return Vector::new(1.0, 0.0, 0.0);
        }
        let mut low_corner = Vector::default();
        let mut high_corner = Vector::default();
        obstacle.get_archetype_extents(&mut low_corner, &mut high_corner);
        let width = ((high_corner.x - low_corner.x) + (high_corner.z - low_corner.z)) * 0.5;
        let height = high_corner.y - low_corner.y;
        if width / height > 2.0 {
            local_center.x *= 0.3;
            local_center.normalize();
        }
        if height / width > 2.0 {
            local_center.y *= 0.3;
            local_center.normalize();
        }
        result = Vector::new(-local_center.x, -local_center.y, 0.0);
        if result.magnitude_squared() == 0.0 {
            result.x = 1.0;
        }
        result.normalize();
        ship.get_ship().get_transform().rotate(result)
    }
    pub fn get_time_to_accelerate(
        ship: Option<&Rc<dyn SpaceObject>>,
        throttle: f32,
        start_speed: f32,
        end_speed: f32,
        thrust_type: MotionEstimateThrustEquipType,
    ) -> f32 {
        let Some(ship) = ship else {
            return 0.0;
        };
        let mut start_speed = start_speed;
        let mut end_speed = end_speed;
        if start_speed < 0.0 {
            start_speed = 0.0;
        }
        if end_speed < 0.0 {
            end_speed = 0.0;
        }
        if start_speed == 0.0 && throttle == 0.0 {
            return 0.0;
        }
        if start_speed < 0.001 {
            start_speed = 0.0;
        }
        ship.get_time_to_accelerate(throttle, start_speed, end_speed, thrust_type)
    }
    pub fn get_distance_traveled(
        ship: Option<&Rc<dyn SpaceObject>>,
        throttle: f32,
        speed: f32,
        time: f32,
        thrust_type: MotionEstimateThrustEquipType,
    ) -> f32 {
        let Some(ship) = ship else {
            return 0.0;
        };
        if time < 0.0 {
            return 0.0;
        }
        let mut speed = speed;
        if speed < 0.001 {
            speed = 0.0;
        }
        ship.get_distance_traveled(throttle, speed, time, thrust_type)
    }
    pub fn get_angular_distance_traveled(
        ship: Option<&Rc<dyn SpaceObject>>,
        throttle_x: f32,
        throttle_y: f32,
        speed: f32,
        time: f32,
    ) -> f32 {
        let Some(ship) = ship else {
            return 0.0;
        };
        if time <= 0.0 {
            return 0.0;
        }
        let mut speed = speed;
        if speed < 0.001 {
            speed = 0.0;
        }
        ship.get_angular_distance_traveled_throttle_x_throttle_y(
            throttle_x, throttle_y, speed, time,
        )
    }
    pub fn get_acceleration_distance(
        ship: Option<&Rc<dyn SpaceObject>>,
        speed: f32,
        thrust_type: MotionEstimateThrustEquipType,
    ) -> f32 {
        let Some(ship) = ship else {
            return 0.0;
        };
        let top_speed = ship.get_speed(1.0, thrust_type) - 1.0;
        let max_speed = if top_speed < 0.0 { 0.0 } else { top_speed };
        if max_speed < speed {
            return 0.0;
        }
        let mut speed = speed;
        if speed < 0.001 {
            speed = 0.0;
        }
        let time =
            TurnHelper::get_time_to_accelerate(Some(ship), 1.0, speed, max_speed, thrust_type);
        ship.get_distance_traveled(1.0, speed, time, thrust_type)
    }
    pub fn get_stop_distance(ship: Option<&Rc<dyn SpaceObject>>, speed: f32) -> f32 {
        let Some(ship) = ship else {
            return 0.0;
        };
        if speed < 0.001 {
            return 0.0;
        }
        ship.get_distance_traveled(
            0.0,
            speed,
            TurnHelper::COAST_TIME,
            MotionEstimateThrustEquipType::Normal,
        )
    }
    pub fn get_speed(
        ship: Option<&Rc<dyn SpaceObject>>,
        throttle: f32,
        thrust_type: MotionEstimateThrustEquipType,
    ) -> f32 {
        let Some(ship) = ship else {
            return 0.0;
        };
        ship.get_speed(throttle, thrust_type)
    }
    pub fn get_turn_speed(
        ship: Option<&Rc<dyn SpaceObject>>,
        throttle_x: f32,
        throttle_y: f32,
    ) -> f32 {
        let Some(ship) = ship else {
            return 0.0;
        };
        ship.get_angular_speed_xy(throttle_x, throttle_y)
    }
    pub fn get_projected_throttle(
        ship: Option<&Rc<dyn SpaceObject>>,
        speed: f32,
        thrust_type: MotionEstimateThrustEquipType,
    ) -> f32 {
        let Some(ship) = ship else {
            return 0.0;
        };
        ship.get_projected_throttle(speed, thrust_type)
    }
    pub fn get_projected_turn_throttle(ship: Option<&Rc<dyn SpaceObject>>, speed: f32) -> f32 {
        let Some(ship) = ship else {
            return 0.0;
        };
        ship.get_projected_axis_throttle_xy(speed)
    }
    pub fn get_coast_speed(ship: Option<&Rc<dyn SpaceObject>>, distance: f32) -> f32 {
        let Some(ship) = ship else {
            return 0.0;
        };
        if distance == 0.0 {
            return 0.0;
        }
        ship.get_initial_speed_to_coast_distance(distance, true)
    }
    pub fn get_approach_throttle(
        ship: &Rc<dyn SpaceObject>,
        position: Vector,
        turn_speed: f32,
        speed: f32,
    ) -> f32 {
        let mut turn_speed = turn_speed;
        let mut speed = speed;
        let mut result = 1.0f32;
        let mut radius = 0.0f32;
        let mut center = Vector::default();
        ship.get_physical_radius(&mut radius, &mut center);
        let mut transform = ship.get_transform();
        transform.translation = center;
        let mut to_position = position - transform.translation;
        let distance = FastMath::length(to_position);
        let radius_range = radius * 5.0;
        let range = if radius_range < 100.0 {
            100.0
        } else {
            radius_range
        };
        if distance > 0.01 && distance < range {
            to_position.normalize();
            if turn_speed == 0.0 {
                turn_speed = ship.get_angular_speed_xy(0.0, 1.0);
            }
            if speed == 0.0 {
                speed = ship.get_speed(1.0, MotionEstimateThrustEquipType::Normal);
            }
            let circle = speed / turn_speed;
            if circle > 0.01 {
                let right = transform.rotate_translate(Vector::new(circle, 0.0, 0.0));
                let left = transform.rotate_translate(Vector::new(-circle, 0.0, 0.0));
                let to_left = FastMath::length(position - left);
                let to_right = FastMath::length(position - right);
                let inner = if to_left < to_right {
                    to_left
                } else {
                    to_right
                };
                if inner < circle {
                    let limit = inner * turn_speed;
                    let along = Vector::dot(-transform.orientation.get_k(), to_position);
                    let forward_along = if along < 0.0 { 0.0 } else { along };
                    result = forward_along * forward_along * limit / speed;
                }
            }
        }
        result
    }
    pub fn get_radius(game_object: &Rc<dyn SpaceObject>) -> f32 {
        let mut radius = 1.0f32;
        let mut center = Vector::default();
        game_object.get_physical_radius(&mut radius, &mut center);
        let mut range = 0.0f32;
        game_object.get_atmosphere_range(&mut range);
        if range < radius { radius } else { range }
    }
    pub fn get_radius_ship(ship: &Rc<ShipInfo>) -> f32 {
        let radius = ship.get_radius();
        let mut range = 0.0f32;
        ship.get_ship().get_atmosphere_range(&mut range);
        if range < radius { radius } else { range }
    }
    pub fn get_center(game_object: Option<&Rc<dyn SpaceObject>>) -> Vector {
        if let Some(game_object) = game_object {
            let mut radius = 0.0f32;
            let mut center = Vector::default();
            if game_object.get_physical_radius(&mut radius, &mut center) == ObjectResult::Ok {
                return center;
            }
        }
        Vector::new(0.0, 0.0, 0.0)
    }
    pub fn get_heading(game_object: Option<&Rc<dyn SpaceObject>>) -> Vector {
        if let Some(game_object) = game_object {
            return -game_object.get_orientation().get_k();
        }
        Vector::new(0.0, 0.0, 0.0)
    }
    pub fn get_current_speed(game_object: Option<&Rc<dyn SpaceObject>>) -> f32 {
        if let Some(game_object) = game_object {
            return game_object.get_velocity().magnitude();
        }
        0.0
    }
    pub fn get_orientation(game_object: &Rc<dyn SpaceObject>) -> Matrix3 {
        game_object.get_orientation()
    }
    pub fn get_object_type(game_object: Option<&Rc<dyn SpaceObject>>) -> ObjectType {
        let mut r#type = ObjectType::None;
        if let Some(game_object) = game_object
            && game_object.query_object_type(&mut r#type) == ObjectResult::Ok
        {
            return r#type;
        }
        ObjectType::None
    }
    pub fn clamp(value: &mut f32, minimum: f32, maximum: f32) {
        let at_least = if *value < minimum { minimum } else { *value };
        *value = if maximum < at_least {
            maximum
        } else {
            at_least
        };
    }
    pub fn get_input_turn_throttle(
        manager: &Rc<BehaviorManager>,
        direction: Vector,
        turn: &mut Vector,
    ) {
        turn.x = -direction.y;
        turn.y = -direction.x;
        turn.z = 0.0;
        let sensitivity = manager.turn_sensitivity.get();
        if sensitivity > 0.0 {
            let scale = 1.0 / sensitivity;
            turn.x *= scale;
            turn.y *= scale;
        }
        TurnHelper::clamp(&mut turn.x, -1.0, 1.0);
        TurnHelper::clamp(&mut turn.y, -1.0, 1.0);
    }
    pub fn get_time_to_accelerate_angularly(
        ship: Option<&Rc<dyn SpaceObject>>,
        throttle_x: f32,
        throttle_y: f32,
        start_speed: f32,
        end_speed: f32,
    ) -> f32 {
        let Some(ship) = ship else {
            return 0.0;
        };
        let mut start_speed = start_speed;
        let mut end_speed = end_speed;
        if end_speed < 0.0 {
            end_speed = 0.0;
        }
        if start_speed < 0.001 {
            start_speed = 0.0;
        }
        ship.get_time_to_accelerate_angularly(throttle_x, throttle_y, start_speed, end_speed)
    }
    pub fn roll_orientation(orientation: &mut Matrix3, angle: f32) {
        let cosine = angle.cos();
        let sine = angle.sin();
        for row in 0..3 {
            let column_i = orientation.get(row, 0);
            orientation.set(row, 0, column_i * cosine + orientation.get(row, 1) * sine);
            orientation.set(row, 1, orientation.get(row, 1) * cosine - column_i * sine);
        }
    }
    pub fn get_roll_ratio(error: f32, range: f32) -> f32 {
        let range = range + MathConstants::PI * 0.1;
        let mut ratio = 1.0f32;
        if error < range {
            ratio = error / range;
            ratio = ratio * ratio;
        }
        if ratio < 0.005 {
            ratio = 0.0;
        }
        ratio
    }
    pub fn get_surface_distance(ship: &Rc<ShipInfo>, center: Vector, radius: f32) -> f32 {
        let distance_squared = (ship.get_center() - center).magnitude_squared();
        let gap = FastMath::inverse_square_root(distance_squared) * distance_squared
            - (ship.get_radius() + radius);
        if gap < 0.0 { 0.0 } else { gap }
    }
    pub fn normalized(vector: Vector) -> Vector {
        let mut result = vector;
        let length = result.magnitude();
        if length > 0.01 {
            result /= length;
        } else {
            result = Vector::new(0.0, 0.0, 0.0);
        }
        result
    }
}
