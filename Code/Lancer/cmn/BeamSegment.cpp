#include <math.h>

#include <Common/Common.h>
#include <DALib/DALib.h>
#include <RP9/RPTexture.h>
#include <Shading/ITextureLibrary.h>
#include <x86math/Quaternion.h>

#include "cmn/BeamSegment.h"
#include "cmn/OpenGL.h"

/*
 * cmn/BeamSegment.cpp
 *
 * Wire spheres (rings and meridians) and beams (straight strips or bulbs:
 * arcs around a centre) drawn through the OpenGL-like layer. A beam's inner
 * points wander at random; textured, each piece is a camera-facing quad
 * added to the screen.
 */

// The points of a sphere's rings: rings x segments, pole to pole (at most 256
// segments).
static void SpherePoints(Vector* points, float radius, int segments, int rings)
{
	float cosines[256];
	float sines[256];

	const float ring_step = PI / (rings - 1);
	const float segment_step = (2.0 * PI) / segments;

	float angle = 0.0f;
	for (int i = 0; i < segments; i++)
	{
		cosines[i] = cosf(angle);
		sines[i] = sinf(angle);
		angle += segment_step;
	}

	Vector* p = points;
	float latitude = 0.0f;
	for (int j = 0; j < rings; j++)
	{
		const float y = cosf(latitude) * radius;
		const float r = sinf(latitude) * radius;
		for (int i = 0; i < segments; i++)
		{
			p->x = r * cosines[i];
			p->y = y;
			p->z = r * sines[i];
			p++;
		}
		latitude += ring_step;
	}
}

// The sphere's inner rings as line loops and its meridians as line strips.
static void DrawSphereLines(const Vector* points, int segments, int rings)
{
	glDisable(GL_TEXTURE_2D);

	const Vector* p = points + segments;
	for (int j = 1; j < rings - 1; j++)
	{
		glBegin(GL_LINE_LOOP);
		for (int i = 0; i < segments; i++)
		{
			glVertex3fv(*p);
			p++;
		}
		glEnd();
	}

	for (int i = 0; i < segments; i++)
	{
		p = points + i;
		glBegin(GL_LINE_STRIP);
		for (int j = 0; j < rings; j++)
		{
			glVertex3fv(*p);
			p += segments;
		}
		glEnd();
	}
}

void DrawWireSphere(ICamera* camera, const Transform& transform, float radius, int segments, int rings)
{
	static Vector points[1024];

	SpherePoints(points, radius, segments, rings);
	glWorldTransform(camera, transform);
	DrawSphereLines(points, segments, rings);
}

// Prepares textured pieces: the texture's first frame, added to the screen.
static IRP_TEXTUREHANDLE BeginTexturedPieces(U32 texture)
{
	ITL_TEXTUREFRAME_IRP frame;
	DALib::TextureLib->get_texture_frame(texture, 0, &frame);
	glEnable(GL_BLEND);
	glBlendFunc(GL_ONE, GL_ONE);
	return reinterpret_cast<IRP_TEXTUREHANDLE>(static_cast<UINT_PTR>(frame.rp_texture_id));
}

// One piece from prev to next as a quad facing the eye: its diagonals are the
// piece (times 'length') and the side (half the piece times 'width' long).
static void DrawPiece(IRP_TEXTUREHANDLE texture, const Vector& prev, const Vector& next, const Vector& eye,
	float side_scale, float length, float width)
{
	Vector side = cross_product(next - prev, eye - prev);
	const Vector mid = prev + (next - prev) * 0.5f;
	side.resize((mid - prev).magnitude() * side_scale);
	const Vector along = (prev - mid) * length;
	const Vector across = side * width;

	glBindTexture(texture);
	glBegin(GL_QUADS);
	glTexCoord2f(0.0f, 0.0f);
	glVertex3fv(mid + along);
	glTexCoord2f(1.0f, 0.0f);
	glVertex3fv(mid + across);
	glTexCoord2f(1.0f, 1.0f);
	glVertex3fv(mid - along);
	glTexCoord2f(0.0f, 1.0f);
	glVertex3fv(mid - across);
	glEnd();
}

static float ClampCosine(float c)
{
	if (c < -1.0f)
	{
		return -1.0f;
	}
	if (c > 1.0f)
	{
		return 1.0f;
	}
	return c;
}

// A bulb: an arc around the centre from start to end (the radius: start's
// distance), in pieces of about 'segment' that wander at random.
static void Beam_DrawBulb(BeamSegment* beam)
{
	const Vector a = beam->start - beam->center;
	Vector b = beam->end - beam->center;

	const float radius = a.magnitude();
	if (radius < 0.001 || b.magnitude() < 0.001)
	{
		return;
	}

	const float width = beam->width * beam->segment;
	b.resize(radius);

	const float r2 = radius * radius;
	const float angle = acosf(ClampCosine(dot_product(a, b) / r2));
	const float piece = acosf(ClampCosine(1.0f - beam->segment * beam->segment / (2.0f * r2)));
	const int count = static_cast<int>(floor(angle / piece) + 1.0);
	const float step = angle / count;

	const Vector axis = cross_product(a, b);

	// The arc's point i (inner points wander).
	auto point = [&](int i)
	{
		return beam->center + Matrix(Quaternion(axis, i * step)) * a + RandomVector(width);
	};

	if (beam->texture != 0)
	{
		const IRP_TEXTUREHANDLE texture = BeginTexturedPieces(beam->texture);
		Vector prev = beam->start;
		for (int i = 1; i <= count; i++)
		{
			const Vector next = (i == count) ? beam->center + b : point(i);
			DrawPiece(texture, prev, next, beam->eye, 1.0f, 1.2f, 1.2f);
			prev = next;
		}
	}
	else
	{
		glDisable(GL_TEXTURE_2D);
		glDisable(GL_BLEND);
		glColor3f(beam->color.x, beam->color.y, beam->color.z);
		glBegin(GL_LINE_STRIP);
		glVertex3fv(beam->start);
		for (int i = 1; i < count; i++)
		{
			glVertex3fv(point(i));
		}
		glVertex3fv(beam->center + b);
		glEnd();
	}
}

void Beam_Draw(BeamSegment* beam)
{
	if (beam->bulb)
	{
		Beam_DrawBulb(beam);
		return;
	}

	const Vector dir = beam->end - beam->start;
	const float length = dir.magnitude();
	const int count = static_cast<int>(floor(length / beam->segment) + 1.0);
	const float step = length / count;
	Vector delta = dir;
	delta.resize(step);
	glColor3f(beam->color.x, beam->color.y, beam->color.z);
	const float width = beam->width * beam->segment;

	if (beam->texture != 0)
	{
		const IRP_TEXTUREHANDLE texture = BeginTexturedPieces(beam->texture);
		Vector prev = beam->start;
		for (int i = 1; i <= count; i++)
		{
			const Vector next = (i == count) ? beam->end : beam->start + delta * i + RandomVector(width);
			DrawPiece(texture, prev, next, beam->eye, 0.5f, 1.25f, 1.25f * beam->thickness);
			prev = next;
		}
	}
	else
	{
		glDisable(GL_TEXTURE_2D);
		glDisable(GL_BLEND);
		glBegin(GL_LINE_STRIP);
		glVertex3fv(beam->start);
		for (int i = 1; i < count; i++)
		{
			glVertex3fv(beam->start + delta * i + RandomVector(width));
		}
		glVertex3fv(beam->end);
		glEnd();
	}
}
