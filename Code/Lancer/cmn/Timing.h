#pragma once

#ifndef LANCER_CMN_TIMING_H
#define LANCER_CMN_TIMING_H

#include <windows.h>

/*
 * cmn/Timing.h
 *
 * The client's frame timing: the frame's delta (raw, and clamped to the
 * longest frame), the total time, the frame count, the frame rate cap, the
 * pause count (the deltas are 0 while it is above 0) and the suspension
 * (the pause dialogs: the sounds are paused with it in single player).
 */

// 1 / the shortest frame time, frames per second (200; the performance
// options set it).
extern float minFrameRateCap;

// Seconds.
double Timing_GetTotalTime();
// timeGetTime at the last update.
DWORD Timing_GetFrameTime();
// The last frame's time, clamped (0 while paused).
double Timing_GetDelta();
// The last frame's time (0 while paused).
double Timing_GetRawDelta();
void Timing_Pause();
void Timing_Unpause();
int Timing_GetFrameCount();
void Timing_Suspend(bool suspend);
bool Timing_IsSuspended();
// Suspended in single player.
bool Timing_IsGameSuspended();
// Each frame: waits out the frame rate cap, the deltas, the totals; whether
// the server is lagging (no message for a second, multiplayer).
void Timing_Update();

#endif // LANCER_CMN_TIMING_H
