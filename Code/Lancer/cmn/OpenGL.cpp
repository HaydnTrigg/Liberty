#include <string.h>

#include <DACOM/DACOM.h>
#include <DALib/DALib.h>
#include <RendComp/ICamera.h>
#include <RendComp/View2D.h>
#include <RP9/RenderPipeline.h>
#include <x86math/3dMath.h>
#include <x86math/Matrix4.h>

#include "Config.h"
#include "cmn/OpenGL.h"
#include "cmn/RenderMgr.h"
#include "cmn/RenderStates.h"
#include "cmn/RGBA.h"
#include "cmn/Timing.h"

/*
 * cmn/OpenGL.cpp
 *
 * The game's OpenGL-like layer on DALib's render pipeline. glBegin /
 * glVertex3f / glEnd collect up to GL_MAX_VERTICES vertices with the current
 * colour and texture coordinate and draw them as one D3D primitive; the
 * render states GL names are kept here and set on the pipeline. The
 * projection functions remember the last projection and skip a set with the
 * same parameters; configuration option LIKE_PETAL turns that cache off, and
 * then glPushProjection / glPopProjection save the pipeline's matrix
 * instead.
 */

namespace
{
	// The vertices of the immediate mode.
	struct GLVertex
	{
		float x, y, z;
		U32 color;
		float u, v;
	};

	const U32 GL_VERTEX_FORMAT = D3DFVF_XYZ | D3DFVF_DIFFUSE | D3DFVF_TEX1;
	const U32 GL_MAX_VERTICES = 0x3000;

	// glEnd draws a line loop's closing line and quads (two triangles each)
	// from an index list of its own: at most this many indices, which holds
	// the triangles of GL_MAX_QUAD_INDICES quad indices.
	const int GL_LOCAL_INDICES = 0x1000;
	const int GL_MAX_QUAD_INDICES = GL_LOCAL_INDICES * 4 / 6;

	// The projection the cache holds.
	enum GLProjectionType
	{
		GL_NO_PROJECTION,
		GL_PERSPECTIVE_PROJECTION,
		GL_ORTHO_PROJECTION
	};

	// The layer's state.
	struct GLState
	{
		GLState()
		{
			reset();
		}

		void reset()
		{
			mode = static_cast<U32>(-1);
			max_vertices = GL_MAX_VERTICES;
			vertex_count = 0;
			indexed = false;
			max_indices = GL_MAX_VERTICES;
			index_count = 0;
			modelview.set_identity();
			src_blend = D3DBLEND_ONE;
			dst_blend = D3DBLEND_ONE;
			blend = FALSE;
			depth_test = true;
			depth_mask = TRUE;
			depth_func = D3DCMP_LESSEQUAL;
			texture_enabled = false;
			texture = 0;
			lighting = false;
			projection = GL_NO_PROJECTION;
			saved_projection = GL_NO_PROJECTION;
		}

		U32 mode;						// glBegin's mode (-1: none)
		U32 color;						// the current colour
		float u = 0.0f, v = 0.0f;		// the current texture coordinate
		U32 max_vertices;
		U32 vertex_count;
		bool indexed;					// the indices are the caller's (else glVertex3f's)
		U32 max_indices;
		U32 index_count;
		GLVertex vertices[GL_MAX_VERTICES];
		U16 indices[GL_MAX_VERTICES];
		U32 blend;						// D3DRS_ALPHABLENDENABLE
		U32 src_blend;					// D3DRS_SRCBLEND
		U32 dst_blend;					// D3DRS_DESTBLEND
		bool depth_test;				// D3DRS_ZENABLE
		U32 depth_mask;					// D3DRS_ZWRITEENABLE
		U32 depth_func;					// D3DRS_ZFUNC
		bool texture_enabled;
		IRP_TEXTUREHANDLE texture;
		bool lighting;					// D3DRS_LIGHTING while glEnd draws
		Transform modelview;
		int projection;					// the cached projection's GLProjectionType
		float projection_params[6] = {};
		int saved_projection;			// glPushProjection's copy
		float saved_params[6] = {};
	};

	GLState gl;

	// The projection glPushProjection saves while the cache is off.
	Matrix4 savedProjection;

	bool cacheProjection = true;
	int projectionSkips = 0;			// sets the cache skipped (this frame)
	int projectionSets = 0;				// sets passed on (this frame)

	// The viewport as glViewport got it.
	int viewportX = 0;
	int viewportY = 0;
	int viewportWidth = 0;
	int viewportHeight = 0;

	// The layer's warnings.
	void GLWarning(const char* file, int line, const char* text)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: GL: %s\n", file, line, text);
	}

	// A colour component of 0 - 1 as 0 - 255.
	BYTE ColorComponent(float component)
	{
		return ClampByte(static_cast<int>(component * 255.0f));
	}

	// A float render state's value.
	U32 FloatToDWORD(float f)
	{
		U32 value;
		memcpy(&value, &f, sizeof(value));
		return value;
	}

	// The texture stages for what glEnd draws: the texture times the
	// diffuse colour, or no texture.
	void ApplyTexture()
	{
		if (gl.texture_enabled)
		{
			if (DALib::Pipeline->is_texture(gl.texture) == GR_OK)
			{
				DALib::Pipeline->set_texture_stage_texture(0, gl.texture);
				DALib::Pipeline->set_texture_stage_state(0, D3DTSS_TEXCOORDINDEX, 0);
				set_texture_stage_states(DALib::Pipeline, 0, modulate_stage_states);
				set_texture_stage_states(DALib::Pipeline, 1, disabled_stage_states);
			}
			else
			{
				DALib::Pipeline->set_texture_stage_texture(0, 0);
				set_texture_stage_states(DALib::Pipeline, 0, disabled_stage_states);
				gl.texture = 0;
			}
		}
		else
		{
			DALib::Pipeline->set_texture_stage_texture(0, 0);
			set_texture_stage_states(DALib::Pipeline, 0, disabled_stage_states);
		}
	}

	// The depth states from the state.
	void ApplyDepth()
	{
		DALib::Pipeline->set_render_state(D3DRS_ZFUNC, gl.depth_func);
		DALib::Pipeline->set_render_state(D3DRS_ZENABLE, gl.depth_test ? D3DZB_TRUE : D3DZB_FALSE);
		DALib::Pipeline->set_render_state(D3DRS_ZWRITEENABLE, gl.depth_mask);
	}

	// Remembers a projection of 'count' parameters in the cache; false if it
	// is the one set already.
	bool CacheProjection(GLProjectionType type, const float* params, int count)
	{
		bool changed = gl.projection != type;
		for (int i = 0; i < count; i++)
		{
			changed = changed || gl.projection_params[i] != params[i];
			gl.projection_params[i] = params[i];
		}

		if (!changed)
		{
			projectionSkips++;
			return false;
		}

		projectionSets++;
		gl.projection = type;
		return true;
	}
}

void glInit(int width, int height)
{
	gl.reset();
}

void glFrameReset()
{
	projectionSets = 0;
	projectionSkips = 0;
	cacheProjection = GetConfigOption(CONFIG_LIKE_PETAL) == 0;
}

void glClearColor(float r, float g, float b, float a)
{
	const D3DCOLOR color = D3DCOLOR_RGBA(ColorComponent(r), ColorComponent(g), ColorComponent(b), ColorComponent(a));
	DALib::Pipeline->set_pipeline_state(RP_CLEAR_COLOR, color);
}

void glClear(unsigned int mask)
{
	U32 flags = 0;
	if (mask & GL_COLOR_BUFFER_BIT)
	{
		flags = RP_CLEAR_COLOR_BIT;
	}

	if (mask & GL_DEPTH_BUFFER_BIT)
	{
		flags |= RP_CLEAR_DEPTH_BIT;
	}

	DALib::Pipeline->set_depth_range(0.0f, 1.0f);
	DALib::Pipeline->clear_buffers(flags, nullptr);
}

void glViewport(int x, int y, int width, int height, const char* file, int line)
{
	viewportX = x;
	viewportY = y;
	viewportWidth = width;
	viewportHeight = height;
	DALib::Pipeline->set_viewport(x, screenHeight - y - height, width, height);
}

void glBegin(unsigned int mode)
{
	gl.mode = mode;
	gl.index_count = 0;
	if (!gl.indexed)
	{
		gl.vertex_count = 0;
	}
}

void glEnd()
{
	DALib::Pipeline->set_render_state(D3DRS_CLIPPING, TRUE);
	ApplyTexture();

	if (gl.vertex_count > 0)
	{
		set_render_states(DALib::Pipeline, vertex_color_states);

		U32 lighting;
		U16 indices[GL_LOCAL_INDICES];
		DALib::Pipeline->get_render_state(D3DRS_LIGHTING, &lighting);
		DALib::Pipeline->set_render_state(D3DRS_LIGHTING, gl.lighting);
		DALib::Pipeline->set_modelview(gl.modelview);

		switch (gl.mode)
		{
		case GL_POINTS:
			DALib::Pipeline->draw_primitive(D3DPT_POINTLIST, GL_VERTEX_FORMAT, gl.vertices, gl.vertex_count, 0);
			break;

		case GL_LINES:
			if (gl.indexed)
			{
				DALib::Pipeline->draw_indexed_primitive(D3DPT_LINELIST, GL_VERTEX_FORMAT, gl.vertices, gl.vertex_count, gl.indices, gl.index_count, 0);
			}
			else
			{
				DALib::Pipeline->draw_primitive(D3DPT_LINELIST, GL_VERTEX_FORMAT, gl.vertices, gl.vertex_count, 0);
			}
			break;

		case GL_LINE_STRIP:
			DALib::Pipeline->draw_primitive(D3DPT_LINESTRIP, GL_VERTEX_FORMAT, gl.vertices, gl.vertex_count, 0);
			break;

		case GL_LINE_LOOP:
			// The strip, then the line from the last vertex back to the
			// first.
			DALib::Pipeline->draw_primitive(D3DPT_LINESTRIP, GL_VERTEX_FORMAT, gl.vertices, gl.vertex_count, 0);
			indices[0] = static_cast<U16>(gl.vertex_count - 1);
			indices[1] = 0;
			DALib::Pipeline->draw_indexed_primitive(D3DPT_LINELIST, GL_VERTEX_FORMAT, gl.vertices, gl.vertex_count, indices, 2, 0);
			break;

		case GL_TRIANGLES:
			if (gl.indexed)
			{
				DALib::Pipeline->draw_indexed_primitive(D3DPT_TRIANGLELIST, GL_VERTEX_FORMAT, gl.vertices, gl.vertex_count, gl.indices, gl.index_count, 0);
			}
			else
			{
				DALib::Pipeline->draw_primitive(D3DPT_TRIANGLELIST, GL_VERTEX_FORMAT, gl.vertices, gl.vertex_count, 0);
			}
			break;

		case GL_TRIANGLE_STRIP:
			DALib::Pipeline->draw_primitive(D3DPT_TRIANGLESTRIP, GL_VERTEX_FORMAT, gl.vertices, gl.vertex_count, 0);
			break;

		case GL_QUADS:
			{
				// Each quad as two triangles; the quads beyond what the
				// local index list holds are not drawn.
				int count = gl.index_count;
				if (count >= GL_MAX_QUAD_INDICES)
				{
					count = GL_MAX_QUAD_INDICES;
				}

				int n = 0;
				for (int i = 0; i + 3 < count; i += 4, n += 6)
				{
					indices[n + 0] = gl.indices[i + 0];
					indices[n + 1] = gl.indices[i + 1];
					indices[n + 2] = gl.indices[i + 2];
					indices[n + 3] = gl.indices[i + 0];
					indices[n + 4] = gl.indices[i + 2];
					indices[n + 5] = gl.indices[i + 3];
				}

				DALib::Pipeline->draw_indexed_primitive(D3DPT_TRIANGLELIST, GL_VERTEX_FORMAT, gl.vertices, gl.vertex_count, indices, n, 0);
			}
			break;

		case GL_TRIANGLE_FAN:
		case GL_POLYGON:
			DALib::Pipeline->draw_primitive(D3DPT_TRIANGLEFAN, GL_VERTEX_FORMAT, gl.vertices, gl.vertex_count, 0);
			break;

		default:
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: glEnd invalid vertex mode (0x%X)\n", __FILE__, __LINE__, gl.mode);
			break;
		}

		set_render_states(DALib::Pipeline, no_vertex_color_states);
		DALib::Pipeline->set_render_state(D3DRS_LIGHTING, lighting);
	}

	gl.mode = static_cast<U32>(-1);
	gl.vertex_count = 0;
	gl.index_count = 0;
	gl.indexed = false;
	gl.texture_enabled = false;
	gl.texture = 0;
	DALib::Pipeline->set_texture_stage_texture(0, 0);
}

void glColor3ub(BYTE r, BYTE g, BYTE b)
{
	gl.color = D3DCOLOR_XRGB(r, g, b);
}

void glColor3ubv(const BYTE* v)
{
	gl.color = D3DCOLOR_XRGB(v[0], v[1], v[2]);
}

void glColor3f(float r, float g, float b)
{
	glColor3ub(ColorComponent(r), ColorComponent(g), ColorComponent(b));
}

void glColor4ub(BYTE r, BYTE g, BYTE b, BYTE a)
{
	gl.color = D3DCOLOR_RGBA(r, g, b, a);
}

void glColor4ubv(const BYTE* v)
{
	gl.color = D3DCOLOR_RGBA(v[0], v[1], v[2], v[3]);
}

void glColor4f(float r, float g, float b, float a)
{
	glColor4ub(ColorComponent(r), ColorComponent(g), ColorComponent(b), ColorComponent(a));
}

void glTexCoord2f(float u, float v)
{
	gl.u = u;
	gl.v = v;
}

void glVertex3f(float x, float y, float z)
{
	if (gl.index_count < gl.max_indices && gl.vertex_count < gl.max_vertices)
	{
		gl.indices[gl.index_count++] = static_cast<U16>(gl.vertex_count);
		GLVertex& vertex = gl.vertices[gl.vertex_count++];
		vertex.x = x;
		vertex.y = y;
		vertex.z = z;
		vertex.color = gl.color;
		vertex.u = gl.u;
		vertex.v = gl.v;
		return;
	}

	// Reported at most once a second.
	static float lastWarning = 0.0f;
	const float now = static_cast<float>(Timing_GetTotalTime());
	if (now - lastWarning > 1.0f)
	{
		lastWarning = now;
		GLWarning(__FILE__, __LINE__, "glVertex overflow");
	}
}

void glEnable(unsigned int cap)
{
	switch (cap)
	{
	case GL_CULL_FACE:
		DALib::Pipeline->set_render_state(D3DRS_CULLMODE, D3DCULL_CW);
		break;

	case GL_LIGHTING:
		gl.lighting = true;
		break;

	case GL_DEPTH_TEST:
		gl.depth_test = true;
		ApplyDepth();
		break;

	case GL_BLEND:
		gl.blend = TRUE;
		DALib::Pipeline->set_render_state(D3DRS_ALPHABLENDENABLE, TRUE);
		break;

	case GL_TEXTURE_2D:
		gl.texture_enabled = true;
		break;

	default:
		GLWarning(__FILE__, __LINE__, "glEnable - invalid");
		break;
	}
}

void glDisable(unsigned int cap)
{
	switch (cap)
	{
	case GL_CULL_FACE:
		DALib::Pipeline->set_render_state(D3DRS_CULLMODE, D3DCULL_NONE);
		break;

	case GL_LIGHTING:
		gl.lighting = false;
		break;

	case GL_FOG:
		DALib::Pipeline->set_render_state(D3DRS_FOGENABLE, FALSE);
		DALib::Pipeline->set_render_state(D3DRS_FOGTABLEMODE, D3DFOG_NONE);
		DALib::Pipeline->set_render_state(D3DRS_FOGVERTEXMODE, D3DFOG_NONE);
		DALib::Pipeline->set_render_state(D3DRS_FOGCOLOR, 0);
		DALib::Pipeline->set_render_state(D3DRS_FOGSTART, 0);
		DALib::Pipeline->set_render_state(D3DRS_FOGEND, 0);
		DALib::Pipeline->set_render_state(D3DRS_FOGDENSITY, 0);
		break;

	case GL_DEPTH_TEST:
		gl.depth_test = false;
		ApplyDepth();
		break;

	case GL_BLEND:
		gl.blend = FALSE;
		DALib::Pipeline->set_render_state(D3DRS_ALPHABLENDENABLE, FALSE);
		break;

	case GL_TEXTURE_2D:
		gl.texture_enabled = false;
		DALib::Pipeline->set_texture_stage_texture(0, 0);
		break;

	default:
		GLWarning(__FILE__, __LINE__, "glDisable");
		break;
	}
}

void glBindTexture(IRP_TEXTUREHANDLE texture)
{
	gl.texture = texture;
	gl.texture_enabled = true;
}

void glBlendFunc(unsigned int src, unsigned int dst)
{
	gl.src_blend = src;
	gl.dst_blend = dst;
	DALib::Pipeline->set_render_state(D3DRS_SRCBLEND, gl.src_blend);
	DALib::Pipeline->set_render_state(D3DRS_DESTBLEND, gl.dst_blend);
	DALib::Pipeline->set_render_state(D3DRS_ALPHABLENDENABLE, gl.blend);
}

void glDepthFunc(unsigned int func)
{
	gl.depth_func = func;
	ApplyDepth();
}

void glDepthMask(unsigned int flag)
{
	gl.depth_mask = flag;
	ApplyDepth();
}

void glOrtho(float left, float right, float bottom, float top, float znear, float zfar)
{
	const Transform identity;
	gl.modelview = identity;

	U32 viewspace = TRUE;
	DALib::Pipeline->get_pipeline_state(RP_VIEWSPACE_LIGHTS, &viewspace);
	if (viewspace)
	{
		DALib::Pipeline->set_modelview(identity);
	}
	else
	{
		DALib::Pipeline->set_world(identity);
		DALib::Pipeline->set_view(identity);
	}

	if (cacheProjection)
	{
		const float params[6] = { left, right, bottom, top, znear, zfar };
		if (!CacheProjection(GL_ORTHO_PROJECTION, params, 6))
		{
			return;
		}
	}

	DALib::Pipeline->set_ortho(left, right, bottom, top, znear, zfar);
}

void glGetIntegerv(unsigned int pname, int* params)
{
	if (pname == GL_VIEWPORT)
	{
		params[0] = viewportX;
		params[1] = viewportY;
		params[2] = viewportWidth;
		params[3] = viewportHeight;
	}
}

GLTextureClamp::GLTextureClamp()
{
	DALib::Pipeline->set_texture_stage_state(0, D3DTSS_ADDRESSU, D3DTADDRESS_CLAMP);
	DALib::Pipeline->set_texture_stage_state(0, D3DTSS_ADDRESSV, D3DTADDRESS_CLAMP);
}

GLTextureClamp::~GLTextureClamp()
{
	DALib::Pipeline->set_texture_stage_state(0, D3DTSS_ADDRESSU, D3DTADDRESS_WRAP);
	DALib::Pipeline->set_texture_stage_state(0, D3DTSS_ADDRESSV, D3DTADDRESS_WRAP);
}

void glFog(const float* color, float start, float end)
{
	const BYTE r = ColorComponent(color[0]);
	const BYTE g = ColorComponent(color[1]);
	const BYTE b = ColorComponent(color[2]);

	// By pixel where the device can, else by vertex.
	U32 fogw = FALSE;
	DALib::Pipeline->query_device_ability(RP_A_FOG_W, &fogw);
	if (!fogw)
	{
		DALib::Pipeline->set_render_state(D3DRS_FOGTABLEMODE, D3DFOG_NONE);
		DALib::Pipeline->set_render_state(D3DRS_FOGVERTEXMODE, D3DFOG_LINEAR);
	}
	else
	{
		DALib::Pipeline->set_render_state(D3DRS_FOGTABLEMODE, D3DFOG_LINEAR);
		DALib::Pipeline->set_render_state(D3DRS_FOGVERTEXMODE, D3DFOG_NONE);
		DALib::Pipeline->set_render_state(D3DRS_RANGEFOGENABLE, FALSE);
	}

	DALib::Pipeline->set_render_state(D3DRS_FOGCOLOR, D3DCOLOR_RGBA(r, g, b, 0xFF));
	DALib::Pipeline->set_render_state(D3DRS_FOGSTART, FloatToDWORD(start));
	DALib::Pipeline->set_render_state(D3DRS_FOGEND, FloatToDWORD(end));
	DALib::Pipeline->set_render_state(D3DRS_FOGENABLE, TRUE);
}

void glOrthoScreen()
{
	glOrtho(0.0f, static_cast<float>(screenWidth), static_cast<float>(screenHeight), 0.0f, -1.0f, 1.0f);
}

void glViewportCamera(ICamera* camera, const char* file, int line)
{
	int x, y, width, height;
	if (camera != nullptr)
	{
		const ViewRect* pane = camera->get_pane();
		x = pane->x0;
		y = pane->y0;
		width = pane->x1 - pane->x0 + 1;
		height = pane->y1 - pane->y0 + 1;
	}
	else
	{
		x = 0;
		y = 0;
		width = screenWidth;
		height = screenHeight;
	}

	glViewport(x, screenHeight - y - height, width, height, file, line);
}

void glWorldTransform(ICamera* camera, const Transform& world)
{
	if (camera != nullptr)
	{
		gl.modelview = camera->get_inverse_transform() * world;
	}
	else
	{
		gl.modelview = world;
	}

	U32 viewspace = TRUE;
	DALib::Pipeline->get_pipeline_state(RP_VIEWSPACE_LIGHTS, &viewspace);
	if (viewspace)
	{
		DALib::Pipeline->set_modelview(gl.modelview);
	}
	else
	{
		if (camera != nullptr)
		{
			DALib::Pipeline->set_view(camera->get_inverse_transform());
		}
		else
		{
			DALib::Pipeline->set_view(Transform());
		}

		DALib::Pipeline->set_world(world);
	}
}

void glBeginFlatDraw(const Transform& transform)
{
	glWorldTransform(nullptr, transform);
	set_render_states(DALib::Pipeline, flat_blend_states);
}

void glOrthoCamera(ICamera* camera)
{
	const ViewRect* pane = camera->get_pane();
	glOrtho(0.0f, static_cast<float>(pane->x1 - pane->x0 + 1), static_cast<float>(pane->y1 - pane->y0 + 1), 0.0f, -1.0f, 1.0f);
}

void glPerspective(float fovy, float aspect, float znear, float zfar)
{
	if (cacheProjection)
	{
		const float params[4] = { fovy, aspect, znear, zfar };
		if (!CacheProjection(GL_PERSPECTIVE_PROJECTION, params, 4))
		{
			return;
		}
	}

	DALib::Pipeline->set_perspective(fovy, aspect, znear, zfar);
}

void glPerspectiveCamera(ICamera* camera)
{
	glPerspective(camera->get_fovy(), camera->get_aspect(), camera->get_znear(), camera->get_zfar());
}

void glCamera(ICamera* camera)
{
	glPerspectiveCamera(camera);
	glWorldTransform(nullptr, camera->get_inverse_transform());
}

void glMatrixMode(unsigned int mode)
{
}

void glPushProjection()
{
	if (cacheProjection)
	{
		gl.saved_projection = gl.projection;
		memcpy(gl.saved_params, gl.projection_params, sizeof(gl.saved_params));
	}
	else
	{
		DALib::Pipeline->get_projection(savedProjection);
	}
}

void glPopProjection()
{
	if (cacheProjection)
	{
		if (gl.saved_projection == GL_PERSPECTIVE_PROJECTION)
		{
			glPerspective(gl.saved_params[0], gl.saved_params[1], gl.saved_params[2], gl.saved_params[3]);
		}
		else if (gl.saved_projection == GL_ORTHO_PROJECTION)
		{
			glOrtho(gl.saved_params[0], gl.saved_params[1], gl.saved_params[2], gl.saved_params[3], gl.saved_params[4], gl.saved_params[5]);
		}

		gl.saved_projection = GL_NO_PROJECTION;
	}
	else
	{
		DALib::Pipeline->set_projection(savedProjection);
	}
}
