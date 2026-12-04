#pragma once

#ifndef IALCHEMY_H
#define IALCHEMY_H

#include <DACOM.h>
#include <x86math/3dMath.h>
#include <RendComp/ICamera.h>

/*
 * IAlchemy.h
 *
 * The interfaces of alchemy.dll, Digital Anvil's particle effect library
 * "Alchemy" (dalibs 1.11), and the plain structures that cross them.
 *
 * An effect is a tree of nodes: emitters make particles and hand them to an
 * appearance, which draws them; fields attached to an appearance move its
 * particles. The nodes of an .ale file are kept in a node library by the hash
 * of their name, the effects of the file in an effect library as archetypes
 * that name their nodes and how they are associated. An effect made from an
 * archetype clones its nodes from the node library.
 *
 * The node properties (the colour of a particle over its life, the frequency
 * of an emitter over the effect's parameter ...) are curves: ramps of keys over
 * time, hermite curves, and ramps of such curves over a parameter.
 *
 * Every method is __stdcall except the few declared without DEFMETHOD, which
 * are __thiscall as in the shipped library. The order of the virtual methods
 * and the interface names ("1.11_IAlchemy" ...) are those of the shipped DLL.
 */

struct IFileSystem;
struct IAlchemy;
struct IFxNode;
struct IFxField;
struct IFxAppearance;
struct IFxEffect;
struct IFxEffectArchetype;
struct IFxEffectLibrary;
struct IFxMesh;
struct IFxMeshFactory;

#define IID_IRampSingle				DACOM_MAKE_IID("IRampSingle")
#define IID_IRampColor				DACOM_MAKE_IID("IRampColor")
#define IID_IAnimatedSingle			DACOM_MAKE_IID("IAnimatedSingle")
#define IID_IRampSingleRamp			DACOM_MAKE_IID("IRampSingleRamp")
#define IID_IRampColorRamp			DACOM_MAKE_IID("IRampColorRamp")
#define IID_IAnimatedSingleRamp		DACOM_MAKE_IID("IAnimatedSingleRamp")
#define IID_IAnimatedTransform		DACOM_MAKE_IID("IAnimatedTransform")
#define IID_IFxNodePropertySet		DACOM_MAKE_IID("IFxNodePropertySet")
#define IID_IFxNode					DACOM_MAKE_IID("IFxNode")
#define IID_IFxAppearance			DACOM_MAKE_IID("IFxAppearance")
#define IID_IFxEmitter				DACOM_MAKE_IID("IFxEmitter")
#define IID_IFxField				DACOM_MAKE_IID("IFxField")
#define IID_IFxEffectArchetype		DACOM_MAKE_IID("IFxEffectArchetype")
#define IID_IFxEffect				DACOM_MAKE_IID("IFxEffect")
#define IID_IFxNodeLibrary			DACOM_MAKE_IID("IFxNodeLibrary")
#define IID_IFxEffectLibrary		DACOM_MAKE_IID("IFxEffectLibrary")
#define IID_IAlchemy				DACOM_MAKE_IID("IAlchemy")
#define IID_IFxRuntime				DACOM_MAKE_IID("IFxRuntime")
#define IID_IFxMesh					DACOM_MAKE_IID("IFxMesh")
#define IID_IFxMeshFactory			DACOM_MAKE_IID("IFxMeshFactory")

//--------------------------------------------------------------------------//
// Plain structures
//--------------------------------------------------------------------------//

// The types of the node properties (the property rows and the .ale files).
enum FxPropertyType
{
	FXPROP_BOOL					= 0x001,
	FXPROP_INT					= 0x002,
	FXPROP_FLOAT				= 0x003,
	FXPROP_RAMP_SINGLE			= 0x100,
	FXPROP_RAMP_COLOR			= 0x101,
	FXPROP_ANIMATED_SINGLE		= 0x102,
	FXPROP_STRING				= 0x103,
	FXPROP_BLEND				= 0x104,	// FxBlendPair
	FXPROP_TRANSFORM			= 0x105,
	FXPROP_RAMP_SINGLE_RAMP		= 0x200,
	FXPROP_RAMP_COLOR_RAMP		= 0x201,
	FXPROP_ANIMATED_SINGLE_RAMP	= 0x202
};

// One property of a node class as IFxNodePropertySet::enumerate reports it.
struct FxPropertyRow
{
	const char*	name;		// "BasicApp_Rotate" ...
	U32			key;		// the case-less CRC of the name
	U32			type;		// FxPropertyType
	float		minimum;
	float		maximum;
};

// FXPROP_BLEND: the source and destination blend of an appearance.
struct FxBlendPair
{
	U32 source;
	U32 destination;
};

// A bounding sphere.
struct FxSphere
{
	Vector center;
	float radius;

	FxSphere()
	{
	}

	FxSphere(const Vector& c, float r) : center(c), radius(r)
	{
	}
};

// Where a particle is and how it moves: what an emitter hands its appearance
// for a new particle, and the part of a particle a field reads and changes.
struct FxParticleMotion
{
	Vector position;
	Vector velocity;
};

// IFxNode::get_flags / set_flags.
enum FxNodeFlags
{
	FXNODE_EXPIRED			= 0x00000001,	// the age reached the life span
	FXNODE_STATIC_TRANSFORM	= 0x00000002,	// Node_Transform is not applied
	FXNODE_LOCAL_SET		= 0x00000004,	// set_transform(FXTRANSFORM_LOCAL) was called
	FXNODE_WORLD_SET		= 0x00000008,	// set_transform(FXTRANSFORM_WORLD) was called: honoured by one update_transform
	FXNODE_DETACHED			= 0x80000000	// retired from the node tree
};

// IFxNode / IFxEffect::set_transform / get_transform.
enum FxTransformSelector
{
	FXTRANSFORM_WORLD = 0,
	FXTRANSFORM_LOCAL = 1
};

// The kinds of nodes IFxEffect::lacks_nodes and remove_nodes take.
enum FxNodeKind
{
	FXKIND_EMITTER		= 1,
	FXKIND_FIELD		= 2,
	FXKIND_APPEARANCE	= 4,
	FXKIND_ALL			= 7
};

// A node of an effect archetype: the node library entry it is made from.
struct FxNodeReference
{
	U32 dacomNode;		// nonzero: a plain node made through DACOM (the effect's attachment point); 0: a library node
	U32 nameHash;		// the node library's key
	U32 parentId;		// FX_ATTACHMENT_PARENT: under the node the effect is attached to
	U32 id;
};

// The parent id of a node that hangs under the node the effect is attached to.
#define FX_ATTACHMENT_PARENT	0x8000

// An emitter that feeds an appearance, or an appearance a field acts on, by node id.
struct FxAssociation
{
	U32 sourceId;
	U32 targetId;
};

// A key of an IAnimatedSingle (its time is kept apart): the value and the
// slopes of the segments on both sides.
struct FxAnimatedKey
{
	float value;
	float slopeIn;
	float slopeOut;
};

// What the appearances drew in the frame (IAlchemy::get_statistics): batches
// and the quads each kind of appearance filled in.
struct FxDrawStatistics
{
	U32 unused0;
	U32 batches;
	U32 unused8;
	U32 basicFills;
	U32 rectFills;
	U32 perpFills;
	U32 orientedFills;
	U32 beamFills;
	U32 dustFills;
};

// The two switches the game client passes before its effects are drawn (its
// options 0x44 and 0x45; IAlchemy::set_settings).
struct FxSettings
{
	bool useDynamicVB;
	bool copyToDynamicVB;
};

//--------------------------------------------------------------------------//
// Curves
//--------------------------------------------------------------------------//

/*
 * A float over time: keys {time, value}, eased between them.
 */
struct DACOM_NO_VTABLE IRampSingle : public IDAComponent
{
	DEFMETHOD(clear) (void) = 0;
	DEFMETHOD(copy_from) (IRampSingle* source) = 0;
	// The index of the new key.
	DEFMETHOD_(int, add_key) (float time, const float* value) = 0;
	DEFMETHOD(remove_key) (int index) = 0;
	DEFMETHOD_(float, sample) (float time) = 0;
	DEFMETHOD(get_key_time) (int index, float* time) = 0;
	DEFMETHOD(get_key_value) (int index, float* value) = 0;
	DEFMETHOD(set_key_time) (int index, float time, int* new_index) = 0;
	DEFMETHOD(set_key_value) (int index, const float* value) = 0;
	DEFMETHOD_(U32, get_easing) (void) = 0;
	DEFMETHOD(set_easing) (U32 easing) = 0;
	DEFMETHOD_(int, get_key_count) (void) = 0;
	// A leaf curve has no children: GR_NOT_IMPLEMENTED.
	DEFMETHOD(get_child_class_name) (const char** name) = 0;
};

/*
 * A colour over time: keys {time, rgb}.
 */
struct DACOM_NO_VTABLE IRampColor : public IDAComponent
{
	DEFMETHOD(clear) (void) = 0;
	DEFMETHOD(copy_from) (IRampColor* source) = 0;
	DEFMETHOD_(int, add_key) (float time, const float* rgb) = 0;
	DEFMETHOD(remove_key) (int index) = 0;
	// Returns rgb.
	DEFMETHOD_(float*, sample) (float* rgb, float time) = 0;
	// 0xRRGGBB.
	DEFMETHOD_(U32, sample_packed) (float time) = 0;
	DEFMETHOD(get_key_time) (int index, float* time) = 0;
	DEFMETHOD(get_key_color) (int index, float* rgb) = 0;
	DEFMETHOD(set_key_time) (int index, float time, int* new_index) = 0;
	DEFMETHOD(set_key_color) (int index, const float* rgb) = 0;
	DEFMETHOD_(U32, get_easing) (void) = 0;
	DEFMETHOD(set_easing) (U32 easing) = 0;
	DEFMETHOD_(int, get_key_count) (void) = 0;
	DEFMETHOD(get_child_class_name) (const char** name) = 0;
};

/*
 * A float over time as a hermite curve, with a default value for no keys.
 */
struct DACOM_NO_VTABLE IAnimatedSingle : public IDAComponent
{
	DEFMETHOD(clear) (void) = 0;
	DEFMETHOD(copy_from) (IAnimatedSingle* source) = 0;
	DEFMETHOD_(int, get_key_count) (void) = 0;
	DEFMETHOD(set_default_value) (float value) = 0;
	DEFMETHOD(get_default_value) (float* value) = 0;
	DEFMETHOD_(int, add_key) (float time, const FxAnimatedKey* key) = 0;
	DEFMETHOD(remove_key) (int index) = 0;
	DEFMETHOD_(float, sample) (float time) = 0;
	DEFMETHOD(get_key_time) (int index, float* time) = 0;
	DEFMETHOD(get_key) (int index, FxAnimatedKey* key) = 0;
	DEFMETHOD(set_key_time) (int index, float time, int* new_index) = 0;
	DEFMETHOD(set_key) (int index, const FxAnimatedKey* key) = 0;
	DEFMETHOD(set_extrapolation) (U32 flags) = 0;
	DEFMETHOD(get_extrapolation) (U32* flags) = 0;
	DEFMETHOD(apply_tangent_preset) (U32 preset) = 0;
};

/*
 * Ramps of curves over a parameter: keys {parameter, curve}. A sample blends
 * the curves of the two keys around the parameter, each sampled at the time.
 * get_key_curve hands out a reference. get_child_class_name (the class of the
 * curves) is __thiscall.
 */
struct DACOM_NO_VTABLE IRampSingleRamp : public IDAComponent
{
	DEFMETHOD(clear) (void) = 0;
	DEFMETHOD(copy_from) (IRampSingleRamp* source) = 0;
	DEFMETHOD_(int, add_key) (float parameter, IRampSingle* curve) = 0;
	DEFMETHOD(remove_key) (int index) = 0;
	DEFMETHOD_(float, sample) (float parameter, float time) = 0;
	DEFMETHOD(get_key_parameter) (int index, float* parameter) = 0;
	DEFMETHOD(get_key_curve) (int index, IRampSingle** curve) = 0;
	DEFMETHOD(set_key_parameter) (int index, float parameter, int* new_index) = 0;
	DEFMETHOD(set_key_curve) (int index, IRampSingle* curve) = 0;
	DEFMETHOD_(U32, get_easing) (void) = 0;
	DEFMETHOD(set_easing) (U32 easing) = 0;
	DEFMETHOD_(int, get_key_count) (void) = 0;
	virtual GENRESULT get_child_class_name(const char** name) = 0;
};

struct DACOM_NO_VTABLE IAnimatedSingleRamp : public IDAComponent
{
	DEFMETHOD(clear) (void) = 0;
	DEFMETHOD(copy_from) (IAnimatedSingleRamp* source) = 0;
	DEFMETHOD_(int, add_key) (float parameter, IAnimatedSingle* curve) = 0;
	DEFMETHOD(remove_key) (int index) = 0;
	DEFMETHOD_(float, sample) (float parameter, float time) = 0;
	DEFMETHOD(get_key_parameter) (int index, float* parameter) = 0;
	DEFMETHOD(get_key_curve) (int index, IAnimatedSingle** curve) = 0;
	DEFMETHOD(set_key_parameter) (int index, float parameter, int* new_index) = 0;
	DEFMETHOD(set_key_curve) (int index, IAnimatedSingle* curve) = 0;
	DEFMETHOD_(U32, get_easing) (void) = 0;
	DEFMETHOD(set_easing) (U32 easing) = 0;
	DEFMETHOD_(int, get_key_count) (void) = 0;
	virtual GENRESULT get_child_class_name(const char** name) = 0;
};

struct DACOM_NO_VTABLE IRampColorRamp : public IDAComponent
{
	DEFMETHOD(clear) (void) = 0;
	DEFMETHOD(copy_from) (IRampColorRamp* source) = 0;
	DEFMETHOD_(int, add_key) (float parameter, IRampColor* curve) = 0;
	DEFMETHOD(remove_key) (int index) = 0;
	// Returns rgb.
	DEFMETHOD_(float*, sample) (float* rgb, float parameter, float time) = 0;
	DEFMETHOD_(U32, sample_packed) (float parameter, float time) = 0;
	DEFMETHOD(get_key_parameter) (int index, float* parameter) = 0;
	DEFMETHOD(get_key_curve) (int index, IRampColor** curve) = 0;
	DEFMETHOD(set_key_parameter) (int index, float parameter, int* new_index) = 0;
	DEFMETHOD(set_key_curve) (int index, IRampColor* curve) = 0;
	DEFMETHOD_(U32, get_easing) (void) = 0;
	DEFMETHOD(set_easing) (U32 easing) = 0;
	DEFMETHOD_(int, get_key_count) (void) = 0;
	virtual GENRESULT get_child_class_name(const char** name) = 0;
};

/*
 * A transform over a parameter and time: nine channels (translation x y z,
 * rotation pitch yaw roll, scale x y z), each an IAnimatedSingleRamp.
 */
struct DACOM_NO_VTABLE IAnimatedTransform : public IDAComponent
{
	DEFMETHOD(reset) (void) = 0;
	DEFMETHOD(copy_from) (IAnimatedTransform* source) = 0;
	// A reference to the channel.
	DEFMETHOD(get_channel) (int index, IAnimatedSingleRamp** channel) = 0;
	DEFMETHOD(update_constant_mask) (void) = 0;
	// Bit n: channel n only has its default value.
	DEFMETHOD(get_constant_mask) (U32* mask) = 0;
	DEFMETHOD_(bool, is_identity) (void) = 0;
	DEFMETHOD(set_order) (int first, int second, int third) = 0;
	DEFMETHOD(get_order) (int* first, int* second, int* third) = 0;
	DEFMETHOD(sample) (float parameter, float time, Transform* out) = 0;
};

//--------------------------------------------------------------------------//
// Nodes
//--------------------------------------------------------------------------//

/*
 * The typed, keyed configuration of a node. The keys are the case-less CRCs
 * of the property names; an accessor of a key the set does not have, or of
 * another type, returns GR_DATA_NOT_FOUND. The curve accessors hand out a
 * reference.
 */
struct DACOM_NO_VTABLE IFxNodePropertySet : public IDAComponent
{
	// Called for every property row; a nonzero result stops the walk (and is
	// enumerate's result).
	typedef int (__cdecl* ENUMPROC) (const FxPropertyRow* row, void* context);

	DEFMETHOD(set_name) (const char* name) = 0;
	DEFMETHOD(get_name) (const char** name) = 0;
	DEFMETHOD(get_name_crc) (U32* crc) = 0;
	DEFMETHOD(get_transform) (U32 key, IAnimatedTransform** value) = 0;
	DEFMETHOD(get_bool) (U32 key, bool* value) = 0;
	DEFMETHOD(set_bool) (U32 key, bool value) = 0;
	DEFMETHOD(get_int) (U32 key, int* value) = 0;
	DEFMETHOD(set_int) (U32 key, int value) = 0;
	DEFMETHOD(get_float) (U32 key, float* value) = 0;
	DEFMETHOD(set_float) (U32 key, float value) = 0;
	DEFMETHOD(get_blend) (U32 key, FxBlendPair* value) = 0;
	DEFMETHOD(set_blend) (U32 key, const FxBlendPair* value) = 0;
	DEFMETHOD(get_ramp_color) (U32 key, IRampColor** value) = 0;
	DEFMETHOD(get_ramp_single) (U32 key, IRampSingle** value) = 0;
	DEFMETHOD(get_animated_single) (U32 key, IAnimatedSingle** value) = 0;
	DEFMETHOD(get_string) (U32 key, const char** value) = 0;
	DEFMETHOD(set_string) (U32 key, const char* value) = 0;
	DEFMETHOD(get_ramp_color_ramp) (U32 key, IRampColorRamp** value) = 0;
	DEFMETHOD(get_ramp_single_ramp) (U32 key, IRampSingleRamp** value) = 0;
	DEFMETHOD(get_animated_single_ramp) (U32 key, IAnimatedSingleRamp** value) = 0;
	// The rows of every class level, the node's own first.
	DEFMETHOD(enumerate) (ENUMPROC callback, void* context) = 0;
};

/*
 * A node of an effect's tree. The tree links are plain pointers; the node
 * tree of IAlchemy holds references of its own (attach / detach).
 * class_name is __thiscall.
 */
struct DACOM_NO_VTABLE IFxNode : public IDAComponent
{
	DEFMETHOD(clone) (IFxNode** copy) = 0;
	DEFMETHOD(update_transform) (float seconds, const Transform* parent) = 0;
	DEFMETHOD(update) (float seconds) = 0;
	DEFMETHOD(draw) (void) = 0;
	// FXNODE_DETACHED.
	DEFMETHOD_(bool, is_detached) (void) = 0;
	DEFMETHOD(get_flags) (U32* flags) = 0;
	DEFMETHOD(set_flags) (U32 flags) = 0;
	DEFMETHOD_(IFxNode*, get_parent) (void) = 0;
	DEFMETHOD_(IFxNode*, get_first_child) (void) = 0;
	DEFMETHOD_(IFxNode*, get_previous_sibling) (void) = 0;
	DEFMETHOD_(IFxNode*, get_next_sibling) (void) = 0;
	// 400 a plain node, 300 an emitter, 200 a field, 100 an appearance.
	DEFMETHOD_(int, get_class_id) (void) = 0;
	DEFMETHOD(set_transform) (int selector, const Transform* transform) = 0;
	DEFMETHOD(get_transform) (int selector, const Transform** transform) = 0;
	// This node's world transform in the space of the reference node.
	DEFMETHOD(get_relative_transform) (IFxNode* reference, Transform* out) = 0;
	DEFMETHOD(set_parent) (IFxNode* node) = 0;
	DEFMETHOD(set_first_child) (IFxNode* node) = 0;
	DEFMETHOD(set_previous_sibling) (IFxNode* node) = 0;
	DEFMETHOD(set_next_sibling) (IFxNode* node) = 0;
	DEFMETHOD(get_parameter) (float* value) = 0;
	DEFMETHOD(set_parameter) (float value) = 0;
	DEFMETHOD(get_age) (float* seconds) = 0;
	DEFMETHOD(set_age) (float seconds) = 0;
	DEFMETHOD(get_life_span) (float* seconds) = 0;
	DEFMETHOD(set_life_span) (float seconds) = 0;
	virtual const char* class_name(void) = 0;
	DEFMETHOD(get_name_crc) (U32* crc) = 0;
	DEFMETHOD(get_name) (const char** name) = 0;
	DEFMETHOD(set_name) (const char* name) = 0;
	// A reference to the node's property set.
	DEFMETHOD(get_property_set) (IFxNodePropertySet** properties) = 0;
	DEFMETHOD(get_intensity) (float* value) = 0;
	DEFMETHOD(set_intensity) (float value) = 0;
	// Appearances only; the other nodes return GR_NOT_IMPLEMENTED.
	DEFMETHOD(get_bounding_sphere) (FxSphere* sphere) = 0;
	DEFMETHOD(is_appearance) (U8* value) = 0;
	DEFMETHOD(is_emitter) (U8* value) = 0;
	DEFMETHOD(is_field) (U8* value) = 0;
};

/*
 * A node that owns particles and draws them. Its emitters hand it new
 * particles (begin_emission, admit_particle / emit_particle, end_emission);
 * the fields attached to it act on every particle. get_field_count and
 * get_field (which hands out a reference) are __thiscall.
 */
struct DACOM_NO_VTABLE IFxAppearance : public IFxNode
{
	DEFMETHOD(begin_batch) (int vertex_count, int index_count) = 0;
	DEFMETHOD(submit_batch) (void) = 0;
	DEFMETHOD(append_to_batch) (void) = 0;
	// Not implemented by any appearance (GR_NOT_IMPLEMENTED).
	DEFMETHOD(reserved) (void) = 0;
	DEFMETHOD(attach_field) (IFxField* field) = 0;
	DEFMETHOD(detach_field) (IFxField* field) = 0;
	DEFMETHOD(begin_emission) (void) = 0;
	// A new particle through the attached fields, then emit_particle.
	DEFMETHOD(admit_particle) (const FxParticleMotion* motion, float age, float life_span) = 0;
	DEFMETHOD(emit_particle) (const FxParticleMotion* motion, float age, float life_span) = 0;
	DEFMETHOD(end_emission) (void) = 0;
	DEFMETHOD(add_emitter) (void) = 0;
	DEFMETHOD(remove_emitter) (void) = 0;
	DEFMETHOD(get_particle_count) (int* count) = 0;
	DEFMETHOD(get_vertex_count) (int* count) = 0;
	DEFMETHOD(get_index_count) (int* count) = 0;
	virtual GENRESULT get_field_count(int* count) = 0;
	virtual GENRESULT get_field(int index, IFxField** field) = 0;
};

/*
 * A node that makes particles for its appearance.
 */
struct DACOM_NO_VTABLE IFxEmitter : public IFxNode
{
	// The appearance the particles go to (the emitter keeps a reference).
	DEFMETHOD(set_appearance) (IFxAppearance* appearance) = 0;
	// Does nothing.
	DEFMETHOD(reserved) (U32 a, U32 b) = 0;
};

/*
 * A node that acts on the particles of the appearances it is attached to.
 */
struct DACOM_NO_VTABLE IFxField : public IFxNode
{
	// Before the appearance's particles are passed through affect.
	DEFMETHOD(prepare) (IFxAppearance* appearance) = 0;
	DEFMETHOD(end_pass) (void) = 0;
	DEFMETHOD(affect) (FxParticleMotion* particle, float* age) = 0;
};

//--------------------------------------------------------------------------//
// Effects
//--------------------------------------------------------------------------//

/*
 * The description of an effect: its nodes (node library entries with ids and
 * parent ids) and the associations between them. node_count and
 * association_count are __thiscall.
 */
struct DACOM_NO_VTABLE IFxEffectArchetype : public IDAComponent
{
	DEFMETHOD(reset) (void) = 0;
	DEFMETHOD(set_name) (const char* name) = 0;
	DEFMETHOD_(const char*, get_name) (void) = 0;
	// id 0: the next free id; the id given is reported through assigned.
	DEFMETHOD(add_node) (const FxNodeReference* node, U32* assigned, U32 id) = 0;
	DEFMETHOD(remove_node) (U32 id) = 0;
	DEFMETHOD(set_node_parent) (U32 id, U32 parent_id) = 0;
	DEFMETHOD(add_association) (const FxAssociation* association) = 0;
	DEFMETHOD(remove_association) (const FxAssociation* association) = 0;
	virtual int node_count(void) = 0;
	virtual int association_count(void) = 0;
	DEFMETHOD(get_node) (int index, FxNodeReference* node) = 0;
	DEFMETHOD(get_association) (int index, FxAssociation* association) = 0;
	DEFMETHOD(find_node) (U32 id, FxNodeReference* node) = 0;
	DEFMETHOD(find_association) (const FxAssociation* association, U32* index) = 0;
	// Every node made from the library entry old_hash is made from new_hash.
	DEFMETHOD(rename_nodes) (U32 old_hash, U32 new_hash) = 0;
	// The archetype's bounding sphere.
	DEFMETHOD(get_extra) (FxSphere* extra) = 0;
	DEFMETHOD(set_extra) (const FxSphere* extra) = 0;
};

/*
 * An effect made from an archetype of the effect library (create_effect).
 */
struct DACOM_NO_VTABLE IFxEffect : public IDAComponent
{
	// Called for every node of the effect (entry points at {U32 id; IFxNode*
	// node}); a nonzero result stops the walk.
	typedef int (__cdecl* NODEPROC) (const void* entry, void* context);

	// The transform of the effect's root nodes (FxTransformSelector).
	DEFMETHOD(set_transform) (int selector, const Transform* transform) = 0;
	DEFMETHOD(get_transform) (int selector, const Transform** transform) = 0;
	DEFMETHOD(set_age) (float seconds) = 0;
	// The parameter handed to each node of the effect.
	DEFMETHOD(set_sparam) (float sparam) = 0;
	DEFMETHOD(update_transforms) (float seconds) = 0;
	DEFMETHOD(update) (float seconds) = 0;
	DEFMETHOD(draw) (ICamera* camera) = 0;
	DEFMETHOD(get_node) (U32 id, IFxNode** node) = 0;

	// Whether the effect has no live node of the kinds (FxNodeKind).
	// FXKIND_APPEARANCE: it has ended.
	DEFMETHOD_(bool, lacks_nodes) (U32 kinds) = 0;

	DEFMETHOD(visit_nodes) (NODEPROC visitor, void* context) = 0;

	// The effect's nodes of the kinds (FxNodeKind) taken out. The game client
	// passes FXKIND_EMITTER when the emission stops and FXKIND_ALL before it
	// releases the effect.
	DEFMETHOD(remove_nodes) (U32 kinds) = 0;

	// The intensity of every node: the level of detail.
	DEFMETHOD(set_lod) (float lod) = 0;
	DEFMETHOD(get_bounds) (FxSphere* bounds) = 0;
	// A reference to the archetype.
	DEFMETHOD(get_archetype) (IFxEffectArchetype** archetype) = 0;
};

//--------------------------------------------------------------------------//
// Libraries
//--------------------------------------------------------------------------//

/*
 * The prototype nodes of the loaded .ale files, by the hash of their name.
 * Effects clone them (create_node).
 */
struct DACOM_NO_VTABLE IFxNodeLibrary : public IDAComponent
{
	// Called for every node; a nonzero result stops the walk.
	typedef int (__cdecl* NODEPROC) (IFxNode* node, void* context);

	// Reads the node library of an .ale file.
	DEFMETHOD(read) (IFileSystem* file) = 0;
	DEFMETHOD(write) (IFileSystem* file) = 0;
	DEFMETHOD_(U32, name_hash) (const char* name) = 0;
	DEFMETHOD(add) (const char* name, IFxNode* node, U32* hash) = 0;
	DEFMETHOD(remove) (U32 hash) = 0;
	DEFMETHOD(visit) (NODEPROC visitor, void* context) = 0;

	// Lets go of every node of the library. The game client calls it when its
	// effects shut down and, with release_vertex_buffer, to take the renderer
	// down (see DALib::Shutdown).
	DEFMETHOD(clear_nodes) (void) = 0;

	DEFMETHOD(make_unique_name) (const char* name, const char** unique) = 0;
	// A new node: a clone of the library node.
	DEFMETHOD(create_node) (U32 hash, IFxNode** node) = 0;
	// A reference to the library node itself.
	DEFMETHOD(get_node) (U32 hash, IFxNode** node) = 0;
};

/*
 * The library of effect archetypes. Create an instance with a DACOMDESC whose
 * interface_name is "FxEffectLibrary".
 */
struct DACOM_NO_VTABLE IFxEffectLibrary : public IDAComponent
{
	// Called for every archetype; a nonzero result stops the walk.
	typedef int (__cdecl* ARCHETYPEPROC) (IFxEffectArchetype* archetype, void* context);

	// The renderer and the node library the effects' nodes come from (the game
	// client passes the renderer for both).
	DEFMETHOD(Initialize) (IAlchemy* alchemy, IFxNodeLibrary* nodes) = 0;

	DEFMETHOD(add) (IFxEffectArchetype* archetype, U32* id) = 0;
	DEFMETHOD(remove) (U32 id) = 0;
	// A new effect of the archetype id, attached to the node (made through
	// DACOM as "FxNode"); GR_DATA_NOT_FOUND for an unknown id.
	DEFMETHOD(create_effect) (IFxNode* attachment, U32 id, IFxEffect** effect) = 0;
	DEFMETHOD(write) (IFileSystem* file) = 0;

	// Reads the effect archetypes of an .ale file.
	DEFMETHOD(read) (IFileSystem* file) = 0;

	// Lets go of every archetype.
	DEFMETHOD(Shutdown) (void) = 0;

	DEFMETHOD(visit) (ARCHETYPEPROC visitor, void* context) = 0;
	// A reference to the archetype.
	DEFMETHOD(get) (U32 id, IFxEffectArchetype** archetype) = 0;
	DEFMETHOD(make_unique_name) (const char* name, const char** unique) = 0;
	DEFMETHOD(rename_nodes) (U32 old_hash, U32 new_hash) = 0;
};

/*
 * The effect renderer: a node library and the process wide node tree every
 * effect hangs in, which it updates and draws. A component of the system
 * container; it takes the render pipeline, the vertex and index buffers, the
 * draw interface and the texture library from its outer object.
 */
struct DACOM_NO_VTABLE IAlchemy : public IFxNodeLibrary
{
	// Hears of every node retired from the tree.
	typedef void (__cdecl* RETIREPROC) (U32 reserved, IFxNode* node, U32 reserved2);
	// Finds the parent of a node attach_through_callback attaches.
	typedef IFxNode* (__cdecl* PARENTPROC) (U32 context, IFxNode* child);

	// (Re)creates the effects' vertex buffer ("Alchemy unable to create Vertex
	// Buffer" and no effects when that fails).
	DEFMETHOD(create_vertex_buffer) (void) = 0;
	DEFMETHOD(release_vertex_buffer) (void) = 0;

	// The walks over the tree below root (null: the whole tree).
	DEFMETHOD(update_transforms) (float seconds, IFxNode* root) = 0;
	DEFMETHOD(update) (float seconds, IFxNode* root) = 0;
	DEFMETHOD(draw) (ICamera* camera, IFxNode* root) = 0;
	// The camera of the draw in progress.
	DEFMETHOD_(ICamera*, get_current_camera) (void) = 0;

	// A new node of the library node of that name.
	DEFMETHOD(create_named_node) (const char* name, IFxNode** node) = 0;

	// A node put under a parent, after its other children (fails without a
	// parent or when the node has one already). The tree holds a reference to
	// both. The game client puts a new effect's node under the root (get_root).
	DEFMETHOD(add_node) (IFxNode* parent, IFxNode* node) = 0;

	// add_node under the parent the parent callback finds.
	DEFMETHOD(attach_through_callback) (U32 context, IFxNode* node) = 0;

	// A node taken out of the tree; the tree's references are released (the
	// game client's effect nodes).
	DEFMETHOD(remove_node) (IFxNode* node) = 0;

	// A node marked detached, reported to the retire callback and taken out.
	DEFMETHOD(retire) (IFxNode* node) = 0;
	// The same for every node below it.
	DEFMETHOD(retire_children) (IFxNode* node) = 0;

	// The tree's root node, one reference more (released by the caller after
	// add_node).
	DEFMETHOD(get_root) (IFxNode** root) = 0;
	DEFMETHOD(find_node) (U32 name_hash, IFxNode** node, IFxNode* root) = 0;
	DEFMETHOD(set_retire_callback) (RETIREPROC callback) = 0;
	DEFMETHOD(set_parent_callback) (PARENTPROC callback) = 0;

	// Around the drawing of a set of effects: the render states effects are
	// drawn with, and back.
	DEFMETHOD(begin) (void) = 0;
	DEFMETHOD(end) (void) = 0;

	// Particles batched (the game client's option 0x43, passed before the
	// effects are drawn): the appearances queue themselves instead of drawing.
	DEFMETHOD(set_batch_particles) (bool enabled) = 0;
	DEFMETHOD_(bool, get_batch_particles) (void) = 0;
	DEFMETHOD(add_to_batch) (int queue, IFxAppearance* appearance) = 0;

	// The handle of the effects' vertex buffer.
	DEFMETHOD_(uintptr_t, get_vertex_buffer) (void) = 0;

	// The vertex buffer switches (FxSettings).
	DEFMETHOD(set_settings) (const FxSettings* settings) = 0;

	DEFMETHOD(get_statistics) (FxDrawStatistics* statistics) = 0;
};

/*
 * Where the game client hands alchemy the objects the effects need while they
 * run: the node library, the effect library and its mesh factory. A component
 * of the system container. The objects are shared by every instance.
 */
struct DACOM_NO_VTABLE IFxRuntime : public IDAComponent
{
	// The node library the effects' nodes are made from.
	DEFMETHOD(set_node_library) (IAlchemy* alchemy) = 0;
	// A second component kept for the effects; none of them asks for it (the
	// game client passes the renderer).
	DEFMETHOD(set_secondary) (IDAComponent* object) = 0;
	// The effect library the runtime makes the effects with.
	DEFMETHOD(set_effect_library) (IFxEffectLibrary* library) = 0;

	// References to what was set; GR_GENERIC when nothing was.
	DEFMETHOD(get_node_library) (IAlchemy** alchemy) = 0;
	DEFMETHOD(get_secondary) (IDAComponent** object) = 0;
	DEFMETHOD(get_effect_library) (IFxEffectLibrary** library) = 0;

	// The factory of the meshes the mesh appearances show.
	DEFMETHOD(set_mesh_factory) (IFxMeshFactory* factory) = 0;
	DEFMETHOD(get_mesh_factory) (IFxMeshFactory** factory) = 0;
};

/*
 * The meshes the mesh appearances show, one per particle. The game client
 * implements both interfaces and gives its factory to the effect runtime
 * (IFxRuntime::set_mesh_factory).
 */
struct DACOM_NO_VTABLE IFxMesh : public IDAComponent
{
	DEFMETHOD(set_transform) (const Transform& transform) = 0;
	virtual const Transform& DACOM_API get_transform() = 0;
	DEFMETHOD(update) (SINGLE dt) = 0;
	DEFMETHOD(render) (ICamera* camera) = 0;

	// Lets go of the mesh's instance and its model's materials.
	DEFMETHOD(destroy) (void) = 0;

	// Not called by alchemy.
	DEFMETHOD(unknown20) (U32 value) = 0;
};

struct DACOM_NO_VTABLE IFxMeshFactory : public IDAComponent
{
	// The mesh of the model fx\misc\<name>.3db at a position. id is the
	// appearance's MeshApp_MeshId.
	DEFMETHOD(create) (U32 id, const char* name, const Vector& position, IFxMesh** mesh) = 0;
};

#endif // IALCHEMY_H
