#pragma once

#ifndef LANCER_INTERFACE_WINOBJECT_H
#define LANCER_INTERFACE_WINOBJECT_H

#include "cmn/RGBA.h"
#include "Interface/Object3D.h"
#include "Interface/Win3D.h"

/*
 * Interface/WinObject.h
 *
 * The windows that show a model. WinObject is a window with a model
 * (Interface/Object3D.h) at the window's transform, optionally with its wire
 * frame over it; UIWinObject (Interface/UIWin.h) derives from it. WinButton
 * is a model that turns about its y axis while the mouse is over it and turns
 * back when the mouse leaves; the HUD's buttons (space/HUD.cpp) derive from
 * it. Interface/Object3D.cpp defines the members that are not inline.
 */

struct WinObject : public Win3D
{
	WinObject() : wire(false), noMesh(false), unknownA4_2(false)
	{
	}

	// Before the window is deleted: the model released.
	void on_close() override
	{
		if (object.is_valid())
			object.release();
		Win3D::on_close();
	}

	// The window's and the model's position.
	void move_to(const Vector& position) override
	{
		transform.translation = position;
		object.set_position(position);
	}

	// The children, then the model at the window's transform.
	void update() override
	{
		Win3D::update();
		object.set_transform(transform);
	}

	// The model through the interface camera, then its wire frame.
	void draw() override;

	// The model loaded and the window set up under its parent (setup());
	// false if there is no model (the HUD's buttons: their ini key "object").
	bool create(Win3D* parent, const char* file, const char* materials);

	// The window's transform, and the model at it.
	void set_transform(const Transform& t)
	{
		transform = t;
		object.set_transform(transform);
		object.update();
	}

	Object3D object;			// the window's model
	bool wire;					// the model's wire frame is drawn over it, in wireColor
	bool noMesh;				// the model itself is not drawn (only its wire frame, if any)
	bool unknownA4_2;
	RGBA wireColor;
};

struct WinButton : public WinObject
{
	WinButton() : mouseOver(false), angle(0.0f), speed(180.0f), unknownE8(0.85f), unknownEC(0.75f), unknownF0(false)
	{
	}

	// The mouse is inside the model's bounding box on the screen (the
	// argument is not used).
	bool hit_test(const Vector& mouse) override;

	// The orientation; the transform at rest is the window's.
	void turn_to(const Matrix& orientation) override
	{
		static_cast<Matrix&>(transform) = orientation;
		base = transform;
		object.set_transform(transform);
		object.update();
	}

	// The position, kept in the transform at rest too.
	void move_to(const Vector& position) override
	{
		transform.translation = position;
		base.translation = position;
		transform = base;
		object.set_transform(transform);
		object.update();
	}

	// The model turned by angle about its y axis from the transform at rest.
	void update() override;
	// The model, its wire frame, then the children.
	void draw() override;

	void on_mouse_over(const Vector& mouse) override
	{
		mouseOver = hit_test(mouse);
	}

	void on_mouse_leave(const Vector& mouse) override
	{
		mouseOver = false;
	}

	Transform base;				// the window's transform at rest (the model turns from it)
	bool mouseOver;
	float angle;				// degrees about y (0: at rest)
	float speed;				// degrees per second (180)
	float unknownE8;			// (0.85)
	float unknownEC;			// (0.75)
	bool unknownF0;
};

#endif // LANCER_INTERFACE_WINOBJECT_H
