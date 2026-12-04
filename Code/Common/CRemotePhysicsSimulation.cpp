#include <math.h>
#include <stdarg.h>
#include <stdio.h>

#include "Common.h"
#include "CRemotePhysicsController.h"
#include "CRemotePhysicsSimulation.h"
#include "PhySysIVP.h"

/*
 * CRemotePhysicsSimulation.cpp
 *
 * A remote object's motion between network updates: three dead-reckoned
 * vectors - the position and the first two columns of the orientation - are
 * fed with every update (RemoteUpdate) and advanced every step (Doit);
 * CheckForSync tells the sender when the receiver's prediction has drifted
 * too far. Then the remote physics controller, which beams its object to the
 * prediction every step.
 */

namespace
{
	// The position error and the error of an orientation axis that call for
	// a sync (scaled with the distance to the observer).
	const double SYNC_POSITION_TOLERANCE = 2.0;
	const double SYNC_ORIENTATION_TOLERANCE = 0.5;
	const double SYNC_INTERVAL_VALUE = 5.0;
}

// While logging: a server writes the trace to c:\flservertrace.txt (kept
// open), a client appends it to c:\client.updates.
void CRemotePhysicsSimulation::tracef(const char* format, ...)
{
	if (!logging)
	{
		return;
	}

	char buffer[1024];
	va_list args;
	va_start(args, format);
	vsnprintf(buffer, sizeof(buffer), format, args);
	va_end(args);

	if (!IsMPServer())
	{
		FILE* file = fopen("c:\\client.updates", "a+");
		if (file)
		{
			fprintf(file, "%s", buffer);
			fclose(file);
		}
	}
	else
	{
		static FILE* trace = nullptr;
		if (!trace)
		{
			trace = fopen("c:\\flservertrace.txt", "wt");
		}
		if (trace)
		{
			fputs(buffer, trace);
			fflush(trace);
		}
	}
}

CRemotePhysicsSimulation::CRemotePhysicsSimulation()
{
	Reset();
}

CRemotePhysicsSimulation::~CRemotePhysicsSimulation()
{
}

// The simulation starts over (the trackers keep their state); a sync every 5
// seconds.
void CRemotePhysicsSimulation::Reset()
{
	const Vector zero(0.0f, 0.0f, 0.0f);

	predictedVelocity = zero;
	blendStartVelocity = zero;
	blendEndVelocity = zero;
	predictedPosition = zero;
	sampleCount = 0;
	convergeTime = 0.0;
	simulationTime = 0.0;
	syncInterval = 0.0;
}

// An update from the sender: the position and the orientation's first two
// columns are sampled; the velocity is blended from the one at the update
// (blendStartVelocity) to the projected one (blendEndVelocity) while the
// trackers converge.
void CRemotePhysicsSimulation::RemoteUpdate(const Vector& pos, const Quaternion& orientation, double time)
{
	const Matrix matrix(orientation);

	position.AddSample(pos, time);
	orientationX.AddSample(matrix.get_i(), time);
	orientationY.AddSample(matrix.get_j(), time);
	sampleCount++;
	blendStartVelocity = predictedVelocity;
	blendEndVelocity = position.ProjectVelocity(position.ConvergeTime());
	convergeTime = position.ConvergeTime();
	simulationTime = 0.0;
}

// The trackers advance; the orientation is rebuilt from its two tracked axes
// (made orthonormal, the third their cross product).
void CRemotePhysicsSimulation::Doit(double time)
{
	simulationTime += time;
	position.Doit(time);
	orientationX.Doit(time);
	orientationY.Doit(time);
	orientationX.NormalizeProjectedPosition();
	orientationX.NormalizeTrackedPosition();
	orientationY.NormalizeProjectedPosition();
	orientationY.NormalizeTrackedPosition();

	const Vector i = orientationX.GetProjectedPosition();
	Vector j = orientationY.GetProjectedPosition();
	j = j - i * dot_product(i, j);
	j *= 1.0f / j.magnitude();
	predictedOrientation.set(Matrix(i, j, cross_product(i, j)));
	predictedPosition = position.GetProjectedPosition();
	if (simulationTime < convergeTime)
	{
		predictedVelocity = lerp(blendStartVelocity, blendEndVelocity, simulationTime / convergeTime);
	}
	else
	{
		predictedVelocity = position.ProjectVelocity(simulationTime);
	}
}

// A sync is due at once after a reset, then whenever SYNC_INTERVAL_VALUE (5
// seconds) has gone by since the last one, and whenever the prediction is
// off by more than the tolerances: the position's grows with the observer's
// distance beyond 500 (up to tenfold), the orientation's is an angle.
bool CRemotePhysicsSimulation::CheckForSync(const Vector& observer, const Vector& pos, const Quaternion& orientation)
{
	if (simulationTime > syncInterval)
	{
		syncInterval = SYNC_INTERVAL_VALUE;
		return true;
	}

	double scale = 1.0;
	const float distance = (observer - pos).magnitude();
	if (distance > 500.0)
	{
		scale = distance * 0.002;
		if (scale > 10.0)
		{
			scale = 10.0;
		}
	}

	bool sync = false;
	if (position.CalcPosError(pos) > SYNC_POSITION_TOLERANCE * scale)
	{
		sync = true;
	}
	else
	{
		const Matrix matrix(orientation);
		if (orientationX.CalcAngleError(matrix.get_i()) > SYNC_ORIENTATION_TOLERANCE ||
			orientationY.CalcAngleError(matrix.get_j()) > SYNC_ORIENTATION_TOLERANCE)
		{
			sync = true;
		}
	}
	if (sync)
	{
		syncInterval = SYNC_INTERVAL_VALUE;
	}
	return sync;
}

// The update wakes the core up.
void CRemotePhysicsController::RemoteUpdate(const Vector& position, const Quaternion& orientation, double time)
{
	CRemotePhysicsSimulation::RemoteUpdate(position, orientation, time);
	l_environment->get_controller_manager()->ensure_core_in_simulation(core);
}

// The golem's target is the simulation's prediction (position, orientation,
// velocity), and the object is beamed there. The integrated delta is kept as
// the golem keeps it.
void CRemotePhysicsController::do_simulation_controller(IVP_Event_Sim* event, IVP_U_Vector<IVP_Core>*)
{
	l_environment->get_controller_manager()->ensure_core_in_simulation(core);
	Doit(event->delta_time);

	to_ivp(target_pos_ws, predictedPosition);
	IVP_U_Point velocity;
	to_ivp(velocity, predictedVelocity);
	velocity_ws = velocity;
	to_ivp(target_q_world_f_core, predictedOrientation);

	const IVP_U_Matrix* m_world_f_core = core->get_m_world_f_core_PSI();
	IVP_U_Float_Point delta_position;
	delta_position.subtract(&target_pos_ws, m_world_f_core->get_position());
	if (!real_object->flags.shift_core_f_object_is_zero)
	{
		IVP_U_Float_Point shift_cs_os_ws;
		m_world_f_core->vmult3(real_object->get_shift_core_f_object(), &shift_cs_os_ws);
		delta_position.subtract(&shift_cs_os_ws);
	}
	integrated_delta_position = integrated_delta_position * 0.9f + delta_position.quad_length();
	beam_object_to_target_position(event);
}

// Too far away or turned too far: the object is beamed to the target.
IVP_RETURN_TYPE CRemotePhysicsController::resolve_for_problem(IVP_Event_Sim* event, IVP_GOLEM_PROBLEM problem)
{
	l_environment->get_controller_manager()->ensure_core_in_simulation(core);
	if (problem == IVP_GP_FAR_DISTANCE || problem == IVP_GP_BIG_ANGLE)
	{
		beam_object_to_target_position(event);
	}
	return IVP_FAULT;
}
