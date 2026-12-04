#pragma once

#ifndef SKELETON_H
#define SKELETON_H

#include <vector>

#include "Deformable2.h"

/*
 * Skeleton.h
 *
 * The skeleton of a deformable part: a compound engine archetype whose parts
 * are the bones (one .3db per bone, each with a "DFMSkeleton\Bone to root"
 * transform), and its instance, which gives every bone instance of the engine
 * a handler that keeps the skinning transform.
 *
 * The bones of a skeleton are ordinary engine instances: the animation system
 * moves them, the application finds them and their hardpoints under
 * IDeformable::get_root().
 */

//--------------------------------------------------------------------------//
// Archetype
//--------------------------------------------------------------------------//

struct BoneArchetype
{
	ARCHETYPE_INDEX		arch;
	Transform			bone_to_root;	// "DFMSkeleton\Bone to root" of the bone's file

	BoneArchetype(void) : arch(INVALID_ARCHETYPE_INDEX)
	{
	}
};

struct SkeletonArchetype
{
	float						scale;
	std::vector<BoneArchetype>	bones;		// in the order the model file lists them
	ARCHETYPE_INDEX				root;		// the compound that joins the bones
	S32							ref_cnt;

	SkeletonArchetype(void) : scale(1.0f), root(INVALID_ARCHETYPE_INDEX), ref_cnt(1)
	{
	}

	~SkeletonArchetype(void);

	// 'file' is the model: every "*.3db" in it is a bone, the model itself is
	// the compound archetype 'name' that joins them.
	bool load(const char* name, IFileSystem* file);

	int num_bones(void) const
	{
		return (int)bones.size();
	}

	S32 add_ref(void);
	S32 release(void);
};

//--------------------------------------------------------------------------//
// Instance
//--------------------------------------------------------------------------//

// The handler of the engine instance of a bone.
struct BoneInstance : public IEngineInstance
{
	INSTANCE_INDEX			index;
	const BoneArchetype*	arch;
	Transform				transform;	// what the engine (the animation) gave the bone
	bool					tracked;	// set_position etc. mark the bone as changed
	bool					changed;	// the points it moves have to be skinned again
	Transform				skin;		// model space -> deformed model space for this bone

	BoneInstance(void) : index(INVALID_INSTANCE_INDEX), arch(NULL), tracked(false), changed(false)
	{
	}

	// skin = world_to_root * (bone * bone_to_root)
	void update(const Transform& world_to_root);

	// *** IEngineInstance methods ***

	DEFMETHOD_(void, initialize_instance)(INSTANCE_INDEX _index) override
	{
		index = _index;
	}

	DEFMETHOD_(void, create_instance)(INSTANCE_INDEX) override
	{
	}

	DEFMETHOD_(void, destroy_instance)(INSTANCE_INDEX) override
	{
	}

	DEFMETHOD_(void, set_position)(INSTANCE_INDEX, const Vector& position) override
	{
		transform.translation = position;
		if (tracked)
		{
			changed = true;
		}
	}

	DEFMETHOD_(const Vector&, get_position)(INSTANCE_INDEX) const override
	{
		return transform.translation;
	}

	DEFMETHOD_(void, set_orientation)(INSTANCE_INDEX, const Matrix& orientation) override
	{
		transform.set_orientation(orientation);
		if (tracked)
		{
			changed = true;
		}
	}

	DEFMETHOD_(const Matrix&, get_orientation)(INSTANCE_INDEX) const override
	{
		return transform;
	}

	DEFMETHOD_(void, set_transform)(INSTANCE_INDEX, const Transform& _transform) override
	{
		transform = _transform;
		if (tracked)
		{
			changed = true;
		}
	}

	DEFMETHOD_(const Transform&, get_transform)(INSTANCE_INDEX) const override
	{
		return transform;
	}

	// A bone has no extent of its own.
	DEFMETHOD_(void, get_centered_radius)(INSTANCE_INDEX, SINGLE* r, Vector* center) const override
	{
		*r = 0;
		center->set(0, 0, 0);
	}

	DEFMETHOD_(void, set_centered_radius)(INSTANCE_INDEX, const SINGLE, const Vector&) override
	{
	}

	// ... and keeps no flags.
	DEFMETHOD_(void, set_instance_flags)(INSTANCE_INDEX, U32) override
	{
	}

	DEFMETHOD_(U32, get_instance_flags)(INSTANCE_INDEX) const override
	{
		return 0;
	}

	// The joint above the bone has moved it. A bone that is tracked has the
	// bones below it told one by one; under any other bone the engine stops at
	// the first one that is marked already.
	DEFMETHOD_(bool, joint_changed)(INSTANCE_INDEX) override
	{
		if (changed)
		{
			return false;
		}
		changed = true;
		return !tracked;
	}
};

struct SkeletonInstance
{
	RefPtr<SkeletonArchetype>	arch;
	std::vector<BoneInstance>	bones;		// one per bone of the archetype (never empty once created); the engine holds their addresses
	int							next_bone;	// where on_create_instance() continues its search; afterwards the number of bones in use
	S32							ref_cnt;

	SkeletonInstance(void) : next_bone(0), ref_cnt(1)
	{
	}

	// Instances the compound of the archetype. The engine instances are not
	// destroyed with the skeleton: who made it destroys them.
	bool create(SkeletonArchetype* _arch);

	BoneInstance& bone(int i)
	{
		return bones[i];
	}

	// The engine instance of the first bone: the root of the part.
	INSTANCE_INDEX get_root(void) const
	{
		return bones[0].index;
	}

	// Adds the engine instances of the bones that hang on nothing: the root of
	// the part unless something joined it, and bones the compound left out.
	void get_loose_instances(std::vector<INSTANCE_INDEX>& out) const;

	bool on_create_instance(INSTANCE_INDEX inst_index, ARCHETYPE_INDEX arch_index);

	S32 add_ref(void);
	S32 release(void);

private:

	BoneInstance* attach(int bone, INSTANCE_INDEX inst_index);
};

#endif // SKELETON_H
