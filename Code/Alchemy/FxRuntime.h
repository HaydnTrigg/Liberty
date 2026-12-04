#pragma once

#ifndef FXRUNTIME_H
#define FXRUNTIME_H

#include "AlchemyInternal.h"

/*
 * FxRuntime.h
 *
 * The "FxRuntime" component: where the game client hands alchemy the objects
 * the effects need while they run (the node library, a second component, the
 * effect library and the mesh factory). The objects are shared by every
 * instance; the appearances read them directly. No references are kept.
 */

struct FxRuntime : public IFxRuntime, public IAggregateComponent
{
	BEGIN_DACOM_MAP_INBOUND(FxRuntime)
	DACOM_INTERFACE_ENTRY2(IID_IFxRuntime, IFxRuntime)
	DACOM_INTERFACE_ENTRY2(IID_IAggregateComponent, IAggregateComponent)
	END_DACOM_MAP()

	FxRuntime();
	~FxRuntime();

	GENRESULT init(AGGDESC* desc);

	// IAggregateComponent
	GENRESULT DACOM_API Initialize() override;

	// IFxRuntime
	GENRESULT DACOM_API set_node_library(IAlchemy* alchemy) override;
	GENRESULT DACOM_API set_secondary(IDAComponent* object) override;
	GENRESULT DACOM_API set_effect_library(IFxEffectLibrary* library) override;
	GENRESULT DACOM_API get_node_library(IAlchemy** alchemy) override;
	GENRESULT DACOM_API get_secondary(IDAComponent** object) override;
	GENRESULT DACOM_API get_effect_library(IFxEffectLibrary** library) override;
	GENRESULT DACOM_API set_mesh_factory(IFxMeshFactory* factory) override;
	GENRESULT DACOM_API get_mesh_factory(IFxMeshFactory** factory) override;

	static IAlchemy* nodeLibrary;
	static IDAComponent* secondary;
	static IFxEffectLibrary* effectLibrary;
	static IFxMeshFactory* meshFactory;
	static int instances;			// the live components
};

extern "C"
{
	ALCHEMY_DEC void Register_FxRuntime();
	ALCHEMY_DEC void Shutdown_FxRuntime();
}

#endif // FXRUNTIME_H
