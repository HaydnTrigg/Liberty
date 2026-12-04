#include <Alchemy/IAlchemy.h>
#include <Common/Archetype.h>
#include <Common/TString.h>
#include <DACOM/DACOM.h>
#include <DACOM/TComponent.h>
#include <DALib/DALib.h>
#include <EngBase/IEngine.h>
#include <RP9/RenderPipeline.h>

#include "cmn/MaterialLib.h"
#include "cmn/ObjectHandle.h"
#include "cmn/RenderStates.h"
#include "space/FxMesh.h"

/*
 * space/FLFxMesh.cpp
 *
 * The meshes the effects runtime (alchemy.dll) asks the game for: a model of
 * fx\misc held in an ObjectHandle, drawn without writing the depth buffer,
 * and the factory that makes them.
 */

namespace
{
	struct FLFxMesh : public IFxMesh, public ObjectHandle
	{
		BEGIN_DACOM_MAP_INBOUND(FLFxMesh)
			DACOM_INTERFACE_ENTRY2(IID_IFxMesh, IFxMesh)
		END_DACOM_MAP()

		~FLFxMesh()
		{
			destroy();
		}

		GENRESULT DACOM_API set_transform(const Transform& transform) override
		{
			ObjectHandle::set_transform(transform);
			return GR_OK;
		}

		const Transform& DACOM_API get_transform() override
		{
			return ObjectHandle::get_transform();
		}

		GENRESULT DACOM_API update(SINGLE dt) override
		{
			DALib::Engine->update_instance(instance, 0, dt);
			return GR_OK;
		}

		// Drawn over what is there without hiding what comes after.
		GENRESULT DACOM_API render(ICamera* camera) override
		{
			ScopedRenderState zwrite(DALib::Pipeline, D3DRS_ZWRITEENABLE, FALSE);
			ScopedRenderState zfunc(DALib::Pipeline, D3DRS_ZFUNC, D3DCMP_LESSEQUAL);
			draw(camera, RF_DONT_CULL_FRUSTUM);
			return GR_OK;
		}

		GENRESULT DACOM_API destroy() override
		{
			MaterialLib_Release(&model_materials);
			if (instance != INVALID_INSTANCE_INDEX)
			{
				DALib::Engine->destroy_instance(instance);
				instance = INVALID_INSTANCE_INDEX;
			}
			return GR_OK;
		}

		GENRESULT DACOM_API unknown20(U32 value) override
		{
			return GR_GENERIC;
		}
	};

	struct FLFxMeshFactory : public IFxMeshFactory
	{
		BEGIN_DACOM_MAP_INBOUND(FLFxMeshFactory)
			DACOM_INTERFACE_ENTRY2(IID_IFxMeshFactory, IFxMeshFactory)
		END_DACOM_MAP()

		virtual ~FLFxMeshFactory()
		{
		}

		// The mesh fx\misc\<name>.3db at the position (none, and a failure,
		// when the file does not load).
		GENRESULT DACOM_API create(U32 id, const char* name, const Vector& position, IFxMesh** mesh) override
		{
			TString<32> file;
			file.format("fx\\misc\\%s.3db", name);

			ARCHETYPE_INDEX archetype;
			if (!Archetype::Load(file, &archetype, nullptr))
			{
				return GR_GENERIC;
			}

			DAComponent<FLFxMesh>* fx = new DAComponent<FLFxMesh>;
			*mesh = fx;
			fx->load_materials(file, nullptr);
			fx->create(archetype);
			fx->set_position(position);
			DALib::Engine->release_archetype(archetype);
			return GR_OK;
		}
	};
}

bool FxMesh_CreateFactory(IFxMeshFactory** factory)
{
	*factory = new DAComponent<FLFxMeshFactory>;
	return true;
}
