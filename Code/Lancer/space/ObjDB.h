#pragma once

#ifndef LANCER_SPACE_OBJDB_H
#define LANCER_SPACE_OBJDB_H

#include <vector>

/*
 * space/ObjDB.h
 *
 * The client's object database (space/ObjDB.cpp): the client's objects of
 * space in one list per kind (GameObject::kind) - 1 the ships, 2 the solars,
 * 3 the beams, 4 the guided missiles, 5 the mines, 6 the countermeasures,
 * 7 the loot, 8 the asteroids, 9 the dynamic asteroids, 10 the plain
 * objects (a CObject of no other class: debris ...). The solars are
 * also in a spatial index built when the system is loaded, the large ones
 * (radius over 200, no trade lane ring) in a list of their own that the
 * camera draws from any distance. Another player's ship has its remote
 * physics here (multiplayer).
 *
 * Common.dll's objects reach the database through the IObjDB interface
 * clientObjDB (CSimple::CreateParms::objectDB).
 */

struct CObject;
struct GameObject;
struct IObjDB;

template <class T>
class MetaList;

// The client's database as Common.dll's objects see it.
extern IObjDB* clientObjDB;

// The distance from the camera within which the objects that are not large
// are drawn (10000).
extern float objectRange;

// The database's lists (GameObject::kind). OBJDB_ANY for ObjDB_FindByID /
// ObjDB_FindByReputation: every kind that has ids.
enum ObjDBKind : int
{
	OBJDB_ANY = 0,
	OBJDB_SHIP = 1,
	OBJDB_SOLAR = 2,
	OBJDB_BEAM = 3,
	OBJDB_GUIDED = 4,
	OBJDB_MINE = 5,
	OBJDB_COUNTERMEASURE = 6,
	OBJDB_LOOT = 7,
	OBJDB_ASTEROID = 8,
	OBJDB_DYNAMIC_ASTEROID = 9,
	OBJDB_OBJECT = 10
};

// ---- The objects -----------------------------------------------------------

// An object into the database: into the list of its kind; a solar also into
// the large objects and the spatial index; a remote one (another player's
// ship) gets its remote physics.
void ObjDB_Add(GameObject* object, bool remote);

// An object out of the database (not deleted).
void ObjDB_Remove(GameObject* object);

// Every object out of the database but those in 'keep' (the system is left;
// the others deleted).
void ObjDB_RemoveAll(const MetaList<GameObject>* keep);

// The objects that say they go taken out and deleted.
void ObjDB_RemoveGone();

// The first object of a kind (null: none, or no such kind); the others
// follow through GameObject::next.
GameObject* ObjDB_First(const int& kind);

// The object of an id among the objects of a kind - kind 0: the ships, then
// kinds 4, 5, 6, 7 and the solars (null: none, or no id).
GameObject* ObjDB_FindByID(unsigned int id, int kind);

// Kind 0: the ship, then the solar, of a reputation (a vibe); another kind:
// the object of an id among its objects (null: none, or no id).
GameObject* ObjDB_FindByReputation(unsigned int id, int kind);

// The client object of a Common.dll object (null: none).
GameObject* ObjDB_Find(const CObject* object);

// ---- Each frame -------------------------------------------------------------

// The objects updated: the solars only near the camera and the large ones,
// every object of the other kinds.
void ObjDB_Update(float dt);

// The beams moved.
void ObjDB_MoveBeams(float dt);

// (Multiplayer) the remote objects' physics run on; a ship out of step with
// its simulation is reported to the server and the simulation reset.
void ObjDB_UpdateRemote(float dt);

// ---- The spatial index and the large objects --------------------------------

// The spatial index of the solars (re)built (a system file read) / freed.
void ObjDB_BuildSpatial();
void ObjDB_FreeSpatial();

// The object is large: its radius over 200, and no trade lane ring.
bool ObjDB_IsLarge(GameObject* object);

// The object is one of the large objects of the database.
bool ObjDB_IsLargeObject(GameObject* object);

// The large objects one after the other (first, then next until null).
struct ObjDB_LargeObjects
{
	GameObject* first();
	GameObject* next();

	std::vector<GameObject*>::const_iterator it;
};

#endif // LANCER_SPACE_OBJDB_H
