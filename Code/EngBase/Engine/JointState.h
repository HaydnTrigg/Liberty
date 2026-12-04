#pragma once

#ifndef __JointState_h__
#define __JointState_h__

#include <Core/typedefs.h>

/*
 * JointState.h
 *
 * Encapsulates the current state of a joint. Conquest's JointState without
 * the derivatives of the joint variables, which the engine no longer keeps.
 */

struct JointState
{
	union
	{
		// Joint variable for 1-DOF joints.
		//
		struct
		{
			SINGLE q;
		};

		// Variables for cylindrical 2-DOF joints.
		//
		struct
		{
			SINGLE p;		// prismatic component.
			SINGLE r;		// revolute.
		};

		struct
		{
			SINGLE px;	// Translation vector for TRANSLATIONAL(3-DOF) & LOOSE(6-DOF) joints
			SINGLE py;
			SINGLE pz;

			SINGLE w;	// Quaternion for spherical joints
			SINGLE x;
			SINGLE y;
			SINGLE z;
		};
	};
};

#endif // __JointState_h__
