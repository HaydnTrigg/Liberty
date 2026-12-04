#include <windows.h>

#include <Common/Common.h>

#include "Interface/Intro.h"
#include "Interface/LoadingScreen.h"
#include "Interface/Win3D.h"
#include "Main.h"
#include "cmn/RGBA.h"
#include "cmn/RenderMgr.h"
#include "gf/Environment.h"
#include "gf/Gameflow.h"
#include "nn/NN_Chat.h"
#include "nn/NeuroNet.h"
#include "nn/Player.h"
#include "supt/Support.h"
#include "supt/SupportHandler.h"

/*
 * gf/Gameflow.cpp
 *
 * The game flow's base state (main.cpp's environment while the player is in
 * a base): it hands the window's input to supt/SupportHandler and the frames
 * to supt/Support. A base to enter is set by enter() and entered at the next
 * frame: the neural net is created and the player's base and location are
 * entered.
 */

namespace
{
	struct GF : public IEnvironment
	{
		bool key_message(U32 window, U32 message, U32 wParam, U32 lParam) override;
		bool unknown04(U32 window, U32 message, U32 wParam) override;
		bool mouse_move(U32 window, U32 wParam, U32 lParam) override;
		bool mouse_button(U32 window, U32 message, U32 wParam, U32 lParam) override;
		bool mouse_wheel(U32 window, U32 wParam, U32 lParam) override
		{
			return true;
		}
		void mouse_leave() override;
		void unknown18(U32 unknown) override
		{
		}
		int get_type() override
		{
			return 1;
		}

		void init() override;
		void shutdown() override;
		void unknown28() override
		{
		}
		void refresh_view(U32 width, U32 height) override;
		bool enter(bool skip_arrival) override;
		void leave() override;
		int update(float dt) override;

		bool enter_pending = false;		// a base to enter at the next frame
		bool entered = false;			// the base entered: the frames go to supt/Support
		bool skip_arrival = false;		// Support_EnterBase's skip_arrival
	};

	// Constant-initialised (a vtable and three flags): no order with other units.
	GF gf;
}

// A key message: everything is taken.
bool GF::key_message(U32 window, U32 message, U32 wParam, U32 lParam)
{
	if (Chat_IsInputOpen())
	{
		return true;
	}

	switch (message)
	{
	case WM_KEYDOWN:
	case WM_SYSKEYDOWN:
		SupportHandler_KeyDown(window, wParam, lParam);
		break;
	case WM_KEYUP:
	case WM_SYSKEYUP:
		SupportHandler_KeyUp(window, wParam, lParam);
		break;
	}
	return true;
}

bool GF::unknown04(U32 window, U32 message, U32 wParam)
{
	return SupportHandler_Unknown04(window, message, wParam);
}

bool GF::mouse_move(U32 window, U32 wParam, U32 lParam)
{
	MousePoint point;
	point.set(lParam);
	SupportHandler_MouseMove(&point);
	return true;
}

bool GF::mouse_button(U32 window, U32 message, U32 wParam, U32 lParam)
{
	MousePoint point;
	point.set(lParam);
	return SupportHandler_MouseButton(message, &point);
}

void GF::mouse_leave()
{
	SupportHandler_MouseLeave();
}

void GF::init()
{
	Support_Startup(mainWindow);
	enter_pending = false;
	entered = false;
}

void GF::shutdown()
{
	Support_Shutdown();
}

bool GF::enter(bool skip)
{
	enter_pending = true;
	entered = false;
	skip_arrival = skip;
	return true;
}

void GF::leave()
{
	Support_LeaveBase();
	NeuroNet_Destroy();
	enter_pending = false;
}

int GF::update(float dt)
{
	if (enter_pending)
	{
		enter_pending = false;
		RefreshLoadingProgress();
		NeuroNet_Create(true);
		RefreshLoadingProgress();

		const unsigned int base = *Player_GetBase();
		unsigned int location = Player_GetLocation();
		if (!SinglePlayer() && location != 0)
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR),
				"%s(%d) : *** ERROR: Invalid non-empty location %d in multiplayer\n", __FILE__, __LINE__, location);
			location = 0;
		}

		if (!IsNullID(base))
		{
			Support_EnterBase(base, location, skip_arrival);
		}
		RefreshLoadingProgress();
		entered = true;

		if (!SinglePlayer() && !Main_IsReturningToIntro())
		{
			Chat_ShowMessageWindow(true);
		}
		RefreshLoadingProgress();
	}

	if (!Main_IsReturningToIntro() && entered)
	{
		return Support_Frame();
	}

	Intro_ClearScreen(RGBA(0, 0, 0, 255));
	if (RenderMgr_BeginScene())
	{
		if (!Main_IsReturningToIntro())
		{
			Win3D_Draw();
		}
		RenderMgr_EndScene();
		RenderMgr_SwapBuffers();
	}

	LoadingScreen_Start();
	return 0;
}

void GF::refresh_view(U32 width, U32 height)
{
	Support_RefreshView(width, height);
}

IEnvironment* Gameflow_Get()
{
	return &gf;
}
