#include <string.h>

#include <string>
#include <vector>

#include <Common/Common.h>
#include <Common/ID_String.h>
#include <Common/INI_Reader.h>
#include <DALib/DALib.h>
#include <RP9/RenderPipeline.h>
#include <Shading/ITextureLibrary.h>

#include "Config.h"
#include "cmn/EngineCamera.h"
#include "cmn/OpenGL.h"
#include "cmn/QuadCache.h"
#include "cmn/RenderStates.h"
#include "cmn/RGBA.h"
#include "cmn/ShapeDB.h"
#include "cmn/Sound.h"
#include "cmn/SoundArch.h"
#include "cmn/Timing.h"
#include "cmn/Wireframe.h"
#include "Interface/ButtonControl.h"
#include "Interface/Colors.h"
#include "Interface/InterfaceSound.h"
#include "Interface/KeyMap.h"
#include "Interface/MouseRay.h"
#include "Interface/WinFactory.h"
#include "nn/ToolTip.h"

/*
 * Interface/ButtonControl.cpp
 *
 * The interface's buttons. The button montages: interface\ButtonMontage.ini
 * lists the icons of each montage texture ([Montage]: size, texture, then
 * "name = [scale]" for each square, row by row); a button whose model file's
 * name is an icon's is drawn as that icon (a billboard of the "buttons" quad
 * group, drawn by ButtonControl_Flush) instead of its model.
 */

static WINFACTORY<ButtonControl> buttonFactory("ButtonControl");
static WINFACTORY<ToggleButtonControl> toggleButtonFactory("ToggleButtonControl");
static WINFACTORY<RichTextButtonControl> richTextButtonFactory("RichTextButtonControl");

static std::vector<ButtonIcon> icons;			// the montages' icons
static ShapeMap buttonShapes;					// interface\ButtonTextures.ini
static QuadGroup buttonsGroup("buttons");

static bool iconsLoaded = false;

// An icon's square on its texture less a texel's edge.
static constexpr float ICON_EDGE = 1.0f / 256.0f;

bool ButtonControl_DrawIcon(const ButtonIcon* icon, const Vector& position, const RGBA& color, float size,
	int orientation, float angle)
{
	if (icon == nullptr || icon->shape == nullptr)
		return false;

	ITL_TEXTUREFRAME_IRP frame;
	DALib::TextureLib->get_texture_frame(icon->shape->texture, 0, &frame);
	QuadImage image = ToQuadImage(frame);

	const float left = icon->u + ICON_EDGE;
	const float top = icon->v + ICON_EDGE;
	const float right = icon->size + icon->u - ICON_EDGE;
	const float bottom = icon->size + icon->v - ICON_EDGE;
	switch (orientation)
	{
	case 0:
		image.uv = { left, top, right, bottom };
		break;
	case 1:
		image.uv = { right, top, left, bottom };
		break;
	case 2:
		image.uv = { left, bottom, right, top };
		break;
	case 3:
		image.uv = { right, bottom, left, top };
		break;
	}

	QuadCache::SetGroup(buttonsGroup);
	QuadCache::GetBatch(image, 2, true);
	QuadCache::AddBillboard(&interfaceCamera, position, ColorToARGB(color), size, angle);
	return true;
}

// A button drawn: its icon (as large as the icon's scale, or the model's
// radius) or, without one, its model in the colour.
static void DrawButton(ButtonControl* button, const RGBA& color)
{
	float radius = 0.022f;
	if (button->icon != nullptr)
	{
		radius = button->icon->scale;
		if (radius == 0.0f)
		{
			Vector center;
			DALib::Engine->get_instance_bounding_sphere(button->object.get_instance(), EN_DONT_RECURSE, &radius,
				&center);
		}
	}
	const float size = radius * 1.4142135f;

	const Vector position = button->object.get_instance() != -1 ? button->object.get_position()
		: button->get_position();

	if (!ButtonControl_DrawIcon(button->icon, position, color, size, 0, 0.0f) && button->object.get_instance() != -1)
	{
		button->object.set_color(color);
		button->object.draw(&interfaceCamera, false, 1.0f, 0);
	}
}

// The montage textures (interface\ButtonTextures.ini's shapes) and the icons
// of interface\ButtonMontage.ini. Each [Montage] gives its squares' size in
// pixels of a 256 x 256 texture and its texture (2: the targeting elements,
// 3: the talk elements - two squares a row; else by the size), then a line
// for each square, row by row.
static void LoadIcons()
{
	iconsLoaded = true;

	buttonShapes.load("Interface\\ButtonTextures.ini", DALib::Data);
	Shape* montage32 = buttonShapes.find_shape("Montage32");
	Shape* montage64 = buttonShapes.find_shape("Montage64");
	Shape* targetingElements = buttonShapes.find_shape("HUD_targetingelement");
	Shape* talkElements = buttonShapes.find_shape("HUD_talkelement");

	char path[MAX_PATH];
	GetFileSysPath(path, "interface\\ButtonMontage.ini", DALib::Data);

	INI_Reader ini;
	if (!ini.open(path, false))
		return;

	while (ini.read_header())
	{
		if (!ini.is_header("Montage"))
			continue;

		float u = 0.0f;
		float v = 0.0f;
		float step = 0.0f;
		int size = 0;
		int texture = 0;
		while (ini.read_value())
		{
			if (ini.is_value("size"))
			{
				size = ini.get_value_int(0);
				const int count = size > 0 ? 256 / size : 4;
				step = 1.0f / count;
				u = 0.0f;
				v = 0.0f;
			}
			else if (ini.is_value("texture"))
			{
				texture = ini.get_value_int(0);
			}
			else if (ini.is_value("num_pages"))
			{
			}
			else
			{
				Shape* shape = nullptr;
				if (texture == 2)
				{
					shape = targetingElements;
				}
				else if (texture == 3)
				{
					shape = talkElements;
					step = 0.5f;
				}
				else if (size == 32)
				{
					shape = montage32;
				}
				else if (size == 64)
				{
					shape = montage64;
				}

				float scale = 0.0f;
				if (!ini.is_value_empty(1))
					scale = static_cast<float>(ini.value_num(1));
				icons.emplace_back(ini.get_name_ptr(), u, v, step, shape, scale);

				u += step;
				if (u > 0.99f)
				{
					u = 0.0f;
					v += step;
					if (v > 0.99f)
						v = 0.0f;
				}
			}
		}
	}
}

void ButtonControl_Load()
{
	if (!iconsLoaded)
		LoadIcons();
}

void ButtonControl_Flush()
{
	ScopedRenderState zfunc(DALib::Pipeline, D3DRS_ZFUNC, D3DCMP_ALWAYS);
	ScopedRenderState zwrite(DALib::Pipeline, D3DRS_ZWRITEENABLE, FALSE);
	QuadCache::Flush(DALib::Pipeline, buttonsGroup);
}

void ButtonControl_Unload()
{
	icons.clear();
	buttonShapes.unload();
}

static ButtonIcon* FindIcon(const char* name)
{
	ButtonControl_Load();
	for (ButtonIcon& icon : icons)
	{
		if (_stricmp(icon.name.c_str(), name) == 0)
			return &icon;
	}
	return nullptr;
}

ButtonIcon* ButtonControl_FindIcon(std::string name)
{
	return FindIcon(name.c_str());
}

// The key map event and the tool tip (a string resource) of an event's name
// (both 0: none).
static void GetEventCommand(const char* name, int* event, int* toolTip)
{
	*event = 0;
	*toolTip = 0;
	if (_stricmp(name, "tractor") == 0)
	{
		*event = USER_TRACTOR_BEAM;
		*toolTip = 3010;
	}
	else if (_stricmp(name, "next") == 0)
	{
		*event = USER_NEXT_TARGET;
		*toolTip = 3001;
	}
	else if (_stricmp(name, "prev") == 0)
	{
		*event = USER_PREV_TARGET;
		*toolTip = 3002;
	}
	else if (_stricmp(name, "next_subtarget") == 0)
	{
		*event = USER_NEXT_SUBTARGET;
		*toolTip = 1055;
	}
	else if (_stricmp(name, "prev_subtarget") == 0)
	{
		*event = USER_PREV_SUBTARGET;
		*toolTip = 1056;
	}
}

// The model moved to the control's position plus the offset.
static void PlaceModel(WinControl* control)
{
	if (control->object.get_instance() != -1)
	{
		DALib::Engine->set_position(control->object.get_instance(), control->offset + control->transform.translation);
		DALib::Engine->update_instance(control->object.get_instance(), 0, 0);
	}
}

// The blinking's clock: shown and hidden by turns, a second each.
static void UpdateBlink(ButtonControl* button)
{
	if (button->blink)
	{
		button->blinkTimer += static_cast<float>(Timing_GetDelta());
		while (button->blinkTimer > 1.0f)
		{
			button->blinkTimer -= 1.0f;
			button->blinkOff = !button->blinkOff;
		}
	}
}

ButtonControl::ButtonControl()
{
	hover = false;
	flash = false;
	inside = false;
	actionButton = false;
	pressed = false;
	noColorChange = false;
	selected = false;
	noMeshRender = false;
	drawDisabled = false;
	toolTip2 = 0;
	event = 0;
	soundId = 0;
	useCustomColor = false;
	enabled = true;
	pressHighlight = true;
	hoverBlink = true;
	drawWire = false;
	angle = 0.0f;
	rotate = false;
	blink = false;
	blinkOff = false;
	blinkTimer = 0.0f;
	unknown335 = false;
	rotationSpeed = 180.0f;
	// (The shipped constructor leaves the icon unset: a button made without
	// a section and without a model drew through a stray pointer.)
	icon = nullptr;
}

void ButtonControl::click()
{
	if (event != 0)
		KeyMap_SendEvent(event, false);
	else
		notify_parent(WIN_CLICKED, 0);
}

// The blinking colours start again.
void ButtonControl::notify_enter()
{
	if (parent != nullptr)
	{
		Win3D_ResetBlink();
		notify_parent(WIN_MOUSE_ENTER, 0);
	}
}

void ButtonControl::notify_leave()
{
	notify_parent(WIN_MOUSE_LEAVE, 0);
}

void ButtonControl::find_icon()
{
	icon = FindIcon(modelFile);
}

bool ButtonControl::setup(Win3D* parent, MsgArg param)
{
	INI_Reader* ini = reinterpret_cast<INI_Reader*>(param);

	Win3D::setup(parent, param);

	if (ini != nullptr)
	{
		while (ini->read_value())
		{
			if (ini->is_value("mesh"))
			{
				set_model(ini->get_value_string(), nullptr);
			}
			else if (ini->is_value("mesh2"))
			{
				mesh2 = ini->get_value_string();
			}
			else if (ini->is_value("button_sound"))
			{
				const char* name = ini->get_value_string();
				if (*name)
				{
					sound = name;
					soundId = InterfaceSound_Find(sound.c_str());
				}
			}
			else if (ini->is_value("event"))
			{
				const char* name = ini->get_value_string();
				if (*name)
				{
					GetEventCommand(name, &event, &toolTip);
					if (event != 0 || toolTip != 0)
						update_hardpoint();
				}
			}
			else if (ini->is_value("offset"))
			{
				offset = ini->get_vector();
				PlaceModel(this);
			}
			else if (ini->is_value("hardpoint"))
			{
				get_parent_hardpoint(ini->get_value_string(), hardpointTransform);
			}
			else if (ini->is_value("mouse_size"))
			{
				size = ini->get_vector();
			}
			else if (ini->is_value("no_mesh_render"))
			{
				noMeshRender = ini->value_num(0) != 0;
			}
			else if (ini->is_value("action_button"))
			{
				actionButton = ini->value_num(0) != 0;
			}
			else if (ini->is_value("no_color_change"))
			{
				noColorChange = ini->value_num(0) != 0;
			}
			else if (ini->is_value("no_z_enable"))
			{
				zEnable = ini->value_num(0) != 0;
			}
			else if (ini->is_value("tooltip"))
			{
				toolTip = static_cast<int>(ini->value_num(0));
			}
			else if (ini->is_value("tooltip2"))
			{
				toolTip2 = static_cast<int>(ini->value_num(0));
			}
		}
		find_icon();
	}

	if (this->parent != nullptr)
		this->parent->move_to(this->parent->transform.translation);
	return true;
}

// The model is loaded unless the montages have an icon of its name with a
// scale.
void ButtonControl::init(const char* model, const char* mesh2, const char* sound, const char* eventName,
	const Vector& offset, const char* hardpoint, const Vector& size, bool noMeshRender, bool actionButton,
	bool noColorChange, bool zEnable, int toolTip, int toolTip2, int event)
{
	if (model != nullptr)
	{
		strcpy(modelFile, model);
		find_icon();
		if (icon == nullptr || icon->scale == 0.0f)
			set_model(model, nullptr);
	}

	if (mesh2 != nullptr)
		this->mesh2 = mesh2;

	if (sound != nullptr && *sound)
	{
		this->sound = sound;
		soundId = InterfaceSound_Find(this->sound.c_str());
	}

	if (eventName != nullptr && *eventName)
	{
		GetEventCommand(eventName, &this->event, &this->toolTip);
		if (this->event != 0 || this->toolTip != 0)
			update_hardpoint();
	}

	this->offset = offset;
	PlaceModel(this);

	if (hardpoint != nullptr)
	{
		strcpy(this->hardpoint, hardpoint);
		get_parent_hardpoint(hardpoint, hardpointTransform);
	}

	this->size = size;
	this->noMeshRender = noMeshRender;
	this->actionButton = actionButton;
	this->noColorChange = noColorChange;
	this->zEnable = zEnable;
	this->toolTip = toolTip;
	this->toolTip2 = toolTip2;
	this->event = event;
}

// The model turned while the mouse is over it, the colours of its state
// (grey: not active, yellow: selected or held, blinking: flashing or under
// the mouse), the icon or the model, the wire frame.
void ButtonControl::draw()
{
	wireColor = 0;
	if (!GetConfigOption(CONFIG_INTERFACE) || !GetConfigOption(CONFIG_NEURONET) ||
		!GetConfigOption(CONFIG_DRAW_BUTTON_CONTROLS))
	{
		return;
	}
	if (!visible || (!drawDisabled && !active) || (blink && blinkOff))
		return;

	Win3D::draw();
	const bool wasSelected = selected;

	if (rotate)
	{
		if (rotationSpeed > 0.0f)
		{
			const float step = static_cast<float>(Timing_GetDelta() * rotationSpeed);
			if (hover)
			{
				angle += step;
			}
			else if (angle > 180.0f)
			{
				angle += 2.0f * step;
				if (angle > 359.0f)
					angle = 0.0f;
			}
			else
			{
				angle -= 2.0f * step;
				if (angle < 1.0f)
					angle = 0.0f;
			}
		}
		if (angle >= 360.0f)
			angle -= 360.0f;
		else if (angle <= -360.0f)
			angle += 360.0f;

		DALib::Engine->set_orientation(object.get_instance(), RotateMatrix(Vector(0.0f, angle, 0.0f)));
		DALib::Engine->update_instance(object.get_instance(), 0, 0);
	}

	RGBA color;
	RGBA wire;
	if (!active)
	{
		inside = false;
		selected = false;
		color = wire = RGBA(128, 128, 128, 255);
	}
	else if (selected || (pressHighlight && inside))
	{
		color = wire = RGBA(255, 255, 0, 255);
	}
	else if (flash || (hover && hoverBlink))
	{
		color = BlinkColor();
		wire = BlinkColor();
	}
	else
	{
		color = wire = colorLightBlue;
	}
	if (noColorChange)
		color = RGBA(255, 255, 255, 255);
	if (useCustomColor)
		wire = color = customColor;

	if (!noMeshRender)
	{
		if (rotate && hover)
		{
			if (object.get_instance() != -1)
			{
				object.set_color(color);
				object.draw(&interfaceCamera, false, 1.0f, 0);
			}
		}
		else
		{
			DrawButton(this, color);
		}
	}
	glDisable(GL_DEPTH_TEST);

	if ((noMeshRender || drawWire) && object.get_instance() != -1)
	{
		wireColor = ColorToARGB(wire);
		Wireframe_Draw(&interfaceCamera, object.get_instance(), true, &wire, true, 1.0f, 0);
	}
	glDisable(GL_DEPTH_TEST);

	selected = wasSelected;
	post_draw();
}

// The position (plus the parent's hardpoint's when attached); the model at it
// (plus the offset when attached).
void ButtonControl::move_to(const Vector& position)
{
	this->position = position;
	hardpointFound = true;
	WinControl::move_to(attached ? position + get_hardpoint_position() : position);
	if (object.get_instance() != -1)
	{
		DALib::Engine->set_position(object.get_instance(), attached ? offset + transform.translation
			: transform.translation);
		DALib::Engine->update_instance(object.get_instance(), 0, 0);
	}
}

// The orientation on the parent's hardpoint; the model's too.
void ButtonControl::turn_to(const Matrix& orientation)
{
	hardpointFound = true;
	static_cast<Matrix&>(transform) = orientation * get_hardpoint_orientation();
	if (object.get_instance() != -1)
	{
		DALib::Engine->set_orientation(object.get_instance(), transform);
		DALib::Engine->update_instance(object.get_instance(), 0, 0);
	}
}

// While held, the parent's control is told when the mouse leaves the button
// or comes back.
void ButtonControl::update()
{
	Win3D::update();

	if (pressed)
	{
		Vector direction;
		PixelDirection(direction);
		if (hit_test(direction))
		{
			if (!inside)
			{
				inside = true;
				notify_parent(WIN_DRAGGED_IN, 0);
				notify_enter();
			}
		}
		else if (inside)
		{
			inside = false;
			notify_parent(WIN_DRAGGED_OUT, 0);
			notify_leave();
		}
	}

	UpdateBlink(this);
}

void ButtonControl::on_mouse_enter(const Vector& mouse)
{
	notify_enter();
	hover = true;
	if (enabled)
		InterfaceSound_PlayRollover();
}

void ButtonControl::on_mouse_leave(const Vector& mouse)
{
	if (toolTip != 0)
		ToolTip_Hide();
	notify_leave();
	hover = false;
}

// Pressed on the button: it takes the capture. Released: a click if the mouse
// is still on it (the sound, then a double click told the parent's control,
// or click()). Nothing while another control has the mouse capture and the
// parent's control has not.
bool ButtonControl::on_mouse_button(const WinEvent* event)
{
	if (!enabled)
		return false;

	if (parent != nullptr && Win3D_HasCapture())
	{
		WinControl* control = parent->as_control();
		if (control == nullptr || !control->hasCapture)
			return false;
	}

	if (pressed)
	{
		if (event->key != KEY_BUTTON0 || event->type != WINEVENT_RELEASED)
			return false;

		pressed = false;
		inside = false;
		Win3D_ReleaseCapture(this);

		Vector direction;
		MouseDirection(direction);
		if (hit_test(direction))
		{
			if (soundId != -1)
				InterfaceSound_PlayOrRestart(soundId);
			else if (!sound.empty())
				Sound_PlayOnce(SoundArch_Find(ID_String(sound.c_str())), nullptr, nullptr);

			if (doubleClick)
				notify_parent(WIN_DOUBLE_CLICKED, 0);
			else
				click();
		}
		else
		{
			notify_parent(WIN_RELEASED_OUTSIDE, 0);
			hover = false;
		}
		return true;
	}

	if (event->key == KEY_BUTTON0 && (event->type == WINEVENT_PRESSED || event->type == WINEVENT_DOUBLE_CLICKED))
	{
		doubleClick = event->type == WINEVENT_DOUBLE_CLICKED;
		notify_parent(WIN_PRESSED, 0);
		pressed = true;
		inside = true;
		notify_enter();
		Win3D_SetCapture(this);
		return true;
	}
	return false;
}

int ButtonControl::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
{
	switch (message)
	{
	case WIN_SET_BLINK:
		blink = arg1 != 0;
		break;
	case BUTTON_SET_ROTATE:
		rotate = arg1 == 1;
		break;
	case BUTTON_SET_DRAW_WIRE:
		drawWire = arg1 != 0;
		break;
	case WIN_SET_DRAW_DISABLED:
		drawDisabled = arg1 != 0;
		break;
	case WIN_SET_COLOR:
		customColor = *reinterpret_cast<const RGBA*>(arg1);
		useCustomColor = arg2 == 1;
		break;
	case WIN_SET_SELECTED:
		selected = arg1 != 0;
		break;
	case WIN_GET_COMMAND:
		*reinterpret_cast<int*>(arg1) = event;
		break;
	case WIN_MOUSE_ENTER:
		flash = true;
		break;
	case WIN_MOUSE_LEAVE:
		flash = false;
		break;
	case BUTTON_SET_NO_MESH_RENDER:
		noMeshRender = arg1 != 0;
		break;
	default:
		return WinControl::handle_message(message, arg1, arg2);
	}
	return 0;
}

// The tool tip (its string resource, the key of the event) at the model.
void ButtonControl::show_tool_tip()
{
	ToolTipInfo tip;
	tip.ids = tip.id = toolTip;
	tip.command = event;
	if (object.get_instance() != -1)
		tip.pos = DALib::Engine->get_transform(object.get_instance()).translation;
	else
		tip.pos = offset + transform.translation;
	tip.offset = size;
	tip.hasPos = true;
	ToolTip_Request(tip);
}

void ButtonControl::set_unknown335(bool value)
{
	unknown335 = value;
}

// ---- ToggleButtonControl -----------------------------------------------------

// The model of the second state placed and turned like the first.
static void PlaceSecondModel(ToggleButtonControl* button)
{
	const INSTANCE_INDEX instance = button->object2.get_instance();
	if (instance != -1)
	{
		DALib::Engine->set_position(instance, button->offset + button->transform.translation);
		DALib::Engine->update_instance(instance, 0, 0);
		if (button->object.get_instance() != -1)
		{
			DALib::Engine->set_orientation(instance,
				DALib::Engine->get_transform(button->object.get_instance()).get_orientation());
			DALib::Engine->update_instance(instance, 0, 0);
		}
	}
	button->update_hardpoint();
}

// The tool tip of a state requested at the model.
static void RequestToolTip(ToggleButtonControl* button, int toolTip)
{
	ToolTipInfo tip;
	tip.ids = tip.id = toolTip;
	tip.pos = DALib::Engine->get_transform(button->object.instance).translation;
	tip.offset = button->size;
	tip.hasPos = true;
	ToolTip_Request(tip);
}

// The button's set-up, then the model of mesh2 (it shares the first model's
// colour) and the two sounds.
bool ToggleButtonControl::setup(Win3D* parent, MsgArg param)
{
	unknown335 = true;
	const bool result = ButtonControl::setup(parent, param);

	if (!mesh2.empty())
	{
		object2.load(mesh2.c_str(), nullptr, false);
		DALib::Engine->set_user_data(object2.get_instance(), reinterpret_cast<intptr_t>(&object.color));
		PlaceSecondModel(this);
	}

	state = 0;
	soundOn = sound;
	soundOff = sound;
	soundOnId = InterfaceSound_Find(soundOn.c_str());
	soundOffId = InterfaceSound_Find(soundOff.c_str());
	return result;
}

void ToggleButtonControl::init(const char* model, const char* mesh2, const char* sound, const char* eventName,
	const Vector& offset, const char* hardpoint, const Vector& size, bool noMeshRender, bool actionButton,
	bool noColorChange, bool zEnable, int toolTip, int toolTip2)
{
	unknown335 = true;
	ButtonControl::init(model, mesh2, sound, eventName, offset, hardpoint, size, noMeshRender, actionButton,
		noColorChange, zEnable, toolTip, toolTip2, 0);

	if (mesh2 != nullptr)
	{
		object2.load(mesh2, nullptr, false);
		DALib::Engine->set_user_data(object2.get_instance(), reinterpret_cast<intptr_t>(&object.color));
		PlaceSecondModel(this);
	}

	state = 0;
	soundOn = this->sound;
	soundOff = this->sound;
	soundOnId = InterfaceSound_Find(soundOn.c_str());
	soundOffId = InterfaceSound_Find(soundOff.c_str());
}

// The model of the state drawn as the button; the wire frame the button drew
// once more, turned round.
void ToggleButtonControl::draw()
{
	INSTANCE_INDEX instance;
	if (state == 1)
	{
		instance = object2.get_instance();
		const INSTANCE_INDEX saved = object.get_instance();
		object.instance = instance;
		ButtonControl::draw();
		object.instance = saved;
	}
	else
	{
		instance = object.get_instance();
		ButtonControl::draw();
	}
	glDisable(GL_DEPTH_TEST);

	if (wireColor != 0 && instance != -1)
	{
		const Matrix saved = DALib::Engine->get_orientation(instance);
		Matrix turned;
		turned.compose_rotation(YAW, 180.0f);
		DALib::Engine->set_orientation(instance, turned);
		DALib::Engine->update_instance(instance, 0, 0);
		const RGBA wire = ColorToRGBA(wireColor);
		Wireframe_Draw(&interfaceCamera, instance, true, &wire, true, 1.0f, 0);
		DALib::Engine->set_orientation(instance, saved);
	}
	glDisable(GL_DEPTH_TEST);
}

// The second model where the first is.
void ToggleButtonControl::move_to(const Vector& position)
{
	ButtonControl::move_to(position);
	if (object2.get_instance() != -1 && object.get_instance() != -1)
	{
		DALib::Engine->set_transform(object2.get_instance(), DALib::Engine->get_transform(object.get_instance()));
		DALib::Engine->update_instance(object2.get_instance(), 0, 0);
	}
}

void ToggleButtonControl::turn_to(const Matrix& orientation)
{
	ButtonControl::turn_to(orientation);
	if (object2.get_instance() != -1 && object.get_instance() != -1)
	{
		DALib::Engine->set_orientation(object2.get_instance(),
			DALib::Engine->get_transform(object.get_instance()).get_orientation());
		DALib::Engine->update_instance(object2.get_instance(), 0, 0);
	}
}

// The second model loaded when it is missing, the tool tip of the state
// requested while the mouse is on the button, the held button's
// notifications and the blinking.
void ToggleButtonControl::update()
{
	if (!object2.is_valid() && !mesh2.empty())
	{
		object2.load(mesh2.c_str(), nullptr, false);
		PlaceSecondModel(this);
	}

	Win3D::update();

	if (hit_test(Win3D_GetMousePosition()))
	{
		if (state == 1)
		{
			if (toolTip2 != 0)
				RequestToolTip(this, toolTip2);
		}
		else if (toolTip != 0)
		{
			RequestToolTip(this, toolTip);
		}
	}

	if (pressed)
	{
		Vector direction;
		MouseDirection(direction);
		if (hit_test(direction))
		{
			// As shipped: tested against hover (not inside, as
			// ButtonControl does), and neither is changed here.
			if (!hover)
			{
				notify_parent(WIN_DRAGGED_IN, 0);
				notify_enter();
			}
		}
		else if (inside)
		{
			notify_parent(WIN_DRAGGED_OUT, 0);
			notify_leave();
		}
	}

	UpdateBlink(this);
}

// Clicked as the button, then the other state (the parent's control told).
void ToggleButtonControl::click()
{
	ButtonControl::click();
	state = !state;
	notify_parent(TOGGLE_CHANGED, state);
}

// The click's sound is the state's.
bool ToggleButtonControl::on_mouse_button(const WinEvent* event)
{
	if (state == 0)
	{
		sound = soundOn;
		soundId = soundOnId;
	}
	else
	{
		sound = soundOff;
		soundId = soundOffId;
	}
	return ButtonControl::on_mouse_button(event);
}

int ToggleButtonControl::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
{
	switch (message)
	{
	case WIN_SET_OFFSET:
		// As shipped: the first model's instance is tested, the second model
		// moved.
		offset = *reinterpret_cast<const Vector*>(arg1);
		if (object.get_instance() != -1)
		{
			DALib::Engine->set_position(object2.get_instance(), attached ? offset + transform.translation
				: transform.translation);
			DALib::Engine->update_instance(object2.get_instance(), 0, 0);
		}
		return ButtonControl::handle_message(message, arg1, arg2);

	case TOGGLE_GET_STATE:
		*reinterpret_cast<int*>(arg1) = state;
		return 0;

	case TOGGLE_SET_STATE:
		state = arg1 == 0;
		return 0;

	case TOGGLE_SET_SOUNDS:
		if (arg1 != 0)
		{
			soundOn = reinterpret_cast<const char*>(arg1);
			soundOnId = InterfaceSound_Find(soundOn.c_str());
		}
		if (arg2 != 0)
		{
			soundOff = reinterpret_cast<const char*>(arg2);
			soundOffId = InterfaceSound_Find(soundOff.c_str());
		}
		return 0;

	default:
		return ButtonControl::handle_message(message, arg1, arg2);
	}
}
