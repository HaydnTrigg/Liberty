#pragma once

#ifndef LANCER_NN_NN_NAVMAP_H
#define LANCER_NN_NN_NAVMAP_H

#include <vector>

#include <x86math/3dMath.h>

#include <Server/FLNetTypes.h>

/*
 * nn/NN_NavMap.h
 *
 * The neural net's nav map as the rest of the client uses it: the grid
 * squares of a position, the zone at a point, the system the map is to show
 * when it opens next, the group's positions the server sends, and the flags
 * the best path's answer and the story star set for it.
 */

namespace Universe
{
	struct ISystem;
	struct IZone;
}

// The group members' positions the server sent (REQUEST_GROUP_POSITIONS),
// kept for the map: a docked member is put at its base, one within 128 of
// the origin on every axis is left out.
void NavMap_SetGroupPositions(const std::vector<GroupPosition>& positions);

// A position's square of the nav map's grid ("row, column" through string
// 0x54D), at most size characters.
void NavMap_GetGridSquare(const Vector& position, wchar_t* text, int size);

// The smallest zone of the system at the point - one with a name (named),
// one with an infocard (described), and unless any, one the player visited
// (nullptr: none).
const Universe::IZone* NavMap_FindZone(const Universe::ISystem* system, const Vector& position, bool named, bool described, bool any);

// A base name the map shows (false for 0 and ten fixed names).
bool NavMap_IsListedName(unsigned int name);

// The system the map is to show next - and the place in it - of a zone (zone)
// or of a system or an object of one, by the id.
void NavMap_SetPendingSystem(int id, bool zone);
// The map opened (its key event) while a system waits to be shown.
void NavMap_OpenPending();

// The neural net's map is open.
bool NavMap_IsOpen();

// Set from the best path's answer; the map shows its notice for 8 s.
extern bool bestPathFailed;

// The objectives changed (the story star): the map lists its rows again.
extern bool navMapObjectivesChanged;

#endif // LANCER_NN_NN_NAVMAP_H
