#include "EngBase.h"

#include "EngineInstance.h"

/*
 * EngineInstance.cpp
 *
 * See EngineInstance.h.
 */

FreeList EngineInstance::free_list( sizeof(EngineInstance) );

//

void *EngineInstance::operator new( size_t )
{
	return free_list.allocate();
}

//

void EngineInstance::operator delete( void *ptr )
{
	free_list.release( ptr );
}

//

EngineInstance::EngineInstance( EngineArchetype *_archetype ) : parent( NULL ), next( NULL ), prev( NULL ), bounding_sphere_center( 0.0f, 0.0f, 0.0f )
{
	ei_f_flags = 0;
	instance_handler = NULL;
	root_archetype = NULL;
	user_data = 0;
	part = NULL;
	archetype = _archetype;
	bounding_sphere_radius = -1.0f;
}

//

bool EngineInstance::remove_child( EngineInstance *child )
{
	children.unlink( child );

	child->parent = NULL;
	child->next = NULL;
	child->prev = NULL;

	return true;
}

//

bool EngineInstance::add_child( EngineInstance *child, const JointInfo *joint_info )
{
	child->joint.set_info( joint_info );

	children.link( child );

	child->parent = this;

	set_dirty_bounding_sphere( true );

	return true;
}

//

void EngineInstance::set_bounding_sphere( float radius, const Vector & center, bool dont_recurse )
{
	if( dont_recurse ) {
		instance_handler->set_centered_radius( this->get_index(), radius, center );
	}
	else {
		bounding_sphere_radius = radius;
		bounding_sphere_center = center;
	}

	set_dirty_bounding_sphere( dont_recurse );
}

//

void EngineInstance::get_centered_radius( float *out_radius, Vector *out_center )
{
	instance_handler->get_centered_radius( this->get_index(), out_radius, out_center );
}

//

bool EngineInstance::set_dirty_bounding_sphere( bool dirty_self_also )
{
	EngineInstance *instance;

	if( dirty_self_also ) {
		instance = this;
	}
	else {
		instance = parent;
	}

	while( instance && instance->bounding_sphere_radius != -1.0f ) {
		instance->bounding_sphere_radius = -1.0f;
		instance = instance->parent;
	}

	return true;
}

//

bool EngineInstance::get_bounding_sphere( bool recursive, float *out_radius, Vector *out_center )
{
	// THIS FUNCTION ASSUMES THAT THE CURRENT STATE IS CORRECT
	// i.e. that any lazy evaluation has been updated to current.
	//

	if( !recursive ) {
		// return only this instance's sphere
		//
		get_centered_radius( out_radius, out_center );
		return true;
	}

	if( bounding_sphere_radius > 0.0f) {
		// return cached value
		//
		*out_radius = bounding_sphere_radius;
		*out_center = bounding_sphere_center;
		return true;
	}

	// compute current value
	//

	float compound_radius, root_radius, c_radius;
	Vector compound_center, root_center, c_center;

	// get center and transform to world space
	//
	const Transform & root_trans = instance_handler->get_transform( this->get_index() );

	get_centered_radius( &root_radius, &root_center );

	root_center = root_trans * root_center;

	float min_x = root_center.x - root_radius;
	float max_x = root_center.x + root_radius;
	float min_y = root_center.y - root_radius;
	float max_y = root_center.y + root_radius;
	float min_z = root_center.z - root_radius;
	float max_z = root_center.z + root_radius;

	EngineInstance *child_instance;

	// find a good center
	//
	for( child_instance = children.first(); child_instance; child_instance = child_instance->next ) {

		// get center and transform to world space
		//
		const Transform & c_trans = child_instance->instance_handler->get_transform( child_instance->get_index() );

		child_instance->get_bounding_sphere( true, &c_radius, &c_center );

		c_center = c_trans * c_center;

		min_x = Tmin( min_x, c_center.x - c_radius );
		max_x = Tmax( max_x, c_center.x + c_radius );

		min_y = Tmin( min_y, c_center.y - c_radius );
		max_y = Tmax( max_y, c_center.y + c_radius );

		min_z = Tmin( min_z, c_center.z - c_radius );
		max_z = Tmax( max_z, c_center.z + c_radius );
	}

	compound_center = 0.5f * Vector( max_x + min_x, max_y + min_y, max_z + min_z );
	compound_radius = 0.5f * Tmax( Tmax( max_x - min_x, max_y - min_y ), max_z - min_z );

	// check root radius
	//
	float r_rad = (compound_center - root_center).magnitude() + root_radius;
	if( r_rad > compound_radius ) {
		compound_radius = r_rad;
	}

	// check child radii
	//
	for( child_instance = children.first(); child_instance; child_instance = child_instance->next ) {

		const Transform & c_trans = child_instance->instance_handler->get_transform( child_instance->get_index() );

		child_instance->get_bounding_sphere( true, &c_radius, &c_center );

		c_radius += ((c_trans * c_center) - compound_center).magnitude();

		if( c_radius > compound_radius ) {
			compound_radius = c_radius;
		}
	}

	// back to root local
	compound_center = compound_center * root_trans;

	// update cache
	*out_radius = bounding_sphere_radius = compound_radius;
	*out_center = bounding_sphere_center = compound_center;

	return true;
}

//

// Tells the handlers of the instances below 'instance' that their instance
// moved, as far down as they ask for it.
//
static void joints_changed_below( EngineInstance *instance )
{
	for( EngineInstance *child_instance = instance->children.first(); child_instance; child_instance = child_instance->next ) {
		if( child_instance->instance_handler->joint_changed( child_instance->get_index() ) ) {
			joints_changed_below( child_instance );
		}
	}
}

//

bool EngineInstance::update_joint( void )
{
	if( parent ) {

		bool changed = joint.get_transform( &joint_transform, false );

		const Transform & pX = parent->instance_handler->get_transform( parent->get_index() );

		instance_handler->set_transform( this->get_index(), pX * joint_transform );

		if( changed ) {
			set_dirty_bounding_sphere( true );

			if( instance_handler->joint_changed( this->get_index() ) ) {
				joints_changed_below( this );
			}
		}
	}

	// As shipped: the result says nothing.
	return false;
}
