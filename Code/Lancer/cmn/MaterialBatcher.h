#pragma once

#ifndef LANCER_CMN_MATERIALBATCHER_H
#define LANCER_CMN_MATERIALBATCHER_H

/*
 * cmn/MaterialBatcher.h
 *
 * The material batcher's events while a room is drawn (gf/RoomControl): the
 * room enables them, names the object whose draws it adds next (the batcher's
 * two client values: the object, the room) and disables them, which flushes
 * the room's bin. The unit's callback (BatcherEventHandler, an
 * IMaterialBatcherCallback of <Shading/IMaterialBatcher.h>) turns the fog off
 * before each batched draw and lets the room light the object the draw
 * belongs to.
 */

class RoomObject;
class SupportObject;

// Sets the callback and gives bin 1 its order (when there is a batcher).
void BatcherEvents_Enable();

// Flushes the batcher, removes the callback and turns bin 1's order off.
void BatcherEvents_Disable();

// The room and its object the draws added next belong to.
void BatcherEvents_SetObject(RoomObject* room, SupportObject* object);

void BatcherEvents_ClearObject();

#endif // LANCER_CMN_MATERIALBATCHER_H
