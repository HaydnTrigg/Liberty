#pragma once

#ifndef LANCER_CMN_LETTERBOX_H
#define LANCER_CMN_LETTERBOX_H

/*
 * cmn/Letterbox.h
 *
 * The letterbox (cinema bars): an amount from 0 (the screen's own aspect
 * ratio) to 1 (1.85 : 1) that moves towards a target at a speed per second.
 * The camera drawn with gets the pane between the bars at each update.
 */

struct __baseCameraImpl;
struct EngineCamera;

// The target and the speed (at once while the screen is black).
void Letterbox_Set(float amount, float speed);
// The amount moves on; a base room camera that is new or sees the amount
// change gets the pane between the bars.
void Letterbox_Update(__baseCameraImpl* camera, float dt);
// The same for a camera in space.
void Letterbox_Update(EngineCamera* camera, float dt);
// The next update sets the pane again.
void Letterbox_Refresh();
// The amount is above 0.
bool Letterbox_IsOn();
float Letterbox_GetAmount();
float Letterbox_GetTarget();

#endif // LANCER_CMN_LETTERBOX_H
