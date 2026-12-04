#include <math.h>

#include <Common/Common.h>
#include <Common/INI_Reader.h>

#include "Config.h"
#include "Main.h"
#include "PerfOptions.h"
#include "cmn/Font.h"
#include "cmn/Letterbox.h"
#include "cmn/Mouse.h"
#include "cmn/OpenGL.h"
#include "cmn/ResourceString.h"
#include "Interface/WinFactory.h"
#include "Interface/WinListBox.h"
#include "nn/KnowledgeMap.h"
#include "nn/NeuroNet.h"
#include "nn/Rollover.h"
#include "nn/ToolTip.h"

/*
 * nn/NN_Rollover.cpp
 *
 * The neural net's rollover: a text at the screen's top (x -0.51, or 0.2 in
 * the intro; y 0.385) in the "Rollover" font, at most four lines on a grey
 * box with a light blue frame. The tool tip passes every tip requested on
 * (Rollover_Request): a tip whose string has a rollover in
 * interface\Rollover.ini's [RolloverTable] ("map = tip string, rollover
 * string") shows it once the mouse has rested for a quarter of a second (at
 * once while the delay of the one shown before runs). Other windows show a
 * rollover for a time (Rollover_Show...). The strings shown are learnt
 * (KnowledgeMap_Learn).
 */

Rollover* rolloverWindow = nullptr;

namespace
{
	constexpr RGBA ROLLOVER_BACK_COLOR(0x43, 0x43, 0x43, 0xFF);
	constexpr RGBA ROLLOVER_TEXT_COLOR(0x87, 0xC3, 0xE0, 0xFF);

	// The text's size and its width on the screen (units at the window's
	// distance).
	const float ROLLOVER_TEXT_SIZE = 0.0011f;
	const float ROLLOVER_TEXT_WIDTH = 0.29f;

	// The window's y at the screen's top.
	const float ROLLOVER_Y = 0.385f;

	// How long the mouse rests on a control before its rollover shows, and the
	// time after one was shown in which the next shows at once.
	const float ROLLOVER_HOVER_TIME = 0.25f;
	const float ROLLOVER_DELAY = 0.5f;

	WINFACTORY<Rollover> factory("Rollover");

	// Where the mouse was in the last frame.
	POINT lastMousePosition = { 0, 0 };

	// The window's place at the screen's top.
	void PlaceAtTop(Rollover* window)
	{
		float x = Main_InIntro() ? window->xAlternate : window->x;
		window->position = Vector(x, ROLLOVER_Y, -1.0f);
	}

	// The rollover can show: a string, the mouse in use, the option on.
	bool CanShow(Rollover* window, const ToolTipInfo& tip)
	{
		if (tip.ids == 0)
			return false;
		if (!Mouse_IsEnabled())
		{
			window->visible = false;
			return false;
		}
		return PerfOptions::FindCallback("enable_rollover")->applied >= 0.999;
	}
}

Rollover::Rollover()
{
	init();
	visible = false;
	rolloverWindow = this;
}

Rollover::~Rollover()
{
	if (rolloverWindow == this)
		rolloverWindow = nullptr;
}

void Rollover::init()
{
	zOrder = 10;
	timer = 0.0f;
	delay = 0.0f;
	hoverTime = 0.0f;
	x = -0.51f;
	xAlternate = 0.2f;
	wasShown = false;
	text.set_font(Font::FindFont("Rollover"));
	text.max_lines = 4;
	text.set_wrap(true);
}

bool Rollover::setup(Win3D* parent, MsgArg param)
{
	TextWin::setup(parent, param);
	visible = false;
	layer = 7;
	unknownE0 = false;
	size = ROLLOVER_TEXT_SIZE;
	background = true;
	backColor = ROLLOVER_BACK_COLOR;
	color = ROLLOVER_TEXT_COLOR;
	PlaceAtTop(this);
	load();
	return true;
}

void Rollover::tick(double dt)
{
	if (!Mouse_IsEnabled())
	{
		visible = false;
		timer = 0.0f;
		return;
	}

	if (!visible)
	{
		active = false;
		if (delay > 0.0f)
		{
			delay -= static_cast<float>(dt);
			if (delay < 0.0f)
				delay = 0.0f;
		}
	}
	else
		delay = ROLLOVER_DELAY;

	wasShown = visible;

	if (lastMousePosition.x == MousePosition.x && lastMousePosition.y == MousePosition.y)
		hoverTime += static_cast<float>(dt);
	else
	{
		lastMousePosition = MousePosition;
		hoverTime = 0.0f;
	}

	// A timed rollover hides when its time is up, any other each frame (it is
	// requested again while the mouse rests on its control).
	if (timer > 0.0f)
	{
		timer -= static_cast<float>(dt);
		if (timer <= 0.0f)
		{
			timer = 0.0f;
			visible = false;
		}
	}
	else
		visible = false;
}

bool Rollover::handle_command(int command, MsgArg arg1, MsgArg arg2)
{
	if (command == WIN_COMMAND_HIDE)
	{
		visible = false;
		return true;
	}
	return false;
}

void Rollover::draw()
{
	if (!GetConfigOption(CONFIG_INTERFACE) || !visible || Letterbox_IsOn())
		return;

	glDepthMask(0);
	glDisable(GL_DEPTH_TEST);
	glDisable(GL_CULL_FACE);

	text.set_size(ROLLOVER_TEXT_WIDTH, transform.translation.z);
	TextSize textSize = text.get_size();
	width = static_cast<float>(textSize.width);
	height = static_cast<float>(textSize.height);
	left = 0.0f;
	top = 0.0f;
	right = width;
	bottom = -height;

	ScreenPoint p = Font::ToScreen(transform.translation);
	if (background)
		ToolTip_DrawBox(floorf(p.x), floorf(p.y), width + 3.0f, height + 2.0f, backColor);

	Font::SetColor(color);
	TextBox box;
	box.x = p.x + 1.0f;
	box.y = p.y;
	box.w = static_cast<float>(textSize.width);
	box.h = static_cast<float>(textSize.height);
	box.halign = TextBox::ALIGN_NEAR;
	box.valign = TextBox::ALIGN_NEAR;
	box.draw(&text, 0.0f, 0.0f);

	glEnable(GL_DEPTH_TEST);
	glDepthMask(1);
}

void Rollover::load()
{
	char path[MAX_PATH];
	GetFileSysPath(path, "interface\\Rollover.ini", nullptr);

	INI_Reader ini;
	if (!ini.open(path, false))
		return;

	while (ini.read_header())
	{
		if (!ini.is_header("RolloverTable"))
			continue;
		while (ini.read_value())
		{
			if (ini.is_value("map"))
			{
				unsigned int ids = static_cast<int>(ini.get_value_float(0));
				unsigned int rollover = static_cast<int>(ini.get_value_float(1));
				table.insert(std::make_pair(ids, rollover));
			}
		}
	}
}

void Rollover::request(const ToolTipInfo& tip)
{
	if (!CanShow(this, tip))
		return;
	// A timed rollover is not replaced.
	if (timer > 0.0f)
		return;
	if (!((info.id == tip.id && wasShown) || delay > 0.0f || hoverTime >= ROLLOVER_HOVER_TIME))
		return;

	auto it = table.find(tip.ids);
	if (it == table.end())
		return;

	ToolTipInfo rollover;
	rollover.ids = it->second;
	rollover.id = tip.id;
	rollover.text = tip.text;

	active = true;
	if (info.id == rollover.id)
	{
		visible = true;
		return;
	}

	PlaceAtTop(this);
	info.id = rollover.id;
	visible = true;
	info.ids = rollover.ids;
	if (rollover.ids != 0)
	{
		LoadResourceString(resourceModule, rollover.ids, NeuroNet_Text(), neuroNetBufferSize);
		set_text(NeuroNet_Text());
	}
	else
		set_text(rollover.text);
	move_to(position);
	KnowledgeMap_Learn(rollover.ids);
}

void Rollover::show(const ToolTipInfo& tip, float time)
{
	if (!CanShow(this, tip))
		return;

	active = true;
	if (info.id == tip.id && timer > 0.0f)
	{
		visible = true;
		return;
	}

	PlaceAtTop(this);
	timer = time;
	visible = true;
	info.id = tip.id;
	info.ids = tip.ids;
	if (info.ids != 0)
	{
		LoadResourceString(resourceModule, info.ids, NeuroNet_Text(), neuroNetBufferSize);
		set_text(NeuroNet_Text());
	}
	else
		set_text(tip.text.str);
	move_to(position);
	KnowledgeMap_Learn(tip.ids);
}

void Rollover::show(const ToolTipInfo& tip, float time, float x)
{
	if (!CanShow(this, tip))
		return;

	active = true;
	if (info.id == tip.id && timer > 0.0f)
	{
		visible = true;
		return;
	}

	position = Vector(x, ROLLOVER_Y, -1.0f);
	timer = time;
	visible = true;
	info.id = tip.id;
	info.ids = tip.ids;
	if (info.ids != 0)
	{
		LoadResourceString(resourceModule, info.ids, NeuroNet_Text(), neuroNetBufferSize);
		set_text(NeuroNet_Text());
	}
	else
		set_text(tip.text.str);
	move_to(position);
	KnowledgeMap_Learn(tip.ids);
}

void Rollover_Update(double dt)
{
	if (rolloverWindow != nullptr)
		rolloverWindow->tick(dt);
}

void Rollover_Request(const ToolTipInfo& tip)
{
	if (rolloverWindow != nullptr)
		rolloverWindow->request(tip);
}

void Rollover_ShowTip(const ToolTipInfo& tip, float time)
{
	if (rolloverWindow != nullptr)
		rolloverWindow->show(tip, time);
}

void Rollover_Show(unsigned int ids, float time)
{
	if (rolloverWindow != nullptr)
	{
		ToolTipInfo tip;
		tip.id = ids;
		tip.ids = ids;
		rolloverWindow->show(tip, time);
	}
}

void Rollover_ShowTipAt(const ToolTipInfo& tip, float time, float x)
{
	if (rolloverWindow != nullptr)
		rolloverWindow->show(tip, time, x);
}

void Rollover_ShowAt(unsigned int ids, float time, float x)
{
	if (rolloverWindow != nullptr)
	{
		ToolTipInfo tip;
		tip.id = ids;
		tip.ids = ids;
		rolloverWindow->show(tip, time, x);
	}
}

void Rollover_Destroy()
{
	if (rolloverWindow != nullptr)
	{
		rolloverWindow->on_close();
		delete rolloverWindow;
	}
}

void Rollover_Hide()
{
	if (rolloverWindow != nullptr)
	{
		rolloverWindow->timer = 0.0f;
		rolloverWindow->visible = false;
	}
}
