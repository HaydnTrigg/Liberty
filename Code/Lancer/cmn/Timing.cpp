#include <windows.h>
#include <mmsystem.h>

#include <Common/Common.h>
#include <Common/Timing.h>
#include <DALib/DPClient.h>

#include "cmn/Sound.h"
#include "cmn/Timing.h"

/*
 * cmn/Timing.cpp
 *
 * The client's frame timing. Each frame Timing_Update waits until the
 * frame has lasted at least 1 / minFrameRateCap, then takes the frame's time
 * as the raw delta and, clamped to one second, as the delta the game runs
 * on. The pause count (the menus, the dialogs) makes both deltas 0; the
 * suspension (the pause dialogs) pauses every sound in single player.
 */

float minFrameRateCap = 200.0f;

namespace
{
	// 1 / the longest frame time the game runs on.
	const double MAX_FRAME_RATE = 1.0;

	// The time over which the average frame time is taken, seconds.
	const double AVERAGE_PERIOD = 2.0;

	Timing::Delta frameDelta;
	DWORD frameTime = timeGetTime();

	double totalTime;
	double clampedDelta;
	double rawDelta;
	int frameCount;
	int pauseCount = 0;
	int suspendCount;

	// The average frame time over the last period and whether the server has
	// not been heard from for a second (multiplayer). As shipped, nothing
	// reads either.
	double averageFrameTime = 0.0;
	int framesInPeriod = 0;
	double periodTime = 10.0;
	bool serverLagging;
}

double Timing_GetTotalTime()
{
	return totalTime;
}

DWORD Timing_GetFrameTime()
{
	return frameTime;
}

double Timing_GetDelta()
{
	if (pauseCount)
	{
		return 0.0;
	}

	return clampedDelta;
}

double Timing_GetRawDelta()
{
	if (pauseCount)
	{
		return 0.0;
	}

	return rawDelta;
}

void Timing_Pause()
{
	pauseCount++;
}

void Timing_Unpause()
{
	pauseCount--;
}

int Timing_GetFrameCount()
{
	return frameCount;
}

void Timing_Suspend(bool suspend)
{
	if (suspend)
	{
		if (suspendCount == 0 && SinglePlayer())
		{
			Sound_PauseAll();
		}

		suspendCount++;
	}
	else
	{
		if (--suspendCount == 0 && SinglePlayer())
		{
			Sound_ResumeAll();
		}
	}
}

bool Timing_IsSuspended()
{
	return suspendCount > 0;
}

bool Timing_IsGameSuspended()
{
	if (SinglePlayer())
	{
		return suspendCount > 0;
	}

	return false;
}

void Timing_Update()
{
	const double minFrameTime = 1.0 / minFrameRateCap;
	double dt;

	for (;;)
	{
		frameDelta.stop();
		dt = frameDelta.calc_dt();
		if (dt >= minFrameTime)
		{
			break;
		}

		Sleep(1);
	}

	frameDelta.swap();

	rawDelta = dt;
	if (dt >= 1.0 / MAX_FRAME_RATE)
	{
		dt = 1.0 / MAX_FRAME_RATE;
	}

	clampedDelta = dt;

	totalTime += dt;
	frameCount++;
	framesInPeriod++;

	periodTime += dt;
	if (periodTime > AVERAGE_PERIOD)
	{
		averageFrameTime = periodTime / framesInPeriod;
		framesInPeriod = 0;
		periodTime = 0.0;
	}

	frameTime = timeGetTime();
	serverLagging = false;
	if (!SinglePlayer())
	{
		if (frameTime - CDPClient::GetLastMsgTimestamp() > 1000)
		{
			serverLagging = true;
		}
	}
}
