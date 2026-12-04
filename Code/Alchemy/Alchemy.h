#pragma once

#ifndef ALCHEMY_H
#define ALCHEMY_H

#include "AlchemyInternal.h"
#include "FxNodeLibrary.h"

/*
 * Alchemy.h
 *
 * The "Alchemy" component (IAlchemy): a node library (FxNodeLibraryImp) and
 * the effect renderer. An aggregate of the system container, from which it
 * takes the render services when it is created (init). (Alchemy.cpp)
 *
 * The node tree, the draw state and the batch queues are process wide: the
 * root node of the first component made is the root of the tree, the root
 * nodes of later ones hang below it. Every effect's nodes hang in the tree;
 * update_transforms, update and draw walk it below a node (the whole tree by
 * default).
 *
 * The tree holds a reference to a node and one to its parent for each node
 * add_node puts in; remove_node lets them go. retire marks a node detached,
 * tells the retire callback and takes it out, after doing the same for every
 * node below it; update retires every node whose age reached its life span.
 *
 * A frame of effects is drawn between begin and end, which save and restore
 * the render states the effects change. With particles batched the
 * appearances queue themselves (add_to_batch) while they are drawn, and end
 * draws each of the four queues as one batch.
 */

class Alchemy : public FxNodeLibraryImp<IAlchemy>
{
public:
	BEGIN_DACOM_MAP_INBOUND(Alchemy)
	DACOM_INTERFACE_ENTRY2(IID_IAlchemy, IAlchemy)
	DACOM_INTERFACE_ENTRY2(IID_IFxNodeLibrary, IAlchemy)
	DACOM_INTERFACE_ENTRY2(IID_IDAComponent, IAlchemy)
	END_DACOM_MAP()

	Alchemy()
	{
	}

	~Alchemy();

	// The render services from the outer object and the component's root
	// node (GR_GENERIC when a service is missing).
	GENRESULT init(AGGDESC* descriptor);

	// IAlchemy
	GENRESULT DACOM_API create_vertex_buffer() override;
	GENRESULT DACOM_API release_vertex_buffer() override;
	GENRESULT DACOM_API update_transforms(float seconds, IFxNode* root) override;
	GENRESULT DACOM_API update(float seconds, IFxNode* root) override;
	GENRESULT DACOM_API draw(ICamera* camera, IFxNode* root) override;
	ICamera* DACOM_API get_current_camera() override;
	GENRESULT DACOM_API create_named_node(const char* name, IFxNode** node) override;
	GENRESULT DACOM_API add_node(IFxNode* parent, IFxNode* node) override;
	GENRESULT DACOM_API attach_through_callback(U32 context, IFxNode* node) override;
	GENRESULT DACOM_API remove_node(IFxNode* node) override;
	GENRESULT DACOM_API retire(IFxNode* node) override;
	GENRESULT DACOM_API retire_children(IFxNode* node) override;
	GENRESULT DACOM_API get_root(IFxNode** root) override;
	GENRESULT DACOM_API find_node(U32 nameHash, IFxNode** node, IFxNode* root) override;
	GENRESULT DACOM_API set_retire_callback(RETIREPROC callback) override;
	GENRESULT DACOM_API set_parent_callback(PARENTPROC callback) override;
	GENRESULT DACOM_API begin() override;
	GENRESULT DACOM_API end() override;
	GENRESULT DACOM_API set_batch_particles(bool enabled) override;
	bool DACOM_API get_batch_particles() override;
	GENRESULT DACOM_API add_to_batch(int queue, IFxAppearance* appearance) override;
	uintptr_t DACOM_API get_vertex_buffer() override;
	GENRESULT DACOM_API set_settings(const FxSettings* settings) override;
	GENRESULT DACOM_API get_statistics(FxDrawStatistics* statistics) override;

private:
	// The update walks over a node, its next siblings and everything below
	// them.
	void update_transform_chain(float seconds, IFxNode* first);
	void update_chain(float seconds, IFxNode* first);

	// Retires a node (not the nodes below it) / the node, its next siblings
	// and everything below them.
	void retire_one(IFxNode* node);
	void retire_chain(IFxNode* first);

	// Links the node in among the parent's children, behind those of a class
	// id not above its own.
	void attach_child(IFxNode* parent, IFxNode* node);

	// Draws each batch queue as one batch.
	void flush_batches();

	COMPTR<IFxNode> root;		// the component's root node
	U32 savedStates[6] = {};	// the render states begin saved: cull mode, alpha blend, source blend, destination blend, lighting, z writes
};

extern "C"
{
	ALCHEMY_DEC void Register_Alchemy();
	ALCHEMY_DEC void Shutdown_Alchemy();
}

#endif // ALCHEMY_H
