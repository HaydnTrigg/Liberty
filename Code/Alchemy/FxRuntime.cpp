#include "FxRuntime.h"

/*
 * FxRuntime.cpp
 *
 * The "FxRuntime" component (FxRuntime.h).
 */

IAlchemy* FxRuntime::nodeLibrary = nullptr;
IDAComponent* FxRuntime::secondary = nullptr;
IFxEffectLibrary* FxRuntime::effectLibrary = nullptr;
IFxMeshFactory* FxRuntime::meshFactory = nullptr;
int FxRuntime::instances = 0;

FxRuntime::FxRuntime()
{
	instances++;
}

FxRuntime::~FxRuntime()
{
	instances--;
}

GENRESULT FxRuntime::init(AGGDESC* desc)
{
	return GR_OK;
}

GENRESULT FxRuntime::Initialize()
{
	return GR_OK;
}

GENRESULT FxRuntime::set_node_library(IAlchemy* alchemy)
{
	nodeLibrary = alchemy;
	return GR_OK;
}

GENRESULT FxRuntime::set_secondary(IDAComponent* object)
{
	secondary = object;
	return GR_OK;
}

GENRESULT FxRuntime::set_effect_library(IFxEffectLibrary* library)
{
	effectLibrary = library;
	return GR_OK;
}

GENRESULT FxRuntime::set_mesh_factory(IFxMeshFactory* factory)
{
	meshFactory = factory;
	return GR_OK;
}

GENRESULT FxRuntime::get_node_library(IAlchemy** alchemy)
{
	if (nodeLibrary == nullptr)
	{
		return GR_GENERIC;
	}
	nodeLibrary->AddRef();
	*alchemy = nodeLibrary;
	return GR_OK;
}

GENRESULT FxRuntime::get_secondary(IDAComponent** object)
{
	if (secondary == nullptr)
	{
		return GR_GENERIC;
	}
	secondary->AddRef();
	*object = secondary;
	return GR_OK;
}

GENRESULT FxRuntime::get_effect_library(IFxEffectLibrary** library)
{
	if (effectLibrary == nullptr)
	{
		return GR_GENERIC;
	}
	effectLibrary->AddRef();
	*library = effectLibrary;
	return GR_OK;
}

GENRESULT FxRuntime::get_mesh_factory(IFxMeshFactory** factory)
{
	if (meshFactory == nullptr)
	{
		return GR_GENERIC;
	}
	meshFactory->AddRef();
	*factory = meshFactory;
	return GR_OK;
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//

static IComponentFactory* fxRuntimeFactory = nullptr;

extern "C"
{
	void Register_FxRuntime()
	{
		fxRuntimeFactory = RegisterComponentFactory<DAComponentAggregate<FxRuntime>>(DACOM_LIBRARY_NAME, "FxRuntime", DACOM_NORMAL_PRIORITY);
	}

	void Shutdown_FxRuntime()
	{
		if (fxRuntimeFactory != nullptr)
		{
			UnregisterComponentFactory(DACOM_LIBRARY_NAME, fxRuntimeFactory, "FxRuntime");
			fxRuntimeFactory = nullptr;
		}
	}
}
