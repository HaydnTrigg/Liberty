#pragma once

#ifndef LANCER_NN_NN_REPAIR_H
#define LANCER_NN_NN_REPAIR_H

/*
 * nn/NN_Repair.h
 *
 * The base's repair window (NN_Repair, private to nn/NN_Repair.cpp) as the
 * nav bar asks about it: whether there is anything to repair.
 */

// Something of the player's ship can be repaired: the hull, a collision group
// or a mounted piece of equipment is damaged.
bool NN_Repair_IsNeeded();

#endif // LANCER_NN_NN_REPAIR_H
