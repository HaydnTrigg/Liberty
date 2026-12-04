#include <math.h>

#include <algorithm>

#include <x86math/3dMath.h>

#include <Common/Common.h>
#include <Common/IObjRW.h>
#include <Common/PathfindManager.h>
#include <Common/TurnHelper.h>

#include "../FastInvSqrt.h"
#include "AiInternal.h"
#include "AiMisc.h"

/*
 * TurnHelper.cpp
 *
 * The AI's steering helpers (namespace TurnHelper): angles, orientations
 * and turn throttles, distances between ships and objects, and the motion
 * queries of IObjInspect with their arguments checked. Only
 * get_angular_throttle is exported.
 */

namespace
{
	// The time get_stop_distance lets the ship coast to a stop; add_roll's
	// time for the angle the ship rolls through.
	const float COAST_TIME = 1000.0f;

	// add_roll's cosine for a level orientation (45 degrees).
	const float LEVEL_COSINE = 0.707f;

	// The angular counterpart of TurnHelper::get_time_to_accelerate.
	float get_time_to_accelerate_angularly(const IObjRW* obj, float from, float to, float speed, float angle)
	{
		if (!obj)
		{
			return 0.0f;
		}
		if (angle < 0.0f)
		{
			angle = 0.0f;
		}
		if (speed < 0.001f)
		{
			speed = 0.0f;
		}
		return obj->get_time_to_accelerate_angularly(from, to, speed, angle);
	}

	// m turned by 'angle' about its k axis.
	void roll_orientation(Matrix& m, float angle)
	{
		const float c = cosf(angle);
		const float s = sinf(angle);
		for (int row = 0; row < 3; row++)
		{
			const float x = m.d[row][0];
			m.d[row][0] = x * c + m.d[row][1] * s;
			m.d[row][1] = m.d[row][1] * c - x * s;
		}
	}

	// add_roll's roll rate: the square of the share of 'range' (the angle the
	// ship coasts through, plus PI / 10) that 'error' covers (0 below 0.005),
	// 1 from range on.
	float get_roll_ratio(float error, float range)
	{
		range += PI * 0.1f;
		float z = 1.0f;
		if (error < range)
		{
			z = error / range;
			z = z * z;
		}
		if (z < 0.005f)
		{
			z = 0.0f;
		}
		return z;
	}

	// The distance between the surfaces of two spheres, 0 when they overlap.
	float get_surface_distance(ShipInfo* info, const Vector& center, float radius)
	{
		const float d2 = (info->get_center() - center).magnitude_squared();
		const float d = fast_inv_sqrt(d2) * d2 - (info->get_radius() + radius);
		return d < 0.0f ? 0.0f : d;
	}
}

float TurnHelper::clamped_dot(const Vector& a, const Vector& b)
{
	return std::clamp(dot_product(a, b), -1.0f, 1.0f);
}

Vector normalized(const Vector& v)
{
	Vector n(v);
	const float length = n.magnitude();
	if (length > 0.01f)
	{
		n.scale_by_reciprocal(length);
	}
	else
	{
		n.set(0.0f, 0.0f, 0.0f);
	}
	return n;
}

Vector TurnHelper::project(const Vector& v, const Vector& onto)
{
	const Vector a = normalized(v);
	const Vector b = normalized(onto);
	return b * (v.magnitude() * clamped_dot(a, b));
}

bool TurnHelper::get_collision_time(float radius1, const Vector& from1, const Vector& to1, float radius2, const Vector& from2,
	const Vector& to2, float& t)
{
	const Vector move1 = to1 - from1;
	const Vector move2 = to2 - from2;
	const Vector d = from2 - from1;
	const Vector v = move2 - move1;
	const float r = radius1 + radius2;
	const float a = dot_product(v, v);
	const float b = 2.0f * dot_product(v, d);
	const float c = dot_product(d, d);
	if (c <= r * r)
	{
		t = 0.0f;
		return true;
	}
	const float disc = b * b - 4.0f * a * (c - r * r);
	if (disc >= 0.0f && a * a >= 0.01f)
	{
		const float root = sqrtf(disc);
		const float inv = 1.0f / (2.0f * a);
		const float t1 = (root - b) * inv;
		const float t2 = (-b - root) * inv;
		t = t1 > t2 ? t2 : t1;
		return t >= 0.0f;
	}
	t = -1.0f;
	return false;
}

float TurnHelper::get_angle(const IObjRW* from, const IObjRW* to)
{
	if (!from || !to)
	{
		return 0.0f;
	}
	return get_angle(from->get_orientation(), get_center(from), get_center(to));
}

float TurnHelper::get_angle(const IObjRW* obj, const Vector& pos)
{
	if (!obj)
	{
		return 0.0f;
	}
	return get_angle(obj->get_orientation(), get_center(obj), pos);
}

float TurnHelper::get_angle(const Matrix& orient, const Vector& to, const Vector& from)
{
	const Vector d = normalized(to - from);
	return fabsf(acosf(clamped_dot(d, orient.get_k())));
}

// The zero matrix for a direction shorter than 0.01. With an up direction
// that is not along dir the result is built from it; else from orient's j
// (or i, when j is along dir), flipped to keep orient's side.
Matrix TurnHelper::get_orientation(const Matrix& orient, const Vector& dir, const Vector* up)
{
	Vector k = -dir;
	Matrix result;
	result.zero();
	if (k.magnitude_squared() < 0.0001f)
	{
		return result;
	}
	Vector i, j;
	k = normalized(k);
	if (up)
	{
		const Vector u = *up;
		if (fabsf(clamped_dot(u, k)) < 0.999f)
		{
			i = normalized(cross_product(u, k));
			j = cross_product(k, i);
			return Matrix(i, j, k);
		}
	}
	i = orient.get_i();
	j = orient.get_j();
	const float ci = clamped_dot(i, k);
	const float cj = clamped_dot(j, k);
	if (fabsf(cj) < 0.9999f)
	{
		j -= k * cj;
		j = normalized(j);
		i = normalized(cross_product(j, k));
		if (dot_product(i, orient.get_i()) < 0.0f)
		{
			i *= -1.0f;
			j = normalized(cross_product(k, i));
		}
	}
	else
	{
		i -= k * ci;
		i = normalized(i);
		j = normalized(cross_product(k, i));
		if (dot_product(j, orient.get_j()) < 0.0f)
		{
			i *= -1.0f;
			j *= -1.0f;
		}
	}
	return Matrix(i, j, k);
}

// orient turned into a random direction within cone_angle, and rolled by
// roll_angle (or levelled with the world's y axis without a roll angle).
Matrix TurnHelper::get_random_orientation(const Matrix& orient, float cone_angle, float roll_angle)
{
	const Quaternion q(orient);
	const Quaternion r(RandomVector(1.0f), cone_angle);
	Matrix result(mul(q, r));
	if (roll_angle > 0.0f)
	{
		const Vector up = orient.get_j();
		result = get_orientation(result, -result.get_k(), &up);

		// Roll either way at random.
		const float angle = random_fraction(1.0f) < 0.5f ? -roll_angle : roll_angle;
		roll_orientation(result, angle);
	}
	else
	{
		const Vector up(0.0f, 1.0f, 0.0f);
		result = get_orientation(result, -result.get_k(), &up);
	}
	return result;
}

Vector TurnHelper::get_angular_throttle(const Matrix& orientation, const Matrix& target, float* angle_out)
{
	const Matrix delta = target * orientation.get_transpose();
	const Quaternion q(delta);

	float angle = 2.0f * acosf(std::clamp(q.w, -1.0f, 1.0f));

	Vector axis(asinf(q.x), asinf(q.y), asinf(q.z));
	const float length_squared = axis.magnitude_squared();
	if (length_squared > 1e-5f)
	{
		axis /= sqrtf(length_squared);
	}

	// In orientation's frame: x and y scaled so that the larger is 1, z
	// snapped to +-1 past 0.1.
	Vector throttle = transpose_mul(orientation, axis);
	const double biggest = (std::max)(fabsf(throttle.x), fabsf(throttle.y));
	if (biggest > 0.001)
	{
		const float scale = static_cast<float>(1.0 / biggest);
		throttle.x *= scale;
		throttle.y *= scale;
	}
	if (fabsf(throttle.z) > 0.1f)
	{
		throttle.z = throttle.z > 0.0f ? 1.0f : -1.0f;
	}

	Vector result = orientation * throttle;
	if (angle > PI)
	{
		result = -result;
		angle = 2.0f * PI - angle;
	}
	else if (angle < -PI)
	{
		result = -result;
		angle += 2.0f * PI;
	}

	if (angle_out)
	{
		*angle_out = angle;
	}
	return result;
}

Vector TurnHelper::rotate(const Matrix& orient, float x, float y, float z)
{
	return orient * Vector(x, y, z);
}

// 'throttle' (a turn axis in world space) limited so that the ship slows its
// turn in time to stop at target (its k axis), plus the roll towards
// target's j axis when 'roll' is set.
Vector TurnHelper::get_turn_throttle(const IObjRW* obj, Vector throttle, const Matrix& target, float angle, float limit,
	bool roll)
{
	if (!obj)
	{
		return throttle;
	}

	const Matrix orient = obj->get_orientation();
	const Vector x = project(throttle, orient.get_i());
	const Vector y = project(throttle, orient.get_j());
	Vector z = project(throttle, orient.get_k());
	const float angle_k = acosf(clamped_dot(target.get_k(), orient.get_k()));
	const float angle_j = acosf(clamped_dot(target.get_j(), orient.get_j()));

	// The turn slows down within the angle the ship needs to stop turning.
	float max_throttle = 1.0f;
	Vector spin = transpose_mul(orient, obj->get_angular_velocity());
	spin.z = 0.0f;
	float speed = spin.magnitude();
	if (speed < 0.01f)
	{
		speed = 0.0f;
	}
	const float t = get_time_to_accelerate_angularly(obj, 0.0f, 0.0f, speed, angle);
	float stop = get_angular_distance_travelled(obj, 0.0f, 0.0f, speed, t) * 0.98f;
	if (stop < 0.001f)
	{
		stop = 0.001f;
	}
	if (angle_k < stop)
	{
		max_throttle = angle == 0.0f ? 0.0f : obj->get_projected_axis_throttle_XY(angle);
	}

	float scale = angle_k < limit ? angle_k / limit : 1.0f;

	// No more than 0.4 above the throttle the ship turns with now.
	Vector current(0.0f, 0.0f, 0.0f);
	obj->get_axis_throttle(current);
	const float want = (x + y).magnitude();
	const float length = (project(current, orient.get_i()) + project(current, orient.get_j())).magnitude();
	if (want + 0.4f > length && scale > length + 0.4f)
	{
		scale = length + 0.4f;
	}
	if (scale > max_throttle)
	{
		scale = max_throttle;
	}

	float roll_scale = 1.0f;
	if (roll)
	{
		if (z.magnitude_squared() > 0.01f)
		{
			z = normalized(z);
		}
		if (angle_j < PI / 8)
		{
			const float f = angle_j * (8.0f / PI);
			roll_scale = f * f * 0.5f;
		}
		else
		{
			roll_scale = angle_j < PI * 0.5f ? 0.5f : 1.0f;
		}
	}
	return (x + y) * scale + z * roll_scale;
}

bool TurnHelper::is_aligned(const Vector& dir, Matrix* out, float cosine, const Vector* up)
{
	if (dir.magnitude_squared() < 0.00001f)
	{
		return false;
	}
	const Vector k = normalized(-dir);
	const Vector u = up ? *up : Vector(0.0f, 1.0f, 0.0f);
	if (out && fabsf(clamped_dot(k, u)) < cosine)
	{
		const Vector i = normalized(cross_product(u, k));
		out->set_i(i);
		out->set_j(cross_product(k, i));
		out->set_k(k);
		return true;
	}
	return false;
}

Matrix TurnHelper::get_level_orientation(const Matrix& orient, const Vector& dir, const Vector& up)
{
	Matrix level;
	if (is_aligned(dir, &level, 0.999f, &up))
	{
		const Vector j = level.get_j();
		return get_orientation(orient, dir, &j);
	}
	return get_orientation(orient, dir, nullptr);
}

// For the ships that fly level with 'up': 'target' turned into the level
// orientation, the roll that keeps the ship level added to throttle's z
// ('throttle' a turn axis in world space; with 'check' only while the ship
// is not yet aligned with target). True when it rolled.
bool TurnHelper::add_roll(ShipInfo* info, const Vector& up, Matrix& target, Vector& throttle, bool check)
{
	if (!(info->get_type() & 0x30000))
	{
		return false;
	}

	Vector turn;
	if (check)
	{
		if (dot_product(info->get_orientation().get_k(), target.get_k()) >= 0.98f)
		{
			return false;
		}
		turn = transpose_mul(info->get_orientation(), throttle);
	}
	else
	{
		turn = throttle;
	}

	bool rolled = false;
	Matrix orient = target;
	const Matrix& ship = info->get_orientation();
	const float c = fabsf(dot_product(ship.get_k(), up));
	const float upright = dot_product(ship.get_j(), up);
	if (!(c > 0.999f || (upright < 0.0f && !info->is_player())))
	{
		rolled = true;

		// The roll the turn asks for: its part across the level orientation.
		float side = turn.y;
		float roll = 0.0f;
		Matrix level;
		if (is_aligned(-ship.get_k(), &level, LEVEL_COSINE, &up))
		{
			const Vector i = transpose_mul(ship, level.get_i());
			const float along = -clamped_dot(i, normalized(Vector(-turn.y, turn.x, 0.0f)));
			roll = std::clamp(along * turn.magnitude(), -1.0f, 1.0f);
		}

		// The bank angle for it, by the throttle.
		float bank = 0.0f;
		const float amount = fabsf(roll);
		if (amount > 0.01f)
		{
			float t = 0.0f;
			info->ship->get_throttle(t);
			t = (std::max)(fabsf(t), 0.4f);
			bank = info->ship->get_max_bank_angle() * t * amount;
			if (roll < 0.0f)
			{
				bank = -bank;
			}
		}
		const float cosine = cosf(fabsf(bank));

		if (fabsf(dot_product(ship.get_k(), up)) < 0.9999f && amount > 0.01f)
		{
			// The level orientation banked, and how far the ship's i is from
			// it.
			const Vector side_i = normalized(cross_product(up, ship.get_k()));
			const float d = clamped_dot(normalized(side_i), ship.get_i());
			orient.set_i(side_i);
			orient.set_j(normalized(cross_product(ship.get_k(), side_i)));
			orient.set_k(ship.get_k());
			roll_orientation(orient, bank);
			const float error = acosf(clamped_dot(orient.get_i(), ship.get_i()));

			float f = 0.0f;
			if (fabsf(dot_product(ship.get_j(), up)) < 0.9999f)
			{
				f = dot_product(cross_product(ship.get_j(), up), ship.get_k());
			}

			bool flip = false;
			if (f > 0.0f && roll > 0.0f)
			{
				flip = true;
				side = 1.0f;
			}
			else if (f < 0.0f && roll < 0.0f)
			{
				flip = true;
				side = -1.0f;
			}
			else if (d > cosine)
			{
				flip = true;
			}
			else
			{
				side = f > 0.0f ? -1.0f : 1.0f;
			}

			const float speed = info->ship->get_angular_speed_Z(1.0f);
			const float range = info->ship->get_angular_distance_travelled(0.0f, speed, COAST_TIME);
			const float z = get_roll_ratio(error, range) * side;
			turn.z = flip ? z : -z;
		}
		else
		{
			turn.z = -dot_product(ship.get_i(), up);
			is_aligned(-ship.get_k(), &orient, LEVEL_COSINE, &up);
		}
	}

	const Vector orient_j = orient.get_j();
	target = get_orientation(info->get_orientation(), -target.get_k(), &orient_j);
	throttle = rotate(info->get_orientation(), turn.x, turn.y, turn.z);
	return rolled;
}

// Two capital ships by their spheres, the others by the boxes.
bool TurnHelper::is_within(ShipInfo* info, ShipInfo* other, float distance)
{
	float d;
	if ((info->get_type() & 0x30000) && (other->get_type() & 0x30000))
	{
		d = get_surface_distance(info, other->get_center(), other->get_radius());
	}
	else
	{
		d = get_box_distance(info, other->get_ship());
	}
	return d <= distance;
}

bool TurnHelper::is_reachable(ShipInfo* info, const IObjRW* obj, float range)
{
	return get_distance(info, obj) <= range;
}

// From info's surface (towards obj) to where that ray enters obj's box; when
// it misses the box, the distance between the two centers.
float TurnHelper::get_box_distance(ShipInfo* info, const IObjRW* obj)
{
	info->update_box();
	const Transform& xform = info->get_transform();
	Vector dir = obj->get_position() - xform.translation;
	dir.normalize();
	const Vector from = xform.translation + dir * info->get_radius();
	Vector lo, hi;
	obj->get_archetype_extents(lo, hi);
	BoxExtents extents;
	extents.x0 = lo.x;
	extents.y0 = lo.y;
	extents.z0 = lo.z;
	extents.x1 = hi.x;
	extents.y1 = hi.y;
	extents.z1 = hi.z;
	Vector hit;
	bool inside = false;
	if (intersect_box(from, dir, obj->get_transform(), extents, hit, &inside) != 1)
	{
		float radius;
		Vector center;
		obj->get_physical_radius(radius, center);
		return fast_length(center - xform.translation);
	}
	if (inside)
	{
		return 0.0f;
	}
	return fast_length(hit - from);
}

void TurnHelper::get_box_corners(const Transform& xform, const Vector& lo, const Vector& hi, Vector* corners)
{
	corners[0] = xform.rotate_translate(Vector(lo.x, lo.y, lo.z));
	corners[1] = xform.rotate_translate(Vector(lo.x, lo.y, hi.z));
	corners[2] = xform.rotate_translate(Vector(lo.x, hi.y, lo.z));
	corners[3] = xform.rotate_translate(Vector(lo.x, hi.y, hi.z));
	corners[4] = xform.rotate_translate(Vector(hi.x, lo.y, lo.z));
	corners[5] = xform.rotate_translate(Vector(hi.x, lo.y, hi.z));
	corners[6] = xform.rotate_translate(Vector(hi.x, hi.y, lo.z));
	corners[7] = xform.rotate_translate(Vector(hi.x, hi.y, hi.z));
}

// Two capital ships, or an object of the types 0x207, by their spheres; the
// others by the box.
float TurnHelper::get_distance(ShipInfo* info, const IObjRW* obj)
{
	unsigned int type = 0;
	obj->get_type(type);
	if (((info->get_type() & 0x30000) && (type & 0x30000)) || (type & 0x207))
	{
		float radius;
		Vector center;
		obj->get_physical_radius(radius, center);
		return get_surface_distance(info, center, radius);
	}
	return get_box_distance(info, obj);
}

float TurnHelper::get_distance(ShipInfo* info, ShipInfo* other)
{
	if ((info->get_type() & 0x30000) && (other->get_type() & 0x30000))
	{
		return get_surface_distance(info, other->get_center(), other->get_radius());
	}
	return get_box_distance(info, other->get_ship());
}

float TurnHelper::get_clearance(ShipInfo* info, const Vector& pos)
{
	return (info->get_center() - pos).magnitude() - info->get_radius();
}

float TurnHelper::get_distance(const Vector& a, const Vector& b)
{
	return (a - b).magnitude();
}

bool TurnHelper::is_closing(ShipInfo* info, ShipInfo* other, float cosine)
{
	const float heading = dot_product(info->get_heading(), other->get_heading());
	const Vector to = normalized(info->get_center() - other->get_center());
	return heading > 0.0f && clamped_dot(to, other->get_heading()) < cosine;
}

bool TurnHelper::is_facing(ShipInfo* info, const IObjRW* obj, float cosine)
{
	const float heading = dot_product(info->get_heading(), get_heading(obj));
	const Vector to = normalized(info->get_center() - get_center(obj));
	return heading > 0.0f && clamped_dot(to, get_heading(obj)) < cosine;
}

bool TurnHelper::is_clear(const Vector& pos, const IObjRW* obj, float cosine)
{
	const Vector dir = normalized(pos - get_center(obj));
	return clamped_dot(dir, get_heading(obj)) < cosine;
}

// Away from obj's center, mostly sideways for a flat object and mostly
// level for a tall one; (1, 0, 0) when the centers coincide.
Vector TurnHelper::get_away_direction(ShipInfo* info, const IObjRW* obj)
{
	Vector result(0.0f, 0.0f, 0.0f);
	if (!obj)
	{
		return result;
	}
	float radius;
	Vector center;
	obj->get_physical_radius(radius, center);
	Vector dir = info->ship->get_transform().inverse_rotate_translate(center);
	const float d2 = dir.magnitude_squared();
	if (fast_inv_sqrt(d2) * d2 < 0.00001f)
	{
		return Vector(1.0f, 0.0f, 0.0f);
	}
	Vector lo, hi;
	obj->get_archetype_extents(lo, hi);
	const float width = ((hi.x - lo.x) + (hi.z - lo.z)) * 0.5f;
	const float height = hi.y - lo.y;
	if (width / height > 2.0f)
	{
		dir.x *= 0.3f;
		dir.normalize();
	}
	if (height / width > 2.0f)
	{
		dir.y *= 0.3f;
		dir.normalize();
	}
	result.set(-dir.x, -dir.y, 0.0f);
	result.normalize();
	return info->ship->get_transform().rotate(result);
}

float TurnHelper::get_time_to_accelerate(const IObjRW* obj, float throttle, float speed, float max_speed, int thrust_type)
{
	if (!obj)
	{
		return 0.0f;
	}
	if (speed < 0.0f)
	{
		speed = 0.0f;
	}
	if (max_speed < 0.0f)
	{
		max_speed = 0.0f;
	}
	if (speed == 0.0f && throttle == 0.0f)
	{
		return 0.0f;
	}
	if (speed < 0.001f)
	{
		speed = 0.0f;
	}
	return obj->get_time_to_accelerate(throttle, speed, max_speed, static_cast<IObject::ThrustEquipType>(thrust_type));
}

float TurnHelper::get_distance_travelled(const IObjRW* obj, float throttle, float speed, float time, int thrust_type)
{
	if (!obj || time < 0.0f)
	{
		return 0.0f;
	}
	if (speed < 0.001f)
	{
		speed = 0.0f;
	}
	return obj->get_distance_travelled(throttle, speed, time, static_cast<IObject::ThrustEquipType>(thrust_type));
}

float TurnHelper::get_angular_distance_travelled(const IObjRW* obj, float a, float b, float speed, float time)
{
	if (!obj || time <= 0.0f)
	{
		return 0.0f;
	}
	if (speed < 0.001f)
	{
		speed = 0.0f;
	}
	return obj->get_angular_distance_travelled(a, b, speed, time);
}

float TurnHelper::get_acceleration_distance(const IObjRW* obj, float speed, int thrust_type)
{
	if (!obj)
	{
		return 0.0f;
	}
	const IObject::ThrustEquipType thrust = static_cast<IObject::ThrustEquipType>(thrust_type);
	const float max_speed = (std::max)(obj->get_speed(1.0f, thrust) - 1.0f, 0.0f);
	if (max_speed < speed)
	{
		return 0.0f;
	}
	if (speed < 0.001f)
	{
		speed = 0.0f;
	}
	const float time = get_time_to_accelerate(obj, 1.0f, speed, max_speed, thrust_type);
	return obj->get_distance_travelled(1.0f, speed, time, thrust);
}

float TurnHelper::get_stop_distance(const IObjRW* obj, float speed)
{
	if (!obj || speed < 0.001f)
	{
		return 0.0f;
	}
	return obj->get_distance_travelled(0.0f, speed, COAST_TIME, IObject::ThrustEquipType_Normal);
}

float TurnHelper::get_speed(const IObjRW* obj, float throttle, int thrust_type)
{
	if (!obj)
	{
		return 0.0f;
	}
	return obj->get_speed(throttle, static_cast<IObject::ThrustEquipType>(thrust_type));
}

float TurnHelper::get_turn_speed(const IObjRW* obj, float a, float b)
{
	if (!obj)
	{
		return 0.0f;
	}
	return obj->get_angular_speed_XY(a, b);
}

float TurnHelper::get_turn_speed_z(const IObjRW* obj, float throttle, float)
{
	if (!obj)
	{
		return 0.0f;
	}
	return obj->get_angular_speed_Z(throttle);
}

float TurnHelper::get_projected_throttle(const IObjRW* obj, float speed, int thrust_type)
{
	if (!obj)
	{
		return 0.0f;
	}
	return obj->get_projected_throttle(speed, static_cast<IObject::ThrustEquipType>(thrust_type));
}

float TurnHelper::get_projected_turn_throttle(const IObjRW* obj, float speed)
{
	if (!obj)
	{
		return 0.0f;
	}
	return obj->get_projected_axis_throttle_XY(speed);
}

float TurnHelper::get_coast_speed(const IObjRW* obj, float distance)
{
	if (!obj || distance == 0.0f)
	{
		return 0.0f;
	}
	return obj->get_initial_speed_to_coast_distance(distance, true);
}

// The throttle that keeps obj from overshooting pos inside its turning
// circles (radius speed / turn_speed on both sides of the ship); 1 when pos
// is outside them. A zero turn speed or speed takes the ship's own.
float TurnHelper::get_approach_throttle(const IObjRW* obj, const Vector& pos, float turn_speed, float speed)
{
	float result = 1.0f;
	float radius = 0.0f;
	Vector center;
	obj->get_physical_radius(radius, center);
	Transform xform = obj->get_transform();
	xform.set_position(center);
	Vector d = pos - xform.get_position();
	const float distance = fast_length(d);
	const float range = (std::max)(radius * 5.0f, 100.0f);
	if (distance > 0.01f && distance < range)
	{
		d.normalize();
		if (turn_speed == 0.0f)
		{
			turn_speed = obj->get_angular_speed_XY(0.0f, 1.0f);
		}
		if (speed == 0.0f)
		{
			speed = obj->get_speed(1.0f, IObject::ThrustEquipType_Normal);
		}
		const float circle = speed / turn_speed;
		if (circle > 0.01f)
		{
			const Vector right = xform.rotate_translate(Vector(circle, 0.0f, 0.0f));
			const Vector left = xform.rotate_translate(Vector(-circle, 0.0f, 0.0f));
			const float inner = (std::min)(fast_length(pos - right), fast_length(pos - left));
			if (inner < circle)
			{
				const float limit = inner * turn_speed;
				const float f = (std::max)(dot_product(-xform.get_k(), d), 0.0f);
				result = f * f * limit / speed;
			}
		}
	}
	return result;
}

float TurnHelper::get_radius(const IObjRW* obj)
{
	float radius = 1.0f;
	Vector center;
	obj->get_physical_radius(radius, center);
	float range = 0.0f;
	obj->get_atmosphere_range(range);
	return (std::max)(range, radius);
}

float TurnHelper::get_radius(ShipInfo* info)
{
	const float radius = info->get_radius();
	float range = 0.0f;
	info->ship->get_atmosphere_range(range);
	return (std::max)(range, radius);
}

Vector TurnHelper::get_center(const IObjRW* obj)
{
	if (obj)
	{
		float radius;
		Vector center;
		if (obj->get_physical_radius(radius, center) == 0)
		{
			return center;
		}
	}
	return Vector(0.0f, 0.0f, 0.0f);
}

Vector TurnHelper::get_heading(const IObjRW* obj)
{
	if (obj)
	{
		return -obj->get_orientation().get_k();
	}
	return Vector(0.0f, 0.0f, 0.0f);
}

float TurnHelper::get_current_speed(const IObjRW* obj)
{
	if (obj)
	{
		return obj->get_velocity().magnitude();
	}
	return 0.0f;
}

const Matrix& TurnHelper::get_orientation(const IObjRW* obj)
{
	return obj->get_orientation();
}

unsigned int TurnHelper::get_dock_flags(const IObjRW* obj)
{
	unsigned int type;
	if (obj && obj->get_type(type) == 0)
	{
		return type;
	}
	return 0;
}
