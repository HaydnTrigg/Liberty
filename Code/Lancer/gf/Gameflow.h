#pragma once

#ifndef LANCER_GF_GAMEFLOW_H
#define LANCER_GF_GAMEFLOW_H

/*
 * gf/Gameflow.h
 *
 * The game flow's base state (gf/Gameflow.cpp): it hands the window's input
 * to supt/SupportHandler and the frames to supt/Support; a base to enter is
 * entered at the next frame.
 */

struct IEnvironment;

IEnvironment* Gameflow_Get();

#endif // LANCER_GF_GAMEFLOW_H
