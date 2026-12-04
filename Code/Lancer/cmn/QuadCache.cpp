#include <Core/Immortal.h>
#include <math.h>
#include <string.h>

#include <map>
#include <memory>
#include <vector>

#include <DALib/DALib.h>
#include <RendComp/ICamera.h>
#include <RendComp/View2D.h>
#include <RP9/RPDraw.h>
#include <RP9/RPIndexBuffer.h>
#include <RP9/RenderPipeline.h>
#include <RP9/VertexBufferManager.h>
#include <x86math/Transform.h>

#include "cmn/OpenGL.h"
#include "cmn/QuadCache.h"
#include "cmn/RenderMgr.h"
#include "cmn/RenderStates.h"

/*
 * cmn/QuadCache.cpp
 *
 * The quad cache. Each group keeps its batches in a list; a batch that has
 * been drawn goes back to the group's spare batches and is used again for
 * the next texture. Flush draws a group's batches through the vertex buffer
 * manager, the index buffer and the draw interface with the 2D render
 * states.
 */

namespace QuadCache
{
	static const U32 VERTEX_FORMAT = D3DFVF_XYZRHW | D3DFVF_DIFFUSE | D3DFVF_SPECULAR | D3DFVF_TEX1;

	void Batch::render(IRenderPipeline8B* rp, IVertexBufferManager* vbm, IRPIndexBuffer* ib, IRPDraw* draw)
	{
		rp->set_texture_stage_texture(0, reinterpret_cast<IRP_TEXTUREHANDLE>(static_cast<UINT_PTR>(texture)));
		switch (blend)
		{
		case 1:
			rp->set_render_state(D3DRS_SRCBLEND, D3DBLEND_ONE);
			rp->set_render_state(D3DRS_DESTBLEND, D3DBLEND_ONE);
			break;
		case 2:
			rp->set_render_state(D3DRS_SRCBLEND, D3DBLEND_SRCALPHA);
			rp->set_render_state(D3DRS_DESTBLEND, D3DBLEND_INVSRCALPHA);
			break;
		}
		rp->set_render_state(D3DRS_ALPHABLENDENABLE, blend != 0);

		const U32 count = num_vertices();
		VertexBufferAcquire vb;
		if (count != 0 && SUCCEEDED(vbm->acquire_vertex_buffer(static_cast<D3DFORMAT>(VERTEX_FORMAT), count, &vb)))
		{
			Vertex* v = static_cast<Vertex*>(vb.lockptr);
			for (const Quad& q : quads)
			{
				v[0].set(q.rect.x0, q.rect.y0, q.z, q.rhw, q.color, q.uv.x0, q.uv.y0);
				v[1].set(q.rect.x0, q.rect.y1, q.z, q.rhw, q.color, q.uv.x0, q.uv.y1);
				v[2].set(q.rect.x1, q.rect.y1, q.z, q.rhw, q.color, q.uv.x1, q.uv.y1);
				v[3].set(q.rect.x1, q.rect.y0, q.z, q.rhw, q.color, q.uv.x1, q.uv.y0);
				v += 4;
			}
			if (!verts.empty())
			{
				memcpy(v, verts.data(), verts.size() * sizeof(Vertex));
			}
			vbm->release_vertex_buffer(&vb);

			// Two triangles of every four vertices.
			const U32 num_quads = count / 4;
			const U32 num_indices = num_quads * 6;
			U32 start = 0;
			void* data = nullptr;
			if (SUCCEEDED(ib->lock_ib(IRP_INVALID_IB_HANDLE, &start, data, num_indices)))
			{
				U16* indices = static_cast<U16*>(data);
				U16 index = 0;
				for (U32 i = 0; i < num_quads; i++)
				{
					indices[0] = index;
					indices[1] = index + 1;
					indices[2] = index + 2;
					indices[3] = index;
					indices[4] = index + 2;
					indices[5] = index + 3;
					indices += 6;
					index += 4;
				}
				ib->unlock_ib(IRP_INVALID_IB_HANDLE);
				if (SUCCEEDED(ib->select_ib(IRP_INVALID_IB_HANDLE, vb.lock_offset, 0, 0)))
				{
					draw->draw_indexed_primitive(D3DPT_TRIANGLELIST, 0, count, start, num_indices);
				}
			}
		}

		rp->set_render_state(D3DRS_ALPHABLENDENABLE, FALSE);
	}

	// The batches of one group.
	struct BatchList
	{
		// The batch the next quads of an image go to (see GetBatch).
		Batch* get_batch(const QuadImage& img, int blend, bool search)
		{
			image = img;
			if (current != nullptr && (current->texture != image.texture || current->blend != blend))
			{
				current = nullptr;
				if (search)
				{
					for (const std::unique_ptr<Batch>& batch : active)
					{
						if (batch->texture == image.texture && batch->blend == blend)
						{
							current = batch.get();
							break;
						}
					}
				}
			}
			if (current == nullptr)
			{
				if (spare.empty())
				{
					active.push_back(std::make_unique<Batch>());
				}
				else
				{
					active.push_back(std::move(spare.back()));
					spare.pop_back();
				}
				current = active.back().get();
				current->init(image.texture, blend);
			}
			return current;
		}

		// Draws the batches in the order they were made; they become spare.
		void draw()
		{
			for (std::unique_ptr<Batch>& batch : active)
			{
				if (batch->num_vertices() != 0)
				{
					batch->render(DALib::Pipeline, DALib::VertexBuffer, DALib::RPIndexBuffer, DALib::RPDraw);
				}
				spare.push_back(std::move(batch));
			}
			active.clear();
			current = nullptr;
		}

		std::vector<std::unique_ptr<Batch>> spare;
		std::vector<std::unique_ptr<Batch>> active;
		Batch* current = nullptr;
		QuadImage image = {};		// what the next billboards and flares show
	};

	// Made on first use and never destroyed: Main_Shutdown (atexit) may

	// still use it.

	static Immortal<std::map<QuadGroup, BatchList>> listsStorage;

	static std::map<QuadGroup, BatchList>& lists = listsStorage;
	static QuadGroup currentGroup = noGroup;
	static BatchList* currentList = nullptr;		// the current group's

	QuadImage defaultImage = { 0, { 0.0f, 0.0f, 1.0f, 1.0f } };

	void SetGroup(QuadGroup group)
	{
		if (currentGroup != group)
		{
			currentGroup = group;
			currentList = nullptr;
		}
	}

	void Clear()
	{
		lists.clear();
		currentGroup = noGroup;
		currentList = nullptr;
	}

	// The current group's list; a new one starts with a batch of the default
	// image.
	static BatchList* GetList()
	{
		if (currentList == nullptr)
		{
			auto [it, inserted] = lists.try_emplace(currentGroup);
			currentList = &it->second;
			if (inserted)
			{
				currentList->get_batch(defaultImage, 0, true);
			}
		}
		return currentList;
	}

	Batch* GetBatch(const QuadImage& image, int blend, bool search)
	{
		return GetList()->get_batch(image, blend, search);
	}

	// Projects a sphere: its screen position, half size and depth. False if it
	// is behind the near plane or smaller than a pixel.
	static bool Project(ICamera* camera, const Vector& pos, float radius, float* x, float* y, float* sx, float* sy, float* rhw)
	{
		const Vector v = camera->get_inverse_transform().rotate_translate(pos);
		if (v.z - camera->get_znear() >= 0.0f)
		{
			return false;
		}

		const float w = -1.0f / v.z;
		*rhw = w;

		const float px = camera->get_hpc() * camera->get_znear();
		const float py = camera->get_vpc() * camera->get_znear();

		const float hx = px * w * radius * 0.5f;
		*sx = hx;
		*sy = fabsf(py * w * radius * 0.5f);
		if (hx < 1.0f)
		{
			return false;
		}

		const ViewRect* pane = camera->get_pane();
		const float height = static_cast<float>(pane->y1 - pane->y0);
		const float width = static_cast<float>(pane->x1 - pane->x0);
		*x = width * 0.5f + v.x * px * w + pane->x0;
		*y = v.y * py * w + pane->y0 + height * 0.5f;
		return true;
	}

	void AddBillboard(ICamera* camera, const Vector& pos, DWORD color, float size, float angle)
	{
		float x, y, sx, sy, rhw;
		if (!Project(camera, pos, size, &x, &y, &sx, &sy, &rhw))
		{
			return;
		}

		BatchList* list = GetList();
		const ViewRect* pane = camera->get_pane();
		const float z = 1.0f - camera->get_znear() * rhw;

		if (!(fabsf(angle) > 0.00001f))
		{
			QuadRect uv = list->image.uv;
			QuadRect r;
			r.x0 = static_cast<float>(x - sx + 0.5);
			r.x1 = static_cast<float>(x + sx + 0.5);
			r.y0 = static_cast<float>(y - sy + 0.5);
			r.y1 = static_cast<float>(y + sy + 0.5);

			if (!Clip(&r.x0, &r.x1, &uv.x0, &uv.x1, static_cast<float>(pane->x0), static_cast<float>(pane->x1), sx + sx) ||
				!Clip(&r.y0, &r.y1, &uv.y0, &uv.y1, static_cast<float>(pane->y0), static_cast<float>(pane->y1), sy + sy))
			{
				return;
			}

			Quad* q = list->current->add_quad();
			q->rect = r;
			q->z = z;
			q->rhw = rhw;
			q->uv = uv;
			q->color = color;
		}
		else
		{
			// The corners turned on the screen; all of them must be inside the
			// pane.
			const float c = cosf(angle);
			const float s = sinf(angle);
			const float cx = c * sx;
			const float sx2 = sx * s;
			const float cy = c * sy;
			const float sy2 = s * sy;

			float xs[4];
			float ys[4];
			xs[0] = x - cx - sy2;
			ys[0] = sx2 + y - cy;
			xs[1] = x - cx + sy2;
			ys[1] = cy + sx2 + y;
			xs[2] = sy2 + cx + x;
			ys[2] = y - sx2 + cy;
			xs[3] = cx + x - sy2;
			ys[3] = y - sx2 - cy;

			for (int i = 0; i < 4; i++)
			{
				if (xs[i] < pane->x0 || xs[i] >= pane->x1 || ys[i] < pane->y0 || ys[i] >= pane->y1)
				{
					return;
				}
			}

			const QuadRect& uv = list->image.uv;
			Vertex* v = list->current->add_vertices(4);
			v[0].set(xs[0], ys[0], z, rhw, color, uv.x0, uv.y0);
			v[1].set(xs[1], ys[1], z, rhw, color, uv.x0, uv.y1);
			v[2].set(xs[2], ys[2], z, rhw, color, uv.x1, uv.y1);
			v[3].set(xs[3], ys[3], z, rhw, color, uv.x1, uv.y0);
		}
	}

	// One quad of a flare: a colour (RGB, 0 - 1; nearly black is not drawn)
	// over the current image, clipped to the pane.
	static void AddFlareQuad(BatchList* list, const ViewRect* pane, const float* color, float x, float y, float z, float rhw,
		float sx, float sy)
	{
		const DWORD r = static_cast<DWORD>(color[0] * 255.0f);
		const DWORD g = static_cast<DWORD>(color[1] * 255.0f);
		const DWORD b = static_cast<DWORD>(color[2] * 255.0f);
		if (r + g + b <= 1)
		{
			return;
		}

		QuadRect q;
		q.x0 = x - sx;
		q.x1 = x + sx;
		q.y0 = y - sy;
		q.y1 = y + sy;
		QuadRect uv = list->image.uv;

		if (Clip(&q.x0, &q.x1, &uv.x0, &uv.x1, static_cast<float>(pane->x0), static_cast<float>(pane->x1), sx + sx) &&
			Clip(&q.y0, &q.y1, &uv.y0, &uv.y1, static_cast<float>(pane->y0), static_cast<float>(pane->y1), sy + sy))
		{
			Quad* quad = list->current->add_quad();
			quad->rect = q;
			quad->z = z;
			quad->rhw = rhw;
			quad->uv = uv;
			quad->color = D3DCOLOR_XRGB(r, g, b);
		}
	}

	bool AddFlare(ICamera* camera, const Vector& pos, const float* color1, const float* color2, float size1, float size2)
	{
		// Pulled a little towards the camera.
		Vector p = camera->get_inverse_transform().rotate_translate(pos);
		p.z = static_cast<float>(p.z - p.z * 0.001);
		if (p.z - camera->get_znear() >= 0.0f)
		{
			return false;
		}

		const float rhw = -1.0f / p.z;
		const float px = camera->get_hpc() * camera->get_znear();
		const float py = camera->get_vpc() * camera->get_znear();

		const float sx1 = px * rhw * size1;
		const float sy1 = fabsf(py * rhw * size1);
		const float sx2 = px * rhw * size2;
		const float sy2 = fabsf(py * rhw * size2);
		if (sx1 < 1.0f && sx2 < 1.0f)
		{
			return false;
		}

		const ViewRect* pane = camera->get_pane();
		const float width = static_cast<float>(pane->x1 - pane->x0);
		const float height = static_cast<float>(pane->y1 - pane->y0);
		const float x = width * 0.5f + p.x * px * rhw + pane->x0;
		const float y = height * 0.5f + p.y * py * rhw + pane->y0;
		const float z = 1.0f - camera->get_znear() * rhw;

		BatchList* list = GetList();
		if (sx1 > 1.0f)
		{
			AddFlareQuad(list, pane, color1, x, y, z, rhw, sx1, sy1);
		}
		if (sx2 > 1.0f)
		{
			AddFlareQuad(list, pane, color2, x, y, z, rhw, sx2, sy2);
		}
		return true;
	}

	// The 2D render states of Flush and DrawImage: unlit, vertex colours,
	// modulated texture, clamped addressing.
	static void Set2DStates(IRenderPipeline8B* rp)
	{
		set_render_states(rp, unlit_opaque_states);
		set_render_states(rp, vertex_color_states);
		rp->set_texture_stage_state(0, D3DTSS_TEXCOORDINDEX, 0);
		set_texture_stage_states(rp, 0, modulate_stage_states);
		set_texture_stage_states(rp, 1, disabled_stage_states);
		rp->set_texture_stage_state(0, D3DTSS_TEXTURETRANSFORMFLAGS, D3DTTFF_DISABLE);
		rp->set_texture_stage_state(0, D3DTSS_ADDRESSU, D3DTADDRESS_CLAMP);
		rp->set_texture_stage_state(0, D3DTSS_ADDRESSV, D3DTADDRESS_CLAMP);
	}

	static void Reset2DStates(IRenderPipeline8B* rp)
	{
		set_render_states(rp, no_vertex_color_states);
		rp->set_texture_stage_state(0, D3DTSS_ADDRESSU, D3DTADDRESS_WRAP);
		rp->set_texture_stage_state(0, D3DTSS_ADDRESSV, D3DTADDRESS_WRAP);
	}

	void Flush(IRenderPipeline8B* rp, QuadGroup group)
	{
		ScopedRenderState clipping(rp, D3DRS_CLIPPING, FALSE);
		ScopedRenderState ambient(rp, D3DRS_AMBIENT, 0xFFFFFFFF);
		ScopedRenderState cull(rp, D3DRS_CULLMODE, D3DCULL_NONE);
		Set2DStates(rp);

		if (group == currentGroupKey)
		{
			GetList()->draw();
		}
		else
		{
			auto it = lists.find(group);
			if (it != lists.end())
			{
				it->second.draw();
			}
		}

		Reset2DStates(rp);
		SetGroup(noGroup);
	}

	int Clip(float* lo, float* hi, float* tlo, float* thi, float min, float max, float size)
	{
		if (*hi < min || *lo >= max)
		{
			return 0;
		}

		int result = 1;
		const float range = *thi - *tlo;
		float d = min - *lo;
		if (d > 0.0f)
		{
			*lo = *lo + d;
			*tlo = *tlo + range * (d / size);
			result = -1;
		}

		d = max - *hi;
		if (d < 0.0f)
		{
			*hi = *hi + d;
			*thi = *thi + range * (d / size);
			result = -1;
		}
		return result;
	}

	void DrawImage(IRP_TEXTUREHANDLE texture, U32 color, BIGIMAGERECT* rect, BIGIMAGEUV* uv)
	{
		IRenderPipeline8B* rp = DALib::Pipeline;

		glPushProjection();
		glOrthoScreen();

		ScopedRenderState clipping(rp, D3DRS_CLIPPING, FALSE);
		ScopedRenderState ambient(rp, D3DRS_AMBIENT, 0xFFFFFFFF);
		ScopedRenderState cull(rp, D3DRS_CULLMODE, D3DCULL_NONE);
		Set2DStates(rp);

		// Images are drawn with point filtering.
		U32 mag_filter;
		U32 min_filter;
		rp->get_texture_stage_state(0, D3DTSS_MAGFILTER, &mag_filter);
		rp->get_texture_stage_state(0, D3DTSS_MINFILTER, &min_filter);
		rp->set_texture_stage_state(0, D3DTSS_MAGFILTER, D3DTEXF_POINT);
		rp->set_texture_stage_state(0, D3DTSS_MINFILTER, D3DTEXF_POINT);

		ScopedRenderState zfunc(rp, D3DRS_ZFUNC, D3DCMP_ALWAYS);
		ScopedRenderState zwrite(rp, D3DRS_ZWRITEENABLE, FALSE);

		SetGroup("image");

		// The tile's corners: uv[0] top left, uv[3] bottom right.
		QuadImage image;
		image.texture = reinterpret_cast<uintptr_t>(texture);
		image.uv.x0 = uv[0].u;
		image.uv.y0 = uv[3].v;
		image.uv.y1 = uv[0].v;
		image.uv.x1 = uv[3].u;
		Batch* batch = GetBatch(image, 2, false);

		QuadRect r = { rect->left, rect->bottom, rect->right, rect->top };
		if (Clip(&r.x0, &r.x1, &image.uv.x0, &image.uv.x1, 0.0f, static_cast<float>(screenWidth - 1), r.x1 - r.x0) &&
			Clip(&r.y0, &r.y1, &image.uv.y0, &image.uv.y1, 0.0f, static_cast<float>(screenHeight - 1), r.y1 - r.y0))
		{
			batch->add_quad(r, image.uv, color);
			Flush(rp, currentGroupKey);
		}

		Reset2DStates(rp);
		rp->set_texture_stage_state(0, D3DTSS_MAGFILTER, mag_filter);
		rp->set_texture_stage_state(0, D3DTSS_MINFILTER, min_filter);
		glPopProjection();
	}
}
