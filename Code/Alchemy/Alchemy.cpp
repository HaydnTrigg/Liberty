#include <cfloat>
#include <cstdint>

#include "Alchemy.h"
#include "ALIL/ImpFxNode.h"
#include "ALIL/ImpFxAppearance.h"
#include "ALIL/ImpFxUtil.h"

/*
 * Alchemy.cpp
 *
 * The "Alchemy" component (Alchemy.h) and the draw state the appearances
 * share with it (AlchemyInternal.h).
 */

FxDrawStatistics g_fxStatistics;
ICamera* g_fxCamera = nullptr;
bool g_fxBatching = false;

// The root of the process wide node tree: the root node of the first
// component made.
static IFxNode* s_treeRoot = nullptr;

// The world transform the transform walk hands down to the children.
static Transform s_parentTransform;

// Between begin and end.
static bool s_drawing = false;

static IAlchemy::RETIREPROC s_retireCallback = nullptr;
static IAlchemy::PARENTPROC s_parentCallback = nullptr;

// The dynamic vertex buffer every appearance draws through (g_fxMaxVertices
// vertices of position, colour and one texture coordinate).
static IRP_VERTEXBUFFERHANDLE s_vertexBuffer = nullptr;

// IAlchemy::set_settings; both on until the game client says otherwise.
// As shipped: nothing in the library reads them.
static bool s_useDynamicVB = true;
static bool s_copyToDynamicVB = true;

// A batch queue: a chain of appearances through their batch links.
struct FxBatchQueue
{
	ImpFxAppearance* head = nullptr;
	ImpFxAppearance* tail = nullptr;
	int count = 0;
};

static FxBatchQueue s_queues[4];

static void ReleaseVertexBuffer()
{
	if (g_fxVertexBuffer != nullptr)
	{
		g_fxVertexBuffer->destroy_vb(s_vertexBuffer);
	}
	s_vertexBuffer = nullptr;
}

static bool CreateVertexBuffer()
{
	if (g_fxVertexBuffer == nullptr)
	{
		ReleaseVertexBuffer();
		return false;
	}

	if (s_vertexBuffer != nullptr)
	{
		g_fxVertexBuffer->destroy_vb(s_vertexBuffer);
		s_vertexBuffer = nullptr;
	}
	if (g_fxVertexBuffer->create_vb(D3DFVF_XYZ | D3DFVF_DIFFUSE | D3DFVF_TEX1, g_fxMaxVertices, &s_vertexBuffer, IRP_VBF_READ) < 0)
	{
		GENERAL_ERROR("Alchemy unable to create Vertex Buffer.  Effects will not work");
		ReleaseVertexBuffer();
		return false;
	}
	return true;
}

// The node after node in a pre-order walk of the tree below root (root
// first): its first child, else its next sibling, else the next sibling of
// the closest ancestor below root that has one; null at the end.
static IFxNode* NextInWalk(IFxNode* node, IFxNode* root)
{
	if (node->get_first_child() != nullptr)
	{
		return node->get_first_child();
	}
	if (node == root)
	{
		return nullptr;
	}
	if (node->get_next_sibling() != nullptr)
	{
		return node->get_next_sibling();
	}

	IFxNode* next = nullptr;
	IFxNode* up = node->get_parent();
	do
	{
		if (up == root)
		{
			break;
		}
		next = up->get_next_sibling();
		up = up->get_parent();
	} while (next == nullptr);
	return next;
}

void FxSetMaxVertices(int count)
{
	g_fxMaxVertices = count;
}

void FxSetMaxIndices(int count)
{
	g_fxMaxIndices = count;
}

int FxAddToBatch(int queue, IFxAppearance* appearance)
{
	ImpFxAppearance* entry = static_cast<ImpFxAppearance*>(appearance);
	FxBatchQueue& q = s_queues[queue];
	ImpFxAppearance* tail = q.tail;
	q.tail = entry;
	if (tail == nullptr)
	{
		q.head = entry;
	}
	else
	{
		tail->batchNext = entry;
	}
	entry->batchNext = nullptr;
	entry->batchPrevious = tail;
	q.count++;
	return 0;
}

//--------------------------------------------------------------------------//
// Alchemy
//--------------------------------------------------------------------------//

// Every node below the component's root is retired and the root node taken
// out of the process wide tree. A component whose init failed has no root node.
Alchemy::~Alchemy()
{
	if (root == nullptr)
	{
		return;
	}
	retire_chain(root->get_first_child());

	if (root == s_treeRoot)
	{
		s_treeRoot = nullptr;
		return;
	}
	IFxNode* parent = root->get_parent();
	if (parent == nullptr)
	{
		return;
	}
	IFxNode* previous = root->get_previous_sibling();
	IFxNode* next = root->get_next_sibling();
	if (previous != nullptr)
	{
		previous->set_next_sibling(next);
	}
	if (next != nullptr)
	{
		next->set_previous_sibling(previous);
	}
	if (parent->get_first_child() == root)
	{
		parent->set_first_child(next);
	}
}

GENRESULT Alchemy::init(AGGDESC* descriptor)
{
	// The outer object (the system container) owns the render services for
	// the life of the process: no reference is kept.
	IDAComponent* outer = descriptor->outer;
	if (outer == nullptr)
	{
		GENERAL_ERROR("Alchemy: init: no outer object");
		return GR_GENERIC;
	}
	g_fxAlchemy = this;

	if (outer->QueryInterface(IID_IRenderPipeline8B, reinterpret_cast<void**>(&g_fxPipeline)) < 0)
	{
		GENERAL_ERROR("Alchemy: init: unable to acquire IID_IRenderPipeline");
		return GR_GENERIC;
	}
	g_fxPipeline->Release();

	if (outer->QueryInterface(IID_ITextureLibraryA, reinterpret_cast<void**>(&g_fxTextures)) < 0)
	{
		GENERAL_ERROR("Alchemy: init: unable to acquire IID_ITextureLibrary");
		return GR_GENERIC;
	}
	g_fxTextures->Release();

	if (outer->QueryInterface(IID_IRPVertexBuffer, reinterpret_cast<void**>(&g_fxVertexBuffer)) < 0)
	{
		GENERAL_ERROR("Alchemy: init: unable to acquire IID_IRPVertexBuffer");
		return GR_GENERIC;
	}
	g_fxVertexBuffer->Release();

	if (outer->QueryInterface(IID_IRPIndexBuffer, reinterpret_cast<void**>(&g_fxIndexBuffer)) < 0)
	{
		GENERAL_ERROR("Alchemy: init: unable to acquire IID_IRPIndexBuffer");
		return GR_GENERIC;
	}
	g_fxIndexBuffer->Release();

	if (outer->QueryInterface(IID_IRPDraw, reinterpret_cast<void**>(&g_fxDraw)) < 0)
	{
		GENERAL_ERROR("Alchemy: init: unable to acquire IID_IRPDraw");
		return GR_GENERIC;
	}
	g_fxDraw->Release();

	DACOMDESC desc("FxNode");
	DACOM_Acquire()->CreateInstance(&desc, root);
	root->set_life_span(FLT_MAX);

	// The root of the tree, or its last child. The tree holds no reference.
	IFxNode* parent = s_treeRoot;
	if (parent == nullptr)
	{
		s_treeRoot = root;
		root->set_parent(nullptr);
		root->set_previous_sibling(nullptr);
		root->set_next_sibling(nullptr);
		return GR_OK;
	}

	root->set_parent(parent);
	IFxNode* last = parent->get_first_child();
	if (last == nullptr)
	{
		parent->set_first_child(root);
		return GR_OK;
	}
	while (last->get_next_sibling() != nullptr)
	{
		last = last->get_next_sibling();
	}
	last->set_next_sibling(root);
	root->set_previous_sibling(last);
	root->set_next_sibling(nullptr);
	return GR_OK;
}

GENRESULT Alchemy::create_vertex_buffer()
{
	CreateVertexBuffer();
	return GR_OK;
}

GENRESULT Alchemy::release_vertex_buffer()
{
	ReleaseVertexBuffer();
	return GR_OK;
}

void Alchemy::update_transform_chain(float seconds, IFxNode* first)
{
	for (IFxNode* node = first; node != nullptr; node = node->get_next_sibling())
	{
		node->update_transform(seconds, &s_parentTransform);
		IFxNode* child = node->get_first_child();
		if (child != nullptr)
		{
			const Transform* world;
			node->get_transform(FXTRANSFORM_WORLD, &world);
			Transform saved = s_parentTransform;
			s_parentTransform = *world;
			update_transform_chain(seconds, child);
			s_parentTransform = saved;
		}
	}
}

GENRESULT Alchemy::update_transforms(float seconds, IFxNode* root)
{
	if (root == nullptr)
	{
		root = s_treeRoot;
	}

	s_parentTransform.set_identity();
	root->update_transform(seconds, &s_parentTransform);
	const Transform* world;
	root->get_transform(FXTRANSFORM_WORLD, &world);
	s_parentTransform = *world;
	update_transform_chain(seconds, root->get_first_child());
	return GR_OK;
}

void Alchemy::update_chain(float seconds, IFxNode* first)
{
	IFxNode* node = first;
	while (node != nullptr)
	{
		IFxNode* next = node->get_next_sibling();
		node->update(seconds);

		U32 flags;
		node->get_flags(&flags);
		if (flags & FXNODE_EXPIRED)
		{
			retire(node);
		}
		else if (node->get_first_child() != nullptr)
		{
			update_chain(seconds, node->get_first_child());
		}
		node = next;
	}
}

GENRESULT Alchemy::update(float seconds, IFxNode* root)
{
	if (root == nullptr)
	{
		root = s_treeRoot;
	}

	root->update(seconds);
	U32 flags;
	root->get_flags(&flags);
	if (flags & FXNODE_EXPIRED)
	{
		retire(root);
		return GR_OK;
	}
	update_chain(seconds, root->get_first_child());
	return GR_OK;
}

// Every node below root, root first, through its own draw (the appearances
// draw or queue themselves). The camera stays the current camera. The nodes
// are not held while they are drawn.
GENRESULT Alchemy::draw(ICamera* camera, IFxNode* root)
{
	if (!s_drawing)
	{
		GENERAL_WARNING("You must call begin_draw method before call any draw method of Alchemy.\n");
		return GR_GENERIC;
	}

	g_fxCamera = camera;
	if (root == nullptr)
	{
		root = s_treeRoot;
	}
	for (IFxNode* node = root; node != nullptr; node = NextInWalk(node, root))
	{
		node->draw();
	}
	return GR_OK;
}

ICamera* Alchemy::get_current_camera()
{
	return g_fxCamera;
}

// The creation reference goes to the caller.
GENRESULT Alchemy::create_named_node(const char* name, IFxNode** node)
{
	DAComponent<FxNode>* created = new DAComponent<FxNode>;
	created->init(nullptr);
	created->set_name(name);
	*node = created;
	return GR_OK;
}

void Alchemy::attach_child(IFxNode* parent, IFxNode* node)
{
	node->set_parent(parent);
	if (parent->get_first_child() == nullptr)
	{
		parent->set_first_child(node);
		return;
	}

	int classId = node->get_class_id();
	IFxNode* previous = nullptr;
	IFxNode* next = parent->get_first_child();
	while (next != nullptr && next->get_class_id() <= classId)
	{
		previous = next;
		next = next->get_next_sibling();
	}

	if (previous != nullptr)
	{
		previous->set_next_sibling(node);
	}
	else
	{
		parent->set_first_child(node);
	}
	if (next != nullptr)
	{
		next->set_previous_sibling(node);
	}
	node->set_previous_sibling(previous);
	node->set_next_sibling(next);
}

GENRESULT Alchemy::add_node(IFxNode* parent, IFxNode* node)
{
	if (parent == nullptr || node->get_parent() != nullptr)
	{
		return GR_GENERIC;
	}
	attach_child(parent, node);
	node->get_parent()->AddRef();
	node->AddRef();
	return GR_OK;
}

// Without a parent callback, or when it finds no parent, add_node refuses
// the node (GR_GENERIC).
GENRESULT Alchemy::attach_through_callback(U32 context, IFxNode* node)
{
	IFxNode* parent = nullptr;
	if (s_parentCallback != nullptr)
	{
		parent = s_parentCallback(context, node);
	}
	return add_node(parent, node);
}

GENRESULT Alchemy::remove_node(IFxNode* node)
{
	IFxNode* parent = node->get_parent();
	if (parent == nullptr)
	{
		return GR_GENERIC;
	}

	IFxNode* previous = node->get_previous_sibling();
	IFxNode* next = node->get_next_sibling();
	if (previous != nullptr)
	{
		previous->set_next_sibling(next);
	}
	if (next != nullptr)
	{
		next->set_previous_sibling(previous);
	}
	if (parent->get_first_child() == node)
	{
		parent->set_first_child(next);
	}

	node->set_parent(nullptr);
	node->set_next_sibling(nullptr);
	node->set_previous_sibling(nullptr);
	parent->Release();
	node->Release();
	return GR_OK;
}

void Alchemy::retire_one(IFxNode* node)
{
	U32 flags;
	node->get_flags(&flags);
	node->set_flags(flags | FXNODE_DETACHED);
	if (s_retireCallback != nullptr)
	{
		s_retireCallback(0, node, 0);
	}
	remove_node(node);
}

GENRESULT Alchemy::retire(IFxNode* node)
{
	retire_children(node);
	retire_one(node);
	return GR_OK;
}

void Alchemy::retire_chain(IFxNode* first)
{
	IFxNode* node = first;
	while (node != nullptr)
	{
		IFxNode* next = node->get_next_sibling();
		if (node->get_first_child() != nullptr)
		{
			retire_chain(node->get_first_child());
		}
		retire_one(node);
		node = next;
	}
}

GENRESULT Alchemy::retire_children(IFxNode* node)
{
	retire_chain(node->get_first_child());
	return GR_OK;
}

GENRESULT Alchemy::get_root(IFxNode** root)
{
	*root = s_treeRoot;
	(*root)->AddRef();
	return GR_OK;
}

// The first node below root (root first) whose name has the hash; no
// reference is handed out.
GENRESULT Alchemy::find_node(U32 nameHash, IFxNode** node, IFxNode* root)
{
	if (root == nullptr)
	{
		root = s_treeRoot;
	}
	for (IFxNode* it = root; it != nullptr; it = NextInWalk(it, root))
	{
		U32 crc;
		it->get_name_crc(&crc);
		if (crc == nameHash)
		{
			*node = it;
			return GR_OK;
		}
	}
	return GR_DATA_NOT_FOUND;
}

GENRESULT Alchemy::set_retire_callback(RETIREPROC callback)
{
	s_retireCallback = callback;
	return GR_OK;
}

GENRESULT Alchemy::set_parent_callback(PARENTPROC callback)
{
	s_parentCallback = callback;
	return GR_OK;
}

// The vertex buffer is selected for the frame, made anew when that fails (a
// lost device takes it along), and the frame refused (GR_GENERIC) when that
// fails as well.
GENRESULT Alchemy::begin()
{
	if (s_drawing)
	{
		GENERAL_WARNING("You must call end_draw method before call beging_draw method.\n");
		return GR_GENERIC;
	}

	if (g_fxVertexBuffer->select_vb(s_vertexBuffer) < 0 && !CreateVertexBuffer())
	{
		return GR_GENERIC;
	}
	s_drawing = true;

	// What is left in the queues is forgotten.
	if (g_fxBatching)
	{
		for (FxBatchQueue& queue : s_queues)
		{
			queue = FxBatchQueue();
		}
	}

	g_fxPipeline->get_render_state(D3DRS_CULLMODE, &savedStates[0]);
	g_fxPipeline->get_render_state(D3DRS_LIGHTING, &savedStates[4]);
	g_fxPipeline->get_render_state(D3DRS_ZWRITEENABLE, &savedStates[5]);
	g_fxPipeline->get_render_state(D3DRS_ALPHABLENDENABLE, &savedStates[1]);
	g_fxPipeline->get_render_state(D3DRS_SRCBLEND, &savedStates[2]);
	g_fxPipeline->get_render_state(D3DRS_DESTBLEND, &savedStates[3]);
	FxSetDefaultRenderState();

	g_fxStatistics = FxDrawStatistics();
	return GR_OK;
}

GENRESULT Alchemy::end()
{
	if (!s_drawing)
	{
		GENERAL_ERROR("You must call begin_draw method before call end_draw method.\n");
		return GR_GENERIC;
	}
	s_drawing = false;

	if (g_fxBatching)
	{
		flush_batches();
	}

	g_fxPipeline->set_render_state(D3DRS_CULLMODE, savedStates[0]);
	g_fxPipeline->set_render_state(D3DRS_LIGHTING, savedStates[4]);
	g_fxPipeline->set_render_state(D3DRS_ZWRITEENABLE, savedStates[5]);
	g_fxPipeline->set_render_state(D3DRS_ALPHABLENDENABLE, savedStates[1]);
	g_fxPipeline->set_render_state(D3DRS_SRCBLEND, savedStates[2]);
	g_fxPipeline->set_render_state(D3DRS_DESTBLEND, savedStates[3]);
	return GR_OK;
}

// The queue's first appearance begins a batch for the vertices and indices of
// all of them, each appends its particles and the first submits it. The
// queues stay filled until the next begin.
void Alchemy::flush_batches()
{
	for (FxBatchQueue& queue : s_queues)
	{
		ImpFxAppearance* head = queue.head;
		if (head == nullptr)
		{
			continue;
		}

		int vertices = 0;
		int indices = 0;
		for (ImpFxAppearance* entry = head; entry != nullptr; entry = entry->batchNext)
		{
			int vertexCount = 0;
			int indexCount = 0;
			entry->get_vertex_count(&vertexCount);
			entry->get_index_count(&indexCount);
			vertices += vertexCount;
			indices += indexCount;
		}

		head->begin_batch(vertices, indices);
		for (ImpFxAppearance* entry = head; entry != nullptr; entry = entry->batchNext)
		{
			entry->append_to_batch();
		}
		head->submit_batch();
	}
}

GENRESULT Alchemy::set_batch_particles(bool enabled)
{
	g_fxBatching = enabled;
	return GR_OK;
}

bool Alchemy::get_batch_particles()
{
	return g_fxBatching;
}

GENRESULT Alchemy::add_to_batch(int queue, IFxAppearance* appearance)
{
	FxAddToBatch(queue, appearance);
	return GR_OK;
}

uintptr_t Alchemy::get_vertex_buffer()
{
	return reinterpret_cast<uintptr_t>(s_vertexBuffer);
}

GENRESULT Alchemy::set_settings(const FxSettings* settings)
{
	s_useDynamicVB = settings->useDynamicVB;
	s_copyToDynamicVB = settings->copyToDynamicVB;
	return GR_OK;
}

GENRESULT Alchemy::get_statistics(FxDrawStatistics* statistics)
{
	*statistics = g_fxStatistics;
	return GR_OK;
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//
//
// DllMain (DllMain.cpp) calls these registration hooks.

static IComponentFactory* alchemyFactory = nullptr;

extern "C"
{
	void Register_Alchemy()
	{
		alchemyFactory = RegisterComponentFactory<DAComponentAggregate<Alchemy>>(DACOM_LIBRARY_NAME, "Alchemy", DACOM_NORMAL_PRIORITY);
	}

	void Shutdown_Alchemy()
	{
		if (alchemyFactory != nullptr)
		{
			UnregisterComponentFactory(DACOM_LIBRARY_NAME, alchemyFactory, "Alchemy");
			alchemyFactory = nullptr;
		}
	}
}
