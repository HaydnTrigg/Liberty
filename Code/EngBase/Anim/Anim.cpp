#include "EngBase.h"

#include "Anim.h"
#include "PersistAnim.h"

/*
 * Anim.cpp
 *
 * Script archetypes and scripts. See Anim.h.
 *
 *	assume that the first channel that contains only vector data is the "root"
 */

using namespace Animation;

INSTANCE_SET ExcludedInstances;

//

// The part of the compound object 'root' that has this name: the root itself
// or one of the instances below it.
//
static INSTANCE_INDEX FindObj(INSTANCE_INDEX root, const char* child_name)
{
	if(!strcmp(SafeName (g_engine->get_instance_part_name(root).name), child_name))
	{
		return	root;
	}

	INSTANCE_INDEX		child	= INVALID_INSTANCE_INDEX;

	while((child = g_engine->get_instance_child_next (root, 0, child)) != INVALID_INSTANCE_INDEX)
	{
		if(!strcmp(SafeName (g_engine->get_instance_part_name(child).name), child_name))
		{
			return	child;
		}
	}

	return	INVALID_INSTANCE_INDEX;
}

//

// Reads the name that the file holds (with its terminator) and returns its CRC.
//
U32 ChannelMapping::read_name (IFileSystem* fs, const char* filename, std::string& name)
{
	DAFILEDESC desc (filename);

	HANDLE handle = fs->OpenChild (&desc);

	if (handle == INVALID_HANDLE_VALUE)
	{
		return DACOM_CRC::GetCRC32 (NULL);
	}

	DWORD fsize = fs->GetFileSize (handle, NULL);
	DWORD read_size = 0;

	// (the shipped code takes it that the terminator is in the file)
	std::vector<char> text (fsize + 1, 0);

	fs->ReadFile (handle, text.data (), fsize, &read_size);

	fs->CloseHandle (handle);

	name = text.data ();

	return DACOM_CRC::GetCRC32 (name.c_str ());
}

//

void ChannelMapping::read_channel (IFileSystem* fs)
{
	if (fs->SetCurrentDirectory (PersistAnimChannelData))
	{
		DACOMDESC desc (CLSID_ChannelArchetype);

		GENRESULT ok = DACOM_Acquire ()->CreateInstance (&desc, archetype);

		if (ok == GR_OK)
		{
			archetype->load (fs);
		}

		fs->SetCurrentDirectory ("..");
	}
}

//

float ScriptArchetype::get_duration (void) const
{
	SINGLE dur = -1;

	// (a script without a channel has none; the shipped code asks it all the same)
	if (longest_channel)
		longest_channel->get_duration (dur);

	return dur;
}

//

// A script is a directory with one directory per channel mapping (and the
// height the root starts at, if the script has one).
//
bool ScriptArchetype::init (const char* _name, IFileSystem* fs)
{
	const size_t JointStemLen = strlen (PersistAnimJointMapStem);
	const size_t ObjectStemLen = strlen (PersistAnimObjectMapStem);
	const size_t EventStemLen = strlen (PersistAnimEventMapStem);

	name = _name;

	WIN32_FIND_DATA find_data;

	HANDLE srch = fs->FindFirstFile ("*", &find_data);

	if (INVALID_HANDLE_VALUE != srch)
	{
		//get length (in seconds) of longest channel

		float duration = -1;

		do
		{
			if (!(find_data.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY))
			{
				if (!strcmp(find_data.cFileName, PersistAnimRootHeightFilename))
				{
					DAFILEDESC desc = find_data.cFileName;
					desc.hFindFirst = srch;

					HANDLE h = fs->OpenChild (&desc);

					if (h != INVALID_HANDLE_VALUE)
					{
						DWORD bytes_read;
						fs->ReadFile(h, &start_height, sizeof(float), &bytes_read);
						fs->CloseHandle (h);

						sh_valid = TRUE;
					}
				}
			}
			else if (find_data.cFileName[0] != '.')
			{
				COMPTR<IFileSystem> cfs;

				DAFILEDESC desc = find_data.cFileName;
				desc.hFindFirst = srch;

				fs->CreateInstance (&desc, cfs);

				// As shipped: an event map is not read.
				if (cfs && strncmp (find_data.cFileName, PersistAnimEventMapStem, EventStemLen))
				{
					channels.resize (channels.size () + 1);

					ChannelMapping& channelEntry = channels.back ();

					if (!strncmp (find_data.cFileName, PersistAnimJointMapStem, JointStemLen))
					{
						//read in parent object name

						channelEntry.parent = channelEntry.read_name (cfs, PersistAnimParentFilename, channelEntry.parent_name);

						//read in child object name

						channelEntry.child = channelEntry.read_name (cfs, PersistAnimChildFilename, channelEntry.child_name);

						//read in channel

						channelEntry.read_channel (cfs);
					}
					else if (!strncmp (find_data.cFileName, PersistAnimObjectMapStem, ObjectStemLen))
					{
						channelEntry.parent = channelEntry.read_name (cfs, PersistAnimParentFilename, channelEntry.parent_name);
						channelEntry.read_channel (cfs);
					}

					if (channelEntry.archetype)
					{
						SINGLE d;
						channelEntry.archetype->get_duration (d);

						if (duration < d)
						{
							longest_channel = channelEntry.archetype;
							duration = d;
						}
					}
				}
			}
		}
		while (fs->FindNextFile (srch, &find_data));

		fs->FindClose (srch);
	}

	return true;
}

//
// EMAURER the "old" data format (a "Chnl" directory with the channels of all scripts and
// one file of mapping records per script) is not read any more.
//

//

static GENRESULT LoadScripts (SCRIPT_ARCH_MAP& map, IFileSystem* fs)
{
	if (fs->SetCurrentDirectory (SCRIPT_DIR_NAME))
	{
		WIN32_FIND_DATA find_data;

		HANDLE srch = fs->FindFirstFile ("*", &find_data);

		if (INVALID_HANDLE_VALUE != srch)
		{
			do
			{
				if (find_data.cFileName[0] != '.')
				{
					DAFILEDESC dsc (find_data.cFileName);
					dsc.hFindFirst = srch;

					COMPTR<IFileSystem> cfs;
					fs->CreateInstance (&dsc, cfs);

					//EMAURER only the "new" data format is supported: every script is a directory.

					bool is_dir = (find_data.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY)!=0;

					if (is_dir && cfs)
					{
						//the scripts are found by the CRC of their names.

						map[DACOM_CRC::GetCRC32 (find_data.cFileName)].init (find_data.cFileName, cfs);
					}
				}
			}
			while (fs->FindNextFile (srch, &find_data));

			fs->FindClose (srch);
		}

		fs->SetCurrentDirectory ("..");
	}

	return GR_OK;
}

//

GENRESULT EnumScripts (SCRIPT_ENUM_CALLBACK callback, IFileSystem* fs, void* misc)
{
	GENRESULT gr = GR_GENERIC;

	if (fs->SetCurrentDirectory (ANIMATION_DIR_NAME))
	{
		if (fs->SetCurrentDirectory (SCRIPT_DIR_NAME))
		{
			gr = GR_OK;
			WIN32_FIND_DATA find_data;

			HANDLE srch = fs->FindFirstFile ("*", &find_data);

			if (INVALID_HANDLE_VALUE != srch)
			{
				do
				{
					if (find_data.cFileName[0] != '.')
					{
						//EMAURER "new" data format: this "file" is a directory.

						if (find_data.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY)
						{
							callback (find_data.cFileName, misc);
						}
					}
				}
				while (fs->FindNextFile (srch, &find_data));

				fs->FindClose (srch);
			}

			fs->SetCurrentDirectory ("..");
		}

		fs->SetCurrentDirectory ("..");
	}

	return gr;
}

//

static GENRESULT LoadSubScripts (SCRIPT_ARCH_MAP& map, IFileSystem* fs, const char *nameList[], int nameCount)
{
	if (fs->SetCurrentDirectory (SCRIPT_DIR_NAME))
	{
		// Walk the list of names, attempting to load each one as a new style animation.
		for (int i = 0; i < nameCount; ++i)
		{
			const char *filename = nameList[i];
			if (filename == NULL)
			{
				GENERAL_WARNING ("Null name in animation sub set. Aborting subset load.\n");
				break;
			}

			// New style animations are stored in directories only.
			if (fs->GetFileAttributes (filename) & FILE_ATTRIBUTE_DIRECTORY)
			{
				// Ensure that the filename is not already in the map. If it is, it is already loaded.

				if (map.find (DACOM_CRC::GetCRC32 (filename)) == map.end())
				{
					DAFILEDESC dsc (filename);
					COMPTR<IFileSystem> cfs;
					if (fs->CreateInstance (&dsc, cfs) == GR_OK)
					{
						map[DACOM_CRC::GetCRC32 (filename)].init (filename, cfs);
					}
					else
					{
						GENERAL_WARNING (TEMPSTR("Failed to open animation \"%s\". Skipping.\n", filename));
					}
				}
			}
			else
			{
				GENERAL_WARNING (TEMPSTR("Unknown or old style animation \"%s\". Skipping.\n", filename));
			}
		}

		fs->SetCurrentDirectory ("..");
	}

	return GR_OK;
}

//------------------

GENRESULT ScriptSet::load (IFileSystem* parent)
{
	GENRESULT gr = GR_GENERIC;

	if (parent->SetCurrentDirectory (ANIMATION_DIR_NAME))
	{
		LoadScripts (scripts, parent);

		parent->SetCurrentDirectory ("..");

		gr = GR_OK;
	}

	return gr;
}

//------------------

GENRESULT ScriptSet::load_subset (IFileSystem* parent, const char *nameList[], int nameCount)
{
	GENRESULT gr = GR_GENERIC;

	if (parent->SetCurrentDirectory (ANIMATION_DIR_NAME))
	{
		gr = LoadSubScripts (scripts, parent, nameList, nameCount);

		parent->SetCurrentDirectory ("..");
	}

	return gr;
}

//------------------

GENRESULT ScriptSet::unload_subset (const char *nameList[], int nameCount)
{
	// Unload all of the animations whose names match those in the list.
	for (int i = 0; i < nameCount; ++i)
	{
		const char *name = nameList[i];
		if (name)
		{
			if (scripts.erase (DACOM_CRC::GetCRC32 (name)) == 0)
			{
				GENERAL_WARNING (TEMPSTR("Failed to remove animation \"%s\".\n", name));
			}
		}
	}

	return GR_OK;
}

//------------------

U32 ScriptSet::AddRef (void)
{
	return ++ref_count;
}

U32 ScriptSet::Release (void)
{
	U32 ret = --ref_count;

	if (!ret)
		delete this;

	return ret;
}

GENRESULT ScriptSet::QueryInterface (const char*, void**)
{
	return GR_GENERIC;
}

//------------------

Script::Script (void)
{
	root = INVALID_INSTANCE_INDEX;
	longest = NULL;
	archetype = NULL;
}

//

void Script::load (const ScriptArchetype* _archetype)
{
	archetype = _archetype;

	//create channel instances based on the channel archetypes
	//in the ScriptArchetype.
	//
	//(a mapping whose channel could not be loaded gets none: connect() drops
	//it. The shipped code does not expect one.)

	channels.resize (archetype->channels.size());

	CHANNEL_VECTOR::iterator inst_it = channels.begin ();

	for (CHANNEL_MAPPING_VECTOR::const_iterator i = archetype->channels.begin ();
		i < archetype->channels.end ();
		i++, inst_it++)
	{
		IChannel2* channel_arch = (*i).archetype;

		Channel::Object* object = NULL;

		U32 dtype = 0;

		if (channel_arch)
			channel_arch->get_data_type (dtype);

		switch (dtype)
		{
			case DT_FLOAT:
				object = new Channel::FloatStream (channel_arch);
				break;
			case DT_VECTOR:
				object = new Channel::VectorStream (channel_arch);
				break;
			case DT_QUATERNION:
				object = new Channel::QuatStream (channel_arch);
				break;
			case DT_QUATERNION | DT_VECTOR:
				object = new Channel::FullStream (channel_arch);
				break;
			case DT_EVENT:
				object = new Channel::Object (channel_arch);
				break;
		}

		(*inst_it) = object;
	}
}

//

BOOL32 Script::all_channels_finished (const IChannel* ICHANNEL) const
{
	BOOL32 result = TRUE;

	CHANNEL_VECTOR::const_iterator chan = channels.begin();
	const CHANNEL_VECTOR::const_iterator end = channels.end();

	while (chan < end)
	{
	// Don't consider event channels when deciding whether channels are finished or not.
		U32 dtype = (*chan)->get_data_type ();

		if ((dtype != DT_EVENT) && ICHANNEL->channel_in_use(CHANNEL_INSTANCE_INDEX(*chan)))
		{
			result = FALSE;
			break;
		}
		chan++;
	}

	return result;
}

//

BOOL32 Script::contains_channel(CHANNEL_INSTANCE_INDEX channel_instance) const
{
	BOOL32 result = FALSE;

	CHANNEL_VECTOR::const_iterator chan = channels.begin();
	const CHANNEL_VECTOR::const_iterator end = channels.end();

	while (chan < end)
	{
		CHANNEL_INSTANCE_INDEX idx = (CHANNEL_INSTANCE_INDEX)(*chan);
		if (idx == channel_instance)
		{
			result = TRUE;
			break;
		}
		chan++;
	}

	return result;
}

//

BOOL32 Script::get_root_data(Vector & absolute, Vector & offset) const
{
	CHANNEL_VECTOR::const_iterator begin = channels.begin();
	const CHANNEL_VECTOR::const_iterator end = channels.end();

	BOOL32 result = FALSE;

	for ( ; begin < end; begin++)
	{
		if ((*begin)->get_data_type() & DT_VECTOR)
		{
			(*begin)->get_current_offset(&absolute.x, &offset.x);
			result = TRUE;
			break;
		}
	}

	return result;
}

//

inline bool IsExcluded (const INSTANCE_INDEX& inst)
{
	return ExcludedInstances.end () != ExcludedInstances.find (inst);
}

// What a channel mapping drives on the compound object 'root': the joint
// above the part named as its child, the part named as its parent, or (with
// no names) the event handler.
//
static bool BuildTarget (Target& target, INSTANCE_INDEX root, const ChannelMapping& mapping, IEventHandler * cb, void* user_data, bool& excluded)
{
	bool result = false;

	excluded = false;

	if (root == INVALID_INSTANCE_INDEX && !cb)
	{
		memset (&target, 0, sizeof (target));
		result = false;
	}
	else
	{
		target.user_data = user_data;

		//map to either a joint or an object

		if (mapping.child)
		{
			INSTANCE_INDEX c = FindObj (root, mapping.child_name.c_str ());

			if (c != INVALID_INSTANCE_INDEX)
			{
				excluded = IsExcluded (c);

				if (!excluded)
				{
					INSTANCE_INDEX p = g_engine->get_instance_parent(c);

					if (INVALID_INSTANCE_INDEX != p)
					{
						result = (mapping.parent == g_engine->get_instance_part_name (p).crc);

						if (result)
						{
							target.type = JOINT;
							target.joint = c;
							target.event_handler = cb;
						}
					}
				}
			}
		}
		else if (mapping.parent)
		{
			INSTANCE_INDEX t = FindObj (root, mapping.parent_name.c_str ());

			if (INVALID_INSTANCE_INDEX == t)
				t = root;

			excluded = IsExcluded (t);

			result = !excluded;

			if (result)
			{
				target.object = t;
				target.type = OBJECT;
				target.event_handler = cb;
			}
		}
		else
		{
			target.object = root;

		// Event handler function should be optional. Let things
		// continue even if there's no handler.

			target.type = EVENT;
			result = cb != NULL;
			target.event_handler = cb;
		}
	}

	return result;
}

//

void Script::connect (INSTANCE_INDEX _root, IEventHandler * cb, void* user_data)
{
	CHANNEL_VECTOR::iterator begin = channels.begin();

	unsigned int i = 0;

	root = _root;

	longest = NULL;
	float ldur = -1.0f;

	while (begin < channels.end ())
	{
		Target target;

		const ChannelMapping& map = archetype->channels[i];

		bool excluded = false;

		if (!*begin ||
			!BuildTarget (target, root, map, cb, user_data, excluded) ||
			!(*begin)->set_target (target, root))
		{
			//EMAURER only build database of the channels that worked correctly.
			if (!excluded)
			{
				if (map.child)
				{
					GENERAL_WARNING (TEMPSTR("%s failed to map JOINT (parent: %s, child: %s) channel.\n",
					archetype->name.c_str (), map.parent_name.c_str (), map.child_name.c_str ()) );
				}
				else if (map.parent)
				{
					GENERAL_WARNING (TEMPSTR("%s failed to map OBJECT (%s) channel.\n",	archetype->name.c_str (), map.parent_name.c_str ()));
				}
			}

			delete *begin;
			begin = channels.erase (begin);
		}
		else
		{
			float d;
			map.archetype->get_duration (d);

			if (ldur < d)
			{
				longest = *begin;
				ldur = d;
			}

			begin++;
		}

		i++;
	}
}

//

int Script::start (unsigned int flags, float time, float scale, float transition_duration, float weight, float translation_scale, const Transform * start_xform)
{
	int result = 0;

	StartParms parms;

	parms.flags = flags & (LOOP|OSCILLATE|XLAT_BLEND_X|XLAT_BLEND_Y|XLAT_BLEND_Z|NO_XLAT_OFFSET|OVERLAY);

	parms.time_scale = (flags & BACKWARDS) ? -1.0f : 1.0f;
	parms.time_scale *= (float) fabs (scale);

	parms.transition_duration = transition_duration;
	parms.weight = weight;
	parms.translation_scale = translation_scale;
	parms.xform = start_xform;
	parms.start_time = time;

	CHANNEL_VECTOR::iterator begin = channels.begin();
	const CHANNEL_VECTOR::iterator end = channels.end();

	if (flags & BACKWARDS)
	{
		float dur = -1;

		for (; begin < end; ++begin)
		{
			if (dur < 0.0f)
				dur = (*begin)->get_duration ();
			else if (dur != (*begin)->get_duration ())
				result = 1;
		}
	}

	//EMAURER if a script is started at a time that is past the end of
	//a channel that is part of the script, set that channel to it's end.

	for (begin = channels.begin (); begin < end; ++begin)
	{
		if (!(*begin)->start (parms))
			result = -1;
	}

	return result;
}

//

int Script::resume (void)
{
	int result = 0;

	// (a script that has no channel has nothing to go by; the shipped code
	// does not look)
	if (!longest)
		return -1;

	StartParms parms;

	parms.flags = longest->flags & (LOOP|OSCILLATE|XLAT_BLEND_X|XLAT_BLEND_Y|XLAT_BLEND_Z|NO_XLAT_OFFSET|OVERLAY);

	parms.time_scale = longest->time_scale;

	parms.transition_duration = 0.0f;
	parms.weight = longest->weight;
	parms.translation_scale = longest->translation_scale;
	parms.xform = NULL;
	parms.start_time = CUR;

	CHANNEL_VECTOR::iterator begin = channels.begin();
	const CHANNEL_VECTOR::iterator end = channels.end();

	// As shipped: the flags that are kept have no BACKWARDS among them, so the
	// durations are never compared here.
	if (parms.flags & BACKWARDS)
	{
		float dur = -1;

		for (; begin < end; ++begin)
		{
			if (dur < 0.0f)
				dur = (*begin)->get_duration ();
			else if (dur != (*begin)->get_duration ())
				result = 1;
		}
	}

	for (begin = channels.begin (); begin < end; ++begin)
	{
		if (!(*begin)->start (parms))
			result = -1;
	}

	return result;
}

//

void Script::stop (void)
{
	CHANNEL_VECTOR::iterator begin = channels.begin();
	const CHANNEL_VECTOR::const_iterator end = channels.end();

	for (; begin < end; ++begin)
	{
		(*begin)->active = false;
		(*begin)->suspend ();
	}
}

//

void Script::suspend (void)
{
	CHANNEL_VECTOR::iterator begin = channels.begin();
	const CHANNEL_VECTOR::const_iterator end = channels.end();

	for (; begin < end; ++begin)
	{
		(*begin)->suspend ();
	}
}

//

CHANNEL_INSTANCE_INDEX Script::find_channel(Target & target) const
{
	CHANNEL_INSTANCE_INDEX result = INVALID_CHANNEL_INSTANCE_INDEX;

	CHANNEL_VECTOR::const_iterator begin = channels.begin();
	const CHANNEL_VECTOR::const_iterator end = channels.end();

	while (begin < end)
	{
		Target ct = (*begin)->get_target();

		if (ct == target)
		{
			result = (CHANNEL_INSTANCE_INDEX)(*begin);
			break;
		}

		begin++;
	}

	return result;
}

//

void Script::set_current_time(float t)
{
	CHANNEL_VECTOR::iterator chan = channels.begin();
	const CHANNEL_VECTOR::const_iterator end = channels.end();

	while (chan < end)
	{
		(*chan)->set_current_time(t);
		chan++;
	}
}

//

float Script::get_current_time (void) const
{
	// (see resume())
	if (!longest)
		return -1.0f;

	return longest->get_current_time ();
}

//

void Script::free (void)
{
	CHANNEL_VECTOR::iterator begin = channels.begin();
	const CHANNEL_VECTOR::const_iterator end = channels.end();

	for (; begin < end; ++begin)
		delete (*begin);

	channels.clear ();

	longest = NULL;
}

//

// The poses that transitions have left on the targets of the script go
// along when the script is moved.
//
template <class Change>
static void ChangePoses (const Channel::Object* chan, TARGET_MAP& targets, Change change)
{
	const Target& target = chan->get_target ();

	if (target.type == OBJECT)
	{
		TARGET_MAP::iterator it = targets.find (target);

		if (it != targets.end ())
		{
			MotionStackNode * node = (*it).second.motion_list.first();
			while (node)
			{
				if (node->type == MSN_POSE)
				{
					change (static_cast<PoseNode *> (node));
				}
				node = node->next;
			}
		}
	}
}

//

void Script::change_position(const Vector & p, TARGET_MAP& targets)
{
	for (Channel::Object* chan : channels)
	{
		chan->change_position(p);

		ChangePoses (chan, targets, [&p] (PoseNode * pose)
		{
			pose->data[0] = p.x;
			pose->data[1] = p.y;
			pose->data[2] = p.z;
		});
	}
}

//

void Script::change_orientation(const Matrix & orient, TARGET_MAP& targets)
{
	Quaternion q (orient);

	for (Channel::Object* chan : channels)
	{
		chan->change_orientation(orient);

		ChangePoses (chan, targets, [&q] (PoseNode * pose)
		{
			pose->data[3] = q.w;
			pose->data[4] = q.x;
			pose->data[5] = q.y;
			pose->data[6] = q.z;
		});
	}
}

//

void Script::adjust_start_position(const Vector & dp, TARGET_MAP& targets)
{
	for (Channel::Object* chan : channels)
	{
		chan->adjust_start_position(dp);

		ChangePoses (chan, targets, [&dp] (PoseNode * pose)
		{
			pose->data[0] += dp.x;
			pose->data[1] += dp.y;
			pose->data[2] += dp.z;
		});
	}
}
