#pragma once

#ifndef LANCER_CMN_OPENGL_H
#define LANCER_CMN_OPENGL_H

#include <RP9/RenderPipeline.h>
#include <x86math/3dMath.h>

/*
 * cmn/OpenGL.h
 *
 * The game's OpenGL-like layer over the render pipeline (DALib::Pipeline):
 * immediate-mode drawing (glBegin / glColor / glTexCoord / glVertex /
 * glEnd), a few render states, the viewport and the projection. The names
 * are GL's, the values are partly the pipeline's:
 *   - the primitive modes are D3DPRIMITIVETYPE's, plus 7 (a line loop), 8
 *     (quads, two triangles of every four vertices) and 9 (a polygon, drawn
 *     as a fan);
 *   - the capabilities are GL's (GL_CULL_FACE, GL_LIGHTING, GL_FOG -
 *     glDisable only -, GL_DEPTH_TEST, GL_BLEND, GL_TEXTURE_2D: the texture of
 *     glBindTexture);
 *   - glBlendFunc takes D3DBLEND values, glDepthFunc D3DCMPFUNC values.
 * The projection functions keep the last projection and skip a set with the
 * same parameters (glFrameReset turns the cache off with configuration option
 * 62).
 */

class Transform;
struct ICamera;

constexpr unsigned int GL_PROJECTION = 0x1701;

constexpr unsigned int GL_POINTS = 1;
constexpr unsigned int GL_LINES = 2;
constexpr unsigned int GL_LINE_STRIP = 3;
constexpr unsigned int GL_TRIANGLES = 4;
constexpr unsigned int GL_TRIANGLE_STRIP = 5;
constexpr unsigned int GL_TRIANGLE_FAN = 6;
constexpr unsigned int GL_LINE_LOOP = 7;
constexpr unsigned int GL_QUADS = 8;
constexpr unsigned int GL_POLYGON = 9;

constexpr unsigned int GL_ONE = D3DBLEND_ONE;
constexpr unsigned int GL_SRC_ALPHA = D3DBLEND_SRCALPHA;
constexpr unsigned int GL_ONE_MINUS_SRC_ALPHA = D3DBLEND_INVSRCALPHA;

constexpr unsigned int GL_CULL_FACE = 0x0B44;
constexpr unsigned int GL_LIGHTING = 0x0B50;
constexpr unsigned int GL_FOG = 0x0B60;
constexpr unsigned int GL_DEPTH_TEST = 0x0B71;
constexpr unsigned int GL_VIEWPORT = 0x0BA2;
constexpr unsigned int GL_BLEND = 0x0BE2;
constexpr unsigned int GL_TEXTURE_2D = 0x0DE1;
constexpr unsigned int GL_DEPTH_BUFFER_BIT = 0x0100;
constexpr unsigned int GL_COLOR_BUFFER_BIT = 0x4000;

// The default state, after the device was made (the size is not used).
void glInit(int width, int height);
// The projection cache's counters and switch, each frame.
void glFrameReset();
void glClearColor(float r, float g, float b, float a);
void glClear(unsigned int mask);
// GL's origin (lower left); file / line name the caller.
void glViewport(int x, int y, int width, int height, const char* file, int line);
// The camera's pane (nullptr: the screen); file / line name the caller.
void glViewportCamera(ICamera* camera, const char* file, int line);

void glBegin(unsigned int mode);
// Draws what glVertex3f collected.
void glEnd();
void glColor3ub(BYTE r, BYTE g, BYTE b);
void glColor3ubv(const BYTE* v);
void glColor3f(float r, float g, float b);
void glColor4ub(BYTE r, BYTE g, BYTE b, BYTE a);
void glColor4ubv(const BYTE* v);
void glColor4f(float r, float g, float b, float a);
void glTexCoord2f(float u, float v);
void glVertex3f(float x, float y, float z);

inline void glVertex3fv(const Vector& v)
{
	glVertex3f(v.x, v.y, v.z);
}

void glEnable(unsigned int cap);
void glDisable(unsigned int cap);
// The texture of GL_TEXTURE_2D; texturing on.
void glBindTexture(IRP_TEXTUREHANDLE texture);
void glBlendFunc(unsigned int src, unsigned int dst);
void glDepthFunc(unsigned int func);
// D3DRS_ZWRITEENABLE.
void glDepthMask(unsigned int flag);
// Linear fog in a colour of three 0 - 1 floats; fog on.
void glFog(const float* color, float start, float end);
// GL_VIEWPORT only.
void glGetIntegerv(unsigned int pname, int* params);

// Does nothing (there is only the projection).
void glMatrixMode(unsigned int mode);
// An orthographic projection; the modelview is the identity.
void glOrtho(float left, float right, float bottom, float top, float znear, float zfar);
// Pixel coordinates of the screen, the origin in the upper left corner.
void glOrthoScreen();
// The pixels of the camera's pane, the origin in its upper left corner.
void glOrthoCamera(ICamera* camera);
void glPerspective(float fovy, float aspect, float znear, float zfar);
void glPerspectiveCamera(ICamera* camera);
// The camera's projection and view.
void glCamera(ICamera* camera);
// The modelview of an object (world: its transform) seen by the camera
// (nullptr: the identity view).
void glWorldTransform(ICamera* camera, const Transform& world);
// The interface's flat parts (scroll bars, tables) drawn in the plane of the
// transform: its modelview (no camera) and flat_blend_states.
void glBeginFlatDraw(const Transform& transform);
void glPushProjection();
void glPopProjection();

// The texture addressing of stage 0 clamped while it exists (wrapped
// afterwards).
struct GLTextureClamp
{
	GLTextureClamp();
	~GLTextureClamp();

	GLTextureClamp(const GLTextureClamp&) = delete;
	GLTextureClamp& operator=(const GLTextureClamp&) = delete;
};

#endif // LANCER_CMN_OPENGL_H
