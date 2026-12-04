#include <Common/Archetype.h>
#include <Common/Common.h>
#include <DACOM/TSmartPointer.h>
#include <DALib/DALib.h>
#include <EngBase/IAnim.h>
#include <ReadFile/FileSys.h>
#include <RendComp/IRenderer.h>
#include <RP9/RenderPipeline.h>

#include "Config.h"
#include "cmn/EngineCamera.h"
#include "cmn/MaterialLib.h"
#include "cmn/Mouse.h"
#include "cmn/Timing.h"
#include "cmn/Wireframe.h"
#include "Interface/ModelCache.h"
#include "Interface/Object3D.h"
#include "Interface/WinObject.h"

/*
 * Interface/Object3D.cpp
 *
 * The interface's models: the model cache (the archetypes the interface
 * keeps loaded), Object3D (an engine instance whose parts carry a colour)
 * and the two windows that show one, WinObject and WinButton (which turns
 * while the mouse is over it).
 */

ModelCache modelCache;

// The libraries of an entry without an archetype are released too.
void ModelCache::release()
{
	for (ModelCacheEntry& entry : entries)
	{
		if (entry.archetype != INVALID_ARCHETYPE_INDEX)
		{
			DALib::Engine->release_archetype(entry.archetype);
			entry.archetype = INVALID_ARCHETYPE_INDEX;
		}
		MaterialLib_Release(&entry.model_materials);
		MaterialLib_Release(&entry.materials);
	}
	entries.clear();
}

// An archetype the engine has already is only entered (the reference given
// back if it was listed); otherwise it is loaded, and its entry keeps the
// material libraries loaded with it.
bool ModelCache::load(const char* file, const char* materials)
{
	ARCHETYPE_INDEX archetype = DALib::Engine->get_archetype_by_name(PartName(file));
	if (archetype != INVALID_ARCHETYPE_INDEX)
	{
		for (const ModelCacheEntry& entry : entries)
		{
			if (entry == archetype)
			{
				DALib::Engine->release_archetype(archetype);
				return true;
			}
		}
		entries.push_back(ModelCacheEntry(archetype));
		return true;
	}

	COMPTR<IFileSystem> fs;
	DAFILEDESC desc(file);
	if (DALib::Data->CreateInstance(&desc, fs) != GR_OK)
		return false;

	MaterialLibEntry* model_materials = MaterialLib_LoadFrom(fs, file, true, -1);
	MaterialLibEntry* library = MaterialLib_Load(materials, true, -1);

	ARCHETYPE_INDEX loaded = INVALID_ARCHETYPE_INDEX;
	SCRIPT_SET_ARCH scripts = -1;
	if (!Archetype::Load(fs, &loaded, &scripts))
		return false;
	archetype = loaded;

	add(archetype);
	for (ModelCacheEntry& entry : entries)
	{
		if (entry == archetype)
		{
			entry.model_materials = model_materials;
			entry.materials = library;
		}
	}
	return true;
}

void Object3D::set_part_color(INSTANCE_INDEX part, void* color)
{
	DALib::Engine->set_user_data(part, reinterpret_cast<intptr_t>(color));
}

// An archetype the engine does not have yet is loaded with the file's
// materials and the material library.
bool Object3D::load(const char* file, const char* materials, bool cache)
{
	ARCHETYPE_INDEX archetype = DALib::Engine->get_archetype_by_name(PartName(file));
	if (archetype != INVALID_ARCHETYPE_INDEX)
	{
		create_colored(archetype);
		DALib::Engine->release_archetype(archetype);
		return is_valid();
	}

	COMPTR<IFileSystem> fs;
	DAFILEDESC desc(file);
	if (DALib::Data->CreateInstance(&desc, fs) == GR_OK)
	{
		load_materials(file, materials);
		ARCHETYPE_INDEX loaded = INVALID_ARCHETYPE_INDEX;
		if (Archetype::Load(fs, &loaded, &anim))
		{
			archetype = loaded;
			if (cache)
			{
				modelCache.add(archetype);
				create_colored(archetype);
			}
			else
			{
				create_colored(archetype);
				DALib::Engine->release_archetype(archetype);
			}
		}
	}

	return is_valid();
}

void Object3D::release()
{
	if (anim != -1)
	{
		DALib::Anim->release_script_set_arch(anim);
		anim = -1;
	}
	if (is_valid())
		ObjectHandle::release();
}

Object3D::~Object3D()
{
	release();
}

void Object3D::draw(ICamera* camera, bool zTest, float scale, U32 flags)
{
	if (zTest)
	{
		DALib::Pipeline->set_render_state(D3DRS_ZFUNC, D3DCMP_LESSEQUAL);
		DALib::Pipeline->set_render_state(D3DRS_ZWRITEENABLE, FALSE);
	}
	else
	{
		DALib::Pipeline->set_render_state(D3DRS_ZFUNC, D3DCMP_ALWAYS);
		DALib::Pipeline->set_render_state(D3DRS_ZWRITEENABLE, TRUE);
	}

	if (scale != 1.0f)
	{
		Transform modifier;
		modifier.scale(scale);
		DALib::Renderer->render_instance(camera, instance, 1.0f, flags | RF_TRANSLATE_FIRST | RF_TRANSFORM_LOCAL, &modifier,
			nullptr);
	}
	else
	{
		DALib::Renderer->render_instance(camera, instance, 1.0f, flags, nullptr, nullptr);
	}
}

bool Object3D::get_bounding_box(float* box) const
{
	if (instance == INVALID_INSTANCE_INDEX)
		return false;

	ARCHETYPE_INDEX archetype = DALib::Engine->get_instance_archetype(instance);
	DALib::Renderer->get_archetype_bounding_box(archetype, 1.0f, box);
	DALib::Engine->release_archetype(archetype);
	return true;
}

// The children, the model over everything drawn already (unless noMesh),
// then its wire frame, its depth compared with the model's.
void WinObject::draw()
{
	if (!visible)
		return;

	Win3D::draw();
	if (!noMesh)
	{
		DALib::Pipeline->set_render_state(D3DRS_ZFUNC, D3DCMP_ALWAYS);
		DALib::Pipeline->set_render_state(D3DRS_ZWRITEENABLE, TRUE);
		object.draw(&interfaceCamera, false, 1.0f, 0);
	}
	if (wire)
		Wireframe_Draw(&interfaceCamera, object.get_instance(), true, &wireColor, !noMesh, 1.0f, 0);
}

bool WinObject::create(Win3D* parent, const char* file, const char* materials)
{
	if (object.load(file, materials, false))
		return setup(parent, 0);
	return false;
}

namespace
{
	// The rectangle of the screen (pixels) that the bounding sphere of a model
	// covers, seen through the interface camera; false if it has no instance
	// or cannot be seen.
	bool GetScreenRect(const Object3D& object, ViewRect& rect)
	{
		if (!object.is_valid())
			return false;

		float radius;
		Vector center;
		DALib::Engine->get_instance_bounding_sphere(object.get_instance(), 0, &radius, &center);
		center += DALib::Engine->get_position(object.get_instance());

		float depth;
		return get_projected_bounding_box(&interfaceCamera, center, radius, &rect, depth) != 0;
	}
}

bool WinButton::hit_test(const Vector& mouse)
{
	ViewRect rect;
	if (!GetScreenRect(object, rect))
		return false;

	float x = static_cast<float>(MousePosition.x);
	float y = static_cast<float>(MousePosition.y);
	return x >= rect.x0 && x <= rect.x1 && y >= rect.y0 && y <= rect.y1;
}

// While the mouse is over it the model turns about its y axis (speed degrees
// a second); otherwise it turns back to rest the shorter way, twice as fast.
void WinButton::update()
{
	float step = static_cast<float>(Timing_GetDelta());
	if (speed > 0.0f)
	{
		step *= speed;
		if (mouseOver)
		{
			angle += step;
		}
		else if (angle > 180.0f)
		{
			angle += step * 2.0f;
			if (angle > 359.0f)
				angle = 0.0f;
		}
		else
		{
			angle -= step * 2.0f;
			if (angle < 1.0f)
				angle = 0.0f;
		}
	}

	if (angle >= 360.0f)
		angle -= 360.0f;
	else if (angle <= -360.0f)
		angle += 360.0f;

	transform = Transform(base.get_orientation() * RotateMatrix(Vector(0.0f, angle, 0.0f)), base.translation);
	object.set_transform(transform);
	object.update();

	Win3D::update();
}

// Only while the interface and the neural net are drawn (debug options).
void WinButton::draw()
{
	if (!GetConfigOption(CONFIG_INTERFACE) || !GetConfigOption(CONFIG_NEURONET))
		return;

	if (visible)
	{
		object.draw(&interfaceCamera, false, 1.0f, 0);
		if (wire)
			Wireframe_Draw(&interfaceCamera, object.get_instance(), true, &wireColor, true, 1.0f, 0);
	}
	if (child != nullptr)
		Win3D::draw();
}
