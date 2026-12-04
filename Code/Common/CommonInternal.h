#pragma once

#ifndef COMMONINTERNAL_H
#define COMMONINTERNAL_H

#include <string.h>

#include <Core/LegacyCrt.h>
#include <DACOM/DACOM.h>

/*
 * CommonInternal.h
 *
 * Private to Common.dll: the helpers all of its units share (the error
 * reports; LegacyAtoi, LegacyFtol and LegacyExponent come with
 * <Core/LegacyCrt.h>).
 *
 * The private helpers of the other parts of the library have headers of
 * their own: PhySysInternal.h, PhySysIVP.h, LaneAction.h, WeaponModDB.h,
 * StaticVibes.h, CharacterDescriptions.h, FastInvSqrt.h and Ai\*.h.
 */

// Common's errors and warnings, as the game's code writes them: the source
// position, then the text (a printf format and its arguments). DACOM's
// GENERAL_ERROR / GENERAL_WARNING ("ERROR:General:") are used where the
// shipped code used those.
#define COMMON_ERROR(format, ...) \
	(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: " format, __FILE__, __LINE__ __VA_OPT__(,) __VA_ARGS__)

#define COMMON_WARNING(format, ...) \
	(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: " format, __FILE__, __LINE__ __VA_OPT__(,) __VA_ARGS__)

#endif // COMMONINTERNAL_H
