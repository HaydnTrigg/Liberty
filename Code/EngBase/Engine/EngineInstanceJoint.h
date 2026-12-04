#pragma once

#ifndef __EngineInstanceJoint_h__
#define __EngineInstanceJoint_h__

#include "EngBase.h"
#include "JointInfo.h"
#include "JointState.h"

/*
 * EngineInstanceJoint.h
 *
 * The joint that connects an instance to its parent: what kind of joint it
 * is and the state it is in. Every instance carries its own
 * (EngineInstance::joint).
 */

struct EngineInstanceJoint
{
	JointInfo			   info;
	JointState			   state;

	bool				   dirty;		// the state changed since the transform was last asked for

	//

	EngineInstanceJoint()
	{
		memset( &info, 0, sizeof(info) );
		memset( &state, 0, sizeof(state) );
		state.w = 1.0f;
		dirty = true;
	}

	// The transform that takes the child's frame to the parent's, for the
	// current state. Leaves out_transform alone and returns false if the state
	// did not change since the last call (unless 'force') or there is no joint.
	//
	bool get_transform( Transform *out_transform, bool force );

	//

	void set_info( const JointInfo *joint_info )
	{
		dirty = true;
		info = *joint_info;
	}

	// Only the 1-DOF joints are held to their limits (min0, max0).
	//
	void set_state_vector( const float *values );

	//

	void get_state_vector( float *out_values ) const;
};

#endif // __EngineInstanceJoint_h__
