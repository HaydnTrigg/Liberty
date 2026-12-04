#pragma once

#ifndef DOCKDENIAL_DOCKDENIAL_H
#define DOCKDENIAL_DOCKDENIAL_H

#include "SpaceClasses.h"

/*
 * DockDenial.h
 *
 * What the files of DockDenial\ share and nothing else uses: SpaceSupport's
 * docking - the dock requests of the ships, the reservations of the docking
 * points and the queue of the ships waiting for one, the docking bays'
 * animations, the gates locked for players and for the NPCs, and what a wing
 * does when its leader docks. The shared part (the reservations, DockState,
 * the plain functions) is in SpaceClasses.h / ContentInternal.h.
 *
 * The answers to a dock request are the DOCK_HOST_RESPONSE numbers of
 * <Server/pub.h>, with 0 for a hostile target. The kinds of docking point
 * (pub::SpaceObj::TerminalInfo::type) are Common's TERMINAL_TYPE: berths
 * (and TERMINAL_UNNAMED_2) need a ship class that can use berths, the moors
 * one for the moor's size; any ship may use jump gates, jump holes and
 * airlock gates.
 */

// The answer for a hostile target.
const DOCK_HOST_RESPONSE DOCK_HOSTILE = static_cast<DOCK_HOST_RESPONSE>(0);

// The ship classes of a ship as a set.
inline VectorSet<unsigned int> GetClassSet(const NpcDirectives* ship)
{
	VectorSet<unsigned int> classes;
	classes.assign(ship->members.begin(), ship->members.end());
	return classes;
}

// Whether the ship is where it docks: near the docking point, within reach
// of a gate, or over the landing pad / on the approach line of a bay.
bool IsInDockRange(unsigned int system, const unsigned int& ship, const unsigned int& target, const int& index);

// Whether the object is locked for the ship: for a player's ship the gates
// locked for him, for a ship of the random population (or one not known) the
// gates locked for the NPCs.
bool IsDockLocked(unsigned int ship, unsigned int object);

// The players' ships in the wing of 'ship' the object is locked for stop
// following it.
void StopLockedFollowers(const unsigned int& ship, const unsigned int& object);

// A ship asks to dock with 'target' (CheckDock's answer; DOCK: the ship is
// not known). With PROCEED_DOCK the docking point is reserved for it.
int RequestDock(unsigned int system, const unsigned int& ship, const unsigned int& target, int& index, bool flag);

// The wing of a ship docking with a gate docks with it right away.
void DockFollowersAtOnce(const unsigned int& system, const unsigned int& ship, const unsigned int& target,
	const int& index);

// Whether the ship is a player's or a player's ship flies in its wing.
bool HasPlayerInGroup(SystemInfo* system, unsigned int ship);

// The kind of docking point (TERMINAL_TYPE) a ship of the classes uses at
// the object (TERMINAL_NONE: none).
int GetDockType(const unsigned int& object, VectorSet<unsigned int>& classes);

#endif // DOCKDENIAL_DOCKDENIAL_H
