#pragma once

#ifndef LANCER_SPACE_SCRIPTCAM_H
#define LANCER_SPACE_SCRIPTCAM_H

#include <Common/TString.h>
#include <x86math/3dMath.h>

#include "space/GameCamera.h"

/*
 * space/scriptcam.h
 *
 * The camera of space that a Thorn script moves (space/scriptcam.cpp): the
 * script's camera entity is bound to a control that keeps the position and
 * orientation the script sets, its "main_object" entity to a control that
 * reports a game object's, both in the script's frame. While it is the view
 * the letterbox is on and the player's ship is invincible; the view is done
 * when the script is complete.
 *
 * (gf/ScriptCamera.cpp's cameras of the scripts of the bases are another
 * thing.)
 */

struct GameObjectGeoTransformControl;
struct IScriptEngine;
struct SCGeoTransformControl;

class ScriptCamera : public GameCamera
{
public:
	ScriptCamera();
	~ScriptCamera();

	// GameCamera
	const char* get_name() override
	{
		return "ScriptCamera";
	}
	bool is_finished() override;
	bool activate(const ViewRect* pane) override;
	void deactivate() override;
	void update(float dt) override;

	// The script (its file), the game object it moves along with and the
	// script's frame in the world (null: kept).
	void set_script(const char* name, IObjRW* object, const Transform* frame);

	// The script's engine let go of.
	void release_script();

	IScriptEngine* engine;
	SCGeoTransformControl* camera_control;
	GameObjectGeoTransformControl* object_control;
	int camera_entity;					// -1: none
	int object_entity;
	TString<260> name;					// the script's file (MAX_PATH)
	Transform frame;					// the script's frame in the world
};

#endif // LANCER_SPACE_SCRIPTCAM_H
