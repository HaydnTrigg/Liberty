#include "DeformableObject.h"

#include <float.h>
#include <map>
#include <string>
#include <vector>

#include <EngBase/IHardpoint.h>
#include <EngBase/IChannel2.h>
#include <RendComp/ICamera.h>

#include "deformIK.h"

/*
 * DeformableObject.cpp
 *
 * deformable2.dll - DeformableObject: the parts of a deformable, the animation
 * scripts that run on its skeleton and its IK aims.
 */

// The most levels of detail a part can have.
#define MAX_PART_MESHES		8

//--------------------------------------------------------------------------//
// Local helpers
//--------------------------------------------------------------------------//

/*
 * Hardpoints of the same name on two bones join those bones: that is how the
 * parts of a deformable (head, body, hands) get connected.
 */
struct HardpointConnector
{
	struct Pair
	{
		INSTANCE_INDEX	first;
		INSTANCE_INDEX	second;

		Pair(void)
		{
			first = INVALID_INSTANCE_INDEX;
			second = INVALID_INSTANCE_INDEX;
		}
	};

	std::map<U32, Pair>		hardpoints;		// by the CRC of the name
	COMPTR<IHardpoint>		HARDPOINT;

	HardpointConnector(void)
	{
		if (FAILED(ENG->QueryInterface(IID_IHardpoint, HARDPOINT)))
		{
			GENERAL_WARNING("Deform: Unable to acquire IID_IHardpoint, unable to continue");
		}
	}

	// The first bone with a hardpoint of that name is the parent of every
	// other one.
	void connect(INSTANCE_INDEX bone, const char* hardpoint_name)
	{
		Pair& pair = hardpoints[DACOM_CRC::GetCRC32(hardpoint_name)];
		if (pair.first == INVALID_INSTANCE_INDEX)
		{
			pair.first = bone;
		}
		else
		{
			pair.second = bone;
			if (HARDPOINT == nullptr || HARDPOINT->connect(pair.first, hardpoint_name, pair.second, hardpoint_name))
			{
				GENERAL_ERROR(TEMPSTR("Deformable: create: cannot connect parts %s<->%s", hardpoint_name, hardpoint_name));
			}
		}
	}
};

static void __cdecl connect_hardpoint(INSTANCE_INDEX bone, const char* hardpoint_name, void* context)
{
	((HardpointConnector*)context)->connect(bone, hardpoint_name);
}

// IDeformable::enumerate_hardpoints reports the bone with every hardpoint.
struct HardpointEnum
{
	DEFORM_HARDPOINT_CALLBACK	callback;
	void*						context;
	INSTANCE_INDEX				bone;
};

static void __cdecl enumerate_hardpoint(const char* hardpoint_name, void* misc)
{
	HardpointEnum* e = (HardpointEnum*)misc;
	e->callback(e->bone, hardpoint_name, e->context);
}

// The levels of detail of a "MultiLevel" part: at which fraction of the switch
// distance each of them comes in. Returns how many there are (at most 'max').
static int read_fractions(IFileSystem* file, float* fractions, int max)
{
	int result = 0;

	DAFILEDESC desc("Fractions");
	HANDLE h;

	if ((h = file->OpenChild(&desc)) != INVALID_HANDLE_VALUE)
	{
		U32 n = max;
		U32 count = file->GetFileSize(h) / sizeof(float);
		DWORD bytes_read;

		if (count < n)
		{
			n = count;
		}
		result = n;

		file->ReadFile(h, fractions, n * sizeof(float), &bytes_read, NULL);
		file->CloseHandle(h);
	}

	return result;
}

// The larger of two visibilities; two different ones never make "fully".
static vis_state combine_visibility(vis_state a, vis_state b)
{
	if (a != b)
	{
		if (a < b)
		{
			a = b;
		}

		if (a >= VS_PARTIALLY_VISIBLE)
		{
			a = VS_PARTIALLY_VISIBLE;
		}
	}

	return a;
}

//--------------------------------------------------------------------------//
// ScriptLink
//--------------------------------------------------------------------------//

void ScriptLink::release(IAnimation2* anim)
{
	if (ik_script)
	{
		delete ik;
		ik = NULL;
	}
	else
	{
		anim->release_script_inst(instance);
		instance = INVALID_SCRIPT_INST;
	}
}

//--------------------------------------------------------------------------//
// DeformableObject
//--------------------------------------------------------------------------//

DeformableObject::DeformableObject(void) : num_parts(0), parts(NULL), callback(NULL), user_data(NULL), floor_height(0), last_height(0)
{
	// spread the updates of the deformables over the frames
	if (deform_period > 0)
	{
		deform_timer = rand() * deform_period * (1.0f / RAND_MAX);
	}
	else
	{
		deform_timer = deform_period;
	}
}

DeformableObject::~DeformableObject(void)
{
	destroy();
}

/*
 * A part is the file "path\name.ext": its skeleton is the compound "skel_name"
 * of the file, the meshes are the "Mesh*" children, in a "MultiLevel"
 * directory when there is more than one, and are known to the mesh cache as
 * "name0", "name1" ...
 *
 * Reports in 'desc' how many meshes every part got and their lod fractions.
 *
 * (The shipped code leaves a part whose file or skeleton cannot be loaded
 * without a skeleton, goes on and crashes when it connects the parts. It also
 * crashes on a file name without a backslash or without a dot.)
 */
bool DeformableObject::create(DeformDesc& desc, Animation::IEventHandler* _callback, void* _user_data, IEngineInstance* user_instance)
{
	callback = _callback;
	user_data = _user_data;

	num_parts = desc.num_parts;
	parts = new DeformablePart[num_parts];

	int i;
	for (i = 0; i < num_parts; i++)
	{
		DeformPartDesc& pdesc = desc.parts[i];

		const char* name = pdesc.file_name;
		IComponentFactory* parent;

		if (name)
		{
			parent = DACOM_Acquire();
		}
		else
		{
			if (pdesc.meshes == NULL || pdesc.meshes[0].mesh_name == NULL)
			{
				return false;
			}

			name = pdesc.meshes[0].mesh_name;
			parent = pdesc.meshes[0].mesh_parent;
		}

		if (parent == NULL)
		{
			parent = DACOM_Acquire();
		}

		COMPTR<IFileSystem> file;
		DAFILEDESC fdesc(name);
		if (FAILED(parent->CreateInstance(&fdesc, file)))
		{
			return false;
		}

		// The name of the file without path and extension.
		const char* file_name = strrchr(name, '\\');
		file_name = file_name ? file_name + 1 : name;
		const char* ext = strchr(file_name, '.');
		std::string base_name = ext ? std::string(file_name, ext) : std::string(file_name);

		std::string skel_name = "skel_" + base_name;

		RefPtr<SkeletonArchetype> skel_arch(new SkeletonArchetype);
		if (!skel_arch->load(skel_name.c_str(), file))
		{
			GENERAL_WARNING("couldnt load skeleton");
			return false;
		}

		// The part takes its own reference.
		RefPtr<SkeletonInstance> skel(new SkeletonInstance);
		if (!skel->create(skel_arch))
		{
			GENERAL_WARNING("couldnt create skeleton");
			return false;
		}

		// A lod fraction the file does not give is 1. (The shipped code reads
		// it out of what the array happened to hold.)
		float fractions[MAX_PART_MESHES];
		for (float& fraction : fractions)
		{
			fraction = 1.0f;
		}

		int num_lods;
		if (file->SetCurrentDirectory("MultiLevel"))
		{
			num_lods = read_fractions(file, fractions, MAX_PART_MESHES);
		}
		else
		{
			num_lods = 1;
		}

		if (num_lods > pdesc.num_meshes)
		{
			num_lods = pdesc.num_meshes;
		}

		DeformableMesh* meshes[MAX_PART_MESHES];
		int count = 0;

		if (num_lods <= 0)
		{
			GENERAL_WARNING("no meshes found");
		}
		else
		{
			U32 level = 0;

			WIN32_FIND_DATA found;
			HANDLE search;

			if ((search = file->FindFirstFile("Mesh*", &found)) != INVALID_HANDLE_VALUE)
			{
				do
				{
					if (level == 0)
					{
						if ((pdesc.flags & DPD_SKIP_FIRST_LOD) == DPD_SKIP_FIRST_LOD)
						{
							continue;
						}
					}
					else if ((pdesc.flags & DPD_SKIP_HIGH_LODS) == DPD_SKIP_HIGH_LODS)
					{
						break;
					}

					COMPTR<IFileSystem> mesh_file;
					DAFILEDESC mdesc(found.cFileName);
					mdesc.hFindFirst = search;

					if (SUCCEEDED(file->CreateInstance(&mdesc, mesh_file)))
					{
						std::string mesh_name = base_name + (char)('0' + level);
						bool dynamic = level < pdesc.num_dynamic_lods;

						DeformableMesh* mesh = DeformableMesh::create(skel, mesh_file, mesh_name.c_str(), dynamic);
						if (mesh)
						{
							meshes[count] = mesh;
							pdesc.meshes[count].lod_fraction = fractions[level < MAX_PART_MESHES ? level : MAX_PART_MESHES - 1];
							if (++count >= num_lods)
							{
								break;
							}
						}
					}
				} while (++level && file->FindNextFile(search, &found));

				file->FindClose(search);
			}
		}

		pdesc.num_meshes = count;

		if (!parts[i].create(skel, meshes, count))
		{
			GENERAL_WARNING("warning: couldnt create part.");
		}
	}

	// connect the parts
	HardpointConnector connector;
	enumerate_hardpoints(connect_hardpoint, &connector);

	// bones that are roots (of a part that got connected) but not the root
	for (i = 0; i < num_parts; i++)
	{
		SkeletonInstance* skel = parts[i].skeleton;
		for (int j = 1; j < skel->next_bone; j++)
		{
			BoneInstance* bone = &skel->bones[j];
			if (ENG->get_instance_parent(bone->index) == INVALID_INSTANCE_INDEX)
			{
				ENG->destroy_instance(bone->index);
				bone->index = INVALID_INSTANCE_INDEX;
			}
		}
	}

	return true;
}

/*
 * The engine instances of the bones go with the root, the bones being joined
 * to it. What is not - a part that could not be connected, a bone that is not
 * in the compound of its skeleton - is destroyed as well. (The shipped code
 * leaves those behind, with the engine pointing at bone handlers that are
 * gone.)
 */
void DeformableObject::destroy(void)
{
	ScriptLink* script = active_scripts.first();
	while (script)
	{
		script->release(ANIM);
		script = active_scripts.next(script);
	}
	active_scripts.free();

	if (parts)
	{
		INSTANCE_INDEX root = get_root();

		std::vector<INSTANCE_INDEX> loose;
		for (int i = 0; i < num_parts; i++)
		{
			if (parts[i].skeleton)
			{
				parts[i].skeleton->get_loose_instances(loose);
			}
		}

		if (root != INVALID_INSTANCE_INDEX)
		{
			ENG->destroy_instance(root);
		}

		for (INSTANCE_INDEX inst : loose)
		{
			if (inst != root)
			{
				ENG->destroy_instance(inst);
			}
		}

		delete [] parts;
		parts = NULL;
	}

	num_parts = 0;
}

/*
 * mesh_index: the level of detail of every part. The vertices are skinned
 * when the part is rendered; here the parts are only told that there is a
 * reason to, every deform_period and whenever a part changes its mesh.
 */
void DeformableObject::deform(const int* mesh_index, float dt)
{
	bool changed = false;

	int i;
	for (i = 0; i < num_parts; i++)
	{
		changed |= parts[i].set_mesh(mesh_index[i]);
	}

	if (changed)
	{
		deform_timer = -1.0f;
	}

	deform_timer -= dt;
	if (deform_timer <= 0)
	{
		deform_timer = deform_period;

		for (i = 0; i < num_parts; i++)
		{
			parts[i].deform(dt);
		}
	}
}

void DeformableObject::render(const int* mesh_index, struct ICamera* camera, vis_state& vis, struct IMaterial* material, U32 flags)
{
	vis = VS_UNKNOWN;

	// A part without a sphere of its own (a rigid mesh, no mesh) is culled
	// with the one of the part before it. (The shipped code leaves the sphere
	// unset then, which comes to the same for every part but the first.)
	float radius = 0;
	Vector center(0, 0, 0);

	for (int i = 0; i < num_parts; i++)
	{
		parts[i].get_bounding_sphere(&radius, &center);

		Vector view_pos = camera->get_inverse_transform() * center;
		vis_state part_vis = camera->object_visibility(view_pos, radius);
		if (part_vis > VS_SUB_PIXEL)
		{
			parts[i].render(camera, material);
		}

		vis = (i == 0) ? part_vis : combine_visibility(vis, part_vis);
	}

	if (vis >= VS_PARTIALLY_VISIBLE)
	{
		// what is attached to the bones
		vis_state child_vis = RENDERER->render_instance(camera, get_root(), 1.0f, flags | RF_DONT_CULL_FRUSTUM | RF_RELATIVE_LOD, NULL, material);
		vis = combine_visibility(vis, child_vis);
	}
}

//--------------------------------------------------------------------------//
// Motions
//--------------------------------------------------------------------------//

SCRIPT_INST DeformableObject::start_motion(SCRIPT_SET_ARCH set, const char* script_name, float start_time, float transition_duration, float time_scale, float weight, unsigned int flags, float heading, void* _user_data)
{
	SCRIPT_INST inst, result = INVALID_SCRIPT_INST;

	update();

	INSTANCE_INDEX root = get_root();

	inst = ANIM->create_script_inst(set, root, script_name, this, _user_data ? _user_data : user_data);

	if (inst != INVALID_SCRIPT_INST)
	{
		const Vector& pos = root_transform().translation;
		Vector hpos;

	// use scale of 0th part. This will work in existing cases but is not sufficiently general.
		float scale = 1.0f;

		Vector offset(0, 0, 0);
		if (start_time > 0)
		{
			// where the script would have moved the root to by then
			COMPTR<IRootData> root_data;
			if (ANIM->QueryInterface(IID_IRootData, root_data) == GR_OK)
			{
				if (root_data->get_root_offset(inst, offset, flags, start_time, time_scale, transition_duration, weight, scale))
				{
					offset.z = 0;
					offset.x = 0;
				}
			}
		}

		float anim_height, script_start_height;
		if (ANIM->get_script_start_height(set, script_name, script_start_height))
		{
			anim_height = scale * script_start_height;
		}
		else
		{
			anim_height = last_height;
		}

		float _start_height = floor_height + anim_height;
		hpos = add(offset, adjust_height(pos, _start_height));

		Quaternion qh;
		if (heading < 0)
		{
			qh = get_heading_quaternion(root_transform());
		}
		else
		{
			qh = Quaternion(Vector(0, 1, 0), heading);
		}

		Transform T(false);
		T.set_position(hpos);
		T.set_orientation(qh);

		if (0 <= ANIM->script_start(inst,
							flags,					// direction, loop, etc.
							start_time,				// where to start
							time_scale,				// time scalar.
							transition_duration,	// transition duration
							weight,
							scale,
							&T))
		{
			ScriptLink* link = active_scripts.alloc();
			link->instance = inst;
			link->start_height = _start_height;
			result = inst;
		}
		else
		{
			ANIM->release_script_inst(inst);
		}
	}

	return result;
}

/*
 * Starts a motion so that 'locked_bone' is where it is now when the motion
 * begins: the pose of the motion at start_time is worked out from the channel
 * data, and the motion is moved by what the bone would jump.
 *
 * (The shipped code goes on with the channels of a motion that did not start
 * and with channels it did not find, takes any number of bones on the way to
 * the root and never ends when the bone is not under the root.)
 */
SCRIPT_INST DeformableObject::start_motion_locked(	SCRIPT_SET_ARCH set, const char* script_name,
													float start_time,
													float transition_duration,
													float time_scale,
													float weight,
													unsigned int flags,
													float heading,
													INSTANCE_INDEX locked_bone)
{
	const int MAX_LOCKED_CHAIN = 64;

	Vector pb0 = ENG->get_position(locked_bone);

// start new motion.
	SCRIPT_INST result = start_motion(set, script_name, start_time, transition_duration, time_scale, weight, flags, heading);
	if (result == INVALID_SCRIPT_INST)
	{
		return result;
	}

// build up list of channel data from root to locked bone.
	const JointInfo* joints[MAX_LOCKED_CHAIN];
	Quaternion jq[MAX_LOCKED_CHAIN];
	int i = 0;

	Animation::Target t;
	t.type = Animation::JOINT;

	INSTANCE_INDEX root = get_root();

	// Walk the heirarchy from the bone to the root.
	INSTANCE_INDEX bone = locked_bone;
	while (bone != root)
	{
		if (bone == INVALID_INSTANCE_INDEX || i == MAX_LOCKED_CHAIN)
		{
			return result;
		}

		INSTANCE_INDEX parent = ENG->get_instance_parent(bone);
		const JointInfo* jnt = ENG->get_joint_info(bone);
		if (jnt == NULL)
		{
			return result;
		}

		// Save the joint info for later.
		joints[i] = jnt;

		t.joint = bone;

		// Get the channel information for this bone.
		// NOTE: All bones are asserted to be spherical with quaternion animation data.
		CHANNEL_INSTANCE_INDEX channel = ANIM->find_channel(result, t);
		IChannel2* channel_arch = NULL;
		CHANNEL->get_channel_archetype(channel, channel_arch);
		if (channel_arch == NULL)
		{
			return result;
		}

		const void* base = NULL;
		const void* next = NULL;
		SINGLE ratio = 0;

		// Get the two quaternions on either side of the given time, and the interpolation ratio between them.
		channel_arch->get_data_pair(start_time, base, next, ratio);
		channel_arch->Release();
		if (base == NULL || next == NULL)
		{
			return result;
		}

		// Calculate and store the interpolated channel value for the start time.
		jq[i] = Interpolate(*(const Quaternion*)base, *(const Quaternion*)next, ratio);

		bone = parent;
		i++;
	}

	int num_joints = i;

// get root transform.

	// root animation has its own channel, comprised of a vector and a quaternion
	t.type = Animation::OBJECT;
	t.object = root;

	CHANNEL_INSTANCE_INDEX channel = ANIM->find_channel(result, t);
	IChannel2* channel_arch = NULL;
	CHANNEL->get_channel_archetype(channel, channel_arch);
	if (channel_arch == NULL)
	{
		return result;
	}

	const void* base = NULL;
	const void* next = NULL;
	SINGLE ratio = 0;

	// Retrieve the pair for the starting time, then calculate its interpolation value.
	channel_arch->get_data_pair(start_time, base, next, ratio);
	if (base == NULL || next == NULL)
	{
		channel_arch->Release();
		return result;
	}

	Vector v(Interpolate(*(const Vector*)base, *(const Vector*)next, ratio));
	Quaternion q(Interpolate(*(const Quaternion*)((const Vector*)base + 1), *(const Quaternion*)((const Vector*)next + 1), ratio));

	channel_arch->Release();

	// R == rotation of root in new animation
	// v == translation of root in new animation
	Matrix R(q);

	Vector p = v, pprev = v;
	Matrix Rprev = R;

// now go back and evaluate kinematic chain based on animation data in order to
// determine locked bone position.

// the transformations are applied in reverse order, i.e. from root to bone
	for (i = num_joints - 1; i >= 0; i--)
	{
		Matrix Rj(jq[i]);

		const JointInfo* j = joints[i];
		R = Rprev * Rj * j->rel_orientation;
		p = pprev + Rprev * j->parent_point - R * j->child_point;

		pprev = p;
		Rprev = R;
	}

	//pb0 is the current worldspace location of the locked bone
	//p is the locked bone's location in the model space of the transition animation.
	Vector offset = (pb0 - root_transform().translation) - p;

	// Apply the world space offset.
	ANIM->adjust_start_position(result, offset);

	return result;
}

void DeformableObject::stop_motion(void)
{
	ScriptLink* link = active_scripts.first();
	while (link)
	{
		ScriptLink* next = active_scripts.next(link);

		link->release(ANIM);
		active_scripts.free(link);

		link = next;
	}
}

void DeformableObject::stop_single_motion(const SCRIPT_INST inst)
{
	ScriptLink* link = active_scripts.first();
	while (link)
	{
		ScriptLink* next = active_scripts.next(link);

		if (!link->ik_script && inst == link->instance)
		{
			link->release(ANIM);
			active_scripts.free(link);
			break;
		}

		link = next;
	}
}

void DeformableObject::update(void)
{
	ScriptLink* link = active_scripts.first();
	while (link)
	{
		ScriptLink* next = active_scripts.next(link);

		if (link->ik_script)
		{
			// An aim that has ended stays for as long as its channels blend out.
			if (link->ik->done)
			{
				if (link->ik->channels.empty() || !CHANNEL->channel_in_use(link->ik->channels[0]))
				{
					link->release(ANIM);
					active_scripts.free(link);
				}
			}
		}
		else
		{
			if (ANIM->script_is_done(link->instance))
			{
				ANIM->release_script_inst(link->instance);
				active_scripts.free(link);
			}
		}

		link = next;
	}

	if (active_scripts.count() == 0)
	{
		last_height = root_transform().translation.y - floor_height;
	}
}

//--------------------------------------------------------------------------//
// Position
//--------------------------------------------------------------------------//

/*
 * The height of the position is not taken: a deformable stands on its floor,
 * as high above it as its scripts put it.
 */
void DeformableObject::set_position(const Vector& pos)
{
	update();

	Vector new_pos = pos;
	bool changed = false;

	ScriptLink* link = active_scripts.first();
	while (link)
	{
		if (!link->ik_script)
		{
			Vector abs(0, 0, 0), offset(0, 0, 0);
			float dheight;

			float anim_height, script_start_height;
			if (ANIM->get_script_start_height(link->instance, script_start_height))
			{
				ANIM->get_root_data(link->instance, abs, offset);
				dheight = offset.y;
				anim_height = script_start_height;
			}
			else
			{
				anim_height = last_height;
				dheight = 0;
			}

			float desired_rel_height = anim_height + dheight;
			float desired_height = floor_height + desired_rel_height;

			Vector adjusted = pos;
			adjusted.y = desired_height;
			new_pos = adjusted;

			ANIM->change_script_position(link->instance, adjusted);
			changed = true;
		}

		link = active_scripts.next(link);
	}

	if (!changed)
	{
		new_pos.y = last_height + floor_height;
	}

	ENG->set_position(get_root(), new_pos);
}

void DeformableObject::set_orientation(const Matrix& R)
{
	ScriptLink* link = active_scripts.first();
	while (link)
	{
		if (!link->ik_script)
		{
			ANIM->change_script_orientation(link->instance, R);
		}

		link = active_scripts.next(link);
	}

	ENG->set_orientation(get_root(), R);
}

void DeformableObject::set_floor_height(float height)
{
	floor_height = height;

	update();

	ScriptLink* link = active_scripts.first();
	while (link)
	{
		if (!link->ik_script)
		{
			float dheight, current_height;

			float anim_height, script_start_height = 0;
			if (ANIM->get_script_start_height(link->instance, script_start_height))
			{
				Vector abs(0, 0, 0), offset(0, 0, 0);
				ANIM->get_root_data(link->instance, abs, offset);
				current_height = abs.y;
				dheight = offset.y;
				anim_height = script_start_height;
			}
			else
			{
				anim_height = last_height;
				dheight = 0;
				current_height = root_transform().translation.y;
			}

			float desired_rel_height = anim_height + dheight;
			float desired_height = floor_height + desired_rel_height;

			float dc = desired_height - current_height;
			if (fabs(dc) > FLT_EPSILON)
			{
				Vector adjusted(0, dc, 0);
				ANIM->adjust_start_position(link->instance, adjusted);
			}
		}

		link = active_scripts.next(link);
	}
}

//--------------------------------------------------------------------------//
// Queries
//--------------------------------------------------------------------------//

U32 DeformableObject::get_num_active_scripts(void)
{
	update();

	return active_scripts.count();
}

// As shipped: the aims are counted and described with the scripts; what is
// reported as the script instance of an aim is its handle.
void DeformableObject::describe_active_scripts(ActiveScriptDesc* desc)
{
	ScriptLink* link = active_scripts.first();
	ActiveScriptDesc* dst = desc;

	while (link)
	{
		dst->instance = link->instance;
		dst++;

		link = active_scripts.next(link);
	}
}

bool DeformableObject::enumerate_hardpoints(DEFORM_HARDPOINT_CALLBACK callback, void* context)
{
	COMPTR<IHardpoint> HARDPOINT;
	if (FAILED(ENG->QueryInterface(IID_IHardpoint, HARDPOINT)))
	{
		GENERAL_WARNING("Deform: Unable to acquire IID_IHardpoint, unable to continue");
		return false;
	}

	for (int i = 0; i < num_parts; i++)
	{
		SkeletonInstance* skel = parts[i].skeleton;
		for (int j = 0; j < skel->next_bone; j++)
		{
			HardpointEnum e;
			e.callback = callback;
			e.context = context;
			e.bone = skel->bones[j].index;

			HARDPOINT->enumerate_hardpoints(enumerate_hardpoint, skel->arch->bones[j].arch, &e);
		}
	}

	return true;
}

bool DeformableObject::get_statistics(DeformableStatistics* stats) const
{
	if (stats == NULL)
	{
		return false;
	}

	if (num_parts <= 0)
	{
		return false;
	}

	stats->num_parts = num_parts;
	stats->min_lod = 0xFFFFFFFF;
	stats->num_vertices = 0;
	stats->num_indices = 0;
	stats->num_points = 0;
	stats->num_skinned_points = 0;
	stats->num_skinned_bones = 0;
	stats->num_bones = 0;
	stats->num_rendered = 0;

	// (The shipped code takes every mesh for a skinned one.)
	for (int i = 0; i < num_parts; i++)
	{
		if ((U32)parts[i].mesh_index < stats->min_lod)
		{
			stats->min_lod = parts[i].mesh_index;
		}

		stats->num_bones += parts[i].skeleton->next_bone;

		if (parts[i].mesh)
		{
			parts[i].mesh->add_statistics(stats);
		}
	}

	return true;
}

/*
 * A sphere around the spheres of the parts, centered on the one of the first
 * part. (The shipped code takes the sphere of a part that has none from
 * memory it did not set.)
 */
bool DeformableObject::get_bounding_sphere(float* radius, Vector* center) const
{
	if (num_parts <= 0)
	{
		return false;
	}

	float r = 0;
	Vector c(0, 0, 0);
	bool found = false;

	for (int i = 0; i < num_parts; i++)
	{
		float part_r;
		Vector part_c;
		if (parts[i].get_bounding_sphere(&part_r, &part_c))
		{
			if (!found)
			{
				r = part_r;
				c = part_c;
				found = true;
			}
			else
			{
				part_r += (part_c - c).magnitude();
				if (part_r > r)
				{
					r = part_r;
				}
			}
		}
	}

	bool result = (r > 0);
	if (result)
	{
		*center = c;
		*radius = r;
	}

	return result;
}

//--------------------------------------------------------------------------//
// Aims
//--------------------------------------------------------------------------//

/*
 * The joints of the aim are taken out of the scripts that start from now on:
 * the aim drives them with channels of its own.
 *
 * (The shipped code collects the chain in two arrays of MAX_IK_JOINTS on the
 * stack before it checks its length, leaves a half made aim in the list when
 * the chain is too long, and never ends when the root of the aim is not above
 * the end effector.)
 */
HANDLE DeformableObject::start_aim(const AimDesc& desc, float transition_duration)
{
	INSTANCE_INDEX root = get_root();

	// The chain, from the end effector up.
	std::vector<JOINT_INDEX> chain;
	bool child_offset = false;

	INSTANCE_INDEX obj;
	for (obj = desc.end_effector; obj != desc.root; obj = ENG->get_instance_parent(obj))
	{
		const JointInfo* jnt = (obj != INVALID_INSTANCE_INDEX) ? ENG->get_joint_info(obj) : NULL;
		if (jnt == NULL)
		{
			GENERAL_WARNING("deform::start_aim(): root is not above the end effector -- exiting");
			return INVALID_HANDLE_VALUE;
		}

		if (jnt->type == JT_SPHERICAL)
		{
			float cm = jnt->child_point.magnitude();
			child_offset = (cm > 1e-5);
		}

		chain.push_back(obj);
	}

	if (ANIM)
	{
		for (size_t n = 0; n < chain.size(); n++)
		{
			bool blocked = false;
			ANIM->is_instance_excluded(chain[n], blocked);
			if (blocked)
			{
				// something else drives this joint: give the others back
				while (n--)
				{
					ANIM->include_instance(chain[n]);
				}

				GENERAL_WARNING("deform::start_aim(): instance blocked -- exiting");
				return INVALID_HANDLE_VALUE;
			}

			ANIM->exclude_instance(chain[n]);
		}
	}

	if (chain.size() > MAX_IK_JOINTS)
	{
		GENERAL_WARNING(TEMPSTR("too many joints specified for ik event. %d / %d", (int)chain.size(), MAX_IK_JOINTS));

		if (ANIM)
		{
			for (JOINT_INDEX joint : chain)
			{
				ANIM->include_instance(joint);
			}
		}

		return INVALID_HANDLE_VALUE;
	}

// REVERSE JOINTS!
	std::vector<JOINT_INDEX> joints(chain.rbegin(), chain.rend());
	int num_joints = (int)joints.size();

	ScriptLink* link = active_scripts.alloc();
	link->ik_script = true;
	link->ik = new IKScriptLink(desc, joints, child_offset);

	IKScriptLink* ik = link->ik;

	Animation::StartParms parms;
	parms.transition_duration = transition_duration;
	parms.flags = (desc.flags & AimDesc::AD_OVERLAY) ? Animation::OVERLAY : 0;

	Animation::Target target;
	target.type = Animation::JOINT;

	for (int i = 0; i < num_joints; i++)
	{
		target.joint = joints[i];

		CHANNEL_INSTANCE_INDEX idx = CHANNEL->create_channel_instance(ik, DT_QUATERNION, target, root);
		ik->channels.push_back(idx);
		CHANNEL->start(idx, &parms);

	// As shipped: what the solver pulls the joint towards is not the middle of
	// its limits but the state it has now.
		Quaternion qmid;
		qmid.set_identity();
		ENG->get_joint_state(joints[i], IE_JST_BASIC, &qmid.w);
		ik->Rmid[i] = Matrix(qmid);

		INSTANCE_INDEX child = joints[i];
		for (int j = 0; j < desc.num_locked_children; j++)
		{
			if (desc.locked_children[j] == child)
			{
				ik->locked[i] = true;
				break;
			}
		}
	}

	return (HANDLE)link;
}

/*
 * The aim does not go at once: its channels blend out and update() lets go of
 * it when they are done. (The shipped code takes any handle for the link of
 * an aim.)
 */
void DeformableObject::end_aim(HANDLE aim)
{
	ScriptLink* link = find_aim(aim);
	if (link)
	{
		IKScriptLink* ik = link->ik;

		ik->done = true;

		if (ANIM)
		{
			INSTANCE_INDEX obj = ik->end_effector;
			while (obj != ik->root && obj != INVALID_INSTANCE_INDEX)
			{
				ANIM->include_instance(obj);
				obj = ENG->get_instance_parent(obj);
			}
		}
	}
}

ScriptLink* DeformableObject::find_aim(HANDLE aim) const
{
	ScriptLink* link = active_scripts.first();
	while (link)
	{
		if (link == (ScriptLink*)aim && link->ik_script)
		{
			return link;
		}

		link = active_scripts.next(link);
	}

	return NULL;
}

//--------------------------------------------------------------------------//
// Animation::IEventHandler
//--------------------------------------------------------------------------//

// UGLY. Need more data to come back from the callback to easily identify source
// instead of searching script by script.
ScriptLink* DeformableObject::find_script(CHANNEL_INSTANCE_INDEX channel_id) const
{
	ScriptLink* link = active_scripts.first();
	while (link)
	{
		if (!link->ik_script)
		{
			if (ANIM->script_contains_channel(link->instance, channel_id))
			{
				break;
			}
		}

		link = active_scripts.next(link);
	}

	return link;
}

void DeformableObject::on_event(CHANNEL_INSTANCE_INDEX channel_id, void* user_supplied, const EventIterator& event_iterator)
{
	if (callback)
	{
		const char* script_name = NULL;

		ScriptLink* link = find_script(channel_id);
		if (link)
		{
			ANIM->get_instance_name(link->instance, script_name);
		}

		// As shipped: the application is not handed the channel but the name
		// of the script the event comes from.
		callback->on_event(reinterpret_cast<CHANNEL_INSTANCE_INDEX>(script_name), user_supplied, event_iterator);
	}
}

void DeformableObject::on_finished(CHANNEL_INSTANCE_INDEX channel_id, void* user_supplied)
{
	if (callback)
	{
		callback->on_finished(channel_id, user_supplied);
	}
}

/*
 * A script that loops starts over from where the root is, on the floor and
 * upright.
 */
void DeformableObject::on_loop(CHANNEL_INSTANCE_INDEX channel_id, Transform& T, void* user_supplied)
{
	ScriptLink* link = find_script(channel_id);
	if (link)
	{
		const Vector& pos = T.get_position();

		float anim_height, script_start_height;
		if (ANIM->get_script_start_height(link->instance, script_start_height))
		{
			anim_height = script_start_height;
		}
		else
		{
			anim_height = last_height;
		}

		float height = floor_height + anim_height;

		Vector hpos(pos.x, height, pos.z);
		T.set_position(hpos);

		Quaternion qh = get_heading_quaternion(T.get_orientation());
		T.set_orientation(qh);

		if (callback)
		{
			callback->on_loop(channel_id, T, user_supplied);
		}
	}
}
