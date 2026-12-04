#pragma once

#ifndef HARDPOINTNAMES_H
#define HARDPOINTNAMES_H

/*
 * HardpointNames.h
 *
 * The hardpoint names that travel as one byte. Most equipment of a ship sits
 * on a hardpoint with one of a few dozen standard names; the packets that
 * carry whole equipment lists (FLPACKET_SERVER_CREATESHIP, _CREATESOLAR) send
 * the number of such a name instead of the name, and other names in full.
 */

// The number of a standard name (1 ..); 0 for any other name.
unsigned int GetHardpointID(const char* name);

// The name for a number; null if there is none.
const char* GetHardpointName(unsigned int id);

#endif // HARDPOINTNAMES_H
