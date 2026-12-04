#include "deformIK.h"

#include <float.h>
#include <math.h>

#include <x86math/Tfuncs.h>		// Tmin, Tmax

#include "EulerAngles.h"
#include "Mat.h"

/*
 * deformIK.cpp
 *
 * deformable2.dll - the IK aims of a deformable.
 *
 * The shipped library has the solver twice, once for chains with a joint that
 * does not sit in the origin of its child ("child offset"). The two differ in
 * whether the last joint counts for a position goal, and the second one asks
 * the engine for the joint after the last (one past the end of its list); here
 * that joint is no lever arm at all, as in the first.
 */

//--------------------------------------------------------------------------//
// Local helpers
//--------------------------------------------------------------------------//

static inline float square(float f)
{
	return f * f;
}

// How many of the angles are outside of the limits of the joint.
static int CheckLimits(const JointInfo* joint, float x, float y, float z)
{
	int result = 0;

	if (x < joint->min0 || x > joint->max0)
	{
		result++;
	}

	if (y < joint->min1 || y > joint->max1)
	{
		result++;
	}

	if (z < joint->min2 || z > joint->max2)
	{
		result++;
	}

	return result;
}

static Matrix EnforceLimits(const JointInfo* joint, const Matrix& R)
{
	Matrix result;

	float x, y, z;
	EulerAnglesFromMatrix(x, y, z, R, false);

	int v0 = CheckLimits(joint, x, y, z);
	if (v0)
	{
		// The other set of angles for the same rotation may do better.
		float x0, y0, z0;
		EulerAnglesFromMatrix(x0, y0, z0, R, true);

		int v1 = CheckLimits(joint, x0, y0, z0);
		if (v1 <= v0)
		{
			x = x0;
			y = y0;
			z = z0;
		}
	}

	bool limit = false;

	if (x < joint->min0)
	{
		x = joint->min0;
		limit = true;
	}
	if (x > joint->max0)
	{
		x = joint->max0;
		limit = true;
	}

	if (y < joint->min1)
	{
		y = joint->min1;
		limit = true;
	}
	if (y > joint->max1)
	{
		y = joint->max1;
		limit = true;
	}

	if (z < joint->min2)
	{
		z = joint->min2;
		limit = true;
	}
	if (z > joint->max2)
	{
		z = joint->max2;
		limit = true;
	}

	if (limit)
	{
		MatrixFromEulerAngles(result, x, y, z);
	}
	else
	{
		result = R;
	}

	return result;
}

// The orientation that points the axis the flags name along 'look', keeping
// as much of R as that allows.
static Matrix ComputeGoalOrientation(const Vector& look, const Matrix& R, U32 flags)
{
	Vector i, j, k;

	if (flags & AimDesc::AD_AIM_I)
	{
		i = look;
		k = R.get_k();
		j = cross_product(k, i);
		j.normalize();
		k = cross_product(i, j);
	}
	else if (flags & AimDesc::AD_AIM_J)
	{
		j = look;
		i = R.get_i();
		k = cross_product(i, j);
		k.normalize();
		i = cross_product(j, k);
	}
	else if (flags & AimDesc::AD_AIM_K)
	{
		k = look;
		j = R.get_j();
		i = cross_product(j, k);
		i.normalize();
		j = cross_product(k, i);
	}
	else
	{
		// (The shipped code builds the matrix from three vectors it never set.)
		return R;
	}

	return Matrix(i, j, k);
}

//
// logarithmic map qlog: S3 --> R3
//
static Vector qlog(const Quaternion& q)
{
	Vector result;

	if (fabs(1.0f - q.s) < 1e-5)
	{
		result.zero();
	}
	else
	{
		result = (acos(q.s) / sqrt(1 - square(q.s))) * q.v;
	}

	return result;
}

//
// exponential map qexp: R3 --> S3
//
static Quaternion qexp(const Vector& v)
{
	Quaternion result;

	float vmag = v.magnitude();
	if (vmag > 1e-5)
	{
		result.s = cos(vmag);
		result.v = sin(vmag) / vmag * v;
	}
	else
	{
		result.set_identity();
	}

	return result;
}

//
// Get relative rotation vector between 2 quaternions.
//
static Vector qrel(const Quaternion& q1, const Quaternion& _q2)
{
// Pick shorter arc.
	Quaternion q2;
	if (q1.w * _q2.w + q1.x * _q2.x + q1.y * _q2.y + q1.z * _q2.z >= 0)
	{
		q2 = _q2;
	}
	else
	{
		q2.w = -_q2.w;
		q2.x = -_q2.x;
		q2.y = -_q2.y;
		q2.z = -_q2.z;
	}

	Vector omega = 2.0 * qlog(q2 * q1.get_conjugate());
	return omega;
}

//--------------------------------------------------------------------------//
// IKScriptLink
//--------------------------------------------------------------------------//

IKScriptLink::IKScriptLink(const AimDesc& desc, const std::vector<JOINT_INDEX>& chain, bool _child_offset) :
	root(desc.root),
	end_effector(desc.end_effector),
	joints(chain),
	data(chain.size()),
	Rmid(chain.size()),
	locked(chain.size(), 0),
	num_joints((int)chain.size()),
	num_locked_joints(desc.num_locked_children),
	point(desc.target),
	orient(desc.R),
	flags(desc.flags),
	damping_factor(desc.damping_factor),
	done(false),
	child_offset(_child_offset),
	num_bones_calcd(0)
{
	channels.reserve(chain.size());
}

IKScriptLink::~IKScriptLink(void)
{
	for (CHANNEL_INSTANCE_INDEX channel : channels)
	{
		CHANNEL->destroy_channel_instance(channel);
	}
}

/*
 * Called by the animation system for every channel of the aim.
 */
int IKScriptLink::update(void* dst, CHANNEL_INSTANCE_INDEX channel_idx, const Animation::Target& target, float time)
{
	if (done)
	{
		// The aim has ended: the joint stays where the other channels put it.
		for (size_t i = 0; i < channels.size(); i++)
		{
			if (channels[i] == channel_idx)
			{
				ENG->get_joint_state(joints[i], IE_JST_BASIC, (float*)dst);
				break;
			}
		}
		return 1;
	}

	if (!num_bones_calcd++)
	{
	// Do IK computation.
		if (target.type == Animation::JOINT)
		{
			if (num_joints == 1)
			{
				aim_joint(target.joint);
			}
			else
			{
				solve_sr();
			}
		}
	}

	if (num_bones_calcd == num_joints)
	{
		num_bones_calcd = 0;
	}

// Feed channel data.
	for (size_t i = 0; i < channels.size(); i++)
	{
		if (channels[i] == channel_idx)
		{
			*((Quaternion*)dst) = data[i];
			break;
		}
	}

	return 0;
}

/*
 * The aim of a single joint: no solver, the joint is given the orientation
 * that is asked for, as far as its limits let it.
 */
void IKScriptLink::aim_joint(JOINT_INDEX effector)
{
	const JointInfo* joint = ENG->get_joint_info(effector);
	INSTANCE_INDEX parent = ENG->get_instance_parent(effector);

	Matrix Rrel;
	Matrix Rp = ENG->get_orientation(parent);

	if (flags & AimDesc::AD_EE_ORIENT)
	{
	// FORGET THE STUPID goal orientation flags. Just make people specify an orientation dammit.
		Rrel = Rp.get_transpose() * orient;
	}
	else	// else using the goofy AD_AIM_I, etc. flags. Not recommended.
	{
		Vector ee_pos = ENG->get_position(effector);
		Vector aim = (flags & AimDesc::AD_POINT) ? point - ee_pos : point;
		aim.normalize();

		Matrix Rgoal = ComputeGoalOrientation(aim, Rp, flags);
		Rrel = Rp.get_transpose() * Rgoal;
	}

	if ((flags & AimDesc::AD_IGNORE_LIMITS) == 0 && joint != NULL)
	{
		Rrel = EnforceLimits(joint, Rrel);
	}

	data[0] = Quaternion(Rrel);
}

// Where the joints are and how they are turned, from the root of the aim (0)
// to the end effector, and the same after the step the solver tries. They are
// kept from one solve to the next: a position goal on a chain without child
// offset compares against the end effector position of an earlier solve.
static Vector p[MAX_IK_JOINTS + 1], ptemp[MAX_IK_JOINTS + 1];
static Matrix R[MAX_IK_JOINTS + 1], Rtemp[MAX_IK_JOINTS + 1];

//
// singularity-robust IK.
//
void IKScriptLink::solve_sr(void)
{
	bool compute_position		= (flags & AimDesc::AD_EE_POS) != 0;
	bool compute_orientation	= (flags & AimDesc::AD_EE_ORIENT) != 0;

// Without child offset the last joint doesn't affect the position of the end
// effector (joint->child_point = 0).
	const int last_joint = (compute_orientation || child_offset) ? num_joints : num_joints - 1;

	int num_dofs = last_joint * 3;
	const int num_coords = ((compute_orientation) ? 3 : 0) + ((compute_position) ? 3 : 0);

	if (compute_orientation || (compute_position && child_offset))
	{
		num_dofs -= num_locked_joints * 3;
	}
	else if (compute_position)
	{
	//  Last joint doesn't enter into position calculation.
		int locked_joints_that_matter = num_locked_joints;
		if (num_locked_joints > 0)
		{
			if (locked[num_joints - 1])
			{
				locked_joints_that_matter--;
			}
		}
		num_dofs -= locked_joints_that_matter * 3;
	}

// Set up initial orientations.
	p[0] = ptemp[0] = ENG->get_position(root);
	R[0] = Rtemp[0] = ENG->get_orientation(root);

	int i;
	for (i = 0; i < num_joints; i++)
	{
		ENG->get_joint_state(joints[i], IE_JST_BASIC, &data[i].w);

		p[i + 1] = ENG->get_position(joints[i]);
		R[i + 1] = ENG->get_orientation(joints[i]);
	}

	int eff_idx = num_joints;

// Compute IK goal position and orientation.
	Vector pgoal(0, 0, 0);
	Matrix Rgoal;

	if (compute_position)
	{
		pgoal = point;
	}

	if (compute_orientation)
	{
		Rgoal = orient;
	}

	bool out_of_whack = false;

	if (compute_position)
	{
		Vector dp_total = pgoal - p[eff_idx];
		out_of_whack = (dp_total.magnitude() > 1e-3);
	}

	Quaternion qgoal(Rgoal);

	if (!out_of_whack && compute_orientation)
	{
		Quaternion qcurr(R[eff_idx]);
		Vector dR_total = qrel(qcurr, qgoal);
		out_of_whack = (dR_total.magnitude() > 1e-2);
	}

	if (!out_of_whack)
	{
		return;
	}

	// (With every joint that counts locked the shipped solver goes on with
	// matrices of no or of negative size.)
	if (num_dofs <= 0)
	{
		return;
	}

	int R_row = (compute_position) ? 3 : 0;

	int num_steps = 1;
	float step_size = 1.0 / num_steps;
	float percent_goal = 0.0;

	Vector dpos;

	Mat J(num_coords, num_dofs);
	Mat Jt(num_dofs, num_coords);
	Mat Jdamp(num_coords + num_dofs, num_dofs);

	Vec dtheta(num_dofs);
	Vec delta_x(num_coords);

	bool finished = false;
	while (!finished)
	{
	// Construct Jacobian matrix.

		float t = 2.0;
		float err;
		float last_err = FLT_MAX;
		float delta_err = 100;

	// BUILD JACOBIAN.
		int x = 0;
		for (i = 1; i < last_joint + 1; i++)
		{
			if (compute_position)
			{
			// The lever arm of joint i - 1: from it to the next joint. There
			// is none behind the last joint.
				Vector r;
				if (i == num_joints)
				{
					r.zero();
				}
				else
				{
					const JointInfo* jnext = ENG->get_joint_info(joints[i]);
					r = R[i] * jnext->parent_point;
				}

			// Copy dual(-r) into appropriate block of Jacobian.
				if (locked[i - 1])
				{
				// add in to previous block. (The shipped code does so for a
				// locked first joint too, in front of the matrix.)
					if (x >= 3)
					{
						int y = x - 3;
						J.d[0][y + 1] +=  r.z;
						J.d[0][y + 2] += -r.y;
						J.d[1][y + 0] += -r.z;
						J.d[1][y + 2] +=  r.x;
						J.d[2][y + 0] +=  r.y;
						J.d[2][y + 1] += -r.x;
					}
				}
				else
				{
					J.d[0][x + 0] =
					J.d[1][x + 1] =
					J.d[2][x + 2] = 0;
					J.d[0][x + 1] =  r.z;
					J.d[0][x + 2] = -r.y;
					J.d[1][x + 0] = -r.z;
					J.d[1][x + 2] =  r.x;
					J.d[2][x + 0] =  r.y;
					J.d[2][x + 1] = -r.x;
				}
			}

		// do orientation part:
			if (compute_orientation)
			{
				if (!locked[i - 1])
				{
					J.d[R_row + 0][x + 0] = 1.0;
					J.d[R_row + 0][x + 1] = 0.0;
					J.d[R_row + 0][x + 2] = 0.0;
					J.d[R_row + 1][x + 0] = 0.0;
					J.d[R_row + 1][x + 1] = 1.0;
					J.d[R_row + 1][x + 2] = 0.0;
					J.d[R_row + 2][x + 0] = 0.0;
					J.d[R_row + 2][x + 1] = 0.0;
					J.d[R_row + 2][x + 2] = 1.0;
				}
			}

			if (!locked[i - 1])
			{
				x += 3;
			}
		}

	// jacobian is built. invert it using SVD.
		J.get_transpose(Jt);

		Mat::mul(Jt, J, Jdamp);

		float dsq = square(damping_factor);
		for (i = 0; i < Jdamp.m; i++)
		{
			for (int j = 0; j < Jdamp.n; j++)
			{
				if (i == j)
				{
					Jdamp.d[i][j] += dsq;
				}
			}
		}

		Mat Jdamp_inv(Jdamp.n, Jdamp.m);
		Jdamp.get_pseudo_inverse(Jdamp_inv);

		Vec secondary_task(num_dofs);
		bool secondary = ((flags & AimDesc::AD_IGNORE_LIMITS) == 0);
		if (secondary)
		{
		// Compute secondary task in joint space.
			int sec_idx = 0;
			for (i = 0; i < last_joint; i++)
			{
				if (!locked[i])
				{
					Matrix Rsec = R[i] * Rmid[i];

				// Compute angular difference between current pose and midpoint:
					Quaternion q0(R[i + 1]);
					Quaternion q1(Rsec);
					Vector omega = qrel(q0, q1);

					secondary_task.d[sec_idx + 0] = omega.x;
					secondary_task.d[sec_idx + 1] = omega.y;
					secondary_task.d[sec_idx + 2] = omega.z;
					sec_idx += 3;
				}
			}
		}

		do
		{
			t *= 0.5;

		// Compute current offset.
			dpos = pgoal - p[eff_idx];

		// Compute desired change in end-effector state.
			dpos /= Tmax(num_steps, 1);
			num_steps--;

			Vec dx(num_coords);

		// dx is the actual difference between the goal and the end effector position.
			if (compute_position)
			{
				dx.d[0] = dpos.x;
				dx.d[1] = dpos.y;
				dx.d[2] = dpos.z;
			}

			if (compute_orientation)
			{
				Vector omega = qrel(Quaternion(R[eff_idx]), qgoal);
				dx.d[R_row + 0] = omega.x;
				dx.d[R_row + 1] = omega.y;
				dx.d[R_row + 2] = omega.z;
			}

		// Take step toward goal:
			Vec Jtdx(dx.len);
			Jt.mul(dx, Jtdx);

			if (secondary)
			{
			// alpha = 0 means pure damped-least-squares, alpha = 1 means pure projection onto nullspace.
				const float alpha = 0.25;
				float damp_alpha = damping_factor * alpha;
				for (i = 0; i < Jtdx.len; i++)
				{
					Jtdx.d[i] += damp_alpha * secondary_task.d[i];
				}
			}

			Jdamp_inv.mul(Jtdx, dtheta);

		// Compute ACTUAL dx that dtheta gives us.
			Vector p0 = p[eff_idx];

			int th = 0;
			Vector omega(0, 0, 0);
			for (i = 0; i < last_joint; i++)
			{
				const JointInfo* joint = ENG->get_joint_info(joints[i]);

			// A locked joint turns with the one before it.
				if (!locked[i])
				{
				// Pull omega from dtheta.
					omega.set(dtheta[th], dtheta[th + 1], dtheta[th + 2]);
					th += 3;
				}

			// Compute new R[i+1] after rotation by omega.
				Matrix Rprime = Matrix(qexp(0.5 * omega)) * R[i + 1];

			// Set new R[i+1].
				Rtemp[i + 1] = Rprime;
				ptemp[i + 1] = ptemp[i] + Rtemp[i] * joint->parent_point;
			}

		// delta_x is the difference between the goal and the end effector position after applying dtheta.
			if (compute_position)
			{
				Vector dp = ptemp[eff_idx] - p0;
				delta_x.d[0] = dp.x;
				delta_x.d[1] = dp.y;
				delta_x.d[2] = dp.z;
			}

			if (compute_orientation)
			{
				Quaternion qcurr(Rtemp[eff_idx]);
				Vector dR = qrel(qcurr, qgoal);
				delta_x.d[R_row + 0] = dR.x;
				delta_x.d[R_row + 1] = dR.y;
				delta_x.d[R_row + 2] = dR.z;
			}

		// Do error check:
			err = 0;
			for (i = 0; i < num_coords; i++)
			{
				err += square(dx[i] - delta_x[i]);
			}

			delta_err = err - last_err;
			last_err = err;

		// Don't continue if error isn't decreasing; we're probably in a singular configuration.
		} while ((err > 1e-2) && (delta_err < -(1e-5)));

	// We may have taken a smaller step than desired.
		percent_goal += t * step_size;
		t = 2.0;

		step_size = Tmin(step_size, 1.0f - percent_goal);
		finished = (fabs(percent_goal - 1.0) <= 1e-2) || (delta_err >= 0);
	}

	for (i = 0; i < last_joint; i++)
	{
	// Extract joint parameter, relative to R[i].
		if (!locked[i])
		{
			data[i] = Quaternion(Rtemp[i].get_transpose() * Rtemp[i + 1]);
		}
	}
}
