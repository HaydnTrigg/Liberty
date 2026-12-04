#include "Interface/Colors.h"
#include "Interface/Win3D.h"

/*
 * Interface/Colors.cpp
 *
 * The interface's colours and the two BlinkColor functions every window of
 * the interface uses. The colours are constant initialised: other units'
 * static objects may read them while they are constructed.
 */

constinit RGBA colorLightBlueAlpha(135, 195, 224, 192);
constinit RGBA colorLightBlue(135, 195, 224, 255);
constinit RGBA colorGreen(59, 191, 29, 255);
constinit RGBA colorRed(191, 29, 29, 255);
constinit RGBA colorYellow(245, 234, 82, 255);
constinit RGBA colorOrange(255, 166, 38, 255);
constinit RGBA colorPurple(136, 0, 194, 255);
constinit RGBA colorBlue(72, 72, 224, 255);
constinit RGBA colorGrey(128, 128, 128, 255);
constinit RGBA colorLightGreen(168, 251, 197, 255);
constinit RGBA colorLightBlue2(135, 195, 224, 255);
constinit RGBA colorPink(255, 126, 253, 255);
constinit RGBA colorWhite(255, 255, 255, 255);
constinit RGBA waypointColor(206, 90, 255, 255);

namespace
{
	// The grey BlinkColor() passes through.
	constexpr RGBA blinkGrey(185, 185, 185, 255);

	// A colour on the way from one to another (f: 0 - 1).
	RGBA BlendColor(const RGBA& from, const RGBA& to, float f)
	{
		RGBA color;
		color.r = static_cast<BYTE>(from.r + static_cast<int>((to.r - from.r) * f));
		color.g = static_cast<BYTE>(from.g + static_cast<int>((to.g - from.g) * f));
		color.b = static_cast<BYTE>(from.b + static_cast<int>((to.b - from.b) * f));
		color.a = static_cast<BYTE>(from.a + static_cast<int>((to.a - from.a) * f));
		return color;
	}

	// The blink clock's colour: the first half of a state from one colour to
	// the middle one, the second half from it to the other; the next state
	// goes back.
	RGBA Blink(const RGBA& first, const RGBA& middle, const RGBA& last)
	{
		float t = Win3D_GetBlinkTime();
		bool phase = Win3D_GetBlink();

		if (!phase)
		{
			if (t < 0.5f)
				return BlendColor(first, middle, t * 2.0f);
			return BlendColor(middle, last, (t - 0.5f) * 2.0f);
		}

		if (t < 0.5f)
			return BlendColor(last, middle, t * 2.0f);
		return BlendColor(middle, first, (t - 0.5f) * 2.0f);
	}
}

RGBA BlinkColor()
{
	return Blink(colorLightBlue, blinkGrey, colorYellow);
}

RGBA BlinkColor(RGBA color)
{
	RGBA half;
	half.r = static_cast<BYTE>(color.r - static_cast<int>((colorYellow.r - color.r) * -0.5f));
	half.g = static_cast<BYTE>(color.g - static_cast<int>((colorYellow.g - color.g) * -0.5f));
	half.b = static_cast<BYTE>(color.b - static_cast<int>((colorYellow.b - color.b) * -0.5f));
	BYTE level = static_cast<BYTE>((half.r + half.g + half.b) / 3);
	RGBA grey(level, level, level, 255);

	return Blink(color, grey, colorYellow);
}
