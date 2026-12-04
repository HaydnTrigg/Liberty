#pragma once

#ifndef ISPATIALPARTITION_H
#define ISPATIALPARTITION_H

#include <DACOM/DACOM.h>
#include <x86math/3dMath.h>

#include "Common.h"
#include "Geometry.h"

/*
 * ISpatialPartition.h
 *
 * A spatial index of objects (NewSpatial / FreeSpatial in Common.h: "BSP" or
 * a linear list): built over a set of objects with their bounding spheres,
 * it finds the objects a ray passes, a sphere touches or a frustum holds.
 * The zones of a system are in one too (Universe::ISystem::get_zone_tree).
 */

struct IObjRW;

struct DACOM_NO_VTABLE ISpatialPartition
{
	// One object: where it is and how big.
	struct Entry
	{
		Entry()
		{
		}

		Entry(IObjRW* entry_object, const Vector& position, float radius) : object(entry_object),
			sphere(position, radius)
		{
		}

		IObjRW* object;
		Geometry::Sphere sphere;
	};

	// A sphere to look into.
	typedef Geometry::Sphere Sphere;

	// A segment to trace: from origin along the unit direction for length.
	struct Ray
	{
		Ray()
		{
		}

		Vector origin;
		Vector direction;
		float length;
	};

	// What get_stats fills in (both partitions zero it).
	struct Stats
	{
		unsigned int unknown00;
		unsigned int unknown04;
		unsigned int unknown08;
		unsigned int unknown0C;
		unsigned int unknown10;
		unsigned int unknown14;
	};

	// What a query fills in: room for N objects and the count found.
	template <unsigned int N>
	struct Result
	{
		Result()
		{
			count = 0;
			room = N;
		}

		IObjRW* operator[](unsigned int index) const
		{
			return index < count ? objects[index] : nullptr;
		}

		// A null object is not added.
		void add(IObjRW* object)
		{
			if (object != nullptr && count < room)
			{
				objects[count++] = object;
			}
		}

		unsigned int size() const
		{
			return count;
		}

		unsigned int room;
		unsigned int count;
		IObjRW* objects[N];
	};

	// (Defined by Common.dll, which has the only implementations.)
	virtual ~ISpatialPartition();

	virtual int unknown04() = 0;									// both partitions return 0
	virtual void clear() = 0;
	virtual void remove(IObjRW* object) = 0;
	virtual void add(const Entry& entry) = 0;

	// Not virtual: the entry built from its parts.
	void add(IObjRW* object, const Vector& position, float radius)
	{
		add(Entry(object, position, radius));
	}

	virtual void build(const Entry* entries, unsigned int count) = 0;

	// The queries return the number of objects found. (Overloads take the
	// vtable slots in reverse order of declaration: frustum, sphere, ray.)
	virtual unsigned int query(const Ray& ray, Result<0x800>& result) = 0;
	virtual unsigned int query(const Sphere& sphere, Result<0x800>& result) = 0;
	virtual unsigned int query(const Geometry::Frustum& frustum, Result<0x800>& result) = 0;	// through its bounding sphere

	virtual void get_stats(Stats* stats) = 0;
};

#endif // ISPATIALPARTITION_H
