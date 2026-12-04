#pragma once

#ifndef TIMING_H
#define TIMING_H

#include "Common.h"

/*
 * Timing.h
 *
 * Common.dll's clock: the high resolution counter in ticks and seconds, the
 * global game time the client advances, and Delta, a stopwatch on the
 * counter that checks each measurement against the millisecond clock.
 */

namespace Timing
{
	// Measures the time from start() to stop(); read_dt() stops, measures
	// and starts the next measurement where this one ended.
	struct COMMON_DEC Delta
	{
		Delta();

		// Starts a measurement unless one is running.
		void init();
		void start();
		void stop();

		// A stopped measurement's end becomes the next one's start.
		void swap();

		// The seconds between start and stop (0 unless both happened); when
		// the counter and the millisecond clock disagree by more than 50 ms,
		// the clock's time.
		double calc_dt();

		// The seconds since the last read_dt (or start).
		double read_dt();

		double dt;
		__int64 startTicks;
		__int64 stopTicks;
		unsigned long startTime;		// milliseconds (GetTickCount)
		unsigned long stopTime;
		bool started;
		bool stopped;
	};

	// Calibrates the counter (once).
	COMMON_DEC void init();
	COMMON_DEC __int64 read_ticks();
	COMMON_DEC double seconds(const __int64& ticks);

	// The counter's time in seconds.
	COMMON_DEC double read();

	// The processor's clock rate in MHz (measured once).
	COMMON_DEC int GetMachineSpeed();

	// The global game time: advanced by the client, read by the game.
	COMMON_DEC void UpdateGlobalTime(double delta);
	COMMON_DEC double GetGlobalTime();
}

#endif // TIMING_H
