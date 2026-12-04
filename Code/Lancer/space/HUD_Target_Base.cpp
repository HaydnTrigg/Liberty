#include <math.h>
#include <wchar.h>

#include <iterator>
#include <map>

#include <Common/CArchGroup.h>
#include <Common/CAttachedEquip.h>
#include <Common/CEGun.h>
#include <Common/CELauncher.h>
#include <Common/CEqObj.h>
#include <Common/CEquipTraverser.h>
#include <Common/CLoot.h>
#include <Common/CShip.h>
#include <Common/CSimple.h>
#include <DALib/DALib.h>
#include <EngBase/IEngine.h>

#include "cmn/ArchLod.h"
#include "cmn/Letterbox.h"
#include "cmn/Mouse.h"
#include "cmn/OpenGL.h"
#include "cmn/RayPick.h"
#include "cmn/ResourceString.h"
#include "cmn/RGBA.h"
#include "Interface/Colors.h"
#include "Interface/MouseRay.h"
#include "Interface/Win3D.h"
#include "nn/NeuroNet.h"
#include "nn/ToolTip.h"
#include "space/HUD.h"
#include "space/HUD_Target_Base.h"
#include "space/InstanceBox.h"
#include "space/ObjDB.h"
#include "space/Space.h"

/*
 * space/HUD_Target_Base.cpp
 *
 * The base of the HUD's target and status windows: the ship shown in a view
 * of its own (its wireframe, at level of detail 3, its parts coloured by
 * their damage), the sub-object under the mouse picked and named in a tool
 * tip, the window opened and closed by its open button. Also the box around
 * an engine instance and its children (space/InstanceBox.h) that frames the
 * ship.
 */

namespace
{
	// The view's field of view (half angle, degrees).
	const float VIEW_FOV = 35.0f;

	// How far a pick reaches past the parts' bounds.
	const float PICK_DISTANCE = 0.4f;

	// The wireframe's colours are drawn at 70 %.
	const float WIRE_COLOR_SCALE = 0.7f;
}

// ---- InstanceBox ----------------------------------------------------------

void InstanceBox::add_children(INSTANCE_INDEX parent, const Transform& frame, bool shields)
{
	INSTANCE_INDEX child = INVALID_INSTANCE_INDEX;
	while ((child = DALib::Engine->get_instance_child_next(parent, EN_DONT_RECURSE, child)) != INVALID_INSTANCE_INDEX)
	{
		if (!shields && is_shield_part(child))
			continue;

		Vector center;
		float radius = get_instance_sphere(child, center);
		Vector inner = frame.inverse_rotate_translate(center);

		Vector low = inner - Vector(radius, radius, radius);
		if (low.x < min.x)
			min.x = low.x;
		if (low.y < min.y)
			min.y = low.y;
		if (low.z < min.z)
			min.z = low.z;

		Vector high = inner + Vector(radius, radius, radius);
		if (high.x > max.x)
			max.x = high.x;
		if (high.y > max.y)
			max.y = high.y;
		if (high.z > max.z)
			max.z = high.z;

		add_children(child, frame, shields);
	}
}

bool InstanceBox::is_shield_part(INSTANCE_INDEX instance) const
{
	CObject* object = reinterpret_cast<CObject*>(DALib::Engine->get_user_data(instance));
	return object->is_shield_part(object->inst_to_part(instance));
}

// ---- HUD_Target_Base ------------------------------------------------------

HUD_Target_Base::HUD_Target_Base()
{
	pickedSubObj = SUBOBJ_ID_NONE;
	shown = false;
	frameWindow = nullptr;
	viewSet = false;
}

void HUD_Target_Base::set_object(IObjRW* object)
{
	GameObject* ship = object != nullptr ? ObjDB_FindByID(object->get_id(), OBJDB_ANY) : nullptr;
	if (ship != nullptr && CSimple::cast(ship->cobj) == nullptr)
		ship = nullptr;
	if (view_object() == ship)
		return;

	viewObject = ship;
	object_changed();
	if (viewObject.get() != nullptr)
	{
		frame_ship();

		RGBA color = ScaleColor(colorLightBlueAlpha, WIRE_COLOR_SCALE);
		INSTANCE_INDEX instance = viewObject.get()->get_index();
		std::map<INSTANCE_INDEX, int> lods;
		ArchLod_SetInstanceLod(instance, 3, &lods);
		wire.Init(instance, ColorToARGB(color));
		ArchLod_RestoreInstanceLods(instance, lods);
		mark_wire_parts();
	}
	else
		wire.Clear();
}

void HUD_Target_Base::toggle()
{
}

void HUD_Target_Base::set_buttons(bool on)
{
}

void HUD_Target_Base::draw_view()
{
}

void HUD_Target_Base::show_names()
{
}

void HUD_Target_Base::object_changed()
{
}

void HUD_Target_Base::mark_wire_parts()
{
	CEqObj* object = CEqObj::cast(view_object());
	if (object == nullptr)
		return;

	CArchGrpTraverser groups;
	CArchGroup* group;
	while ((group = object->archGroupManager.Traverse(groups)) != nullptr)
		wire.Mark(group->GetRootIndex(), false);

	CEquipTraverser equips(CEquip::ATTACHED_TYPES);
	CEquip* equip;
	while ((equip = object->equipManager.Traverse(equips)) != nullptr)
	{
		INSTANCE_INDEX root = static_cast<CAttachedEquip*>(equip)->GetRootIndex();
		if (root != -1)
			wire.Mark(root, true);
	}
}

void HUD_Target_Base::show_group_parts()
{
	CEqObj* object = CEqObj::cast(view_object());
	if (object == nullptr)
		return;

	CArchGrpTraverser groups;
	CArchGroup* group;
	while ((group = object->archGroupManager.Traverse(groups)) != nullptr)
	{
		RGBA color = colorLightBlueAlpha;
		float damage = 1.0f - group->GetRelativeHealth();
		if (damage > 0.0f)
			color = NeuroNet_GetGaugeColor(damage);
		color = ScaleColor(color, WIRE_COLOR_SCALE);
		if (pickedSubObj == group->GetID() && !NeuroNet_IsUnavailable())
			color = BlinkColor(color);
		wire.Show(group->GetRootIndex(), false, ColorToARGB(color));
	}
}

void HUD_Target_Base::show_equipment_parts()
{
	CEqObj* object = CEqObj::cast(view_object());
	if (object == nullptr)
		return;

	CEquipTraverser equips(CEquip::ATTACHED_TYPES);
	CEquip* equip;
	while ((equip = object->equipManager.Traverse(equips)) != nullptr)
	{
		RGBA color = colorBlue;
		float damage = 1.0f - equip->GetRelativeHealth();
		if (damage > 0.0f)
			color = NeuroNet_GetGaugeColor(damage);

		// A gun that is no auto turret: yellow while it is active, light
		// blue else.
		if (CELauncher::cast(equip) != nullptr)
		{
			CEGun* gun = CEGun::cast(equip);
			if (gun != nullptr)
			{
				const Archetype::Gun* arch = gun->GunArch();
				if (arch != nullptr && !arch->autoTurret)
					color = equip->IsActive() ? colorYellow : colorLightBlueAlpha;
			}
		}

		if (pickedSubObj == equip->GetID() && !NeuroNet_IsUnavailable())
			color = BlinkColor(color);
		INSTANCE_INDEX root = static_cast<CAttachedEquip*>(equip)->GetRootIndex();
		if (root != -1)
			wire.Show(root, true, ColorToARGB(color));
	}
}

void HUD_Target_Base::show_wire_parts()
{
	wire.HideMarked();
	show_group_parts();
	show_equipment_parts();
}

void HUD_Target_Base::look_from_target(float distance)
{
	CShip* ship = CShip::cast(watched_object());
	if (ship == nullptr)
		return;
	Transform view;
	view = GetDirectionMatrix(ship->transform, viewObject.get()->get_position());
	Vector point = viewObject.get()->get_transform() * center;
	Vector offset = view.get_k() * distance;

	// Loot is seen from four times as far.
	if (CLoot::cast(view_object()) != nullptr)
		offset *= 4.0f;

	view.translation = point + offset;
	camera.set_transform(view);
}

void HUD_Target_Base::place_view(Transform& view, float distance)
{
	Vector point = viewObject.get()->get_transform() * center;
	view.translation = point + view.get_k() * distance;
	camera.set_transform(view);
}

void HUD_Target_Base::set_view(bool turned, float shift)
{
	Vector topLeft = viewCenter;
	topLeft.x -= viewHalfWidth;
	topLeft.y += viewHalfHeight;
	Vector bottomRight = viewCenter;
	bottomRight.x += viewHalfWidth;
	bottomRight.y -= viewHalfHeight;
	ViewRect pane = HUD_GetScreenRect(topLeft, bottomRight);

	// Moved across by a share of the screen's width; an eighth of the width
	// cut off the left, the right and the bottom, an eighth of the height off
	// the top.
	float width = static_cast<float>(pane.x1 - pane.x0);
	const ViewRect& screen = interfaceCamera.pane;
	pane.x0 += static_cast<int>((screen.x1 - screen.x0 + 1) * shift);
	pane.x1 += static_cast<int>((screen.x1 - screen.x0 + 1) * shift);
	float border = width * 0.125f;
	pane.x0 += static_cast<int>(border);
	pane.y0 += static_cast<int>((pane.y1 - pane.y0) * 0.125f);
	pane.x1 -= static_cast<int>(border);
	pane.y1 -= static_cast<int>(border);
	camera.set_pane(pane, true);

	// The distance that frames the ship's radius.
	static const float distanceScale = static_cast<float>(1.0 / tan(VIEW_FOV * MUL_DEG_TO_RAD));
	camera.set_fovx(VIEW_FOV);

	if (!turned)
		look_from_target(distanceScale * radius * 1.1f);
	else
	{
		Transform view(viewObject.get()->get_orientation());
		view.x_rotate_right(-PI / 2);
		place_view(view, distanceScale * radius * 1.1f);
	}

	glViewportCamera(&camera, __FILE__, __LINE__);
	glPerspectiveCamera(&camera);
	viewSet = true;
}

void HUD_Target_Base::pick_under_mouse()
{
	if (NeuroNet_IsUnavailable())
	{
		pickedSubObj = SUBOBJ_ID_NONE;
		return;
	}

	unsigned short id;
	int count;
	unsigned int ids = pick_sub_object(MousePosition.x, MousePosition.y, id, count);
	if (ids == 0)
	{
		pickedSubObj = SUBOBJ_ID_NONE;
		return;
	}

	pickedSubObj = id;
	ToolTipInfo tip;
	tip.id = pickedSubObj;
	if (count > 1)
	{
		// "(count) name"
		wchar_t name[64];
		if (!LoadResourceString(resourceModule, ids, name, static_cast<int>(std::size(name))))
			name[0] = 0;
		wchar_t text[128];
		swprintf(text, std::size(text), L"(%d) %ls", count, name);
		tip.text = text;
	}
	else
		tip.ids = ids;
	ToolTip_Request(tip);
}

void HUD_Target_Base::draw()
{
	if (!Mouse_IsEnabled() || Space_GetPlayer() == nullptr || Letterbox_IsOn())
		return;

	// While the window is open and still the view is drawn after the frame.
	bool drawView = shown && !ButtonMover::IsActive();
	for (Win3D* window = child; window != nullptr; window = window->next)
	{
		if (window->visible)
		{
			window->draw();
			if (drawView && window->as_control() == frameWindow)
				draw_view();
		}
	}
	post_draw();
}

int HUD_Target_Base::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
{
	if (message == WIN_CLICKED && arg1 == reinterpret_cast<MsgArg>(openButton))
		toggle();
	return 0;
}

void HUD_Target_Base::update()
{
	Win3D::update();
	ButtonMover::Update();
	if (shown)
		pick_under_mouse();
}

void HUD_Target_Base::MoveDone()
{
	if (!shown)
		set_buttons(false);
	shown = !shown;
}

unsigned int HUD_Target_Base::pick_sub_object(int x, int y, unsigned short& id, int& count)
{
	id = 0;
	count = 0;
	if (!viewSet)
		return 0;
	CEqObj* object = CEqObj::cast(view_object());
	if (object == nullptr)
		return 0;

	Vector point;
	camera.screen_to_point(point, static_cast<float>(x), static_cast<float>(y));
	Vector end = point + camera.get_position();

	// The point must be on the window.
	if (!hit_test(ScreenToWorld(interfaceCamera, static_cast<float>(x), static_cast<float>(y))))
		return 0;

	// The ray from the view's camera through the point picks the connected
	// equipment (its count: a launcher's ammunition, else 1), then the
	// collision groups; the last picked counts.
	RayPick pick(true);
	pick.set_ray(camera.get_position(), end);
	unsigned int ids = 0;
	CEquipTraverser equips(CEquip::ATTACHED_TYPES & ~CEquip::SHIELD_TYPE);
	CEquip* equip;
	while ((equip = object->equipManager.Traverse(equips)) != nullptr)
	{
		CAttachedEquip* attached = static_cast<CAttachedEquip*>(equip);
		if (attached->IsConnected() && pick.pick(attached->GetRootIndex(), PICK_DISTANCE))
		{
			id = equip->GetID();
			ids = equip->EquipArch()->idsName;
			CELauncher* launcher = CELauncher::cast(equip);
			count = launcher != nullptr ? launcher->GetAmmoCount() : 1;
		}
	}

	CArchGrpTraverser groups;
	CArchGroup* group;
	while ((group = object->archGroupManager.Traverse(groups)) != nullptr)
	{
		if (group->GetRootIndex() != -1 && pick.pick(group->GetRootIndex(), PICK_DISTANCE))
		{
			id = group->GetID();
			ids = NeuroNet_GetTypeName(group->GetCollisionGroupType());
			count = 1;
		}
	}
	return ids;
}

bool HUD_Target_Base::hit_test(const Vector& mouse)
{
	if (!Mouse_IsEnabled() || Space_GetPlayer() == nullptr || Letterbox_IsOn())
		return false;

	// While the window is open: the view's rectangle, at the depth of its
	// centre.
	if (shown)
	{
		Vector at = mouse * (viewCenter.z / mouse.z);
		float dx = at.x - (viewCenter.x - viewHalfWidth);
		float dy = (viewCenter.y + viewHalfHeight) - at.y;
		if (dx > 0.0f && dx < viewHalfWidth + viewHalfWidth && dy > 0.0f && dy < viewHalfHeight + viewHalfHeight)
			return true;
	}
	return WinControl::hit_test(mouse);
}

CEquip* HUD_Target_Base::get_equipment(unsigned short id)
{
	if (id == SUBOBJ_ID_NONE)
		return nullptr;
	CShip* ship = CShip::cast(watched_object());
	if (ship == nullptr)
		return nullptr;
	return ship->equipManager.FindByID(id);
}
