#include <string>

#include "FxNodeLibrary.h"
#include "FxFileUtil.h"
#include "ALIL/ImpFxNode.h"
#include "ALIL/ImpFxEmitter.h"
#include "ALIL/ImpFxAppearance.h"
#include "ALIL/ImpFxCurves.h"

/*
 * FxNodeLibrary.cpp
 *
 * The node library (FxNodeLibrary.h): its nodes, the reading and writing of
 * its section of an .ale file, and the "FxNodeLibrary" component.
 */

#define FX_NODE_LIBRARY_SECTION	"AlchemyNodeLibrary"
#define FX_VERSION_1_0			1.0f
#define FX_VERSION_1_1			1.1f

// Two property keys that were renamed after files were written (read from
// every version): the old key, the key it stands for.
static const U32 s_renamedKeys[][2] =
{
	{ 0xEE1429BA, FXKEY_EMITTER_LODCURVE },
	{ 0xF0382D6B, FXKEY_BASICAPP_LODCURVE }
};

// The types a 1.0 file stores where 1.1 has the ramps of curves.
static const U32 s_rampedTypes10[][2] =
{
	{ FXPROP_RAMP_SINGLE, FXPROP_RAMP_SINGLE_RAMP },
	{ FXPROP_RAMP_COLOR, FXPROP_RAMP_COLOR_RAMP },
	{ FXPROP_ANIMATED_SINGLE, FXPROP_ANIMATED_SINGLE_RAMP }
};

//--------------------------------------------------------------------------//
// Writing the curves
//--------------------------------------------------------------------------//

static void WriteRampSingle(FxFileUtil& file, IRampSingle* curve)
{
	U8 easing = static_cast<U8>(curve->get_easing());
	U8 count = static_cast<U8>(curve->get_key_count());
	file.write(&easing, 1);
	file.write(&count, 1);
	for (U8 i = 0; i < count; i++)
	{
		float time;
		float value;
		curve->get_key_time(i, &time);
		curve->get_key_value(i, &value);
		file.write(&time, 4);
		file.write(&value, 4);
	}
}

static void WriteRampColor(FxFileUtil& file, IRampColor* curve)
{
	U8 easing = static_cast<U8>(curve->get_easing());
	U8 count = static_cast<U8>(curve->get_key_count());
	file.write(&easing, 1);
	file.write(&count, 1);
	for (U8 i = 0; i < count; i++)
	{
		float time;
		float rgb[3];
		curve->get_key_time(i, &time);
		curve->get_key_color(i, rgb);
		file.write(&time, 4);
		file.write(rgb, 12);
	}
}

static void WriteAnimatedSingle(FxFileUtil& file, IAnimatedSingle* curve)
{
	float defaultValue;
	U32 extrapolation;
	curve->get_default_value(&defaultValue);
	U16 count = static_cast<U16>(curve->get_key_count());
	curve->get_extrapolation(&extrapolation);
	U16 loopType = static_cast<U16>(extrapolation);
	file.write(&defaultValue, 4);
	file.write(&loopType, 2);
	file.write(&count, 2);
	for (U16 i = 0; i < count; i++)
	{
		float time;
		FxAnimatedKey key = {};
		curve->get_key_time(i, &time);
		curve->get_key(i, &key);
		file.write(&time, 4);
		file.write(&key, 12);
	}
}

// A ramp of curves: the easing, the key count, then per key the parameter
// and the curve.
template <class Ramp, class Curve>
static void WriteCurveRamp(FxFileUtil& file, Ramp* ramp, void (*writeCurve)(FxFileUtil&, Curve*))
{
	U8 easing = static_cast<U8>(ramp->get_easing());
	U8 count = static_cast<U8>(ramp->get_key_count());
	file.write(&easing, 1);
	file.write(&count, 1);
	for (U8 i = 0; i < count; i++)
	{
		float parameter;
		COMPTR<Curve> curve;
		ramp->get_key_parameter(i, &parameter);
		ramp->get_key_curve(i, curve);
		file.write(&parameter, 4);
		writeCurve(file, curve);
	}
}

// The order of the transform's three parts, the flags (bit 7: the channels
// follow; not when every channel only has its default value), the nine
// channels.
static void WriteTransform(FxFileUtil& file, IAnimatedTransform* transform)
{
	int order[3];
	transform->get_order(&order[0], &order[1], &order[2]);

	S8 header[4];
	for (int i = 0; i < 3; i++)
	{
		header[i] = static_cast<S8>(order[i]);
	}

	U32 mask;
	transform->update_constant_mask();
	transform->get_constant_mask(&mask);
	header[3] = (mask == 0x1FF) ? 0 : static_cast<S8>(0x80);
	file.write(header, 4);

	if (mask != 0x1FF)
	{
		for (int channel = 0; channel < 9; channel++)
		{
			COMPTR<IAnimatedSingleRamp> ramp;
			transform->get_channel(channel, ramp);
			WriteCurveRamp(file, ramp.ptr, WriteAnimatedSingle);
		}
	}
}

//--------------------------------------------------------------------------//
// Reading the curves
//--------------------------------------------------------------------------//
//
// The readers return a negative value when the file ends early (-6) or there
// is nothing to read into (-1), else 0. Without a curve nothing is read.
//

static int ReadRampSingle(FxFileUtil& file, IRampSingle* curve)
{
	if (curve == nullptr)
	{
		return -1;
	}

	curve->clear();
	U8 easing;
	U8 count;
	if (file.read(&easing, 1) < 0)
	{
		return -6;
	}
	curve->set_easing(easing);
	if (file.read(&count, 1) < 0)
	{
		return -6;
	}
	for (U8 i = 0; i < count; i++)
	{
		float time;
		float value;
		if (file.read(&time, 4) < 0 || file.read(&value, 4) < 0)
		{
			return -6;
		}
		curve->add_key(time, &value);
	}
	return 0;
}

static int ReadRampColor(FxFileUtil& file, IRampColor* curve)
{
	if (curve == nullptr)
	{
		return -1;
	}

	curve->clear();
	U8 easing;
	U8 count;
	if (file.read(&easing, 1) < 0)
	{
		return -6;
	}
	curve->set_easing(easing);
	if (file.read(&count, 1) < 0)
	{
		return -6;
	}
	for (U8 i = 0; i < count; i++)
	{
		float time;
		float rgb[3];
		if (file.read(&time, 4) < 0 || file.read(rgb, 12) < 0)
		{
			return -6;
		}
		curve->add_key(time, rgb);
	}
	return 0;
}

// -1 as well when the extrapolation is not taken.
static int ReadAnimatedSingle(FxFileUtil& file, IAnimatedSingle* curve)
{
	if (curve == nullptr)
	{
		return -1;
	}

	curve->clear();
	float defaultValue;
	U16 extrapolation;
	U16 count;
	if (file.read(&defaultValue, 4) < 0 || file.read(&extrapolation, 2) < 0 || file.read(&count, 2) < 0)
	{
		return -6;
	}
	curve->set_default_value(defaultValue);
	for (U16 i = 0; i < count; i++)
	{
		float time;
		FxAnimatedKey key = {};
		if (file.read(&time, 4) < 0 || file.read(&key, 12) < 0)
		{
			return -6;
		}
		curve->add_key(time, &key);
	}

	if (curve->set_extrapolation(extrapolation) != GR_OK && extrapolation != 0)
	{
		GENERAL_WARNING("Failed to set non-zero loop type for animated single on load.\n");
		return -1;
	}
	return 0;
}

// A ramp of curves: (1.0) one curve at parameter 0; (1.1) the easing, the key
// count, then per key the parameter and the curve. The curves are new ones
// (makeCurve) handed to the ramp.
template <class Ramp, class Curve>
static int ReadCurveRamp(FxFileUtil& file, Ramp* ramp, float version, Curve* (*makeCurve)(), int (*readCurve)(FxFileUtil&, Curve*))
{
	if (ramp == nullptr)
	{
		return -1;
	}

	ramp->clear();
	if (version == FX_VERSION_1_0)
	{
		COMPTR<Curve> curve;
		curve.ptr = makeCurve();
		int result = readCurve(file, curve);
		if (result < 0)
		{
			return -6;
		}
		ramp->add_key(0.0f, curve);
		return result;
	}

	if (version == FX_VERSION_1_1)
	{
		U8 easing;
		U8 count;
		if (file.read(&easing, 1) < 0)
		{
			return -6;
		}
		ramp->set_easing(easing);
		if (file.read(&count, 1) < 0)
		{
			return -6;
		}
		for (U8 i = 0; i < count; i++)
		{
			COMPTR<Curve> curve;
			curve.ptr = makeCurve();
			float parameter;
			if (file.read(&parameter, 4) < 0 || readCurve(file, curve) < 0)
			{
				return -6;
			}
			ramp->add_key(parameter, curve);
		}
		return 0;
	}

	GENERAL_ERROR("Unknown version");
	return -1;
}

static int ReadTransform(FxFileUtil& file, IAnimatedTransform* transform, float version)
{
	if (transform == nullptr)
	{
		return -1;
	}

	S8 header[4];
	if (file.read(header, 4) < 0)
	{
		return -6;
	}
	transform->set_order(header[0], header[1], header[2]);

	if (header[3] & 0x80)
	{
		for (int channel = 0; channel < 9; channel++)
		{
			COMPTR<IAnimatedSingleRamp> ramp;
			transform->get_channel(channel, ramp);
			if (ReadCurveRamp(file, ramp.ptr, version, NewAnimatedSingle, ReadAnimatedSingle) < 0)
			{
				return -6;
			}
		}
		transform->update_constant_mask();
	}
	return 0;
}

//--------------------------------------------------------------------------//
// The properties of a node
//--------------------------------------------------------------------------//

struct FxPropertyWriter
{
	FxFileUtil* file;
	IFxNodePropertySet* properties;
};

// IFxNodePropertySet::enumerate: one property row of the node (every row but
// the class name, which leads the node).
static int __cdecl WriteProperty(const FxPropertyRow* row, void* context)
{
	if (row->key == FXKEY_NODE_CLASSNAME)
	{
		return 0;
	}

	FxPropertyWriter* writer = static_cast<FxPropertyWriter*>(context);
	FxFileUtil& file = *writer->file;
	IFxNodePropertySet* properties = writer->properties;

	U16 type = static_cast<U16>(row->type);
	if (row->type == FXPROP_BOOL)
	{
		bool value;
		properties->get_bool(row->key, &value);
		if (value)
		{
			type |= 0x8000;
		}
	}
	file.write(&type, 2);
	file.write(&row->key, 4);

	switch (row->type)
	{
	case FXPROP_BOOL:
		break;

	case FXPROP_INT:
	{
		int value;
		properties->get_int(row->key, &value);
		file.write(&value, 4);
		break;
	}

	case FXPROP_FLOAT:
	{
		float value;
		properties->get_float(row->key, &value);
		file.write(&value, 4);
		break;
	}

	case FXPROP_RAMP_SINGLE:
	{
		COMPTR<IRampSingle> curve;
		properties->get_ramp_single(row->key, curve);
		WriteRampSingle(file, curve);
		break;
	}

	case FXPROP_RAMP_COLOR:
	{
		COMPTR<IRampColor> curve;
		properties->get_ramp_color(row->key, curve);
		WriteRampColor(file, curve);
		break;
	}

	case FXPROP_ANIMATED_SINGLE:
	{
		COMPTR<IAnimatedSingle> curve;
		properties->get_animated_single(row->key, curve);
		WriteAnimatedSingle(file, curve);
		break;
	}

	case FXPROP_STRING:
	{
		const char* text;
		properties->get_string(row->key, &text);
		file.write_string(text);
		break;
	}

	case FXPROP_RAMP_SINGLE_RAMP:
	{
		COMPTR<IRampSingleRamp> ramp;
		properties->get_ramp_single_ramp(row->key, ramp);
		WriteCurveRamp(file, ramp.ptr, WriteRampSingle);
		break;
	}

	case FXPROP_RAMP_COLOR_RAMP:
	{
		COMPTR<IRampColorRamp> ramp;
		properties->get_ramp_color_ramp(row->key, ramp);
		WriteCurveRamp(file, ramp.ptr, WriteRampColor);
		break;
	}

	case FXPROP_ANIMATED_SINGLE_RAMP:
	{
		COMPTR<IAnimatedSingleRamp> ramp;
		properties->get_animated_single_ramp(row->key, ramp);
		WriteCurveRamp(file, ramp.ptr, WriteAnimatedSingle);
		break;
	}

	case FXPROP_BLEND:
	{
		FxBlendPair blend;
		properties->get_blend(row->key, &blend);
		file.write(&blend, 8);
		break;
	}

	case FXPROP_TRANSFORM:
	{
		COMPTR<IAnimatedTransform> transform;
		properties->get_transform(row->key, transform);
		WriteTransform(file, transform);
		break;
	}

	default:
		GENERAL_ERROR("Unknown type of property");
		break;
	}
	return 0;
}

// One property of a node into its property set (type: bit 15 holds a bool's
// value). A curve, ramp or transform the node does not have is read into one
// that is thrown away.
static void ReadProperty(FxFileUtil& file, IFxNodePropertySet* properties, U32 key, U16 type, float version)
{
	switch (type & 0x7FFF)
	{
	case FXPROP_BOOL:
		properties->set_bool(key, (type & 0x8000) != 0);
		break;

	case FXPROP_RAMP_SINGLE:
	{
		COMPTR<IRampSingle> curve;
		if (properties->get_ramp_single(key, curve) < 0)
		{
			curve.ptr = NewRampSingle();
		}
		ReadRampSingle(file, curve);
		break;
	}

	case FXPROP_RAMP_COLOR:
	{
		COMPTR<IRampColor> curve;
		if (properties->get_ramp_color(key, curve) < 0)
		{
			curve.ptr = NewRampColor();
		}
		ReadRampColor(file, curve);
		break;
	}

	case FXPROP_ANIMATED_SINGLE:
	{
		COMPTR<IAnimatedSingle> curve;
		if (properties->get_animated_single(key, curve) < 0)
		{
			curve.ptr = NewAnimatedSingle();
		}
		ReadAnimatedSingle(file, curve);
		break;
	}

	case FXPROP_STRING:
	{
		char text[256];
		if (file.read_string(text, sizeof(text)) >= 0)
		{
			properties->set_string(key, text);
		}
		break;
	}

	case FXPROP_RAMP_SINGLE_RAMP:
	{
		COMPTR<IRampSingleRamp> ramp;
		if (properties->get_ramp_single_ramp(key, ramp) < 0)
		{
			DACOMDESC desc("FxRampSingleRamp");
			DACOM_Acquire()->CreateInstance(&desc, ramp);
		}
		if (ReadCurveRamp(file, ramp.ptr, version, NewRampSingle, ReadRampSingle) >= 0)
		{
			// A curve without keys is the constant 0.
			for (int k = 0; k < ramp->get_key_count(); k++)
			{
				COMPTR<IRampSingle> curve;
				ramp->get_key_curve(k, curve);
				if (curve->get_key_count() == 0)
				{
					const float zero = 0.0f;
					curve->add_key(0.0f, &zero);
				}
			}
		}
		break;
	}

	case FXPROP_RAMP_COLOR_RAMP:
	{
		COMPTR<IRampColorRamp> ramp;
		if (properties->get_ramp_color_ramp(key, ramp) < 0)
		{
			DACOMDESC desc("FxRampColorRamp");
			DACOM_Acquire()->CreateInstance(&desc, ramp);
		}
		if (ReadCurveRamp(file, ramp.ptr, version, NewRampColor, ReadRampColor) >= 0)
		{
			// A curve without keys is a constant grey.
			for (int k = 0; k < ramp->get_key_count(); k++)
			{
				COMPTR<IRampColor> curve;
				ramp->get_key_curve(k, curve);
				if (curve->get_key_count() == 0)
				{
					const float grey[3] = { 0.8f, 0.8f, 0.8f };
					curve->add_key(0.0f, grey);
				}
			}
		}
		break;
	}

	case FXPROP_ANIMATED_SINGLE_RAMP:
	{
		COMPTR<IAnimatedSingleRamp> ramp;
		if (properties->get_animated_single_ramp(key, ramp) < 0)
		{
			DACOMDESC desc("FxAnimatedSingleRamp");
			DACOM_Acquire()->CreateInstance(&desc, ramp);
		}
		ReadCurveRamp(file, ramp.ptr, version, NewAnimatedSingle, ReadAnimatedSingle);
		break;
	}

	case FXPROP_BLEND:
	{
		FxBlendPair blend;
		if (file.read(&blend, 8) >= 0)
		{
			properties->set_blend(key, &blend);
		}
		break;
	}

	case FXPROP_INT:
	{
		int value;
		if (file.read(&value, 4) >= 0)
		{
			properties->set_int(key, value);
		}
		break;
	}

	case FXPROP_FLOAT:
	{
		float value;
		if (file.read(&value, 4) >= 0)
		{
			properties->set_float(key, value);
		}
		break;
	}

	case FXPROP_TRANSFORM:
	{
		COMPTR<IAnimatedTransform> transform;
		if (properties->get_transform(key, transform) < 0)
		{
			DACOMDESC desc("FxAnimatedTransform");
			DACOM_Acquire()->CreateInstance(&desc, transform);
		}
		ReadTransform(file, transform, version);
		break;
	}

	default:
		GENERAL_ERROR("Unknown type of property");
		break;
	}
}

// The properties of a node, up to the type 0 that ends them.
static void ReadProperties(FxFileUtil& file, IFxNodePropertySet* properties, float version)
{
	U16 type;
	while (file.read(&type, 2) >= 0 && type != 0)
	{
		U32 key;
		if (file.read(&key, 4) < 0)
		{
			break;
		}
		for (const auto& renamed : s_renamedKeys)
		{
			if (key == renamed[0])
			{
				key = renamed[1];
				break;
			}
		}

		if (version == FX_VERSION_1_0)
		{
			for (const auto& ramped : s_rampedTypes10)
			{
				if (type == ramped[0])
				{
					type = static_cast<U16>(ramped[1]);
					break;
				}
			}
		}
		ReadProperty(file, properties, key, type, version);
	}
}

//--------------------------------------------------------------------------//
// FxNodeLibraryImp
//--------------------------------------------------------------------------//

template <class Interface>
void FxNodeLibraryImp<Interface>::append(IFxNode* node)
{
	node->set_next_sibling(nullptr);
	if (last != nullptr)
	{
		last->set_next_sibling(node);
		node->set_previous_sibling(last);
	}
	else
	{
		node->set_previous_sibling(nullptr);
		first = node;
	}
	last = node;
}

template <class Interface>
void FxNodeLibraryImp<Interface>::unlink(IFxNode* node)
{
	IFxNode* previous = node->get_previous_sibling();
	IFxNode* next = node->get_next_sibling();
	if (previous != nullptr)
	{
		previous->set_next_sibling(next);
	}
	else
	{
		first = next;
	}
	if (next != nullptr)
	{
		next->set_previous_sibling(previous);
	}
	else
	{
		last = previous;
	}
	node->set_previous_sibling(nullptr);
	node->set_next_sibling(nullptr);
}

template <class Interface>
GENRESULT FxNodeLibraryImp<Interface>::clear_nodes()
{
	while (first != nullptr)
	{
		IFxNode* node = first;
		first = node->get_next_sibling();
		node->set_next_sibling(nullptr);
		node->set_previous_sibling(nullptr);
	}
	last = nullptr;
	nodes.clear();
	return GR_OK;
}

template <class Interface>
GENRESULT FxNodeLibraryImp<Interface>::add(const char* name, IFxNode* node, U32* hash)
{
	U32 key = name_hash(name);

	COMPTR<IFxNode> existing;
	get_node(key, existing);
	if (existing != nullptr)
	{
		const char* existingName;
		existing->get_name(&existingName);
		if (strcmp(existingName, name) != 0)
		{
			GENERAL_ERROR("Different name generates same Hash value!!\n");
		}
		return GR_OK;
	}

	node->set_name(name);
	if (hash != nullptr)
	{
		*hash = key;
	}
	if (!nodes.emplace(key, node).second)
	{
		return GR_GENERIC;
	}
	append(node);
	return GR_OK;
}

template <class Interface>
GENRESULT FxNodeLibraryImp<Interface>::remove(U32 hash)
{
	// As shipped: a node whose hash is 0 is not removed. (The shipped code
	// tests only the key of what the search returned, which for an unknown
	// hash is the map's head.)
	FxNodeMap::iterator it = nodes.find(hash);
	if (it == nodes.end() || it->first == 0)
	{
		return GR_GENERIC;
	}
	unlink(it->second);
	nodes.erase(it);
	return GR_OK;
}

template <class Interface>
GENRESULT FxNodeLibraryImp<Interface>::visit(IFxNodeLibrary::NODEPROC visitor, void* context)
{
	for (IFxNode* node = first; node != nullptr; node = node->get_next_sibling())
	{
		if (visitor(node, context) != 0)
		{
			break;
		}
	}
	return GR_OK;
}

template <class Interface>
GENRESULT FxNodeLibraryImp<Interface>::make_unique_name(const char* name, const char** unique)
{
	static char buffer[256];
	*unique = FxMakeUniqueName(name, buffer, [this](U32 hash) { return nodes.find(hash) != nodes.end(); });
	return GR_OK;
}

template <class Interface>
GENRESULT FxNodeLibraryImp<Interface>::create_node(U32 hash, IFxNode** node)
{
	FxNodeMap::iterator it = nodes.find(hash);
	if (it == nodes.end())
	{
		return GR_DATA_NOT_FOUND;
	}
	return it->second->clone(node);
}

template <class Interface>
GENRESULT FxNodeLibraryImp<Interface>::get_node(U32 hash, IFxNode** node)
{
	FxNodeMap::iterator it = nodes.find(hash);
	if (it == nodes.end())
	{
		return GR_DATA_NOT_FOUND;
	}
	*node = it->second;
	(*node)->AddRef();
	return GR_OK;
}

template <class Interface>
GENRESULT FxNodeLibraryImp<Interface>::write(IFileSystem* fileSystem)
{
	fileSystem->CreateDirectory(FX_NODE_LIBRARY_SECTION, nullptr);
	fileSystem->SetCurrentDirectory(FX_NODE_LIBRARY_SECTION);

	FxFileUtil file(fileSystem, FX_NODE_LIBRARY_SECTION, true);
	float version = FX_VERSION_1_1;
	int count = static_cast<int>(nodes.size());
	file.write(&version, 4);
	file.write(&count, 4);

	for (IFxNode* node = first; node != nullptr; node = node->get_next_sibling())
	{
		COMPTR<IFxNodePropertySet> properties;
		node->get_property_set(properties);

		const char* className;
		properties->get_string(FXKEY_NODE_CLASSNAME, &className);
		file.write_string(className);

		FxPropertyWriter writer = { &file, properties };
		properties->enumerate(WriteProperty, &writer);

		U16 end = 0;
		file.write(&end, 2);
	}

	fileSystem->SetCurrentDirectory("..");
	return GR_OK;
}

template <class Interface>
GENRESULT FxNodeLibraryImp<Interface>::read(IFileSystem* fileSystem)
{
	if (!fileSystem->SetCurrentDirectory(FX_NODE_LIBRARY_SECTION))
	{
		return GR_FILE_ERROR;
	}

	FxFileUtil file(fileSystem, FX_NODE_LIBRARY_SECTION, false);
	float version;
	int count;
	if (file.read(&version, 4) < 0 || file.read(&count, 4) < 0)
	{
		fileSystem->SetCurrentDirectory("..");
		return GR_FILE_ERROR;
	}

	GENRESULT result = GR_OK;
	for (int i = 0; i < count; i++)
	{
		char className[256];
		result = static_cast<GENRESULT>(file.read_string(className, sizeof(className)));
		if (result < 0)
		{
			break;
		}
		// The class's name in the files of an early editor.
		if (strcmp(className, "FxColideField") == 0)
		{
			strcpy(className, "FxCollideField");
		}

		DACOMDESC desc(className);
		COMPTR<IDAComponent> component;
		COMPTR<IFxNode> node;
		result = DACOM_Acquire()->CreateInstance(&desc, component);
		if (result < 0)
		{
			std::string message = "Unable to create instance of node \"";
			message += className;
			message += "\". Aborting node library load.\n";
			GENERAL_ERROR(message.c_str());
			break;
		}
		result = component->QueryInterface(IID_IFxNode, node);
		if (result < 0)
		{
			std::string message = "DACOM class \"";
			message += className;
			message += "\" does not implement IFxNode. Aborting node library load.\n";
			GENERAL_ERROR(message.c_str());
			break;
		}

		COMPTR<IFxNodePropertySet> properties;
		node->get_property_set(properties);
		ReadProperties(file, properties, version);

		const char* name;
		properties->get_string(FXKEY_NODE_NAME, &name);
		if (name == nullptr || *name == 0)
		{
			GENERAL_WARNING("This node has empty name. Alchemy give new name for this node.");
			static char buffer[256];
			name = FxMakeUniqueName("unnamed", buffer, [this](U32 hash) { return nodes.find(hash) != nodes.end(); });
			properties->set_string(FXKEY_NODE_NAME, name);
			properties->get_string(FXKEY_NODE_NAME, &name);
		}
		result = add(name, node, nullptr);
	}

	fileSystem->SetCurrentDirectory("..");
	return result;
}

template class FxNodeLibraryImp<IFxNodeLibrary>;
template class FxNodeLibraryImp<IAlchemy>;

//--------------------------------------------------------------------------//
// Class registration
//--------------------------------------------------------------------------//

void RegisterFxNodeLibrary()
{
	FxRegisterClass<FxNodeLibrary>("FxNodeLibrary");
}
