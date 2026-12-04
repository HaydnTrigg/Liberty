#pragma once

#ifndef LANCER_SPACE_HUD_WARNINGS_H
#define LANCER_SPACE_HUD_WARNINGS_H

/*
 * space/HUD_Warnings.h
 *
 * The HUD's warnings (space/HUD_Warnings.cpp): updated each frame by the HUD's
 * camera; whether the player's ship is in a radiation zone (the radiation
 * alarm of space/HUD_Targetable_Objects.cpp).
 */

void HUD_Warnings_Update(float dt);
bool HUD_Warnings_InRadiation();

#endif // LANCER_SPACE_HUD_WARNINGS_H
