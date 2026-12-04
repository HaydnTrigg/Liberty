#include "EngBase.h"

#include "EngineInstanceJoint.h"

/*
 * EngineInstanceJoint.cpp
 *
 * What a joint does to the transform of the child, joint type by joint
 * type, and the state vectors of the joint types.
 */

typedef void (*JointTransform)( const JointInfo *info, const JointState *state, Transform *out_transform );

//

static void fixed_transform( const JointInfo *info, const JointState *, Transform *out_transform )
{
	out_transform->set_orientation( info->rel_orientation );
	out_transform->translation = info->child_point;
}

//

static void revolute_transform( const JointInfo *info, const JointState *state, Transform *out_transform )
{
	const Matrix Rrot ( Quaternion( info->axis, state->q) );
	out_transform->set_orientation( Rrot * info->rel_orientation );
	out_transform->translation = info->parent_point - out_transform->get_orientation() * info->child_point;
}

//

static void prismatic_transform( const JointInfo *info, const JointState *state, Transform *out_transform )
{
	out_transform->set_orientation( info->rel_orientation );
	out_transform->translation = (info->parent_point + (info->axis * state->q)) - out_transform->get_orientation() * info->child_point;
}

//

static void cylindrical_transform( const JointInfo *info, const JointState *state, Transform *out_transform )
{
	// Combine revolute and prismatic along same axis.
	const Matrix Rrot ( Quaternion(info->axis, state->r) );
	out_transform->set_orientation( info->rel_orientation * Rrot );
	out_transform->translation = (info->parent_point + (info->axis * state->p)) - out_transform->get_orientation() * info->child_point;
}

//

static void spherical_transform( const JointInfo *info, const JointState *state, Transform *out_transform )
{
	const Matrix Rrot ( Quaternion( state->w, state->x, state->y, state->z ) );
	out_transform->set_orientation( Rrot * info->rel_orientation );
	out_transform->translation = info->parent_point - out_transform->get_orientation() * info->child_point;
}

//

static void translational_transform( const JointInfo *info, const JointState *state, Transform *out_transform )
{
	out_transform->set_orientation( info->rel_orientation );
	out_transform->translation = info->child_point + Vector(state->px, state->py, state->pz);
}

//

static void loose_transform( const JointInfo *info, const JointState *state, Transform *out_transform )
{
	const Matrix Rrot ( Quaternion( state->w, state->x, state->y, state->z ) );
	out_transform->set_orientation( Rrot * info->rel_orientation );
	out_transform->translation = info->child_point + Vector(state->px, state->py, state->pz);
}

// by JointType
//
static const JointTransform joint_transforms[] =
{
	fixed_transform,
	prismatic_transform,
	revolute_transform,
	cylindrical_transform,
	spherical_transform,
	translational_transform,
	loose_transform
};

//

bool EngineInstanceJoint::get_transform( Transform *out_transform, bool force )
{
	if( !dirty && !force ) {
		return false;
	}

	dirty = false;

	// (the shipped code only tests for JT_NONE and indexes the table with
	// whatever else the type is)
	if( info.type < JT_FIXED || info.type > JT_LOOSE ) {
		return false;
	}

	joint_transforms[info.type]( &info, &state, out_transform );

	return true;
}

//

void EngineInstanceJoint::set_state_vector( const float *values )
{
	dirty = true;

	switch( info.type ) {

	case JT_FIXED:
		break;

	case JT_REVOLUTE:
	case JT_PRISMATIC:
		state.q = (info.min0 > values[0]) ? info.min0 : (info.max0 < values[0]) ? info.max0 : values[0] ;
		break;

	case JT_CYLINDRICAL:
		state.p = values[0];
		state.r = values[1];
		break;

	case JT_SPHERICAL:
		state.w = values[0];
		state.x = values[1];
		state.y = values[2];
		state.z = values[3];
		break;

	case JT_TRANSLATIONAL:
		state.px = values[0];
		state.py = values[1];
		state.pz = values[2];
		break;

	case JT_LOOSE:
		state.px = values[0];
		state.py = values[1];
		state.pz = values[2];
		state.w = values[3];
		state.x = values[4];
		state.y = values[5];
		state.z = values[6];
		break;

	default:
		break;
	}
}

//

void EngineInstanceJoint::get_state_vector( float *out_values ) const
{
	switch( info.type ) {

	case JT_REVOLUTE:
	case JT_PRISMATIC:
		out_values[0] = state.q;
		break;

	case JT_CYLINDRICAL:
		out_values[0] = state.p;
		out_values[1] = state.r;
		break;

	case JT_SPHERICAL:
		out_values[0] = state.w;
		out_values[1] = state.x;
		out_values[2] = state.y;
		out_values[3] = state.z;
		break;

	case JT_TRANSLATIONAL:
		out_values[0] = state.px;
		out_values[1] = state.py;
		out_values[2] = state.pz;
		break;

	case JT_LOOSE:
		out_values[0] = state.px;
		out_values[1] = state.py;
		out_values[2] = state.pz;
		out_values[3] = state.w;
		out_values[4] = state.x;
		out_values[5] = state.y;
		out_values[6] = state.z;
		break;

	default:
		break;
	}
}
