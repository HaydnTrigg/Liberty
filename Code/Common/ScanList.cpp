#include "Geometry.h"
#include "IObjDB.h"
#include "IObjRW.h"
#include "ISpatialPartition.h"
#include "ObjectType.h"
#include "ScanList.h"

/*
 * ScanList.cpp
 *
 * The objects a scanner sees: up to 256 weak pointers.
 */

ScanList::ScanList()
{
	reset();
}

void ScanList::reset()
{
	count = 0;
	room = 256;
}

// False when the list is full.
bool ScanList::add(IObjRW* obj)
{
	if (count < room)
	{
		list[count++] = obj;
		return true;
	}
	return false;
}

void ScanList::remove(IObjRW* obj)
{
	int kept = 0;
	for (int i = 0; i < count; i++)
	{
		IObjRW* const listed = list[i].get();
		if (listed != obj)
		{
			list[kept++] = listed;
		}
	}
	count = kept;
}

// The objects of the types asked for within range of the position that the
// filter takes, up to the room left: first those the system's spatial
// partition of the solars finds, then the waypoints and the objects that are
// no solars, which the object database steps through. Returns how many were
// added.
int ScanList::add_in_range(const Vector& position, float range, IObjDB* objects, unsigned int types, Filter* filter)
{
	const float range_squared = range * range;
	int added = 0;

	ISpatialPartition* spatial;
	if ((types & OBJ_SOLARS) != 0 && (spatial = objects->get_spatial(OBJ_SOLARS)) != nullptr)
	{
		ISpatialPartition::Result<0x800> found;
		if (spatial->query(ISpatialPartition::Sphere(position, range), found) > 0)
		{
			for (unsigned int i = 0; i < found.count && count < room; i++)
			{
				IObjRW* const obj = found[i];
				if (filter->add_obj(obj))
				{
					list[count++] = obj;
					added++;
				}
			}
		}
	}

	IObjDB::Iterator it;
	it.list = nullptr;
	it.node = nullptr;
	it.types = types & ~OBJ_SOLARS;
	for (IObjRW* obj = objects->traverse(it); obj != nullptr; obj = objects->traverse(it))
	{
		const Vector delta = obj->get_position() - position;
		if (delta.x * delta.x + delta.y * delta.y + delta.z * delta.z < range_squared)
		{
			if (count >= room)
			{
				break;
			}
			if (filter->add_obj(obj))
			{
				list[count++] = obj;
				added++;
			}
		}
	}
	return added;
}
