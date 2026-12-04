#pragma once

#ifndef FXEFFECT_H
#define FXEFFECT_H

#include <map>
#include <string>
#include <vector>

#include "AlchemyInternal.h"

/*
 * FxEffect.h
 *
 * The effects: FxEffectArchetype (what an effect is made of: its nodes, by
 * node library hash with ids and parent ids, and the associations emitter ->
 * appearance and appearance -> field), FxEffect (a live effect: clones of the
 * archetype's nodes in the node tree, under the node the game client gives)
 * and FxEffectLibrary (the archetypes of the loaded .ale files, by the hash
 * of their name, and the making of effects). DACOM classes "FxEffectArchetype",
 * "FxEffect" and "FxEffectLibrary". (FxEffect.cpp)
 *
 * The section "ALEffectLib" of an .ale file (a directory holding one file of
 * the same name):
 *
 *   float version (1.1), int archetype count, then per archetype its name (a
 *   library string, FxFileUtil.h), its bounding sphere (1.1 only: 3 x f32
 *   center, f32 radius), int node count, the nodes (FxNodeReference), int
 *   association count, the associations (FxAssociation).
 */

class FxEffectArchetype : public IFxEffectArchetype
{
public:
	BEGIN_DACOM_MAP_INBOUND(FxEffectArchetype)
	DACOM_INTERFACE_ENTRY2(IID_IFxEffectArchetype, IFxEffectArchetype)
	DACOM_INTERFACE_ENTRY2(IID_IDAComponent, IFxEffectArchetype)
	END_DACOM_MAP()

	GENRESULT init(const DACOMDESC* descriptor)
	{
		reset();
		return GR_OK;
	}

	// IFxEffectArchetype
	GENRESULT DACOM_API reset() override;
	GENRESULT DACOM_API set_name(const char* text) override;
	const char* DACOM_API get_name() override;
	// GR_GENERIC when an id is given and the archetype has a node equal to
	// the reference.
	GENRESULT DACOM_API add_node(const FxNodeReference* node, U32* assigned, U32 id) override;
	// With the associations of the node.
	GENRESULT DACOM_API remove_node(U32 id) override;
	GENRESULT DACOM_API set_node_parent(U32 id, U32 parentId) override;
	// GR_GENERIC for an association the archetype has.
	GENRESULT DACOM_API add_association(const FxAssociation* association) override;
	GENRESULT DACOM_API remove_association(const FxAssociation* association) override;
	int node_count() override
	{
		return static_cast<int>(nodes.size());
	}
	int association_count() override
	{
		return static_cast<int>(associations.size());
	}
	GENRESULT DACOM_API get_node(int index, FxNodeReference* node) override;
	GENRESULT DACOM_API get_association(int index, FxAssociation* association) override;
	GENRESULT DACOM_API find_node(U32 id, FxNodeReference* node) override;
	GENRESULT DACOM_API find_association(const FxAssociation* association, U32* index) override;
	GENRESULT DACOM_API rename_nodes(U32 oldHash, U32 newHash) override;
	GENRESULT DACOM_API get_extra(FxSphere* sphere) override;
	GENRESULT DACOM_API set_extra(const FxSphere* sphere) override;

	std::string name;
	std::vector<FxNodeReference> nodes;
	std::vector<FxAssociation> associations;
	FxSphere extra = FxSphere(Vector(0.0f, 0.0f, 0.0f), 0.0f);	// the bounding sphere
	int highestId = 0;					// the highest node id given
};

// What FxEffectLibrary::create_effect hands FxEffect::init: a descriptor of
// the class and two words behind it. As shipped: its size is that of a plain
// DACOMDESC, so the "FxEffect" factory takes a plain descriptor as well (and
// the effect then reads the archetype and attachment from beyond it).
struct FxEffectDesc : public DACOMDESC
{
	FxEffectDesc(IFxEffectArchetype* archetype, IFxNode* attachment) : DACOMDESC("FxEffect"), archetype(archetype), attachment(attachment)
	{
	}

	IFxEffectArchetype* archetype;
	IFxNode* attachment;	// the node the effect's root nodes hang under
};

// What IFxEffect::visit_nodes hands its visitor.
struct FxEffectNodeEntry
{
	U32 id;
	IFxNode* node;
};

class FxEffect : public IFxEffect
{
public:
	BEGIN_DACOM_MAP_INBOUND(FxEffect)
	DACOM_INTERFACE_ENTRY2(IID_IFxEffect, IFxEffect)
	DACOM_INTERFACE_ENTRY2(IID_IDAComponent, IFxEffect)
	END_DACOM_MAP()

	// Makes the archetype's nodes (FxEffectDesc), adds them to the node tree
	// and associates them.
	GENRESULT init(const DACOMDESC* descriptor);

	// IFxEffect
	GENRESULT DACOM_API set_transform(int selector, const Transform* transform) override;
	GENRESULT DACOM_API get_transform(int selector, const Transform** transform) override;
	GENRESULT DACOM_API set_age(float seconds) override;
	GENRESULT DACOM_API set_sparam(float sparam) override;
	GENRESULT DACOM_API update_transforms(float seconds) override;
	GENRESULT DACOM_API update(float seconds) override;
	GENRESULT DACOM_API draw(ICamera* camera) override;
	// No reference is handed out.
	GENRESULT DACOM_API get_node(U32 id, IFxNode** node) override;
	bool DACOM_API lacks_nodes(U32 kinds) override;
	GENRESULT DACOM_API visit_nodes(NODEPROC visitor, void* context) override;
	GENRESULT DACOM_API remove_nodes(U32 kinds) override;
	GENRESULT DACOM_API set_lod(float lod) override;
	GENRESULT DACOM_API get_bounds(FxSphere* bounds) override;
	GENRESULT DACOM_API get_archetype(IFxEffectArchetype** result) override;

private:
	struct Node
	{
		COMPTR<IFxNode> node;
		U32 dacomNode;		// as in the archetype
		U32 id;
		U32 parentId;
	};

	// The node of the id (null when there is none).
	IFxNode* find(U32 id);

	int rootCount = 0;			// the nodes at the start of the vector, which hang under the attachment
	std::vector<Node> nodes;	// the root nodes first, in order of their class id
	int attachment = -1;		// the index of the archetype's attachment node, -1 without one
	COMPTR<IFxEffectArchetype> archetype;
};

class FxEffectLibrary : public IFxEffectLibrary
{
public:
	BEGIN_DACOM_MAP_INBOUND(FxEffectLibrary)
	DACOM_INTERFACE_ENTRY2(IID_IFxEffectLibrary, IFxEffectLibrary)
	DACOM_INTERFACE_ENTRY2(IID_IDAComponent, IFxEffectLibrary)
	END_DACOM_MAP()

	GENRESULT init(const DACOMDESC* descriptor)
	{
		Shutdown();
		return GR_OK;
	}

	// IFxEffectLibrary
	// Kept for every effect without a reference.
	GENRESULT DACOM_API Initialize(IAlchemy* alchemy, IFxNodeLibrary* nodes) override;
	// The archetype itself is kept (a reference); its id is the hash of its
	// name. GR_GENERIC when the hash is taken ("Different name generates same
	// Hash value!!" when by another name).
	GENRESULT DACOM_API add(IFxEffectArchetype* archetype, U32* id) override;
	GENRESULT DACOM_API remove(U32 id) override;
	GENRESULT DACOM_API create_effect(IFxNode* attachment, U32 id, IFxEffect** effect) override;
	GENRESULT DACOM_API write(IFileSystem* fileSystem) override;
	GENRESULT DACOM_API read(IFileSystem* fileSystem) override;
	GENRESULT DACOM_API Shutdown() override;
	GENRESULT DACOM_API visit(ARCHETYPEPROC visitor, void* context) override;
	GENRESULT DACOM_API get(U32 id, IFxEffectArchetype** archetype) override;
	// As IFxNodeLibrary::make_unique_name.
	GENRESULT DACOM_API make_unique_name(const char* name, const char** unique) override;
	GENRESULT DACOM_API rename_nodes(U32 oldHash, U32 newHash) override;

private:
	std::map<U32, COMPTR<IFxEffectArchetype>> archetypes;
	std::vector<IFxEffectArchetype*> order;		// the archetypes in the order they were added
};

#endif // FXEFFECT_H
