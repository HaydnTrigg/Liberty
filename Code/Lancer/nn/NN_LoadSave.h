#pragma once

#ifndef LANCER_NN_NN_LOADSAVE_H
#define LANCER_NN_NN_LOADSAVE_H

#include <Server/FLNetTypes.h>

/*
 * nn/NN_LoadSave.h
 *
 * The load / save game window (the login manager's characters are the save
 * games) and the confirmation dialog it, the pause window and the intro
 * open. The game is paused while they are open.
 */

struct Win3D;

// The window's modes.
enum LoadSaveMode : int
{
	LOADSAVE_LOAD		= 1,
	LOADSAVE_SAVE		= 2,
	LOADSAVE_STORY_SAVE	= 3		// the story's save: escape does not close it
};

// The command the confirmation dialog answers with (to its parent's
// handle_command; arg1: 1 yes, 0 no).
enum
{
	CONFIRM_ANSWERED	= 0x3006
};

// The load / save window opened in the mode (LoadSaveMode) - unless one is
// open.
void LoadSave_Open(int mode);

// A confirmation dialog of the parent's with the text in the style (nullptr:
// "ConfirmText"); the answer comes to the parent's handle_command as
// CONFIRM_ANSWERED (1: yes). nullptr when one is open already or it could not
// be made.
Win3D* LoadSave_Confirm(Win3D* parent, const unsigned short* text, const char* style);
// Whether to delete what has the name (a character, a save game): string
// 0x75C with the name, in the style (nullptr: "ConfirmPlayerText").
void LoadSave_ConfirmDelete(Win3D* parent, const unsigned short* name, const char* style);

// A character's description: its string resource when it has one, else its
// description string. (The string resource's text is in a static buffer.)
const unsigned short* LoadSave_GetDescription(CCharacterSet::CharacterInfo* character);

#endif // LANCER_NN_NN_LOADSAVE_H
