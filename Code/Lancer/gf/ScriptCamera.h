#pragma once

#ifndef LANCER_GF_SCRIPTCAMERA_H
#define LANCER_GF_SCRIPTCAMERA_H

#include "gf/ThornComponent.h"

/*
 * gf/ScriptCamera.h
 *
 * The camera entities of a script (gf/ScriptCamera.cpp). A camera entity
 * holds an entry of the scripts' camera table (256 room cameras with the
 * frame, field of view and planes the script gives them, a priority and
 * whether they may be the active one): only the active camera, the one of
 * the highest priority, reaches the room's camera (supt/BaseCamera.h). It
 * converts between the script's space and the room's (Thorn_Component's
 * csys). A camera reference forwards to the camera entity of its name.
 */

struct BaseCamera;

struct Thorn_Camera : Thorn_Component
{
	Thorn_Camera(const Csys& csys, ThornScript* script, const ThornEntity& entity);

	// The entry of the camera table made for the room camera.
	void create(BaseCamera* camera, int priority, bool may_be_active);

	// Out of the table.
	void stop() override;

	INSTANCE_INDEX get_instance() override
	{
		return -1;
	}

	// IGeoTransformControl
	DEFMETHOD(set_position)(const Vector& position) override;
	DEFMETHOD(set_orientation)(const Matrix& orientation) override;
	DEFMETHOD(get_position)(Vector& position) override;
	DEFMETHOD(get_orientation)(Matrix& orientation) override;

	// ICompoundControl
	DEFMETHOD(set_transform)(const Transform& transform) override;
	DEFMETHOD(get_transform)(Transform& transform) override;

	// ICameraControl
	DEFMETHOD(set_h_fov)(SINGLE fov) override;
	DEFMETHOD(set_near_plane_distance)(SINGLE nearDist) override;
	DEFMETHOD(set_far_plane_distance)(SINGLE farDist) override;
	DEFMETHOD(get_h_fov)(SINGLE& fov) override;
	DEFMETHOD(get_near_plane_distance)(SINGLE& nearDist) override;
	DEFMETHOD(get_far_plane_distance)(SINGLE& farDist) override;

	int			index;			// in the camera table (-1: none)
};

struct Thorn_CameraReference : Thorn_Component
{
	// The camera entity of the label in the running scripts.
	Thorn_CameraReference(const Csys& csys, ThornScript* script, const ThornEntity& entity);

	void stop() override
	{
		reference = nullptr;
	}

	INSTANCE_INDEX get_instance() override;

	// IGeoTransformControl
	DEFMETHOD(set_position)(const Vector& position) override;
	DEFMETHOD(set_orientation)(const Matrix& orientation) override;
	DEFMETHOD(get_position)(Vector& position) override;
	DEFMETHOD(get_orientation)(Matrix& orientation) override;

	// ICompoundControl
	DEFMETHOD(set_transform)(const Transform& transform) override;
	DEFMETHOD(get_transform)(Transform& transform) override;

	// ICameraControl
	DEFMETHOD(set_h_fov)(SINGLE fov) override;
	DEFMETHOD(set_near_plane_distance)(SINGLE nearDist) override;
	DEFMETHOD(set_far_plane_distance)(SINGLE farDist) override;
	DEFMETHOD(get_h_fov)(SINGLE& fov) override;
	DEFMETHOD(get_near_plane_distance)(SINGLE& nearDist) override;
	DEFMETHOD(get_far_plane_distance)(SINGLE& farDist) override;

	Thorn_Component*	reference;
};

#endif // LANCER_GF_SCRIPTCAMERA_H
