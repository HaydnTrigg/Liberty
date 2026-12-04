#include <algorithm>
#include <cstring>

#include "FxEffect.h"
#include "FxFileUtil.h"
#include "FxNodeLibrary.h"
#include "ALIL/ImpFxUtil.h"

/*
 * FxEffect.cpp
 *
 * The effect archetypes, the effects and the effect library (FxEffect.h).
 */

#define FX_EFFECT_LIBRARY_SECTION	"ALEffectLib"

// The name hash of an archetype's attachment node: the plain node the
// effect's transform is set on (set_transform).
#define FX_ATTACHMENT_NODE_HASH		0xEE223B51

// The renderer whose node tree the effects hang in and the node library their
// nodes are made from (IFxEffectLibrary::Initialize).
static IAlchemy* s_alchemy = nullptr;
static IFxNodeLibrary* s_nodeLibrary = nullptr;

//--------------------------------------------------------------------------//
// FxEffectArchetype
//--------------------------------------------------------------------------//

GENRESULT FxEffectArchetype::reset()
{
	highestId = 0;
	nodes.clear();
	associations.clear();
	extra = FxSphere(Vector(0.0f, 0.0f, 0.0f), 0.0f);
	return GR_OK;
}

GENRESULT FxEffectArchetype::set_name(const char* text)
{
	name.assign(text);
	return GR_OK;
}

const char* FxEffectArchetype::get_name()
{
	return name.c_str();
}

// id 0 takes the next free id. As shipped: the duplicate test compares the
// reference's own id, not the id given.
GENRESULT FxEffectArchetype::add_node(const FxNodeReference* node, U32* assigned, U32 id)
{
	if (id != 0)
	{
		for (const FxNodeReference& entry : nodes)
		{
			if (node->id == entry.id && node->nameHash == entry.nameHash && node->parentId == entry.parentId && node->dacomNode == entry.dacomNode)
			{
				return GR_GENERIC;
			}
		}
	}

	nodes.push_back(*node);
	if (id == 0)
	{
		id = ++highestId;
	}
	nodes.back().id = id;
	highestId = (std::max)(highestId, static_cast<int>(id));
	if (assigned != nullptr)
	{
		*assigned = id;
	}
	return GR_OK;
}

GENRESULT FxEffectArchetype::remove_node(U32 id)
{
	auto it = std::find_if(nodes.begin(), nodes.end(), [id](const FxNodeReference& entry) { return entry.id == id; });
	if (it == nodes.end())
	{
		return GR_GENERIC;
	}
	nodes.erase(it);

	std::erase_if(associations, [id](const FxAssociation& association) { return association.sourceId == id || association.targetId == id; });
	return GR_OK;
}

GENRESULT FxEffectArchetype::set_node_parent(U32 id, U32 parentId)
{
	auto it = std::find_if(nodes.begin(), nodes.end(), [id](const FxNodeReference& entry) { return entry.id == id; });
	if (it == nodes.end())
	{
		return GR_GENERIC;
	}
	it->parentId = parentId;
	return GR_OK;
}

static bool SameAssociation(const FxAssociation& a, const FxAssociation& b)
{
	return a.sourceId == b.sourceId && a.targetId == b.targetId;
}

GENRESULT FxEffectArchetype::add_association(const FxAssociation* association)
{
	for (const FxAssociation& entry : associations)
	{
		if (SameAssociation(entry, *association))
		{
			return GR_GENERIC;
		}
	}
	associations.push_back(*association);
	return GR_OK;
}

GENRESULT FxEffectArchetype::remove_association(const FxAssociation* association)
{
	auto it = std::find_if(associations.begin(), associations.end(), [association](const FxAssociation& entry) { return SameAssociation(entry, *association); });
	if (it == associations.end())
	{
		return GR_GENERIC;
	}
	associations.erase(it);
	return GR_OK;
}

GENRESULT FxEffectArchetype::get_node(int index, FxNodeReference* node)
{
	*node = nodes[index];
	return GR_OK;
}

GENRESULT FxEffectArchetype::get_association(int index, FxAssociation* association)
{
	*association = associations[index];
	return GR_OK;
}

// GR_OK whether found or not. (For an unknown id the shipped code copies the
// words behind the last node; here the reference is left as it is.)
GENRESULT FxEffectArchetype::find_node(U32 id, FxNodeReference* node)
{
	auto it = std::find_if(nodes.begin(), nodes.end(), [id](const FxNodeReference& entry) { return entry.id == id; });
	if (it != nodes.end())
	{
		*node = *it;
	}
	return GR_OK;
}

GENRESULT FxEffectArchetype::find_association(const FxAssociation* association, U32* index)
{
	for (U32 i = 0; i < associations.size(); i++)
	{
		if (SameAssociation(associations[i], *association))
		{
			if (index != nullptr)
			{
				*index = i;
			}
			return GR_OK;
		}
	}
	return GR_GENERIC;
}

GENRESULT FxEffectArchetype::rename_nodes(U32 oldHash, U32 newHash)
{
	for (FxNodeReference& entry : nodes)
	{
		if (entry.nameHash == oldHash)
		{
			entry.nameHash = newHash;
		}
	}
	return GR_OK;
}

GENRESULT FxEffectArchetype::get_extra(FxSphere* sphere)
{
	*sphere = extra;
	return GR_OK;
}

GENRESULT FxEffectArchetype::set_extra(const FxSphere* sphere)
{
	extra = *sphere;
	return GR_OK;
}

//--------------------------------------------------------------------------//
// FxEffect
//--------------------------------------------------------------------------//
//
// The effect keeps its nodes (references) in one vector, the root nodes (the
// nodes whose parent is FX_ATTACHMENT_PARENT) first. The frame calls go to
// the root nodes, and the node tree walks their children.
//

// The longest life span of the nodes from node on (it and its next
// siblings), each with every node below it.
static float BranchLifeSpan(IFxNode* node)
{
	float lifeSpan = 0.0f;
	for (; node != nullptr; node = node->get_next_sibling())
	{
		float value;
		node->get_life_span(&value);
		if (value > lifeSpan)
		{
			lifeSpan = value;
		}
		IFxNode* child = node->get_first_child();
		if (child != nullptr)
		{
			float childSpan = BranchLifeSpan(child);
			if (!(childSpan < lifeSpan))
			{
				lifeSpan = childSpan;
			}
		}
	}
	return lifeSpan;
}

IFxNode* FxEffect::find(U32 id)
{
	// (For an unknown id the shipped code returns the node behind the last
	// one.)
	for (Node& entry : nodes)
	{
		if (entry.id == id)
		{
			return entry.node;
		}
	}
	return nullptr;
}

// The archetype's library nodes are cloned from the node library, its plain
// nodes made as "FxNode"; the root nodes are sorted by their class id. A plain
// node gets the longest life span of the nodes below it.
GENRESULT FxEffect::init(const DACOMDESC* descriptor)
{
	const FxEffectDesc* desc = static_cast<const FxEffectDesc*>(descriptor);
	IFxEffectArchetype* source = desc->archetype;
	archetype = source;

	U32 attachmentId = FX_ATTACHMENT_PARENT;
	int count = source->node_count();
	nodes.clear();
	nodes.reserve(count);

	int roots = 0;
	for (int k = 0; k < count; k++)
	{
		FxNodeReference reference;
		source->get_node(k, &reference);

		COMPTR<IFxNode> node;
		if (reference.dacomNode == 0)
		{
			if (s_nodeLibrary->create_node(reference.nameHash, node) < 0)
			{
				GENERAL_ERROR("couldn't create instace of node\n");
				return GR_GENERIC;
			}
		}
		else
		{
			DACOMDESC nodeDesc("FxNode");
			if (DACOM_Acquire()->CreateInstance(&nodeDesc, node) < GR_OK)
			{
				GENERAL_ERROR("couldn't create instace of folder\n");
				return GR_GENERIC;
			}
			if (reference.nameHash == FX_ATTACHMENT_NODE_HASH)
			{
				attachmentId = reference.id;
			}
		}

		if (reference.parentId == FX_ATTACHMENT_PARENT)
		{
			int position = 0;
			if (roots != 0)
			{
				int classId = node->get_class_id();
				while (position < roots && nodes[position].node->get_class_id() <= classId)
				{
					position++;
				}
			}
			nodes.insert(nodes.begin() + position, Node{ node, reference.dacomNode, reference.id, FX_ATTACHMENT_PARENT });
			roots++;
		}
		else
		{
			nodes.push_back(Node{ node, reference.dacomNode, reference.id, reference.parentId });
		}
	}

	attachment = -1;
	if (attachmentId != FX_ATTACHMENT_PARENT)
	{
		for (int i = 0; i < static_cast<int>(nodes.size()); i++)
		{
			if (nodes[i].id == attachmentId)
			{
				attachment = i;
				break;
			}
		}
	}

	rootCount = 0;
	for (Node& entry : nodes)
	{
		IFxNode* parent = desc->attachment;
		if (entry.parentId != FX_ATTACHMENT_PARENT)
		{
			parent = find(entry.parentId);
		}
		else
		{
			rootCount++;
		}
		s_alchemy->add_node(parent, entry.node);
	}

	// Emitter -> appearance: the emitter's appearance; appearance -> field:
	// the field attached to the appearance.
	count = source->association_count();
	for (int k = 0; k < count; k++)
	{
		FxAssociation association;
		source->get_association(k, &association);

		IFxNode* node = find(association.sourceId);
		COMPTR<IFxEmitter> emitter;
		COMPTR<IFxAppearance> appearance;
		if (node->QueryInterface(IID_IFxEmitter, emitter) >= 0)
		{
			find(association.targetId)->QueryInterface(IID_IFxAppearance, appearance);
			emitter->set_appearance(appearance);
		}
		else if (node->QueryInterface(IID_IFxAppearance, appearance) >= 0)
		{
			COMPTR<IFxField> field;
			find(association.targetId)->QueryInterface(IID_IFxField, field);
			appearance->attach_field(field);
		}
		else
		{
			GENERAL_ERROR("Unknown associate combination\n");
		}
	}

	for (Node& entry : nodes)
	{
		if (entry.dacomNode == 1)
		{
			entry.node->set_life_span(BranchLifeSpan(entry.node->get_first_child()));
		}
	}
	return GR_OK;
}

// On the attachment node when the archetype has one, else on every root node
// (a failure is reported and the others still set).
GENRESULT FxEffect::set_transform(int selector, const Transform* transform)
{
	if (attachment >= 0)
	{
		return nodes[attachment].node->set_transform(selector, transform);
	}

	for (int i = 0; i < rootCount; i++)
	{
		IFxNode* node = nodes[i].node;
		if (!node->is_detached() && node->set_transform(selector, transform) != GR_OK)
		{
			GENERAL_WARNING("Failed to set node transform. Continuing.\n");
		}
	}
	return GR_OK;
}

// The attachment node's, else the first node's.
GENRESULT FxEffect::get_transform(int selector, const Transform** transform)
{
	if (attachment >= 0)
	{
		return nodes[attachment].node->get_transform(selector, transform);
	}
	// (The shipped code reads the first node of an effect without nodes.)
	if (nodes.empty())
	{
		return GR_GENERIC;
	}
	return nodes[0].node->get_transform(selector, transform);
}

GENRESULT FxEffect::update_transforms(float seconds)
{
	GENRESULT result = GR_OK;
	for (int i = 0; i < rootCount; i++)
	{
		IFxNode* node = nodes[i].node;
		if (!node->is_detached())
		{
			result = s_alchemy->update_transforms(seconds, node);
		}
	}
	return result;
}

GENRESULT FxEffect::update(float seconds)
{
	GENRESULT result = GR_OK;
	for (int i = 0; i < rootCount; i++)
	{
		IFxNode* node = nodes[i].node;
		if (!node->is_detached())
		{
			result = s_alchemy->update(seconds, node);
		}
	}
	return result;
}

GENRESULT FxEffect::draw(ICamera* camera)
{
	GENRESULT result = GR_OK;
	for (int i = 0; i < rootCount; i++)
	{
		IFxNode* node = nodes[i].node;
		if (!node->is_detached())
		{
			result = s_alchemy->draw(camera, node);
		}
	}
	return result;
}

GENRESULT FxEffect::set_age(float seconds)
{
	for (Node& entry : nodes)
	{
		entry.node->set_age(seconds);
	}
	return GR_OK;
}

GENRESULT FxEffect::set_sparam(float sparam)
{
	for (Node& entry : nodes)
	{
		entry.node->set_parameter(sparam);
	}
	return GR_OK;
}

GENRESULT FxEffect::set_lod(float lod)
{
	for (Node& entry : nodes)
	{
		entry.node->set_intensity(lod);
	}
	return GR_OK;
}

// The sphere around the spheres of the nodes that have one (GR_GENERIC when
// none has).
GENRESULT FxEffect::get_bounds(FxSphere* bounds)
{
	int found = 0;
	for (Node& entry : nodes)
	{
		if (found == 0)
		{
			if (entry.node->get_bounding_sphere(bounds) == GR_OK)
			{
				found = 1;
			}
		}
		else
		{
			FxSphere other;
			if (entry.node->get_bounding_sphere(&other) == GR_OK)
			{
				found++;
				FxGrowSphere(*bounds, other);
			}
		}
	}
	return found != 0 ? GR_OK : GR_GENERIC;
}

GENRESULT FxEffect::get_node(U32 id, IFxNode** node)
{
	for (Node& entry : nodes)
	{
		if (entry.id == id)
		{
			*node = entry.node;
			return GR_OK;
		}
	}
	return GR_GENERIC;
}

// Whether no node but the attachment node is live (not retired) and of one of
// the kinds (any kind for FXKIND_ALL).
bool FxEffect::lacks_nodes(U32 kinds)
{
	for (int i = 0; i < static_cast<int>(nodes.size()); i++)
	{
		IFxNode* node = nodes[i].node;
		if (attachment >= 0 && node == nodes[attachment].node)
		{
			continue;
		}
		if (node->is_detached())
		{
			continue;
		}
		if (kinds == FXKIND_ALL)
		{
			return false;
		}

		U8 is = 0;
		if (kinds & FXKIND_EMITTER)
		{
			node->is_emitter(&is);
			if (is)
			{
				return false;
			}
		}
		if (kinds & FXKIND_FIELD)
		{
			node->is_field(&is);
			if (is)
			{
				return false;
			}
		}
		if (kinds & FXKIND_APPEARANCE)
		{
			node->is_appearance(&is);
			if (is)
			{
				return false;
			}
		}
	}
	return true;
}

GENRESULT FxEffect::visit_nodes(NODEPROC visitor, void* context)
{
	for (Node& entry : nodes)
	{
		FxEffectNodeEntry visited = { entry.id, entry.node };
		if (visitor(&visited, context) != 0)
		{
			break;
		}
	}
	return GR_OK;
}

// FXKIND_ALL: the live root nodes are retired (with everything below them)
// and the effect lets go of its nodes. Else every live node of the kinds is
// retired.
GENRESULT FxEffect::remove_nodes(U32 kinds)
{
	if (kinds == FXKIND_ALL)
	{
		for (int i = 0; i < rootCount && i < static_cast<int>(nodes.size()); i++)
		{
			IFxNode* node = nodes[i].node;
			if (!node->is_detached())
			{
				s_alchemy->retire(node);
			}
		}
		nodes.clear();
		// (The shipped code keeps the root count and its pointer to the
		// attachment node, which point into the emptied vector.)
		rootCount = 0;
		attachment = -1;
		return GR_OK;
	}

	for (Node& entry : nodes)
	{
		IFxNode* node = entry.node;
		if (node->is_detached())
		{
			continue;
		}

		U8 is = 0;
		if (kinds & FXKIND_EMITTER)
		{
			node->is_emitter(&is);
			if (is)
			{
				s_alchemy->retire(node);
			}
		}
		if (kinds & FXKIND_FIELD)
		{
			node->is_field(&is);
			if (is)
			{
				s_alchemy->retire(node);
			}
		}
		if (kinds & FXKIND_APPEARANCE)
		{
			node->is_appearance(&is);
			if (is)
			{
				s_alchemy->retire(node);
			}
		}
	}
	return GR_OK;
}

GENRESULT FxEffect::get_archetype(IFxEffectArchetype** result)
{
	*result = archetype;
	(*result)->AddRef();
	return GR_OK;
}

//--------------------------------------------------------------------------//
// FxEffectLibrary
//--------------------------------------------------------------------------//

GENRESULT FxEffectLibrary::Initialize(IAlchemy* alchemy, IFxNodeLibrary* nodes)
{
	s_alchemy = alchemy;
	s_nodeLibrary = nodes;
	return GR_OK;
}

// The name is hashed by the renderer given to Initialize.
GENRESULT FxEffectLibrary::add(IFxEffectArchetype* archetype, U32* id)
{
	U32 hash = s_alchemy->name_hash(archetype->get_name());

	COMPTR<IFxEffectArchetype> existing;
	if (get(hash, existing) >= 0)
	{
		if (strcmp(existing->get_name(), archetype->get_name()) != 0)
		{
			GENERAL_ERROR("Different name generates same Hash value!!\n");
		}
		return GR_GENERIC;
	}

	if (id != nullptr)
	{
		*id = hash;
	}
	archetypes.emplace(hash, archetype);
	order.push_back(archetype);
	return GR_OK;
}

GENRESULT FxEffectLibrary::remove(U32 id)
{
	auto it = archetypes.find(id);
	if (it == archetypes.end())
	{
		return GR_GENERIC;
	}
	std::erase(order, it->second.ptr);
	archetypes.erase(it);
	return GR_OK;
}

// The effect is handed out with its reference also when its init fails (the
// result); without an out pointer it is released.
GENRESULT FxEffectLibrary::create_effect(IFxNode* attachment, U32 id, IFxEffect** effect)
{
	COMPTR<IFxEffectArchetype> archetype;
	if (get(id, archetype) != GR_OK)
	{
		return GR_DATA_NOT_FOUND;
	}

	DAComponent<FxEffect>* created = new DAComponent<FxEffect>;
	FxEffectDesc desc(archetype, attachment);
	GENRESULT result = created->init(&desc);
	if (effect != nullptr)
	{
		*effect = created;
	}
	else
	{
		created->Release();
	}
	return result;
}

GENRESULT FxEffectLibrary::write(IFileSystem* fileSystem)
{
	fileSystem->CreateDirectory(FX_EFFECT_LIBRARY_SECTION, nullptr);
	fileSystem->SetCurrentDirectory(FX_EFFECT_LIBRARY_SECTION);

	FxFileUtil file(fileSystem, FX_EFFECT_LIBRARY_SECTION, true);
	float version = 1.1f;
	int count = static_cast<int>(archetypes.size());
	file.write(&version, 4);
	file.write(&count, 4);

	for (IFxEffectArchetype* archetype : order)
	{
		file.write_string(archetype->get_name());

		FxSphere extra;
		archetype->get_extra(&extra);
		file.write(&extra.center, 12);
		file.write(&extra.radius, 4);

		int entries = archetype->node_count();
		file.write(&entries, 4);
		for (int n = 0; n < entries; n++)
		{
			FxNodeReference node;
			archetype->get_node(n, &node);
			file.write(&node, sizeof(node));
		}

		entries = archetype->association_count();
		file.write(&entries, 4);
		for (int a = 0; a < entries; a++)
		{
			FxAssociation association;
			archetype->get_association(a, &association);
			file.write(&association, sizeof(association));
		}
	}

	fileSystem->SetCurrentDirectory("..");
	return GR_OK;
}

// The first archetype that cannot be read whole ends the reading with
// GR_FILE_ERROR; it is not added.
GENRESULT FxEffectLibrary::read(IFileSystem* fileSystem)
{
	if (!fileSystem->SetCurrentDirectory(FX_EFFECT_LIBRARY_SECTION))
	{
		return GR_FILE_ERROR;
	}

	FxFileUtil file(fileSystem, FX_EFFECT_LIBRARY_SECTION, false);
	float version = 0.0f;
	int count = 0;
	GENRESULT result = GR_OK;
	if (file.read(&version, 4) < 0 || file.read(&count, 4) < 0)
	{
		result = GR_FILE_ERROR;
	}

	for (int i = 0; i < count && result == GR_OK; i++)
	{
		DAComponent<FxEffectArchetype>* archetype = new DAComponent<FxEffectArchetype>;
		char name[256];
		bool ok = file.read_string(name, sizeof(name)) >= 0;
		if (ok)
		{
			archetype->set_name(name);

			FxSphere extra(Vector(0.0f, 0.0f, 0.0f), 0.0f);
			if (version >= 1.1f)
			{
				ok = file.read(&extra.center, 12) >= 0 && file.read(&extra.radius, 4) >= 0;
			}
			archetype->set_extra(&extra);
		}

		int entries = 0;
		ok = ok && file.read(&entries, 4) >= 0;
		for (int n = 0; ok && n < entries; n++)
		{
			FxNodeReference node;
			ok = file.read(&node, sizeof(node)) >= 0;
			if (ok)
			{
				archetype->add_node(&node, nullptr, node.id);
			}
		}

		ok = ok && file.read(&entries, 4) >= 0;
		for (int a = 0; ok && a < entries; a++)
		{
			FxAssociation association;
			ok = file.read(&association, sizeof(association)) >= 0;
			if (ok)
			{
				archetype->add_association(&association);
			}
		}

		if (ok)
		{
			add(archetype, nullptr);
		}
		else
		{
			result = GR_FILE_ERROR;
		}
		archetype->Release();
	}

	fileSystem->SetCurrentDirectory("..");
	return result;
}

GENRESULT FxEffectLibrary::Shutdown()
{
	order.clear();
	archetypes.clear();
	return GR_OK;
}

GENRESULT FxEffectLibrary::visit(ARCHETYPEPROC visitor, void* context)
{
	for (IFxEffectArchetype* archetype : order)
	{
		if (visitor(archetype, context) != 0)
		{
			break;
		}
	}
	return GR_OK;
}

GENRESULT FxEffectLibrary::get(U32 id, IFxEffectArchetype** archetype)
{
	auto it = archetypes.find(id);
	if (it == archetypes.end())
	{
		return GR_GENERIC;
	}
	*archetype = it->second;
	(*archetype)->AddRef();
	return GR_OK;
}

GENRESULT FxEffectLibrary::make_unique_name(const char* name, const char** unique)
{
	static char buffer[256];
	*unique = FxMakeUniqueName(name, buffer, [this](U32 hash) { return archetypes.find(hash) != archetypes.end(); });
	return GR_OK;
}

GENRESULT FxEffectLibrary::rename_nodes(U32 oldHash, U32 newHash)
{
	for (IFxEffectArchetype* archetype : order)
	{
		archetype->rename_nodes(oldHash, newHash);
	}
	return GR_OK;
}

//--------------------------------------------------------------------------//
// Class registration
//--------------------------------------------------------------------------//

void RegisterFxEffectArchetype()
{
	FxRegisterClass<FxEffectArchetype>("FxEffectArchetype");
}

void RegisterFxEffect()
{
	FxRegisterClass<FxEffect>("FxEffect");
}

void RegisterFxEffectLibrary()
{
	FxRegisterClass<FxEffectLibrary>("FxEffectLibrary");
}
