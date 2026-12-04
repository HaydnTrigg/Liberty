#include <stdlib.h>
#include <string.h>

#include <memory>
#include <vector>

#include <Common/INI_Reader.h>
#include <Common/TString.h>
#include <DACOM/DACOM.h>
#include <DALib/DALib.h>
#include <RP9/RenderPipeline.h>

#include "space/GameLit.h"

/*
 * space/gamelit.cpp
 *
 * The game's lights (GameLight): EngineLights from a heap of their own,
 * reference counted, that follow an engine instance or move with a velocity
 * and can play a light animation. An animation ([LightAnim]: frames of a
 * colour and a range over time) is copied by each light that plays it into a
 * buffer it borrows from the animation and gives back when it stops.
 *
 * The lights that are on are kept in GameLight::lights and, each frame, in a
 * quadtree of their circles on the x / z plane, which the terrain and the
 * system's objects ask for the lights near a point (GameLight_Find, the
 * largest first).
 */

namespace Light
{
	// A frame of a light animation ([LightAnim] frame = time, r, g, b, range).
	struct AnimFrame
	{
		float time;
		RGB color;
		float range;				// the light's range scaled (0.01 at least)
		int last;					// -1: the last frame (the light goes off at its time)
	};

	// A [LightAnim] section: its frames, and the buffers (a copy of the frames
	// each) the lights that play it borrow.
	struct AnimationArch
	{
		~AnimationArch()
		{
			for (AnimFrame* buffer : buffers)
			{
				free(buffer);
			}
		}

		// A buffer for a copy of the frames: one a light gave back, or a new one.
		AnimFrame* get_buffer()
		{
			if (!buffers.empty())
			{
				AnimFrame* buffer = buffers.front();
				buffers.erase(buffers.begin());
				return buffer;
			}
			return static_cast<AnimFrame*>(malloc(frames.size() * sizeof(AnimFrame)));
		}

		void give_back(AnimFrame* buffer)
		{
			buffers.push_back(buffer);
		}

		TString<32> name;
		std::vector<AnimFrame> frames;
		std::vector<AnimFrame*> buffers;	// those no light has
	};
}

Heap GameLight::heap(sizeof(GameLight), -1);
GameLightList GameLight::lights;

// The quadtree of the lights that are on: their circles on the x / z plane
// (whole units), each in the nodes whose quadrants it overlaps down to the
// smallest that holds it; 256 nodes and 256 entries at most.
struct LightTree
{
	struct Entry
	{
		Entry* next;				// the node's
		GameLight* light;
		int x;
		int z;
		int radius;
	};

	struct Node
	{
		Node* child[4];				// x+ z-, x- z-, x+ z+, x- z+ (the free nodes are linked through child[0])
		Entry* entries;
		int x;						// the centre
		int z;
		int half;					// half the side
	};

	LightTree()
	{
		size = 36000;
		clear();
	}

	void clear()
	{
		root.child[0] = nullptr;
		root.child[1] = nullptr;
		root.child[2] = nullptr;
		root.child[3] = nullptr;
		root.entries = nullptr;
		root.x = 0;
		root.z = 0;
		root.half = size / 2;

		freeEntries = nullptr;
		for (int i = 0; i < 256; i++)
		{
			entries[i].next = freeEntries;
			freeEntries = &entries[i];
		}

		freeNodes = nullptr;
		for (int i = 0; i < 256; i++)
		{
			nodes[i].child[0] = freeNodes;
			freeNodes = &nodes[i];
		}
	}

	// A node from the free ones, without children or entries (null: none left).
	Node* new_node()
	{
		Node* node = freeNodes;
		if (node)
		{
			freeNodes = node->child[0];
			node->child[0] = nullptr;
			node->child[1] = nullptr;
			node->child[2] = nullptr;
			node->child[3] = nullptr;
			node->entries = nullptr;
		}
		return node;
	}

	// The node's child of a quadrant (dx, dz: the quadrant's side, -1 or 1),
	// made if it has none (null: no node left).
	Node* get_child(Node* node, int index, int dx, int dz)
	{
		Node* child = node->child[index];
		if (!child)
		{
			child = new_node();
			if (!child)
			{
				return nullptr;
			}
			node->child[index] = child;
			child->half = node->half / 2;
			child->x = node->x + dx * child->half;
			child->z = node->z + dz * child->half;
		}
		return child;
	}

	// Into the node, or into each of its children the entry's circle overlaps
	// while they can hold it.
	void insert(Node* node, const Entry& entry)
	{
		if (node->half >= entry.radius)
		{
			const int radius = entry.radius;
			const int dx = entry.x - node->x;
			const int dz = entry.z - node->z;
			if (dx < radius)
			{
				if (dz < radius)
				{
					if (Node* child = get_child(node, 1, -1, -1))
					{
						insert(child, entry);
					}
				}
				if (-dz < radius)
				{
					if (Node* child = get_child(node, 3, -1, 1))
					{
						insert(child, entry);
					}
				}
			}
			if (-dx < radius)
			{
				if (dz < radius)
				{
					if (Node* child = get_child(node, 0, 1, -1))
					{
						insert(child, entry);
					}
				}
				if (-dz < radius)
				{
					if (Node* child = get_child(node, 2, 1, 1))
					{
						insert(child, entry);
					}
				}
			}
		}
		else if (Entry* e = freeEntries)
		{
			freeEntries = e->next;
			*e = entry;
			e->next = node->entries;
			node->entries = e;
		}
	}

	// The nodes with entries that the area's circle overlaps; their number.
	int collect(Node** found, Node* node, const Entry& area)
	{
		if (!node)
		{
			return 0;
		}

		int count = 0;
		if (node->entries)
		{
			found[count++] = node;
		}

		const int dx = area.x - node->x;
		const int dz = area.z - node->z;
		const int radius = area.radius;
		if (dx < radius)
		{
			if (dz < radius)
			{
				count += collect(found + count, node->child[1], area);
			}
			if (-dz < radius)
			{
				count += collect(found + count, node->child[3], area);
			}
		}
		if (-dx < radius)
		{
			if (dz < radius)
			{
				count += collect(found + count, node->child[0], area);
			}
			if (-dz < radius)
			{
				count += collect(found + count, node->child[2], area);
			}
		}
		return count;
	}

	Entry entries[256];
	Entry* freeEntries;
	Node nodes[256];
	Node* freeNodes;
	Node root;
	int size;						// the root's side
};

static LightTree tree;

// The light animations.
static std::vector<std::unique_ptr<Light::AnimationArch>> animations;

GameLightList::GameLightList()
{
	count = 0;
	head = nullptr;
	tail = nullptr;
}

void GameLightList::add(GameLight* light)
{
	light->prev = tail;
	if (tail)
	{
		tail->next = light;
	}
	else
	{
		head = light;
	}
	tail = light;
	light->next = nullptr;
	count++;
}

void GameLightList::remove(GameLight* light)
{
	if (!light->prev)
	{
		head = light->next;
		if (head)
		{
			head->prev = nullptr;
		}
		else
		{
			tail = nullptr;
		}
	}
	else if (!light->next)
	{
		tail = light->prev;
		if (tail)
		{
			tail->next = nullptr;
		}
	}
	else
	{
		light->prev->next = light->next;
		light->next->prev = light->prev;
	}
	light->next = nullptr;
	light->prev = nullptr;
	count--;
}

bool GameLightList::traverse(GameLight*& light) const
{
	light = light ? light->next : head;
	return light != nullptr;
}

void GameLightAnimation::start(Light::AnimationArch* animation, float lightRange, float rangeScale, float timeScale, float startTime)
{
	stop();

	arch = animation;
	frames = arch->get_buffer();
	count = static_cast<int>(arch->frames.size());
	for (int i = 0; i < count; i++)
	{
		frames[i] = arch->frames[i];
		frames[i].time *= timeScale;
		frames[i].range *= rangeScale;
	}

	time = startTime;
	range = lightRange;
	frame = 0;
	if (frames[count - 1].time <= time)
	{
		frame = -1;
		return;
	}
	for (int i = 0; i < count; i++)
	{
		if (frames[i].time < time)
		{
			frame = i;
		}
	}
}

void GameLightAnimation::update(float seconds, GameLight* light)
{
	if (!frames || frame < 0)
	{
		return;
	}

	time += seconds;
	if (time >= frames[count - 1].time)
	{
		frame = -1;
	}
	else
	{
		for (int i = frame; i < count; i++)
		{
			if (time > frames[i].time)
			{
				frame = i;
			}
		}
	}

	if (frame != -1)
	{
		const Light::AnimFrame& from = frames[frame];
		const Light::AnimFrame& to = frames[frame + 1];
		const float t = (time - from.time) / (to.time - from.time);
		RGB color = from.color;
		color.r = static_cast<U8>(color.r + (to.color.r - from.color.r) * t);
		color.g = static_cast<U8>(color.g + (to.color.g - from.color.g) * t);
		color.b = static_cast<U8>(color.b + (to.color.b - from.color.b) * t);
		light->set_color(color);
		light->set_falloff((from.range + (to.range - from.range) * t) * range);
	}
	else if (frames[count - 1].last == -1)
	{
		light->stop_animation();
	}
	else
	{
		light->set_color(frames[count - 1].color);
		light->set_falloff(frames[count - 1].range * range);
	}
}

void GameLightAnimation::stop()
{
	if (arch)
	{
		arch->give_back(frames);
		frames = nullptr;
		arch = nullptr;
	}
}

GameLight::GameLight() : EngineLight(INVALID), refs(1), instance(-1), velocity(0.0f, 0.0f, 0.0f)
{
}

GameLight::~GameLight()
{
	anim.stop();
}

void* GameLight::operator new(size_t size)
{
	if (size != sizeof(GameLight))
	{
		return malloc(size);
	}
	return heap.Malloc();
}

bool GameLight::enable()
{
	bool enabled = on;
	if (!enabled)
	{
		enabled = EngineLight::enable();
		if (enabled)
		{
			lights.add(this);
			refs++;
		}
	}
	return enabled;
}

void GameLight::disable()
{
	if (on)
	{
		EngineLight::disable();
		lights.remove(this);
		release();
	}
}

void GameLight::set_velocity(const Vector& v)
{
	velocity = v;
}

void GameLight::attach(INSTANCE_INDEX index, const Transform& t)
{
	instance = index;
	offset = t;
	set_transform(DALib::Engine->get_transform(instance) * offset);
	velocity.set(0.0f, 0.0f, 0.0f);
}

void GameLight::update(float seconds)
{
	if (on)
	{
		if (instance != -1)
		{
			set_transform(DALib::Engine->get_transform(instance) * offset);
		}
		else
		{
			set_position(transform.translation + velocity * seconds);
		}
		if (anim.frames)
		{
			anim.update(seconds, this);
		}
	}
}

bool GameLight::play(Light::AnimationArch* arch, float rangeScale, float timeScale, float time)
{
	if (arch == nullptr || arch->frames.empty())
	{
		return false;
	}
	anim.start(arch, get_range(), rangeScale, timeScale, time);
	const bool playing = anim.frames != nullptr;
	if (playing)
	{
		refs++;
	}
	return playing;
}

void GameLight::stop_animation()
{
	if (anim.frames)
	{
		anim.stop();
		disable();
		release();
	}
}

void GameLight::read(INI_Reader& ini)
{
	while (ini.read_value())
	{
		EngineLight::read(ini.get_name_ptr(), ini.get_value_string());
	}
	enable();
}

int GameLight::addref()
{
	return ++refs;
}

int GameLight::release()
{
	const int result = --refs;
	if (result <= 0)
	{
		delete this;
	}
	return result;
}

GameLight* GameLight_Create(const Vector& position, const RGB& color, float range)
{
	GameLight* light = new GameLight;
	light->set_type(EngineLight::POINT, true);
	light->set_position(position);
	light->set_color(color);
	light->set_falloff(range);
	if (!light->enable())
	{
		light->release();
		light = nullptr;
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: Could not load light of range %g", __FILE__, __LINE__,
			static_cast<double>(range));
	}
	return light;
}

void GameLight_ShrinkHeap()
{
	GameLight::heap.Shrink();
}

void GameLight_UpdateAll(float seconds)
{
	GameLight* next;
	for (GameLight* light = GameLight::lights.head; light; light = next)
	{
		next = light->next;
		light->update(seconds);
	}
}

void GameLight_ReleaseAll()
{
	GameLight* next;
	for (GameLight* light = GameLight::lights.head; light; light = next)
	{
		next = light->next;
		light->release();
	}
}

void GameLight_Restart()
{
	GameLightList held;
	GameLight* next;
	for (GameLight* light = GameLight::lights.head; light; light = next)
	{
		next = light->next;
		light->addref();
		light->stop_animation();
		light->disable();
		if (light->release())
		{
			held.add(light);
		}
	}
	for (GameLight* light = held.head; light; light = next)
	{
		next = light->next;
		held.remove(light);
		light->enable();
	}
}

void GameLight_BuildTree()
{
	tree.size = 200000;
	tree.clear();

	GameLight* light = nullptr;
	while (GameLight::lights.traverse(light))
	{
		if (light->on)
		{
			LightTree::Entry entry;
			entry.next = nullptr;
			entry.light = light;
			entry.x = static_cast<int>(light->transform.translation.x);
			entry.z = static_cast<int>(light->transform.translation.z);
			entry.radius = static_cast<int>(light->light.Range);
			tree.insert(&tree.root, entry);
		}
	}
}

void GameLight_ClearTree()
{
	tree.clear();
}

// The index of the light's entry in the list (-1: none).
static int FindEntry(LightTree::Entry** list, int count, GameLight* light)
{
	for (int i = 0; i < count; i++)
	{
		if (list[i]->light == light)
		{
			return i;
		}
	}
	return -1;
}

int GameLight_Find(EngineLight** lights, int max, const Vector& position, float radius, bool all)
{
	// The entries of the lights near the area, the largest first.
	LightTree::Entry* entries[256];
	LightTree::Node* found[257];		// the 256 pool nodes and the root
	int count = 0;

	LightTree::Entry area;
	area.x = static_cast<int>(position.x);
	area.z = static_cast<int>(position.z);
	area.radius = static_cast<int>(radius);

	const int nodes = tree.collect(found, &tree.root, area);
	for (int i = 0; i < nodes; i++)
	{
		for (LightTree::Entry* entry = found[i]->entries; entry; entry = entry->next)
		{
			if (FindEntry(entries, count, entry->light) != -1)
			{
				continue;
			}

			// Its place among the larger ones; the last falls out of a full list.
			const int r = entry->radius;
			int lo = 0;
			int hi = count;
			while (lo < hi)
			{
				const int mid = (lo + hi) / 2;
				if (r < entries[mid]->radius)
				{
					lo = mid + 1;
				}
				else
				{
					hi = mid;
				}
			}
			if (count < 256)
			{
				count++;
			}
			LightTree::Entry* e = entry;
			for (int k = hi; k < count; k++)
			{
				LightTree::Entry* t = entries[k];
				entries[k] = e;
				e = t;
			}
		}
	}

	// Those whose circle overlaps the area's.
	int n = 0;
	for (int m = 0; m < count && n < max; m++)
	{
		if (!all && entries[m]->light->flag)
		{
			continue;
		}
		const float dx = position.x - entries[m]->x;
		const float dz = position.z - entries[m]->z;
		const float r = entries[m]->radius + radius;
		if (dx * dx + dz * dz < r * r)
		{
			lights[n++] = entries[m]->light;
		}
	}

	// Those that reach it.
	int result = 0;
	for (int i = 0; i < n; i++)
	{
		EngineLight* light = lights[i];
		if (light->reaches(position, radius))
		{
			lights[result++] = light;
		}
	}
	return result;
}

void Light::LoadAnimations(const char* file)
{
	INI_Reader ini;
	if (!ini.open(file, false))
	{
		return;
	}

	while (ini.read_header())
	{
		if (!ini.is_header("LightAnim"))
		{
			continue;
		}

		auto arch = std::make_unique<AnimationArch>();
		while (ini.read_value())
		{
			if (ini.is_value("name"))
			{
				arch->name = ini.get_value_string();
			}
			else if (ini.is_value("frame"))
			{
				AnimFrame frame;
				frame.time = static_cast<float>(ini.value_num(0));
				frame.color.r = static_cast<U8>(ini.value_num(1));
				frame.color.g = static_cast<U8>(ini.value_num(2));
				frame.color.b = static_cast<U8>(ini.value_num(3));
				frame.range = static_cast<float>(ini.value_num(4));
				if (frame.range <= 0.0f)
				{
					frame.range = 0.01f;
				}
				frame.last = 0;
				arch->frames.push_back(frame);
			}
		}
		if (!arch->frames.empty())
		{
			arch->frames.back().last = -1;
		}
		animations.push_back(std::move(arch));
	}
}

void Light::FreeAnimations()
{
	animations.clear();
}

Light::AnimationArch* Light::FindAnimation(const char* name)
{
	for (const auto& arch : animations)
	{
		if (!_stricmp(arch->name, name))
		{
			return arch.get();
		}
	}
	return nullptr;
}
