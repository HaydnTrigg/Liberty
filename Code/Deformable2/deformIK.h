#pragma once

#ifndef DEFORMIK_H
#define DEFORMIK_H

#include <vector>

#include "Deformable2.h"
#include "IDeformable.h"	// AimDesc

#include <EngBase/IChannel2.h>

/*
 * deformIK.h
 *
 * An IK aim (IDeformable::start_aim): a virtual animation channel on every
 * joint of the chain from the root of the aim to its end effector, fed by a
 * damped least squares ("singularity-robust") solver. A chain of one joint is
 * simply turned towards the target.
 *
 * Descends from Conquest's defcomp/deformIK.
 */

#define MAX_IK_JOINTS	4

struct IKScriptLink final : public Animation::IVirtualChannel
{
	INSTANCE_INDEX						root;			// root of the aim motion, not of the skeleton
	INSTANCE_INDEX						end_effector;

	std::vector<JOINT_INDEX>			joints;			// from the root of the aim down to the end effector
	std::vector<CHANNEL_INSTANCE_INDEX>	channels;		// per joint, as far as they have been created
	std::vector<Quaternion>				data;			// per joint: what its channel is fed
	std::vector<Matrix>					Rmid;			// per joint: the pose the solver pulls it towards
	std::vector<U8>						locked;			// per joint: does not move relative to its parent
	int									num_joints;
	int									num_locked_joints;

	// The target; they belong to who started the aim.
	const Vector&						point;
	const Matrix&						orient;

	U32									flags;			// AimDesc::AD_*
	float								damping_factor;

	bool								done;			// ended; the channels play out their transition
	bool								child_offset;	// a joint of the chain does not sit in the origin of its child

	// The channels of the joints are updated one after the other: the first
	// one of a round solves for all of them.
	int									num_bones_calcd;

	// 'chain' is the joints from the root of the aim down to the end effector,
	// MAX_IK_JOINTS at most.
	IKScriptLink(const AimDesc& desc, const std::vector<JOINT_INDEX>& chain, bool _child_offset);
	~IKScriptLink(void);

	// *** IVirtualChannel methods ***

	int __thiscall update(void* dst, CHANNEL_INSTANCE_INDEX channel_idx, const Animation::Target& target, float time) override;

private:

	void aim_joint(JOINT_INDEX joint);
	void solve_sr(void);
};

#endif // DEFORMIK_H
