#pragma once

#ifndef LANCER_SPACE_HUD_COMM_H
#define LANCER_SPACE_HUD_COMM_H

/*
 * space/HUD_Comm.h
 *
 * What other objects use of the HUD's comm window (space/HUD_Comm.cpp, HUD.ini's
 * [Receiver]): whether it shows a speaker, the heads it loads ahead, and its
 * static (HUD.ini's [HUD] static_txm / static_blend, which space/HUD.cpp
 * loads and lets go). The comm messages it plays are space/radio.h's.
 */

struct Costume;
struct TextureRef;

// One of the comm window's speakers is the object of the id.
bool HUD_Comm_IsSpeaker(unsigned int id);

// The comm window shows a speaker (not while the letterbox is on).
bool HUD_Comm_IsSpeakerShown();

// A costume's head loaded ahead into the comm window's cache (IClientImpl;
// only a warning if it fails).
void HUD_Comm_PreloadHead(const Costume& costume);

// The comm window's static and its blend mode (2).
extern TextureRef staticTexture;
extern int staticBlend;

#endif // LANCER_SPACE_HUD_COMM_H
