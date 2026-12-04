#include <math.h>
#include <stdlib.h>

#include <initializer_list>
#include <intrin.h>

#include <Windows.h>

#include "Common.h"
#include "CommonInternal.h"
#include "Timing.h"

/*
 * CTiming.cpp
 *
 * The clocks: the performance counter (Timing::read / read_ticks), the
 * measurement of time spans (Timing::Delta), the processor's clock rate and
 * the global game time the client advances.
 */

namespace
{
	double frequency = 0.0;				// the counter's ticks per second
	double seconds_per_tick = 0.0;
	double global_time = 0.0;
	int machine_speed = -1;				// MHz; -1 until measured

	const double MHZ = 1000000.0;

	// The counter's ticks; 0, reported, when it cannot be read.
	__int64 query_counter()
	{
		LARGE_INTEGER count;
		if (QueryPerformanceCounter(&count))
		{
			return count.QuadPart;
		}
		COMMON_ERROR("%s", "QueryPerformanceCounter returned false");
		return 0;
	}

	// The counter's ticks per second; 0, reported, when there is no counter.
	double query_frequency()
	{
		LARGE_INTEGER rate;
		if (QueryPerformanceFrequency(&rate))
		{
			return rate.HighPart * 4294967296.0 + rate.LowPart;
		}
		COMMON_ERROR("QueryPerformanceFrequence failed. GetLastError returned %u", GetLastError());
		return 0.0;
	}

	// The processor's clock rate in Hz: six samples of the time stamp counter
	// over Sleep(20), the lowest and the highest dropped; the rest must agree
	// to 0.1 %, else it is tried again (25 times; then a warning and 750 MHz).
	double TestClockSpeed()
	{
		const int SAMPLES = 6;
		for (int attempt = 0; attempt < 25; attempt++)
		{
			double samples[SAMPLES];
			int count = 0;
			for (int i = 0; i < SAMPLES; i++)
			{
				unsigned __int64 start;
				unsigned __int64 stop;
				do
				{
					start = __rdtsc();
					Sleep(20);
					stop = __rdtsc();
				}
				while (static_cast<__int64>(stop) < static_cast<__int64>(start));
				samples[count++] = static_cast<double>(static_cast<__int64>(stop - start));
			}

			// Out with the lowest, then the highest (the first of equal ones).
			for (const bool highest : { false, true })
			{
				int found = 0;
				for (int i = 1; i < count; i++)
				{
					if (highest ? samples[i] > samples[found] : samples[i] < samples[found])
					{
						found = i;
					}
				}
				for (int i = found; i < count - 1; i++)
				{
					samples[i] = samples[i + 1];
				}
				count--;
			}

			double average = 0.0;
			for (int i = 0; i < count; i++)
			{
				average += samples[i];
			}
			average /= count;

			double deviation = 0.0;
			for (int i = 0; i < count; i++)
			{
				const double difference = fabs(samples[i] - average);
				if (difference > deviation)
				{
					deviation = difference;
				}
			}
			if (deviation / average < 0.001)
			{
				return average * 50.0;
			}
		}
		COMMON_WARNING("%s", "TestClockSpeed - failed!");
		return MHZ * 750.0;
	}
}

// Measured once: the rate cut to tenths of a MHz, then to MHz.
int Timing::GetMachineSpeed()
{
	if (machine_speed < 0)
	{
		machine_speed = static_cast<int>(static_cast<int>(TestClockSpeed() / MHZ * 10.0) * 0.1);
	}
	return machine_speed;
}

void Timing::UpdateGlobalTime(double delta)
{
	global_time += delta;
}

double Timing::GetGlobalTime()
{
	return global_time;
}

// The frequency is read once.
void Timing::init()
{
	if (frequency == 0.0)
	{
		frequency = query_frequency();
		seconds_per_tick = 1.0 / frequency;
	}
}

__int64 Timing::read_ticks()
{
	init();
	return query_counter();
}

double Timing::seconds(const __int64& ticks)
{
	return ticks * seconds_per_tick;
}

double Timing::read()
{
	return read_ticks() * seconds_per_tick;
}

//-----------------------------------------------------------------------------
// Timing::Delta
//-----------------------------------------------------------------------------

Timing::Delta::Delta() : dt(0.0), startTicks(0), stopTicks(0), startTime(0), stopTime(0), started(false), stopped(false)
{
}

void Timing::Delta::init()
{
	if (!started)
	{
		start();
	}
}

void Timing::Delta::start()
{
	startTicks = read_ticks();
	startTime = GetTickCount();
	started = true;
	stopped = false;
}

// A measurement not started starts first.
void Timing::Delta::stop()
{
	init();
	stopTicks = read_ticks();
	stopTime = GetTickCount();
	stopped = true;
}

void Timing::Delta::swap()
{
	if (stopped)
	{
		startTicks = stopTicks;
		startTime = stopTime;
		started = true;
		stopped = false;
	}
}

double Timing::Delta::calc_dt()
{
	if (!started || !stopped)
	{
		dt = 0.0;
		return dt;
	}

	dt = seconds(stopTicks - startTicks);
	const unsigned long elapsed = stopTime - startTime;
	if (abs(static_cast<int>(dt * 1000.0) - static_cast<int>(elapsed)) > 50)
	{
		dt = elapsed * 0.001;
	}
	return dt;
}

double Timing::Delta::read_dt()
{
	init();
	stop();
	calc_dt();
	swap();
	return dt;
}
