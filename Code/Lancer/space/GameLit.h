#pragma once

#ifndef LANCER_SPACE_GAMELIT_H
#define LANCER_SPACE_GAMELIT_H

#include <Common/Heap.h>
#include <EngBase/IEngine.h>
#include <x86math/3dMath.h>

#include "cmn/EngineLight.h"

/*
 * space/GameLit.h
 *
 * The game's lights: EngineLights from a heap of their own, reference
 * counted, that follow an engine instance or move with a velocity and can
 * play a light animation (a [LightAnim]: frames of a colour and a range over
 * time). A light that is on is in the list of the game's lights and holds a
 * reference of its own; each frame the lights are updated and put into a
 * quadtree of their circles on the x / z plane, which the terrain and the
 * system's objects ask for the lights near a point.
 */

class INI_Reader;
struct GameLight;
struct RGB;

namespace Light
{
	struct AnimFrame;
	struct AnimationArch;
}

// The game's lights that are on, in the order they were turned on.
struct GameLightList
{
	GameLightList();

	void add(GameLight* light);
	void remove(GameLight* light);

	// The next light (from null: the first); false after the last.
	bool traverse(GameLight*& light) const;

	int count;
	GameLight* head;
	GameLight* tail;
};

// A light's animation: its own copy of the frames of a [LightAnim] (in a
// buffer it borrows from the animation), played from a start time. The
// light's colour and range follow it; the light goes off at its end.
struct GameLightAnimation
{
	GameLightAnimation()
	{
		arch = nullptr;
		frames = nullptr;
		count = 0;
		time = -1.0f;
		frame = -1;
		range = 0.0f;
	}

	// The animation's frames, their ranges and times scaled, from the time.
	void start(Light::AnimationArch* arch, float range, float rangeScale, float timeScale, float time);

	// The light's colour and range at the time.
	void update(float seconds, GameLight* light);

	// The frames given back to the animation's buffers.
	void stop();

	Light::AnimFrame* frames;		// null: not playing
	int count;
	Light::AnimationArch* arch;		// the frames' buffer belongs to it
	int frame;						// the one played (-1: none - the end)
	float time;						// since the start
	float range;					// the light's range (the frames' ranges scale it)
};

struct GameLight : public EngineLight
{
	// From the heap (blocks of its size).
	static void* operator new(size_t size);

	static void operator delete(void* p)
	{
		heap.Free(p);
	}

	static Heap heap;
	static GameLightList lights;		// those that are on

	GameLight();
	virtual ~GameLight();				// the animation's frames given back

	void set_velocity(const Vector& velocity);

	// It follows the instance at the offset (its velocity no longer counts).
	void attach(INSTANCE_INDEX instance, const Transform& offset);

	// Relative to the instance it follows, else in the world.
	void place(const Transform& t)
	{
		if (instance != -1)
		{
			offset = t;
		}
		else
		{
			EngineLight::set_transform(t);
		}
	}

	// An animation played from the time (false: it has no frames); while it
	// plays the light holds a reference of its own.
	bool play(Light::AnimationArch* arch, float rangeScale, float timeScale, float time);

	// The animation stopped, the light off and the animation's reference let go.
	void stop_animation();

	// A [LightSource]'s values, then on.
	void read(INI_Reader& ini);

	// One more reference; the references.
	int addref();

	// One reference less (the last deletes it); the references left.
	int release();

	// Into the game's lights (one more reference).
	bool enable() override;

	// Out of them (a reference less).
	void disable() override;

	// Each frame: moved to its instance's place or with its velocity, its
	// animation played.
	virtual void update(float seconds);

	GameLight* next;				// the game's lights that are on
	GameLight* prev;
	int refs;
	GameLightAnimation anim;
	INSTANCE_INDEX instance;		// the instance it follows (-1: none - it moves with its velocity)
	Transform offset;				// relative to the instance
	Vector velocity;
};

// A point light at the position, of the colour, its falloff at the range,
// turned on (null and a warning: it could not be).
GameLight* GameLight_Create(const Vector& position, const RGB& color, float range);

// The heap's free blocks given back.
void GameLight_ShrinkHeap();

// Each frame: every light that is on updated.
void GameLight_UpdateAll(float seconds);

void GameLight_ReleaseAll();

// The animations stopped, all lights off and those still held on again.
void GameLight_Restart();

// The quadtree of the lights that are on (their position and range on the
// x / z plane): built each frame, cleared.
void GameLight_BuildTree();
void GameLight_ClearTree();

// The lights near the position that reach it, the largest first, at most
// max; with all false not those of GameLight_Create (set_type's flag). The
// number found.
int GameLight_Find(EngineLight** lights, int max, const Vector& position, float radius, bool all);

namespace Light
{
	// The [LightAnim] sections of a file.
	void LoadAnimations(const char* file);
	void FreeAnimations();

	// Null: there is none.
	AnimationArch* FindAnimation(const char* name);
}

#endif // LANCER_SPACE_GAMELIT_H
