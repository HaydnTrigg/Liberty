#pragma once

#ifndef IMPFXCURVES_H
#define IMPFXCURVES_H

#include "AlchemyInternal.h"

/*
 * ImpFxCurves.h
 *
 * Making the curves of the node properties. The curve classes ("FxRampSingle",
 * "FxRampColor", "FxAnimatedSingle", the ramps of them and
 * "FxAnimatedTransform") are private to their units (ImpFxRampSingle.cpp,
 * ImpFxRampColor.cpp, ImpFxRamp.cpp, ImpFxAnimatedSingle.cpp,
 * ImpFxAnimatedTransform.cpp); the rest of the library makes them through
 * these functions or through DACOM by their class names.
 *
 * Every function hands out one reference.
 */

// The defaults of the property sets: a ramp of one key (parameter 0) holding a
// curve of one key / a constant curve.
void CreateRampSingleRamp(float value, IRampSingleRamp** ramp);
void CreateAnimatedSingleRamp(float value, IAnimatedSingleRamp** ramp);

// The same for a colour: given packed (0xRRGGBB, unpacked to floats first) or
// as three floats.
void CreateRampColorRamp(U32 color, IRampColorRamp** ramp);
void CreateRampColorRamp(const float* rgb, IRampColorRamp** ramp);

// New curves as their constructors leave them (not initialised as the DACOM
// factories do): what the node library reads an .ale file's keys into.
IRampSingle* NewRampSingle();
IRampColor* NewRampColor();
IAnimatedSingle* NewAnimatedSingle();
IAnimatedTransform* NewAnimatedTransform();

#endif // IMPFXCURVES_H
