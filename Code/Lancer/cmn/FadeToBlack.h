#pragma once

#ifndef LANCER_CMN_FADETOBLACK_H
#define LANCER_CMN_FADETOBLACK_H

/*
 * cmn/FadeToBlack.h
 *
 * The screen fade: a full-screen quad of one colour (black unless a fade
 * names another) whose alpha moves towards a target at a rate per second.
 */

class Vector;
struct ICamera;

// The time of a plain fade in and out, seconds (1).
extern float fadeTime;

// The screen is (nearly) covered: alpha 0.999 or more.
bool FadeToBlack_IsDone();
float FadeToBlack_GetAlpha();
float FadeToBlack_GetTarget();
// Towards 'target' at 'rate' per second.
bool FadeToBlack_Fade(float target, float rate);
// No fade: the alpha at once, black, the default time.
void FadeToBlack_SetAlpha(float alpha);
// Back to a clear screen (from black when 'from_black').
bool FadeToBlack_FadeIn(bool from_black);
// From a clear screen to black.
bool FadeToBlack_FadeOut();
// From 'color' to a clear screen in 'time' seconds (from the full colour
// when 'from_full').
bool FadeToBlack_FadeInFrom(const Vector& color, float time, bool from_full);
// From a clear screen to 'color' in 'time' seconds.
bool FadeToBlack_FadeOutTo(const Vector& color, float time);
// Moves the alpha (at most a tenth of a second a frame).
void FadeToBlack_Update(float dt);
// The quad over the camera's pane (the screen without a camera).
void FadeToBlack_Draw(ICamera* camera);

#endif // LANCER_CMN_FADETOBLACK_H
