#include <math.h>

#include <list>

#include <Common/Common.h>
#include <Common/RtcSlider.h>

#include "Interface/LoadingScreen.h"
#include "Interface/Win3D.h"
#include "cmn/ArchetypeCache.h"
#include "cmn/FadeToBlack.h"
#include "cmn/Letterbox.h"
#include "cmn/MaterialLib.h"
#include "cmn/Mouse.h"
#include "cmn/OpenGL.h"
#include "cmn/RenderMgr.h"
#include "cmn/Sound.h"
#include "cmn/SoundArch.h"
#include "cmn/Timing.h"
#include "gf/CharacterInfo.h"
#include "gf/CharacterObject.h"
#include "gf/LocationController.h"
#include "gf/MissionBriefing.h"
#include "gf/RoomControl.h"
#include "gf/RoomShips.h"
#include "gf/ScriptSequence.h"
#include "nn/NN_ArrivalText.h"
#include "nn/Player.h"
#include "supt/BaseCamera.h"
#include "supt/Hotspot.h"
#include "supt/LightBulb.h"
#include "supt/Support.h"
#include "supt/SupportHandler.h"
#include "supt/SupportObject.h"

/*
 * supt/Support.cpp
 *
 * The game flow's base state: what is started and shut down with the client,
 * what entering and leaving a base sets up and releases, and the frame - the
 * time step (none for the two frames after a script started or ended), the
 * updates of the script sequences, the location, the room's objects, the
 * letterbox, the fade and the hotspots, the room and the interface drawn, and
 * the state to go to.
 */

unsigned int scriptDuration = 0;

namespace
{
	// The sound classes of the bases (SoundArch_LoadClasses).
	const int BASE_SOUND_CLASSES = 2;

	// Sound_SetViewMode's mode of the bases.
	const int BASE_VIEW_MODE = 3;

	bool scriptLaunch = false;			// Support_EndInSpaceflight
	bool shipLaunch = false;			// Support_LaunchShip
	bool exitRequested = false;			// (nothing sets it)
	float timeRemainder = 0.0f;			// the part of a millisecond the script sequences did not get
	unsigned int stopFrame = 0;			// no time passes up to this frame

	// The frame's updates.
	void Support_Update(double dt)
	{
		// The script sequences run in whole milliseconds; the rest is kept
		// for the next frame.
		const float time = static_cast<float>(timeRemainder + dt);
		const double ms = floor(time * 1000.0);
		timeRemainder = static_cast<float>(time - ms * 0.001);
		scriptSequences.update(static_cast<int>(ms));

		const float seconds = static_cast<float>(dt);
		locationController.update(seconds);

		for (SupportObject* object : *SupportObject::all())
		{
			if (!object->skip_update)
			{
				object->update(dt);
			}
		}

		Letterbox_Update(LocationController_GetCamera(), seconds);
		FadeToBlack_Update(seconds);
		SupportHandler_Update(seconds);

		// The mouse comes back once the letterbox and the fade are gone and
		// the camera is still.
		if (Letterbox_GetTarget() == 0.0 && Letterbox_GetAmount() == 0.0 && FadeToBlack_GetTarget() == 0.0 &&
			FadeToBlack_GetAlpha() == 0.0)
		{
			RoomObject* room = LocationController_GetRoom();
			if (room && !room->is_camera_moving() && !Mouse_IsEnabled())
			{
				Mouse_SetEnabled(true);
			}
		}
	}
}

void Support_Startup(HWND window)
{
	locationController.startup();
	CharacterInfo_LoadScriptPaths();
	CharacterInfo_LoadDefaultScripts();
}

void Support_Shutdown()
{
	CharacterInfo_Shutdown();
	locationController.shutdown();
	SupportObject::clear_all();
	archetypeCache.release();
	Hotspot::report_leaks();
}

bool Support_EnterBase(unsigned int base, unsigned int location, bool skip_arrival)
{
	LoadingScreen_Show();
	locationController.reset();
	locationController.changing_location = true;
	scriptDuration = 0;
	Player_SetBase(base);
	Player_SetLocation(location);
	MissionBriefing_SetBase(base);
	LightsCamera_LoadBulbTextures();
	SoundArch_LoadClasses(BASE_SOUND_CLASSES);
	RefreshLoadingProgress();
	Sound_SetViewMode(BASE_VIEW_MODE);
	RefreshLoadingProgress();
	FadeToBlack_SetAlpha(1.0f);
	FadeToBlack_Fade(0.0f, static_cast<float>(1.0 / fadeTime));
	RefreshLoadingProgress();
	SupportHandler_Init();
	Mouse_SetCursor("arrow", false);
	RefreshLoadingProgress();
	scriptSequences.init();
	timeRemainder = 0.0f;
	RefreshLoadingProgress();
	scriptLaunch = false;
	shipLaunch = false;
	exitRequested = false;
	RoomShips::set_landing(!skip_arrival);
	locationController.base_entered = true;
	RefreshLoadingProgress();

	if (location == 0)
	{
		locationController.enter_base_at_start(base);
	}
	else
	{
		locationController.enter_base(base);
		locationController.play_room_sounds(location);
		locationController.go_to_location(location);
	}
	RefreshLoadingProgress();

	// The arrival text, after the landing script (none without one).
	RoomObject* room = locationController.get_current_room();
	if ((room == nullptr || !room->character_selected) && !skip_arrival)
	{
		if (room && !room->has_landing_script())
		{
			scriptDuration = 0;
		}
		ArrivalText_Show(scriptDuration * 0.001f);
	}
	RefreshLoadingProgress();

	minFrameRateCap = RtcSlider::get_fps_cap();
	return true;
}

void Support_EndInSpaceflight()
{
	FadeToBlack_SetAlpha(1.0f);
	scriptLaunch = true;
}

void Support_LeaveBase()
{
	minFrameRateCap = RtcSlider::get_default_fps_cap();
	locationController.leave_current_base();
	scriptSequences.shutdown();
	ObjectDeformable_ReleaseSharedModel();
	CharacterInfo_ResetScripts();
	Sound_Shutdown();
	SoundArch_ReleaseClasses(BASE_SOUND_CLASSES);
	LightsCamera_ReleaseBulbTextures();
	archetypeCache.release();
	Player_SetBase(0);
	Player_SetLocation(0);
}

void Support_FreezeTime()
{
	stopFrame = Timing_GetFrameCount() + 2;
}

void Support_LaunchShip()
{
	shipLaunch = true;
}

int Support_Frame()
{
	double dt = Timing_GetDelta();
	if (static_cast<unsigned int>(Timing_GetFrameCount()) <= stopFrame)
	{
		dt = 0.0;
	}

	if (!Timing_IsGameSuspended())
	{
		Support_Update(dt);
		MaterialLib_Update(static_cast<float>(dt));
	}
	else
	{
		SupportHandler_MouseLeave();
	}

	if (RenderMgr_BeginScene())
	{
		glViewportCamera(nullptr, __FILE__, __LINE__);
		glClearColor(0.0f, 0.0f, 0.0f, 1.0f);
		glClear(GL_COLOR_BUFFER_BIT | GL_DEPTH_BUFFER_BIT);
		locationController.draw_current_room();
		glClear(GL_DEPTH_BUFFER_BIT);
		glDepthFunc(D3DCMP_LESSEQUAL);
		Win3D_Draw();
		if (!Timing_IsSuspended())
		{
			FadeToBlack_Draw(LocationController_GetCamera());
		}
		RenderMgr_EndScene();
		RenderMgr_SwapBuffers();
	}
	LoadingScreen_Start();
	Sound_SetViewMode(BASE_VIEW_MODE);
	Sound_Update(LocationController_GetCamera(), static_cast<float>(dt));

	int result = 0;
	if (scriptLaunch)
	{
		result = SUPPORT_SPACEFLIGHT;
	}
	else if (exitRequested)
	{
		result = SUPPORT_EXIT;
	}
	if (shipLaunch)
	{
		shipLaunch = false;
		result = SUPPORT_LAUNCH;
	}
	return result;
}

void Support_RefreshView(int width, int height)
{
	BaseCamera* camera = LocationController_GetCamera();
	if (camera)
	{
		Letterbox_Refresh();
		Letterbox_Update(camera, 0.0f);
	}
}

void MousePoint::set(LPARAM lparam)
{
	x = LOWORD(lparam);
	y = HIWORD(lparam);
}
