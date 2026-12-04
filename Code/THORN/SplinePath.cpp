#include <DACOM.h>

#include "Thorn.h"
#include "CRSpline.h"
#include "SplinePath.h"

#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#include <memory>
#include <vector>

/*
 * SplinePath.cpp
 *
 * The motion path components (IMotionPath / ICRSpline / IPersistString):
 * CRSplinePath ("CV_CRSplinePath") and CROrientationSplinePath
 * ("CV_CROrientationSplinePath"), and their registration.
 *
 * What differs from the shipped DLL:
 *   - set_closed and is_closed of a path that has no spline yet fail (the
 *     shipped code calls through the null pointer).
 *   - to_string never writes behind the buffer. The shipped code reckons
 *     with 36 characters for a point and checks after it has written.
 *   - from_string stops at the end of a string that ends in a number (the
 *     shipped code steps over the terminator and reads on), and it does not
 *     leak its copy of the points.
 */

//--------------------------------------------------------------------------//
// Reading "{x,y,z}" lists
//--------------------------------------------------------------------------//

// Reads the next 'count' numbers of a list in braces and moves 'string'
// behind them. 'string' becomes NULL when there is nothing more to read.
static bool parse_numbers(const char*& string, SINGLE* value, U32 count)
{
	for (U32 i = 0; i < count; i++)
	{
		const char* number = strpbrk(string, "-0123456789.");

		if (number == NULL)
		{
			if (i == 0)
			{
				string = NULL;
			}
			return false;
		}

		value[i] = (SINGLE)atof(number);

		string = number + strspn(number, "-0123456789.");

		// the list is shorter than what is being read
		if (*string == '}' && i != count - 1)
		{
			string = NULL;
			return false;
		}

		if (*string)
		{
			string++;
		}
	}

	return true;
}

static bool parse_vector(const char*& string, Vector& v)
{
	SINGLE value[3];

	if (parse_numbers(string, value, 3))
	{
		v = Vector(value[0], value[1], value[2]);
		return true;
	}

	return false;
}

static bool parse_quaternion(const char*& string, Quaternion& q)
{
	SINGLE value[4];

	if (parse_numbers(string, value, 4))
	{
		q = Quaternion(value[0], value[1], value[2], value[3]);
		return true;
	}

	return false;
}

// Appends formatted text to a buffer of 'size' characters that holds 'len'
// already. False if it does not fit.
template <typename... Args>
static bool append(char* buffer, U32 size, U32& len, const char* format, Args... args)
{
	char text[512];
	const int written = snprintf(text, sizeof(text), format, args...);

	if (written < 0 || written >= (int)sizeof(text) || len + written >= size)
	{
		return false;
	}

	memcpy(buffer + len, text, written + 1);
	len += written;

	return true;
}

//--------------------------------------------------------------------------//
// CRSplinePath
//--------------------------------------------------------------------------//

//
// A motion path along a Catmull-Rom spline that is travelled at constant speed.
//
struct CRSplinePath : public ICRSpline, public IMotionPath, public IPersistString
{
	BEGIN_DACOM_MAP_INBOUND(CRSplinePath)
	DACOM_INTERFACE_ENTRY2(IID_ICRSpline, ICRSpline)
	DACOM_INTERFACE_ENTRY2(IID_IMotionPath, IMotionPath)
	DACOM_INTERFACE_ENTRY2(IID_IPersistString, IPersistString)
	END_DACOM_MAP()

	// Called by the DACOM factory immediately after construction.
	GENRESULT init(AGGDESC* desc);

	// *** ICRSpline methods ***

	DEFMETHOD(set_control_point)(U32 index, const Vector& point) override;
	DEFMETHOD(set_control_points)(Vector* points, U32 num) override;
	DEFMETHOD_(U32, get_num_control_points)(void) override;
	DEFMETHOD(get_control_point)(U32 index, Vector& point) override;
	DEFMETHOD(get_control_point_param)(U32 index, SINGLE& t) override;
	DEFMETHOD(set_closed)(bool closed) override;
	DEFMETHOD_(bool, is_closed)(void) override;
	DEFMETHOD(set_control_point_orientation)(U32 index, const Quaternion& orientation) override;
	DEFMETHOD(set_control_point_orientations)(Quaternion* orientations, U32 num) override;
	DEFMETHOD(get_control_point_orientation)(U32 index, Quaternion& orientation) override;
	DEFMETHOD(set_control_point_transform)(U32 index, const Transform& transform) override;
	DEFMETHOD(set_control_point_transforms)(Transform* transforms, U32 num) override;
	DEFMETHOD(get_control_point_transform)(U32 index, Transform& transform) override;

	// *** IMotionPath methods ***

	DEFMETHOD(get_transform)(SINGLE t, Transform& transform) override;
	DEFMETHOD(get_position)(SINGLE t, Vector& position) override;
	DEFMETHOD(get_orientation)(SINGLE t, Quaternion& orientation) override;
	DEFMETHOD(get_tangent)(SINGLE t, Vector& tangent) override;
	DEFMETHOD(get_length)(SINGLE& length) override;

	// *** IPersistString methods ***

	DEFMETHOD(from_string)(const char* string) override;
	DEFMETHOD(to_string)(char* buffer, U32 size) override;
	DEFMETHOD_(U32, get_string_size)(void) override;

protected:

	std::unique_ptr<CRArcLengthSpline> spline;
};

GENRESULT CRSplinePath::init(AGGDESC* desc)
{
	unused(desc);

	return GR_OK;
}

// The position on the path and an orientation that looks back along it. The
// orientation is built from the one 'transform' comes in with, so that it
// turns as little as possible.
GENRESULT CRSplinePath::get_transform(SINGLE t, Transform& transform)
{
	if (spline)
	{
		Vector v(0, 0, 0);

		spline->get_position(t, &v);
		transform.translation = v;

		spline->get_tangent(t, &v);
		v.normalize();
		v = -v;

		Vector j = cross_product(transform.get_j(), v);
		j.normalize();

		Vector k = cross_product(v, transform.get_i());
		k.normalize();

		transform.set_i(v);
		transform.set_j(j);
		transform.set_k(-k);

		return GR_OK;
	}

	return GR_GENERIC;
}

GENRESULT CRSplinePath::get_position(SINGLE t, Vector& position)
{
	if (spline)
	{
		spline->get_position(t, &position);
		return GR_OK;
	}

	return GR_GENERIC;
}

// The orientation that looks back along the path with Y up.
GENRESULT CRSplinePath::get_orientation(SINGLE t, Quaternion& orientation)
{
	if (spline)
	{
		Vector k(0, 0, 0);
		Matrix m;

		spline->get_tangent(t, &k);
		k.normalize();
		k = -k;

		Vector i = cross_product(Vector(0, 1, 0), k);
		i.normalize();

		Vector j = cross_product(k, i);
		j.normalize();

		m.set_j(j);
		m.set_i(i);
		m.set_k(k);
		orientation = Quaternion(m);

		return GR_OK;
	}

	return GR_GENERIC;
}

GENRESULT CRSplinePath::get_tangent(SINGLE t, Vector& tangent)
{
	if (spline)
	{
		spline->get_tangent(t, &tangent);
		return GR_OK;
	}

	return GR_GENERIC;
}

GENRESULT CRSplinePath::get_length(SINGLE& length)
{
	if (spline)
	{
		length = spline->get_length();
		return GR_OK;
	}

	return GR_GENERIC;
}

GENRESULT CRSplinePath::set_control_points(Vector* points, U32 num)
{
	spline = std::make_unique<CRArcLengthSpline>(points, num);

	return GR_OK;
}

GENRESULT CRSplinePath::set_closed(bool closed)
{
	if (!spline)
	{
		return GR_GENERIC;
	}

	spline->set_closed(closed);

	return GR_OK;
}

bool CRSplinePath::is_closed(void)
{
	return spline && spline->is_closed();
}

GENRESULT CRSplinePath::set_control_point_orientation(U32 index, const Quaternion& orientation)
{
	unused(index);
	unused(orientation);

	return GR_NOT_IMPLEMENTED;
}

GENRESULT CRSplinePath::set_control_point_orientations(Quaternion* orientations, U32 num)
{
	unused(orientations);
	unused(num);

	return GR_NOT_IMPLEMENTED;
}

GENRESULT CRSplinePath::set_control_point_transform(U32 index, const Transform& transform)
{
	unused(index);
	unused(transform);

	return GR_NOT_IMPLEMENTED;
}

GENRESULT CRSplinePath::set_control_point_transforms(Transform* transforms, U32 num)
{
	unused(transforms);
	unused(num);

	return GR_NOT_IMPLEMENTED;
}

GENRESULT CRSplinePath::get_control_point_orientation(U32 index, Quaternion& orientation)
{
	unused(index);
	unused(orientation);

	return GR_NOT_IMPLEMENTED;
}

GENRESULT CRSplinePath::get_control_point_transform(U32 index, Transform& transform)
{
	unused(index);
	unused(transform);

	return GR_NOT_IMPLEMENTED;
}

U32 CRSplinePath::get_num_control_points(void)
{
	if (spline)
	{
		return spline->get_num_points();
	}

	return 0;
}

GENRESULT CRSplinePath::set_control_point(U32 index, const Vector& point)
{
	if (spline && spline->get_num_points() > index)
	{
		return spline->set_point(index, &point);
	}

	return GR_GENERIC;
}

// As shipped: the getters take one index more than there are control points
// (it is the phantom point behind the last one).
GENRESULT CRSplinePath::get_control_point(U32 index, Vector& point)
{
	if (spline && spline->get_num_points() >= index)
	{
		return spline->get_point(index, &point);
	}

	return GR_GENERIC;
}

GENRESULT CRSplinePath::get_control_point_param(U32 index, SINGLE& t)
{
	if (spline && spline->get_num_points() >= index)
	{
		return spline->get_point_param(index, &t);
	}

	return GR_GENERIC;
}

// "OPEN, " or "CLOSED, " and the control points.
// As shipped: writing a closed path opens it.
GENRESULT CRSplinePath::to_string(char* buffer, U32 size)
{
	const U32 num = get_num_control_points();
	const U32 needed = get_string_size();

	if (num && needed <= size)
	{
		U32 len = 0;

		append(buffer, size, len, "%s, ", spline->is_closed() ? "CLOSED" : "OPEN");

		spline->set_closed(false);

		for (U32 i = 0; i < num; i++)
		{
			Vector point(0, 0, 0);

			get_control_point(i, point);

			if (!append(buffer, size, len, "{%f,%f,%f}, ", point.x, point.y, point.z))
			{
				return GR_GENERIC;
			}
		}

		return GR_OK;
	}

	return GR_GENERIC;
}

U32 CRSplinePath::get_string_size(void)
{
	return get_num_control_points() * 36 + 10;
}

// What to_string writes; a path needs two points at least.
GENRESULT CRSplinePath::from_string(const char* string)
{
	if (string == NULL)
	{
		return GR_GENERIC;
	}

	const bool closed = strncmp(string, "CLOSED", strlen("CLOSED")) == 0;

	std::vector<Vector> points;
	const char* next = string;
	Vector point;

	do
	{
		if (parse_vector(next, point))
		{
			points.push_back(point);
		}
	} while (next);

	if (points.size() > 1)
	{
		set_control_points(points.data(), (U32)points.size());
		spline->set_closed(closed);

		return GR_OK;
	}

	return GR_GENERIC;
}

//--------------------------------------------------------------------------//
// CROrientationSplinePath
//--------------------------------------------------------------------------//

//
// The same with an orientation at every control point.
//
struct CROrientationSplinePath : public CRSplinePath
{
	GENRESULT init(AGGDESC* desc);

	// *** ICRSpline methods ***

	DEFMETHOD(set_control_points)(Vector* points, U32 num) override;
	DEFMETHOD(set_control_point_orientation)(U32 index, const Quaternion& orientation) override;
	DEFMETHOD(set_control_point_orientations)(Quaternion* orientations, U32 num) override;
	DEFMETHOD(get_control_point_orientation)(U32 index, Quaternion& orientation) override;
	DEFMETHOD(set_control_point_transform)(U32 index, const Transform& transform) override;
	DEFMETHOD(set_control_point_transforms)(Transform* transforms, U32 num) override;
	DEFMETHOD(get_control_point_transform)(U32 index, Transform& transform) override;

	// *** IMotionPath methods ***

	DEFMETHOD(get_transform)(SINGLE t, Transform& transform) override;
	DEFMETHOD(get_orientation)(SINGLE t, Quaternion& orientation) override;

	// *** IPersistString methods ***

	DEFMETHOD(from_string)(const char* string) override;
	DEFMETHOD(to_string)(char* buffer, U32 size) override;
	DEFMETHOD_(U32, get_string_size)(void) override;
};

GENRESULT CROrientationSplinePath::init(AGGDESC* desc)
{
	unused(desc);

	return GR_OK;
}

GENRESULT CROrientationSplinePath::set_control_points(Vector* points, U32 num)
{
	spline = std::make_unique<CRArcLengthSpline>(points, num);
	spline->enable_orientations();

	return GR_OK;
}

GENRESULT CROrientationSplinePath::set_control_point_orientation(U32 index, const Quaternion& orientation)
{
	if (spline && spline->get_num_points() > index)
	{
		return spline->set_point_orientation(index, &orientation);
	}

	return GR_GENERIC;
}

GENRESULT CROrientationSplinePath::set_control_point_orientations(Quaternion* orientations, U32 num)
{
	if (spline && spline->get_num_points() == num)
	{
		for (U32 i = 0; i < num; i++)
		{
			spline->set_point_orientation(i, &orientations[i]);
		}

		return GR_OK;
	}

	return GR_GENERIC;
}

GENRESULT CROrientationSplinePath::set_control_point_transform(U32 index, const Transform& transform)
{
	const Quaternion orientation(transform);
	const Vector position = transform.translation;

	if (set_control_point(index, position) == GR_OK)
	{
		return set_control_point_orientation(index, orientation);
	}

	return GR_GENERIC;
}

GENRESULT CROrientationSplinePath::set_control_point_transforms(Transform* transforms, U32 num)
{
	if (spline)
	{
		std::vector<Vector> points(num);
		std::vector<Quaternion> orientations(num);

		for (U32 i = 0; i < num; i++)
		{
			points[i] = transforms[i].translation;
			orientations[i].set(transforms[i]);
		}

		set_control_points(points.data(), num);
		set_control_point_orientations(orientations.data(), num);

		return GR_OK;
	}

	return GR_GENERIC;
}

GENRESULT CROrientationSplinePath::get_control_point_orientation(U32 index, Quaternion& orientation)
{
	if (spline && spline->get_num_points() >= index)
	{
		return spline->get_point_orientation(index, &orientation);
	}

	return GR_GENERIC;
}

// As shipped: fills in the transform, but reports failure all the same.
GENRESULT CROrientationSplinePath::get_control_point_transform(U32 index, Transform& transform)
{
	if (spline && spline->get_num_points() >= index)
	{
		Quaternion orientation;
		Vector position(0, 0, 0);

		spline->get_point_orientation(index, &orientation);
		spline->get_point(index, &position);

		transform.translation = position;
		transform.set_orientation(orientation);
	}

	return GR_GENERIC;
}

GENRESULT CROrientationSplinePath::get_transform(SINGLE t, Transform& transform)
{
	if (spline)
	{
		Vector position(0, 0, 0);
		Quaternion orientation;

		spline->get_position(t, &position);
		transform.translation = position;

		spline->get_orientation(t, &orientation);
		transform.set_orientation(orientation);

		return GR_OK;
	}

	return GR_GENERIC;
}

GENRESULT CROrientationSplinePath::get_orientation(SINGLE t, Quaternion& orientation)
{
	if (spline)
	{
		spline->get_orientation(t, &orientation);
		return GR_OK;
	}

	return GR_GENERIC;
}

// "OPEN, " or "CLOSED, " and for every control point its position and its
// orientation. As shipped: writing a closed path opens it.
GENRESULT CROrientationSplinePath::to_string(char* buffer, U32 size)
{
	const U32 num = get_num_control_points();
	const U32 needed = get_string_size();

	if (num && needed <= size)
	{
		U32 len = 0;

		append(buffer, size, len, "%s, ", spline->is_closed() ? "CLOSED" : "OPEN");

		spline->set_closed(false);

		for (U32 i = 0; i < num; i++)
		{
			Vector point(0, 0, 0);
			Quaternion orientation;

			get_control_point(i, point);
			get_control_point_orientation(i, orientation);

			if (!append(buffer, size, len, "{%f,%f,%f}, ", point.x, point.y, point.z) ||
				!append(buffer, size, len, "{%f,%f,%f,%f}, ", orientation.w, orientation.x, orientation.y, orientation.z))
			{
				return GR_GENERIC;
			}
		}

		return GR_OK;
	}

	return GR_GENERIC;
}

U32 CROrientationSplinePath::get_string_size(void)
{
	U32 size = get_num_control_points() * 40;

	size += get_num_control_points() * 51;

	return size + 10;
}

// The orientations are optional: unless every control point has one, every
// control point gets the identity.
GENRESULT CROrientationSplinePath::from_string(const char* string)
{
	if (string == NULL)
	{
		return GR_GENERIC;
	}

	const bool closed = strncmp(string, "CLOSED", strlen("CLOSED")) == 0;

	std::vector<Vector> points;
	std::vector<Quaternion> orientations;
	bool read_orientations = true;
	const char* next = string;
	Vector point;
	Quaternion orientation;

	do
	{
		if (parse_vector(next, point))
		{
			points.push_back(point);

			if (read_orientations)
			{
				const char* start = next;

				if (parse_quaternion(next, orientation))
				{
					orientations.push_back(orientation);
				}
				else
				{
					next = start;
					read_orientations = false;
				}
			}
		}
	} while (next);

	if (points.size() > 1)
	{
		if (!read_orientations)
		{
			Quaternion identity;
			identity.set_identity();

			orientations.assign(points.size(), identity);
		}

		set_control_points(points.data(), (U32)points.size());
		set_control_point_orientations(orientations.data(), (U32)orientations.size());
		spline->set_closed(closed);

		return GR_OK;
	}

	return GR_GENERIC;
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//
//
// DllMain (THORN/DllMain.cpp) calls these registration hooks.

// Factories registered with DACOM; retained so Shutdown can unregister them.
static IComponentFactory* g_splinePathFactory = nullptr;
static IComponentFactory* g_orientationSplinePathFactory = nullptr;

extern "C"
{
	/*
	 * Registers the two motion path component factories with the component
	 * manager.
	 */
	void Register_SplinePath()
	{
		g_splinePathFactory = RegisterComponentFactory<DAComponentAggregate<CRSplinePath>>(DACOM_LIBRARY_NAME, CLSID_CRSplinePath, DACOM_LOW_PRIORITY);
		g_orientationSplinePathFactory = RegisterComponentFactory<DAComponentAggregate<CROrientationSplinePath>>(DACOM_LIBRARY_NAME, CLSID_CROrientationSplinePath, DACOM_LOW_PRIORITY);
	}

	/*
	 * Unregisters the motion path component factories.
	 */
	void Shutdown_SplinePath()
	{
		UnregisterComponentFactory(DACOM_LIBRARY_NAME, g_orientationSplinePathFactory, CLSID_CROrientationSplinePath);
		g_orientationSplinePathFactory = nullptr;

		UnregisterComponentFactory(DACOM_LIBRARY_NAME, g_splinePathFactory, CLSID_CRSplinePath);
		g_splinePathFactory = nullptr;
	}
}
