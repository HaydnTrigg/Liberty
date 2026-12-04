#include <Common/Archetype.h>
#include <DACOM/TSmartPointer.h>
#include <DALib/DALib.h>
#include <EngBase/IEngine.h>
#include <ReadFile/FileSys.h>
#include <RendComp/IRenderer.h>

#include "cmn/MaterialLib.h"
#include "cmn/ObjectHandle.h"

/*
 * cmn/ObjectHandle.cpp
 *
 * ObjectHandle: an engine instance with the material libraries of its
 * model, for the game's 3D objects that are not space objects.
 */

ObjectHandle::ObjectHandle() :
	instance(INVALID_INSTANCE_INDEX),
	model_materials(nullptr),
	materials(nullptr)
{
}

// As shipped the destructor does not release the instance or the
// libraries: the owners call release().
ObjectHandle::~ObjectHandle()
{
}

bool ObjectHandle::is_valid() const
{
	return instance != INVALID_INSTANCE_INDEX;
}

bool ObjectHandle::create(ARCHETYPE_INDEX archetype)
{
	if (is_valid())
	{
		release();
	}

	instance = DALib::Engine->create_instance2(archetype, nullptr);
	return is_valid();
}

bool ObjectHandle::load(const char* file, const char* materials)
{
	bool result = false;
	COMPTR<IFileSystem> fs;
	DAFILEDESC desc(file);

	if (DALib::Data->CreateInstance(&desc, fs) == GR_OK)
	{
		load_materials(file, materials);

		ARCHETYPE_INDEX archetype = INVALID_ARCHETYPE_INDEX;
		result = Archetype::Load(fs, &archetype, nullptr);
		if (result)
		{
			create(archetype);
			DALib::Engine->release_archetype(archetype);
		}
	}

	return result;
}

void ObjectHandle::load_materials(const char* file, const char* materials)
{
	if (file != nullptr)
	{
		model_materials = MaterialLib_Load(file, true, -1);
	}

	if (materials != nullptr)
	{
		this->materials = MaterialLib_Load(materials, true, -1);
	}
}

void ObjectHandle::release()
{
	if (instance != INVALID_INSTANCE_INDEX)
	{
		DALib::Engine->destroy_instance(instance);
	}

	instance = INVALID_INSTANCE_INDEX;

	MaterialLib_Release(&model_materials);
	MaterialLib_Release(&materials);
}

const Vector& ObjectHandle::get_position() const
{
	return DALib::Engine->get_position(instance);
}

void ObjectHandle::set_position(const Vector& position)
{
	DALib::Engine->set_position(instance, position);
}

const Matrix& ObjectHandle::get_orientation() const
{
	return DALib::Engine->get_orientation(instance);
}

void ObjectHandle::set_orientation(const Matrix& orientation)
{
	DALib::Engine->set_orientation(instance, orientation);
}

const Transform& ObjectHandle::get_transform() const
{
	return DALib::Engine->get_transform(instance);
}

void ObjectHandle::set_transform(const Transform& transform)
{
	DALib::Engine->set_transform(instance, transform);
}

void ObjectHandle::update()
{
	DALib::Engine->update_instance(instance, 0, 0.0f);
}

float ObjectHandle::get_bounding_sphere(Vector& center) const
{
	// The engine gives the centre in the instance's frame.
	float radius = 0.0f;
	DALib::Engine->get_instance_bounding_sphere(instance, 0, &radius, &center);
	center = DALib::Engine->get_transform(instance) * center;
	return radius;
}

void ObjectHandle::draw(ICamera* camera, U32 flags)
{
	DALib::Renderer->render_instance(camera, instance, 1.0f, flags, nullptr, nullptr);
}
