#include <math.h>
#include <stdlib.h>
#include <string.h>

#include <algorithm>
#include <iterator>
#include <list>
#include <map>
#include <string>
#include <vector>

#include <DALib/DALib.h>
#include <EngBase/IEngine.h>
#include <ReadFile/FileSys.h>
#include <x86math/3dMath.h>

#include "Archetype.h"
#include "CacheString.h"
#include "CmnAsteroid.h"
#include "CommReferrable.h"
#include "Common.h"
#include "CommonInternal.h"
#include "Geometry.h"
#include "ID_String.h"
#include "INI_Reader.h"
#include "ISpatialPartition.h"
#include "Reputation.h"
#include "StaticVibes.h"
#include "Universe.h"
#include "weighted_vector.h"

/*
 * Systems.cpp
 *
 * The universe: universe.ini's star systems and bases, and the zones of the
 * system files. Common.dll implements the universe's interfaces with SYSTEM,
 * BASE and ZONE; the geometry of the zone shapes, the culling of zones
 * against spheres and view frustums and the exported Universe:: functions
 * are here too.
 *
 * A zone's frame is its transform; a cylinder and a ring stand along the
 * frame's y axis. The sizes: a sphere's radius in x; an ellipsoid's radii;
 * a box's edge lengths; a cylinder's radius and height in x and y; a ring's
 * outer and inner radius and height in x, y and z.
 */

namespace
{
	// The zone property flags this file sets or tests.
	const unsigned long ZONE_DENSITY = 0x7FC0;			// the "density" flags (asteroids, nebulae ...)
	const unsigned long ZONE_FOG = 0x18000;				// one of these two: the zone has fog
	const unsigned long ZONE_DAMAGE = 0x40000;
	const unsigned long ZONE_DRAG = 0x80000;
	const unsigned long ZONE_INTERFERENCE = 0x100000;
	const unsigned long ZONE_SPACEDUST = 0x200000;
	const unsigned long ZONE_MUSIC = 0x400000;

	// The archetype types of the objects that connect systems.
	const unsigned int TYPE_JUMP_GATE = 0x40;
	const unsigned int TYPE_AIRLOCK_GATE = 0x400;
	const unsigned int TYPE_JUMP_HOLE = 0x800;

	// The bits of an id that hold the number (an id without them is none).
	const unsigned int ID_MASK = 0x3FFFFFFF;

	const float EPSILON = 0.0001f;
	const float FAR_AWAY = 1e10f;

	// How finely FrustumCull follows the curve of an ellipsoid past a side of
	// the frustum.
	const int EDGE_STEPS = 5;

	const char* const ZONE_UNSUPPORTED = "PCI - zone type not supported!\n";

	//-------------------------------------------------------------------------
	// The geometry of the zone shapes
	//-------------------------------------------------------------------------

	// A segment from start to end.
	struct Segment
	{
		Segment(const Vector& segmentStart, const Vector& segmentEnd) : start(segmentStart), end(segmentEnd)
		{
		}

		Vector start;
		Vector end;
	};

	// The shapes in the zone's frame.
	struct Ellipsoid
	{
		Transform xform;
		Vector radii;
	};

	struct Box
	{
		Transform xform;
		Vector size;						// the edge lengths
	};

	struct Cylinder
	{
		Transform xform;
		float radius;
		float height;
	};

	struct Ring
	{
		Transform xform;
		float outer;
		float inner;
		float height;
	};

	// A box by its half edge lengths, for distances.
	struct OrientedBox
	{
		OrientedBox(const Transform& boxTransform, const Vector& boxExtent) : xform(boxTransform), extent(boxExtent)
		{
		}

		// The point of the box closest to a point in the box's frame: on the
		// surface, also for a point inside (then the closest face's). True
		// when the point is outside.
		bool ClosestPoint(const Vector& point, Vector& closest) const
		{
			bool outside = false;

			const float dx = fabsf(point.x) - extent.x;
			if (dx >= 0.0f)
			{
				closest.x = static_cast<float>(_copysign(extent.x, point.x));
				outside = true;
			}
			else
			{
				closest.x = point.x;
			}

			const float dy = fabsf(point.y) - extent.y;
			if (dy >= 0.0f)
			{
				closest.y = static_cast<float>(_copysign(extent.y, point.y));
				outside = true;
			}
			else
			{
				closest.y = point.y;
			}

			const float dz = fabsf(point.z) - extent.z;
			if (dz >= 0.0f)
			{
				closest.z = static_cast<float>(_copysign(extent.z, point.z));
				outside = true;
			}
			else
			{
				closest.z = point.z;
			}

			if (!outside)
			{
				if (dx >= dy)
				{
					if (dx >= dz)
					{
						closest.x = static_cast<float>(_copysign(extent.x, point.x));
					}
					else
					{
						closest.z = static_cast<float>(_copysign(extent.z, point.z));
					}
				}
				else if (dy >= dz)
				{
					closest.y = static_cast<float>(_copysign(extent.y, point.y));
				}
				else
				{
					closest.z = static_cast<float>(_copysign(extent.z, point.z));
				}
			}
			return outside;
		}

		// The closest point of the surface, in the world.
		Vector GetClosestPoint(const Vector& point) const
		{
			const Vector local = (point - xform.get_position()) * xform.get_orientation();
			Vector closest;
			ClosestPoint(local, closest);
			return xform * closest;
		}

		// The squared distance from the surface; negative inside.
		float GetDistanceSquared(const Vector& point) const
		{
			const Vector local = (point - xform.get_position()) * xform.get_orientation();
			Vector closest;
			const bool outside = ClosestPoint(local, closest);
			const float distance = (local - closest).magnitude_squared();
			return outside ? distance : -distance;
		}

		Transform xform;
		Vector extent;
	};

	// An ellipsoid with its orientation scaled by the squared radii, for
	// distances and plane tests.
	struct ScaledEllipsoid
	{
		ScaledEllipsoid(const Transform& ellipsoidTransform, const Vector& ellipsoidRadii) : xform(ellipsoidTransform)
		{
			SetRadii(ellipsoidRadii);
		}

		void SetRadii(const Vector& ellipsoidRadii)
		{
			scaled = xform.get_orientation();
			radii = ellipsoidRadii;
			const float scales[3] = { radii.x * radii.x, radii.y * radii.y, radii.z * radii.z };
			for (int column = 0; column < 3; column++)
			{
				for (int row = 0; row < 3; row++)
				{
					scaled.d[row][column] *= scales[column];
				}
			}
		}

		float GetMinRadius() const
		{
			if (radii.x < radii.y)
			{
				return radii.x < radii.z ? radii.x : radii.z;
			}
			return radii.y < radii.z ? radii.y : radii.z;
		}

		// The distance from the centre to the surface along a unit direction
		// in the ellipsoid's frame.
		float GetRadius(const Vector& direction) const
		{
			const double x2 = radii.x * radii.x;
			const double y2 = radii.y * radii.y;
			const double z2 = radii.z * radii.z;
			const double a = direction.x * direction.x * z2 * y2;
			const double b = direction.z * direction.z * y2 * x2;
			const double c = direction.y * direction.y * z2 * x2;
			const double denominator = a + b + c;
			const double numerator = denominator * (x2 * (y2 * z2));
			if (numerator > 0.0001)
			{
				return static_cast<float>(sqrt(numerator) / denominator);
			}
			return 0.0f;
		}

		// The distance of a point from the surface; negative inside.
		float GetDistance(const Vector& point) const
		{
			Vector offset = point - xform.get_position();
			const float distance = offset.magnitude();
			if (distance < 0.0001)
			{
				return -GetMinRadius();
			}
			offset *= static_cast<float>(1.0 / distance);
			offset = offset * xform.get_orientation();
			return distance - GetRadius(offset);
		}

		// Where the ellipsoid is: 1 in front of the plane, 2 behind it, 0 when
		// it cuts it.
		int Classify(const Geometry::Plane& plane) const
		{
			const Vector reach = scaled.get_transpose() * plane.normal;
			const float distance = dot_product(xform.get_position(), plane.normal) - plane.offset;
			if (distance * distance >= dot_product(reach, plane.normal))
			{
				return distance < 0.0f ? 2 : 1;
			}
			return 0;
		}

		Transform xform;
		Vector radii;
		Matrix scaled;
	};

	// Where the segment enters the sphere; false when it misses it.
	bool Intersect(const Geometry::Sphere& sphere, const Segment& segment, Vector& point)
	{
		const Vector direction = segment.end - segment.start;
		const Vector relative = segment.start - sphere.center;
		const float a = direction.magnitude_squared();
		const float b = dot_product(relative, direction);
		const float discriminant = b * b - (relative.magnitude_squared() - sphere.radius * sphere.radius) * a;
		if (discriminant > 0.0)
		{
			const float root = sqrtf(discriminant);
			const float inverse = static_cast<float>(1.0 / a);
			const float t0 = (-b - root) * inverse;
			const float t1 = (root - b) * inverse;
			if (t0 > 1.0 || t1 < 0.0)
			{
				return false;
			}
			point = segment.start + direction * (t0 >= 0.0f ? t0 : t1);
			return true;
		}
		if (discriminant == 0.0)
		{
			const float t = -(b / a);
			if (t >= 0.0 && t <= 1.0)
			{
				point = segment.start + direction * t;
				return true;
			}
		}
		return false;
	}

	// The ellipsoid scaled to the unit sphere in its frame.
	bool Intersect(const Ellipsoid& ellipsoid, const Segment& segment, Vector& point)
	{
		const Vector start = (segment.start - ellipsoid.xform.get_position()) * ellipsoid.xform.get_orientation();
		const Vector end = (segment.end - ellipsoid.xform.get_position()) * ellipsoid.xform.get_orientation();
		const Vector& radii = ellipsoid.radii;
		const Segment unitSegment(Vector(start.x * (1.0f / radii.x), start.y * (1.0f / radii.y), start.z * (1.0f / radii.z)),
			Vector(end.x * (1.0f / radii.x), end.y * (1.0f / radii.y), end.z * (1.0f / radii.z)));

		if (!Intersect(Geometry::Sphere(Vector(0.0f, 0.0f, 0.0f), 1.0f), unitSegment, point))
		{
			return false;
		}
		point = Vector(point.x * radii.x, point.y * radii.y, point.z * radii.z);
		point = ellipsoid.xform.get_orientation() * point;
		point = ellipsoid.xform.get_position() + point;
		return true;
	}

	// Where the segment (start + t * (end - start), in the shape's frame)
	// meets the side of a cylinder of this radius around the y axis, cut at
	// half its height: the nearer of the two roots that lies on the segment
	// and within the height, if it is before 'nearest'.
	void IntersectCylinderSide(const Vector& start, const Vector& end, float radius, float half, float& nearest)
	{
		const float dx = end.x - start.x;
		const float dz = end.z - start.z;
		const float a = dz * dz + dx * dx;
		const float b = (start.z * dz + start.x * dx) * 2.0f;
		const float discriminant = b * b - (start.z * start.z + start.x * start.x - radius * radius) * a * 4.0f;
		const float dy = end.y - start.y;
		if (discriminant > 0.0f)
		{
			const float root = sqrtf(discriminant);
			const float t0 = (-b - root) / (a + a);
			const float t1 = (root - b) / (a + a);
			if (t0 >= 0.0 && t0 <= nearest && fabs(dy * t0 + start.y) <= half)
			{
				nearest = t1 >= 0.0 && t1 <= t0 && fabs(t1 * dy + start.y) <= half ? t1 : t0;
			}
			else if (t1 >= 0.0 && t1 <= nearest && fabs(dy * t1 + start.y) <= half)
			{
				nearest = t1;
			}
		}
		else if (discriminant == 0.0f)
		{
			const float t = -b / (a + a);
			if (t >= 0.0 && t <= nearest && fabs(dy * t + start.y) <= half)
			{
				nearest = t;
			}
		}
	}

	// Where the segment meets the cap of a cylinder or ring at height
	// 'capY' (the cap holds the points whose squared distance from the y axis
	// is between 'inner2' and 'outer2'), if it is before 'nearest'.
	void IntersectCap(const Vector& start, const Vector& end, const Vector& direction, float capY, float outer2,
		float inner2, float& nearest)
	{
		const float d = capY - start.y;
		if (!((direction.y > 0.0f && d > 0.0f) || (direction.y < 0.0f && d < 0.0f)))
		{
			return;
		}
		const float t = d / direction.y;
		if (t > 0.0f && t < nearest)
		{
			const Vector p = start + t * (end - start);
			const float r2 = p.x * p.x + p.z * p.z;
			if (r2 < outer2 && r2 > inner2)
			{
				nearest = t;
			}
		}
	}

	// The side of the cylinder, then its two caps.
	bool Intersect(const Cylinder& cylinder, const Segment& segment, Vector& point)
	{
		const Vector start = (segment.start - cylinder.xform.get_position()) * cylinder.xform.get_orientation();
		const Vector end = (segment.end - cylinder.xform.get_position()) * cylinder.xform.get_orientation();
		const float half = static_cast<float>(cylinder.height * 0.5);
		float nearest = 2.0f;

		IntersectCylinderSide(start, end, cylinder.radius, half, nearest);

		const Vector direction = (segment.end - segment.start) * cylinder.xform.get_orientation();
		const float radius2 = cylinder.radius * cylinder.radius;
		// (A point on the axis counts as inside the cap.)
		IntersectCap(start, end, direction, -half, radius2, -1.0f, nearest);
		IntersectCap(start, end, direction, half, radius2, -1.0f, nearest);

		if (nearest >= 0.0f && nearest <= 1.0)
		{
			point = segment.start + nearest * (segment.end - segment.start);
			return true;
		}
		return false;
	}

	// The outer side, the inner side, then the two caps.
	bool Intersect(const Ring& ring, const Segment& segment, Vector& point)
	{
		const Vector start = (segment.start - ring.xform.get_position()) * ring.xform.get_orientation();
		const Vector end = (segment.end - ring.xform.get_position()) * ring.xform.get_orientation();
		const float half = static_cast<float>(ring.height * 0.5);
		float nearest = 2.0f;

		IntersectCylinderSide(start, end, ring.outer, half, nearest);
		IntersectCylinderSide(start, end, ring.inner, half, nearest);

		const Vector direction = (segment.end - segment.start) * ring.xform.get_orientation();
		const float outer2 = ring.outer * ring.outer;
		const float inner2 = ring.inner * ring.inner;
		IntersectCap(start, end, direction, -half, outer2, inner2, nearest);
		IntersectCap(start, end, direction, half, outer2, inner2, nearest);

		if (nearest >= 0.0f && nearest <= 1.0)
		{
			point = segment.start + (segment.end - segment.start) * nearest;
			return true;
		}
		return false;
	}

	// Where the segment meets the face of a box that is perpendicular to an
	// axis (the near face as seen along the segment's direction), if it is
	// before 'nearest'. 'axis' picks the coordinate; the two others are tested
	// against their half sizes.
	void IntersectBoxFace(const Vector& start, const Vector& end, const Vector& direction, const float half[3], int axis,
		float& nearest)
	{
		const float* const s = &start.x;
		const float* const dir = &direction.x;
		float d;
		if (dir[axis] > 0.0f)
		{
			d = -half[axis] - s[axis];
			if (!(d > 0.0f))
			{
				return;
			}
		}
		else if (dir[axis] < 0.0f)
		{
			d = half[axis] - s[axis];
			if (!(d < 0.0f))
			{
				return;
			}
		}
		else
		{
			return;
		}

		const float t = d / dir[axis];
		if (t < nearest)
		{
			const Vector hit = start + (end - start) * t;
			const float* const h = &hit.x;
			const int u = (axis + 1) % 3;
			const int v = (axis + 2) % 3;
			if (fabs(h[u]) < half[u] && fabs(h[v]) < half[v])
			{
				nearest = t;
			}
		}
	}

	bool Intersect(const Box& box, const Segment& segment, Vector& point)
	{
		const Vector start = (segment.start - box.xform.translation) * box.xform.get_orientation();
		const Vector end = (segment.end - box.xform.get_position()) * box.xform.get_orientation();
		const float half[3] = { static_cast<float>(box.size.x * 0.5), static_cast<float>(box.size.y * 0.5),
			static_cast<float>(box.size.z * 0.5) };
		if (fabs(start.x) < half[0] && fabs(start.y) < half[1] && fabs(start.z) < half[2])
		{
			point = segment.start;
			return true;
		}

		const Vector direction = (segment.end - segment.start) * box.xform.get_orientation();
		float nearest = 2.0f;
		for (int axis = 0; axis < 3; axis++)
		{
			IntersectBoxFace(start, end, direction, half, axis, nearest);
		}

		if (nearest <= 1.0)
		{
			point = segment.start + (segment.end - segment.start) * nearest;
			return true;
		}
		return false;
	}

	// The length of the diagonal of a box.
	float Diagonal(float x, float y, float z)
	{
		return sqrtf(x * x + y * y + z * z);
	}

	// The radius of the sphere around a cylinder.
	float CylinderBoundingRadius(double radius, double height)
	{
		return static_cast<float>(sqrt(radius * radius + height * height * 0.25));
	}

	// Normalises a vector; false (and the vector unchanged) when it is too
	// short.
	bool Normalize(Vector& v)
	{
		const float length = v.magnitude();
		if (length < EPSILON)
		{
			return false;
		}
		v *= static_cast<float>(1.0 / length);
		return true;
	}

	// A vector turned about a unit axis by an angle.
	Vector Rotate(const Vector& v, const Vector& axis, float angle)
	{
		const Quaternion q(axis, angle);
		return (q.s * q.s * 2.0f - 1.0f) * v + (dot_product(q.v, v) * 2.0f) * q.v - (q.s * 2.0f) * cross_product(v, q.v);
	}

	bool FrustumCullSphere(const Geometry::Frustum& frustum, const Geometry::Sphere& sphere)
	{
		for (int side = 0; side < 6; side++)
		{
			if (frustum.get_plane(side).classify(sphere.center, sphere.radius) == 2)
			{
				return true;
			}
		}
		return false;
	}

	// Whether an ellipsoid is outside the frustum. Past the frustum's corner
	// edges the side planes alone do not tell, so planes turned about the far
	// edges of the sides the ellipsoid cuts are tried as well.
	bool FrustumCullEllipsoid(const Geometry::Frustum& frustum, const ScaledEllipsoid& ellipsoid)
	{
		int sides[6];
		for (int side = 0; side < 6; side++)
		{
			sides[side] = ellipsoid.Classify(frustum.get_plane(side));
			if (sides[side] == 2)
			{
				return true;
			}
		}
		if (sides[1] != 0)
		{
			return false;
		}

		// The side planes that cut the ellipsoid: bit 0 side 2 ... bit 3 side 5.
		const int cut = (sides[2] == 0) + ((sides[3] == 0) + ((sides[4] == 0) + (sides[5] == 0) * 2) * 2) * 2;
		const float depth = frustum.farDistance;
		const Vector back = -frustum.transform.get_k();
		Geometry::Plane plane;

		if ((cut & 3) == 1 || (cut & 3) == 2)
		{
			const float half = static_cast<float>(tan(frustum.horizontalFov * 0.5) * frustum.farDistance);
			Vector edge = frustum.transform.get_position() + back * depth;
			float angle;
			if ((cut & 1) != 0)
			{
				edge += frustum.transform.get_i() * -half;
				angle = static_cast<float>((frustum.horizontalFov + PI) * -0.5);
			}
			else
			{
				edge += frustum.transform.get_i() * half;
				angle = static_cast<float>((frustum.horizontalFov + PI) * 0.5);
			}
			for (int step = 1; step < EDGE_STEPS; step++)
			{
				const float turn = step * angle / EDGE_STEPS;
				plane.set(edge, Vector(sinf(turn), 0.0f, -cosf(turn)));
				if (ellipsoid.Classify(plane) == 1)
				{
					return true;
				}
			}
		}

		if ((cut & 12) == 4 || (cut & 12) == 8)
		{
			const float half = static_cast<float>(tan(frustum.verticalFov * 0.5) * frustum.farDistance);
			Vector edge = frustum.transform.get_position() + back * depth;
			float angle;
			if ((cut & 4) != 0)
			{
				edge += frustum.transform.get_j() * half;
				angle = static_cast<float>((frustum.verticalFov + PI) * 0.5);
			}
			else
			{
				edge += frustum.transform.get_j() * -half;
				angle = static_cast<float>((frustum.verticalFov + PI) * -0.5);
			}
			for (int step = 1; step < EDGE_STEPS; step++)
			{
				const float turn = step * angle / EDGE_STEPS;
				plane.set(edge, Vector(0.0f, sinf(turn), -cosf(turn)));
				if (ellipsoid.Classify(plane) == 1)
				{
					return true;
				}
			}
		}
		return false;
	}

	//-------------------------------------------------------------------------
	// The universe's objects
	//-------------------------------------------------------------------------

	// A zone of a system file ([Zone]).
	struct ZONE : public Universe::IZone
	{
		ZONE() : size(0.0f, 0.0f, 0.0f), fogColor(1.0f, 1.0f, 1.0f)
		{
			system.id = 0;
		}

		~ZONE()
		{
			if (mesh != -1)
			{
				DALib::Engine->release_archetype(mesh);
				mesh = -1;
			}
			delete lootable;
		}

		void read(INI_Reader& ini);

		virtual float get_immersion(const Vector& position) const override;
		virtual unsigned int get_id() const override;
		virtual unsigned int get_system() const override;
		virtual const Transform& get_transform() const override;
		virtual const Vector& get_position() const override;
		virtual const Matrix& get_orientation() const override;
		virtual ZoneShape get_shape() const override;
		virtual unsigned long get_properties() const override;
		virtual bool has_fog() const override;
		virtual const Vector& get_fog_color() const override;
		virtual Vector get_size() const override;
		virtual ARCHETYPE_INDEX get_mesh() const override;
		virtual float get_radius() const override;
		virtual bool in_zone(const Vector& position, float radius) const override;
		virtual bool in_zone_xz(const Vector& position, float radius) const override;
		virtual float get_distance(const Vector& position) const override;
		virtual float get_edge_distance(const Vector& direction) const override;
		virtual Vector get_edge_point(const Vector& position) const override;
		virtual float classify_point(const Vector& position) const override;
		virtual bool intersect(const Vector& from, const Vector& to, Vector& intersection) const override;
		virtual float get_edge_fraction() const override;
		virtual bool changes_flight() const override;
		virtual float get_drag_modifier() const override;
		virtual float get_damage() const override;
		virtual float get_interference() const override;
		virtual unsigned int get_faction_count() const override;
		virtual bool get_faction(int index, unsigned int& faction, float& weight) const override;
		virtual const weighted_vector<unsigned int>* get_population() const override;
		virtual bool has_path_label() const override;
		virtual ID_String get_music() const override;
		virtual bool get_spacedust(CacheString& spacedust, int& max_particles) const override;
		virtual const CmnAsteroid::LootableZone* get_lootable() const override;
		virtual unsigned char get_visit() const override;
		virtual unsigned int get_name() const override;
		virtual unsigned int get_ids_info() const override;
		virtual void set_lootable(CmnAsteroid::LootableZone* loot) override;
		virtual void set_visit(int visit) override;

		// The ring's cross section towards a point (see the definition).
		float RingEdge(const Vector& local, Vector& circle, Vector& direction, float& distance) const;

		ID_String id;										// nickname / name
		ID_String system;
		Transform xform;									// rotate, pos
		ZoneShape shape = ZS_NONE;
		unsigned long properties = 0;						// property_flags and the flags of the values below
		Vector size;
		ARCHETYPE_INDEX mesh = -1;										// the "mesh" archetype (-1: none)
		float edgeFraction = 0.0f;							// edge_fraction (0 .. 1)
		mutable int changesFlight = -1;						// changes_flight's answer (-1: not known yet)
		float dragModifier = 1.0f;							// drag_modifier (>= 1)
		float damage = 0.0f;
		float interference = 0.0f;
		mutable float boundingRadius = -1.0f;				// get_radius's answer (-1: not known yet)
		ID_String music;
		CacheString spacedust;
		int spacedustMaxParticles = 0;
		Vector fogColor;									// property_fog_color (0 .. 1)
		CmnAsteroid::LootableZone* lootable = nullptr;		// set_lootable's (owned)
		bool pathLabel = false;
		weighted_vector<unsigned int> population;			// faction = group, weight
		unsigned char visit = 0x20;							// visit | 0x20
		unsigned int idsName = 0;
		unsigned int idsInfo = 0;
	};

	// A star system of universe.ini.
	struct SYSTEM : public Universe::ISystem, public CommReferrable
	{
		SYSTEM()
		{
			id.id = 0;
		}

		~SYSTEM()
		{
			if (spatial != nullptr)
			{
				FreeSpatial(spatial);
				spatial = nullptr;
			}
		}

		virtual unsigned int get_id() const override;
		virtual const TString<64>& GetMsgIdPrefix() const override;
		virtual const char* get_nickname() const override;
		virtual unsigned int get_name() const override;
		virtual unsigned int get_ids_info() const override;
		virtual const char* get_file() const override;
		virtual const std::list<Zone>* get_zones() const override;
		virtual ISpatialPartition* get_zone_tree() const override;
		virtual unsigned long get_zone_properties(const Geometry::Sphere& sphere) const override;
		virtual unsigned long get_nested_properties(const Geometry::Sphere& sphere) const override;
		virtual const Universe::IZone* find_zone(const Vector& position) const override;
		virtual const Universe::IZone* find_flight_zone(const Vector& position) const override;
		virtual const Universe::IZone* find_zone_with_properties(const Vector& position, unsigned long zoneProperties) const override;
		virtual int get_connection_count() const override;
		virtual bool get_connection(int index, Connection& connection) const override;
		virtual unsigned int get_object_count() const override;
		virtual bool get_object(int index, Object& object) const override;
		virtual const Vector& get_position() const override;
		virtual unsigned char get_visit() const override;
		virtual void set_visit(unsigned char systemVisit) override;
		virtual float get_nav_map_scale() const override;
		virtual unsigned int get_music() const override;

		// The zones by position, made on the first call.
		ISpatialPartition* MakeZoneTree() const;

		// The smallest zone holding a point among those a query sphere of
		// 'reach' finds and 'accept' takes.
		template <class Accept>
		const Universe::IZone* SmallestZone(const Vector& position, float reach, Accept accept) const;

		ID_String id;
		CacheString nickname;
		std::vector<Connection> connections;				// the jump gates and holes of the system file
		unsigned char visit = 0;
		unsigned int stridName = 0;
		unsigned int idsInfo = 0;
		CacheString file;
		Vector pos;											// pos / real_pos
		std::list<Zone> zones;								// the zones of the system file, where their blocks start
		mutable ISpatialPartition* spatial = nullptr;
		float navMapScale = 1.0f;							// NavMapScale
		unsigned int music = 0;								// the [Music] block's "space"
	};

	// A base of universe.ini.
	struct BASE : public Universe::IBase
	{
		virtual unsigned int get_id() const override;
		virtual const char* get_nickname() const override;
		virtual unsigned int get_name() const override;
		virtual const char* get_file() const override;
		virtual unsigned int get_system() const override;
		virtual const char* get_base_run_by() const override;
		virtual unsigned int get_ship_sml_01() const override;
		virtual unsigned int get_ship_sml_02() const override;
		virtual unsigned int get_ship_sml_03() const override;
		virtual unsigned int get_ship_mdm_01() const override;
		virtual unsigned int get_ship_mdm_02() const override;
		virtual unsigned int get_ship_mdm_03() const override;
		virtual unsigned int get_ship_lrg_01() const override;
		virtual unsigned int get_ship_lrg_02() const override;
		virtual unsigned int get_ship_lrg_03() const override;
		virtual unsigned int get_terrain_tiny() const override;
		virtual unsigned int get_terrain_sml() const override;
		virtual unsigned int get_terrain_mdm() const override;
		virtual unsigned int get_terrain_lrg() const override;
		virtual unsigned int get_terrain_dyna_01() const override;
		virtual unsigned int get_terrain_dyna_02() const override;
		virtual bool is_autosave_forbidden() const override;
		virtual void set_system(unsigned int systemID) override;
		virtual unsigned int get_space_object() const override;
		virtual unsigned char get_visit() const override;
		virtual void set_space_object(unsigned int object) override;
		virtual void set_visit(unsigned char baseVisit) override;

		ID_String id;
		CacheString nickname;
		unsigned int stridName = 0;
		CacheString file;
		ID_String system;
		std::string baseRunBy;								// BGCS_base_run_by
		unsigned int spaceObject = 0;						// the system's object that is the base
		unsigned char visit = 0;							// that object's "visit"
		unsigned int shipSml01 = 0;
		unsigned int shipSml02 = 0;
		unsigned int shipSml03 = 0;
		unsigned int shipMdm01 = 0;
		unsigned int shipMdm02 = 0;
		unsigned int shipMdm03 = 0;
		unsigned int shipLrg01 = 0;
		unsigned int shipLrg02 = 0;
		unsigned int shipLrg03 = 0;
		unsigned int terrainTiny = 0;
		unsigned int terrainSml = 0;
		unsigned int terrainMdm = 0;
		unsigned int terrainLrg = 0;
		unsigned int terrainDyna01 = 0;
		unsigned int terrainDyna02 = 0;
		bool autosaveForbidden = false;
	};

	// The universe: the systems, bases and zones by id, and the system each
	// jump gate or hole leads to.
	struct UNIVERSE
	{
		~UNIVERSE()
		{
			clear();
		}

		void clear()
		{
			systems.clear();
			bases.clear();
			zones.clear();
			gates.clear();
			ClearSolarReputations();
		}

		int create(const char* file);
		void read_system(INI_Reader& ini);
		void read_system_file(SYSTEM& system, const char* path);
		void read_base(INI_Reader& ini);

		Universe::ISystem* get_system(unsigned int id);
		unsigned int get_system_id(const char* name);
		Universe::IBase* get_base(unsigned int id);
		unsigned int get_base_id(const char* name);

		std::map<unsigned int, SYSTEM> systems;
		std::map<unsigned int, BASE> bases;
		std::map<unsigned int, ZONE> zones;
		std::map<unsigned int, unsigned int> gates;
	};

	UNIVERSE TheUniverse;
	std::map<unsigned int, SYSTEM>::iterator SystemIterator;
	std::map<unsigned int, BASE>::iterator BaseIterator;

	// The file system of the universe's directory (Startup).
	IFileSystem* UniverseFileSystem = nullptr;

	// Startup's calls not yet matched by Shutdown.
	int StartupCount = 0;

	// The objects of one system file (get_object_count reads them).
	std::vector<Universe::ISystem::Object> Objects;
	const SYSTEM* ObjectsSystem = nullptr;

	// The shapes by their names.
	struct ZoneShapeName
	{
		const char* name;
		ZoneShape shape;
	};

	const ZoneShapeName ZONE_SHAPES[] =
	{
		{ "sphere", ZS_SPHERE },
		{ "ellipsoid", ZS_ELLIPSOID },
		{ "BOX", ZS_BOX },
		{ "CYLINDER", ZS_CYLINDER },
		{ "RING", ZS_RING },
		{ "MESH", ZS_MESH },
	};

	ZoneShape GetShape(const char* name)
	{
		for (const ZoneShapeName& entry : ZONE_SHAPES)
		{
			if (_stricmp(name, entry.name) == 0)
			{
				return entry.shape;
			}
		}
		COMMON_WARNING("invalid ZoneShape '%s'\n", name);
		return ZS_NONE;
	}

	// An [Object] of a system file.
	void ReadObject(Universe::ISystem::Object& object, INI_Reader& ini)
	{
		memset(static_cast<void*>(&object), 0, sizeof(object));

		bool star = false;
		while (ini.read_value())
		{
			if (ini.is_value("nickname"))
			{
				object.nickname = ini.get_value_ptr();
			}
			else if (ini.is_value("next_ring"))
			{
				object.nextRing = ini.get_value_ptr();
			}
			else if (ini.is_value("prev_ring"))
			{
				object.prevRing = ini.get_value_ptr();
			}
			else if (ini.is_value("pos"))
			{
				object.position = Vector(static_cast<float>(ini.value_num(0)), static_cast<float>(ini.value_num(1)),
					static_cast<float>(ini.value_num(2)));
			}
			else if (ini.is_value("archetype"))
			{
				object.archID = Archetype::GetSolarID(ID_String(ini.get_value_ptr()));
			}
			else if (ini.is_value("ids_name"))
			{
				object.idsName = ini.get_value_int(0);
			}
			else if (ini.is_value("ids_info") || ini.is_value("ids_info_card") || ini.is_value("infocard_ids"))
			{
				object.idsInfo = ini.get_value_int(0);
			}
			else if (ini.is_value("goto"))
			{
				object.gotoSystem = CreateID(ini.get_indexed_value(0));
			}
			else if (ini.is_value("dock_with"))
			{
				object.dockWith = CreateID(ini.get_indexed_value(0));
			}
			else if (ini.is_value("reputation"))
			{
				object.reputation = ini.get_indexed_value(0);
			}
			else if (ini.is_value("visit"))
			{
				object.visit = static_cast<unsigned char>(ini.get_value_int(0));
			}
			else if (ini.is_value("base"))
			{
				object.baseID = Universe::get_base_id(ini.get_value_string());
			}
			else if (ini.is_value("star"))
			{
				star = true;
			}
		}
		if (star)
		{
			object.visit = 1;
		}
	}

	// The [Object]s of a system file into Objects.
	bool LoadObjects(const char* file)
	{
		Objects.clear();

		char path[MAX_PATH];
		Universe::get_filename(path, file);

		INI_Reader ini;
		if (!ini.open(path, false))
		{
			return false;
		}
		Objects.reserve(300);
		while (ini.read_header())
		{
			if (ini.is_header("Object"))
			{
				Objects.emplace_back();
				ReadObject(Objects.back(), ini);
			}
		}
		return true;
	}

	// 1 for a jump gate, 2 for a jump hole, 3 for an airlock gate, 0 for
	// anything else.
	int GetConnectionType(const ID_String& archetype)
	{
		const Archetype::Solar* solar = Archetype::GetSolarByName(archetype);
		if (solar == nullptr)
		{
			return 0;
		}
		if ((solar->type & TYPE_JUMP_GATE) != 0)
		{
			return 1;
		}
		if ((solar->type & TYPE_JUMP_HOLE) != 0)
		{
			return 2;
		}
		if ((solar->type & TYPE_AIRLOCK_GATE) != 0)
		{
			return 3;
		}
		return 0;
	}

	IFileSystem* OpenFileSystem(const char* directory)
	{
		DAFILEDESC desc(directory, "FileSystem");
		desc.lpImplementation = "DOS";
		IFileSystem* fileSystem;
		return DALib::Dacom->CreateInstance(&desc, reinterpret_cast<void**>(&fileSystem)) == GR_OK ? fileSystem : nullptr;
	}
}

// The game time: universe.ini's [Time] seconds_per_day.
double DaysPerSecond = 1.0 / 60.0;

//-----------------------------------------------------------------------------
// ZONE
//-----------------------------------------------------------------------------

void ZONE::read(INI_Reader& ini)
{
	properties = 0;
	while (ini.read_value())
	{
		if (ini.is_value("nickname") || ini.is_value("name"))
		{
			id = ID_String(ini.get_value_string());
		}
		else if (ini.is_value("pos"))
		{
			xform.translation.x = ini.get_value_float(0);
			xform.translation.y = ini.get_value_float(1);
			xform.translation.z = ini.get_value_float(2);
		}
		else if (ini.is_value("rotate"))
		{
			const Vector angles(ini.get_value_float(0), ini.get_value_float(1), ini.get_value_float(2));
			xform.set_orientation(EulerMatrix(angles));
		}
		else if (ini.is_value("shape"))
		{
			shape = GetShape(ini.get_value_string(0));
		}
		else if (ini.is_value("size"))
		{
			const float x = ini.get_value_float(0);
			const float y = !ini.is_value_empty(1) ? ini.get_value_float(1) : 0.0f;
			const float z = !ini.is_value_empty(2) ? ini.get_value_float(2) : 0.0f;
			size.set(x, y, z);
		}
		else if (ini.is_value("mesh"))
		{
			// (As shipped, the mesh's index is passed where Load takes a count.)
			Archetype::Load(ini.get_value_string(), &mesh, nullptr);
		}
		else if (ini.is_value("edge_fraction"))
		{
			const float fraction = ini.get_value_float(0);
			edgeFraction = fraction < 0.0 ? 0.0f : fraction < 1.0 ? fraction : 1.0f;
		}
		else if (ini.is_value("property_flags"))
		{
			properties |= ini.get_value_int(0);
		}
		else if (ini.is_value("property_fog_color"))
		{
			fogColor.x = static_cast<float>(ini.get_value_float(0) * (1.0 / 255.0));
			fogColor.y = static_cast<float>(ini.get_value_float(1) * (1.0 / 255.0));
			fogColor.z = static_cast<float>(ini.get_value_float(2) * (1.0 / 255.0));
		}
		else if (ini.is_value("drag_modifier"))
		{
			const float drag = ini.get_value_float(0);
			if (drag < 1.0f)
			{
				COMMON_ERROR("drag modifier should be >= 1.0  in zone (%s) in file (%s)", id.get_string(), ini.get_file_name());
			}
			dragModifier = drag < 1.0 ? 1.0f : drag;
			if (drag > 1.0f)
			{
				properties |= ZONE_DRAG;
			}
		}
		else if (ini.is_value("damage"))
		{
			damage = ini.get_value_float(0);
			if (damage > 0.0f)
			{
				properties |= ZONE_DAMAGE;
			}
		}
		else if (ini.is_value("interference"))
		{
			interference = ini.get_value_float(0);
			if (interference != 0.0f)
			{
				properties |= ZONE_INTERFERENCE;
			}
		}
		else if (ini.is_value("music"))
		{
			music = ID_String(ini.get_value_string());
			properties |= ZONE_MUSIC;
		}
		else if (ini.is_value("spacedust"))
		{
			spacedust = CacheString(ini.get_value_string());
			properties |= ZONE_SPACEDUST;
		}
		else if (ini.is_value("spacedust_maxparticles"))
		{
			spacedustMaxParticles = ini.get_value_int(0);
		}
		else if (ini.is_value("faction"))
		{
			const unsigned int faction = MakeId(ini.get_value_string(0));
			population.push_back(std::pair<unsigned int, float>(faction, ini.get_value_float(1)));
		}
		else if (ini.is_value("path_label"))
		{
			pathLabel = true;
		}
		else if (ini.is_value("visit"))
		{
			set_visit(ini.get_value_int(0));
		}
		else if (ini.is_value("ids_name"))
		{
			idsName = ini.get_value_int(0);
		}
		else if (ini.is_value("ids_info"))
		{
			idsInfo = ini.get_value_int(0);
		}
	}
}

unsigned int ZONE::get_id() const
{
	return id.id;
}

unsigned int ZONE::get_system() const
{
	return system.id;
}

const Transform& ZONE::get_transform() const
{
	return xform;
}

const Vector& ZONE::get_position() const
{
	return xform.translation;
}

const Matrix& ZONE::get_orientation() const
{
	return xform;
}

ZoneShape ZONE::get_shape() const
{
	return shape;
}

unsigned long ZONE::get_properties() const
{
	return properties;
}

bool ZONE::has_fog() const
{
	return (properties & ZONE_FOG) != 0;
}

const Vector& ZONE::get_fog_color() const
{
	return fogColor;
}

Vector ZONE::get_size() const
{
	return size;
}

ARCHETYPE_INDEX ZONE::get_mesh() const
{
	return mesh;
}

// The radius of the sphere around the zone (worked out once).
float ZONE::get_radius() const
{
	if (boundingRadius < 0.0f)
	{
		float radius = 0.0f;
		switch (shape)
		{
		case ZS_SPHERE:
			radius = size.x;
			break;

		case ZS_ELLIPSOID:
			radius = (std::max)((std::max)(size.x, size.y), size.z);
			break;

		case ZS_BOX:
			radius = static_cast<float>(Diagonal(size.x, size.y, size.z) * 0.5);
			break;

		case ZS_CYLINDER:
			radius = CylinderBoundingRadius(size.x, size.y);
			break;

		case ZS_RING:
			radius = CylinderBoundingRadius(size.x, size.z);
			break;

		default:
			COMMON_WARNING("%s", ZONE_UNSUPPORTED);
			break;
		}
		boundingRadius = radius;
	}
	return boundingRadius;
}

// Whether a sphere touches the zone.
bool ZONE::in_zone(const Vector& position, float radius) const
{
	Vector d;
	d.subtract(position, xform.translation);
	const float d2 = d.magnitude_squared();
	if (d2 < EPSILON)
	{
		return true;
	}

	const float reach = get_radius() + radius;
	if (d2 >= reach * reach)
	{
		return false;
	}

	switch (shape)
	{
	case ZS_SPHERE:
		return true;

	case ZS_ELLIPSOID:
		{
			const float distance = sqrtf(d2);
			d /= distance;
			return get_edge_distance(d) + radius >= distance;
		}

	case ZS_BOX:
		return OrientedBox(xform, Vector(size.x * 0.5f, size.y * 0.5f, size.z * 0.5f)).GetDistanceSquared(position) <
			radius * radius;

	case ZS_CYLINDER:
		{
			const Vector local = transpose_mul(xform, position - xform.translation);
			if (fabs(local.y) - radius <= size.y * 0.5)
			{
				const float l2 = local.x * local.x + local.z * local.z;
				return l2 - ((2.0f * radius + size.x) * size.x + radius * radius) < 0.0f;
			}
			return false;
		}

	case ZS_RING:
		{
			const Vector local = transpose_mul(xform, position - xform.translation);
			// As shipped: the inner bound is the sphere around a cylinder of
			// the inner radius and the height.
			const float inner = CylinderBoundingRadius(size.y, size.z);
			if (fabs(local.y) - radius <= size.z * 0.5)
			{
				const float l2 = local.x * local.x + local.z * local.z;
				return l2 - ((2.0f * radius + size.x) * size.x + radius * radius) <= 0.0f &&
					l2 - ((2.0f * inner + size.y) * size.y + inner * inner) >= 0.0f;
			}
			return false;
		}

	case ZS_MESH:
		return false;

	default:
		COMMON_WARNING("%s", ZONE_UNSUPPORTED);
		return false;
	}
}

// in_zone in the x / z plane (the heights do not count).
bool ZONE::in_zone_xz(const Vector& position, float radius) const
{
	Vector d = position - xform.translation;
	d.y = 0.0f;
	const float d2 = d.z * d.z + d.x * d.x;
	if (d2 < EPSILON)
	{
		return true;
	}

	const float reach = get_radius() + radius;
	if (d2 >= reach * reach)
	{
		return false;
	}

	switch (shape)
	{
	case ZS_SPHERE:
		return true;

	case ZS_ELLIPSOID:
		{
			const float distance = sqrtf(d2);
			d /= distance;
			return get_edge_distance(d) + radius >= distance;
		}

	case ZS_BOX:
		{
			// (As shipped, the box is moved to height 0 but the position is
			// not.)
			Transform flat = xform;
			flat.translation.y = 0.0f;
			return OrientedBox(flat, Vector(size.x * 0.5f, size.y * 0.5f, size.z * 0.5f)).GetDistanceSquared(position) <
				radius * radius;
		}

	case ZS_CYLINDER:
		{
			Vector local = transpose_mul(xform, position - xform.translation);
			local.y = 0.0f;
			return fabs(local.y) - radius <= size.y * 0.5 &&
				local.x * local.x + local.z * local.z - ((2.0f * radius + size.x) * size.x + radius * radius) < 0.0f;
		}

	case ZS_RING:
		{
			Vector local = transpose_mul(xform, position - xform.translation);
			local.y = 0.0f;
			const float inner = CylinderBoundingRadius(size.y, size.z);
			if (fabs(local.y) - radius <= size.z * 0.5)
			{
				const float l2 = local.x * local.x + local.z * local.z;
				return l2 - ((2.0f * radius + size.x) * size.x + radius * radius) <= 0.0f &&
					l2 - ((2.0f * inner + size.y) * size.y + inner * inner) >= 0.0f;
			}
			return false;
		}

	case ZS_MESH:
		return false;

	default:
		COMMON_WARNING("%s", ZONE_UNSUPPORTED);
		return false;
	}
}

// The distance of a point from the zone's surface; negative inside.
float ZONE::get_distance(const Vector& position) const
{
	switch (shape)
	{
	case ZS_SPHERE:
		return (position - xform.get_position()).magnitude() - size.x;

	case ZS_CYLINDER:
	case ZS_BOX:
		{
			// (A cylinder is measured as the box around it.)
			const Vector extent = shape == ZS_BOX ? size * 0.5f :
				Vector(size.x, static_cast<float>(size.y * 0.5), size.x);
			const float d2 = OrientedBox(xform, extent).GetDistanceSquared(position);
			return d2 < 0.0f ? -sqrtf(-d2) : sqrtf(d2);
		}

	case ZS_ELLIPSOID:
		return ScaledEllipsoid(xform, size).GetDistance(position);

	default:
		{
			const float distance = (get_edge_point(position) - xform.get_position()).magnitude();
			return in_zone(position, 0.0f) ? -distance : distance;
		}
	}
}

// The distance from the centre to the edge along a unit direction.
float ZONE::get_edge_distance(const Vector& direction) const
{
	switch (shape)
	{
	case ZS_SPHERE:
		return size.x;

	case ZS_ELLIPSOID:
		return ScaledEllipsoid(xform, size).GetRadius(direction * xform.get_orientation());

	case ZS_BOX:
		{
			Vector local;
			MATH_ENGINE.transpose_transform(local, xform.get_orientation(), direction);
			const float x = fabsf(local.x) > EPSILON ? size.x / fabsf(local.x) : FAR_AWAY;
			const float y = fabsf(local.y) > EPSILON ? size.y / fabsf(local.y) : FAR_AWAY;
			const float z = fabsf(local.z) > EPSILON ? size.z / fabsf(local.z) : FAR_AWAY;
			return static_cast<float>((std::min)((std::min)(x, y), z) * 0.5);
		}

	case ZS_CYLINDER:
	case ZS_RING:
		{
			// The cap where the direction is steeper than the corner of the
			// cross section, else the side.
			const Vector local = direction * xform.get_orientation();
			const float half = static_cast<float>((shape == ZS_CYLINDER ? size.y : size.z) * 0.5);
			const float y = fabsf(local.y);
			const float corner = static_cast<float>(half / sqrt(static_cast<double>(size.x * size.x) + half * half));
			if (y > corner)
			{
				return half / y;
			}
			return size.x / sqrtf(local.x * local.x + local.z * local.z);
		}

	default:
		COMMON_WARNING("%s", ZONE_UNSUPPORTED);
		return get_radius();
	}
}

// Of a ring: the point of the circle through the middle of the ring's cross
// section nearest to a point in the ring's frame, the unit direction from
// there to the point and the distance; returns the distance to the edge of
// the cross section along that direction.
float ZONE::RingEdge(const Vector& local, Vector& circle, Vector& direction, float& distance) const
{
	circle = Vector(local.x, 0.0f, local.z);
	circle.resize(static_cast<float>((size.x + size.y) * 0.5));
	direction = local - circle;
	distance = direction.magnitude();
	Normalize(direction);

	const float half = static_cast<float>(size.z * 0.5);
	const float y = fabsf(direction.y);
	const float corner = half / sqrtf(size.x * size.x + half * half);
	if (y > corner)
	{
		return half / y;
	}
	return static_cast<float>((size.x - size.y) * 0.5 / sqrtf(direction.x * direction.x + direction.z * direction.z));
}

// The point of the zone's edge towards a position.
Vector ZONE::get_edge_point(const Vector& position) const
{
	switch (shape)
	{
	case ZS_RING:
		{
			const Vector local = transpose_mul(xform.get_orientation(), position - xform.translation);
			Vector circle;
			Vector direction;
			float distance;
			const float scale = RingEdge(local, circle, direction, distance);
			return xform.translation + xform.get_orientation() * (circle + direction * scale);
		}

	case ZS_BOX:
		return OrientedBox(xform, size * 0.5f).GetClosestPoint(position);

	default:
		{
			Vector direction = position - xform.translation;
			if (Normalize(direction))
			{
				return xform.translation + direction * get_edge_distance(direction);
			}
			return xform.get_position();
		}
	}
}

// How far a point is towards the edge: 0 at the centre, 1 at the edge, more
// outside. (A box's is a ratio of squares: the signed squared distance from
// the surface over the squared bounding radius, plus 1.)
float ZONE::classify_point(const Vector& position) const
{
	switch (shape)
	{
	case ZS_RING:
		{
			const Vector local = (position - xform.translation) * xform.get_orientation();
			Vector circle;
			Vector direction;
			float distance;
			const float edge = RingEdge(local, circle, direction, distance);
			return edge > EPSILON ? distance / edge : 0.0f;
		}

	case ZS_BOX:
		{
			const float distance = OrientedBox(xform, size * 0.5f).GetDistanceSquared(position);
			const float radius = get_radius();
			return (distance + radius * radius) / (radius * radius);
		}

	default:
		{
			Vector direction = position - xform.translation;
			const float distance = direction.magnitude();
			if (distance < EPSILON)
			{
				return 0.0f;
			}
			direction *= static_cast<float>(1.0 / distance);
			const float edge = get_edge_distance(direction);
			return edge > EPSILON ? distance / edge : 0.0f;
		}
	}
}

// Where the segment from 'from' to 'to' enters the zone.
bool ZONE::intersect(const Vector& from, const Vector& to, Vector& intersection) const
{
	const Segment segment(from, to);
	switch (shape)
	{
	case ZS_ELLIPSOID:
		return Intersect(Ellipsoid{ xform, size }, segment, intersection);

	case ZS_CYLINDER:
		return Intersect(Cylinder{ xform, size.x, size.y }, segment, intersection);

	case ZS_BOX:
		return Intersect(Box{ xform, size }, segment, intersection);

	case ZS_RING:
		return Intersect(Ring{ xform, size.x, size.y, size.z }, segment, intersection);

	default:
		// Taken as the sphere around it.
		COMMON_WARNING("%s", ZONE_UNSUPPORTED);
		[[fallthrough]];
	case ZS_SPHERE:
		return Intersect(Geometry::Sphere(xform.get_position(), get_radius()), segment, intersection);
	}
}

float ZONE::get_edge_fraction() const
{
	return edgeFraction;
}

// How deep a point is in the zone: 1 inside the edge band (edge_fraction of
// the way to the edge), falling to 0 at the edge.
float ZONE::get_immersion(const Vector& position) const
{
	const float radius = get_radius();
	if ((position - xform.get_position()).magnitude_squared() > radius * radius)
	{
		return 0.0f;
	}
	const float depth = classify_point(position);
	if (depth >= 1.0)
	{
		return 0.0f;
	}
	if (depth < 1.0 - edgeFraction || edgeFraction < 0.0001)
	{
		return 1.0f;
	}
	return static_cast<float>((1.0 - depth) / edgeFraction);
}

// Whether the zone changes a ship's flight.
bool ZONE::changes_flight() const
{
	if (changesFlight < 0)
	{
		changesFlight = dragModifier > 1.0f || interference > 0.0f || damage > 0.0f;
	}
	return changesFlight != 0;
}

float ZONE::get_drag_modifier() const
{
	return dragModifier;
}

float ZONE::get_damage() const
{
	return damage;
}

float ZONE::get_interference() const
{
	return interference;
}

unsigned int ZONE::get_faction_count() const
{
	return static_cast<unsigned int>(population.size());
}

bool ZONE::get_faction(int index, unsigned int& faction, float& weight) const
{
	if (index < 0 || static_cast<unsigned int>(index) >= population.size())
	{
		return false;
	}
	faction = population[index].first;
	weight = population[index].second;
	return true;
}

const weighted_vector<unsigned int>* ZONE::get_population() const
{
	return &population;
}

bool ZONE::has_path_label() const
{
	return pathLabel;
}

ID_String ZONE::get_music() const
{
	return music;
}

bool ZONE::get_spacedust(CacheString& dust, int& max_particles) const
{
	dust = spacedust;
	max_particles = spacedustMaxParticles;
	return (properties & ZONE_SPACEDUST) != 0;
}

const CmnAsteroid::LootableZone* ZONE::get_lootable() const
{
	return lootable;
}

unsigned char ZONE::get_visit() const
{
	return visit;
}

unsigned int ZONE::get_name() const
{
	return idsName;
}

unsigned int ZONE::get_ids_info() const
{
	return idsInfo;
}

void ZONE::set_lootable(CmnAsteroid::LootableZone* loot)
{
	delete lootable;
	lootable = loot;
}

void ZONE::set_visit(int zoneVisit)
{
	visit = static_cast<unsigned char>(zoneVisit | 0x20);
}

//-----------------------------------------------------------------------------
// SYSTEM
//-----------------------------------------------------------------------------

unsigned int SYSTEM::get_id() const
{
	return id.id;
}

const TString<64>& SYSTEM::GetMsgIdPrefix() const
{
	return CommReferrable::GetMsgIdPrefix();
}

const char* SYSTEM::get_nickname() const
{
	return nickname.value;
}

unsigned int SYSTEM::get_name() const
{
	return stridName;
}

unsigned int SYSTEM::get_ids_info() const
{
	return idsInfo;
}

const char* SYSTEM::get_file() const
{
	return file.value;
}

const std::list<Universe::ISystem::Zone>* SYSTEM::get_zones() const
{
	return &zones;
}

ISpatialPartition* SYSTEM::MakeZoneTree() const
{
	if (spatial == nullptr)
	{
		spatial = NewSpatial("BSP");
		for (const Zone& entry : zones)
		{
			// (The tree's entries are the zones, as IObjRW*.)
			spatial->add(reinterpret_cast<IObjRW*>(const_cast<Universe::IZone*>(entry.zone)), entry.zone->get_position(),
				entry.zone->get_radius());
		}
	}
	return spatial;
}

ISpatialPartition* SYSTEM::get_zone_tree() const
{
	return MakeZoneTree();
}

// The properties of the zones a sphere touches: those of the smallest zone
// with a density flag, or-ed with all the others'.
unsigned long SYSTEM::get_zone_properties(const Geometry::Sphere& sphere) const
{
	MakeZoneTree();
	ISpatialPartition::Result<0x800> found;
	spatial->query(sphere, found);

	unsigned long best = 0;
	float bestRadius = 0.0f;
	unsigned long others = 0;
	for (unsigned int i = 0; i < found.count; i++)
	{
		const Universe::IZone* zone = reinterpret_cast<const Universe::IZone*>(found[i]);
		if (SphereCull(sphere, zone))
		{
			continue;
		}
		const unsigned long zoneProperties = zone->get_properties();
		if ((zoneProperties & ZONE_DENSITY) == 0)
		{
			others |= zoneProperties;
		}
		else if (best == 0 || zone->get_radius() < bestRadius)
		{
			best = zoneProperties;
			bestRadius = zone->get_radius();
		}
	}
	return best | others;
}

// The properties of all zones a sphere touches.
unsigned long SYSTEM::get_nested_properties(const Geometry::Sphere& sphere) const
{
	ISpatialPartition::Result<0x800> found;
	MakeZoneTree()->query(sphere, found);

	unsigned long zoneProperties = 0;
	for (unsigned int i = 0; i < found.count; i++)
	{
		const Universe::IZone* zone = reinterpret_cast<const Universe::IZone*>(found[i]);
		if (!SphereCull(sphere, zone))
		{
			zoneProperties |= zone->get_properties();
		}
	}
	return zoneProperties;
}

template <class Accept>
const Universe::IZone* SYSTEM::SmallestZone(const Vector& position, float reach, Accept accept) const
{
	ISpatialPartition* tree = MakeZoneTree();
	if (tree == nullptr)
	{
		return nullptr;
	}

	ISpatialPartition::Result<0x800> found;
	if (tree->query(ISpatialPartition::Sphere(position, reach), found) == 0)
	{
		return nullptr;
	}

	const Universe::IZone* best = nullptr;
	float bestRadius = 1e20f;
	for (unsigned int i = 0; i < found.count; i++)
	{
		const Universe::IZone* zone = reinterpret_cast<const Universe::IZone*>(found[i]);
		if (accept(zone) && zone->get_radius() < bestRadius && zone->in_zone(position, 0.0f))
		{
			best = zone;
			bestRadius = zone->get_radius();
		}
	}
	return best;
}

const Universe::IZone* SYSTEM::find_zone(const Vector& position) const
{
	return SmallestZone(position, 0.1f, [](const Universe::IZone*)
	{
		return true;
	});
}

const Universe::IZone* SYSTEM::find_flight_zone(const Vector& position) const
{
	return SmallestZone(position, 0.1f, [](const Universe::IZone* zone)
	{
		return zone->changes_flight();
	});
}

const Universe::IZone* SYSTEM::find_zone_with_properties(const Vector& position, unsigned long zoneProperties) const
{
	return SmallestZone(position, 1.0f, [zoneProperties](const Universe::IZone* zone)
	{
		return (zone->get_properties() & zoneProperties) != 0;
	});
}

int SYSTEM::get_connection_count() const
{
	return static_cast<int>(connections.size());
}

// As shipped: returns false, also when it copied the connection.
bool SYSTEM::get_connection(int index, Connection& connection) const
{
	if (static_cast<unsigned int>(index) < connections.size())
	{
		connection = connections[index];
	}
	return false;
}

// The objects of the system file (read again when another system's were
// read last).
unsigned int SYSTEM::get_object_count() const
{
	if (this != ObjectsSystem)
	{
		LoadObjects(file.value);
		ObjectsSystem = this;
	}
	return static_cast<unsigned int>(Objects.size());
}

bool SYSTEM::get_object(int index, Object& object) const
{
	if (static_cast<unsigned int>(index) >= get_object_count() || static_cast<unsigned int>(index) >= Objects.size())
	{
		return false;
	}
	object = Objects[index];
	return true;
}

const Vector& SYSTEM::get_position() const
{
	return pos;
}

unsigned char SYSTEM::get_visit() const
{
	return visit;
}

void SYSTEM::set_visit(unsigned char systemVisit)
{
	visit = systemVisit;
}

float SYSTEM::get_nav_map_scale() const
{
	return navMapScale;
}

unsigned int SYSTEM::get_music() const
{
	return music;
}

//-----------------------------------------------------------------------------
// BASE
//-----------------------------------------------------------------------------

unsigned int BASE::get_id() const
{
	return id.id;
}

const char* BASE::get_nickname() const
{
	return nickname.value;
}

unsigned int BASE::get_name() const
{
	return stridName;
}

const char* BASE::get_file() const
{
	return file.value;
}

unsigned int BASE::get_system() const
{
	return system.id;
}

const char* BASE::get_base_run_by() const
{
	return baseRunBy.c_str();
}

unsigned int BASE::get_ship_sml_01() const
{
	return shipSml01;
}

unsigned int BASE::get_ship_sml_02() const
{
	return shipSml02;
}

unsigned int BASE::get_ship_sml_03() const
{
	return shipSml03;
}

unsigned int BASE::get_ship_mdm_01() const
{
	return shipMdm01;
}

unsigned int BASE::get_ship_mdm_02() const
{
	return shipMdm02;
}

unsigned int BASE::get_ship_mdm_03() const
{
	return shipMdm03;
}

unsigned int BASE::get_ship_lrg_01() const
{
	return shipLrg01;
}

unsigned int BASE::get_ship_lrg_02() const
{
	return shipLrg02;
}

unsigned int BASE::get_ship_lrg_03() const
{
	return shipLrg03;
}

unsigned int BASE::get_terrain_tiny() const
{
	return terrainTiny;
}

unsigned int BASE::get_terrain_sml() const
{
	return terrainSml;
}

unsigned int BASE::get_terrain_mdm() const
{
	return terrainMdm;
}

unsigned int BASE::get_terrain_lrg() const
{
	return terrainLrg;
}

unsigned int BASE::get_terrain_dyna_01() const
{
	return terrainDyna01;
}

unsigned int BASE::get_terrain_dyna_02() const
{
	return terrainDyna02;
}

bool BASE::is_autosave_forbidden() const
{
	return autosaveForbidden;
}

void BASE::set_system(unsigned int systemID)
{
	system.id = systemID;
}

unsigned int BASE::get_space_object() const
{
	return spaceObject;
}

unsigned char BASE::get_visit() const
{
	return visit;
}

void BASE::set_space_object(unsigned int object)
{
	spaceObject = object;
}

void BASE::set_visit(unsigned char baseVisit)
{
	visit = baseVisit;
}

//-----------------------------------------------------------------------------
// UNIVERSE
//-----------------------------------------------------------------------------

// Reads universe.ini: the game time, the systems with their files, and the
// bases. Returns the number of systems.
int UNIVERSE::create(const char* file)
{
	clear();

	INI_Reader ini;
	if (ini.open(file, false))
	{
		Reputation::BeginStaticVibes();
		while (ini.read_header())
		{
			if (ini.is_header("Time"))
			{
				while (ini.read_value())
				{
					if (ini.is_value("seconds_per_day"))
					{
						DaysPerSecond = 1.0 / ini.value_num(0);
						break;
					}
				}
			}

			if (ini.is_header("System"))
			{
				read_system(ini);
			}
			else if (ini.is_header("Base"))
			{
				read_base(ini);
			}
		}
		Reputation::EndStaticVibes();
	}
	return static_cast<int>(systems.size());
}

// A [System] block of universe.ini.
void UNIVERSE::read_system(INI_Reader& ini)
{
	SYSTEM system;
	while (ini.read_value())
	{
		if (ini.is_value("nickname"))
		{
			const char* name = ini.get_value_ptr();
			system.id = ID_String(name);
			system.nickname = CacheString(name);
		}
		else if (system.read_comm_ini_data(ini))
		{
		}
		else if (ini.is_value("file"))
		{
			system.file = CacheString(ini.get_value_ptr());

			char path[MAX_PATH];
			Universe::get_filename(path, system.file.value);
			read_system_file(system, path);
		}
		else if (ini.is_value("strid_name"))
		{
			system.stridName = ini.get_value_int(0);
		}
		else if (ini.is_value("ids_info"))
		{
			system.idsInfo = ini.get_value_int(0);
		}
		else if (ini.is_value("visit"))
		{
			system.visit = static_cast<unsigned char>(ini.get_value_int(0));
		}
		else if (ini.is_value("NavMapScale"))
		{
			system.navMapScale = static_cast<float>(ini.value_num(0));
		}
		else if (ini.is_value("links"))
		{
		}
		else if (ini.is_value("pos"))
		{
			system.pos.x = static_cast<float>(ini.value_num(0));
			system.pos.y = static_cast<float>(ini.value_num(1));
			system.pos.z = static_cast<float>(ini.is_value_empty(2) ? 0.0 : ini.value_num(2));
		}
		else if (ini.is_value("real_pos"))
		{
			system.pos.x = static_cast<float>(ini.value_num(0));
			system.pos.y = static_cast<float>(ini.value_num(1));
			system.pos.z = static_cast<float>(ini.value_num(2));
		}
	}

	if ((system.id.id & ID_MASK) != 0)
	{
		if (!systems.emplace(system.get_id(), system).second)
		{
			COMMON_ERROR("%s", "Failed to insert new system into system DB due to ID collision.\n");
		}
	}
	else
	{
		COMMON_ERROR("Failed to insert system \"%s\" into system DB due to invalid ID.\n", system.nickname.get_string());
	}

	// The systems the game's script does not talk about.
	static const char* const SILENT_SYSTEMS[] =
	{
		"St01", "St02", "St03", "St02b", "St02c", "St03b", "Tut", "Ew05", "FP7_system", "Ew06",
	};
	if (system.GetMsgIdPrefix().len == 0 && std::none_of(std::begin(SILENT_SYSTEMS), std::end(SILENT_SYSTEMS),
		[&system](const char* name)
		{
			return strcmp(system.nickname.get_string(), name) == 0;
		}))
	{
		COMMON_ERROR("System \"%s\" has no msg_id_prefix information, which it will need to be referred to by space GCS - See TAYBRO",
			system.nickname.get_string());
	}
}

// A system file: the solars' reputations, the zones, the music, and the
// jump gates and holes (their connections, and the systems they lead to).
// An object that is a base tells the base which object it is.
void UNIVERSE::read_system_file(SYSTEM& system, const char* path)
{
	INI_Reader ini;
	if (!ini.open(path, false))
	{
		return;
	}

	ReadSolarReputations(ini);
	ini.reset();
	while (ini.read_header())
	{
		if (ini.is_header("Zone"))
		{
			Universe::ISystem::Zone entry;
			ini.get_state(entry.state);

			ZONE zone;
			zone.system = system.id;
			zone.read(ini);
			if (!zone.id.IsEmpty())
			{
				const auto result = zones.try_emplace(zone.id.id, zone);
				if (result.second)
				{
					// The map's copy owns the mesh and the lootable zone now.
					zone.mesh = -1;
					zone.lootable = nullptr;
					entry.zone = &result.first->second;
					system.zones.push_back(entry);
				}
			}
		}
		else if (ini.is_header("Music"))
		{
			while (ini.read_value())
			{
				if (ini.is_value("space"))
				{
					system.music = CreateID(ini.get_value_ptr());
				}
			}
		}
		else if (ini.is_header("Object"))
		{
			Vector position(-0.1f, -0.1f, -0.1f);
			unsigned char visit = 0;
			bool gate = false;
			ID_String archetype;
			// (Uninitialised in the shipped code when the block has no
			// nickname or no goto.)
			unsigned int object = 0;
			unsigned int destination = 0;
			unsigned int base = 0;
			unsigned int idsName = 0;
			while (ini.read_value())
			{
				if (ini.is_value("nickname"))
				{
					object = CreateID(ini.get_indexed_value(0));
				}
				else if (ini.is_value("base"))
				{
					base = Universe::get_base_id(ini.get_value_ptr());
				}
				else if (ini.is_value("ids_name"))
				{
					idsName = ini.get_value_int(0);
				}
				else if (ini.is_value("archetype"))
				{
					archetype.id = CreateID(ini.get_indexed_value(0));
				}
				else if (ini.is_value("pos"))
				{
					position = Vector(ini.get_value_float(0), ini.get_value_float(1), ini.get_value_float(2));
				}
				else if (ini.is_value("visit"))
				{
					visit = static_cast<unsigned char>(ini.get_value_int(0));
				}
				else if (ini.is_value("goto"))
				{
					destination = CreateID(ini.get_indexed_value(0));
					gate = true;
					gates.emplace(object, destination);
				}
			}

			if (gate)
			{
				// As shipped: the connection's object is the destination
				// system, its destination the gate and its third member the
				// gate again.
				Universe::ISystem::Connection connection;
				connection.type = GetConnectionType(archetype);
				connection.object = destination;
				connection.destination.id = object;
				connection.gate = object;
				connection.position = position;
				connection.visit = visit;
				system.connections.push_back(connection);
			}

			if (base != 0)
			{
				Universe::IBase* universeBase = get_base(base);
				if (universeBase != nullptr && idsName == universeBase->get_name())
				{
					universeBase->set_space_object(object);
					universeBase->set_visit(visit);
				}
			}
		}
	}
}

// A [Base] block of universe.ini.
void UNIVERSE::read_base(INI_Reader& ini)
{
	// The values that are a nickname's id.
	struct IdValue
	{
		const char* name;
		unsigned int BASE::* member;
	};
	static const IdValue ID_VALUES[] =
	{
		{ "ship_sml_01", &BASE::shipSml01 },
		{ "ship_sml_02", &BASE::shipSml02 },
		{ "ship_sml_03", &BASE::shipSml03 },
		{ "ship_mdm_01", &BASE::shipMdm01 },
		{ "ship_mdm_02", &BASE::shipMdm02 },
		{ "ship_mdm_03", &BASE::shipMdm03 },
		{ "ship_lrg_01", &BASE::shipLrg01 },
		{ "ship_lrg_02", &BASE::shipLrg02 },
		{ "ship_lrg_03", &BASE::shipLrg03 },
		{ "terrain_tiny", &BASE::terrainTiny },
		{ "terrain_sml", &BASE::terrainSml },
		{ "terrain_mdm", &BASE::terrainMdm },
		{ "terrain_lrg", &BASE::terrainLrg },
		{ "terrain_dyna_01", &BASE::terrainDyna01 },
		{ "terrain_dyna_02", &BASE::terrainDyna02 },
	};

	BASE base;
	while (ini.read_value())
	{
		if (ini.is_value("nickname"))
		{
			const char* name = ini.get_value_string();
			base.id = ID_String(name);
			base.nickname = CacheString(name);
		}
		else if (ini.is_value("strid_name"))
		{
			base.stridName = ini.get_value_int(0);
		}
		else if (ini.is_value("file"))
		{
			base.file = CacheString(ini.get_value_string());
		}
		else if (ini.is_value("system"))
		{
			base.system = ID_String(ini.get_value_string());
		}
		else if (ini.is_value("BGCS_base_run_by"))
		{
			base.baseRunBy = ini.get_value_string();
		}
		else if (ini.is_value("autosave_forbidden"))
		{
			base.autosaveForbidden = ini.get_value_bool(0);
		}
		else
		{
			for (const IdValue& value : ID_VALUES)
			{
				if (ini.is_value(value.name))
				{
					base.*value.member = CreateID(ini.get_value_string());
					break;
				}
			}
		}
	}

	if ((base.id.id & ID_MASK) != 0)
	{
		if (!bases.emplace(base.get_id(), base).second)
		{
			COMMON_ERROR("%s", "Failed to insert new base into system DB due to ID collision.\n");
		}
	}
	else
	{
		COMMON_ERROR("Failed to insert base \"%s\" into system DB due to invalid ID.\n", base.nickname.get_string());
	}
}

Universe::ISystem* UNIVERSE::get_system(unsigned int id)
{
	if ((id & ID_MASK) == 0)
	{
		return nullptr;
	}
	const auto it = systems.find(id);
	if (it == systems.end())
	{
		COMMON_WARNING("get_system(%#X) failed.\n", id);
		return nullptr;
	}
	return &it->second;
}

unsigned int UNIVERSE::get_system_id(const char* name)
{
	const unsigned int id = CreateID(name);
	if (systems.find(id) == systems.end())
	{
		COMMON_WARNING("get_system(%s) failed.\n", name);
		return 0;
	}
	return id;
}

Universe::IBase* UNIVERSE::get_base(unsigned int id)
{
	if ((id & ID_MASK) == 0)
	{
		return nullptr;
	}
	const auto it = bases.find(id);
	if (it == bases.end())
	{
		COMMON_WARNING("get_base(%#X) failed.\n", id);
		return nullptr;
	}
	return &it->second;
}

unsigned int UNIVERSE::get_base_id(const char* name)
{
	const unsigned int id = CreateID(name);
	if (bases.find(id) == bases.end())
	{
		COMMON_WARNING("get_base(%s) failed.\n", name);
		return 0;
	}
	return id;
}

//-----------------------------------------------------------------------------
// Universe
//-----------------------------------------------------------------------------

// Loads the universe on the first call (the later ones only count); its
// files are read relative to the directory of 'file_name'.
bool Universe::Startup(const char* file_name)
{
	if (StartupCount == 0)
	{
		TheUniverse.clear();
		if (UniverseFileSystem != nullptr)
		{
			UniverseFileSystem->Release();
			UniverseFileSystem = nullptr;
		}

		char path[MAX_PATH];
		char drive[4];
		char dir[MAX_PATH];
		char directory[MAX_PATH];
		GetFileSysPath(path, file_name, DALib::Data);
		_splitpath(path, drive, dir, nullptr, nullptr);
		_makepath(directory, drive, dir, nullptr, nullptr);
		UniverseFileSystem = OpenFileSystem(directory);

		if (TheUniverse.create(path) == 0)
		{
			COMMON_ERROR("could not create universe '%s'\n", path);
		}
	}
	StartupCount++;
	return UniverseFileSystem != nullptr;
}

void Universe::Shutdown()
{
	if (--StartupCount == 0)
	{
		TheUniverse.clear();
		if (UniverseFileSystem != nullptr)
		{
			UniverseFileSystem->Release();
			UniverseFileSystem = nullptr;
		}
	}
}

void Universe::get_filename(char* path, const char* file_name)
{
	if (UniverseFileSystem != nullptr)
	{
		char dir[MAX_PATH];
		UniverseFileSystem->GetFileName(dir, MAX_PATH);
		_makepath(path, nullptr, dir, file_name, nullptr);
	}
	else
	{
		strcpy(path, file_name);
	}
}

unsigned int Universe::num_systems()
{
	return static_cast<unsigned int>(TheUniverse.systems.size());
}

const Universe::ISystem* Universe::get_system(unsigned int id)
{
	return TheUniverse.get_system(id);
}

unsigned int Universe::get_system_id(const char* nickname)
{
	return TheUniverse.get_system_id(nickname);
}

Universe::ISystem* Universe::GetFirstSystem()
{
	SystemIterator = TheUniverse.systems.begin();
	return GetNextSystem();
}

Universe::ISystem* Universe::GetNextSystem()
{
	if (SystemIterator == TheUniverse.systems.end())
	{
		return nullptr;
	}
	Universe::ISystem* system = &SystemIterator->second;
	++SystemIterator;
	return system;
}

unsigned int Universe::num_bases()
{
	return static_cast<unsigned int>(TheUniverse.bases.size());
}

Universe::IBase* Universe::get_base(unsigned int id)
{
	return TheUniverse.get_base(id);
}

unsigned int Universe::get_base_id(const char* nickname)
{
	return TheUniverse.get_base_id(nickname);
}

Universe::IBase* Universe::GetFirstBase()
{
	BaseIterator = TheUniverse.bases.begin();
	return GetNextBase();
}

Universe::IBase* Universe::GetNextBase()
{
	if (BaseIterator == TheUniverse.bases.end())
	{
		return nullptr;
	}
	Universe::IBase* base = &BaseIterator->second;
	++BaseIterator;
	return base;
}

unsigned int Universe::get_gate_system(unsigned int gate)
{
	const auto it = TheUniverse.gates.find(gate);
	if (it == TheUniverse.gates.end())
	{
		COMMON_WARNING("get_gate_system(%d) failed", gate);
		return 0;
	}
	return it->second;
}

const Universe::IZone* Universe::get_zone(unsigned int id)
{
	const auto it = TheUniverse.zones.find(id);
	if (it == TheUniverse.zones.end())
	{
		COMMON_WARNING("get_zone(%d) failed", id);
		return nullptr;
	}
	return &it->second;
}

// (The zones of all systems are one map: 'system' is not used.)
const Universe::IZone* Universe::get_zone(unsigned int, const char* nickname)
{
	const auto it = TheUniverse.zones.find(CreateID(nickname));
	if (it == TheUniverse.zones.end())
	{
		COMMON_WARNING("get_zone(%s) failed", nickname);
		return nullptr;
	}
	return &it->second;
}

Universe::IZone* Universe::get_non_const_zone(unsigned int, unsigned int id)
{
	const auto it = TheUniverse.zones.find(id);
	if (it == TheUniverse.zones.end())
	{
		COMMON_WARNING("get_non_const_zone(%d) failed", id);
		return nullptr;
	}
	return &it->second;
}

Universe::IZone* Universe::get_non_const_zone(unsigned int, const char* nickname)
{
	const auto it = TheUniverse.zones.find(CreateID(nickname));
	if (it == TheUniverse.zones.end())
	{
		COMMON_WARNING("get_non_const_zone(%s) failed", nickname);
		return nullptr;
	}
	return &it->second;
}

const Universe::IZone* Universe::first_zone(unsigned int system)
{
	const auto it = TheUniverse.systems.find(system);
	if (it == TheUniverse.systems.end() || it->second.zones.empty())
	{
		return nullptr;
	}
	return it->second.zones.front().zone;
}

// The zone after 'zone' in its system file.
const Universe::IZone* Universe::next_zone(const IZone* zone)
{
	if (zone == nullptr)
	{
		return nullptr;
	}
	const auto it = TheUniverse.systems.find(zone->get_system());
	if (it == TheUniverse.systems.end())
	{
		return nullptr;
	}

	const std::list<ISystem::Zone>& zones = it->second.zones;
	for (auto entry = zones.begin(); entry != zones.end(); ++entry)
	{
		if (entry->zone != nullptr && entry->zone->get_id() == zone->get_id())
		{
			++entry;
			return entry != zones.end() ? entry->zone : nullptr;
		}
	}
	return nullptr;
}

//-----------------------------------------------------------------------------
// Culling
//-----------------------------------------------------------------------------

Geometry::Plane Geometry::Frustum::get_plane(int side) const
{
	Vector point;
	Vector normal;
	switch (side)
	{
	case 0:
		point = transform.get_position();
		normal = -transform.get_k();
		break;

	case 1:
		point = transform.get_position() - transform.get_k() * farDistance;
		normal = transform.get_k();
		break;

	case 2:
		point = transform.get_position();
		normal = Rotate(-transform.get_k(), transform.get_j(), horizontalFov * 0.5f - PI / 2);
		break;

	case 3:
		point = transform.get_position();
		normal = Rotate(-transform.get_k(), transform.get_j(), PI / 2 - horizontalFov * 0.5f);
		break;

	case 4:
		point = transform.get_position();
		normal = Rotate(-transform.get_k(), transform.get_i(), verticalFov * 0.5f - PI / 2);
		break;

	case 5:
		point = transform.get_position();
		normal = Rotate(-transform.get_k(), transform.get_i(), PI / 2 - verticalFov * 0.5f);
		break;

	default:
		point = normal = Vector(0.0f, 0.0f, 0.0f);
		break;
	}

	Plane plane;
	plane.set(point, normal);
	return plane;
}

// Whether a zone is outside a view frustum (an ellipsoid by its shape, the
// other shapes by their bounding spheres).
bool FrustumCull(const Geometry::Frustum& frustum, const Universe::IZone* zone)
{
	if (zone == nullptr)
	{
		return false;
	}
	if (zone->get_shape() == ZS_ELLIPSOID)
	{
		return FrustumCullEllipsoid(frustum, ScaledEllipsoid(zone->get_transform(), zone->get_size()));
	}
	return FrustumCullSphere(frustum, Geometry::Sphere(zone->get_position(), zone->get_radius()));
}

// Whether a sphere misses a zone (an ellipsoid and a box by their shapes, a
// cylinder as the box around it, the other shapes by their bounding
// spheres).
bool SphereCull(const Geometry::Sphere& sphere, const Universe::IZone* zone)
{
	if (zone == nullptr)
	{
		return false;
	}

	switch (zone->get_shape())
	{
	case ZS_ELLIPSOID:
		return !(ScaledEllipsoid(zone->get_transform(), zone->get_size()).GetDistance(sphere.center) < sphere.radius);

	case ZS_BOX:
		return !(OrientedBox(zone->get_transform(), zone->get_size() * 0.5f).GetDistanceSquared(sphere.center) <
			sphere.radius * sphere.radius);

	case ZS_CYLINDER:
		{
			const Vector size = zone->get_size();
			const Vector extent(size.x, static_cast<float>(size.y * 0.5), size.x);
			return !(OrientedBox(zone->get_transform(), extent).GetDistanceSquared(sphere.center) < sphere.radius * sphere.radius);
		}

	default:
		{
			const Vector& center = zone->get_position();
			const float dx = sphere.center.x - center.x;
			const float dy = sphere.center.y - center.y;
			const float dz = sphere.center.z - center.z;
			const float reach = zone->get_radius() + sphere.radius;
			return !(dx * dx + dz * dz + dy * dy < reach * reach);
		}
	}
}
