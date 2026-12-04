#include <cfloat>

#include "ALIL/ImpFxNode.h"
#include "ALIL/ImpFxCurves.h"

/*
 * ImpFxNode.cpp
 *
 * The node property set every class's set derives from, the members of the
 * node base ImpFxNode<I> for the four node interfaces, and the two class-less
 * components "FxNode" and "FxNodePropertySet" (ImpFxNode.h).
 */

/*
 * The class-less property set: the node's properties only. It is what a plain
 * node (and every node class that has no set of its own) is made with; it
 * answers the base's DACOM map.
 */
class FxNodePropertySet : public ImpFxNodePropertySet
{
};

//--------------------------------------------------------------------------//
// ImpFxNodePropertySet
//--------------------------------------------------------------------------//

static const FxPropertyRow nodePropertyRows[] =
{
	{ "Node_ClassName",	FXKEY_NODE_CLASSNAME,	FXPROP_STRING,		0.0f, 0.0f },
	{ "Node_Name",		FXKEY_NODE_NAME,		FXPROP_STRING,		0.0f, 0.0f },
	{ "Node_LifeSpan",	FXKEY_NODE_LIFESPAN,	FXPROP_FLOAT,		0.0f, FLT_MAX },
	{ "Node_Transform",	FXKEY_NODE_TRANSFORM,	FXPROP_TRANSFORM,	0.0f, 0.0f },
	{ nullptr,			0,						0,					0.0f, 1.0f }
};

ImpFxNodePropertySet::ImpFxNodePropertySet()
{
	IAnimatedTransform* created = NewAnimatedTransform();
	transform = created;
	created->Release();
	transform->reset();
	name.clear();
}

GENRESULT ImpFxNodePropertySet::init(const DACOMDESC* descriptor)
{
	transform->reset();
	name.clear();
	return GR_OK;
}

// The rows end at the first row without a key.
GENRESULT ImpFxNodePropertySet::enumerate_rows(const FxPropertyRow* rows, ENUMPROC callback, void* context)
{
	for (const FxPropertyRow* row = rows; row->key != 0; row++)
	{
		const int result = callback(row, context);
		if (result != 0)
		{
			return static_cast<GENRESULT>(result);
		}
	}
	return GR_OK;
}

GENRESULT ImpFxNodePropertySet::enumerate(ENUMPROC callback, void* context)
{
	return enumerate_rows(nodePropertyRows, callback, context);
}

GENRESULT ImpFxNodePropertySet::get_string(U32 key, const char** value)
{
	if (key == FXKEY_NODE_NAME)
	{
		*value = name.text();
		return GR_OK;
	}
	if (key == FXKEY_NODE_CLASSNAME)
	{
		*value = className.text();
		return GR_OK;
	}
	return GR_DATA_NOT_FOUND;
}

GENRESULT ImpFxNodePropertySet::set_string(U32 key, const char* value)
{
	if (key == FXKEY_NODE_NAME)
	{
		name.assign(value);
		return GR_OK;
	}
	if (key == FXKEY_NODE_CLASSNAME)
	{
		GENERAL_WARNING("You can't set class name!!\n");
		return GR_GENERIC;
	}
	return GR_DATA_NOT_FOUND;
}

GENRESULT ImpFxNodePropertySet::get_float(U32 key, float* value)
{
	if (key == FXKEY_NODE_LIFESPAN)
	{
		*value = lifeSpan;
		return GR_OK;
	}
	return GR_DATA_NOT_FOUND;
}

GENRESULT ImpFxNodePropertySet::set_float(U32 key, float value)
{
	if (key == FXKEY_NODE_LIFESPAN)
	{
		lifeSpan = value;
		return GR_OK;
	}
	return GR_DATA_NOT_FOUND;
}

GENRESULT ImpFxNodePropertySet::get_transform(U32 key, IAnimatedTransform** value)
{
	if (key == FXKEY_NODE_TRANSFORM)
	{
		*value = transform;
		(*value)->AddRef();
		return GR_OK;
	}
	return GR_DATA_NOT_FOUND;
}

//--------------------------------------------------------------------------//
// ImpFxNode
//--------------------------------------------------------------------------//

template <class Interface>
GENRESULT ImpFxNode<Interface>::init(const DACOMDESC* descriptor)
{
	create_property_set();
	if (descriptor == nullptr)
	{
		GENERAL_WARNING("you should set DACOMDESC for create FxNode\n");
	}
	else
	{
		propertyImp->className.assign(descriptor->interface_name);
	}
	lifeSpan = propertyImp->lifeSpan;
	return GR_OK;
}

template <class Interface>
void ImpFxNode<Interface>::advance(float seconds)
{
	age += seconds;
	if (age > lifeSpan)
	{
		flags |= FXNODE_EXPIRED;
	}
}

template <class Interface>
void ImpFxNode<Interface>::create_property_set()
{
	DAComponent<FxNodePropertySet>* set = new DAComponent<FxNodePropertySet>;
	propertySet = set;
	set->Release();
	propertyImp = set;
}

template <class Interface>
GENRESULT ImpFxNode<Interface>::clone(IFxNode** copy)
{
	DAComponent<FxNode>* node = new DAComponent<FxNode>;
	node->lifeSpan = propertyImp->lifeSpan;
	node->propertySet = propertySet;
	node->propertyImp = propertyImp;
	*copy = node;
	return GR_OK;
}

/*
 * The world transform from the parent's: a transform set from outside
 * (FXNODE_WORLD_SET) holds for this one update; otherwise the local transform
 * (set from outside, or sampled from Node_Transform at the parameter and age)
 * under the parent. A node whose transform was set from outside and that has
 * an animated Node_Transform gets the animation on top.
 */
template <class Interface>
GENRESULT ImpFxNode<Interface>::update_transform(float seconds, const Transform* parentTransform)
{
	if ((flags & FXNODE_WORLD_SET) != 0)
	{
		flags &= ~FXNODE_WORLD_SET;
		return GR_OK;
	}

	const bool animated = (flags & FXNODE_STATIC_TRANSFORM) == 0 && !propertyImp->transform->is_identity();

	if ((flags & FXNODE_LOCAL_SET) != 0)
	{
		if (!animated)
		{
			world = *parentTransform * local;
		}
		else
		{
			Transform animation;
			propertyImp->transform->sample(parameter, age, &animation);
			world = *parentTransform * local;
			world = world * animation;
		}
	}
	else
	{
		if (!animated)
		{
			local.set_identity();
			world = *parentTransform;
		}
		else
		{
			propertyImp->transform->sample(parameter, age, &local);
			world = *parentTransform * local;
		}
	}
	return GR_OK;
}

template <class Interface>
GENRESULT ImpFxNode<Interface>::set_transform(int selector, const Transform* transform)
{
	switch (selector)
	{
	case FXTRANSFORM_WORLD:
		world = *transform;
		flags |= FXNODE_WORLD_SET;
		return GR_OK;

	case FXTRANSFORM_LOCAL:
		local = *transform;
		flags |= FXNODE_LOCAL_SET;
		return GR_OK;
	}
	return GR_INVALID_PARMS;
}

template <class Interface>
GENRESULT ImpFxNode<Interface>::get_transform(int selector, const Transform** transform)
{
	switch (selector)
	{
	case FXTRANSFORM_WORLD:
		*transform = &world;
		return GR_OK;

	case FXTRANSFORM_LOCAL:
		*transform = &local;
		return GR_OK;
	}
	return GR_INVALID_PARMS;
}

template <class Interface>
GENRESULT ImpFxNode<Interface>::get_relative_transform(IFxNode* reference, Transform* out)
{
	const Transform* referenceWorld;
	reference->get_transform(FXTRANSFORM_WORLD, &referenceWorld);

	SINGLE w;
	const Transform inverse = referenceWorld->get_general_inverse(w);
	*out = inverse.multiply(world);
	return GR_OK;
}

template class ImpFxNode<IFxNode>;
template class ImpFxNode<IFxEmitter>;
template class ImpFxNode<IFxField>;
template class ImpFxNode<IFxAppearance>;

//--------------------------------------------------------------------------//
// Class registration
//--------------------------------------------------------------------------//

void RegisterFxNode()
{
	FxRegisterClass<FxNode>("FxNode");
}

void RegisterFxNodePropertySet()
{
	FxRegisterClass<FxNodePropertySet>("FxNodePropertySet");
}
