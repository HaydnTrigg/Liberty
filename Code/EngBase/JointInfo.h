#pragma once

#ifndef __JointInfo_h__
#define __JointInfo_h__

#include <DACOM.h>				// DACOM_CRC

#include <x86math/3dMath.h>		// Vector, Matrix

/*
 * JointInfo.h
 *
 * The description of a joint between two instances of the engine
 * (engbase.dll): what IEngine::create_joint takes, IEngine::get_joint_info
 * returns and the enumeration of an archetype's joints reports.
 *
 * Conquest's <JointInfo.h>. Against the Conquest structure the damped spring
 * is gone from the joint types and with it its three constants, there is no
 * rel_position, and the limits about the k axis of a spherical joint have no
 * members of their own but lie where the other joint types have their axis.
 * The structure is 0x5C bytes; the engine and its callers copy it whole.
 */

typedef enum
{
	JT_NONE = -1,
	JT_FIXED,
	JT_PRISMATIC,
	JT_REVOLUTE,
	JT_CYLINDRICAL,
	JT_SPHERICAL,		// Joint data is a quaternion.
	JT_TRANSLATIONAL,	// Joint data is a vector.
	JT_LOOSE			// Joint data is a vector & a quaternion.
} JointType;

//
// Standard names of the different types of joints
//
#define JT_FIXED_NAME			"Fix"
#define JT_PRISMATIC_NAME		"Pris"
#define JT_REVOLUTE_NAME		"Rev"
#define JT_CYLINDRICAL_NAME		"Cyl"
#define JT_SPHERICAL_NAME		"Sphere"
#define JT_TRANSLATIONAL_NAME	"Trans"
#define JT_LOOSE_NAME			"Loose"

//
// JointInfo
//
// This structure describes the constraint properties of a
// joint in the system.
//
// min0 and max0:
//	REVOLUTE:		interpreted as radian rotation limits about 'axis'
//	PRISMATIC:		interpreted as engine unit limits along 'axis'
//	CYLINDRICAL:	interpreted as engine unit limits along 'axis'.
//	SPHERICAL:		interpreted as radian rotation limits about parent i axis.
//	others:			ignored
//
// min1 and max1:
//	CYLINDRICAL:	interpreted as radians.
//	SPHERICAL:		interpreted as radian rotation limits about parent j axis.
//	others:			ignored
//
// min2 and max2:
//	SPHERICAL:		interpreted as radian rotation limits about parent k axis.
//	others:			not available, the memory is the axis.
//
struct JointInfo
{
public: // Data

	JointType type;			// Type of this joint, determines how the following
							// properties are interpreted.

	Vector parent_point;	// Point of contact on parent, in parent frame.

	Vector child_point;		// Point of contact on child, in child frame.
							// FIXED, TRANSLATIONAL, LOOSE: the position of the child in the parent frame.

	Matrix rel_orientation;

	union
	{
		Vector axis;		// Unit axis of rotation or translation in parent frame.

		struct
		{
			float min2, max2;	// SPHERICAL only (it has no axis).
		};
	};

	float  min0, max0;

	float  min1, max1;

public: // Interface

	//
	JointInfo( JointType _type = JT_NONE )
	{
		type = _type;
	}

	//
	static JointType get_type_from_name( const char *jointtypename )
	{
		if( DACOM_CRC::CompareStringsI( jointtypename, JT_FIXED_NAME ) == 0 ) {
			return JT_FIXED;
		}
		else if( DACOM_CRC::CompareStringsI( jointtypename, JT_PRISMATIC_NAME ) == 0 ) {
			return JT_PRISMATIC;
		}
		else if( DACOM_CRC::CompareStringsI( jointtypename, JT_REVOLUTE_NAME ) == 0 ) {
			return JT_REVOLUTE;
		}
		else if( DACOM_CRC::CompareStringsI( jointtypename, JT_CYLINDRICAL_NAME ) == 0 ) {
			return JT_CYLINDRICAL;
		}
		else if( DACOM_CRC::CompareStringsI( jointtypename, JT_SPHERICAL_NAME ) == 0 ) {
			return JT_SPHERICAL;
		}
		else if( DACOM_CRC::CompareStringsI( jointtypename, JT_TRANSLATIONAL_NAME ) == 0 ) {
			return JT_TRANSLATIONAL;
		}
		else if( DACOM_CRC::CompareStringsI( jointtypename, JT_LOOSE_NAME ) == 0 ) {
			return JT_LOOSE;
		}

		return JT_NONE;
	}

	//
	const S32 get_state_vector_size( void ) const
	{
		return JointInfo::get_num_state_floats( this );
	}

	//
	static S32 get_num_state_floats( const JointInfo *joint_info )
	{
		switch( joint_info->type ) {
			case JT_REVOLUTE:		return 1;
			case JT_PRISMATIC:		return 1;
			case JT_CYLINDRICAL:	return 2;
			case JT_TRANSLATIONAL:	return 3;
			case JT_SPHERICAL:		return 4;
			case JT_LOOSE:			return 7;
			default:				return 0;
		}
	}
};

#endif // __JointInfo_h__
