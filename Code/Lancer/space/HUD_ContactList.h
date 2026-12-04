#pragma once

#ifndef LANCER_SPACE_HUD_CONTACTLIST_H
#define LANCER_SPACE_HUD_CONTACTLIST_H

/*
 * space/HUD_ContactList.h
 *
 * What other objects use of the HUD's contact list (space/HUD_ContactList.cpp,
 * HUD.ini's [ContactList]): the player's waypoints and the mission's
 * objectives chosen from it, and the scanner range of a ship without a
 * scanner.
 */

// A waypoint of the player's chosen: its object targeted, else the waypoint
// shown (space/HUD_Waypoint.h).
void ContactList_ShowWaypoint(int index);

// An objective chosen: the object it names targeted, else its location
// shown.
void ContactList_ShowObjective(int index);

// The object of the id is the first waypoint's or the first objective's, or
// the HUD's waypoint is at either.
bool ContactList_IsWaypointOrObjective(unsigned int id);

// The objectives changed (nn/NN_StoryStar.cpp sets it): the list takes its
// state anew the next frame.
extern bool contactListObjectivesChanged;

// The scanner range of a ship that has no scanner (2500).
extern float defaultScannerRange;

#endif // LANCER_SPACE_HUD_CONTACTLIST_H
