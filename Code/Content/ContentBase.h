#pragma once

#ifndef CONTENTBASE_H
#define CONTENTBASE_H

#include <stdlib.h>
#include <string.h>

#include <iterator>
#include <list>
#include <utility>
#include <vector>

#include <Common/Common.h>
#include <Core/LegacyCrt.h>
#include <Server/ControllerMessages.h>
#include <Server/pub.h>
#include <x86math/3dMath.h>

#include "IDLL.h"

/*
 * ContentBase.h
 *
 * The ground floor of Content.dll's private headers; every other one includes
 * it. It holds what the whole library shares and that needs no content class:
 *
 *	- the constants: the reputation thresholds, the range of a mission's
 *	  difficulty, the ship class ids, the id that means "every one";
 *	- the parameters the story hands its missions (pub::Controller::Create)
 *	  and the owner the missions report to;
 *	- RefCounted, the reference counted base of the content objects, with its
 *	  pointer RefPtr and its owning list RefList;
 *	- the container helpers: VectorSet (a vector used as a set), weighted_list,
 *	  CountedSet, the random picks, the name tables of the INI readers;
 *	- Singleton, GuideWaypoint (one leg of a route through a system);
 *	- <Core/LegacyCrt.h>: LegacyAtoi, LegacyFtol, LegacyExponent for ids read from text and
 *	  numbers written into save games.
 */

class Mission;
class MissionPlayer;
class MPlayer;
class NpcDirective;
class NpcDirectives;
class NpcShip;
class ObjDistance;
class PlayerShip;
class SystemInfo;
struct BaseInfo;
struct Formation;
struct NpcShipInfo;
struct SystemZone;
struct TradeLane;
struct TradeLaneRing;

// The id 0 where an id means "every one" or "none": a message to it goes to
// every controller, a query for it covers every system, a dock target of 0 is
// no dock.
const unsigned int ALL_OBJECTS = 0;

// The reputation scale and its thresholds: an attitude of REP_HOSTILE or less
// is an enemy, REP_FRIENDLY or more a friend; ATTITUDE_NEUTRAL_MIN ..
// ATTITUDE_NEUTRAL_MAX is neutral (GetAttitude's flags).
const float REP_HOSTILE_MAXIMUM = -1.0f;
const float REP_HOSTILE = -0.6f;
const float ATTITUDE_NEUTRAL_MIN = -0.2f;
const float REP_NEUTRAL = 0.0f;
const float ATTITUDE_NEUTRAL_MAX = 0.2f;
const float REP_FRIENDLY = 0.6f;
const float REP_FRIEND_MAXIMUM = 1.0f;

// The range of a mission's difficulty.
const float DIFFICULTY_MIN = 0.0f;
const float DIFFICULTY_MAX = 100.0f;

inline float ClampDifficulty(float difficulty)
{
	if (difficulty < DIFFICULTY_MIN)
	{
		return DIFFICULTY_MIN;
	}
	if (difficulty > DIFFICULTY_MAX)
	{
		return DIFFICULTY_MAX;
	}
	return difficulty;
}

// The ship classes of missions\shipclasses.ini the code asks for by name.
inline const unsigned int SHIPCLASS_ANY = CreateID("any");
inline const unsigned int SHIPCLASS_HOUSE_FIGHTERS = CreateID("house_fighters");
inline const unsigned int SHIPCLASS_FIGHTERS = CreateID("fighters");
inline const unsigned int SHIPCLASS_FREIGHTERS = CreateID("freighters");
inline const unsigned int SHIPCLASS_SMALL_SHIPS = CreateID("small_ships");
inline const unsigned int SHIPCLASS_CAPITALS = CreateID("capitals");
inline const unsigned int SHIPCLASS_TRANSPORTS = CreateID("transports");
inline const unsigned int SHIPCLASS_MERCHANTS = CreateID("merchants");
inline const unsigned int SHIPCLASS_UTILITY_SHIPS = CreateID("utility_ships");
inline const unsigned int SHIPCLASS_LARGE_SHIPS = CreateID("large_ships");
inline const unsigned int SHIPCLASS_FIGHTER = CreateID("fighter");
inline const unsigned int SHIPCLASS_FREIGHTER = CreateID("freighter");
inline const unsigned int SHIPCLASS_CLASS_FIGHTER = CreateID("class_fighter");
inline const unsigned int SHIPCLASS_CAN_USE_BERTHS = CreateID("can_use_berths");
inline const unsigned int SHIPCLASS_CAN_USE_SMALL_MOORS = CreateID("can_use_small_moors");
inline const unsigned int SHIPCLASS_CAN_USE_MEDIUM_MOORS = CreateID("can_use_medium_moors");
inline const unsigned int SHIPCLASS_CAN_USE_LARGE_MOORS = CreateID("can_use_large_moors");

// ---- The story missions -------------------------------------------------

// What a story mission reports to its owner (MissionOwner::mission_event).
enum MissionOwnerEvent
{
	MISSION_EVENT_STATE = 1,			// the mission set the story state 'state'
	MISSION_EVENT_END = 3,				// the mission ended in 'state'
};

// What a story mission reports to (Story): a MissionOwnerEvent and the story
// state; 'mission' is the mission's controller.
class MissionOwner
{
public:
	virtual void mission_event(int event, int state, unsigned int mission) = 0;
};

// What Story creates a story mission with (CreateInstance's third argument
// for Mission_01a .. Mission_13).
struct MissionCreateParms : public pub::Controller::CreateParms
{
	unsigned int client;				// the player
	MissionOwner* owner;
};

// ... and GenericMission, which runs the mission file it is given.
struct GenericMissionCreateParms : public MissionCreateParms
{
	char file[64];
};

// ---- Timer ids ----------------------------------------------------------

// The source of the ids of the content objects' timers (pub::SetTimer); it
// starts at 1.
extern unsigned int g_next_timer_id;

inline unsigned int NextTimerId()
{
	return g_next_timer_id++;
}

// ---- Reference counting -------------------------------------------------

// The reference counted base of the content objects: a new object has one
// reference; the last Release deletes it. (Copies copy the count, as
// shipped.)
class RefCounted
{
public:
	RefCounted() : refCount(1)
	{
	}

	// The new count.
	virtual int AddRef()
	{
		return ++refCount;
	}

	// The count left.
	virtual int Release()
	{
		const int count = --refCount;
		if (count == 0)
		{
			delete this;
		}
		return count;
	}

	virtual ~RefCounted()
	{
	}

	int refCount;
};

// A counted reference to a RefCounted object.
template <class T>
class RefPtr
{
public:
	RefPtr() : object(nullptr)
	{
	}

	RefPtr(T* p) : object(p)
	{
		if (object != nullptr)
		{
			object->AddRef();
		}
	}

	RefPtr(const RefPtr<T>& other) : object(other.object)
	{
		if (object != nullptr)
		{
			object->AddRef();
		}
	}

	~RefPtr()
	{
		release();
	}

	void release()
	{
		if (object != nullptr)
		{
			object->Release();
			object = nullptr;
		}
	}

	T* operator->() const
	{
		return object;
	}

	// Takes a reference to an object of a derived class. (As shipped: the new
	// object must not be null.)
	template <class U>
	RefPtr<T>& operator=(const RefPtr<U>& other)
	{
		if (object != other.object)
		{
			release();
			object = other.object;
			object->AddRef();
		}
		return *this;
	}

	RefPtr<T>& operator=(const RefPtr<T>& other)
	{
		release();
		object = other.object;
		if (object != nullptr)
		{
			object->AddRef();
		}
		return *this;
	}

	RefPtr<T>& operator=(T* other)
	{
		if (object != other)
		{
			release();
			object = other;
			if (object != nullptr)
			{
				object->AddRef();
			}
		}
		return *this;
	}

	T* object;
};

// A list of counted references: it holds one reference to each item and
// releases them when it is cleared or destroyed.
class RefList
{
public:
	typedef std::list<RefCounted*>::iterator iterator;

	RefList()
	{
	}

	RefList(const RefList& other)
	{
		*this = other;
	}

	~RefList()
	{
		release_all();
	}

	RefList& operator=(const RefList& other)
	{
		release_all();
		items = other.items;
		for (iterator it = begin(); it != end(); ++it)
		{
			(*it)->AddRef();
		}
		return *this;
	}

	void release_all()
	{
		for (iterator it = begin(); it != end(); ++it)
		{
			(*it)->Release();
		}
		items.clear();
	}

	iterator begin()
	{
		return items.begin();
	}

	iterator end()
	{
		return items.end();
	}

	void add(RefCounted* item)
	{
		items.push_back(item);
		item->AddRef();
	}

	std::list<RefCounted*> items;
};

// ---- Containers ---------------------------------------------------------

// A vector used as a set: insert adds a value only if it is not there yet
// (a linear search, in insertion order).
template <class T>
class VectorSet : public std::vector<T>
{
public:
	typedef typename std::vector<T>::iterator iterator;
	typedef typename std::vector<T>::const_iterator const_iterator;

	iterator find(const T& value)
	{
		for (iterator it = this->begin(); it != this->end(); ++it)
		{
			if (*it == value)
			{
				return it;
			}
		}
		return this->end();
	}

	const_iterator find(const T& value) const
	{
		for (const_iterator it = this->begin(); it != this->end(); ++it)
		{
			if (*it == value)
			{
				return it;
			}
		}
		return this->end();
	}

	bool contains(const T& value) const
	{
		return find(value) != this->end();
	}

	// Where the value is and whether it was added.
	std::pair<iterator, bool> insert(const T& value)
	{
		iterator it = find(value);
		if (it != this->end())
		{
			return std::pair<iterator, bool>(it, false);
		}
		this->push_back(value);
		return std::pair<iterator, bool>(this->end() - 1, true);
	}

	// Inserts each value of [first, last) (of another set).
	void insert(const_iterator first, const_iterator last)
	{
		for (; first != last; ++first)
		{
			insert(*first);
		}
	}

	// Removes the value; how many were removed (0 or 1).
	int remove(const T& value)
	{
		iterator it = find(value);
		if (it == this->end())
		{
			return 0;
		}
		this->erase(it);
		return 1;
	}
};

// The values both sets have.
template <class T>
VectorSet<T> Intersection(const VectorSet<T>& a, const VectorSet<T>& b)
{
	VectorSet<T> result;
	for (typename VectorSet<T>::const_iterator it = a.begin(); it != a.end(); ++it)
	{
		if (b.contains(*it))
		{
			result.insert(*it);
		}
	}
	return result;
}

// A list of (value, weight) pairs with a pick by weight: the list form of
// Common's weighted_vector.
template <class T>
class weighted_list : public std::list<std::pair<T, float>>
{
public:
	typedef std::list<std::pair<T, float>> base;
	typedef typename base::iterator iterator;

	// A value picked at random by weight; end() when the weights add up to 0.
	iterator Pick()
	{
		float sum = 0.0f;
		for (iterator it = this->begin(); it != this->end(); ++it)
		{
			sum += it->second;
		}
		if (sum == 0.0f)
		{
			return this->end();
		}

		const float pick = rand() * (1.0f / 32768.0f) * sum;
		sum = 0.0f;
		for (iterator it = this->begin(); it != this->end(); ++it)
		{
			sum += it->second;
			if (pick <= sum)
			{
				return it;
			}
		}
		return this->end();
	}
};

// A key and how often it is in use (the elements of a CountedSet).
template <class K>
struct CountedKey
{
	CountedKey(const K& key) : key(key), count(1)
	{
	}

	bool operator==(const CountedKey<K>& other) const
	{
		return key == other.key;
	}

	K key;
	int count;
};

// The keys in use, each with its use count.
template <class K>
class CountedSet : public VectorSet<CountedKey<K>>
{
public:
	typedef typename VectorSet<CountedKey<K>>::iterator iterator;

	// One use more (a new key starts at 1); the key and its count.
	std::pair<iterator, int> add(const K& key)
	{
		iterator it = this->find(CountedKey<K>(key));
		if (it != this->end())
		{
			const int count = ++it->count;
			return std::pair<iterator, int>(it, count);
		}
		it = this->insert(CountedKey<K>(key)).first;
		return std::pair<iterator, int>(it, it->count);
	}

	// One use more (a new key starts at 1).
	void use(const K& key)
	{
		add(key);
	}

	// One use less of an element; it goes when it is not used any more.
	void remove(const CountedKey<K>& value)
	{
		iterator it = this->find(value);
		if (it != this->end() && --it->count == 0)
		{
			this->erase(it);
		}
	}

	// One use less of a key (it goes when it is not used any more); the uses
	// left in '*left' if it is given. False if the key is not in use.
	bool release(const K& key, int* left)
	{
		iterator it = this->find(CountedKey<K>(key));
		if (it == this->end())
		{
			if (left != nullptr)
			{
				*left = 0;
			}
			return false;
		}

		it->count--;
		if (left != nullptr)
		{
			*left = it->count;
		}
		if (it->count == 0)
		{
			this->erase(it);
		}
		return true;
	}
};

// ---- Random picks -------------------------------------------------------

// A random number in [0, 1) (a float's precision).
inline double RandomFraction()
{
	return rand() * (1.0f / 32768.0f);
}

// True with the probability 'chance'.
inline bool RandomChance(float chance)
{
	return rand() * (1.0f / 32768.0f) < chance;
}

// A random number from 'lo' to 'hi'.
inline float RandomBetween(float lo, float hi)
{
	return (hi - lo) * (rand() * (1.0f / 32768.0f)) + lo;
}

// A random index in [0, max].
inline int RandomIndexUpTo(int max)
{
	return max == 0 ? 0 : rand() * (max + 1) / 0x8000;
}

// A random index in [0, n).
inline int RandomIndex(int n)
{
	return n * rand() / (RAND_MAX + 1);
}

// A random number in [min, max].
inline unsigned int RandomRange(int min, int max)
{
	return min + (max - min + 1) * rand() / 0x8000;
}

// A random element of a container; end() when it is empty.
template <class C>
typename C::iterator RandomElement(C& c)
{
	if (c.empty())
	{
		return c.end();
	}
	typename C::iterator it = c.begin();
	std::advance(it, RandomIndexUpTo(static_cast<int>(c.size()) - 1));
	return it;
}

// ---- Name tables --------------------------------------------------------

// A name of an INI value and its number (the story states, the vignette
// enumerations, the solar kinds ...).
struct NamedValue
{
	const char* name;
	int value;
};

// The value of a name in a table of 'count' entries (case is ignored; null
// names are skipped). False, and 'value' unchanged, for an unknown name.
template <class V>
bool FindNamedValue(const NamedValue* table, unsigned int count, const char* name, V& value)
{
	for (unsigned int i = 0; i < count; i++)
	{
		if (table[i].name != nullptr && _stricmp(name, table[i].name) == 0)
		{
			value = static_cast<V>(table[i].value);
			return true;
		}
	}
	return false;
}

// ---- Singleton ----------------------------------------------------------

// A class with one live instance at a time, which T::ms_Singleton points to.
template <class T>
class Singleton
{
public:
	Singleton()
	{
		ms_Singleton = static_cast<T*>(this);
	}

	~Singleton()
	{
		ms_Singleton = nullptr;
	}

	static inline T* ms_Singleton = nullptr;
};

// ---- Routes -------------------------------------------------------------

// One leg of a route through a system: kind 0 a trade lane, entered at
// 'start' through 'start_ring' and left at 'end' through 'end_ring'; kind 1 a
// straight flight to 'end'.
struct GuideWaypoint
{
	GuideWaypoint() : kind(1), start_ring(0), end_ring(0)
	{
	}

	GuideWaypoint(const Vector& from, const Vector& to) : kind(1), start(from), end(to), start_ring(0), end_ring(0)
	{
	}

	int kind;
	Vector start;
	Vector end;
	unsigned int start_ring;
	unsigned int end_ring;
};

#endif // CONTENTBASE_H
