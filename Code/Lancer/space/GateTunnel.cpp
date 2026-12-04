#include <math.h>
#include <stdlib.h>

#include <algorithm>
#include <vector>

#include <Common/CShip.h>
#include <Common/INI_Reader.h>
#include <DACOM/DACOM.h>
#include <DALib/DALib.h>
#include <RP9/RenderPipeline.h>

#include "cmn/OpenGL.h"
#include "cmn/RGBA.h"
#include "cmn/ShapeDB.h"
#include "space/ClientHandlers.h"
#include "space/GameLit.h"
#include "space/GateTunnel.h"
#include "space/SpaceMath.h"

/*
 * space/GateTunnel.cpp
 *
 * The tunnels of the jumps: read from the [gate_tunnel] / [layer] sections of
 * their file, each a tube along splines the player's ship flies through while
 * its jump effect is in a tunnel. The splines are drawn at random when the
 * jump begins; as the ship nears their end they move on (the values ahead
 * kept, the rest drawn anew) and the ship goes back with them, so the tube
 * never ends. The tube is drawn as rings of quads in up to two blended
 * layers around the ship's place, lit by a flickering directional light.
 */

// How the tube moves on: the spans kept behind and ahead of the ship and one
// more (update's limit and the splines' shift); how far the light's direction
// drifts; whether the ship is carried along at all; how far ahead it looks.
static constexpr int spansBehind = 3;
static constexpr int spansAhead = 3;
static constexpr int spansExtra = 1;
static constexpr float lightDrift = 6.0f;
static constexpr bool moveShip = true;
static constexpr float lookAhead = 0.02f;

// How fast a layer's strips grow along the tube; how much a strip's alpha is
// ahead of its place.
static constexpr float stripGrowth = 1.1f;
static constexpr float alphaAhead = 0.05f;

// The tunnels read, deleted with the list.
struct GateTunnelList : public std::vector<GateTunnel*>
{
	~GateTunnelList()
	{
		for (GateTunnel* tunnel : *this)
		{
			delete tunnel;
		}
		clear();
	}
};

static GateTunnelList tunnels;

// The spans kept when the splines move on.
static int SpansKept()
{
	return spansAhead + spansExtra + spansBehind + 1;
}

// The spans of the natural cubic spline through x[0] - x[n] (evenly spaced):
// the tridiagonal system's sweeps, then each span's cubic from its ends and
// their derivatives.
static void BuildSpans(const float* x, int n, std::vector<SplineSpan>& spans)
{
	spans.clear();

	std::vector<float> gamma(n + 1);
	std::vector<float> delta(n + 1);
	std::vector<float> d(n + 1);

	gamma[0] = 0.5f;
	for (int i = 1; i < n; i++)
	{
		gamma[i] = 1.0f / (4.0f - gamma[i - 1]);
	}
	gamma[n] = 1.0f / (2.0f - gamma[n - 1]);

	delta[0] = (x[1] - x[0]) * gamma[0] * 3.0f;
	for (int i = 1; i < n; i++)
	{
		delta[i] = ((x[i + 1] - x[i - 1]) * 3.0f - delta[i - 1]) * gamma[i];
	}
	delta[n] = ((x[n] - x[n - 1]) * 3.0f - delta[n - 1]) * gamma[n];

	d[n] = delta[n];
	for (int i = n - 1; i >= 0; i--)
	{
		d[i] = delta[i] - gamma[i] * d[i + 1];
	}

	spans.resize(n);
	for (int i = 0; i < n; i++)
	{
		spans[i].c0 = x[i];
		spans[i].c1 = d[i];
		spans[i].c2 = (x[i + 1] - x[i]) * 3.0f - d[i] * 2.0f - d[i + 1];
		spans[i].c3 = (x[i] - x[i + 1]) * 2.0f + d[i] + d[i + 1];
	}
}

// A value drawn between min and max.
static float DrawValue(float min, float max)
{
	return (max - min) * (rand() * (1.0f / RAND_MAX)) + min;
}

SplineValues::SplineValues()
{
}

void SplineValues::set(int count, const float* from, int stride)
{
	values.resize(count);
	for (int i = 0; i < count; i++)
	{
		values[i] = from[i * stride];
	}
	BuildSpans(values.data(), count - 1, spans);
}

float SplineValues::evaluate(float t)
{
	const int count = static_cast<int>(spans.size());
	if (t == 1.0f)
	{
		return values[count];
	}

	double whole;
	const float part = static_cast<float>(modf(count * t, &whole));
	return spans[static_cast<int>(whole)].evaluate(part);
}

void GateTunnelSpline::init(int count, float min, float max, int zeroFirst, int zeroLast)
{
	std::vector<float> drawn(count);

	tMin = min;
	tMax = max;
	for (int i = 0; i < count; i++)
	{
		drawn[i] = DrawValue(tMin, tMax);
	}
	for (int i = 0; i < zeroFirst; i++)
	{
		drawn[i] = 0.0f;
	}
	for (int i = count - zeroLast; i < count; i++)
	{
		drawn[i] = 0.0f;
	}
	set(count, drawn.data(), 1);
}

float GateTunnelSpline::shift(int keep)
{
	const int count = static_cast<int>(values.size());
	if (keep < 8 || count < 8)
	{
		return 0.0f;
	}

	int i;
	for (i = 0; i < keep; i++)
	{
		values[i] = values[count - keep + i];
	}
	for (; i < count; i++)
	{
		values[i] = DrawValue(tMin, tMax);
	}
	BuildSpans(values.data(), count - 1, spans);

	return -static_cast<float>(count - keep) / (count - 1);
}

void GateTunnel_Unload()
{
	for (GateTunnel* tunnel : tunnels)
	{
		delete tunnel;
	}
	tunnels.clear();
}

// A key's colour, 0 - 255 each, as 0 - 1.
static Vector ReadColor(INI_Reader& ini)
{
	return Vector(ini.get_value_int(0) * (1.0f / 255.0f), ini.get_value_int(1) * (1.0f / 255.0f), ini.get_value_int(2) * (1.0f / 255.0f));
}

// A [layer]'s values (with its defaults).
static void ReadLayer(INI_Reader& ini, GateTunnelLayer* layer)
{
	layer->color = Vector(0.5f, 0.5f, 0.5f);
	layer->nearAlpha = 1.0f;
	layer->farAlpha = 0.0f;
	layer->radiusFactor = 1.0f;
	layer->uOffset = 0.0f;
	layer->vOffset = 0.0f;
	layer->du = 0.09f;
	layer->dv = 0.07f;
	layer->vScale = 10.0f;

	while (ini.read_value())
	{
		if (ini.is_value("color"))
		{
			layer->color = ReadColor(ini);
		}
		else if (ini.is_value("near_alpha"))
		{
			layer->nearAlpha = ini.get_value_float(0);
		}
		else if (ini.is_value("far_alpha"))
		{
			layer->farAlpha = ini.get_value_float(0);
		}
		else if (ini.is_value("radius_factor"))
		{
			layer->radiusFactor = ini.get_value_float(0);
		}
		else if (ini.is_value("u_offset"))
		{
			layer->uOffset = ini.get_value_float(0);
		}
		else if (ini.is_value("v_offset"))
		{
			layer->vOffset = ini.get_value_float(0);
		}
		else if (ini.is_value("du"))
		{
			layer->du = ini.get_value_float(0);
		}
		else if (ini.is_value("dv"))
		{
			layer->dv = ini.get_value_float(0);
		}
		else if (ini.is_value("v_scale"))
		{
			layer->vScale = ini.get_value_float(0);
		}
		else if (ini.is_value("texture"))
		{
			const Shape* shape = effectShapes.find_shape(ini.get_value_string());
			if (shape)
			{
				layer->set(shape->texture);
			}
			else
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: Couldn't find Effect shape %s for the Gate Tunnel",
					__FILE__, __LINE__, ini.get_value_string());
			}
		}
	}
}

// A [gate_tunnel]'s values (with the constructor's defaults); its splines
// made when it has control points.
static void ReadTunnel(INI_Reader& ini, GateTunnel* tunnel)
{
	while (ini.read_value())
	{
		if (ini.is_value("nickname"))
		{
			tunnel->nickname = ID_String(ini.get_value_string());
		}
		else if (ini.is_value("write_depth_buffer"))
		{
			tunnel->writeDepthBuffer = ini.get_value_float(0) != 0.0f;
		}
		else if (ini.is_value("num_spline_control_points"))
		{
			// At least one more than the spans kept when the splines move on.
			tunnel->controlPoints = (std::max)(SpansKept() + 1, static_cast<int>(ini.get_value_float(0)));
		}
		else if (ini.is_value("x_range"))
		{
			tunnel->xRange = ini.get_value_float(0);
		}
		else if (ini.is_value("y_range"))
		{
			tunnel->yRange = ini.get_value_float(0);
		}
		else if (ini.is_value("z_range"))
		{
			tunnel->zRange = ini.get_value_float(0);
		}
		else if (ini.is_value("min_radius"))
		{
			tunnel->minRadius = ini.get_value_float(0);
		}
		else if (ini.is_value("max_radius"))
		{
			tunnel->maxRadius = ini.get_value_float(0);
		}
		else if (ini.is_value("far_radius_factor"))
		{
			tunnel->farRadiusFactor = ini.get_value_float(0);
		}
		else if (ini.is_value("min_speed"))
		{
			tunnel->minSpeed = ini.get_value_float(0);
		}
		else if (ini.is_value("max_speed"))
		{
			tunnel->maxSpeed = ini.get_value_float(0);
		}
		else if (ini.is_value("time_to_max_speed"))
		{
			tunnel->timeToMaxSpeed = ini.get_value_float(0);
		}
		else if (ini.is_value("num_t_steps"))
		{
			tunnel->tSteps = ini.get_value_float(0);
		}
		else if (ini.is_value("num_s_steps"))
		{
			tunnel->sSteps = ini.get_value_float(0);
		}
		else if (ini.is_value("min_rotation"))
		{
			tunnel->minRotation = ini.get_value_float(0);
		}
		else if (ini.is_value("max_rotation"))
		{
			tunnel->maxRotation = ini.get_value_float(0);
		}
		else if (ini.is_value("min_rgb"))
		{
			tunnel->minRGB = ReadColor(ini);
		}
		else if (ini.is_value("max_rgb"))
		{
			tunnel->maxRGB = ReadColor(ini);
		}
	}

	tunnel->make_center_line(0);
	tunnel->radius.init(tunnel->controlPoints, tunnel->minRadius, tunnel->maxRadius, 0, 0);
	tunnel->rotation.init(tunnel->controlPoints, tunnel->minRotation, tunnel->maxRotation, 3, 0);
	tunnel->make_colors(0);
	tunnel->intensity.init(tunnel->controlPoints, 0.5f, 1.0f, 0, 0);
}

int GateTunnel_Load(const char* file)
{
	INI_Reader ini;
	if (!ini.open(file, false))
	{
		return 0;
	}

	GateTunnel* tunnel = nullptr;
	while (ini.read_header())
	{
		if (ini.is_header("gate_tunnel"))
		{
			tunnel = new GateTunnel;
			ReadTunnel(ini, tunnel);
			tunnels.push_back(tunnel);
		}
		else if (ini.is_header("layer") && tunnel)
		{
			if (tunnel->layerCount < 2)
			{
				ReadLayer(ini, &tunnel->layers[tunnel->layerCount++]);
			}
			else
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: more than two layers specified in gate tunnel %s",
					__FILE__, __LINE__, tunnel->nickname.get_string());
			}
		}
	}
	return 0;
}

GateTunnel* GateTunnel_Get(const ID_String& name)
{
	for (GateTunnel* tunnel : tunnels)
	{
		if (tunnel->nickname.id == name.id)
		{
			return tunnel;
		}
	}

	(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: GateTunnel %s not found", __FILE__, __LINE__, name.get_string());
	return nullptr;
}

GateTunnel::GateTunnel() : lightDirection(0.0f, 1.0f, 0.0f)
{
	nickname = ID_String("default");
	minRadius = maxRadius = 50.0f;
	minRGB = Vector(0.0f, 0.0f, 0.0f);
	maxRGB = Vector(0.0f, 0.0f, 0.0f);
	writeDepthBuffer = true;
	controlPoints = 11;
	xRange = yRange = zRange = 0.0f;
	farRadiusFactor = 1.0f;
	minSpeed = 0.00003f;
	maxSpeed = 0.06f;
	timeToMaxSpeed = 8.0f;
	tSteps = 200.0f;
	sSteps = 12.0f;
	minRotation = -PI;
	maxRotation = PI;
	layerCount = 0;
	light = nullptr;
	set_state(0);
}

GateTunnel::~GateTunnel()
{
	for (int i = 0; i < layerCount; i++)
	{
		layers[i].release();
	}
	release_light();
}

void GateTunnel::set_state(int newState)
{
	state = newState;
	switch (newState)
	{
	case 0:
		on_state0();
		break;
	case 1:
		on_state1();
		break;
	case 2:
		on_state2();
		break;
	case 3:
		on_state3();
		break;
	}
}

void GateTunnel::set_ship(Ship* jumping)
{
	ship = jumping;
}

void GateTunnel::on_state0()
{
	state = 0;
	span = 0;
	progress = 0.0f;
	time = 0.0f;
	ship = nullptr;
}

void GateTunnel::on_state1()
{
	time = 0.0f;
	make_center_line(0);
	radius.init(controlPoints, minRadius, maxRadius, 0, 0);
	rotation.init(controlPoints, minRotation, maxRotation, 3, 0);
	make_colors(0);
	intensity.init(controlPoints, 0.5f, 1.0f, 0, 0);

	// A white directional light, its direction drawn at random and tilted
	// down; off until the tunnel is drawn.
	light = new GameLight;
	light->set_type(EngineLight::DIRECTIONAL, false);
	light->set_position(Vector(0.0f, 0.0f, 0.0f));
	const RGB white = { 255, 255, 255 };
	light->set_color(white);
	light->set_range(500000.0f);

	const double z = frand();
	const double x = frand();
	lightDirection.set(static_cast<float>(x * 2.0 - 1.0), -5.0f, static_cast<float>(z * 2.0 - 1.0));
	lightDirection.normalize();
	light->set_direction(lightDirection);

	if (!light->enable())
	{
		light->release();
		light = nullptr;
	}
	else if (light->on)
	{
		light->disable();
	}
}

void GateTunnel::on_state2()
{
	time = 0.0f;
}

void GateTunnel::on_state3()
{
	release_light();
}

void GateTunnel::make_center_line(int keep)
{
	if (keep > 0)
	{
		centerX.shift(keep);
		centerY.shift(keep);
		return;
	}

	// x and y within half their range either side (the first three 0), z
	// falling evenly from -5 by z_range over the control points.
	centerX.init(controlPoints, xRange * -0.5f, xRange * 0.5f, 3, 0);
	centerY.init(controlPoints, yRange * -0.5f, yRange * 0.5f, 3, 0);
	std::vector<float> z(controlPoints);
	for (int i = 0; i < controlPoints; i++)
	{
		z[i] = -(i * zRange / controlPoints) - 5.0f;
	}
	centerZ.set(controlPoints, z.data(), 1);
}

void GateTunnel::make_colors(int keep)
{
	if (keep > 0)
	{
		red.shift(SpansKept());
		green.shift(SpansKept());
		blue.shift(SpansKept());
	}
	else
	{
		red.init(controlPoints, minRGB.x, maxRGB.x, 0, 0);
		green.init(controlPoints, minRGB.y, maxRGB.y, 0, 0);
		blue.init(controlPoints, minRGB.z, maxRGB.z, 0, 0);
	}
}

void GateTunnel::update(float dt)
{
	if (!state)
	{
		return;
	}

	if (state == 2 || state == 3)
	{
		// Carried along the tube, faster up to time_to_max_speed.
		time += dt;
		const float f = (std::min)(time / timeToMaxSpeed, 1.0f);
		if (moveShip)
		{
			progress += (minSpeed + (maxSpeed - minSpeed) * f) * dt;
			span = static_cast<int>((controlPoints - 1) * progress);
		}

		// Near the splines' end they move on and the ship goes back with them.
		const int limit = controlPoints - spansBehind - spansExtra - 1;
		if (span >= limit)
		{
			const int keep = SpansKept();
			make_center_line(keep);
			rotation.shift(keep);
			radius.shift(keep);
			make_colors(keep);
			intensity.shift(keep);
			span = 3;
			progress = progress - static_cast<float>(limit) / (controlPoints - 1) + 3.0f / (controlPoints - 1);
		}

		// On the centre line, facing ahead.
		if (moveShip)
		{
			shipPosition = point_at(progress);
			const Vector there = point_at(progress + lookAhead);
			Vector k = -(there - shipPosition).normalize();
			Vector i = -cross_product(k, Vector(0.0f, 1.0f, 0.0f));
			Vector j = cross_product(k, i);
			shipOrientation.set_i(i.normalize());
			shipOrientation.set_j(j.normalize());
			shipOrientation.set_k(k.normalize());
			if (ship)
			{
				CShip::cast(ship)->beam_object(shipPosition, shipOrientation, false);
			}
		}
	}

	// The light flickers and its direction drifts.
	if (light && light->on)
	{
		Vector color(0.8f, 0.8f, 1.0f);
		const float flicker = static_cast<float>(frand());
		color.scale(static_cast<float>(1.0 - rand() * flicker / 32768.0f));
		light->set_color(RGBA(color * 255.0f));

		lightDirection *= lightDrift;
		const double z = frand();
		const double y = frand();
		const double x = frand();
		lightDirection += Vector(static_cast<float>(x * 2.0 - 1.0), static_cast<float>(y * 2.0 - 1.0), static_cast<float>(z * 2.0 - 1.0));
		lightDirection.normalize();
		light->set_direction(lightDirection);
	}

	for (int n = 0; n < layerCount; n++)
	{
		layers[n].uOffset += dt * layers[n].du;
		layers[n].vOffset += dt * layers[n].dv;
	}
}

void GateTunnel::draw(ICamera* camera)
{
	if (!state)
	{
		return;
	}

	if (light && !light->on)
	{
		light->enable();
	}

	// From inside: no culling, wrapped textures, blended.
	glCamera(camera);
	glDisable(GL_CULL_FACE);
	glDepthMask(writeDepthBuffer);
	glEnable(GL_BLEND);
	DALib::Pipeline->set_texture_stage_state(0, D3DTSS_ADDRESSU, D3DTADDRESS_WRAP);
	DALib::Pipeline->set_texture_stage_state(0, D3DTSS_ADDRESSV, D3DTADDRESS_WRAP);
	for (int i = 0; i < layerCount; i++)
	{
		// The strips grow backwards, from ahead of the ship to behind it.
		tSteps = -tSteps;
		draw_layer(0.1f, -0.01f, &layers[i], i);
		tSteps = -tSteps;
	}
	glEnable(GL_CULL_FACE);
	glDepthMask(TRUE);
	glDisable(GL_BLEND);
}

Transform GateTunnel::frame_at(float t)
{
	float next = static_cast<float>(t + 0.000005);
	if (next > 1.0f)
	{
		next = static_cast<float>(t - 0.000005);
	}

	// Facing back along the centre line, level.
	const Vector here = point_at(t);
	const Vector there = point_at(next);
	Vector k = -(there - here).normalize();
	Vector i = -cross_product(k, Vector(0.0f, 1.0f, 0.0f));
	Vector j = cross_product(k, i);
	Transform frame;
	frame.set_i(i);
	frame.set_j(j);
	frame.set_k(k);
	frame.set_position(here);
	return frame;
}

void GateTunnel::draw_layer(float a, float b, GateTunnelLayer* layer, int index)
{
	float dt = 1.0f / tSteps;
	const float ds = 1.0f / sSteps;
	if (index == 0)
	{
		glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA);
	}
	else if (index == 1)
	{
		glBlendFunc(GL_ONE, GL_ONE_MINUS_SRC_ALPHA);
	}
	else
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: %s", __FILE__, __LINE__,
			"Only two render layers in the jumpgate supported");
		return;
	}

	const IRP_TEXTUREHANDLE texture = layer->get_rp_handle(0);

	// From a (behind) to b (ahead) of the ship's place on the tube.
	const float start = (std::max)(0.0f, (std::min)(1.0f, a + progress));
	const float end = (std::max)(0.0f, (std::min)(1.0f, b + progress));
	const float range = fabsf(end - start);

	// Strips of growing length, each a ring of num_s_steps quads around the
	// centre line.
	float t = start;
	while (dt > 0.0f ? t < end : t > end)
	{
		dt *= stripGrowth;
		const float next = t + dt;
		float t1 = (std::max)(0.0f, next);
		t1 = dt > 0.0f ? (std::min)(end, t1) : (std::max)(end, t1);

		// The radius towards far_radius_factor with the distance from the ship.
		const float far0 = (std::min)(1.0f, (std::max)(0.0f, fabsf(t - progress) / range));
		const float far1 = (std::min)(1.0f, (std::max)(0.0f, fabsf(t1 - progress) / range));

		float radius0 = radius.evaluate(t) * layer->radiusFactor;
		radius0 = (radius0 * farRadiusFactor - radius0) * far0 + radius0;
		float radius1 = radius.evaluate(t1) * layer->radiusFactor;
		radius1 = (radius1 * farRadiusFactor - radius1) * far1 + radius1;

		const Transform frame0 = frame_at(t);
		const Transform frame1 = frame_at(t1);

		// The alpha from near_alpha to far_alpha, cubed.
		float nearAlpha = layer->nearAlpha;
		float farAlpha = layer->farAlpha;
		if (dt < 0.0f)
		{
			std::swap(nearAlpha, farAlpha);
		}
		const float ahead0 = (std::min)(fabsf(t - start) / range + alphaAhead, 1.0f);
		const float ahead1 = (std::min)(fabsf(t1 - start) / range + alphaAhead, 1.0f);
		float alpha0 = (farAlpha - nearAlpha) * ahead0 + nearAlpha;
		float alpha1 = (farAlpha - nearAlpha) * ahead1 + nearAlpha;
		alpha0 = alpha0 * alpha0 * alpha0;
		alpha1 = alpha1 * alpha1 * alpha1;

		// The layer's colour plus the colour splines, times the intensity.
		Vector color0 = layer->color;
		Vector color1 = layer->color;
		color0.x += red.evaluate(t);
		color0.y += green.evaluate(t);
		color0.z += blue.evaluate(t);
		color1.x += red.evaluate(t1);
		color1.y += green.evaluate(t1);
		color1.z += blue.evaluate(t1);
		color0 *= intensity.evaluate(t);
		color1 *= intensity.evaluate(t1);

		glBindTexture(texture);
		glBegin(GL_TRIANGLE_STRIP);
		for (float s = 0.0f; s <= 1.0f; s += ds)
		{
			const float angle = s * 6.2831855f;
			const Vector ring0 = frame0.rotate(Vector(radius0 * cosf(angle), radius0 * sinf(angle), 0.0f));
			const Vector ring1 = frame1.rotate(Vector(radius1 * cosf(angle), radius1 * sinf(angle), 0.0f));

			glTexCoord2f(s + layer->uOffset, t * layer->vScale + layer->vOffset);
			glColor4f(color0.x, color0.y, color0.z, alpha0);
			const Vector v0 = frame0.translation + ring0;
			glVertex3fv(v0);

			glTexCoord2f(s + layer->uOffset, t1 * layer->vScale + layer->vOffset);
			glColor4f(color1.x, color1.y, color1.z, alpha1);
			const Vector v1 = frame1.translation + ring1;
			glVertex3fv(v1);
		}
		glEnd();
		t = next;
	}
}
