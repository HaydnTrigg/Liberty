#include "ALIL/ImpFxDrawContext.h"

/*
 * ImpFxDrawContext.cpp
 *
 * The render services of the library and ALDrawContext (ImpFxDrawContext.h):
 * one batch of geometry in the dynamic vertex buffer of the Alchemy component
 * and the pipeline's dynamic index buffer.
 */

IAlchemy*			g_fxAlchemy = nullptr;
ITextureLibraryA*	g_fxTextures = nullptr;
IRenderPipeline8B*	g_fxPipeline = nullptr;
IRPVertexBuffer*	g_fxVertexBuffer = nullptr;
IRPIndexBuffer*		g_fxIndexBuffer = nullptr;
IRPDraw*			g_fxDraw = nullptr;
uintptr_t			g_fxVertexBufferHandle = 0;
int					g_fxMaxVertices = 0;
int					g_fxMaxIndices = 0;

// The pipeline's dynamic index buffer.
#define FX_DYNAMIC_INDEX_BUFFER		reinterpret_cast<IRP_INDEXBUFFERHANDLE>(-1)

ALDrawContext::ALDrawContext()
{
}

bool ALDrawContext::Begin(U32 type, int maxVertices, int maxIndices)
{
	vertexLimit = maxVertices;
	indexLimit = maxIndices;

	if (g_fxMaxVertices < maxVertices)
	{
		GENERAL_ERROR(TEMPSTR("Max Vertices exceeded\n  (%d) vertices requested from DynamicVB of size %d\n", maxVertices, g_fxMaxVertices));
		return false;
	}
	// As shipped: the text says vertices.
	if (g_fxMaxIndices < maxIndices)
	{
		GENERAL_ERROR(TEMPSTR("Max Indices exceeded\n  (%d) vertices requested from DynamicVB of size %d\n", maxIndices, g_fxMaxIndices));
		return false;
	}

	locked = true;
	g_fxVertexBufferHandle = g_fxAlchemy->get_vertex_buffer();

	primitiveType = type;
	indexCount = 0;
	vertexCount = 0;
	vertexBase = 0;
	indexBase = 0;

	void* vertexMemory = nullptr;
	void* indexMemory = nullptr;
	const GENRESULT vertexResult = g_fxVertexBuffer->lock_vb(reinterpret_cast<IRP_VERTEXBUFFERHANDLE>(g_fxVertexBufferHandle), &vertexBase, vertexMemory, maxVertices);
	vertices = static_cast<FxVertex*>(vertexMemory);
	const GENRESULT indexResult = g_fxIndexBuffer->lock_ib(FX_DYNAMIC_INDEX_BUFFER, &indexBase, indexMemory, maxIndices);
	indices = static_cast<U16*>(indexMemory);
	return SUCCEEDED(vertexResult) && SUCCEEDED(indexResult);
}

int ALDrawContext::End()
{
	if (!locked)
	{
		GENERAL_ERROR("End() called before Begin()\n");
		return 0;
	}

	g_fxVertexBuffer->unlock_vb(reinterpret_cast<IRP_VERTEXBUFFERHANDLE>(g_fxVertexBufferHandle));
	g_fxIndexBuffer->unlock_ib(FX_DYNAMIC_INDEX_BUFFER);

	if (vertexLimit < vertexCount)
	{
		GENERAL_ERROR("MORE vertices submitted to vertex buffer, than requested at lock\n");
		indexCount = 0;
	}
	if (indexLimit < indexCount)
	{
		GENERAL_ERROR("MORE indices submitted to vertex buffer, than requested at lock\n");
		indexCount = 0;
	}

	locked = false;
	return indexCount;
}

GENRESULT ALDrawContext::Draw()
{
	if (locked)
	{
		GENERAL_ERROR("ALDrawContext::End() must be called before ALDrawContext::Draw()\n");
		return GR_GENERIC;
	}

	if (SUCCEEDED(g_fxVertexBuffer->select_vb(reinterpret_cast<IRP_VERTEXBUFFERHANDLE>(g_fxVertexBufferHandle)))
		&& SUCCEEDED(g_fxIndexBuffer->select_ib(FX_DYNAMIC_INDEX_BUFFER, vertexBase, 0, 0)))
	{
		g_fxDraw->draw_indexed_primitive(static_cast<D3DPRIMITIVETYPE>(primitiveType), 0, vertexCount, indexBase, indexCount);
	}
	return GR_OK;
}
