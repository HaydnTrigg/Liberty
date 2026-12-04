#include <math.h>

#include <Common/ILoadingScreen.h>
#include <Common/Common.h>
#include <Common/Timing.h>
#include <x86math/3dMath.h>

#include "Config.h"
#include "cmn/Font.h"
#include "cmn/MaterialLib.h"
#include "cmn/OpenGL.h"
#include "cmn/RenderMgr.h"
#include "cmn/ResourceString.h"
#include "cmn/RGBA.h"
#include "Interface/Colors.h"
#include "Interface/Image.h"
#include "Interface/Intro.h"
#include "Interface/LoadingScreen.h"
#include "Interface/StaticControl.h"
#include "Interface/TextControl.h"
#include "Interface/Win3D.h"
#include "Interface/WinControl.h"

/*
 * Interface/LoadingScreen.cpp
 *
 * The loading screen: the one object Common.dll's RefreshLoadingProgress
 * refreshes while the game data loads (RegisterLoadingScreen). It draws an
 * image (Interface/Image.h; without one the screen is cleared to black) and,
 * two seconds after a loading started, a progress bar window - an animated
 * model and a text - at most every 0.05 seconds, each time a frame of its
 * own. Also the configuration's debug options (GetConfigOption).
 */

namespace
{
	// The text of the progress bar ("LOADING").
	const unsigned int IDS_LOADING = 124;

	// How long a loading runs before the bar is shown (s).
	const double BAR_DELAY = 2.0;

	// The shortest time between two frames (s).
	const float MIN_FRAME_TIME = 0.05f;

	// The progress bar is shown.
	bool showProgress = false;

	// The progress bar: an animated model and a text. It is drawn by the
	// loading screen (draw_bar), not by the windows' drawing.
	class LoadingProgressBar : public WinControl
	{
	public:
		LoadingProgressBar() : dt(0.0f), text(nullptr), model(nullptr)
		{
			showProgress = false;
			active = false;
		}

		// The text and the model made, the model's offset.
		bool setup(Win3D* parent, MsgArg param) override;
		// Shown and active while the bar is shown.
		void update() override;
		void update_disabled() override;

		void draw() override
		{
		}

		// The animation's next step (a negative delta restarts it).
		void advance(float delta)
		{
			dt = delta < 0.0f ? 0.0f : delta < 1.0f ? delta : 1.0f;
		}

		// The model animated by the last step, and the text.
		void draw_bar()
		{
			if (model != nullptr)
			{
				MaterialLib_Update(dt);
				model->draw();
			}
			if (text != nullptr)
			{
				RGBA color = colorLightBlue;
				text->handle_message(WIN_SET_COLOR, reinterpret_cast<MsgArg>(&color), 1);
				text->draw();
			}
		}

		float dt;					// the last step (a second at most)
		TextControl* text;			// "LoadingProgressText"
		wchar_t label[32];			// its text
		StaticControl* model;		// "LoadingProgressBar"
	};

	class LoadingScreen : public ILoadingScreen
	{
	public:
		~LoadingScreen()
		{
			delete image;
		}

		// (Common.dll) the bar after two seconds, then a frame at most every
		// MIN_FRAME_TIME.
		void refresh() override;

		// The bar shown, a frame drawn.
		void show();

		// The bar window made (once).
		void create_bar();

		// A frame drawn (a negative delta restarts the bar's animation).
		void update(float delta);

		IImage* image = nullptr;
		LoadingProgressBar* bar = nullptr;
		__int64 start = 0;					// the ticks when the loading started
		__int64 last = 0;					// the ticks of the last frame
		bool ownFrames = true;				// begins and presents the frames it draws
		bool clear = true;					// the screen cleared when there is no image
		bool showBar = true;
		bool destroyed = false;				// no more frames
	};

	// The frames drawn and the refreshes too early for one.
	int updates = 0;
	int skipped = 0;

	LoadingScreen loadingScreen;
}

bool LoadingProgressBar::setup(Win3D* parent, MsgArg param)
{
	text = create_text("LoadingProgressText", "PageHeader", Vector(-0.095f, 0.0192f, 0.0f), nullptr, 0.2f, 0.04f,
		2.0f, 0, TextBox::ALIGN_CENTER, 0, true);
	model = create_static("LoadingProgressBar", "Interface\\Intro\\objects\\FRONT_loadingbar.cmp",
		Vector(0.0f, 0.0f, -1.0f), nullptr, Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, false,
		0, 0, false, Vector(0.0f, 0.0f, 0.0f));
	set_offset(Vector(0.0f, 0.0f, -1.0f));
	LoadResourceString(resourceModule, IDS_LOADING, label, _countof(label));
	if (text != nullptr)
	{
		text->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(label), 0);
	}
	return WinControl::setup(parent, param);
}

void LoadingProgressBar::update()
{
	if (showProgress)
	{
		set_hidden(false);
		active = true;
	}
	else
	{
		set_hidden(true);
		active = false;
	}
	WinControl::update();
}

void LoadingProgressBar::update_disabled()
{
	if (showProgress)
	{
		set_hidden(false);
		active = true;
	}
	WinControl::update_disabled();
}

void LoadingScreen::create_bar()
{
	if (bar == nullptr)
	{
		bar = new LoadingProgressBar;
		bar->setup(nullptr, 0);
		bar->name = "LoadingProgressBar";
		bar->type = "LoadingProgressBar";
	}
}

void LoadingScreen::refresh()
{
	if (!destroyed)
	{
		__int64 now = Timing::read_ticks();
		if (!showProgress)
		{
			if (Timing::seconds(now - start) > BAR_DELAY)
			{
				show();
			}
		}
		else
		{
			float delta = static_cast<float>(Timing::seconds(now - last));
			if (fabsf(delta) > MIN_FRAME_TIME)
			{
				update(delta);
				updates++;
			}
			else
			{
				skipped++;
			}
		}
	}
}

void LoadingScreen::show()
{
	showProgress = true;
	update(-1.0f);
}

void LoadingScreen::update(float delta)
{
	if (destroyed)
	{
		return;
	}

	last = Timing::read_ticks();
	bool ready = RenderMgr_IsInScene();
	if (ready && ownFrames)
	{
		ready = RenderMgr_BeginScene();
	}
	if (!ready)
	{
		return;
	}

	if (image != nullptr)
	{
		image->draw();
	}
	else if (clear)
	{
		glClearColor(0.0f, 0.0f, 0.0f, 0.0f);
		glClear(GL_COLOR_BUFFER_BIT | GL_DEPTH_BUFFER_BIT);
	}

	if (bar != nullptr && showBar && showProgress)
	{
		Win3D_BeginDraw();
		bar->advance(delta);
		bar->draw_bar();
		Win3D_EndDraw();
	}

	if (ownFrames)
	{
		Font_Flush();
		RenderMgr_EndScene();
		RenderMgr_SwapBuffers();
	}
}

void LoadingScreen_CreateBar()
{
	loadingScreen.create_bar();
}

void LoadingScreen_Register()
{
	RegisterLoadingScreen(&loadingScreen);
}

void LoadingScreen_Start()
{
	loadingScreen.start = Timing::read_ticks();
	showProgress = false;
	loadingScreen.clear = false;
	loadingScreen.showBar = true;
}

void LoadingScreen_Destroy()
{
	delete loadingScreen.image;
	loadingScreen.image = nullptr;
	Win3D_Destroy(loadingScreen.bar);
	loadingScreen.destroyed = true;
}

bool LoadingScreen_SetImage(const char* file)
{
	bool loaded = false;

	if (loadingScreen.image != nullptr)
	{
		delete loadingScreen.image;
		loadingScreen.image = nullptr;
	}
	loadingScreen.image = Intro_CreateImage();
	if (loadingScreen.image != nullptr)
	{
		loaded = loadingScreen.image->load(file);
	}
	return loaded;
}

void LoadingScreen_ReleaseImage()
{
	if (loadingScreen.image != nullptr)
	{
		delete loadingScreen.image;
		loadingScreen.image = nullptr;
	}
}

void LoadingScreen_SetClear(bool clear)
{
	loadingScreen.clear = clear;
}

void LoadingScreen_Show()
{
	loadingScreen.show();
}

int GetConfigOption(int index)
{
	if (index < CONFIG_OPTION_COUNT)
	{
		return clientConfig.options[index];
	}
	return 0;
}
