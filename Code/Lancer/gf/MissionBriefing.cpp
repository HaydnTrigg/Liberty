#include <map>

#include <Common/Common.h>
#include <Common/Universe.h>

#include "Interface/InterfaceSound.h"
#include "Interface/Intro.h"
#include "Interface/LoadingScreen.h"
#include "Interface/StaticControl.h"
#include "Interface/Win3D.h"
#include "cmn/Mouse.h"
#include "cmn/RGBA.h"
#include "cmn/RenderMgr.h"
#include "cmn/Sound.h"
#include "gf/Environment.h"
#include "gf/MissionBriefing.h"
#include "nn/NN_StoryStar.h"
#include "nn/NeuroNet.h"
#include "nn/Player.h"

/*
 * gf/MissionBriefing.cpp
 *
 * The mission briefing: the game flow's state between a mission's start and
 * the flight (main.cpp asks for it). It keeps a "BriefingParentWindow" static
 * control over the screen; each frame the screen is drawn and, once the
 * mission's objectives are there, the neural net's navigation map is opened
 * on the briefing (and the system's music played). When the map says the
 * briefing is done, the next state follows (2).
 */

namespace
{
	struct MissionBriefing : public IEnvironment
	{
		bool key_message(U32 window, U32 message, U32 wParam, U32 lParam) override
		{
			return true;
		}
		bool unknown04(U32 window, U32 message, U32 wParam) override
		{
			return true;
		}
		bool mouse_move(U32 window, U32 wParam, U32 lParam) override
		{
			return true;
		}
		bool mouse_button(U32 window, U32 message, U32 wParam, U32 lParam) override
		{
			return true;
		}
		bool mouse_wheel(U32 window, U32 wParam, U32 lParam) override
		{
			return true;
		}
		void mouse_leave() override
		{
		}
		void unknown18(U32 unknown) override
		{
		}
		int get_type() override
		{
			return 3;
		}

		void init() override;
		void shutdown() override;
		void unknown28() override
		{
		}
		void refresh_view(U32 width, U32 height) override
		{
		}
		bool enter(bool skip_arrival) override;
		void leave() override;
		int update(float dt) override;

		// The frame's sounds updated and the screen drawn.
		void draw(float dt);
		// Back to the state before the map was opened.
		void close();

		bool map_pending = false;			// the briefing not yet shown on the navigation map
		StaticControl* parent_window = nullptr;	// "BriefingParentWindow"
		bool opening_map = false;			// while the navigation map is created (nn/NN_NavMap)
		bool done = false;					// set by nn/NN_NavMap: the briefing is done
		unsigned int base = 0;				// the base the player is in (MissionBriefing_SetBase)
		bool inactive = false;				// not entered (or done)
	};

	// Constant-initialised: no order with other units.
	MissionBriefing briefing;
}

void MissionBriefing::init()
{
	map_pending = true;
	opening_map = false;
	done = false;
	base = 0;
	inactive = true;
	parent_window = static_cast<StaticControl*>(
		Win3D_CreateWindow("BriefingParentWindow", "StaticControl", nullptr, 0));
	if (parent_window != nullptr)
	{
		parent_window->init("Interface\\NeuroNet\\Inventory\\repairblackbox.3db", Vector(0.0f, 0.0f, 0.0f), nullptr,
			Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, true, 0, 0, false,
			Vector(0.0f, 0.0f, 0.0f));
		parent_window->move_to(Vector(-0.62f, 0.3f, -1.25f));
		parent_window->hide();
	}
}

void MissionBriefing::shutdown()
{
	if (parent_window != nullptr)
	{
		Win3D_Destroy(parent_window);
		parent_window = nullptr;
	}
}

bool MissionBriefing::enter(bool skip_arrival)
{
	inactive = false;
	return true;
}

void MissionBriefing::close()
{
	inactive = true;
	done = false;
	map_pending = true;
	parent_window->hide();
	Player_SetBase(0);
	NeuroNet_Destroy();
	StoryStar_ClearObjectives();
}

// The briefing left: the navigation map's window hidden.
void MissionBriefing::leave()
{
	if (!map_pending && parent_window != nullptr)
	{
		close();
		Win3D* map = parent_window->child;
		if (map != nullptr)
		{
			map->handle_command(WIN_COMMAND_HIDE, 0, 0);
		}
	}
}

void MissionBriefing::draw(float dt)
{
	Sound_Update(nullptr, dt);
	if (RenderMgr_BeginScene())
	{
		Intro_ClearScreen(RGBA(0, 0, 0, 255));
		Win3D_Draw();
		RenderMgr_EndScene();
		RenderMgr_SwapBuffers();
	}
}

int MissionBriefing::update(float dt)
{
	if (dt == 0.0f || done)
	{
		draw(dt);
		if (done && InterfaceSound_IsPlaying())
		{
			return 0;
		}
	}

	if (inactive)
	{
		return 0;
	}

	if (map_pending)
	{
		// Nothing to brief (or no window to brief in): the flight follows at once.
		if (parent_window == nullptr || Player_GetObjectiveCount() == 0 || missionObjectives.empty())
		{
			StoryStar_ClearObjectives();
			return 2;
		}
		const unsigned int strid = missionObjectives.begin()->second.text.strid;
		if (strid == 2 || strid == 1)
		{
			StoryStar_ClearObjectives();
			return 2;
		}

		map_pending = false;
		NeuroNet_Create(false);
		parent_window->show();
		Player_SetBase(base);
		opening_map = true;
		Win3D* map = Win3D_CreateWindow("NeuroNetNavMap", "NeuroNetNavMap", parent_window, 0);
		if (map == nullptr)
		{
			opening_map = false;
			close();
			return 2;
		}
		map->handle_command(WIN_COMMAND_SHOW, 0, 0);
		map->show();
		opening_map = false;
		Mouse_SetCursor("arrow", false);
		Mouse_SetEnabled(true);
		const Universe::ISystem* system = Universe::get_system(Player_GetSystem());
		if (system != nullptr)
		{
			const unsigned int music = system->get_music();
			Sound_PlayMusic(reinterpret_cast<const ID_String&>(music), true, -1.0f);
		}
	}

	draw(dt);
	if (done)
	{
		close();
		return 2;
	}

	LoadingScreen_Start();
	Mouse_SetEnabled(true);
	return 0;
}

IEnvironment* MissionBriefing_Get()
{
	return &briefing;
}

bool MissionBriefing_IsOpeningMap()
{
	return briefing.opening_map;
}

void MissionBriefing_SetDone()
{
	briefing.done = true;
}

void MissionBriefing_SetBase(unsigned int b)
{
	briefing.base = b;
}
