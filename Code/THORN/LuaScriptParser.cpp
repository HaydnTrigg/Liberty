#include <DACOM.h>
#include <TSmartPointer.h>

#include "Thorn.h"
#include "LuaScriptParser.h"
#include "ThornEvents.h"
#include "ParamCurve.h"
#include "SplinePath.h"
#include "ThornUtil.h"

#include <ReadFile/FileSys.h>

#include <stdarg.h>
#include <stdio.h>
#include <string.h>

#include <map>
#include <string>
#include <type_traits>
#include <vector>

extern "C"
{
#include <Lua/lua.h>
#include <Lua/lualib.h>
}

/*
 * LuaScriptParser.cpp
 *
 * The script reader and writer: LuaScriptParser (a ScriptFileReader) runs a
 * ".thn" script through the embedded Lua 3.2 and turns the "entities" and
 * "events" tables into ThornEntity / ThornEvent data; the writer (a
 * ScriptFileWriter) prints them back as script text. Also the Lua state of
 * the DLL (init_scripting / shutdown_scripting).
 *
 * As shipped, and worth knowing:
 *   - All scripts run in the one Lua state: what a script leaves behind in
 *     its globals is there for the next one, and a script that has no
 *     "events" of its own gets those of the script before it.
 *   - The events name their entities; the names of all the scripts that
 *     have been read are in one list that is never cleared.
 *   - A USER_EVENT only becomes an event of the engine if it has a
 *     "user_event_string" and the application has given the engine
 *     something to keep it in.
 *
 * What differs from the shipped DLL:
 *   - The Lua block of an entity without "type" and of a script without
 *     "entities" is closed. The shipped code leaves it open; after ten of
 *     them Lua has no blocks left and no script can be read any more.
 *   - An event whose first entity does not exist is read (and written) like
 *     any other; the shipped code looks at the entity where the type of the
 *     event depends on it, and writes its name, without having one.
 *   - A sound entity starts from the audio properties a sound has by
 *     default; the shipped reader leaves what the script does not give
 *     uninitialized. The same goes for the orientation of a spatial
 *     animation that has not all three rows.
 *   - The writer writes the two angles of an audio animation ("ain",
 *     "aout") as numbers. The shipped writer passes the integers to "%.6f".
 *   - The writer has no limit on the length of a string, and writes an axis
 *     it has no name for as its number.
 */

//--------------------------------------------------------------------------//
// The names the scripts use, and what they stand for
//--------------------------------------------------------------------------//

struct NamedValue
{
	const char*	name;
	U32			value;
};

static const NamedValue entity_types[] =
{
	{ "UNKNOWN_ENTITY",		K_ENTITY_UNKNOWN },
	{ "COMPOUND",			K_ENTITY_COMPOUND },
	{ "DEFORMABLE",			K_ENTITY_DEFORMABLE },
	{ "CAMERA",				K_ENTITY_CAMERA },
	{ "MONITOR",			K_ENTITY_MONITOR },
	{ "LIGHT",				K_ENTITY_LIGHT },
	{ "SOUND",				K_ENTITY_SOUND },
	{ "MARKER",				K_ENTITY_MARKER },
	{ "HARDPOINT",			K_ENTITY_HARDPOINT },
	{ "SCENE",				K_ENTITY_SCENE },
	{ "SUB_SCENE",			K_ENTITY_SUB_SCENE },
	{ "MOTION_PATH",		K_ENTITY_MOTION_PATH },
	{ "DELETED",			K_ENTITY_DELETED },
	{ "PSYS",				K_ENTITY_PSYS }
};

static const NamedValue event_types[] =
{
	{ "UNDEFINED_EVENT",			K_EVENT_UNDEFINED },
	{ "START_MOTION",				K_EVENT_START_MOTION },
	{ "START_SOUND",				K_EVENT_START_SOUND },
	{ "START_IK",					K_EVENT_START_IK },
	{ "START_PATH_ANIMATION",		K_EVENT_START_PATH_ANIMATION },
	{ "ATTACH_ENTITY",				K_EVENT_ATTACH_ENTITY },
	{ "START_LIGHT_PROP_ANIM",		K_EVENT_START_LIGHT_PROP_ANIM },
	{ "START_CAMERA_PROP_ANIM",		K_EVENT_START_CAMERA_PROP_ANIM },
	{ "START_SPATIAL_PROP_ANIM",	K_EVENT_START_SPATIAL_PROP_ANIM },
	{ "SET_CAMERA",					K_EVENT_SET_CAMERA },
	{ "CONNECT_HARDPOINTS",			K_EVENT_CONNECT_HARDPOINTS },
	{ "START_SUB_SCENE",			K_EVENT_START_SUB_SCENE },
	{ "USER_EVENT",					K_EVENT_USER_EVENT },
	{ "START_PSYS",					K_EVENT_START_PSYS },
	{ "START_PSYS_PROP_ANIM",		K_EVENT_START_PSYS_PROP_ANIM },
	{ "START_AUDIO_PROP_ANIM",		K_EVENT_START_AUDIO_PROP_ANIM },
	{ "START_FOG_PROP_ANIM",		K_EVENT_START_FOG_PROP_ANIM },
	{ "START_REVERB_PROP_ANIM",		K_EVENT_START_REVERB_PROP_ANIM },
	{ "START_FLR_HEIGHT_ANIM",		K_EVENT_START_FLR_HEIGHT_ANIM },
	{ "SUBTITLE",					K_EVENT_SUBTITLE }
};

static const NamedValue axes[] =
{
	{ "X_AXIS",			kXAxis },
	{ "Y_AXIS",			kYAxis },
	{ "Z_AXIS",			kZAxis },
	{ "NEG_X_AXIS",		kNXAxis },
	{ "NEG_Y_AXIS",		kNYAxis },
	{ "NEG_Z_AXIS",		kNZAxis }
};

static const NamedValue fog_modes[] =
{
	{ "F_NONE",		0 },
	{ "F_EXP",		1 },
	{ "F_EXP2",		2 },
	{ "F_LINEAR",	3 }
};

static const NamedValue light_types[] =
{
	{ "L_POINT",	D3DLIGHT_POINT },
	{ "L_SPOT",		D3DLIGHT_SPOT },
	{ "L_DIRECT",	D3DLIGHT_DIRECTIONAL }
};

// As shipped: these are set after the entity types, so that HARDPOINT is the
// target type (1) in a script and an entity of "type = HARDPOINT" a compound.
static const NamedValue constants[] =
{
	{ "REFERENCE",				THORN_ENTITY_REFERENCE },
	{ "HIDDEN",					THORN_ENTITY_HIDDEN },
	{ "FOG_PROPS_REMOVED",		THORN_FOG_PROPS_REMOVED },
	{ "SPATIAL",				THORN_3D_SOUND },
	{ "STREAM",					THORN_STREAM_SOUND },
	{ "LOOP",					THORN_LOOP_SOUND },
	{ "LIT_AMBIENT",			THORN_LIT_AMBIENT },
	{ "LIT_DYNAMIC",			THORN_LIT_DYNAMIC },
	{ "USE_SCRIPT_DURATION",	THORN_USE_SCRIPT_DURATION },
	{ "POSITION",				THORN_UPDATE_POSITION },
	{ "PATH_POSITION",			THORN_UPDATE_POSITION },
	{ "ORIENTATION",			THORN_UPDATE_ORIENTATION },
	{ "LOOK_AT",				THORN_LOOK_AT_ENTITY },
	{ "PARENT_CHILD",			THORN_PARENT_CHILD },
	{ "ENTITY_RELATIVE",		THORN_ENTITY_RELATIVE },
	{ "ORIENTATION_RELATIVE",	THORN_ORIENTATION_RELATIVE },
	{ "ROOT",					K_TARGET_ROOT },
	{ "PART",					K_TARGET_PART },
	{ "HARDPOINT",				K_TARGET_HARDPOINT },
	{ "ADD_PATH",				6 },
	{ "LOOKAT_ENTITY",			8 },
	{ "STOP",					21 },
	{ "STOP_IK",				22 },
	{ "START",					23 },
	{ "PROPERTY_ANIM",			0 }
};

// "START" is the old name of both START_SOUND and START_MOTION.
static const U32 K_OLD_EVENT_START = 23;

// The names of the properties, in the order of the bits of a property mask
// (CameraPropertyIndex ... ReverbPropertyIndex).
// As shipped: the names of the camera properties are not in the order of
// CameraPropertyIndex, so that "aspect" of an animation is the near plane,
// "near" the far plane and "far" the aspect ratio.
static const char* const camera_property_names[K_CAMERA_NUM_PROPERTIES] =
{
	"fovh",
	"aspect",
	"near",
	"far"
};

static const char* const light_property_names[K_LIGHT_NUM_PROPERTIES] =
{
	"color",
	"direction",
	"range",
	"cutoff",
	"on",
	"infinite",
	"atten",
	"theta",
	"type",
	"specular",
	"ambient",
	"diffuse"
};

static const char* const spatial_property_names[K_SPATIAL_NUM_PROPERTIES] =
{
	"pos",
	"orientation",
	"axisrot"
};

static const char* const audio_property_names[K_AUDIO_NUM_PROPERTIES] =
{
	"attenuation",
	"pan",
	"dmin",
	"dmax",
	"ain",
	"aout",
	"atout",
	"rmix"
};

static const char* const fog_property_names[K_FOG_NUM_PROPERTIES] =
{
	"fogon",
	"fogtable",
	"fogcolor",
	"fogmode",
	"fogstart",
	"fogend",
	"fogdensity"
};

static const char* const reverb_property_names[K_REVERB_NUM_PROPERTIES] =
{
	"env",
	"vol",
	"decay",
	"damping"
};

// what an event type is called in a diagnostic (an older list than event_types)
static const char* const event_type_names[] =
{
	"UNDEFINED",
	"USER_EVENT",
	"SET_MONITOR",
	"START_SOUND",
	"START_LIGHT_PROPERTY_ANIM",
	"START_CAMERA_PROPERTY_ANIM",
	"START_SPATIAL_PROPERTY_ANIM",
	"START_IK",
	"START_PATH_MOTION",
	"ATTACH_ENTITY",
	"CONNECT_ENTITY",
	"START_MOTION",
	"USER",
	"START_PSYS",
	"START_PSYS_PROPERTY_ANIM",
	"START_AUDIO_PROPERTY_ANIM",
	"START_FOG_PROPERTY_ANIM",
	"START_REVERB_PROP_ANIM",
	"START_FLR_HEIGHT_ANIM",
	"SUBTITLE"
};

static const char* event_type_name(U32 type)
{
	if (type >= sizeof(event_type_names) / sizeof(event_type_names[0]))
	{
		return "<out of range>";
	}

	return event_type_names[type];
}

// The name of a value in one of the lists above; that of the first entry if
// the value is not in the list.
template <size_t N>
static const char* name_of(const NamedValue (&list)[N], U32 value)
{
	for (const NamedValue& entry : list)
	{
		if (entry.value == value)
		{
			return entry.name;
		}
	}

	return list[0].name;
}

//--------------------------------------------------------------------------//
// The reader's state
//--------------------------------------------------------------------------//

// entity_name -> id of the entity, for the events that refer to entities by name
static std::map<std::string, S32>	entity_index;
static lua_Object					nil_object;				// what a field that is not there reads as
static IScriptEngine*				engine;					// who gets the entities and events (parse)
static U32							script_duration;
static lua_State*					thorn_state;			// the Lua state of thorn.dll
static IUserEventStrings*			user_event_strings;
static U32							table_count;
static bool							constants_registered;

// the entity whose "userprops" are being read
static S32							current_entity = K_ENTITY_INVALID_INDEX;

//--------------------------------------------------------------------------//
// Reading values out of Lua tables
//--------------------------------------------------------------------------//
//
// A field that is not there, or a "table" that is none, gives nil_object.

// (The Lua 3.2 interface takes its strings as char*.)
static lua_Object get_global(const char* name)
{
	return lua_getglobal(const_cast<char*>(name));
}

static void set_global(const char* name, U32 value)
{
	lua_pushnumber(value);
	lua_setglobal(const_cast<char*>(name));
}

static lua_Object get_field(lua_Object table, const char* name)
{
	if (lua_istable(table))
	{
		lua_pushobject(table);
		lua_pushstring(const_cast<char*>(name));
		return lua_gettable();
	}

	return nil_object;
}

static lua_Object get_field(lua_Object table, U32 index)
{
	if (lua_istable(table))
	{
		lua_pushobject(table);
		lua_pushnumber(index);
		return lua_gettable();
	}

	return nil_object;
}

// A Lua number as whatever the destination is. Integers are cut off behind
// the point, and those that do not fit wrap around.
template <class T>
static T to_value(double number)
{
	if constexpr (std::is_same_v<T, bool>)
	{
		return number != 0;
	}
	else if constexpr (std::is_integral_v<T> || std::is_enum_v<T>)
	{
		return (T)(S64)number;
	}
	else
	{
		return (T)number;
	}
}

template <class T>
static T get_number(lua_Object object)
{
	return to_value<T>(lua_getnumber(object));
}

// Fetches the number in a field, as whatever the destination is. Says whether
// it was there.
template <class T>
static bool get_value(T& value, lua_Object table, const char* name)
{
	const lua_Object field = get_field(table, name);

	if (!lua_isnil(field))
	{
		value = get_number<T>(field);
		return true;
	}

	return false;
}

// the axis in a field, or the default
static Axis get_axis(lua_Object table, const char* name, U32 default_value)
{
	get_value(default_value, table, name);

	return (Axis)default_value;
}

// { x, y, z }
static Vector get_vector(lua_Object table)
{
	for (U32 i = 1; i <= 3; i++)
	{
		if (lua_isnil(get_field(table, i)))
		{
			return Vector(0, 0, 0);
		}
	}

	const SINGLE x = get_number<SINGLE>(get_field(table, 1));
	const SINGLE y = get_number<SINGLE>(get_field(table, 2));
	const SINGLE z = get_number<SINGLE>(get_field(table, 3));

	return Vector(x, y, z);
}

// { w, x, y, z }
static Quaternion get_quaternion(lua_Object table)
{
	for (U32 i = 1; i <= 4; i++)
	{
		if (lua_isnil(get_field(table, i)))
		{
			return Quaternion(0, 0, 0, 0);
		}
	}

	const SINGLE w = get_number<SINGLE>(get_field(table, 1));
	const SINGLE x = get_number<SINGLE>(get_field(table, 2));
	const SINGLE y = get_number<SINGLE>(get_field(table, 3));
	const SINGLE z = get_number<SINGLE>(get_field(table, 4));

	return Quaternion(w, x, y, z);
}

// { r, g, b }, 0 - 255
static LightRGB get_color(lua_Object table)
{
	const Vector vector = get_vector(table);
	LightRGB color;

	color.r = (int)vector.x;
	color.g = (int)vector.y;
	color.b = (int)vector.z;

	return color;
}

// { { i }, { j }, { k } }: sets the axes the table has.
static void get_orientation(Matrix& orientation, lua_Object table)
{
	lua_Object row = get_field(table, 1);

	if (!lua_isnil(row))
	{
		orientation.set_i(get_vector(row));
	}

	row = get_field(table, 2);

	if (!lua_isnil(row))
	{
		orientation.set_j(get_vector(row));
	}

	row = get_field(table, 3);

	if (!lua_isnil(row))
	{
		orientation.set_k(get_vector(row));
	}
}

// The string in a field; NULL if the field is not there.
static const char* get_string(lua_Object table, const char* name)
{
	const lua_Object field = get_field(table, name);

	return lua_isnil(field) ? NULL : lua_getstring(field);
}

// Calls a function for every entry of a table: the key is its first and the
// value its second parameter.
static void for_each(lua_Object table, lua_CFunction function)
{
	lua_pushobject(table);
	lua_pushcfunction(function);
	lua_callfunction(get_global("foreach"));
}

//--------------------------------------------------------------------------//
// The Lua state of the DLL
//--------------------------------------------------------------------------//

// What Lua calls with its error messages.
static void lua_error_handler(void)
{
	const lua_Object message = lua_getparam(1);

	if (lua_isstring(message))
	{
		GENERAL_ERROR(TEMPSTR("THORN: LUA error <%s>.\n", lua_getstring(message)));
	}
}

void init_scripting(void)
{
	lua_State* old_state = lua_setstate(NULL);

	lua_open();
	lua_mathlibopen();
	lua_iolibopen();

	thorn_state = lua_setstate(old_state);
}

void shutdown_scripting(void)
{
	lua_State* old_state = lua_setstate(thorn_state);

	lua_close();
	lua_setstate(old_state);

	thorn_state = NULL;
	constants_registered = false;
}

// Gives the scripts their constants, once.
static void register_constants(void)
{
	if (constants_registered)
	{
		return;
	}

	lua_pushcfunction(lua_error_handler);
	lua_seterrormethod();

	for (const NamedValue& type : entity_types)
	{
		set_global(type.name, type.value);
	}

	for (const NamedValue& type : event_types)
	{
		set_global(type.name, type.value);
	}

	for (const NamedValue& axis : axes)
	{
		set_global(axis.name, axis.value);
	}

	for (const NamedValue& constant : constants)
	{
		set_global(constant.name, constant.value);
	}

	nil_object = get_global("I hope this doesnt exist because I am counting on it being nil");

	for (const NamedValue& mode : fog_modes)
	{
		set_global(mode.name, mode.value);
	}

	for (const NamedValue& type : light_types)
	{
		set_global(type.name, type.value);
	}

	set_global("Y", 1);
	set_global("N", 0);

	constants_registered = true;
}

//--------------------------------------------------------------------------//
// Reading properties
//--------------------------------------------------------------------------//

// "fogprops" of a fog animation, and the fog of a scene. Sets in *mask (if
// there is one) what the script gave.
static void read_fog_properties(lua_Object table, ThornFogProperties* props, U32* mask)
{
	U32 given = 0;

	if (get_value(props->fogon, table, fog_property_names[K_FOG_ON]))
	{
		given |= 1 << K_FOG_ON;
	}

	if (get_value(props->fogtable, table, fog_property_names[K_FOG_TABLE]))
	{
		given |= 1 << K_FOG_TABLE;
	}

	const lua_Object value = get_field(table, fog_property_names[K_FOG_COLOR]);

	if (!lua_isnil(value))
	{
		props->fogcolor = get_color(value);
		given |= 1 << K_FOG_COLOR;
	}

	if (get_value(props->fogmode, table, fog_property_names[K_FOG_MODE]))
	{
		given |= 1 << K_FOG_MODE;
	}

	if (get_value(props->fogstart, table, fog_property_names[K_FOG_START]))
	{
		given |= 1 << K_FOG_START;
	}

	if (get_value(props->fogend, table, fog_property_names[K_FOG_END]))
	{
		given |= 1 << K_FOG_END;
	}

	if (get_value(props->fogdensity, table, fog_property_names[K_FOG_DENSITY]))
	{
		given |= 1 << K_FOG_DENSITY;
	}

	if (mask)
	{
		*mask = given;
	}
}

// One of the colours of a Direct3D light: { r, g, b }, 0 - 1. Says whether it
// was there.
static bool read_light_color(lua_Object table, LightPropertyIndex property, D3DCOLORVALUE& color)
{
	const lua_Object value = get_field(table, light_property_names[property]);

	if (lua_isnil(value))
	{
		return false;
	}

	const Vector vector = get_vector(value);

	color.r = vector.x;
	color.g = vector.y;
	color.b = vector.z;
	color.a = 1.0f;

	return true;
}

// "lightprops" of a light and of a light animation. The angles of a script
// are degrees.
static void read_light_properties(lua_Object table, ThornLightProperties* props, U32* mask)
{
	D3DLIGHT8& d3d_light = props->d3d_light;
	U32 given = 0;

	if (get_value(props->on, table, light_property_names[K_LIGHT_ON]))
	{
		given |= 1 << K_LIGHT_ON;
	}

	if (get_value(props->infinite, table, light_property_names[K_LIGHT_INFINITE]))
	{
		given |= 1 << K_LIGHT_INFINITE;
	}

	lua_Object value = get_field(table, light_property_names[K_LIGHT_COLOR]);

	if (!lua_isnil(value))
	{
		props->color = get_color(value);
		given |= 1 << K_LIGHT_COLOR;
	}

	if (read_light_color(table, K_LIGHT_DIFFUSE, d3d_light.Diffuse))
	{
		given |= 1 << K_LIGHT_DIFFUSE;
	}

	if (read_light_color(table, K_LIGHT_SPECULAR, d3d_light.Specular))
	{
		given |= 1 << K_LIGHT_SPECULAR;
	}

	if (read_light_color(table, K_LIGHT_AMBIENT, d3d_light.Ambient))
	{
		given |= 1 << K_LIGHT_AMBIENT;
	}

	value = get_field(table, light_property_names[K_LIGHT_DIRECTION]);

	if (!lua_isnil(value))
	{
		props->direction = get_vector(value);
		given |= 1 << K_LIGHT_DIRECTION;
	}

	value = get_field(table, light_property_names[K_LIGHT_ATTEN]);

	if (!lua_isnil(value))
	{
		const Vector atten = get_vector(value);

		d3d_light.Attenuation0 = atten.x;
		d3d_light.Attenuation1 = atten.y;
		d3d_light.Attenuation2 = atten.z;
		given |= 1 << K_LIGHT_ATTEN;
	}

	if (get_value(d3d_light.Type, table, light_property_names[K_LIGHT_TYPE]))
	{
		given |= 1 << K_LIGHT_TYPE;
	}

	if (get_value(props->range, table, light_property_names[K_LIGHT_RANGE]))
	{
		d3d_light.Range = props->range;
		given |= 1 << K_LIGHT_RANGE;
	}

	if (get_value(props->cutoff, table, light_property_names[K_LIGHT_CUTOFF]))
	{
		d3d_light.Phi = props->cutoff * MUL_DEG_TO_RAD;
		given |= 1 << K_LIGHT_CUTOFF;
	}

	if (get_value(d3d_light.Theta, table, light_property_names[K_LIGHT_THETA]))
	{
		d3d_light.Theta *= MUL_DEG_TO_RAD;
		given |= 1 << K_LIGHT_THETA;
	}

	if (mask)
	{
		*mask = given;
	}
}

// A script may still describe a light the old way ("color", "infinite",
// "cutoff"); this turns what it said into the properties of the Direct3D
// light.
static void convert_light_properties(ThornLightPropertyAnimEvent* event)
{
	D3DLIGHT8& d3d_light = event->target_props.d3d_light;

	if (event->property_mask & (1 << K_LIGHT_COLOR))
	{
		// The colours of a script are 0 - 255, the ones of Direct3D 0 - 1.
		d3d_light.Diffuse.r = event->target_props.color.r * (1.0f / 255.0f);
		d3d_light.Diffuse.g = event->target_props.color.g * (1.0f / 255.0f);
		d3d_light.Diffuse.b = event->target_props.color.b * (1.0f / 255.0f);
		d3d_light.Diffuse.a = 1.0f;

		event->property_mask |= 1 << K_LIGHT_DIFFUSE;
	}

	if (event->property_mask & (1 << K_LIGHT_INFINITE))
	{
		d3d_light.Type = event->target_props.infinite ? D3DLIGHT_DIRECTIONAL : D3DLIGHT_SPOT;

		event->property_mask &= ~(1 << K_LIGHT_INFINITE);
		event->property_mask |= 1 << K_LIGHT_TYPE;
	}

	if (event->property_mask & (1 << K_LIGHT_CUTOFF))
	{
		if (d3d_light.Phi < 0)
		{
			d3d_light.Type = D3DLIGHT_POINT;
			d3d_light.Phi = 0;
			d3d_light.Theta = 0;

			event->property_mask |= 1 << K_LIGHT_TYPE;
		}
	}
}

// "reverbprops" of a reverb animation.
static void read_reverb_properties(lua_Object table, ThornReverbProperties* props, U32* mask)
{
	U32 given = 0;

	if (get_value(props->env, table, reverb_property_names[K_REVERB_ENV]))
	{
		given |= 1 << K_REVERB_ENV;
	}

	if (get_value(props->vol, table, reverb_property_names[K_REVERB_VOL]))
	{
		given |= 1 << K_REVERB_VOL;
	}

	if (get_value(props->decay, table, reverb_property_names[K_REVERB_DECAY]))
	{
		given |= 1 << K_REVERB_DECAY;
	}

	if (get_value(props->damping, table, reverb_property_names[K_REVERB_DAMPING]))
	{
		given |= 1 << K_REVERB_DAMPING;
	}

	if (mask)
	{
		*mask = given;
	}
}

// "audioprops" of a sound and of an audio animation. Returns what the script
// gave, as a property mask.
static U32 read_audio_properties(lua_Object table, ThornAudioProperties* props)
{
	U32 given = 0;

	if (get_value(props->attenuation, table, audio_property_names[K_AUDIO_ATTENUATION]))
	{
		given |= 1 << K_AUDIO_ATTENUATION;
	}

	if (get_value(props->pan, table, audio_property_names[K_AUDIO_PAN]))
	{
		given |= 1 << K_AUDIO_PAN;
	}

	if (get_value(props->dmin, table, audio_property_names[K_AUDIO_DMIN]))
	{
		given |= 1 << K_AUDIO_DMIN;
	}

	if (get_value(props->dmax, table, audio_property_names[K_AUDIO_DMAX]))
	{
		given |= 1 << K_AUDIO_DMAX;
	}

	if (get_value(props->ain, table, audio_property_names[K_AUDIO_AIN]))
	{
		given |= 1 << K_AUDIO_AIN;
	}

	if (get_value(props->aout, table, audio_property_names[K_AUDIO_AOUT]))
	{
		given |= 1 << K_AUDIO_AOUT;
	}

	if (get_value(props->atout, table, audio_property_names[K_AUDIO_ATOUT]))
	{
		given |= 1 << K_AUDIO_ATOUT;
	}

	if (get_value(props->rmix, table, audio_property_names[K_AUDIO_RMIX]))
	{
		given |= 1 << K_AUDIO_RMIX;
	}

	return given;
}

// "param_curve" of an event: { CLSID = "...", points = { { time, value, in,
// out }, ... } }. Creates the curve component and gives it the keys.
static GENRESULT read_param_curve(ThornEvent* event, lua_Object table)
{
	const lua_Object clsid = get_field(table, "CLSID");
	const lua_Object points = get_field(table, "points");

	if (!lua_isnil(clsid) && !lua_isnil(points))
	{
		const char* name = lua_getstring(clsid);

		if (name == NULL)
		{
			return GR_GENERIC;
		}

		COMPTR<IDAComponent> component;
		AGGDESC desc(name);

		if (DACOM_Acquire()->CreateInstance(&desc, component) == GR_OK)
		{
			if (component->QueryInterface(IID_IParamCurve, (void**)&event->param_curve) == GR_OK)
			{
				U32 i = 1;
				lua_Object point = get_field(points, i);

				while (!lua_isnil(point))
				{
					const lua_Object time = get_field(point, 1);
					const lua_Object value = get_field(point, 2);
					const SINGLE in_tangent = get_number<SINGLE>(get_field(point, 3));
					const SINGLE out_tangent = get_number<SINGLE>(get_field(point, 4));

					if (!lua_isnil(time))
					{
						event->param_curve->add_key(get_number<SINGLE>(time), get_number<SINGLE>(value), in_tangent, out_tangent);
					}

					i++;
					point = get_field(points, i);
				}

				return GR_OK;
			}

			GENERAL_WARNING(TEMPSTR("THORN: Unable to query IParamCurve interface for %s.\n", name));
		}

		GENERAL_WARNING(TEMPSTR("THORN: Unable to create param curve %s.\n", name));
	}

	return GR_GENERIC;
}

// The properties of a START_IK event.
static void read_ik_properties(ThornIKEvent* event, lua_Object table)
{
	lua_Object value = get_field(table, "end_effector");

	if (!lua_isnil(value))
	{
		event->end_effector = lua_getstring(value);
	}

	value = get_field(table, "target_part");

	if (!lua_isnil(value))
	{
		event->target_part = lua_getstring(value);
	}

	get_value(event->target_type, table, "target_type");
	get_value(event->ik_id, table, "ik_id");
	get_value(event->count_to_root, table, "count_to_root");
	get_value(event->damping_factor, table, "damping");
	event->up = get_axis(table, "up", event->up);
	event->front = get_axis(table, "front", event->front);
	get_value(event->point_at, table, "point_at");
	get_value(event->move_to, table, "move_to");
	get_value(event->transition_duration, table, "transition_duration");
}

//--------------------------------------------------------------------------//
// Reading events
//--------------------------------------------------------------------------//

// The entity an event names in its list of entities; K_ENTITY_INVALID_INDEX
// if no entity of that name has been read. 'found' says whether there was a
// name at all.
static S32 find_named_entity(lua_Object entities, U32 index, bool& named)
{
	const lua_Object name = get_field(entities, index);

	named = !lua_isnil(name);

	if (named)
	{
		const char* string = lua_getstring(name);

		if (string)
		{
			const auto it = entity_index.find(string);

			if (it != entity_index.end())
			{
				return it->second;
			}
		}
	}

	return K_ENTITY_INVALID_INDEX;
}

// Fills in what an event of a type has behind ThornEvent from the properties
// of the script. 'entity1' is the first entity of the event, if it has one.
// Returns whether the event is to be added to the engine.
static bool read_event_properties(U32 type, ThornEvent* data, lua_Object props, const ThornEntity* entity1)
{
	const bool has_props = lua_istable(props) != 0;

	switch (type)
	{
	case K_EVENT_START_IK:
		if (has_props)
		{
			read_ik_properties(static_cast<ThornIKEvent*>(data), props);
		}
		break;

	case K_EVENT_START_MOTION:
		if (has_props)
		{
			ThornMotionEvent* motion = static_cast<ThornMotionEvent*>(data);

			lua_Object value = get_field(props, "animation");
			motion->script_name = lua_isstring(value) ? lua_getstring(value) : NULL;

			value = get_field(props, "locked_bone");
			motion->locked_bone = lua_isstring(value) ? lua_getstring(value) : NULL;

			get_value(motion->start_time, props, "start_time");
			get_value(motion->transition_duration, props, "trans_time");
			get_value(motion->time_scale, props, "time_scale");
			get_value(motion->weight, props, "weight");

			value = get_field(props, "loop");

			if (!lua_isnil(value) && lua_getnumber(value) > 0)
			{
				motion->thorn_flags |= THORN_LOOP_MOTION;
			}

			if (entity1 && entity1->m_entityType == K_ENTITY_COMPOUND)
			{
				get_value(motion->translation_scale, props, "trans_scale");
			}
			else
			{
				get_value(motion->heading, props, "heading");
			}
		}
		break;

	case K_EVENT_START_SOUND:
		{
			ThornSoundEvent* sound = static_cast<ThornSoundEvent*>(data);

			sound->start_time = 0;
			get_value(sound->start_time, props, "start_time");
		}
		break;

	case K_EVENT_USER_EVENT:
		{
			ThornUserEvent* user = static_cast<ThornUserEvent*>(data);

			user->unknown2C = 0;

			const lua_Object value = get_field(props, "user_event_string");

			if (!lua_isnil(value) && user_event_strings)
			{
				// the string goes by the id of the event, so the event has to
				// be added first
				S32 id;

				engine->add_event(*user, id);
				user->event_id = id;

				user_event_strings->set_user_event_string(*user, lua_getstring(value));
			}
		}
		return false;

	case K_EVENT_SUBTITLE:
		{
			ThornSubtitleEvent* subtitle = static_cast<ThornSubtitleEvent*>(data);

			subtitle->strid = 0;
			get_value(subtitle->strid, props, "strid");
		}
		break;

	case K_EVENT_START_PATH_ANIMATION:
		if (has_props)
		{
			ThornPathAnimEvent* path = static_cast<ThornPathAnimEvent*>(data);

			get_value(path->start_percent, props, "start_percent");
			get_value(path->start_percent, props, "percent1");
			get_value(path->stop_percent, props, "stop_percent");
			get_value(path->stop_percent, props, "percent2");
			path->up = get_axis(props, "up", path->up);
			path->front = get_axis(props, "front", path->front);

			const lua_Object value = get_field(props, "offset");

			if (!lua_isnil(value))
			{
				path->offset = get_vector(value);
			}
		}
		break;

	case K_EVENT_ATTACH_ENTITY:
		if (has_props)
		{
			ThornAttachEntityEvent* attach = static_cast<ThornAttachEntityEvent*>(data);

			lua_Object value = get_field(props, "offset");

			if (!lua_isnil(value))
			{
				attach->offset = get_vector(value);
			}

			value = get_field(props, "target_part");

			if (!lua_isnil(value))
			{
				attach->target_part = lua_getstring(value);
			}

			get_value(attach->target_type, props, "target_type");
			attach->up = get_axis(props, "up", attach->up);
			attach->front = get_axis(props, "front", attach->front);
		}
		break;

	case K_EVENT_CONNECT_HARDPOINTS:
		if (has_props)
		{
			ThornConnectHardpointsEvent* connect = static_cast<ThornConnectHardpointsEvent*>(data);

			lua_Object value = get_field(props, "hardpoint");

			if (!lua_isnil(value))
			{
				connect->hardpoint = lua_getstring(value);
			}

			value = get_field(props, "parent_hardpoint");

			if (!lua_isnil(value))
			{
				connect->parent_hardpoint = lua_getstring(value);
			}
		}
		break;

	case K_EVENT_START_LIGHT_PROP_ANIM:
		{
			ThornLightPropertyAnimEvent* light = static_cast<ThornLightPropertyAnimEvent*>(data);

			const lua_Object value = get_field(props, "lightprops");

			if (lua_istable(value))
			{
				read_light_properties(value, &light->target_props, &light->property_mask);
				convert_light_properties(light);
			}
		}
		break;

	case K_EVENT_START_CAMERA_PROP_ANIM:
		{
			ThornCameraPropertyAnimEvent* camera = static_cast<ThornCameraPropertyAnimEvent*>(data);

			const lua_Object camera_props = get_field(props, "cameraprops");

			if (lua_istable(camera_props))
			{
				if (get_value(camera->target_props.h_fov, camera_props, camera_property_names[K_CAMERA_HFOV]))
				{
					camera->property_mask |= 1 << K_CAMERA_HFOV;
				}

				if (get_value(camera->target_props.near_plane, camera_props, camera_property_names[K_CAMERA_NEAR]))
				{
					camera->property_mask |= 1 << K_CAMERA_NEAR;
				}

				if (get_value(camera->target_props.far_plane, camera_props, camera_property_names[K_CAMERA_FAR]))
				{
					camera->property_mask |= 1 << K_CAMERA_FAR;
				}

				if (get_value(camera->target_props.hvaspect, camera_props, camera_property_names[K_CAMERA_ASPECT]))
				{
					camera->property_mask |= 1 << K_CAMERA_ASPECT;
				}
			}
		}
		break;

	case K_EVENT_START_SPATIAL_PROP_ANIM:
		{
			ThornSpatialPropertyAnimEvent* spatial = static_cast<ThornSpatialPropertyAnimEvent*>(data);

			const lua_Object spatial_props = get_field(props, "spatialprops");

			if (!lua_isnil(spatial_props))
			{
				lua_Object value = get_field(spatial_props, spatial_property_names[K_SPATIAL_AXIS_ROTATION]);

				if (!lua_isnil(value) && lua_istable(value))
				{
					spatial->property_mask |= 1 << K_SPATIAL_AXIS_ROTATION;
					spatial->axisrot_angle = get_number<SINGLE>(get_field(value, 1));
					spatial->axisrot_axis = get_number<Axis>(get_field(value, 2));
				}

				value = get_field(spatial_props, "pos");

				if (!lua_isnil(value))
				{
					spatial->property_mask |= 1 << K_SPATIAL_POSITION;
					spatial->target_props.xform.translation = get_vector(value);
				}

				value = get_field(spatial_props, "q_orient");

				if (!lua_isnil(value))
				{
					spatial->property_mask |= 1 << K_SPATIAL_ORIENTATION;
					spatial->target_props.orientation = get_quaternion(value);
					spatial->thorn_flags |= THORN_QUATERNION_ORIENTATION;
				}
				else
				{
					value = get_field(spatial_props, "orient");

					if (!lua_isnil(value))
					{
						spatial->property_mask |= 1 << K_SPATIAL_ORIENTATION;
						get_orientation(spatial->target_props.xform, value);
					}
				}
			}

			const char* target_part = get_string(props, "target_part");

			if (target_part)
			{
				spatial->target_part = target_part;
			}

			get_value(spatial->target_type, props, "target_type");
		}
		break;

	case K_EVENT_START_SUB_SCENE:
		{
			ThornSubSceneEvent* sub_scene = static_cast<ThornSubSceneEvent*>(data);

			sub_scene->start_time = 0;
			get_value(sub_scene->start_time, props, "start_time");
		}
		break;

	case K_EVENT_START_PSYS_PROP_ANIM:
		{
			ThornPSysPropertyAnimEvent* psys = static_cast<ThornPSysPropertyAnimEvent*>(data);

			if (get_value(psys->sparam, get_field(props, "psysprops"), "sparam"))
			{
				psys->property_mask |= 1 << 0;
			}
		}
		break;

	case K_EVENT_START_AUDIO_PROP_ANIM:
		{
			ThornAudioPropertyAnimEvent* audio = static_cast<ThornAudioPropertyAnimEvent*>(data);

			audio->property_mask |= read_audio_properties(get_field(props, "audioprops"), &audio->target_props);
		}
		break;

	case K_EVENT_START_FOG_PROP_ANIM:
		{
			ThornFogPropertyAnimEvent* fog = static_cast<ThornFogPropertyAnimEvent*>(data);

			const lua_Object value = get_field(props, "fogprops");

			if (lua_istable(value))
			{
				read_fog_properties(value, &fog->target_props, &fog->property_mask);
			}
		}
		break;

	case K_EVENT_START_REVERB_PROP_ANIM:
		{
			ThornReverbPropertyAnimEvent* reverb = static_cast<ThornReverbPropertyAnimEvent*>(data);

			const lua_Object value = get_field(props, "reverbprops");

			if (lua_istable(value))
			{
				read_reverb_properties(value, &reverb->target_props, &reverb->property_mask);
			}
		}
		break;

	case K_EVENT_START_FLR_HEIGHT_ANIM:
		{
			ThornFloorHeightAnimEvent* floor_height = static_cast<ThornFloorHeightAnimEvent*>(data);

			get_value(floor_height->floor_height, props, "floor_height");

			const char* target_part = get_string(props, "target_part");

			if (target_part)
			{
				floor_height->target_part = target_part;
			}

			get_value(floor_height->target_type, props, "target_type");
		}
		break;

	default:
		// (K_EVENT_SET_CAMERA and K_EVENT_START_PSYS have nothing of their own)
		break;
	}

	return true;
}

// lua "foreach" callback for the "events" table. An event is { time, type,
// { entity [, second entity] } [, { properties }] }; this makes the object of
// the event class for it, fills in what the script says and adds it to the
// engine.
static void read_event(void)
{
	lua_beginblock();

	const lua_Object table = lua_getparam(2);

	if (lua_istable(table))
	{
		U32 type = get_number<U32>(get_field(table, 2));

		ThornEvent event;

		event.event_time = to_value<U32>(lua_getnumber(get_field(table, 1)) * 1000.0);
		event.event_type = K_EVENT_UNDEFINED;
		event.event_id = K_EVENT_INVALID_INDEX;
		event.entity_index1 = K_ENTITY_INVALID_INDEX;
		event.entity_index2 = K_ENTITY_INVALID_INDEX;
		event.duration = 0;
		event.event_flags = 0;
		event.thorn_flags = 0;
		event.user_info = 0;
		event.param_curve = NULL;
		event.pcurve_period = -1;

		const lua_Object entities = get_field(table, 3);

		if (type != K_EVENT_UNDEFINED && lua_istable(entities))
		{
			const ThornEntity* entity1 = NULL;
			const ThornEntity* entity2 = NULL;
			bool named;

			event.entity_index1 = find_named_entity(entities, 1, named);

			if (event.entity_index1 != K_ENTITY_INVALID_INDEX)
			{
				entity1 = engine->get_entity_data(event.entity_index1);
			}

			event.entity_index2 = find_named_entity(entities, 2, named);

			if (event.entity_index2 != K_ENTITY_INVALID_INDEX)
			{
				entity2 = engine->get_entity_data(event.entity_index2);
			}
			else if (named)
			{
				// As shipped: the event is made all the same.
				GENERAL_WARNING(TEMPSTR("THORN: Failed to create event of type %d(%s).  Secondary entity not found.\n", type, event_type_name(type)));
			}

			const lua_Object props = get_field(table, 4);

			if (lua_istable(props))
			{
				lua_Object value = get_field(props, "duration");

				if (lua_isnil(value))
				{
					event.thorn_flags |= THORN_USE_SCRIPT_DURATION;
				}
				else
				{
					event.duration = to_value<S32>(lua_getnumber(value) * 1000.0);
				}

				// As shipped: "flags" replace the flag of an event without duration.
				get_value(event.thorn_flags, props, "flags");
				get_value(event.event_flags, props, "event_flags");

				value = get_field(props, "param_curve");

				if (!lua_isnil(value) && lua_istable(value))
				{
					read_param_curve(&event, value);
				}

				get_value(event.pcurve_period, props, "pcurve_period");
			}

			// A path animation along something that is no path is an
			// attachment, and "START" is the old name of both START_SOUND and
			// START_MOTION.
			if (type == K_EVENT_START_PATH_ANIMATION)
			{
				if (entity2 && entity2->m_entityType > K_ENTITY_UNKNOWN && entity2->m_entityType <= K_ENTITY_HARDPOINT)
				{
					type = K_EVENT_ATTACH_ENTITY;
				}
			}
			else
			{
				if (type == K_OLD_EVENT_START)
				{
					type = (entity1 && entity1->m_entityType == K_ENTITY_SOUND) ? K_EVENT_START_SOUND : K_EVENT_START_MOTION;
				}

				if (type == K_EVENT_START_SOUND)
				{
					// "SPATIAL" and "STREAM" are properties of the sound, not of the event
					if ((event.thorn_flags & THORN_3D_SOUND) && entity1)
					{
						ThornSoundEntity sound = ThornSoundEntity();

						if (entity1->m_entityType == K_ENTITY_SOUND)
						{
							sound = *static_cast<const ThornSoundEntity*>(entity1);
						}
						else
						{
							static_cast<ThornEntity&>(sound) = *entity1;
						}

						sound.m_thornFlags |= THORN_3D_SOUND;
						engine->set_entity_data(event.entity_index1, sound);
					}

					event.thorn_flags &= ~(THORN_3D_SOUND | THORN_STREAM_SOUND);
				}
			}

			// (an IK event never starts with the script)
			if (type == K_EVENT_START_IK && event.event_time == 0)
			{
				event.event_time = 1;
			}

			// The object of the event class has the defaults of its type; the
			// engine makes its own from it.
			ScriptEvent* object = create_script_event((ThornEventType)type, event);

			if (object)
			{
				ThornEvent* data = object->get_data();

				if (read_event_properties(type, data, props, entity1))
				{
					S32 id;

					engine->add_event(*data, id);
				}

				delete object;
			}
		}

		if (event.param_curve)
		{
			event.param_curve->Release();
		}
	}

	lua_endblock();
}

//--------------------------------------------------------------------------//
// Reading entities
//--------------------------------------------------------------------------//

// lua "foreach" callback for the "userprops" table of an entity: every string
// in it becomes a user string of the entity.
static void read_user_property(void)
{
	if (current_entity != K_ENTITY_INVALID_INDEX)
	{
		const lua_Object name = lua_getparam(1);
		const lua_Object value = lua_getparam(2);

		if (!lua_isnil(value) && !lua_isnil(name) && lua_isstring(value))
		{
			engine->set_entity_user_string(current_entity, lua_getstring(name), lua_getstring(value));
		}
	}
}

// Finishes an entity whose struct has been filled in as far as it depends on
// the type: gives it what all entities have and adds it to the engine.
static void add_entity(ThornEntity& entity, const ThornEntity& common, lua_Object table)
{
	entity.m_entityType = common.m_entityType;
	entity.m_thornFlags = common.m_thornFlags;
	entity.m_position = common.m_position;
	entity.m_orientation = common.m_orientation;
	entity.m_label = common.m_label;
	entity.m_templateName = common.m_templateName;
	entity.m_lightGroup = common.m_lightGroup;
	entity.m_sortGroup = common.m_sortGroup;
	entity.m_userFlag = common.m_userFlag;

	lua_Object value = get_field(table, "spatialprops");

	if (!lua_isnil(value))
	{
		const lua_Object pos = get_field(value, "pos");

		if (!lua_isnil(pos))
		{
			entity.m_position = get_vector(pos);
		}

		const lua_Object orient = get_field(value, "orient");

		if (!lua_isnil(orient))
		{
			get_orientation(entity.m_orientation, orient);
		}
	}

	engine->add_entity(entity, current_entity);

	// the events refer to the entity by this name
	if (entity.m_label)
	{
		entity_index[entity.m_label] = current_entity;
	}

	value = get_field(table, "userprops");

	if (lua_istable(value))
	{
		for_each(value, read_user_property);
	}

	current_entity = K_ENTITY_INVALID_INDEX;
}

// "pathprops" of a motion path: makes the path component and gives it its
// data. 'path' keeps the component until the entity has been added.
static void read_path_properties(lua_Object props, MotionPathProps& path_props, COMPTR<IPersistString>& path)
{
	ICOManager* DACOM = DACOM_Acquire();
	COMPTR<IDAComponent> component;

	const lua_Object type = get_field(props, "path_type");

	if (!lua_isnil(type))
	{
		// a component of another kind: it gets its "path_data" as a string
		path_props.path_type = lua_getstring(type);

		AGGDESC desc(path_props.path_type);

		if (DACOM->CreateInstance(&desc, component) == GR_OK)
		{
			component->QueryInterface(IID_IPersistString, path);
		}

		path_props.path = path;

		if (path_props.path)
		{
			const char* data = get_string(props, "path_data");

			if (data)
			{
				path_props.path->from_string(data);
			}
		}
	}
	else
	{
		// a Catmull-Rom spline through the "control_pts"
		path_props.path_type = CLSID_CRSplinePath;

		AGGDESC desc(CLSID_CRSplinePath);

		if (DACOM->CreateInstance(&desc, component) == GR_OK)
		{
			component->QueryInterface(IID_IPersistString, path);
			path_props.path = path;

			const lua_Object points = get_field(props, "control_pts");

			if (!lua_isnil(points))
			{
				std::vector<Vector> control_points;

				for (U32 i = 1; !lua_isnil(get_field(points, i)); i++)
				{
					control_points.push_back(get_vector(get_field(points, i)));
				}

				COMPTR<ICRSpline> spline;

				component->QueryInterface(IID_ICRSpline, spline);

				if (spline)
				{
					spline->set_control_points(control_points.data(), (U32)control_points.size());
				}
			}
		}
	}
}

// lua "foreach" callback for the "entities" table. An entity is { type = ...,
// flags = ..., entity_name = ..., template_name = ..., ...props = { ... } };
// this fills in the struct of the entity type and adds it to the engine.
static void read_entity(void)
{
	lua_beginblock();

	const lua_Object key = lua_getparam(1);
	const lua_Object table = lua_getparam(2);

	lua_Object value = get_field(table, "type");

	if (lua_istable(table) && !lua_isnil(value))
	{
		ThornEntity data = ThornEntity();

		data.m_position.zero();
		data.m_orientation.set_identity();
		data.m_entityType = get_number<ThornEntityType>(value);
		data.m_thornFlags = get_number<U32>(get_field(table, "flags"));

		// without a name of its own an entity goes by its key in the table
		value = get_field(table, "entity_name");
		data.m_label = lua_getstring(lua_isstring(value) ? value : key);

		value = get_field(table, "template_name");

		if (lua_isstring(value))
		{
			const char* name = lua_getstring(value);

			data.m_templateName = (strcmp(name, "NULL") == 0) ? "" : name;
		}

		get_value(data.m_lightGroup, table, "lt_grp");
		get_value(data.m_sortGroup, table, "srt_grp");
		get_value(data.m_userFlag, table, "usr_flg");

		switch (data.m_entityType)
		{
		case K_ENTITY_PSYS:
			{
				if (!data.m_templateName)
				{
					data.m_templateName = data.m_label;
				}

				ThornPSysEntity psys = ThornPSysEntity();

				get_value(psys.sparam, get_field(table, "psysprops"), "sparam");

				add_entity(psys, data, table);
			}
			break;

		case K_ENTITY_COMPOUND:
		case K_ENTITY_DEFORMABLE:
			{
				if (!data.m_templateName)
				{
					data.m_templateName = data.m_label;
				}

				ThornCompoundEntity compound = ThornCompoundEntity();

				get_value(compound.floor_height, get_field(table, "compoundprops"), "floor_height");

				add_entity(compound, data, table);
			}
			break;

		case K_ENTITY_MARKER:
		case K_ENTITY_HARDPOINT:
			{
				ThornEntity marker = ThornEntity();

				add_entity(marker, data, table);
			}
			break;

		case K_ENTITY_SOUND:
			{
				value = get_field(table, "audioprops");

				if (!data.m_templateName && lua_istable(value))
				{
					data.m_templateName = get_string(value, "archetype");
				}

				ThornSoundEntity sound = ThornSoundEntity();

				sound.props.dmin = 1.0f;
				sound.props.dmax = 1.0e9f;
				sound.props.ain = 360;
				sound.props.aout = 360;

				read_audio_properties(value, &sound.props);

				add_entity(sound, data, table);
			}
			break;

		case K_ENTITY_CAMERA:
		case K_ENTITY_MONITOR:
			{
				ThornCameraEntity camera = ThornCameraEntity();

				camera.props.h_fov = 60;
				camera.props.near_plane = 0.1f;
				camera.props.far_plane = 100000;
				camera.props.hvaspect = 4.0f / 3.0f;

				value = get_field(table, "cameraprops");

				get_value(camera.props.h_fov, value, "fovh");
				get_value(camera.props.hvaspect, value, "hvaspect");
				get_value(camera.props.near_plane, value, "nearplane");
				get_value(camera.props.far_plane, value, "farplane");

				add_entity(camera, data, table);
			}
			break;

		case K_ENTITY_LIGHT:
			{
				ThornLightEntity light = ThornLightEntity();

				init_light_entity(&light);

				value = get_field(table, "lightprops");

				if (lua_istable(value))
				{
					U32 given;

					read_light_properties(value, &light.props, &given);

					// without a "type" the light is what "infinite" and "cutoff" make it
					if (!(given & (1 << K_LIGHT_TYPE)))
					{
						compute_d3d_light(&light.props, &light.props.d3d_light);
					}
				}

				add_entity(light, data, table);
			}
			break;

		case K_ENTITY_SCENE:
		case K_ENTITY_SUB_SCENE:
			{
				ThornSceneEntity scene = ThornSceneEntity();

				scene.props.duration = script_duration;

				SINGLE start_time = 0;

				get_value(start_time, table, "start_time");
				scene.props.start_time = to_value<U32>(start_time * 1000.0f);

				value = get_field(table, "ambient");

				if (!lua_isnil(value))
				{
					scene.props.ambient = get_color(value);
				}

				scene.props.up = get_axis(table, "up", K_AXIS_UNDEFINED);
				scene.props.front = get_axis(table, "front", K_AXIS_UNDEFINED);

				read_fog_properties(table, &scene.props.fog, NULL);

				add_entity(scene, data, table);
			}
			break;

		case K_ENTITY_MOTION_PATH:
			{
				ThornMotionPathEntity motion_path = ThornMotionPathEntity();
				COMPTR<IPersistString> path;

				value = get_field(table, "pathprops");

				if (lua_istable(value))
				{
					read_path_properties(value, motion_path.props, path);
				}

				add_entity(motion_path, data, table);
			}
			break;

		default:
			break;
		}
	}

	lua_endblock();
}

//--------------------------------------------------------------------------//
// LuaScriptParser
//--------------------------------------------------------------------------//

LuaScriptParser::LuaScriptParser(void)
{
	old_state = lua_setstate(thorn_state);

	register_constants();
}

LuaScriptParser::~LuaScriptParser(void)
{
	lua_setstate(old_state);
}

// lua "foreach" callback: counts the entries of a table that are tables themselves.
static void count_tables(void)
{
	if (lua_istable(lua_getparam(2)))
	{
		table_count++;
	}
}

// Runs the script and counts the entities and events it defines; the data
// itself is fetched later, entity by entity.
GENRESULT LuaScriptParser::read(IFileSystem* file)
{
	if (file == NULL)
	{
		return GR_OK;
	}

	COMPTR<IFileSystem> script = file;
	const U32 size = script->GetFileSize();

	if (size < 1 || size == INVALID_FILE_SIZE)
	{
		GENERAL_ERROR("LUA unable to read file \n");
		return GR_GENERIC;
	}

	std::vector<char> buffer(size + 1);
	DWORD bytes_read = 0;

	script->ReadFile(0, buffer.data(), size, &bytes_read, 0);

	if (size != bytes_read)
	{
		GENERAL_ERROR("LUA unable to read file \n");
		return GR_GENERIC;
	}

	char name[80];

	name[0] = 0;
	script->GetFileName(name, sizeof(name));
	name[sizeof(name) - 1] = 0;

	if (lua_dobuffer(buffer.data(), size, name))
	{
		GENERAL_ERROR("LUA unable to parse file \n");
		return GR_GENERIC;
	}

	GENRESULT result = GR_GENERIC;

	lua_beginblock();

	const lua_Object entities = get_global("entities");

	if (lua_istable(entities))
	{
		table_count = 0;
		for_each(entities, count_tables);
		entity_count = table_count;

		table_count = 0;

		const lua_Object events = get_global("events");

		if (lua_istable(events))
		{
			for_each(events, count_tables);
		}

		event_count = table_count;

		duration = to_value<U32>(lua_getnumber(get_global("duration")) * 1000.0);
		script_duration = duration;

		result = GR_OK;
	}

	lua_endblock();

	return result;
}

// Hands the entities and then the events of the script to the engine.
GENRESULT LuaScriptParser::parse(IFileSystem* file, IScriptEngine* _engine, IUserEventStrings* strings)
{
	if (!entity_count && !duration && read(file) < GR_OK)
	{
		return GR_GENERIC;
	}

	engine = _engine;
	user_event_strings = strings;
	current_entity = K_ENTITY_INVALID_INDEX;

	lua_beginblock();

	if (entity_count)
	{
		for_each(get_global("entities"), read_entity);
	}

	if (event_count)
	{
		for_each(get_global("events"), read_event);
	}

	lua_endblock();

	return GR_OK;
}

//--------------------------------------------------------------------------//
// The script writer
//--------------------------------------------------------------------------//

// The text that is being written: collected in a buffer that goes to the file
// whenever it is full.
class ScriptText
{
public:

	explicit ScriptText(IFileSystem* _file) : file(_file)
	{
	}

	// Writes what is in the buffer.
	void flush(void)
	{
		if (!buffer.empty())
		{
			DWORD written = 0;

			file->WriteFile(0, buffer.data(), (DWORD)buffer.size(), &written, 0);
			buffer.clear();
		}
	}

	void print(const char* format, ...)
	{
		va_list args;

		va_start(args, format);
		const int length = vsnprintf(NULL, 0, format, args);
		va_end(args);

		if (length <= 0)
		{
			return;
		}

		std::string text(length, 0);

		va_start(args, format);
		vsnprintf(text.data(), text.size() + 1, format, args);
		va_end(args);

		if (buffer.size() + text.size() > BUFFER_SIZE)
		{
			flush();
		}

		buffer += text;
	}

	// The next name of a "flags = A + B + C" list. The names come with a
	// blank in front.
	void print_flag(const char* name, bool& any)
	{
		print(any ? " +%s" : "%s", name);

		any = true;
	}

	void print(const char* format, const Vector& vector)
	{
		print(format, vector.x, vector.y, vector.z);
	}

	void print(const char* format, const LightRGB& color)
	{
		print(format, color.r, color.g, color.b);
	}

	void print(const char* format, const D3DCOLORVALUE& color)
	{
		print(format, color.r, color.g, color.b);
	}

	// (axis by axis)
	void print(const char* format, const Matrix& matrix)
	{
		const Vector i = matrix.get_i();
		const Vector j = matrix.get_j();
		const Vector k = matrix.get_k();

		print(format, i.x, i.y, i.z, j.x, j.y, j.z, k.x, k.y, k.z);
	}

	// ", param_curve = {CLSID = "...", points = {{ time, value, in, out },...}}"
	void print(IParamCurve* curve)
	{
		const U32 count = curve->get_num_keys();

		if (count == 0)
		{
			return;
		}

		bool first = true;

		for (U32 i = 0; i < count; i++)
		{
			const S32 id = curve->get_key_id(i);
			SINGLE time, value, in_tangent, out_tangent;

			if (id != -1 && curve->get_key(id, time, value, in_tangent, out_tangent))
			{
				if (first)
				{
					print(", param_curve = {CLSID = \"%s\", points = {", curve->get_name());
					first = false;
				}

				print("{ %.6f, %.6f, %.6f, %.6f },", time, value, in_tangent, out_tangent);
			}
		}

		print("}}");
	}

private:

	static const size_t BUFFER_SIZE = 512;

	COMPTR<IFileSystem>	file;
	std::string			buffer;
};

// A string as it is written: the writer has "NULL" for one that is not there.
static const char* text_of(const char* string)
{
	return string ? string : "NULL";
}

// A string with \ CR LF BS written as the escapes Lua reads back.
static std::string escape_string(const char* string)
{
	std::string result;

	for (; *string; string++)
	{
		switch (*string)
		{
		case '\\':	result += "\\\\";	break;
		case '\r':	result += "\\r";	break;
		case '\n':	result += "\\n";	break;
		case '\b':	result += "\\b";	break;
		default:	result += *string;	break;
		}
	}

	return result;
}

// The name of an axis; its number if it is none (a scene whose script does
// not say which way is up).
static std::string axis_name(U32 axis)
{
	if (axis < sizeof(axes) / sizeof(axes[0]))
	{
		return axes[axis].name;
	}

	return std::to_string(axis);
}

// As shipped: the start time of a sub-scene is a float that the writer hands
// to "%d". What comes out is the lower half of the double it is passed as -
// 0 for every time of up to 21 significant bits.
static int float_as_int(SINGLE value)
{
	const DOUBLE wide = value;
	int low;

	memcpy(&low, &wide, sizeof(low));

	return low;
}

static void write_fog_properties(ScriptText& out, const ThornFogProperties* props, U32 mask)
{
	if (mask & (1 << K_FOG_ON))
	{
		out.print("%s = %s, ", fog_property_names[K_FOG_ON], props->fogon ? "Y" : "N");
	}

	if (mask & (1 << K_FOG_TABLE))
	{
		out.print("%s = %s, ", fog_property_names[K_FOG_TABLE], props->fogtable ? "Y" : "N");
	}

	if (mask & (1 << K_FOG_COLOR))
	{
		out.print("%s = ", fog_property_names[K_FOG_COLOR]);
		out.print("{%d, %d, %d}, ", props->fogcolor);
	}

	if (mask & (1 << K_FOG_MODE))
	{
		out.print("%s = %s, ", fog_property_names[K_FOG_MODE], name_of(fog_modes, props->fogmode));
	}

	if (mask & (1 << K_FOG_START))
	{
		out.print("%s = %.6f, ", fog_property_names[K_FOG_START], props->fogstart);
	}

	if (mask & (1 << K_FOG_END))
	{
		out.print("%s = %.6f, ", fog_property_names[K_FOG_END], props->fogend);
	}

	if (mask & (1 << K_FOG_DENSITY))
	{
		out.print("%s = %.6f, ", fog_property_names[K_FOG_DENSITY], props->fogdensity);
	}
}

#define MUL_RAD_TO_DEG (180.0f / PI)

// Every property goes between 'prefix' and 'suffix' (one per line for an
// entity, all on one line for an event). "infinite" is not written.
static void write_light_properties(const char* prefix, const char* suffix, ScriptText& out, const ThornLightProperties* props, U32 mask)
{
	const D3DLIGHT8& d3d_light = props->d3d_light;

	if (mask & (1 << K_LIGHT_ON))
	{
		out.print("%s%s = %s, %s", prefix, light_property_names[K_LIGHT_ON], props->on ? "Y" : "N", suffix);
	}

	if (mask & (1 << K_LIGHT_COLOR))
	{
		out.print("%s%s = ", prefix, light_property_names[K_LIGHT_COLOR]);
		out.print("{%d, %d, %d}, ", props->color);
		out.print("%s", suffix);
	}

	if (mask & (1 << K_LIGHT_DIFFUSE))
	{
		out.print("%s%s = ", prefix, light_property_names[K_LIGHT_DIFFUSE]);
		out.print("{ %.6f, %.6f, %.6f }, ", d3d_light.Diffuse);
		out.print("%s", suffix);
	}

	if (mask & (1 << K_LIGHT_SPECULAR))
	{
		out.print("%s%s = ", prefix, light_property_names[K_LIGHT_SPECULAR]);
		out.print("{ %.6f, %.6f, %.6f }, ", d3d_light.Specular);
		out.print("%s", suffix);
	}

	if (mask & (1 << K_LIGHT_AMBIENT))
	{
		out.print("%s%s = ", prefix, light_property_names[K_LIGHT_AMBIENT]);
		out.print("{ %.6f, %.6f, %.6f }, ", d3d_light.Ambient);
		out.print("%s", suffix);
	}

	if (mask & (1 << K_LIGHT_DIRECTION))
	{
		out.print("%s%s = ", prefix, light_property_names[K_LIGHT_DIRECTION]);
		out.print("{ %.6f, %.6f, %.6f }, ", props->direction);
		out.print("%s", suffix);
	}

	if (mask & (1 << K_LIGHT_RANGE))
	{
		out.print("%s%s = %.6f, %s", prefix, light_property_names[K_LIGHT_RANGE], d3d_light.Range, suffix);
	}

	if (mask & (1 << K_LIGHT_CUTOFF))
	{
		out.print("%s%s = %.6f, %s", prefix, light_property_names[K_LIGHT_CUTOFF], d3d_light.Phi * MUL_RAD_TO_DEG, suffix);
	}

	if (mask & (1 << K_LIGHT_TYPE))
	{
		out.print("%s%s = %s, %s", prefix, light_property_names[K_LIGHT_TYPE], name_of(light_types, d3d_light.Type), suffix);
	}

	if (mask & (1 << K_LIGHT_THETA))
	{
		out.print("%s%s = %.6f, %s", prefix, light_property_names[K_LIGHT_THETA], d3d_light.Theta * MUL_RAD_TO_DEG, suffix);
	}

	if (mask & (1 << K_LIGHT_ATTEN))
	{
		out.print("%s%s = ", prefix, light_property_names[K_LIGHT_ATTEN]);
		out.print("{ %.10f, %.10f, %.10f }, ", Vector(d3d_light.Attenuation0, d3d_light.Attenuation1, d3d_light.Attenuation2));
		out.print("%s", suffix);
	}
}

static void write_reverb_properties(ScriptText& out, const ThornReverbProperties* props, U32 mask)
{
	if (mask & (1 << K_REVERB_ENV))
	{
		out.print("%s = %d, ", reverb_property_names[K_REVERB_ENV], props->env);
	}

	if (mask & (1 << K_REVERB_VOL))
	{
		out.print("%s = %.6f, ", reverb_property_names[K_REVERB_VOL], props->vol);
	}

	if (mask & (1 << K_REVERB_DECAY))
	{
		out.print("%s = %.6f, ", reverb_property_names[K_REVERB_DECAY], props->decay);
	}

	if (mask & (1 << K_REVERB_DAMPING))
	{
		out.print("%s = %.6f, ", reverb_property_names[K_REVERB_DAMPING], props->damping);
	}
}

// ", target_type = ..."
static void write_target_type(ScriptText& out, U32 type)
{
	switch (type)
	{
	case K_TARGET_HARDPOINT:
		out.print(", target_type = HARDPOINT");
		break;

	case K_TARGET_PART:
		out.print(", target_type = PART");
		break;

	default:
		out.print(", target_type = ROOT");
		break;
	}
}

// The properties of an animation that are numbers: "name = value, name = value".
struct NamedNumber
{
	const char*	name;
	DOUBLE		value;
};

template <size_t N>
static void write_numbers(ScriptText& out, const NamedNumber (&numbers)[N], const U32 (&bits)[N], U32 mask)
{
	bool any = false;

	for (size_t i = 0; i < N; i++)
	{
		if (mask & (1 << bits[i]))
		{
			out.print(any ? ", %s = %.6f" : "%s = %.6f", numbers[i].name, numbers[i].value);
			any = true;
		}
	}
}

// ", flags = USE_SCRIPT_DURATION" / ", event_flags = ..." / the parameter
// curve: what the properties of most events end with.
static void write_script_duration_flag(ScriptText& out, const ThornEvent* event)
{
	if (event->thorn_flags & THORN_USE_SCRIPT_DURATION)
	{
		out.print(", flags = USE_SCRIPT_DURATION");
	}
}

static void write_event_flags(ScriptText& out, const ThornEvent* event)
{
	if (event->event_flags)
	{
		out.print(", event_flags = %d", event->event_flags);
	}
}

static void write_param_curve(ScriptText& out, const ThornEvent* event)
{
	if (event->param_curve)
	{
		out.print(event->param_curve);
		out.print(", pcurve_period = %d", event->pcurve_period);
	}
}

// ", flags = ..." of the events that move an entity.
static void write_motion_flags(ScriptText& out, const ThornEvent* event, bool attachment)
{
	if (event->thorn_flags & 0x0F)
	{
		bool any = false;

		out.print(", flags =");

		if (event->thorn_flags & THORN_USE_SCRIPT_DURATION)
		{
			out.print_flag(" USE_SCRIPT_DURATION", any);
		}

		if (event->thorn_flags & THORN_UPDATE_POSITION)
		{
			out.print_flag(" POSITION", any);
		}

		if (event->thorn_flags & THORN_UPDATE_ORIENTATION)
		{
			out.print_flag(" ORIENTATION", any);
		}

		if (event->thorn_flags & THORN_LOOK_AT_ENTITY)
		{
			out.print_flag(" LOOK_AT", any);
		}

		if (event->thorn_flags & THORN_ENTITY_RELATIVE)
		{
			out.print_flag(" ENTITY_RELATIVE", any);
		}

		if (attachment)
		{
			if (event->thorn_flags & THORN_ORIENTATION_RELATIVE)
			{
				out.print_flag(" ORIENTATION_RELATIVE", any);
			}

			if (event->thorn_flags & THORN_PARENT_CHILD)
			{
				out.print_flag(" PARENT_CHILD", any);
			}
		}
	}
}

static void write_entity(ScriptText& out, IScriptEngine* engine, S32 id, const ThornEntity* entity)
{
	Vector position(0, 0, 0);
	Matrix orientation;

	orientation.set_identity();
	engine->get_entity_position(id, position);
	engine->get_entity_orientation(id, orientation);

	out.print("\t\tentity_name = \"%s\",\r\n", text_of(entity->m_label));
	out.print("\t\ttype = %s,\r\n", name_of(entity_types, entity->m_entityType));
	out.print("\t\ttemplate_name = \"%s\",\r\n", entity->m_templateName ? escape_string(entity->m_templateName).c_str() : "");
	out.print("\t\tlt_grp = %d,", entity->m_lightGroup);
	out.print(" srt_grp = %d,", entity->m_sortGroup);
	out.print(" usr_flg = %d", entity->m_userFlag);

	if (entity->m_thornFlags)
	{
		bool any = false;
		U32 known = THORN_ENTITY_REFERENCE | THORN_ENTITY_HIDDEN;

		out.print(",\r\n\t\tflags =");

		if (entity->m_thornFlags & THORN_ENTITY_REFERENCE)
		{
			out.print_flag(" REFERENCE", any);
		}

		if (entity->m_thornFlags & THORN_ENTITY_HIDDEN)
		{
			out.print_flag(" HIDDEN", any);
		}

		switch (entity->m_entityType)
		{
		case K_ENTITY_SOUND:
			if (entity->m_thornFlags & THORN_3D_SOUND)
			{
				out.print_flag(" SPATIAL", any);
			}

			if (entity->m_thornFlags & THORN_LOOP_SOUND)
			{
				out.print_flag(" LOOP", any);
			}

			if (entity->m_thornFlags & THORN_STREAM_SOUND)
			{
				out.print_flag(" STREAM", any);
			}

			known |= THORN_3D_SOUND | THORN_LOOP_SOUND | THORN_STREAM_SOUND;
			break;

		case K_ENTITY_COMPOUND:
		case K_ENTITY_DEFORMABLE:
		case K_ENTITY_PSYS:
			if (entity->m_thornFlags & THORN_LIT_DYNAMIC)
			{
				out.print_flag(" LIT_DYNAMIC", any);
			}

			if (entity->m_thornFlags & THORN_LIT_AMBIENT)
			{
				out.print_flag(" LIT_AMBIENT", any);
			}

			known |= THORN_LIT_DYNAMIC | THORN_LIT_AMBIENT;
			break;

		case K_ENTITY_SCENE:
			if (entity->m_thornFlags & THORN_FOG_PROPS_REMOVED)
			{
				out.print_flag(" FOG_PROPS_REMOVED", any);
			}

			known |= THORN_FOG_PROPS_REMOVED;
			break;

		default:
			break;
		}

		if (entity->m_thornFlags & ~known)
		{
			GENERAL_NOTICE("Unknown flag value detected on entity\n");

			out.print(any ? "+ %d" : " %d", entity->m_thornFlags & ~known);
		}
	}

	switch (entity->m_entityType)
	{
	case K_ENTITY_COMPOUND:
	case K_ENTITY_DEFORMABLE:
	case K_ENTITY_CAMERA:
	case K_ENTITY_LIGHT:
	case K_ENTITY_SOUND:
	case K_ENTITY_MARKER:
	case K_ENTITY_SCENE:
	case K_ENTITY_SUB_SCENE:
	case K_ENTITY_MOTION_PATH:
	case K_ENTITY_PSYS:
		out.print(",\r\n\t\tspatialprops =\r\n\t\t{\r\n");
		out.print("\t\t\tpos = { %.6f, %.6f, %.6f },\r\n", position);
		out.print("\t\t\torient = { { %.6f, %.6f, %.6f },{ %.6f, %.6f, %.6f },{ %.6f, %.6f, %.6f } }\r\n", orientation);
		out.print("\t\t}");
		break;

	default:
		break;
	}

	switch (entity->m_entityType)
	{
	case K_ENTITY_PSYS:
		{
			const ThornPSysEntity* psys = static_cast<const ThornPSysEntity*>(entity);

			out.print(",\r\n\t\tpsysprops =\r\n\t\t{\r\n");
			out.print("\t\t\tsparam = %.6f\r\n", psys->sparam);
			out.print("\t\t}");
		}
		break;

	case K_ENTITY_DEFORMABLE:
		{
			const ThornCompoundEntity* compound = static_cast<const ThornCompoundEntity*>(entity);

			out.print(",\r\n\t\tcompoundprops =\r\n\t\t{\r\n");
			out.print("\t\t\tfloor_height = %.6f\r\n", compound->floor_height);
			out.print("\t\t}");
		}
		break;

	case K_ENTITY_CAMERA:
		{
			const ThornCameraEntity* camera = static_cast<const ThornCameraEntity*>(entity);

			out.print(",\r\n\t\tcameraprops =\r\n\t\t{\r\n");
			out.print("\t\t\tfovh = %.6f,\r\n", camera->props.h_fov);
			out.print("\t\t\thvaspect = %.6f,\r\n", camera->props.hvaspect);
			out.print("\t\t\tnearplane = %.6f,\r\n", camera->props.near_plane);
			out.print("\t\t\tfarplane = %.6f\r\n", camera->props.far_plane);
			out.print("\t\t}");
		}
		break;

	case K_ENTITY_SOUND:
		{
			const ThornAudioProperties& props = static_cast<const ThornSoundEntity*>(entity)->props;

			out.print(",\r\n\t\taudioprops =\r\n\t\t{\r\n");
			out.print("\t\t\t%s = %.6f,\r\n", audio_property_names[K_AUDIO_ATTENUATION], props.attenuation);
			out.print("\t\t\t%s = %.6f,\r\n", audio_property_names[K_AUDIO_PAN], props.pan);
			out.print("\t\t\t%s = %.6f,\r\n", audio_property_names[K_AUDIO_DMIN], props.dmin);
			out.print("\t\t\t%s = %.6f,\r\n", audio_property_names[K_AUDIO_DMAX], props.dmax);
			out.print("\t\t\t%s = %u,\r\n", audio_property_names[K_AUDIO_AIN], props.ain);
			out.print("\t\t\t%s = %u,\r\n", audio_property_names[K_AUDIO_AOUT], props.aout);
			out.print("\t\t\t%s = %.6f,\r\n", audio_property_names[K_AUDIO_ATOUT], props.atout);
			out.print("\t\t\t%s = %.6f,\r\n", audio_property_names[K_AUDIO_RMIX], props.rmix);
			out.print("\t\t}");
		}
		break;

	case K_ENTITY_SCENE:
	case K_ENTITY_SUB_SCENE:
		{
			const SceneEntityProperties& props = static_cast<const ThornSceneEntity*>(entity)->props;

			out.print(",\r\n\t\tup = %s", axis_name(props.up).c_str());
			out.print(",\r\n\t\tfront = %s", axis_name(props.front).c_str());
			out.print(",\r\n\t\tambient = {%d,%d,%d}", props.ambient);
		}
		break;

	case K_ENTITY_LIGHT:
		{
			const ThornLightEntity* light = static_cast<const ThornLightEntity*>(entity);

			out.print(",\r\n\t\tlightprops =\r\n\t\t{\r\n");
			write_light_properties("\t\t\t", "\r\n", out, &light->props, 0xFFFFFFFF);
			out.print("\t\t}");
		}
		break;

	case K_ENTITY_MOTION_PATH:
		{
			const MotionPathProps& props = static_cast<const ThornMotionPathEntity*>(entity)->props;

			out.print(",\r\n\t\tpathprops =\r\n\t\t{\r\n");
			out.print("\r\n\t\t\tpath_type = \"%s\"", text_of(props.path_type));

			if (props.path)
			{
				const U32 size = props.path->get_string_size();

				if (size)
				{
					std::vector<char> data(size + 1);

					props.path->to_string(data.data(), size);
					out.print(",\r\n\t\t\tpath_data = \"%s\"\r\n", data.data());
				}
			}

			out.print("\t\t}");
		}
		break;

	default:
		break;
	}

	// (the engine has no user values any more, only user strings)
	const U32 string_count = engine->get_entity_user_string_count(id);
	const U32 value_count = engine->get_entity_user_value_count(id);

	if (value_count || string_count)
	{
		out.print(",\r\n\t\tuserprops =\r\n\t\t{\r\n");

		for (U32 j = 0; j < string_count; j++)
		{
			const char* string = NULL;
			const char* name = engine->get_entity_user_string_name(id, j);

			if (name && engine->get_entity_user_string(id, name, string) == GR_OK)
			{
				out.print("\t\t\t%s = \"%s\",\r\n", name, text_of(string));
			}
		}

		for (U32 j = 0; j < value_count; j++)
		{
			SINGLE value = 0;
			const char* name = engine->get_entity_user_value_name(id, j);

			if (name && engine->get_entity_user_value(id, name, value) == GR_OK)
			{
				out.print("\t\t\t%s = \"%0.5f\",\r\n", name, value);
			}
		}

		out.print("\t\t}");
	}
}

// The properties of an event: ", { ... }".
static void write_event_properties(ScriptText& out, const ThornEvent* event, const ThornEntity* entity1, IUserEventStrings* strings)
{
	const SINGLE duration = (SINGLE)(event->duration * 0.001);

	switch (event->event_type)
	{
	case K_EVENT_START_MOTION:
		{
			const ThornMotionEvent* motion = static_cast<const ThornMotionEvent*>(event);

			// As shipped: without an animation the properties have no opening brace.
			if (motion->script_name)
			{
				out.print(", {animation = \"%s\"", motion->script_name);
			}

			if (motion->locked_bone)
			{
				out.print(", locked_bone = \"%s\"", motion->locked_bone);
			}

			out.print(", duration = %.3f", duration);

			if (motion->start_time != 0)
			{
				out.print(", start_time = %.3f", motion->start_time);
			}

			if (motion->transition_duration != 0)
			{
				out.print(", trans_time = %.3f", motion->transition_duration);
			}

			if (motion->time_scale != 0)
			{
				out.print(", time_scale = %.6f", motion->time_scale);
			}

			if (motion->weight != 0)
			{
				out.print(", weight = %.6f", motion->weight);
			}

			if (entity1 && entity1->m_entityType == K_ENTITY_DEFORMABLE)
			{
				out.print(", heading = %.6f", motion->heading);
			}
			else if (motion->translation_scale != 0)
			{
				out.print(", trans_scale = %.6f", motion->translation_scale);
			}

			write_script_duration_flag(out, event);
			write_event_flags(out, event);
			out.print("}");
		}
		break;

	case K_EVENT_START_SOUND:
		{
			const ThornSoundEvent* sound = static_cast<const ThornSoundEvent*>(event);

			out.print(", {duration = %.3f", duration);

			if (sound->start_time)
			{
				out.print(", start_time = %d", sound->start_time);
			}

			if (event->thorn_flags & 0x0F)
			{
				bool any = false;

				out.print(", flags =");

				if (event->thorn_flags & THORN_USE_SCRIPT_DURATION)
				{
					out.print_flag(" USE_SCRIPT_DURATION", any);
				}

				if (event->thorn_flags & THORN_3D_SOUND)
				{
					out.print_flag(" SPATIAL", any);
				}

				if (event->thorn_flags & THORN_LOOP_SOUND)
				{
					out.print_flag(" LOOP", any);
				}

				if (event->thorn_flags & THORN_STREAM_SOUND)
				{
					out.print_flag(" STREAM", any);
				}
			}

			write_event_flags(out, event);
			out.print("}");
		}
		break;

	case K_EVENT_USER_EVENT:
		{
			out.print(",  {duration = %.3f", duration);
			write_event_flags(out, event);

			if (strings)
			{
				const U32 size = strings->get_user_event_string_size(*event);

				if (size)
				{
					std::vector<char> string(size + 1);

					if (strings->get_user_event_string(*event, string.data(), size) == GR_OK)
					{
						out.print(", user_event_string = \"%s\"", string.data());
					}
				}
			}

			out.print("}");
		}
		break;

	case K_EVENT_SUBTITLE:
		{
			const ThornSubtitleEvent* subtitle = static_cast<const ThornSubtitleEvent*>(event);

			out.print(", {duration = %.3f", duration);

			if (subtitle->strid)
			{
				out.print(", strid = %u", subtitle->strid);
			}

			write_event_flags(out, event);
			out.print("}");
		}
		break;

	case K_EVENT_START_IK:
		{
			const ThornIKEvent* ik = static_cast<const ThornIKEvent*>(event);

			out.print(", {duration = %.3f", duration);
			out.print(", end_effector = \"%s\"", text_of(ik->end_effector));
			out.print(", count_to_root = %d", ik->count_to_root);

			if (ik->target_part)
			{
				out.print(", target_part = \"%s\"", ik->target_part);
			}

			write_target_type(out, ik->target_type);
			out.print(", damping = %.6f", ik->damping_factor);
			out.print(", up = %s", axis_name(ik->up).c_str());
			out.print(", front = %s", axis_name(ik->front).c_str());
			out.print(", point_at = %d", ik->point_at);
			out.print(", move_to = %d", ik->move_to);
			out.print(", transition_duration = %.3f", ik->transition_duration);
			write_script_duration_flag(out, event);
			write_event_flags(out, event);
			out.print("}");
		}
		break;

	case K_EVENT_CONNECT_HARDPOINTS:
		{
			const ThornConnectHardpointsEvent* connect = static_cast<const ThornConnectHardpointsEvent*>(event);

			out.print(", {duration = %.3f", duration);
			out.print(", hardpoint = \"%s\"", text_of(connect->hardpoint));
			out.print(", parent_hardpoint = \"%s\"", text_of(connect->parent_hardpoint));
			write_script_duration_flag(out, event);
			write_event_flags(out, event);
			out.print("}");
		}
		break;

	case K_EVENT_ATTACH_ENTITY:
		{
			const ThornAttachEntityEvent* attach = static_cast<const ThornAttachEntityEvent*>(event);

			out.print(", {duration = %.3f", duration);
			out.print(", offset = { %.6f, %.6f, %.6f }", attach->offset);
			out.print(", up = %s", axis_name(attach->up).c_str());
			out.print(", front = %s", axis_name(attach->front).c_str());

			if (attach->target_part)
			{
				out.print(", target_part = \"%s\"", attach->target_part);
			}

			write_target_type(out, attach->target_type);
			write_motion_flags(out, event, true);
			write_event_flags(out, event);
			out.print("}");
		}
		break;

	case K_EVENT_START_PATH_ANIMATION:
		{
			const ThornPathAnimEvent* path = static_cast<const ThornPathAnimEvent*>(event);

			out.print(", {duration = %.3f", duration);
			out.print(", start_percent = %.6f", path->start_percent);
			out.print(", stop_percent = %.6f", path->stop_percent);
			out.print(", offset = { %.6f, %.6f, %.6f }", path->offset);
			out.print(", up = %s", axis_name(path->up).c_str());
			out.print(", front = %s", axis_name(path->front).c_str());
			write_motion_flags(out, event, false);
			write_event_flags(out, event);
			write_param_curve(out, event);
			out.print("}");
		}
		break;

	case K_EVENT_START_LIGHT_PROP_ANIM:
		{
			const ThornLightPropertyAnimEvent* light = static_cast<const ThornLightPropertyAnimEvent*>(event);

			out.print(", {duration = %.3f", duration);
			out.print(", lightprops = {");
			write_light_properties("", "", out, &light->target_props, light->property_mask);
			out.print("}");
			write_script_duration_flag(out, event);
			write_param_curve(out, event);
			out.print("}");
		}
		break;

	case K_EVENT_START_CAMERA_PROP_ANIM:
		{
			const ThornCameraPropertyAnimEvent* camera = static_cast<const ThornCameraPropertyAnimEvent*>(event);
			const ThornCameraProperties& props = camera->target_props;

			const NamedNumber numbers[] =
			{
				{ camera_property_names[K_CAMERA_HFOV],		props.h_fov },
				{ camera_property_names[K_CAMERA_NEAR],		props.near_plane },
				{ camera_property_names[K_CAMERA_FAR],		props.far_plane },
				{ camera_property_names[K_CAMERA_ASPECT],	props.hvaspect }
			};
			const U32 bits[] = { K_CAMERA_HFOV, K_CAMERA_NEAR, K_CAMERA_FAR, K_CAMERA_ASPECT };

			out.print(", {duration = %.3f", duration);
			out.print(", cameraprops = {");
			write_numbers(out, numbers, bits, camera->property_mask);
			out.print("}");
			write_script_duration_flag(out, event);
			write_event_flags(out, event);
			write_param_curve(out, event);
			out.print("}");
		}
		break;

	case K_EVENT_START_SPATIAL_PROP_ANIM:
		{
			const ThornSpatialPropertyAnimEvent* spatial = static_cast<const ThornSpatialPropertyAnimEvent*>(event);
			bool any = false;

			out.print(", {duration = %.3f", duration);

			if (spatial->target_part)
			{
				out.print(", target_part = \"%s\"", spatial->target_part);
			}

			write_target_type(out, spatial->target_type);
			out.print(", spatialprops = {");

			if (spatial->property_mask & (1 << K_SPATIAL_POSITION))
			{
				out.print("%s = ", spatial_property_names[K_SPATIAL_POSITION]);
				out.print("{ %.6f, %.6f, %.6f }", spatial->target_props.xform.translation);
				any = true;
			}

			// As shipped: nothing separates an orientation from an axis
			// rotation that follows it without a position in front.
			if (spatial->property_mask & (1 << K_SPATIAL_ORIENTATION))
			{
				if (any)
				{
					out.print(", ");
				}

				if (event->thorn_flags & THORN_QUATERNION_ORIENTATION)
				{
					// As shipped: what is written for the quaternion are the
					// first four numbers of its matrix.
					const Matrix matrix(spatial->target_props.orientation);
					const Vector i = matrix.get_i();
					const Vector j = matrix.get_j();

					out.print("q_orient = { %.6f, %.6f, %.6f, %.6f }", i.x, i.y, i.z, j.x);
				}
				else
				{
					out.print("orient = { { %.6f, %.6f, %.6f },{ %.6f, %.6f, %.6f },{ %.6f, %.6f, %.6f } }", static_cast<const Matrix&>(spatial->target_props.xform));
				}
			}

			if (spatial->property_mask & (1 << K_SPATIAL_AXIS_ROTATION))
			{
				if (any)
				{
					out.print(", ");
				}

				out.print("%s = {%.6f, %s}", spatial_property_names[K_SPATIAL_AXIS_ROTATION], spatial->axisrot_angle, axis_name(spatial->axisrot_axis).c_str());
			}

			out.print("}");
			write_script_duration_flag(out, event);
			write_event_flags(out, event);
			write_param_curve(out, event);
			out.print("}");
		}
		break;

	case K_EVENT_START_AUDIO_PROP_ANIM:
		{
			const ThornAudioPropertyAnimEvent* audio = static_cast<const ThornAudioPropertyAnimEvent*>(event);
			const ThornAudioProperties& props = audio->target_props;

			const NamedNumber numbers[] =
			{
				{ audio_property_names[K_AUDIO_ATTENUATION],	props.attenuation },
				{ audio_property_names[K_AUDIO_PAN],			props.pan },
				{ audio_property_names[K_AUDIO_DMIN],			props.dmin },
				{ audio_property_names[K_AUDIO_DMAX],			props.dmax },
				{ audio_property_names[K_AUDIO_AIN],			(DOUBLE)props.ain },
				{ audio_property_names[K_AUDIO_AOUT],			(DOUBLE)props.aout },
				{ audio_property_names[K_AUDIO_ATOUT],			props.atout },
				{ audio_property_names[K_AUDIO_RMIX],			props.rmix }
			};
			const U32 bits[] = { K_AUDIO_ATTENUATION, K_AUDIO_PAN, K_AUDIO_DMIN, K_AUDIO_DMAX, K_AUDIO_AIN, K_AUDIO_AOUT, K_AUDIO_ATOUT, K_AUDIO_RMIX };

			out.print(", {duration = %.3f", duration);
			out.print(", audioprops = {");
			write_numbers(out, numbers, bits, audio->property_mask);
			out.print("}");
			write_script_duration_flag(out, event);
			write_param_curve(out, event);
			out.print("}");
		}
		break;

	case K_EVENT_START_SUB_SCENE:
		{
			const ThornSubSceneEvent* sub_scene = static_cast<const ThornSubSceneEvent*>(event);

			out.print(", {duration = %.3f", duration);

			if (sub_scene->start_time != 0)
			{
				out.print(", start_time = %d", float_as_int(sub_scene->start_time));
			}

			if (event->thorn_flags & THORN_USE_SCRIPT_DURATION)
			{
				out.print(", flags = USE_SCRIPT_DURATION");
			}

			write_event_flags(out, event);
			out.print("}");
		}
		break;

	case K_EVENT_START_PSYS:
		{
			out.print(", {duration = %.3f", duration);
			write_event_flags(out, event);
			out.print("}");
		}
		break;

	case K_EVENT_START_PSYS_PROP_ANIM:
		{
			const ThornPSysPropertyAnimEvent* psys = static_cast<const ThornPSysPropertyAnimEvent*>(event);

			out.print(", {duration = %.3f", duration);
			write_event_flags(out, event);
			out.print(", psysprops = {");

			if (psys->property_mask & 1)
			{
				out.print("sparam = %.6f", psys->sparam);
			}

			out.print("}");
			write_param_curve(out, event);
			out.print("}");
		}
		break;

	case K_EVENT_START_FOG_PROP_ANIM:
		{
			const ThornFogPropertyAnimEvent* fog = static_cast<const ThornFogPropertyAnimEvent*>(event);

			out.print(", {duration = %.3f", duration);
			write_event_flags(out, event);
			out.print(", fogprops = {");
			write_fog_properties(out, &fog->target_props, fog->property_mask);
			out.print("}");
			write_param_curve(out, event);
			out.print("}");
		}
		break;

	case K_EVENT_START_REVERB_PROP_ANIM:
		{
			const ThornReverbPropertyAnimEvent* reverb = static_cast<const ThornReverbPropertyAnimEvent*>(event);

			out.print(", {duration = %.3f", duration);
			write_event_flags(out, event);
			out.print(", reverbprops = {");
			write_reverb_properties(out, &reverb->target_props, reverb->property_mask);
			out.print("}");
			write_param_curve(out, event);
			out.print("}");
		}
		break;

	case K_EVENT_START_FLR_HEIGHT_ANIM:
		{
			const ThornFloorHeightAnimEvent* floor_height = static_cast<const ThornFloorHeightAnimEvent*>(event);

			out.print(", {duration = %.3f", duration);

			if (floor_height->target_part)
			{
				out.print(", target_part = \"%s\"", floor_height->target_part);
			}

			write_target_type(out, floor_height->target_type);
			out.print(", floor_height = %.6f", floor_height->floor_height);
			write_script_duration_flag(out, event);
			write_event_flags(out, event);
			write_param_curve(out, event);
			out.print("}");
		}
		break;

	default:
		// (K_EVENT_SET_CAMERA has no properties)
		break;
	}
}

void LuaScriptWriter::set_entity_count(U32 count)
{
	entity_count = count;
}

void LuaScriptWriter::set_event_count(U32 count)
{
	event_count = count;
}

void LuaScriptWriter::set_duration(U32 ms)
{
	duration = ms;
}

// Writes the entities and events of the engine as a script: "duration = ...;
// entities = { ... }; events = { ... };".
GENRESULT LuaScriptWriter::write(IFileSystem* file, IScriptEngine* engine, IUserEventStrings* strings)
{
	if (!file || !engine || (!entity_count && !duration))
	{
		return GR_GENERIC;
	}

	ScriptText out(file);

	out.print("duration = %.3f;\r\n\r\n", (SINGLE)(duration * 0.001));
	out.print("entities =\r\n{\r\n");

	bool first = true;

	for (U32 i = 0; i < engine->get_entity_count(); i++)
	{
		const S32 id = engine->get_entity_id(i);

		if (id == K_ENTITY_INVALID_INDEX)
		{
			continue;
		}

		const ThornEntity* entity = engine->get_entity_data(id);

		if (entity)
		{
			out.print(first ? "\r\n\t{\r\n" : ",\r\n\r\n\t{\r\n");
			first = false;

			write_entity(out, engine, id, entity);

			out.print("\r\n\t}");
		}
	}

	out.print("\r\n};\r\n");
	out.print("\r\nevents =\r\n{");

	first = true;

	for (U32 e = 0; e < engine->get_event_count(); e++)
	{
		const ThornEvent* event = engine->get_event_data_by_index(e);

		if (event == NULL)
		{
			continue;
		}

		const ThornEntity* entity1 = engine->get_entity_data(event->entity_index1);
		const ThornEntity* entity2 = NULL;

		if (event->entity_index2 > K_ENTITY_INVALID_INDEX)
		{
			entity2 = engine->get_entity_data(event->entity_index2);
		}

		out.print("%s\r\n\t", first ? "" : ",");
		out.print("{%.3f", (SINGLE)(event->event_time * 0.001));
		first = false;

		out.print(", %s", name_of(event_types, event->event_type));
		out.print(", {\"%s\"", text_of(entity1 ? entity1->m_label : NULL));

		if (entity2)
		{
			out.print(", \"%s\"}", text_of(entity2->m_label));
		}
		else
		{
			out.print("}");
		}

		write_event_properties(out, event, entity1, strings);

		out.print("}");
	}

	out.print("\r\n};\r\n");
	out.flush();

	return GR_OK;
}
