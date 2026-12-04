#include <ctype.h>
#include <direct.h>
#include <io.h>
#include <math.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <wchar.h>

#include <Windows.h>
#include <ShlObj.h>

#include <Core/Utf16.h>
#include <DALib/DALib.h>
#include <EngBase/IEngine.h>
#include <ReadFile/FileSys.h>
#include <RendComp/ICamera.h>
#include <RendComp/View2D.h>
#include <x86math/3dMath.h>

#include "Common.h"
#include "CommonInternal.h"
#include "MPCritSec.h"
#include "option_spec.h"
#include "Reputation.h"

/*
 * CmnMisc.cpp
 *
 * Common.dll's odds and ends: the user's directories, the data file system's
 * paths, single player / server mode, UTF-16 text as hex digits, the walkers
 * of an engine instance's compound hierarchy, orientation matrices, the
 * screen extents of a sphere, the multiplayer critical section and the
 * bounded string copies.
 *
 * Liberty keeps its local application data (FLSpew.txt) in "Liberty" and its
 * screen shots in "LibertyShots" (the shipped DLL: "Freelancer",
 * "FreelancerShots"). The user data (options, saves) stays in
 * "My Games\Freelancer", where the player's existing files are.
 */

namespace
{
	// The directories below the user's folders.
	const char LOCAL_DATA_DIRECTORY[] = "Liberty";
	const char USER_DATA_DIRECTORY[] = "Freelancer";
	const char SCREENSHOT_DIRECTORY[] = "LibertyShots";

	bool single_player = true;
	bool mp_server = false;

	// <folder>\<name>: true when it exists or was made, else 'path' is
	// emptied.
	bool make_subdirectory(char* const path, const char* name)
	{
		char folder[MAX_PATH];
		strncpy(folder, path, MAX_PATH);
		folder[MAX_PATH - 1] = '\0';
		_makepath(path, nullptr, folder, name, nullptr);
		if (_access(path, 0) == 0 || _mkdir(path) == 0)
		{
			return true;
		}
		*path = '\0';
		return false;
	}

	// The callbacks of CompoundInstanceFindFirstName: the first instance
	// whose part has the name.
	struct NameSearch
	{
		const char* name;
		INSTANCE_INDEX found;
	};

	void find_part_name(INSTANCE_INDEX instance, void* context)
	{
		NameSearch* const search = static_cast<NameSearch*>(context);
		if (search->found != INVALID_INSTANCE_INDEX)
		{
			return;
		}
		const char* part = DALib::Engine->get_instance_part_name(instance).name;
		if (part == nullptr)
		{
			part = "";
		}
		if (_stricmp(part, search->name) == 0)
		{
			search->found = instance;
		}
	}
}

// The release build prints nothing.
void DebugPrint(const char*, ...)
{
}

//-----------------------------------------------------------------------------
// Files and paths
//-----------------------------------------------------------------------------

// A file's path: as it is when absolute, else in the file system's directory
// (DALib's data file system by default).
void GetFileSysPath(char* path, const char* file_name, IFileSystem* file_system)
{
	if (file_name == nullptr)
	{
		*path = '\0';
		return;
	}
	const bool absolute = file_name[0] == '\\' || (file_name[0] != '\0' && file_name[1] == ':');
	if (absolute)
	{
		strcpy(path, file_name);
		return;
	}
	if (file_system == nullptr && (file_system = DALib::Data) == nullptr)
	{
		*path = '\0';
		return;
	}
	char directory[MAX_PATH];
	file_system->GetFileName(directory, MAX_PATH);
	_makepath(path, nullptr, directory, file_name, nullptr);
}

// The full path of a file of DALib's data file system (a static buffer).
const char* GetFullFilename(const char* file_name)
{
	static char full_filename[MAX_PATH];
	char directory[MAX_PATH];
	char path[MAX_PATH];

	DALib::Data->GetFileName(directory, MAX_PATH);
	_makepath(path, nullptr, directory, file_name, nullptr);
	_fullpath(full_filename, path, MAX_PATH);
	return full_filename;
}

// <local application data>\Liberty, made when missing.
bool GetUserLocalDataPath(char* const path)
{
	if (SHGetFolderPathA(nullptr, CSIDL_LOCAL_APPDATA | CSIDL_FLAG_CREATE, nullptr, 0, path) == S_OK)
	{
		return make_subdirectory(path, LOCAL_DATA_DIRECTORY);
	}
	*path = '\0';
	return false;
}

// <my documents>\My Games\Freelancer, both made when missing.
bool GetUserDataPath(char* const path)
{
	if (SHGetFolderPathA(nullptr, CSIDL_PERSONAL | CSIDL_FLAG_CREATE, nullptr, 0, path) == S_OK &&
		make_subdirectory(path, "My Games"))
	{
		return make_subdirectory(path, USER_DATA_DIRECTORY);
	}
	*path = '\0';
	return false;
}

// <my pictures>\LibertyShots, made when missing.
bool GetScreenShotPath(char* const path)
{
	if (SHGetFolderPathA(nullptr, CSIDL_MYPICTURES | CSIDL_FLAG_CREATE, nullptr, 0, path) == S_OK)
	{
		return make_subdirectory(path, SCREENSHOT_DIRECTORY);
	}
	*path = '\0';
	return false;
}

// A file system on top of DALib's data file system ('implementation' names
// its kind: "DOS", an archive ...); null, reported, when it cannot be made.
void DAEngine_create_filesystem(const char* path, IFileSystem** file_system, const char* implementation)
{
	*file_system = nullptr;
	if (path != nullptr && path[0] != '\0')
	{
		DAFILEDESC desc(path, "FileSystem");
		desc.lpImplementation = implementation;
		DALib::Data->CreateInstance(&desc, reinterpret_cast<void**>(file_system));
		if (*file_system == nullptr)
		{
			COMMON_ERROR("Could not load file %s\n", path);
		}
	}
}

// Makes every directory of the path ('/' or '\\').
void BuildDirectory(const char* path)
{
	char buffer[MAX_PATH];
	strncpy(buffer, path, MAX_PATH);
	buffer[MAX_PATH - 1] = '\0';

	char* p;
	while ((p = strchr(buffer, '/')) != nullptr)
	{
		*p = '\\';
	}

	p = buffer;
	while (*p != '\0')
	{
		char* const slash = strchr(p, '\\');
		if (slash != nullptr)
		{
			*slash = '\0';
		}
		if (buffer[0] != '\0' && _access(buffer, 0) != 0)
		{
			_mkdir(buffer);
		}
		if (slash == nullptr)
		{
			break;
		}
		*slash = '\\';
		p = slash + 1;
	}
}

//-----------------------------------------------------------------------------
// The game
//-----------------------------------------------------------------------------

// Set by the client; the AI's behaviours read it.
bool PlayerTrailAvailable = false;

void SetMultiPlayer(bool multi_player)
{
	single_player = !multi_player;
}

bool SinglePlayer()
{
	return single_player;
}

// A multiplayer server is never single player.
void SetIsMPServer(bool is_server)
{
	mp_server = is_server;
	if (is_server)
	{
		single_player = false;
	}
}

bool IsMPServer()
{
	return mp_server;
}

void CleanUpDatabases()
{
	Reputation::Vibe::FreeDynamic();
}

//-----------------------------------------------------------------------------
// Text
//-----------------------------------------------------------------------------

// Four hex digits per character.
void WideToHex(const unsigned short* text, char* hex)
{
	for (int i = 0; text[i] != 0; i++)
	{
		sprintf(hex, "%04x", text[i]);
		hex += 4;
	}
	*hex = '\0';
}

// The reverse of WideToHex; a string that is not all hex digits is converted
// as it is.
void HexToWide(const char* hex, unsigned short* text)
{
	for (const char* p = hex; *p != '\0'; p++)
	{
		if (!isxdigit(static_cast<unsigned char>(*p)))
		{
			wchar_t* const wide = AsWide(text);
			mbstowcs(wide, hex, mbstowcs(nullptr, hex, 0) + 1);
			return;
		}
	}

	unsigned short* out = text;
	int value = 0;
	int count = sscanf(hex, "%04x", &value);
	while (count != 0 && count != EOF)
	{
		*out++ = static_cast<unsigned short>(value);
		hex += 4;
		value = 0;
		count = sscanf(hex, "%04x", &value);
	}
	*out = 0;
}

// "<short date> <time>" (24 hours, no seconds) in a static buffer; empty for
// the time 0.
const unsigned short* filetime_to_wstring(const _FILETIME& time)
{
	static wchar_t text[64];

	if (time.dwHighDateTime == 0 && time.dwLowDateTime == 0)
	{
		text[0] = L'\0';
		return AsU16(text);
	}

	SYSTEMTIME system_time;
	char date[64];
	char clock[64];
	wchar_t wide_date[64];
	wchar_t wide_clock[64];

	FileTimeToSystemTime(&time, &system_time);
	GetTimeFormatA(LOCALE_USER_DEFAULT, TIME_NOSECONDS | TIME_NOTIMEMARKER | TIME_FORCE24HOURFORMAT, &system_time,
		nullptr, clock, 64);
	GetDateFormatA(LOCALE_USER_DEFAULT, DATE_SHORTDATE, &system_time, nullptr, date, 64);
	mbstowcs(wide_clock, clock, 64);
	mbstowcs(wide_date, date, 64);
	wcscpy(text, wide_date);
	wcscat(text, L" ");
	wcscat(text, wide_clock);
	return AsU16(text);
}

// strncpy, always terminated.
char* safe_strcpy(char* target, int size, const char* text)
{
	char* const result = strncpy(target, text, size);
	target[size - 1] = '\0';
	return result;
}

// strncat, always terminated; null when the target is full already.
char* safe_strcat(char* target, int size, const char* text)
{
	const int length = static_cast<int>(strlen(target));
	if (length >= size)
	{
		return nullptr;
	}
	char* const result = strncat(target, text, size - length);
	target[size - 1] = '\0';
	return result;
}

// wcsncpy, always terminated; 'size' in bytes.
unsigned short* safe_wcscpy(unsigned short* target, int size, const unsigned short* text)
{
	const int count = size / static_cast<int>(sizeof(unsigned short));
	wcsncpy(AsWide(target), AsWide(text), count);
	target[count - 1] = 0;
	return target;
}

// The value of the option named by the string's first token; -1 when none
// matches.
unsigned long select_option_from_string(char* text, const option_spec* const specs, int count, const char*)
{
	if (strtok(text, ",;/ ") != nullptr)
	{
		for (int i = 0; i < count; i++)
		{
			if (_stricmp(text, specs[i].name) == 0)
			{
				return specs[i].value;
			}
		}
	}
	return static_cast<unsigned long>(-1);
}

//-----------------------------------------------------------------------------
// Compound hierarchies
//-----------------------------------------------------------------------------

// The callback for the instance and, depth first, for every part below it.
void CompoundInstanceAnalyze(INSTANCE_INDEX instance, void (*callback)(INSTANCE_INDEX, void*), void* context)
{
	callback(instance, context);
	for (INSTANCE_INDEX child = DALib::Engine->get_instance_child_next(instance, EN_DONT_RECURSE, INVALID_INSTANCE_INDEX);
		child != INVALID_INSTANCE_INDEX;
		child = DALib::Engine->get_instance_child_next(instance, EN_DONT_RECURSE, child))
	{
		CompoundInstanceAnalyze(child, callback, context);
	}
}

// The instance and its parts.
int CompoundInstanceCount(INSTANCE_INDEX instance)
{
	int count = 0;
	CompoundInstanceAnalyze(instance, [](INSTANCE_INDEX, void* context) { ++*static_cast<int*>(context); }, &count);
	return count;
}

// The instance and its parts, depth first, in a new array (new[]: the caller
// deletes it).
void CompoundInstanceList(INSTANCE_INDEX instance, int* count, INSTANCE_INDEX** list)
{
	*count = CompoundInstanceCount(instance);
	*list = new INSTANCE_INDEX[*count];
	INSTANCE_INDEX* next = *list;
	CompoundInstanceAnalyze(instance, [](INSTANCE_INDEX instance, void* context) { *(*static_cast<INSTANCE_INDEX**>(context))++ = instance; },
		&next);
}

// The first instance of the hierarchy (depth first) whose part has that name
// (without case; a part without a name is called ""), else -1.
INSTANCE_INDEX CompoundInstanceFindFirstName(INSTANCE_INDEX instance, const char* name)
{
	NameSearch search = { name, INVALID_INSTANCE_INDEX };
	CompoundInstanceAnalyze(instance, find_part_name, &search);
	return search.found;
}

//-----------------------------------------------------------------------------
// Math
//-----------------------------------------------------------------------------

// A random direction of that length.
Vector RandomVector(float length)
{
	Vector v;
	v.x = static_cast<float>(rand() - RAND_MAX / 2);
	v.y = static_cast<float>(rand() - RAND_MAX / 2);
	v.z = static_cast<float>(rand() - RAND_MAX / 2);
	v *= length / v.magnitude();
	return v;
}

// The orientation looking along the direction: k against it (the x axis when
// it has no length), j at right angles to k and to the horizontal at right
// angles to k (the x axis when k is vertical), i completing them.
Matrix LookMatrix(const Vector& direction)
{
	Vector k;
	const float length = direction.magnitude();
	if (length > 0.0001)
	{
		k = scale(direction, static_cast<float>(-1.0 / length));
	}
	else
	{
		k.set(1.0f, 0.0f, 0.0f);
	}

	Vector side;
	if (fabs(k.x) < 0.0001 && fabs(k.y) < 0.0001)
	{
		side.set(1.0f, 0.0f, 0.0f);
	}
	else
	{
		side.set(k.y, -k.x, 0.0f);
	}

	Vector j = cross_product(k, side);
	j.normalize();
	const Vector i = cross_product(j, k);
	return Matrix(i, j, k);
}

// LookMatrix with y up: the side vector in the x-z plane, -z when the
// direction has no length.
Matrix LookMatrixYup(const Vector& direction)
{
	Vector k;
	const float length_squared = direction.magnitude_squared();
	if (length_squared > 0.0001)
	{
		k = scale(direction, static_cast<float>(-1.0 / sqrt(length_squared)));
	}
	else
	{
		k.set(0.0f, 0.0f, -1.0f);
	}

	Vector side;
	if (fabs(k.x) < 0.0001 && fabs(k.z) < 0.0001)
	{
		side.set(1.0f, 0.0f, 0.0f);
	}
	else
	{
		side.set(k.z, 0.0f, -k.x);
	}

	Vector j = cross_product(k, side);
	j.normalize();
	const Vector i = cross_product(j, k);
	return Matrix(i, j, k);
}

// An orientation whose k axis points from the target to the transform's
// position (it looks at the target), its j axis as close to the transform's
// as possible - its i axis when j is parallel to the direction; the
// transform's own orientation when the target is at its position.
Matrix GetDirectionMatrix(const Transform& transform, const Vector& target)
{
	const Matrix orientation = transform;
	Vector k = transform.translation - target;
	if (k.x == 0.0f && k.y == 0.0f && k.z == 0.0f)
	{
		return orientation;
	}

	k *= static_cast<float>(1.0 / k.magnitude());

	Vector i;
	Vector j;
	if (fabs(dot_product(orientation.get_j(), k)) > 0.98)
	{
		j = orientation.get_i();
		i = j - k * dot_product(j, k);
		i.normalize();
		j = cross_product(k, i);
	}
	else
	{
		i = orientation.get_j();
		j = i - k * dot_product(i, k);
		j.normalize();
		i = cross_product(j, k);
	}
	return Matrix(i, j, k);
}

// The rotation of Euler angles in degrees: yaw (y), then pitch (x), then
// roll (z); angles of 0.01 degrees or less are skipped.
Matrix RotateMatrix(const Vector& angles)
{
	Matrix m;
	m.set_identity();

	Matrix rotation;
	if (fabs(angles.y) > 0.01)
	{
		rotation.compose_rotation(YAW, angles.y);
		m = m * rotation;
	}
	if (fabs(angles.x) > 0.01)
	{
		rotation.compose_rotation(PITCH, angles.x);
		m = m * rotation;
	}
	if (fabs(angles.z) > 0.01)
	{
		rotation.compose_rotation(ROLL, angles.z);
		m = m * rotation;
	}
	return m;
}

// The rotation of Euler angles in degrees: about x, then y, then z.
Matrix EulerMatrix(const Vector& angles)
{
	const Vector r = angles * (PI / 180.0f);
	const double sx = sin(r.x);
	const double cx = cos(r.x);
	const double sy = sin(r.y);
	const double cy = cos(r.y);
	const double sz = sin(r.z);
	const double cz = cos(r.z);
	const float sxsy = static_cast<float>(sx * sy);
	const float cxsz = static_cast<float>(cx * sz);
	const float cxcz = static_cast<float>(cx * cz);

	Matrix m;
	m.d[0][0] = static_cast<float>(cy * cz);
	m.d[0][1] = static_cast<float>(sxsy * cz - cxsz);
	m.d[0][2] = static_cast<float>(cxcz * sy + sx * sz);
	m.d[1][0] = static_cast<float>(cy * sz);
	m.d[1][1] = static_cast<float>(sxsy * sz + cxcz);
	m.d[1][2] = static_cast<float>(cxsz * sy - sx * cz);
	m.d[2][0] = static_cast<float>(-sy);
	m.d[2][1] = static_cast<float>(cy * sx);
	m.d[2][2] = static_cast<float>(cy * cx);
	return m;
}

// The volume two spheres share at that distance: all of the smaller one
// inside the larger, nothing when they are apart, else the two caps cut off
// by the plane of the circle where they meet (x is that plane's distance from
// the smaller sphere's centre).
float GetSphereIntersectVol(float distance, float radius1, float radius2)
{
	const float r = radius1 < radius2 ? radius1 : radius2;
	const float R = radius1 < radius2 ? radius2 : radius1;

	if (R - r > distance)
	{
		return r * r * r * (4.0f / 3.0f * PI);
	}
	if (R + r < distance)
	{
		return 0.0f;
	}

	const float x = (distance * distance + r * r - R * R) / (2.0f * distance);
	const float y = distance - x;
	return (R * R * R + r * r * r) * (2.0f / 3.0f * PI) - (y * R * R + x * r * r - x * x * x / 3.0f - y * y * y / 3.0f) * PI;
}

// The screen circle (centre x, y and radius r in pixels) of a sphere in the
// world and its depth in front of the camera; 0 when it is behind the near
// plane or off the pane. The radius grows by what the sphere's silhouette
// adds at that angle. The camera's orientation is the Transform of its
// position and orientation.
long get_projected_bounding_sphere(ICamera* camera, const Vector& center, float radius, float& x, float& y, float& r,
	float& depth)
{
	const Vector view = static_cast<const Transform&>(camera->get_orientation()).inverse_rotate_translate(center);
	if (view.z > -camera->get_znear())
	{
		return 0;
	}

	depth = -view.z;

	const ViewRect* pane = camera->get_pane();
	const float cx = (pane->x1 - pane->x0) * 0.5f + pane->x0;
	const float cy = (pane->y1 - pane->y0) * 0.5f + pane->y0;
	const float w = static_cast<float>(-1.0 / view.z);
	float px = view.x * w;

	x = camera->get_hpc() * camera->get_znear() * px + cx;
	y = camera->get_vpc() * camera->get_znear() * (view.y * w) + cy;

	const float distance = sqrtf(view.y * view.y + (view.x * view.x + view.z * view.z));
	if (radius > distance)
	{
		radius = distance;
	}

	const float dx = fabsf(x - cx);
	const float dy = fabsf(y - cy);
	px = fabsf(px);
	const float angle = atanf(px);
	const float spread = asinf(radius / distance);
	const float edge = px - tanf(angle - spread);

	r = camera->get_hpc() * edge * camera->get_znear();
	return ((pane->x1 - pane->x0 + 1) >> 1) + r > dx && dy < ((pane->y1 - pane->y0 + 1) >> 1) + r;
}

// The screen rectangle of the projected sphere.
long get_projected_bounding_box(ICamera* camera, const Vector& center, float radius, ViewRect* rect, float& depth)
{
	float x;
	float y;
	float r;
	if (get_projected_bounding_sphere(camera, center, radius, x, y, r, depth))
	{
		rect->x0 = static_cast<int>(x - r);
		rect->y0 = static_cast<int>(y - r);
		rect->x1 = static_cast<int>(x + r);
		rect->y1 = static_cast<int>(y + r);
		return 1;
	}
	return 0;
}

//-----------------------------------------------------------------------------
// MPCritSec
//-----------------------------------------------------------------------------

// The section exists only in a multiplayer game (made by the first lock).
MPCritSec::MPCritSec() : initialized(false)
{
}

MPCritSec::~MPCritSec()
{
	if (initialized)
	{
		initialized = false;
		DeleteCriticalSection(&section);
	}
}

void MPCritSec::lock()
{
	if (!SinglePlayer())
	{
		if (!initialized)
		{
			InitializeCriticalSection(&section);
			initialized = true;
		}
		EnterCriticalSection(&section);
	}
}

void MPCritSec::unlock()
{
	if (!SinglePlayer())
	{
		LeaveCriticalSection(&section);
	}
}
