#pragma once

#ifndef LANCER_SPACE_FXMESH_H
#define LANCER_SPACE_FXMESH_H

#include <Alchemy/IAlchemy.h>

/*
 * space/FxMesh.h
 *
 * The meshes the effects runtime (alchemy.dll) asks the game for: the game's
 * mesh factory (an IFxMeshFactory of alchemy's interfaces) makes the effect
 * meshes (fx\misc\<name>.3db) as engine instances. Effect_LoadShapes makes
 * the factory once and hands it to the runtime (IFxRuntime::set_mesh_factory).
 */

// The game's mesh factory (false: it could not be made).
bool FxMesh_CreateFactory(IFxMeshFactory** factory);

#endif // LANCER_SPACE_FXMESH_H
