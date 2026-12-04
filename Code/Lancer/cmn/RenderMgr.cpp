#include <ctype.h>
#include <float.h>
#include <io.h>
#include <stdio.h>
#include <stdlib.h>

#include <windows.h>

#include <Common/Common.h>
#include <Common/RenderDisplayList.h>
#include <DACOM/DACOM.h>
#include <DACOM/TSmartPointer.h>
#include <DALib/DALib.h>
#include <RP9/GammaControl.h>
#include <RP9/RenderPipeline.h>
#include <RP9/RPTexture.h>
#include <RP9/VertexBufferManager.h>
#include <Shading/IMaterialBatcher.h>

#include "Config.h"
#include "Main.h"
#include "PerfOptions.h"
#include "Interface/Win3D.h"
#include "cmn/Font.h"
#include "cmn/Mouse.h"
#include "cmn/OpenGL.h"
#include "cmn/RenderMgr.h"
#include "gf/Environment.h"

/*
 * cmn/RenderMgr.cpp
 *
 * The game window and the render pipeline's device (DALib::Pipeline): the
 * window's style and size (full screen: a pop-up at least as large as the
 * desktop), the render buffers in the configuration's display mode with
 * their fallbacks, the frame, the screen shots, and three options:
 * gamma_ramp, DitherControl and MipFilterControlCallback.
 *
 * Direct3D leaves the x87 unit at 24 bits of precision after it made the
 * buffers; the game runs at 53 bits and switches to the device's precision
 * around the scene only.
 */

int screenWidth = 640;
int screenHeight = 480;

namespace
{
	const DWORD WINDOW_STYLE = WS_CAPTION | WS_SYSMENU | WS_MINIMIZEBOX | WS_CLIPCHILDREN;

	// The x87 precision the game runs with and the one Direct3D left after
	// the buffers were made (24 or 53 bits).
	int gamePrecision = 53;
	int devicePrecision = 24;

	float gamma = 1.3f;					// gamma_ramp + 1
	int dither = TRUE;					// DitherControl (16-bit colour only)
	int mipFilter = D3DTEXF_POINT;		// MipFilterControlCallback
	bool deviceReady = true;			// the buffers are there (false while they are made, after a failed flip)
	bool windowActive = true;

	bool windowFullscreen = false;
	HWND renderWindow = nullptr;
	bool sceneBegun = false;
	bool shuttingDown = false;
	int screenShotCount = 0;

	// The frames are drawn: the window is active, or a game in a window runs
	// in the background (ClientConfig::runInactive).
	bool IsDrawn()
	{
		return windowActive || (!windowFullscreen && clientConfig.runInactive);
	}

	// Sets the x87 precision (24 or 53 bits; anything else: unchanged).
	void SetPrecision(int bits)
	{
		if (bits == 24)
		{
			_control87(_PC_24, _MCW_PC);
		}
		else if (bits == 53)
		{
			_control87(_PC_53, _MCW_PC);
		}
		else
		{
			_control87(0, 0);
		}
	}

	// The gamma on the render buffers' gamma control; false if there is
	// none.
	bool SetGamma()
	{
		bool result = false;
		if (DALib::Pipeline)
		{
			COMPTR<IGammaControl> control;
			if (DALib::Pipeline->QueryInterface(IID_IGammaControl, control) == GR_OK)
			{
				control->set_calibration_enable(clientConfig.display.fullscreen);
				result = control->set_gamma_function(IGC_ALL, gamma, 0.0f, 1.0f, 0.0f) >= GR_OK;
			}
		}

		return result;
	}

	// The gamma of the render buffers: gamma_ramp + 1 (the options page's
	// slider).
	struct GammaCallback : public PerfOptions::CallbackClass
	{
		GammaCallback() : CallbackClass("gamma_ramp")
		{
			ids_name = 1332;
		}

		void apply(float v) override
		{
			if (v >= 0.0f)
			{
				gamma = v + 1.0f;
				SetGamma();
			}
		}
	};

	PerfOptions::Registrar gammaOption(new GammaCallback);

	// Dithering (16-bit colour only): off below 0.3.
	struct DitherControlCallback : public PerfOptions::CallbackClass
	{
		DitherControlCallback() : CallbackClass("DitherControl")
		{
			ids_name = 1663;
		}

		void apply(float v) override
		{
			dither = v >= 0.3;
		}
	};

	PerfOptions::Registrar ditherControlOption(new DitherControlCallback);

	// The mip filter of texture stage 0. As shipped it is always point
	// filtering, whatever the value.
	struct MipFilterControlCallback : public PerfOptions::CallbackClass
	{
		MipFilterControlCallback() : CallbackClass("MipFilterControlCallback")
		{
		}

		void apply(float v) override
		{
			mipFilter = D3DTEXF_POINT;
		}
	};

	PerfOptions::Registrar mipFilterControlOption(new MipFilterControlCallback);

	// The screen's size; the window's style, position and size (full
	// screen: a topmost pop-up at least as large as the desktop).
	void SetWindowMode(HWND hwnd, bool fullscreen, U32 width, U32 height)
	{
		screenWidth = width;
		screenHeight = height;
		windowFullscreen = fullscreen;

		if (fullscreen)
		{
			RECT rect;
			GetWindowRect(GetDesktopWindow(), &rect);
			if (width < static_cast<U32>(rect.right))
			{
				width = rect.right;
			}

			if (height < static_cast<U32>(rect.bottom))
			{
				height = rect.bottom;
			}

			SetWindowLongA(hwnd, GWL_STYLE, WS_POPUP);
			SetWindowPos(hwnd, nullptr, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_NOZORDER | SWP_FRAMECHANGED);
			SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, width, height, SWP_NOCOPYBITS);
			ShowWindow(hwnd, SW_SHOWNORMAL);
		}
		else
		{
			SetWindowLongA(hwnd, GWL_STYLE, WINDOW_STYLE);
			SetWindowPos(hwnd, nullptr, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_NOZORDER | SWP_FRAMECHANGED);

			RECT rect = { 0, 0, static_cast<LONG>(width), static_cast<LONG>(height) };
			AdjustWindowRectEx(&rect, GetWindowLongA(hwnd, GWL_STYLE), GetMenu(hwnd) != nullptr, GetWindowLongA(hwnd, GWL_EXSTYLE));
			SetWindowPos(hwnd, HWND_NOTOPMOST, 0, 0, rect.right - rect.left, rect.bottom - rect.top, SWP_NOMOVE | SWP_NOCOPYBITS);
			ShowWindow(hwnd, shuttingDown ? SW_HIDE : SW_SHOWNORMAL);
			InvalidateRect(nullptr, nullptr, TRUE);
		}
	}

	// The render buffers in the mode (a window: the desktop's colour depth,
	// no larger than the desktop), the window, and what depends on the
	// screen's size; false (and a warning) if they could not be made.
	bool CreateBuffers(HWND hwnd, const DisplayMode& requested, DisplayMode& result)
	{
		if (!DALib::Pipeline)
		{
			return false;
		}

		if (requested.width == 0 || requested.height == 0)
		{
			return false;
		}

		DisplayMode mode = requested;
		deviceReady = false;
		if (!mode.fullscreen)
		{
			mode.color_bpp = -1;

			RECT rect;
			GetWindowRect(GetDesktopWindow(), &rect);
			if (static_cast<U32>(rect.right) < mode.width || static_cast<U32>(rect.bottom) < mode.height)
			{
				mode.width = rect.right;
				mode.height = mode.width * 3 / 4;
			}
		}

		mode.depth_bpp = -1;
		mode.adapter = -1;

		bool windowSet = false;
		if (mode.fullscreen)
		{
			SetWindowMode(hwnd, mode.fullscreen, mode.width, mode.height);
			windowSet = true;
		}

		if (DALib::Pipeline->create_buffers(hwnd, reinterpret_cast<RPBUFFERSINFO*>(&mode), reinterpret_cast<RPBUFFERSINFO*>(&result)) != GR_OK)
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: RenderMgr - failed to create_buffers(%d,%d) %d,%d\n", __FILE__, __LINE__, mode.width, mode.height, mode.color_bpp, mode.depth_bpp);
			return false;
		}

		SetGamma();
		if (DALib::VertexBuffer->initialize(1, 0x252, 0xFC00, 0) != GR_OK)
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: %s", __FILE__, __LINE__, "unable to initialize VertexBuffer manager\n");
			return false;
		}

		if (!windowSet)
		{
			SetWindowMode(hwnd, result.fullscreen, result.width, result.height);
		}

		devicePrecision = (_control87(0, 0) & _MCW_PC) == _PC_24 ? 24 : 53;
		if (devicePrecision != gamePrecision)
		{
			SetPrecision(gamePrecision);
		}

		glViewport(0, 0, screenWidth, screenHeight, __FILE__, __LINE__);
		InitializeRichText(screenHeight);
		ReinitializeRichTextFonts();
		glInit(screenWidth, screenHeight);
		Font_Reset(screenWidth, screenHeight);
		Win3D_Resize(screenWidth, screenHeight);
		if (currentEnvironment)
		{
			currentEnvironment->refresh_view(screenWidth, screenHeight);
		}

		Mouse_SetWindowActive(windowActive, screenWidth, screenHeight, windowFullscreen);
		deviceReady = true;
		return true;
	}
}

bool DisplayMode::parse(const CommandLine& command_line)
{
	bool found = false;
	for (U32 i = 0; i < command_line.count; i++)
	{
		const char* word = command_line.words[i];
		if (word[0] != '+' && word[0] != '-')
		{
			continue;
		}

		const bool on = word[0] != '-';
		const char option = static_cast<char>(toupper(word[1]));
		word += 2;

		switch (option)
		{
		case 'F':
			// As shipped: "+F" is a window, "-F" full screen.
			found = true;
			fullscreen = !on;
			break;

		case 'W':
			found = true;
			fullscreen = false;
			break;

		case 'B':
			found = true;
			unknown24 = !on;
			break;

		case 'M':
			found = true;
			switch (atoi(word))
			{
			case 320:
				width = 320;
				height = 240;
				break;

			case 512:
				width = 512;
				height = 384;
				break;

			case 800:
				width = 800;
				height = 600;
				break;

			case 1024:
				width = 1024;
				height = 768;
				break;

			default:
				width = 640;
				height = 480;
				break;
			}
			break;
		}
	}

	return found;
}

HWND RenderMgr_CreateWindow(const char* class_name, const DisplayMode& mode, const char* title)
{
	HINSTANCE instance = GetModuleHandleA(nullptr);
	int width = mode.width ? mode.width : 640;
	int height = mode.height ? mode.height : 480;

	int x, y;
	if (mode.fullscreen)
	{
		x = y = 0;
	}
	else
	{
		// The window's frame around the screen. (As shipped the height is
		// taken from the rectangle even if AdjustWindowRect failed.)
		x = y = CW_USEDEFAULT;
		RECT rect = { 0, 0, width, height };
		if (AdjustWindowRect(&rect, WINDOW_STYLE, FALSE))
		{
			width = rect.right - rect.left;
		}

		height = rect.bottom - rect.top;
	}

	renderWindow = CreateWindowExA(0, class_name, title, WINDOW_STYLE, x, y, width, height, nullptr, nullptr, instance, nullptr);
	return renderWindow;
}

bool RenderMgr_Startup()
{
	bool result = false;
	if (DALib::Pipeline)
	{
		result = DALib::Pipeline->startup(nullptr) >= GR_OK;
	}

	return result;
}

void RenderMgr_Shutdown(bool release)
{
	// Not again while it runs. As shipped a call while it runs clears the
	// flag.
	if (!shuttingDown)
	{
		shuttingDown = true;
		HWND hwnd = renderWindow;
		SetWindowMode(hwnd, false, 10, 10);
		if (DALib::Pipeline && release)
		{
			// A full-screen mode is left for a window first.
			if (clientConfig.display.width > 0 && clientConfig.display.height > 0 && clientConfig.display.fullscreen)
			{
				DisplayMode mode = clientConfig.display;
				mode.fullscreen = false;
				RenderMgr_SetDisplayMode(hwnd, mode);
			}

			DALib::VertexBuffer->cleanup();
			DALib::Pipeline->destroy_buffers();
		}
	}

	shuttingDown = false;
}

void RenderMgr_Activate(bool active)
{
	// A full-screen window that becomes active gets its device back.
	if (windowFullscreen && !windowActive && active)
	{
		deviceReady = false;
	}

	windowActive = active;
	Mouse_SetWindowActive(active, screenWidth, screenHeight, windowFullscreen);
}

bool RenderMgr_IsInScene()
{
	return IsDrawn() && deviceReady && sceneBegun;
}

bool RenderMgr_SetDisplayMode(HWND hwnd, const DisplayMode& requested)
{
	DisplayMode mode = requested;
	bool result = CreateBuffers(hwnd, mode, clientConfig.display);
	if (result)
	{
		return result;
	}

	// A window that cannot have the mode tries 32, 24 and 16 bits of colour.
	if (!mode.fullscreen && clientConfig.display.width > 0 && clientConfig.display.height > 0)
	{
		const int bpp[3] = { 32, 24, 16 };
		for (int i = 0; i < 3; i++)
		{
			mode.color_bpp = bpp[i];
			mode.depth_bpp = -1;
			result = CreateBuffers(hwnd, mode, clientConfig.display);
			if (result)
			{
				return result;
			}
		}
	}

	// Then the configuration's mode; without one, a 640 x 480 window.
	if (clientConfig.display.width > 0 && clientConfig.display.height > 0)
	{
		return CreateBuffers(hwnd, clientConfig.display, clientConfig.display);
	}

	SetWindowMode(hwnd, false, 640, 480);
	return result;
}

bool RenderMgr_Init(HWND hwnd, const DisplayMode& requested, bool fullscreen)
{
	DisplayMode mode;
	U32 width, height;
	int bpp;
	if (requested.width > 0 && requested.height > 0)
	{
		mode = requested;
		bpp = mode.color_bpp;
		height = mode.height;
		width = mode.width;
	}
	else
	{
		// No mode: 800 x 600 x 16; 32-bit colour from vertex shaders 1.1
		// on; 1024 x 768 with hardware geometry as well.
		mode.fullscreen = fullscreen;
		U32 version = 0;
		width = 800;
		height = 600;
		bpp = 16;
		DALib::Pipeline->query_device_ability(RP_A_ABILITY3, &version);
		version >>= 20;
		if (version >= 0x11)
		{
			U32 geometry = 0;
			bpp = 32;
			DALib::Pipeline->query_device_ability(RP_A_DEVICE_GEOMETRY, &geometry);
			if (geometry)
			{
				width = 1024;
				height = 768;
			}
		}
	}

	// The mode, else 800 x 600 in its colour depth, else 800 x 600 x 16.
	const struct
	{
		U32 width;
		U32 height;
		int bpp;
	} modes[3] = { { width, height, bpp }, { 800, 600, bpp }, { 800, 600, 16 } };

	mode.depth_bpp = -1;
	bool result = false;
	for (const auto& m : modes)
	{
		mode.width = m.width;
		mode.height = m.height;
		mode.color_bpp = m.bpp;
		result = CreateBuffers(hwnd, mode, clientConfig.display);
		if (result)
		{
			break;
		}
	}

	return result;
}

bool RenderMgr_BeginScene()
{
	sceneBegun = false;
	if (!IsDrawn())
	{
		return sceneBegun;
	}

	if (commandLineX)
	{
		Main_EnableFPExceptions(false);
	}

	if (devicePrecision != gamePrecision)
	{
		SetPrecision(devicePrecision);
	}

	if (deviceReady)
	{
		sceneBegun = DALib::Pipeline->begin_scene() >= GR_OK;
	}

	if (!sceneBegun)
	{
		// The device is lost: the buffers are made again after a second.
		Sleep(1000);
		if (CreateBuffers(renderWindow, clientConfig.display, clientConfig.display))
		{
			DALib::Pipeline->clear_buffers(RP_CLEAR_COLOR_BIT | RP_CLEAR_DEPTH_BIT, nullptr);
			if (DALib::Pipeline->swap_buffers() >= GR_OK)
			{
				sceneBegun = DALib::Pipeline->begin_scene() >= GR_OK;
			}
		}
	}

	if (sceneBegun)
	{
		DALib::Pipeline->set_render_state(D3DRS_DITHERENABLE, clientConfig.display.color_bpp == 16 && dither);
		DALib::Pipeline->set_texture_stage_state(0, D3DTSS_MIPFILTER, mipFilter);
	}

	return sceneBegun;
}

void RenderMgr_EndScene()
{
	DALib::MaterialBatcher->flush(TRUE);
	DALib::Pipeline->end_scene();

	glDisable(GL_FOG);
	glDepthMask(TRUE);
	glDisable(GL_BLEND);
	glEnable(GL_DEPTH_TEST);
	glDepthFunc(D3DCMP_LESSEQUAL);
	glEnable(GL_CULL_FACE);

	if (commandLineX)
	{
		Main_EnableFPExceptions(true);
	}

	if (devicePrecision != gamePrecision)
	{
		SetPrecision(gamePrecision);
	}
}

void RenderMgr_SwapBuffers()
{
	glFrameReset();
	deviceReady = DALib::Pipeline->swap_buffers() == GR_OK;
}

bool RenderMgr_IsDeviceReady()
{
	return deviceReady;
}

int RenderMgr_ScreenShot()
{
	char path[_MAX_PATH];
	if (!GetScreenShotPath(path))
	{
		return -1;
	}

	char file[_MAX_PATH];
	char name[128];
	do
	{
		sprintf(name, "screen%d", ++screenShotCount);
		_makepath(file, nullptr, path, name, "BMP");
	}
	while (_access(file, 0) != -1);

	COMPTR<IRPTexture> texture;
	if (DALib::Pipeline->QueryInterface(IID_IRPTexture, texture) == GR_OK)
	{
		texture->print_screen(nullptr, file);
	}

	return screenShotCount;
}
