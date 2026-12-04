#pragma once

#ifndef IMATERIALANIMATION_H
#define IMATERIALANIMATION_H

#include <DACOM.h>

#include "ITextureLibrary.h"

/*
 * IMaterialAnimation.h
 *
 * Public DACOM interface implemented by shading.dll's MaterialAnimation
 * component. The shipped DLL names it IMatAnimLibrary, and DALib acquires it
 * from the system container by that IID (DALib::MatAnimLib).
 *
 * A material animation animates a texture transform: a sequence of frames,
 * each with a duration and a per-second delta of (u offset, v offset, u scale,
 * v scale) applied on top of a key holding the values at the frame's start.
 * Animations are loaded per file (load_library) as shared, ref-counted
 * IMAData archetypes; materials play them through IMAInstance objects.
 *
 * Unlike the other shading interfaces the methods here are plain __thiscall
 * virtuals, not COMAPI (only the inherited IDAComponent slots are stdcall).
 * Slot order and argument counts match the shipped vtables.
 */

struct IFileSystem;

// Per-frame change, in units per second. duration is the frame length.
struct MA_DELTA
{
	float	duration;
	float	u_offset;
	float	v_offset;
	float	u_scale;
	float	v_scale;
};

// Transform at the start of a frame (frame 0 starts from zero).
struct MA_KEY
{
	float	u_offset;
	float	v_offset;
	float	u_scale;
	float	v_scale;
};

// The animation data of one IMAData, read from its "MA*" files.
struct MA_DATA
{
	U32			frame_count;	// MACount
	U32			flags;			// MAFlags
	MA_DELTA*	deltas;			// MADeltas, frame_count entries
	MA_KEY*		keys;			// MAKeys, frame_count - 1 entries (frames 1..n-1)
};

// A loaded animation (archetype). Not versioned: the IID is the bare name.
#define IID_IMAData "IMAData"
DACOM_INTERFACE(IMAData, IID_IMAData);

struct DACOM_NO_VTABLE IMAData : public IDAComponent
{
	virtual MA_DATA* get_data(void) = 0;
	// Returns out_crc (the shipped method returns the name CRC by value).
	virtual U32* get_crc(U32* out_crc) = 0;
};

// A playing animation.
#define IID_IMAInstance "IMAInstance"
DACOM_INTERFACE(IMAInstance, IID_IMAInstance);

struct DACOM_NO_VTABLE IMAInstance : public IDAComponent
{
	virtual MA_DATA* get_data(void) = 0;
	// Rewinds to the start of the first frame.
	virtual GENRESULT reset(void) = 0;
	virtual void update(float dt) = 0;
	// Writes the current texture transform as a 4x4 matrix (identity apart from
	// the u/v scale on the diagonal and the u/v offset in column 2).
	virtual bool get_transform(float* out_matrix) = 0;
};

// Opaque handle to the set of animations returned by load_library.
typedef struct MAT_ANIM_LIBRARY__* HMATANIMLIBRARY;

// update() library value that updates every playing animation.
#define MAT_ANIM_ALL_LIBRARIES ((HMATANIMLIBRARY)-1)

#define IID_IMatAnimLibrary DACOM_MAKE_IID("IMatAnimLibrary")
DACOM_INTERFACE(IMatAnimLibrary, IID_IMatAnimLibrary);

struct DACOM_NO_VTABLE IMatAnimLibrary : public IDAComponent
{
	// Loads every animation directory under "MaterialAnim" and returns the set
	// (NULL when there were none).
	virtual HMATANIMLIBRARY load_library(IFileSystem* IFS) = 0;

	// Releases a set returned by load_library (NULL and -1 are ignored).
	virtual void free_library(HMATANIMLIBRARY library) = 0;

	// Starts a new instance of the named animation. The library argument is
	// not used; animations are looked up across every loaded set.
	virtual GENRESULT create_instance(HMATANIMLIBRARY library, const CRCString* name, IMAInstance** out_instance) = 0;

	// Advances the animations; only MAT_ANIM_ALL_LIBRARIES does anything.
	virtual GENRESULT update(HMATANIMLIBRARY library, float dt) = 0;
};

#endif // IMATERIALANIMATION_H
