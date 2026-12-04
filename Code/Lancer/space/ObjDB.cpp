#include <list>
#include <vector>

#include <Common/CBeam.h>
#include <Common/CEqObj.h>
#include <Common/CObject.h>
#include <Common/CRemotePhysicsSimulation.h>
#include <Common/CShip.h>
#include <Common/CSimple.h>
#include <Common/Common.h>
#include <Common/IObjDB.h>
#include <Common/ISpatialPartition.h>
#include <Common/MetaList.h>
#include <Common/ObjectType.h>
#include <RendComp/ICamera.h>
#include <Server/FLNetTypes.h>
#include <Server/IServer.h>

#include "cmn/EngineCamera.h"
#include "network/ServerConnect.h"
#include "nn/Player.h"
#include "space/GameObject.h"
#include "space/ObjDB.h"
#include "space/ObjectList.h"
#include "space/StarSys.h"

/*
 * space/ObjDB.cpp
 *
 * The client's object database: one ObjectList per kind of object, the
 * large objects the camera draws from any distance, the spatial index of
 * the solars, and the remote physics of the other players' ships. Common.dll's
 * objects see the database as an IObjDB (clientObjDB).
 */

float objectRange = 10000.0f;

namespace
{
	// An object of a larger radius is large (drawn from any distance).
	const float LARGE_RADIUS = 200.0f;

	// The solars within this distance of the camera are updated each frame
	// (the large ones always).
	const float SOLAR_UPDATE_RANGE = 10000.0f;

	// The solar types in the spatial index: every one but the waypoints.
	const unsigned int SPATIAL_TYPES = OBJ_SOLARS;

	// The lists, by GameObject::kind (index 0 unused).
	ObjectList lists[OBJDB_OBJECT + 1];

	// The kinds in the order the lists are updated, emptied and cleaned (the
	// solars, which have their own update, among them).
	const int KIND_ORDER[] =
	{
		OBJDB_SHIP, OBJDB_BEAM, OBJDB_GUIDED, OBJDB_MINE, OBJDB_COUNTERMEASURE, OBJDB_SOLAR, OBJDB_OBJECT, OBJDB_LOOT,
		OBJDB_ASTEROID, OBJDB_DYNAMIC_ASTEROID
	};

	// The kinds IObjDB::traverse walks, with the object types each holds.
	struct TraverseList
	{
		unsigned int types;
		int kind;
	};

	const TraverseList TRAVERSE_ORDER[] =
	{
		{OBJ_SHIPS, OBJDB_SHIP},
		{OBJ_SOLARS, OBJDB_SOLAR},
		{OBJ_LOOT, OBJDB_LOOT},
		{OBJ_ASTEROID, OBJDB_ASTEROID},
		{OBJ_DYNAMIC_ASTEROID, OBJDB_DYNAMIC_ASTEROID},
		{OBJ_GUIDED, OBJDB_GUIDED},
		{OBJ_MINE, OBJDB_MINE},
		{OBJ_COUNTERMEASURE, OBJDB_COUNTERMEASURE},
		{OBJ_BULLET, OBJDB_BEAM},
	};

	// The list of a kind (null: no such kind).
	ObjectList* GetList(int kind)
	{
		return kind >= OBJDB_SHIP && kind <= OBJDB_OBJECT ? &lists[kind] : nullptr;
	}

	std::vector<GameObject*> largeObjects;

	// The solars' spatial index.
	ISpatialPartition* spatial = nullptr;

	// Another player's ship (multiplayer): its remote physics.
	struct RemoteObject
	{
		double time;					// its clock: the frames' times added up
		CShip* ship;
		CRemotePhysicsSimulation simulation;
	};

	std::list<RemoteObject*> remoteObjects;

	// The object of the id among the objects of a kind (null: none).
	GameObject* FindOfKind(unsigned int id, int kind)
	{
		for (GameObject* object = ObjDB_First(kind); object != nullptr; object = object->next)
		{
			if (object->get_id() == id)
			{
				return object;
			}
		}
		return nullptr;
	}

	// The object of the reputation among the objects of a kind (null: none).
	GameObject* FindOfVibe(unsigned int vibe, int kind)
	{
		for (GameObject* object = ObjDB_First(kind); object != nullptr; object = object->next)
		{
			if (static_cast<unsigned int>(CEqObj::cast(object->cobj)->vibe) == vibe)
			{
				return object;
			}
		}
		return nullptr;
	}

	// The client object of a Common.dll object among the objects of a kind.
	GameObject* FindCObjectOfKind(const CObject* cobject, int kind)
	{
		for (GameObject* object = ObjDB_First(kind); object != nullptr; object = object->next)
		{
			if (object->cobj == cobject)
			{
				return object;
			}
		}
		return nullptr;
	}
}

namespace Object
{
	// The client's object database as Common.dll's objects see it.
	struct IObjDBImpl : public IObjDB
	{
		IObjRW* traverse(Iterator& it) override;

		IObjRW* find_object(const unsigned int& id) override
		{
			return ObjDB_FindByID(id, OBJDB_ANY);
		}

		const Universe::ISystem* get_system() const override
		{
			return StarSys_GetCurrentSystem();
		}

		ISpatialPartition* get_spatial(unsigned int types) override
		{
			return (types & SPATIAL_TYPES) != 0 ? spatial : nullptr;
		}

		// The next object of the types in the list, when the iterator is in no
		// list or in this one: the iterator left on it, or (none left) out of
		// every list.
		static IObjRW* next_in(unsigned int types, ObjectList& objects, void*& node, void*& list);
	};

	IObjRW* IObjDBImpl::next_in(unsigned int types, ObjectList& objects, void*& node, void*& list)
	{
		if (list != nullptr && list != &objects)
		{
			return nullptr;
		}

		GameObject* cursor = static_cast<GameObject*>(node);
		GameObject* object;
		while ((object = objects.next(cursor)) != nullptr)
		{
			if ((CSimple::cast(object->cobj)->type & types) != 0)
			{
				break;
			}
		}
		if (object != nullptr)
		{
			node = cursor;
			list = &objects;
		}
		else
		{
			node = nullptr;
			list = nullptr;
		}
		return object;
	}

	IObjRW* IObjDBImpl::traverse(Iterator& it)
	{
		IObjRW* object = nullptr;
		for (const TraverseList& entry : TRAVERSE_ORDER)
		{
			if ((it.types & entry.types) != 0 && object == nullptr)
			{
				object = next_in(it.types, lists[entry.kind], it.node, it.list);
			}
		}
		return object;
	}
}

namespace
{
	Object::IObjDBImpl objDB;
}

IObjDB* clientObjDB = &objDB;

// ---- The large objects --------------------------------------------------------

bool ObjDB_IsLarge(GameObject* object)
{
	if (!(object->cobj->get_radius() > LARGE_RADIUS))
	{
		return false;
	}
	unsigned int type;
	object->get_type(type);
	return (type & OBJ_TRADELANE_RING) == 0;
}

GameObject* ObjDB_LargeObjects::first()
{
	it = largeObjects.begin();
	return it != largeObjects.end() ? *it : nullptr;
}

GameObject* ObjDB_LargeObjects::next()
{
	++it;
	return it != largeObjects.end() ? *it : nullptr;
}

bool ObjDB_IsLargeObject(GameObject* object)
{
	ObjDB_LargeObjects objects;
	for (GameObject* large = objects.first(); large != nullptr; large = objects.next())
	{
		if (large == object)
		{
			return true;
		}
	}
	return false;
}

// ---- The objects ----------------------------------------------------------------

void ObjDB_MoveBeams(float dt)
{
	for (GameObject* object = ObjDB_First(OBJDB_BEAM); object != nullptr; object = object->next)
	{
		CBeam::cast(object)->move(dt);
	}
}

void ObjDB_Add(GameObject* object, bool remote)
{
	if (object->kind == OBJDB_SOLAR)
	{
		if (ObjDB_IsLarge(object))
		{
			largeObjects.push_back(object);
		}
		lists[OBJDB_SOLAR].add(object);
		CSimple* simple = CSimple::cast(object);
		if (spatial != nullptr && (simple->type & SPATIAL_TYPES) != 0)
		{
			spatial->add(ISpatialPartition::Entry(object, simple->get_position(), simple->get_radius()));
		}
	}
	else if (ObjectList* list = GetList(object->kind))
	{
		list->add(object);
	}

	if (remote)
	{
		RemoteObject* entry = new RemoteObject;
		entry->ship = CShip::cast(object);
		entry->time = 0.0;
		remoteObjects.push_back(entry);
	}
}

void ObjDB_FreeSpatial()
{
	if (spatial != nullptr)
	{
		FreeSpatial(spatial);
		spatial = nullptr;
	}
}

void ObjDB_BuildSpatial()
{
	if (spatial != nullptr)
	{
		spatial->clear();
	}

	ObjectList& solars = lists[OBJDB_SOLAR];
	if (solars.count <= 0)
	{
		return;
	}

	if (spatial == nullptr)
	{
		spatial = NewSpatial("BSP");
		if (spatial == nullptr)
		{
			return;
		}
	}

	std::vector<ISpatialPartition::Entry> entries;
	entries.reserve(solars.count);
	GameObject* object = nullptr;
	while (solars.next(object) != nullptr)
	{
		unsigned int type;
		if (object->get_type(type) == 0 && (type & SPATIAL_TYPES) != 0)
		{
			entries.emplace_back(object, object->cobj->get_position(), object->cobj->get_radius());
		}
	}
	spatial->build(entries.data(), static_cast<unsigned int>(entries.size()));
}

GameObject* ObjDB_First(const int& kind)
{
	ObjectList* list = GetList(kind);
	return list != nullptr ? list->head : nullptr;
}

void ObjDB_Remove(GameObject* object)
{
	CShip* ship = CShip::cast(object);
	for (auto it = remoteObjects.begin(); it != remoteObjects.end(); ++it)
	{
		if ((*it)->ship == ship)
		{
			delete *it;
			remoteObjects.erase(it);
			break;
		}
	}

	ObjectList* list = GetList(object->kind);
	if (list == nullptr)
	{
		return;
	}
	list->remove(object);

	if (object->kind == OBJDB_SOLAR)
	{
		for (auto large = largeObjects.begin(); large != largeObjects.end(); ++large)
		{
			if (*large == object)
			{
				largeObjects.erase(large);
				break;
			}
		}

		unsigned int type;
		if (spatial != nullptr && object->get_type(type) == 0 && (type & SPATIAL_TYPES) != 0)
		{
			spatial->remove(object);
		}
	}
}

void ObjDB_RemoveAll(const MetaList<GameObject>* keep)
{
	// The other players' ships not kept lose their remote physics.
	auto it = remoteObjects.begin();
	while (it != remoteObjects.end())
	{
		bool kept = false;
		if (keep != nullptr)
		{
			MetaNode<GameObject>* node = nullptr;
			while (keep->traverse(node))
			{
				if (CShip::cast(node->data) == (*it)->ship)
				{
					kept = true;
					break;
				}
			}
		}
		if (!kept)
		{
			delete *it;
			it = remoteObjects.erase(it);
		}
		else
		{
			++it;
		}
	}

	for (int kind : KIND_ORDER)
	{
		if (kind == OBJDB_SOLAR)
		{
			largeObjects.clear();
		}
		lists[kind].remove_all(keep, true);
	}
	ObjDB_FreeSpatial();
}

void ObjDB_Update(float dt)
{
	for (int kind : KIND_ORDER)
	{
		if (kind != OBJDB_SOLAR)
		{
			lists[kind].update(dt);
			continue;
		}

		// The solars near the camera (the large ones among them only once),
		// then the large ones.
		if (spatial == nullptr)
		{
			continue;
		}

		ISpatialPartition::Result<0x800> result;
		spatial->query(ISpatialPartition::Sphere(GetCurrentCamera()->get_position(), SOLAR_UPDATE_RANGE), result);
		for (unsigned int i = 0; i < result.count; i++)
		{
			IObjRW* object = result[i];
			unsigned int type;
			if (!(object->cobject()->get_radius() > LARGE_RADIUS) || (object->get_type(type), (type & OBJ_TRADELANE_RING) != 0))
			{
				if (GameObject* game = dynamic_cast<GameObject*>(object))
				{
					game->update(dt);
				}
			}
		}

		for (GameObject* large : largeObjects)
		{
			large->update(dt);
		}
	}
}

void ObjDB_RemoveGone()
{
	for (int kind : KIND_ORDER)
	{
		lists[kind].remove_gone();
	}
}

void ObjDB_UpdateRemote(float dt)
{
	if (SinglePlayer())
	{
		return;
	}

	for (RemoteObject* remote : remoteObjects)
	{
		CShip* ship = remote->ship;
		remote->time += dt;
		remote->simulation.Doit(dt);
		const Vector& position = ship->get_position();
		Quaternion orientation(ship->get_orientation());

		if (remote->simulation.CheckForSync(GetCurrentCamera()->get_position(), position, orientation))
		{
			SSPObjUpdateInfo info;
			info.objID = ship->id;
			info.dir = orientation;
			info.pos = ship->get_position();
			info.timestamp = remote->time;
			info.throttle = ship->get_throttle();
			info.state = static_cast<char>(ship->behaviorID);
			g_pServer->SPObjUpdate(info, clientID);
			remote->simulation.RemoteUpdate(ship->get_position(), orientation, info.timestamp);
		}
	}
}

// ---- Lookups ----------------------------------------------------------------------

GameObject* ObjDB_FindByID(unsigned int id, int kind)
{
	if (IsNullID(id))
	{
		return nullptr;
	}
	if (kind != OBJDB_ANY)
	{
		return FindOfKind(id, kind);
	}

	for (int each : {OBJDB_SHIP, OBJDB_GUIDED, OBJDB_MINE, OBJDB_COUNTERMEASURE, OBJDB_LOOT, OBJDB_SOLAR})
	{
		if (GameObject* found = FindOfKind(id, each))
		{
			return found;
		}
	}
	return nullptr;
}

GameObject* ObjDB_FindByReputation(unsigned int id, int kind)
{
	if (IsNullID(id))
	{
		return nullptr;
	}
	if (kind != OBJDB_ANY)
	{
		return FindOfKind(id, kind);
	}

	GameObject* found = FindOfVibe(id, OBJDB_SHIP);
	return found != nullptr ? found : FindOfVibe(id, OBJDB_SOLAR);
}

GameObject* ObjDB_Find(const CObject* object)
{
	switch (object->objectClass)
	{
	case CObject::CGUIDED_OBJECT:
		return FindCObjectOfKind(object, OBJDB_GUIDED);
	case CObject::CBEAM_OBJECT:
		return FindCObjectOfKind(object, OBJDB_BEAM);
	case CObject::CMINE_OBJECT:
		return FindCObjectOfKind(object, OBJDB_MINE);
	case CObject::CCOUNTERMEASURE_OBJECT:
		return FindCObjectOfKind(object, OBJDB_COUNTERMEASURE);
	case CObject::COBJECT_MASK:
		return FindCObjectOfKind(object, OBJDB_OBJECT);
	case CObject::CSOLAR_OBJECT:
		return FindCObjectOfKind(object, OBJDB_SOLAR);
	case CObject::CLOOT_OBJECT:
		return FindCObjectOfKind(object, OBJDB_LOOT);
	case CObject::CSHIP_OBJECT:
		return FindCObjectOfKind(object, OBJDB_SHIP);
	case CObject::CASTEROID_OBJECT:
		return FindCObjectOfKind(object, OBJDB_ASTEROID);
	case CObject::CDYNAMICASTEROID_OBJECT:
		return FindCObjectOfKind(object, OBJDB_DYNAMIC_ASTEROID);
	default:
		return nullptr;
	}
}
