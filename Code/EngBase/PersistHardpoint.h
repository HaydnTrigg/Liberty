#pragma once

#ifndef _PERSISTHARDPOINT_H_
#define _PERSISTHARDPOINT_H_

/*
 * PersistHardpoint.h
 *
 * The hardpoints of an archetype as they are stored in a file system: the
 * "Hardpoints" directory with one directory per type of hardpoint, each
 * holding one directory per hardpoint with its "Position", "Orientation"
 * and, for the moving types, "Axis", "Min" and "Max".
 *
 * Conquest's <PersistHardpoint.h>; its one-file-per-type records are no
 * longer read.
 */

const char HP_ROOT_NAME[] = "Hardpoints";
const char HP_FIXED_NAME[] = "Fixed";
const char HP_REVOLUTE_NAME[] = "Revolute";
const char HP_PRISMATIC_NAME[] = "Prismatic";

#endif // _PERSISTHARDPOINT_H_
