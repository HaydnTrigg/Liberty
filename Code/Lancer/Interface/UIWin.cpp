#include <math.h>
#include <string.h>

#include <Common/Common.h>
#include <Common/CostumeDescriptions.h>
#include <Common/JustifyNode.h>
#include <Common/RDLRefNode.h>
#include <Common/StyleNode.h>
#include <Common/TextNode.h>
#include <Common/TRANode.h>
#include <Core/TempStr.h>
#include <DACOM/DACOM.h>
#include <DALib/DALib.h>
#include <Deformable2/IDeformable.h>
#include <RP9/RenderPipeline.h>

#include "cmn/EngineCamera.h"
#include "cmn/OpenGL.h"
#include "cmn/Timing.h"
#include "Interface/Colors.h"
#include "Interface/InterfaceSound.h"
#include "Interface/KeyMap.h"
#include "Interface/TextMsgButton.h"
#include "Interface/UIWin.h"
#include "Interface/WinFactory.h"

/*
 * Interface/UIWin.cpp
 *
 * The windows a menu page's description can name: each takes its box (and
 * what it shows) from the type's parameters when it is set up, and sizes or
 * places itself for the transform the page gives it.
 */

static WINFACTORY<UIStaticText> staticTextFactory("UIStaticText");
static WINFACTORY<UITextMsgButton> textMsgButtonFactory("UITextMsgButton");
static WINFACTORY<UITextEdit> textEditFactory("UITextEdit");
static WINFACTORY<UIListBox> listBoxFactory("UIListBox");
static WINFACTORY<UIWinObject> winObjectFactory("UIWinObject");
static WINFACTORY<UIWinDeform> winDeformFactory("UIWinDeform");
static WINFACTORY<UIRichTextWin> richTextWinFactory("UIRichTextWin");
static WINFACTORY<UIShipViewControl> shipViewControlFactory("UIShipViewControl");

namespace
{
	// A debugging aid: the windows' boxes drawn in red.
	constexpr bool showBoxes = false;

	// The model a text button's description names as "<default>".
	const char DEFAULT_BUTTON_MODEL[] = "Interface\\NeuroNet\\Inventory\\FRONT_button.cmp";

	// The ship view's rectangle and wire frame colours (0 - 1: red, green,
	// blue, alpha).
	const float shipViewRectColor[4] = { 0.529412f, 0.764706f, 0.87451f, 0.486275f };
	const float shipViewWireColor[4] = { 0.529412f, 0.764706f, 0.87451f, 0.486275f };

	// A text button's colours: at rest and disabled (font 8: face 1). The
	// colours are 0xBBGGRR.
	const TextRenderAttributes normalAttributes(8, 0xE0C387);		// 135, 195, 224
	const TextRenderAttributes disabledAttributes(8, 0x808080);		// 128, 128, 128

	// A box from its upper left corner, in the transform's plane.
	void DrawBox(const Transform& transform, float x, float y, float w, float h)
	{
		if (!showBoxes)
			return;

		float right = x + w;
		float bottom = y - h;
		glWorldTransform(&interfaceCamera, transform);
		glDisable(GL_TEXTURE_2D);
		glDisable(GL_CULL_FACE);
		glDisable(GL_DEPTH_TEST);
		glDisable(GL_BLEND);
		glColor3ub(255, 0, 0);
		glBegin(GL_LINE_LOOP);
		glVertex3f(x, y, 0.0f);
		glVertex3f(right, y, 0.0f);
		glVertex3f(right, bottom, 0.0f);
		glVertex3f(x, bottom, 0.0f);
		glEnd();
	}

	// A box round the transform's position.
	void DrawCenteredBox(const Transform& transform, float w, float h)
	{
		DrawBox(transform, w * -0.5f, h * 0.5f, w, h);
	}

	// A box of the given size as the transform's orientation shows it at
	// the transform's depth.
	float ProjectedWidth(const Matrix& orientation, float width, float z)
	{
		return fabsf((orientation * Vector(width, 0.0f, z)).x - (orientation * Vector(0.0f, 0.0f, z)).x);
	}

	float ProjectedHeight(const Matrix& orientation, float height, float z)
	{
		return fabsf((orientation * Vector(0.0f, height, z)).y - (orientation * Vector(0.0f, 0.0f, z)).y);
	}
}

bool UIStaticText::setup(Win3D* parent, MsgArg param)
{
	const UIPage::TextParams* init = reinterpret_cast<const UIPage::TextParams*>(param);

	TextWin::setup(parent, param);
	active = false;
	background = false;
	set_text(L"StaticText");
	if (init != nullptr)
	{
		width = boxWidth = init->width;
		height = boxHeight = init->height;
		set_text(init->text);
		backColor.set_rgba(0, 0, 0, 255);
	}
	return true;
}

// The text's box is the description's as the transform shows it.
void UIStaticText::place(const Transform& t)
{
	Win3D::place(t);

	Matrix orientation = t.get_orientation();
	width = ProjectedWidth(orientation, boxWidth, t.translation.z);
	height = ProjectedHeight(orientation, boxHeight, t.translation.z);
}

void UIStaticText::draw()
{
	DrawBox(transform, 0.0f, 0.0f, boxWidth, boxHeight);
	TextWin::draw();
}

// The model stays upright.
void UITextMsgButton::turn_to(const Matrix& orientation)
{
	WinControl::turn_to(orientation);
	if (object.is_valid())
	{
		Matrix identity;
		identity.set_identity();
		DALib::Engine->set_orientation(object.instance, identity);
		DALib::Engine->update_instance(object.instance, 0, 0);
	}
}

// The model's offset puts it behind the middle of the box, at the distance 1.
void UITextMsgButton::move_to(const Vector& position)
{
	Vector center = transform.get_orientation() * Vector(boxWidth * 0.5f, boxHeight * -0.5f, 0.0f) + position;
	float scale = -1.0f / position.z;
	offset.x = center.x * scale - position.x;
	offset.y = center.y * scale - position.y;
	offset.z = -1.0f - position.z;
	RichTextWin::move_to(position);
}

bool UITextMsgButton::setup(Win3D* parent, MsgArg param)
{
	const UIPage::TextMsgButtonParams* init = reinterpret_cast<const UIPage::TextMsgButtonParams*>(param);

	bool result = RichTextWin::setup(parent, 0);
	enabled = true;
	attributes = normalAttributes;
	if (init != nullptr)
	{
		width = boxWidth = init->width;
		height = boxHeight = init->height;
		if (init->ids != 0)
			RichText_ReadInfocard(init->ids, text);
		else
			text.nodes.push_back(TextNode(reinterpret_cast<const unsigned short*>(init->text), -1));
		message = init->message;
	}
	set_vertical_align(RICHTEXT_ALIGN_CENTER);

	const char* model = init != nullptr ? init->model : nullptr;
	if (model != nullptr && strcmp(model, "<none>") != 0)
	{
		if (strcmp(model, "<default>") == 0)
			set_model(DEFAULT_BUTTON_MODEL, nullptr);
		else
			set_model(model, nullptr);
		unknown2D2 = true;
	}
	rebuild();
	return result;
}

// Centred: the prefix, then the text in the button's style and colour.
void UITextMsgButton::rebuild()
{
	clear();
	append(JustifyNode(JUSTIFY_CENTER));
	append(RDLRefNode(prefix));
	append(StyleNode(RICHTEXT_BUTTON_STYLE));
	append(TRANode(attributes, 0xFFFFFF00, 0));
	append(RDLRefNode(text));
}

void UITextMsgButton::on_mouse_enter(const Vector& mouse)
{
	if (enabled)
		InterfaceSound_PlayRollover();
}

// Blinking while the mouse is over it, grey while disabled.
void UITextMsgButton::draw()
{
	bool mouseOver = Win3D_GetMouseOver() == this;
	RGBA blink = BlinkColor(colorYellow);
	if (enabled)
	{
		if (mouseOver)
		{
			if (attributes.r != blink.r || attributes.g != blink.g || attributes.b != blink.b)
			{
				attributes.r = blink.r;
				attributes.g = blink.g;
				attributes.b = blink.b;
				rebuild();
			}
		}
		else if (attributes.color != normalAttributes.color)
		{
			attributes = normalAttributes;
			rebuild();
		}
	}
	else if (attributes.color != disabledAttributes.color)
	{
		attributes = disabledAttributes;
		rebuild();
	}

	DrawBox(transform, 0.0f, 0.0f, boxWidth, boxHeight);
	RichTextWin::draw();
}

// A left click tells the parent.
bool UITextMsgButton::on_mouse_button(const WinEvent* event)
{
	if (event->type == WINEVENT_PRESSED && event->key == KEY_BUTTON0 && enabled)
	{
		if (parent != nullptr)
			parent->handle_command(TEXTMSGBUTTON_CLICKED, message, 0);
		return true;
	}
	return false;
}

bool UITextEdit::setup(Win3D* parent, MsgArg param)
{
	const UIPage::TextParams* init = reinterpret_cast<const UIPage::TextParams*>(param);

	bool result = RichTextWin::setup(parent, 0);
	reset_text(L"TextEdit");
	if (init != nullptr)
	{
		width = boxWidth = init->width;
		height = boxHeight = init->height;
		reset_text(init->text);
	}
	set_pass_cancel(false);
	return result;
}

bool UIListBox::setup(Win3D* parent, MsgArg param)
{
	const UIPage::SizeParams* init = reinterpret_cast<const UIPage::SizeParams*>(param);

	reset();
	Win3D::setup(parent, param);
	if (init != nullptr)
	{
		width = boxWidth = init->width;
		height = boxHeight = init->height;
	}
	return true;
}

// The list's box is the description's as the window's transform shows it.
void UIListBox::place(const Transform& t)
{
	Win3D::place(t);

	Matrix orientation = transform.get_orientation();
	width = ProjectedWidth(orientation, boxWidth, t.translation.z);
	height = ProjectedHeight(orientation, boxHeight, t.translation.z);
}

void UIListBox::draw()
{
	DrawBox(transform, 0.0f, 0.0f, boxWidth, boxHeight);
	ListBox::draw();
}

// False without a description or a model.
bool UIWinObject::setup(Win3D* parent, MsgArg param)
{
	const UIPage::WinObjectParams* init = reinterpret_cast<const UIPage::WinObjectParams*>(param);
	if (init == nullptr)
		return false;

	boxWidth = init->width;
	boxHeight = init->height;
	distance = init->distance;

	if (!object.load(init->file, nullptr, false))
		return false;
	return Win3D::setup(parent, param);
}

// The window goes to where the box's middle is seen at the description's
// distance.
void UIWinObject::place(const Transform& t)
{
	base = t;

	Vector position = t.translation;
	Vector center = t.get_orientation() * Vector(boxWidth * 0.5f, boxHeight * -0.5f, 0.0f) + position;
	float scale = distance / position.z;
	position.z = distance;
	position.x = center.x * scale;
	position.y = center.y * scale;

	origin = t * Vector(0.0f, 0.0f, 0.0f);
	extent = t * Vector(boxWidth, -boxHeight, 0.0f);

	Transform placed;
	placed.set_position(position);
	Win3D::place(placed);
}

void UIWinObject::move_to(const Vector& position)
{
	WinObject::move_to(position);
	object.update();
}

void UIWinObject::draw()
{
	Transform plane;
	plane.translation.z = origin.z;
	DrawBox(plane, origin.x, origin.y, extent.x - origin.x, origin.y - extent.y);
	WinObject::draw();
}

// The camera sees as the interface's does.
UIWinDeform::UIWinDeform()
{
	boxWidth = boxHeight = 0.0f;
	distance = -5.0f;
	floorHeight = -1.0f;
	camera.set_viewport(interfaceCamera.pane);
	camera.set_clip(interfaceCamera.znear, interfaceCamera.zfar);
	camera.set_fovx(interfaceCamera.fovx);
}

UIWinDeform::~UIWinDeform()
{
	release_character();
}

void UIWinDeform::set_costume(const char* name)
{
	release_character();

	const CostumeDescriptions* costumes = GetCostumeDescriptions();
	if (costumes == nullptr)
		return;

	unsigned long id = costumes->find_costume_id(name);
	if (id == 0)
		return;

	Costume parts;
	costumes->get_costume(static_cast<int>(id), parts);
	if (!character.create(parts))
	{
		GENERAL_NOTICE(TEMPSTR("Failed to create costume \"%s\".\n", name));
		return;
	}
	if (character.is_valid())
		place_character();
}

bool UIWinDeform::setup(Win3D* parent, MsgArg param)
{
	const UIPage::SizeParams* init = reinterpret_cast<const UIPage::SizeParams*>(param);

	Win3D::setup(parent, param);
	if (init != nullptr)
	{
		boxWidth = init->width;
		boxHeight = init->height;
	}
	return true;
}

// The window goes to the box's middle; the camera's pane is the box on the
// screen.
void UIWinDeform::place(const Transform& t)
{
	Transform placed = t;
	placed.translation = t.translation + t.get_orientation() * Vector(boxWidth * 0.5f, boxHeight * -0.5f, 0.0f);
	Win3D::place(placed);

	Vector corner1 = transform * Vector(boxWidth * -0.5f, boxHeight * 0.5f, 0.0f);
	Vector corner2 = transform * Vector(boxWidth * 0.5f, boxHeight * -0.5f, 0.0f);

	Vector screen1;
	Vector screen2;
	interfaceCamera.point_to_screen(screen1.x, screen1.y, screen1.z, corner1);
	interfaceCamera.point_to_screen(screen2.x, screen2.y, screen2.z, corner2);

	ViewRect pane;
	pane.x0 = static_cast<int>(screen1.x);
	pane.y0 = static_cast<int>(screen1.y);
	pane.x1 = static_cast<int>(screen2.x);
	pane.y1 = static_cast<int>(screen2.y);
	camera.set_pane(pane, true);
}

void UIWinDeform::move_to(const Vector& position)
{
	transform.translation = position;
	if (character.is_valid())
	{
		place_character();
		character.advance(0.0f);
	}
}

// The children, then the character's motions.
void UIWinDeform::update()
{
	Win3D::update();

	if (character.is_valid())
		character.advance(static_cast<float>(Timing_GetDelta()));
}

// The character through its own camera, then the children.
void UIWinDeform::draw()
{
	DrawCenteredBox(transform, boxWidth, boxHeight);

	if (character.is_valid())
	{
		int meshes[4] = {};
		glCamera(&camera);
		glViewportCamera(&camera, __FILE__, __LINE__);
		DALib::Pipeline->set_render_state(D3DRS_CULLMODE, D3DCULL_CW);
		DALib::Pipeline->set_render_state(D3DRS_ZFUNC, D3DCMP_LESSEQUAL);
		DALib::Deform->update(character.deformable, 0.0f, meshes);
		vis_state vis;
		DALib::Deform->render(character.deformable, &camera, meshes, nullptr, vis, 0);
		glCamera(&interfaceCamera);
		glViewportCamera(&interfaceCamera, __FILE__, __LINE__);
	}
	Win3D::draw();
}

UIRichTextWin::UIRichTextWin()
{
}

UIRichTextWin::~UIRichTextWin()
{
}

bool UIRichTextWin::setup(Win3D* parent, MsgArg param)
{
	const UIPage::SizeParams* init = reinterpret_cast<const UIPage::SizeParams*>(param);

	bool result = RichTextWin::setup(parent, 0);
	if (result && init != nullptr)
	{
		width = init->width;
		height = init->height;
	}
	return result;
}

UIShipViewControl::UIShipViewControl()
{
}

UIShipViewControl::~UIShipViewControl()
{
}

bool UIShipViewControl::setup(Win3D* parent, MsgArg param)
{
	const UIPage::SizeParams* init = reinterpret_cast<const UIPage::SizeParams*>(param);

	bool result = ShipViewControl::setup(parent, 0);
	if (result)
	{
		if (init != nullptr)
			half.set(init->width * 0.5f, init->height * -0.5f, 0.0f);
		set_rot_speed(Vector(0.0f, 0.0f, 30.0f));
		set_ypr(Vector(0.0f, 270.0f, 0.0f));
		set_hardpoint_pos(Vector(0.0f, 0.0f, 0.0f));
		set_show_rect(false);
		set_show_wireframe(true);
		set_rect_color(shipViewRectColor);
		set_wire_color(shipViewWireColor);
	}
	return result;
}

// At the middle of the box.
void UIShipViewControl::place(const Transform& t)
{
	Transform placed = t;
	Vector toMiddle = t.get_orientation() * half;
	placed.translation = t.translation + toMiddle;
	Win3D::place(placed);
	set_view_size(toMiddle);
}
