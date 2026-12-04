#pragma once

#ifndef LANCER_CMN_RGBA_H
#define LANCER_CMN_RGBA_H

#include <RP9/RenderPipeline.h>
#include <x86math/3dMath.h>

/*
 * cmn/RGBA.h
 *
 * The game's colour of four bytes (the HUD's, the interface's and the
 * effects' colours): the render pipeline's three-byte RGB with alpha behind
 * it. It derives from RGB because the game hands RGBAs to functions that take
 * an RGB (EngineLight::set_color, the pipeline's ambient light) and those read
 * the first three bytes.
 *
 * ClampByte limits a value to 0 - 255; ColorByte rounds a component of a
 * float colour to a byte; ScaleColor scales a colour; ColorToARGB
 * and ColorToRGBA convert to and from a D3DCOLOR (A8R8G8B8).
 */

// A value limited to 0 - 255.
inline BYTE ClampByte(int value)
{
	if (value < 0)
		value = 0;
	if (value > 255)
		value = 255;
	return static_cast<BYTE>(value);
}

// A colour component (0 - 1) as a byte, rounded (not clamped).
inline BYTE ColorByte(float c)
{
	return static_cast<BYTE>(floor(c * 255.0 + 0.5));
}

struct RGBA : RGB
{
	// Black, transparent. (constexpr: the interface's colours are constant
	// initialised, valid before any constructor of another unit runs.)
	constexpr RGBA()
	{
		r = g = b = a = 0;
	}

	constexpr RGBA(BYTE red, BYTE green, BYTE blue, BYTE alpha)
	{
		set_rgba(red, green, blue, alpha);
	}

	// From a colour of 0 - 255 floats, clamped; opaque.
	RGBA(const Vector& v)
	{
		set_rgba(ClampByte(static_cast<int>(v.x)), ClampByte(static_cast<int>(v.y)), ClampByte(static_cast<int>(v.z)), 255);
	}

	constexpr void set_rgba(BYTE red, BYTE green, BYTE blue, BYTE alpha)
	{
		r = red;
		g = green;
		b = blue;
		a = alpha;
	}

	// From a colour of 0 - 1 floats, clamped.
	void set(float red, float green, float blue, float alpha)
	{
		r = ClampByte(static_cast<int>(red * 255.0));
		g = ClampByte(static_cast<int>(green * 255.0));
		b = ClampByte(static_cast<int>(blue * 255.0));
		a = ClampByte(static_cast<int>(alpha * 255.0));
	}

	// As a colour of 0 - 1 floats (no alpha).
	Vector get_vector() const
	{
		return Vector(r * (1.0f / 255.0f), g * (1.0f / 255.0f), b * (1.0f / 255.0f));
	}

	BYTE a;
};

// A colour as a D3DCOLOR.
inline DWORD ColorToARGB(const RGBA& c)
{
	return (c.a << 24) | (c.r << 16) | (c.g << 8) | c.b;
}

// The colour with each byte, alpha too, times the factor (clamped).
inline RGBA ScaleColor(const RGBA& c, float factor)
{
	RGBA result;
	result.r = ClampByte(static_cast<int>(c.r * factor));
	result.g = ClampByte(static_cast<int>(c.g * factor));
	result.b = ClampByte(static_cast<int>(c.b * factor));
	result.a = ClampByte(static_cast<int>(c.a * factor));
	return result;
}

// A D3DCOLOR as a colour.
inline RGBA ColorToRGBA(DWORD color)
{
	return RGBA(static_cast<BYTE>(color >> 16), static_cast<BYTE>(color >> 8), static_cast<BYTE>(color), static_cast<BYTE>(color >> 24));
}

#endif // LANCER_CMN_RGBA_H
