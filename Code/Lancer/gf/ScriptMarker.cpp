#include "gf/ScriptMarker.h"

/*
 * gf/ScriptMarker.cpp
 *
 * A marker entity of a script: a frame of its own that the script moves, in
 * the space of the scene (Thorn_Component's csys converts to the room's
 * space). A marker reference forwards to the marker entity it refers to.
 */

Thorn_Marker::Thorn_Marker(const Csys& csys, ThornScript* script, const ThornEntity& entity)
	: Thorn_Component(csys, script, entity)
{
	frame.set_identity();
}

GENRESULT Thorn_Marker::set_position(const Vector& position)
{
	frame.pos = csys.trans_from_frame(position);
	return GR_OK;
}

GENRESULT Thorn_Marker::set_orientation(const Matrix& orientation)
{
	frame.orient = csys.trans_from_frame(orientation);
	return GR_OK;
}

GENRESULT Thorn_Marker::set_transform(const Transform& transform)
{
	frame.pos = csys.trans_from_frame(transform.translation);
	frame.orient = csys.trans_from_frame(static_cast<const Matrix&>(transform));
	return GR_OK;
}

GENRESULT Thorn_Marker::get_position(Vector& position)
{
	position = csys.trans_to_frame(frame.pos);
	return GR_OK;
}

GENRESULT Thorn_Marker::get_orientation(Matrix& orientation)
{
	orientation = csys.trans_to_frame(frame.orient);
	return GR_OK;
}

GENRESULT Thorn_Marker::get_transform(Transform& transform)
{
	transform.translation = csys.trans_to_frame(frame.pos);
	static_cast<Matrix&>(transform) = csys.trans_to_frame(frame.orient);
	return GR_OK;
}

Thorn_MarkerReference::Thorn_MarkerReference(const Csys& csys, ThornScript* script, const ThornEntity& entity)
	: Thorn_Component(csys, script, entity)
{
	reference = nullptr;
}
