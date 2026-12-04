#pragma once

#ifndef IMPFXNODE_H
#define IMPFXNODE_H

#include <string>

#include "AlchemyInternal.h"
#include "ALIL/ImpFxUtil.h"

/*
 * ImpFxNode.h
 *
 * The base of every node class and of every node property set
 * (ImpFxNode.cpp).
 *
 * A node class X is ImpFxNode<I> (the tree links, the transforms, the age and
 * every IFxNode method) under the interface I it implements (IFxNode,
 * IFxEmitter, IFxField or IFxAppearance), then ImpFxEmitter / ImpFxField /
 * ImpFxAppearance, then X itself; DAComponent<X> is the DACOM object. Its
 * property set is likewise X's own class derived from ImpFxNodePropertySet
 * (or the class-less set of the node, field ... level), made by
 * create_property_set when the node is created and shared by its clones.
 *
 * The plain node "FxNode" (an effect's attachment point, the roots of the
 * node tree) is ImpFxNode<IFxNode> itself.
 */

// A name and its CRC (FxCrc). The text is null until a name is set (a set
// empty name is "").
class FxName
{
public:
	void assign(const char* text)
	{
		if (text != nullptr)
		{
			value = text;
			isSet = true;
		}
		else
		{
			value.clear();
			isSet = false;
		}
		crc = FxCrc(this->text());
	}

	void clear()
	{
		assign(nullptr);
	}

	const char* text() const
	{
		return isSet ? value.c_str() : nullptr;
	}

	U32 crc = 0;

private:
	std::string value;
	bool isSet = false;
};

// The keys of the properties every node has.
#define FXKEY_NODE_CLASSNAME	0xF54EF296	// "Node_ClassName"
#define FXKEY_NODE_NAME			0xEFA8CE01	// "Node_Name"
#define FXKEY_NODE_LIFESPAN		0xF27FDE7D	// "Node_LifeSpan"
#define FXKEY_NODE_TRANSFORM	0xE13A59A1	// "Node_Transform"

/*
 * The properties every node has: its class name (the registered class, read
 * only), its name, its life span (3 seconds) and its animated transform. The
 * accessors of the property types the class does not have return
 * GR_DATA_NOT_FOUND. A class's property set derives from this one and adds its
 * own keys.
 */
class ImpFxNodePropertySet : public IFxNodePropertySet
{
public:
	BEGIN_DACOM_MAP_INBOUND(ImpFxNodePropertySet)
	DACOM_INTERFACE_ENTRY2(IID_IFxNodePropertySet, IFxNodePropertySet)
	DACOM_INTERFACE_ENTRY2(IID_IDAComponent, IFxNodePropertySet)
	END_DACOM_MAP()

	ImpFxNodePropertySet();

	// The factory's initialisation: the transform reset, the name cleared.
	virtual GENRESULT init(const DACOMDESC* descriptor);

	// IFxNodePropertySet
	GENRESULT DACOM_API set_name(const char* text) override
	{
		name.assign(text);
		return GR_OK;
	}

	GENRESULT DACOM_API get_name(const char** text) override
	{
		*text = name.text();
		return GR_OK;
	}

	GENRESULT DACOM_API get_name_crc(U32* crc) override
	{
		*crc = name.crc;
		return GR_OK;
	}

	GENRESULT DACOM_API get_transform(U32 key, IAnimatedTransform** value) override;
	GENRESULT DACOM_API get_bool(U32 key, bool* value) override { return GR_DATA_NOT_FOUND; }
	GENRESULT DACOM_API set_bool(U32 key, bool value) override { return GR_DATA_NOT_FOUND; }
	GENRESULT DACOM_API get_int(U32 key, int* value) override { return GR_DATA_NOT_FOUND; }
	GENRESULT DACOM_API set_int(U32 key, int value) override { return GR_DATA_NOT_FOUND; }
	GENRESULT DACOM_API get_float(U32 key, float* value) override;
	GENRESULT DACOM_API set_float(U32 key, float value) override;
	GENRESULT DACOM_API get_blend(U32 key, FxBlendPair* value) override { return GR_DATA_NOT_FOUND; }
	GENRESULT DACOM_API set_blend(U32 key, const FxBlendPair* value) override { return GR_DATA_NOT_FOUND; }
	GENRESULT DACOM_API get_ramp_color(U32 key, IRampColor** value) override { return GR_DATA_NOT_FOUND; }
	GENRESULT DACOM_API get_ramp_single(U32 key, IRampSingle** value) override { return GR_DATA_NOT_FOUND; }
	GENRESULT DACOM_API get_animated_single(U32 key, IAnimatedSingle** value) override { return GR_DATA_NOT_FOUND; }
	GENRESULT DACOM_API get_string(U32 key, const char** value) override;
	GENRESULT DACOM_API set_string(U32 key, const char* value) override;
	GENRESULT DACOM_API get_ramp_color_ramp(U32 key, IRampColorRamp** value) override { return GR_DATA_NOT_FOUND; }
	GENRESULT DACOM_API get_ramp_single_ramp(U32 key, IRampSingleRamp** value) override { return GR_DATA_NOT_FOUND; }
	GENRESULT DACOM_API get_animated_single_ramp(U32 key, IAnimatedSingleRamp** value) override { return GR_DATA_NOT_FOUND; }
	// The node's rows; a class reports its own rows behind them.
	GENRESULT DACOM_API enumerate(ENUMPROC callback, void* context) override;

	// The rows of a property table (ended by a row with a null name) through
	// the callback, until it returns nonzero (that is the result).
	static GENRESULT enumerate_rows(const FxPropertyRow* rows, ENUMPROC callback, void* context);

	FxName className;						// the registered class ("FxAirField" ...)
	COMPTR<IAnimatedTransform> transform;	// Node_Transform
	FxName name;							// Node_Name
	float lifeSpan = 3.0f;					// Node_LifeSpan
};

/*
 * The node: every IFxNode method, on the interface I.
 */
template <class Interface>
class ImpFxNode : public Interface
{
public:
	ImpFxNode()
	{
	}

	// The factory's initialisation: the class's property set, the class name
	// from the descriptor ("you should set DACOMDESC for create FxNode"), the
	// life span from the property set.
	virtual GENRESULT init(const DACOMDESC* descriptor);

	// age += seconds; expired beyond the life span.
	virtual void advance(float seconds);

	// A new property set of the node's class into propertySet / propertyImp.
	virtual void create_property_set();

	// Takes over another node's property set (shared) and its life span: a
	// clone's start.
	void copy_property_set(const ImpFxNode& other)
	{
		lifeSpan = other.propertyImp->lifeSpan;
		propertySet = other.propertySet;
		propertyImp = other.propertyImp;
	}

	// IFxNode
	// A plain node of the same property set; the node classes override it.
	GENRESULT DACOM_API clone(IFxNode** copy) override;
	GENRESULT DACOM_API update_transform(float seconds, const Transform* parentTransform) override;
	GENRESULT DACOM_API update(float seconds) override
	{
		advance(seconds);
		return GR_OK;
	}
	GENRESULT DACOM_API draw() override { return GR_OK; }
	bool DACOM_API is_detached() override { return (flags & FXNODE_DETACHED) != 0; }
	GENRESULT DACOM_API get_flags(U32* value) override
	{
		*value = flags;
		return GR_OK;
	}
	GENRESULT DACOM_API set_flags(U32 value) override
	{
		flags = value;
		return GR_OK;
	}
	IFxNode* DACOM_API get_parent() override { return parent; }
	IFxNode* DACOM_API get_first_child() override { return firstChild; }
	IFxNode* DACOM_API get_previous_sibling() override { return previousSibling; }
	IFxNode* DACOM_API get_next_sibling() override { return nextSibling; }
	int DACOM_API get_class_id() override { return 400; }
	GENRESULT DACOM_API set_transform(int selector, const Transform* transform) override;
	GENRESULT DACOM_API get_transform(int selector, const Transform** transform) override;
	GENRESULT DACOM_API get_relative_transform(IFxNode* reference, Transform* out) override;
	GENRESULT DACOM_API set_parent(IFxNode* node) override
	{
		parent = node;
		return GR_OK;
	}
	GENRESULT DACOM_API set_first_child(IFxNode* node) override
	{
		firstChild = node;
		return GR_OK;
	}
	GENRESULT DACOM_API set_previous_sibling(IFxNode* node) override
	{
		previousSibling = node;
		return GR_OK;
	}
	GENRESULT DACOM_API set_next_sibling(IFxNode* node) override
	{
		nextSibling = node;
		return GR_OK;
	}
	GENRESULT DACOM_API get_parameter(float* value) override
	{
		*value = parameter;
		return GR_OK;
	}
	GENRESULT DACOM_API set_parameter(float value) override
	{
		parameter = value;
		return GR_OK;
	}
	GENRESULT DACOM_API get_age(float* seconds) override
	{
		*seconds = age;
		return GR_OK;
	}
	GENRESULT DACOM_API set_age(float seconds) override
	{
		age = seconds;
		return GR_OK;
	}
	GENRESULT DACOM_API get_life_span(float* seconds) override
	{
		*seconds = lifeSpan;
		return GR_OK;
	}
	GENRESULT DACOM_API set_life_span(float seconds) override
	{
		lifeSpan = seconds;
		return GR_OK;
	}
	const char* class_name() override { return propertyImp->className.text(); }
	GENRESULT DACOM_API get_name_crc(U32* crc) override { return propertySet->get_name_crc(crc); }
	GENRESULT DACOM_API get_name(const char** text) override { return propertySet->get_name(text); }
	GENRESULT DACOM_API set_name(const char* text) override { return propertySet->set_name(text); }
	GENRESULT DACOM_API get_property_set(IFxNodePropertySet** properties) override
	{
		*properties = propertySet;
		propertySet->AddRef();
		return GR_OK;
	}
	GENRESULT DACOM_API get_intensity(float* value) override
	{
		*value = intensity;
		return GR_OK;
	}
	GENRESULT DACOM_API set_intensity(float value) override
	{
		intensity = value;
		return GR_OK;
	}
	GENRESULT DACOM_API get_bounding_sphere(FxSphere* sphere) override { return GR_NOT_IMPLEMENTED; }
	GENRESULT DACOM_API is_appearance(U8* value) override
	{
		*value = kindAppearance;
		return GR_OK;
	}
	GENRESULT DACOM_API is_emitter(U8* value) override
	{
		*value = kindEmitter;
		return GR_OK;
	}
	GENRESULT DACOM_API is_field(U8* value) override
	{
		*value = kindField;
		return GR_OK;
	}

	U32 flags = 0;							// FxNodeFlags
	IFxNode* parent = nullptr;				// the tree links
	IFxNode* firstChild = nullptr;
	IFxNode* previousSibling = nullptr;
	IFxNode* nextSibling = nullptr;
	Transform local;						// FXTRANSFORM_LOCAL (identity)
	Transform world;						// FXTRANSFORM_WORLD (identity)
	COMPTR<IFxNodePropertySet> propertySet;
	ImpFxNodePropertySet* propertyImp = nullptr;	// the same object
	float age = 0.0f;
	float lifeSpan = 100.0f;				// the property set's Node_LifeSpan once created
	float parameter = 0.0f;
	float intensity = 1.0f;
	U8 kindAppearance = 0;					// set by ImpFxAppearance
	U8 kindEmitter = 0;						// set by ImpFxEmitter
	U8 kindField = 0;						// set by ImpFxField
};

// The members are defined in ImpFxNode.cpp for the four node interfaces.
extern template class ImpFxNode<IFxNode>;
extern template class ImpFxNode<IFxEmitter>;
extern template class ImpFxNode<IFxField>;
extern template class ImpFxNode<IFxAppearance>;

/*
 * The plain node "FxNode": the attachment point of an effect and the roots of
 * the node tree.
 */
class FxNode : public ImpFxNode<IFxNode>
{
public:
	BEGIN_DACOM_MAP_INBOUND(FxNode)
	DACOM_INTERFACE_ENTRY2(IID_IFxNode, IFxNode)
	DACOM_INTERFACE_ENTRY2(IID_IDAComponent, IFxNode)
	END_DACOM_MAP()
};

#endif // IMPFXNODE_H
