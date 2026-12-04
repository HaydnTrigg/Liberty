#include <math.h>
#include <stdlib.h>
#include <string.h>

#include <algorithm>
#include <list>
#include <vector>

#include "Common.h"
#include "Geometry.h"
#include "ISpatialPartition.h"

/*
 * Spatial.cpp
 *
 * The spatial partitions of NewSpatial / FreeSpatial: LinearPartition, a
 * vector of entries tested one by one, and BspPartition, a tree of planes
 * whose leaves hold up to eight entries. The tree nodes of all partitions
 * come from one list.
 *
 * Differences from the shipped DLL: the shipped list took its nodes from a
 * pool allocator (blocks of 200 nodes, kept until the process ends); this
 * one uses the standard allocator. The query statistics the shipped
 * partitions reset (and never counted) and the count of all entries (never
 * read) are gone.
 */

namespace
{
	typedef ISpatialPartition::Entry SpatialEntry;

	// A plane of the tree, with the operations of the BSP.
	struct Plane : public Geometry::Plane
	{
		// The side of an entry's sphere: 0 touching, 1 in front, 2 behind.
		int classify_entry(const Geometry::Sphere& sphere) const
		{
			return classify(sphere.center, sphere.radius);
		}

		bool between(const Geometry::Sphere& a, const Geometry::Sphere& b);
		void fit(const SpatialEntry* entries, int count);
		void choose(const SpatialEntry* entries, int count);
	};

	// How a plane divides a set of entries: how many it touches, has in front
	// and has behind.
	struct SplitTest
	{
		// No side has them all.
		bool valid() const
		{
			const unsigned int total = counts[0] + counts[1] + counts[2];
			return counts[0] < total && counts[1] < total && counts[2] < total;
		}

		// The lower the better: balanced, few touching.
		unsigned int score() const
		{
			if (!valid())
			{
				return 9999;
			}
			return abs(static_cast<int>(counts[2] - counts[1])) + 2 * counts[0];
		}

		void count(const Plane& p, const SpatialEntry* entries, int n)
		{
			plane = p;
			counts[0] = counts[1] = counts[2] = 0;
			for (int i = 0; i < n; i++)
			{
				++counts[plane.classify_entry(entries[i].sphere)];
			}
		}

		void count(const Plane& p, const std::vector<SpatialEntry>& entries)
		{
			count(p, entries.data(), static_cast<int>(entries.size()));
		}

		unsigned int counts[3];
		Plane plane;
	};

	// A node of the tree: a leaf has a null normal and up to eight entries
	// (the first free one ends them), a split node has a unit normal and
	// three children (touching / in front / behind).
	struct BspNode
	{
		BspNode() : child()
		{
			plane.normal = Vector(0.0f, 0.0f, 0.0f);
			plane.offset = 0.0f;
			memset(entries, 0, sizeof(entries));
		}

		bool is_split() const
		{
			return fabs(1.0 - plane.normal.magnitude_squared()) < 0.05;
		}

		bool full() const
		{
			return entries[7].object != nullptr;
		}

		unsigned int count() const
		{
			unsigned int i = 0;
			while (i < 8 && entries[i].object != nullptr)
			{
				i++;
			}
			return i;
		}

		int index_of(const IObjRW* object) const
		{
			const unsigned int n = count();
			for (unsigned int i = 0; i < n; i++)
			{
				if (entries[i].object == object)
				{
					return i;
				}
			}
			return -1;
		}

		bool add(const SpatialEntry& entry)
		{
			for (SpatialEntry& slot : entries)
			{
				if (slot.object == nullptr)
				{
					slot = entry;
					return true;
				}
			}
			return false;
		}

		// The last entry takes the place of the one removed.
		void remove(const IObjRW* object)
		{
			unsigned int n = count();
			for (unsigned int i = 0; i < n; i++)
			{
				if (entries[i].object == object)
				{
					entries[i] = entries[--n];
					entries[n].object = nullptr;
					break;
				}
			}
		}

		// The node holding the object.
		BspNode* find(const IObjRW* object)
		{
			if (index_of(object) != -1)
			{
				return this;
			}
			for (BspNode* node : child)
			{
				if (node)
				{
					if (BspNode* found = node->find(object))
					{
						return found;
					}
				}
			}
			return nullptr;
		}

		Plane plane;
		BspNode* child[3];
		SpatialEntry entries[8];
	};

	// The nodes of every BSP tree.
	std::list<BspNode> bsp_nodes;

	// A new empty node.
	BspNode* new_node()
	{
		bsp_nodes.emplace_back();
		return &bsp_nodes.back();
	}

	// The node back to the list.
	void release_node(BspNode* node)
	{
		for (auto it = bsp_nodes.begin(); it != bsp_nodes.end(); ++it)
		{
			if (node == &*it)
			{
				bsp_nodes.erase(it);
				break;
			}
		}
	}

	// The plane between a and b, just beyond a (along the old normal), facing
	// b.
	bool Plane::between(const Geometry::Sphere& a, const Geometry::Sphere& b)
	{
		const Vector dir = b.center - a.center;
		if (dir.magnitude_squared() > 0.001)
		{
			set(a.center + normal * (a.radius + 0.1f), dir);
			return true;
		}
		return false;
	}

	// Through the centre of the entries, facing their mean direction from it.
	void Plane::fit(const SpatialEntry* entries, int count)
	{
		Vector center(0.0f, 0.0f, 0.0f);
		for (int i = 0; i < count; i++)
		{
			center += entries[i].sphere.center;
		}
		center *= 1.0f / count;

		Vector dir;
		if (count == 2)
		{
			dir = (entries[0].sphere.center - center).normalize();
		}
		else
		{
			dir = Vector(0.0f, 0.0f, 0.0f);
			for (int i = 0; i < count; i++)
			{
				const Vector offset = entries[i].sphere.center - center;
				const float length = offset.magnitude();
				if (length > 0.01)
				{
					dir += offset * (1.0f / length);
				}
			}

			const float length = dir.magnitude();
			if (length > 0.25)
			{
				dir *= 1.0f / length;
			}
			else
			{
				dir = (entries[0].sphere.center - center).normalize();
			}
		}
		set(center, dir);
	}

	// fit, then the planes between pairs of entries are tried for a better
	// split. (As shipped: a perfect split ends only the inner loop.)
	void Plane::choose(const SpatialEntry* entries, int count)
	{
		fit(entries, count);

		SplitTest best;
		best.count(*this, entries, count);
		unsigned int best_score = best.score();
		if (best_score == 0)
		{
			return;
		}

		for (int i = 0; i < count; i++)
		{
			for (int j = i + 1; j < count; j++)
			{
				if (between(entries[i].sphere, entries[j].sphere))
				{
					SplitTest test;
					test.count(*this, entries, count);
					const unsigned int score = test.score();
					if (score < best_score)
					{
						best = test;
						best_score = score;
						if (score == 0)
						{
							break;
						}
					}
				}
			}
		}

		*this = best.plane;
	}

	// The sphere around a frustum: the larger of its two angles, its far
	// distance.
	Geometry::Sphere bounding_sphere(const Geometry::Frustum& frustum)
	{
		const float range = frustum.farDistance;
		const float angle = (std::max)(frustum.horizontalFov, frustum.verticalFov);
		const float half = static_cast<float>(tan(angle * 0.5) * frustum.farDistance);
		Geometry::Sphere sphere;
		float distance;

		if (range >= half)
		{
			distance = sphere.radius = (half * half + range * range) / (range + range);
		}
		else
		{
			sphere.radius = half;
			distance = frustum.farDistance;
		}

		sphere.center = frustum.transform.translation - frustum.transform.get_k() * distance;
		return sphere;
	}

	// A partition that keeps its entries in a vector.
	struct LinearPartition : public ISpatialPartition
	{
		~LinearPartition() override
		{
			clear();
		}

		int unknown04() override
		{
			return 0;
		}

		void clear() override
		{
			entries.resize(0);
		}

		void remove(IObjRW* object) override
		{
			entries.erase(std::remove_if(entries.begin(), entries.end(),
				[object](const Entry& entry) { return entry.object == object; }), entries.end());
		}

		void add(const Entry& entry) override
		{
			entries.push_back(entry);
		}

		void build(const Entry* list, unsigned int size) override
		{
			for (unsigned int i = 0; i < size; i++)
			{
				add(list[i]);
			}
		}

		unsigned int query(const Ray&, Result<0x800>&) override
		{
			return 0;
		}

		unsigned int query(const Sphere& sphere, Result<0x800>& result) override
		{
			for (const Entry& entry : entries)
			{
				const Vector offset = entry.sphere.center - sphere.center;
				const float r = entry.sphere.radius + sphere.radius;
				if (offset.magnitude_squared() < r * r)
				{
					result.add(entry.object);
				}
			}
			return result.count;
		}

		unsigned int query(const Geometry::Frustum&, Result<0x800>&) override
		{
			return 0;
		}

		void get_stats(Stats* stats) override
		{
			memset(stats, 0, sizeof(*stats));
		}

		std::vector<Entry> entries;
	};

	// A partition that keeps its entries in a tree of planes.
	struct BspPartition : public ISpatialPartition
	{
		BspPartition() : root(nullptr), count(0)
		{
		}

		~BspPartition() override
		{
			clear();
		}

		int unknown04() override
		{
			return 0;
		}

		void clear() override
		{
			if (root)
			{
				free_node(root);
				root = nullptr;
				count = 0;
			}
		}

		// The node and its subtree back to the list.
		void free_node(BspNode* node)
		{
			if (node)
			{
				if (node->is_split())
				{
					for (BspNode* child : node->child)
					{
						free_node(child);
					}
				}
				release_node(node);
			}
		}

		void remove(IObjRW* object) override
		{
			if (root == nullptr)
			{
				return;
			}
			if (BspNode* node = root->find(object))
			{
				node->remove(object);
			}
		}

		// A new tree starts with the plane x = 0.
		void add(const Entry& entry) override
		{
			if (!root)
			{
				root = new_node();
				root->plane.set(Vector(0.0f, 0.0f, 0.0f), Vector(1.0f, 0.0f, 0.0f));
			}
			insert(root, entry);
		}

		// The entry goes into the child of the node on its side.
		void add_below(BspNode* node, const Entry& entry)
		{
			const unsigned int side = node->plane.classify_entry(entry.sphere);
			if (node->child[side] != nullptr)
			{
				insert(node->child[side], entry);
			}
			else
			{
				BspNode* child = new_node();
				node->child[side] = child;
				child->add(entry);
				++count;
			}
		}

		// The entry goes into the node; a full leaf is split first.
		void insert(BspNode* node, const Entry& entry)
		{
			if (node->is_split())
			{
				add_below(node, entry);
				return;
			}

			if (!node->full())
			{
				node->add(entry);
				++count;
				return;
			}

			node->plane.choose(node->entries, 8);
			for (Entry& old_entry : node->entries)
			{
				add_below(node, old_entry);
				old_entry.object = nullptr;
				--count;
			}
			add_below(node, entry);
		}

		// An existing tree is kept: the entries are copied and dropped.
		void build(const Entry* list, unsigned int size) override
		{
			const std::vector<Entry> entries(list, list + size);
			if (root == nullptr)
			{
				root = new_node();
				build_node(root, entries);
			}
		}

		// The best plane through the centre of the entries, and the entries
		// on, in front of and behind it.
		Plane split(const std::vector<Entry>& entries, std::vector<Entry>& on, std::vector<Entry>& front, std::vector<Entry>& back)
		{
			const int n = static_cast<int>(entries.size());
			Vector sum(0.0f, 0.0f, 0.0f);
			for (const Entry& entry : entries)
			{
				sum += entry.sphere.center;
			}
			const Vector center = sum / static_cast<float>(n);

			int best = 9999;
			Plane plane;
			for (const Entry& entry : entries)
			{
				const Vector dir = entry.sphere.center - center;
				if (dir.magnitude_squared() < 0.05)
				{
					continue;
				}

				Plane p;
				p.set(center, dir);
				SplitTest test;
				test.count(p, entries);
				const int score = test.score();
				if (score < best)
				{
					best = score;
					plane = p;
					if (score == 0)
					{
						break;
					}
				}
			}

			for (const Entry& entry : entries)
			{
				switch (plane.classify_entry(entry.sphere))
				{
				case 1:
					front.push_back(entry);
					break;
				case 2:
					back.push_back(entry);
					break;
				default:
					on.push_back(entry);
					break;
				}
			}
			return plane;
		}

		// The tree below the node for the entries (more than eight: split).
		void build_node(BspNode* node, const std::vector<Entry>& entries)
		{
			if (entries.size() <= 8)
			{
				for (const Entry& entry : entries)
				{
					node->add(entry);
					++count;
				}
				return;
			}

			std::vector<Entry> on, front, back;
			node->plane = split(entries, on, front, back);
			for (const Entry& entry : on)
			{
				add_below(node, entry);
			}
			if (!front.empty())
			{
				node->child[1] = new_node();
				build_node(node->child[1], front);
			}
			if (!back.empty())
			{
				node->child[2] = new_node();
				build_node(node->child[2], back);
			}
		}

		unsigned int query(const Ray& ray, Result<0x800>& result) override
		{
			query(root, ray, result);
			return result.size();
		}

		// Where the ray crosses the plane, and the side it comes from.
		static bool intersect(const Ray& ray, const Plane& plane, Vector& hit, int& side)
		{
			float distance = plane.distance(ray.origin);
			float speed = dot_product(ray.direction, plane.normal);

			if (distance > 0.0f)
			{
				side = 1;
				speed = -speed;
			}
			else
			{
				side = 2;
				distance = -distance;
			}
			if (speed < 0.001)
			{
				return false;
			}

			const float t = distance / speed;
			if (t < 0.0f || t > ray.length)
			{
				return false;
			}
			hit = ray.origin + ray.direction * t;
			return true;
		}

		// Whether the ray passes through the sphere.
		static bool hits(const Ray& ray, const Geometry::Sphere& sphere)
		{
			Vector offset = sphere.center - ray.origin;
			const float distance = offset.magnitude();
			if (distance < sphere.radius)
			{
				return true;
			}

			offset /= distance;
			float t = dot_product(ray.direction, offset);
			if (t < 0.0f)
			{
				return false;
			}
			t *= distance;
			return distance * distance - t * t < sphere.radius * sphere.radius;
		}

		// The ray through the subtree: the touching child, then the part of
		// the ray on its side of the plane and the part beyond the plane.
		void query(BspNode* node, const Ray& ray, Result<0x800>& result)
		{
			if (!node)
			{
				return;
			}

			if (!node->is_split())
			{
				for (const Entry& entry : node->entries)
				{
					if (entry.object == nullptr)
					{
						break;
					}
					if (hits(ray, entry.sphere))
					{
						result.add(entry.object);
					}
				}
				return;
			}

			BspNode** child = node->child;
			if (child[0])
			{
				query(child[0], ray, result);
			}

			Vector hit;
			int side;
			if (!intersect(ray, node->plane, hit, side))
			{
				if (child[side])
				{
					query(child[side], ray, result);
				}
				return;
			}

			const int other = side ^ 3;
			if (child[side])
			{
				Ray part;
				part.origin = ray.origin;
				part.direction = ray.direction;
				part.length = (hit - ray.origin).magnitude();
				query(child[side], part, result);
			}
			if (child[other])
			{
				Ray part;
				part.origin = hit;
				part.direction = ray.direction;
				part.length = ray.length;
				query(child[other], part, result);
			}
		}

		unsigned int query(const Geometry::Frustum& frustum, Result<0x800>& result) override
		{
			return query(bounding_sphere(frustum), result);
		}

		unsigned int query(const Sphere& sphere, Result<0x800>& result) override
		{
			query(root, sphere, result);
			return result.size();
		}

		// The sphere through the subtree: down the touching children in a
		// loop, into the side children the sphere reaches.
		void query(BspNode* node, const Sphere& sphere, Result<0x800>& result)
		{
			if (node == nullptr)
			{
				return;
			}

			while (node->is_split())
			{
				const int side = node->plane.classify(sphere.center, sphere.radius);
				if (side == 0)
				{
					query(node->child[1], sphere, result);
					query(node->child[2], sphere, result);
				}
				else
				{
					query(node->child[side], sphere, result);
				}

				node = node->child[0];
				if (node == nullptr)
				{
					return;
				}
			}

			for (const Entry& entry : node->entries)
			{
				if (entry.object == nullptr)
				{
					break;
				}

				const Vector offset = entry.sphere.center - sphere.center;
				const float r = entry.sphere.radius + sphere.radius;
				if (offset.magnitude_squared() < r * r)
				{
					result.add(entry.object);
				}
			}
		}

		void get_stats(Stats* stats) override
		{
			memset(stats, 0, sizeof(*stats));
		}

		BspNode* root;
		unsigned int count;		// the entries in the tree
	};
}

ISpatialPartition::~ISpatialPartition()
{
}

// "BSP" or "Linear" ("QuadTree" is known, but not made).
ISpatialPartition* NewSpatial(const char* type)
{
	if (!_stricmp(type, "BSP"))
	{
		return new BspPartition;
	}
	if (!_stricmp(type, "Linear"))
	{
		return new LinearPartition;
	}
	return nullptr;
}

void FreeSpatial(ISpatialPartition* partition)
{
	delete partition;
}
