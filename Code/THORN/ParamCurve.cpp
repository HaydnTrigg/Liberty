#include <DACOM.h>

#include "Thorn.h"
#include "ParamCurve.h"

#include <algorithm>
#include <map>
#include <vector>

/*
 * ParamCurve.cpp
 *
 * The parameter curve components (IParamCurve): what a script event uses to
 * turn the time that has passed of its duration (0 ... 1) into how far it has
 * progressed. The script reader creates one with the CLSID of its
 * "param_curve" table and gives it the keys of the table.
 *
 * ParamCurveBase keeps the keys twice: by id, and in time order for the
 * evaluation. update() - called after every change - makes the second from
 * the first. The keys 0 and 1 (time 0 and time 1) always exist.
 *
 * Two families of curves are built on it:
 *
 *   - CatmullRomPCurve and LinearPCurve evaluate the keys directly, as a
 *     Catmull-Rom spline and as a polyline. ThornParamCurve and ThornLPCurve
 *     are the same with the values of the keys forced never to decrease
 *     ("non-negative" - what the progress of a script event needs).
 *
 *   - SmoothPCurve and the seven curves derived from it copy the keys into a
 *     HermiteCurve, a piecewise cubic with a tangent pair per key. All of
 *     them but FreeFormPCurve then replace the tangents by those of their
 *     shape (step, linear, ramp up / down, smooth, bump out / in);
 *     FreeFormPCurve uses the tangents of the keys.
 *
 * As shipped, two components register as "LinearPCurve": the polyline first
 * and the Hermite curve of linear shape later.
 */

//--------------------------------------------------------------------------//
// ParamCurveBase
//--------------------------------------------------------------------------//

// A key of a parameter curve.
struct PCurveKey
{
	SINGLE	time;				// 0 ... 1
	SINGLE	value;
	SINGLE	in_tangent;			// only the curves derived from SmoothPCurve use the tangents
	SINGLE	out_tangent;
	S32		id;
};

// What the curves have in common: the keys.
struct ParamCurveBase : public IParamCurve
{
	BEGIN_DACOM_MAP_INBOUND(ParamCurveBase)
	DACOM_INTERFACE_ENTRY2(IID_IParamCurve, IParamCurve)
	END_DACOM_MAP()

	ParamCurveBase(void);
	virtual ~ParamCurveBase(void) = default;

	// Called by the DACOM factory immediately after construction.
	GENRESULT init(AGGDESC* desc);

	// *** IParamCurve methods ***

	bool set_key(S32 id, SINGLE time, SINGLE value, SINGLE in_tangent, SINGLE out_tangent) override;
	bool get_key(S32 id, SINGLE& time, SINGLE& value, SINGLE& in_tangent, SINGLE& out_tangent) override;
	S32 add_key(SINGLE time, SINGLE value, SINGLE in_tangent, SINGLE out_tangent) override;
	bool remove_key(S32 id) override;
	U32 get_num_keys(void) override;
	S32 get_key_id(U32 index) override;
	SINGLE evaluate_step(S32 step, S32 num_steps) override;

protected:

	// Brings what is made from the keys up to date after a key changed.
	virtual void update(void);

	// Raises every key that is lower than the one before it.
	void make_non_decreasing(void);

	std::map<S32, PCurveKey>	keys;			// by id
	std::vector<PCurveKey>		sorted_keys;	// copies of the keys, in time order (made by update)
	S32							next_id;		// the id of the next new key (the ids -1, 0 and 1 are skipped)
};

// Every curve starts as the two keys (0, 0) and (1, 1).
ParamCurveBase::ParamCurveBase(void)
{
	next_id = 2;

	keys[0] = PCurveKey{ 0, 0, 0, 0, 0 };
	keys[1] = PCurveKey{ 1, 1, 0, 0, 1 };

	ParamCurveBase::update();
}

GENRESULT ParamCurveBase::init(AGGDESC* desc)
{
	unused(desc);

	return GR_OK;
}

// Keys of the same time stay in the order of their ids.
void ParamCurveBase::update(void)
{
	sorted_keys.clear();

	for (const auto& entry : keys)
	{
		sorted_keys.push_back(entry.second);
	}

	std::stable_sort(sorted_keys.begin(), sorted_keys.end(), [](const PCurveKey& a, const PCurveKey& b)
	{
		return a.time < b.time;
	});
}

void ParamCurveBase::make_non_decreasing(void)
{
	SINGLE floor = 0;

	for (PCurveKey& key : sorted_keys)
	{
		if (key.value < floor)
		{
			key.value = floor;
			keys[key.id].value = floor;
		}

		floor = key.value;
	}
}

// The keys 0 and 1 stay where they are; no other key may be put on time 0 or
// time 1 (the time is clamped to 0 ... 1 first).
bool ParamCurveBase::set_key(S32 id, SINGLE time, SINGLE value, SINGLE in_tangent, SINGLE out_tangent)
{
	const auto it = keys.find(id);

	if (it == keys.end())
	{
		return false;
	}

	if (id == 0)
	{
		time = 0.0f;
	}
	else if (id == 1)
	{
		time = 1.0f;
	}
	else if (time > 1.0f)
	{
		time = 1.0f;
	}
	else if (time < 0.0f)
	{
		time = 0.0f;
	}

	if ((time == 0.0f && id != 0) || (time == 1.0f && id != 1))
	{
		return false;
	}

	PCurveKey& key = it->second;

	key.time = time;
	key.value = value;
	key.in_tangent = in_tangent;
	key.out_tangent = out_tangent;

	update();

	return true;
}

bool ParamCurveBase::get_key(S32 id, SINGLE& time, SINGLE& value, SINGLE& in_tangent, SINGLE& out_tangent)
{
	const auto it = keys.find(id);

	if (it == keys.end())
	{
		return false;
	}

	time = it->second.time;
	value = it->second.value;
	in_tangent = it->second.in_tangent;
	out_tangent = it->second.out_tangent;

	return true;
}

// A key at one of the two ends replaces the key that is there (0 or 1).
S32 ParamCurveBase::add_key(SINGLE time, SINGLE value, SINGLE in_tangent, SINGLE out_tangent)
{
	if (time < 0.0f || time > 1.0f)
	{
		return -1;
	}

	S32 id = next_id;

	if (time == 0.0f)
	{
		id = 0;
		set_key(id, time, value, in_tangent, out_tangent);
	}
	else if (time == 1.0f)
	{
		id = 1;
		set_key(id, time, value, in_tangent, out_tangent);
	}
	else
	{
		keys[id] = PCurveKey{ time, value, in_tangent, out_tangent, id };

		do
		{
			next_id++;
		} while (next_id == -1 || next_id == 0 || next_id == 1);
	}

	update();

	return id;
}

bool ParamCurveBase::remove_key(S32 id)
{
	if (id == 0 || id == 1)
	{
		return false;
	}

	if (keys.erase(id) == 0)
	{
		return false;
	}

	update();

	return true;
}

U32 ParamCurveBase::get_num_keys(void)
{
	return (U32)keys.size();
}

S32 ParamCurveBase::get_key_id(U32 index)
{
	if (index < sorted_keys.size())
	{
		return sorted_keys[index].id;
	}

	return -1;
}

// (A table without steps is the start of the curve; the shipped code divides
// by zero.)
SINGLE ParamCurveBase::evaluate_step(S32 step, S32 num_steps)
{
	if (num_steps == 0)
	{
		return evaluate(0);
	}

	return evaluate((SINGLE)(step % num_steps) / num_steps);
}

//--------------------------------------------------------------------------//
// The curves through the keys themselves
//--------------------------------------------------------------------------//

// The curves are worked out in double precision, as the shipped code did on
// the floating point unit: the polynomials cancel badly near the keys, and in
// single precision a curve that ends at 0 would dip below it on the way.

// The Catmull-Rom spline interpolant for one dimension (see
// CRSpline::calculateCRSpline).
static SINGLE calculateCRSpline(DOUBLE p0, DOUBLE p1, DOUBLE p2, DOUBLE p3, DOUBLE t)
{
	const DOUBLE t2 = t * t;
	const DOUBLE t3 = t * t2;

	// Compressed matrix multiply:

	return (SINGLE)(((t3 * (-p0 + (p1 * 3) - (p2 * 3) + p3)) +
					 (t2 * ((p0 * 2) - (p1 * 5) + (p2 * 4) - p3)) +
					 (t  * (-p0 + p2)) +
					 (p1 * 2)) * 0.5);
}

struct CatmullRomPCurve : public ParamCurveBase
{
	SINGLE evaluate(SINGLE t) override;

	const char* get_name(void) override
	{
		return CLSID_CR_PCurve;
	}

	const char* get_description(void) override
	{
		return "CatmullRom";
	}
};

// The Catmull-Rom spline through the keys; the first and the last key stand
// in for their missing neighbours.
// As shipped: 0 in front of the first key and behind the last one.
SINGLE CatmullRomPCurve::evaluate(SINGLE t)
{
	for (size_t i = 0; i < sorted_keys.size(); i++)
	{
		const PCurveKey& key = sorted_keys[i];

		if (key.time > t)
		{
			if (i == 0)
			{
				break;
			}

			const PCurveKey& prev = sorted_keys[i - 1];

			const SINGLE p1 = prev.value;
			const SINGLE p2 = key.value;
			const SINGLE p0 = (i >= 2) ? sorted_keys[i - 2].value : p1;
			const SINGLE p3 = (i + 1 < sorted_keys.size()) ? sorted_keys[i + 1].value : p2;

			const SINGLE s = (SINGLE)(((DOUBLE)t - prev.time) / ((DOUBLE)key.time - prev.time));

			return calculateCRSpline(p0, p1, p2, p3, s);
		}
		else if (key.time == t)
		{
			return key.value;
		}
	}

	return 0;
}

struct ThornParamCurve : public CatmullRomPCurve
{
	const char* get_name(void) override
	{
		return CLSID_THORN_CR_PCurve;
	}

	const char* get_description(void) override
	{
		return "CatmullRom(non-negative)";
	}

protected:

	void update(void) override
	{
		ParamCurveBase::update();
		make_non_decreasing();
	}
};

struct LinearPCurve : public ParamCurveBase
{
	SINGLE evaluate(SINGLE t) override;

	const char* get_name(void) override
	{
		return CLSID_LinearPCurve;
	}

	const char* get_description(void) override
	{
		return "Linear";
	}
};

// Linear interpolation between the keys.
// As shipped: 0 in front of the first key and from the time of the last key
// on - the curve never arrives at its last value.
SINGLE LinearPCurve::evaluate(SINGLE t)
{
	for (size_t i = 0; i < sorted_keys.size(); i++)
	{
		const PCurveKey& key = sorted_keys[i];

		if (key.time > t)
		{
			if (i == 0)
			{
				break;
			}

			const PCurveKey& prev = sorted_keys[i - 1];

			const DOUBLE p1 = prev.value;
			const DOUBLE s = ((DOUBLE)t - prev.time) / ((DOUBLE)key.time - prev.time);

			return (SINGLE)(p1 + s * (key.value - p1));
		}
	}

	return 0;
}

struct ThornLPCurve : public LinearPCurve
{
	const char* get_name(void) override
	{
		return CLSID_ThornLPCurve;
	}

	const char* get_description(void) override
	{
		return "Linear(non-negative)";
	}

protected:

	void update(void) override
	{
		ParamCurveBase::update();
		make_non_decreasing();
	}
};

//--------------------------------------------------------------------------//
// The Hermite curves
//--------------------------------------------------------------------------//

// The shapes of the curves that are made of Hermite segments.
enum HermiteCurveType
{
	HCT_STEP = 0,
	HCT_LINEAR,
	HCT_RAMP_UP,
	HCT_RAMP_DOWN,
	HCT_SMOOTH,
	HCT_BUMP_OUT,
	HCT_BUMP_IN,
	HCT_FREE_FORM
};

// The slopes of a HermiteCurve at one of its keys.
struct HermiteTangent
{
	SINGLE	in;						// slope of the segment that ends here
	union
	{
		SINGLE	out;				// slope of the segment that starts here
		S32		step;				// -1: no interpolation, the value holds until the next key
	};
};

struct HermiteKey
{
	SINGLE			value;
	SINGLE			time;
	HermiteTangent	tangent;
};

// A curve of cubic Hermite segments between keys in time order.
struct HermiteCurve
{
	std::vector<HermiteKey> keys;

	// Gives every segment of the curve the tangents of one of the fixed shapes.
	void set_tangents(HermiteCurveType type);

	// Inserts a key at its place in time.
	void add_key(const HermiteKey& key);

	// The value of the curve at t; outside of the keys it is the value of the
	// first / last key.
	SINGLE evaluate(SINGLE t) const;
};

static const SINGLE MIN_KEY_DISTANCE = 0.0001f;

void HermiteCurve::set_tangents(HermiteCurveType type)
{
	for (size_t i = 1; i < keys.size(); i++)
	{
		HermiteKey& p0 = keys[i - 1];
		HermiteKey& p1 = keys[i];

		DOUBLE dt = (DOUBLE)p1.time - p0.time;
		const DOUBLE dv = (DOUBLE)p1.value - p0.value;

		if (dt < MIN_KEY_DISTANCE)
		{
			dt = MIN_KEY_DISTANCE;
		}

		switch (type)
		{
		case HCT_STEP:
			p0.tangent.step = -1;
			break;

		case HCT_LINEAR:
			p0.tangent.out = p1.tangent.in = (SINGLE)(dv / dt);
			break;

		case HCT_SMOOTH:
			p0.tangent.out = 0;
			p1.tangent.in = 0;
			break;

		case HCT_BUMP_OUT:
			if (p0.value > p1.value)
			{
				p0.tangent.out = 0;
				p1.tangent.in = (SINGLE)(dv / (dt * 0.5));
			}
			else
			{
				p0.tangent.out = (SINGLE)(dv / (dt * 0.5));
				p1.tangent.in = 0;
			}
			break;

		case HCT_BUMP_IN:
			if (!(p0.value < p1.value))
			{
				p0.tangent.out = (SINGLE)(dv / (dt * 0.5));
				p1.tangent.in = 0;
				break;
			}

			// a rising segment: as HCT_RAMP_UP
			[[fallthrough]];

		case HCT_RAMP_UP:
			p0.tangent.out = 0;
			p1.tangent.in = (SINGLE)(dv / (dt * 0.5));
			break;

		case HCT_RAMP_DOWN:
			p0.tangent.out = (SINGLE)(dv / (dt * 0.5));
			p1.tangent.in = 0;
			break;

		case HCT_FREE_FORM:
			break;
		}
	}
}

void HermiteCurve::add_key(const HermiteKey& key)
{
	size_t i;

	for (i = 0; i < keys.size(); i++)
	{
		if (key.time <= keys[i].time)
		{
			break;
		}
	}

	keys.insert(keys.begin() + i, key);
}

// The cubic Hermite interpolant between two keys.
static SINGLE calculateHermite(const HermiteKey& p0, const HermiteKey& p1, SINGLE t)
{
	if (p1.time == t)
	{
		return p1.value;
	}

	if (p0.tangent.step == -1)
	{
		return p0.value;
	}

	const DOUBLE dt = (DOUBLE)p1.time - p0.time;
	const DOUBLE s = ((DOUBLE)t - p0.time) / dt;
	const DOUBLE s2 = s * s;
	const DOUBLE s3 = s * s2;

	// the Hermite basis functions

	const DOUBLE h00 = 2 * s3 - 3 * s2 + 1;
	const DOUBLE h01 = 3 * s2 - 2 * s3;
	const DOUBLE h10 = s3 - 2 * s2 + s;
	const DOUBLE h11 = s3 - s2;

	DOUBLE result = h10 * p0.tangent.out * dt;

	result += h11 * p1.tangent.in * dt;
	result += h00 * p0.value;
	result += h01 * p1.value;

	return (SINGLE)result;
}

SINGLE HermiteCurve::evaluate(SINGLE t) const
{
	if (keys.empty())
	{
		return 0;
	}

	const S32 last = (S32)keys.size() - 1;

	if (last == 0)
	{
		return keys[0].value;
	}

	const SINGLE first_time = keys[0].time;
	const SINGLE last_time = keys[last].time;

	if (t < first_time)
	{
		return keys[0].value;
	}

	if (t > last_time)
	{
		return keys[last].value;
	}

	// guess the segment, then search from there

	S32 key = std::clamp((S32)(((DOUBLE)t - first_time) / ((DOUBLE)last_time - first_time) * last), 0, last);
	S32 p0;

	if (keys[key].time > t)
	{
		while (key > 0)
		{
			if (keys[key].time < t)
			{
				break;
			}

			key--;
		}

		p0 = key;
	}
	else
	{
		while (key <= last)
		{
			if (keys[key].time > t)
			{
				break;
			}

			key++;
		}

		p0 = key - 1;
	}

	// (also the case of the last key, which has no key behind it)
	if (keys[p0].time == t || p0 >= last)
	{
		return keys[p0].value;
	}

	return calculateHermite(keys[p0], keys[p0 + 1], t);
}

struct SmoothPCurve : public ParamCurveBase
{
	explicit SmoothPCurve(HermiteCurveType _type = HCT_SMOOTH) : type(_type)
	{
		SmoothPCurve::update();
	}

	SINGLE evaluate(SINGLE t) override
	{
		return curve.evaluate(t);
	}

	const char* get_name(void) override
	{
		return CLSID_Smooth_PCurve;
	}

	const char* get_description(void) override
	{
		return "Smooth";
	}

protected:

	void update(void) override;

	HermiteCurveType	type;
	HermiteCurve		curve;
};

// The Hermite curve is built again from the keys.
void SmoothPCurve::update(void)
{
	ParamCurveBase::update();

	curve.keys.clear();

	for (const auto& entry : keys)
	{
		const PCurveKey& pkey = entry.second;
		HermiteKey hkey;

		hkey.value = pkey.value;
		hkey.time = pkey.time;
		hkey.tangent.in = pkey.in_tangent;
		hkey.tangent.out = pkey.out_tangent;

		curve.add_key(hkey);
	}

	curve.set_tangents(type);
}

struct StepPCurve : public SmoothPCurve
{
	StepPCurve(void) : SmoothPCurve(HCT_STEP)
	{
	}

	const char* get_name(void) override
	{
		return CLSID_Step_PCurve;
	}

	const char* get_description(void) override
	{
		return "Step";
	}
};

// (The second "LinearPCurve".)
struct HermiteLinearPCurve : public SmoothPCurve
{
	HermiteLinearPCurve(void) : SmoothPCurve(HCT_LINEAR)
	{
	}

	const char* get_name(void) override
	{
		return CLSID_LinearPCurve;
	}

	const char* get_description(void) override
	{
		return "Linear";
	}
};

struct RampUpPCurve : public SmoothPCurve
{
	RampUpPCurve(void) : SmoothPCurve(HCT_RAMP_UP)
	{
	}

	const char* get_name(void) override
	{
		return CLSID_RampUp_PCurve;
	}

	const char* get_description(void) override
	{
		return "Ramp Up";
	}
};

struct RampDownPCurve : public SmoothPCurve
{
	RampDownPCurve(void) : SmoothPCurve(HCT_RAMP_DOWN)
	{
	}

	const char* get_name(void) override
	{
		return CLSID_RampDown_PCurve;
	}

	const char* get_description(void) override
	{
		return "Ramp Down";
	}
};

struct BumpOutPCurve : public SmoothPCurve
{
	BumpOutPCurve(void) : SmoothPCurve(HCT_BUMP_OUT)
	{
	}

	const char* get_name(void) override
	{
		return CLSID_BumpOut_PCurve;
	}

	const char* get_description(void) override
	{
		return "Bump Out";
	}
};

struct BumpInPCurve : public SmoothPCurve
{
	BumpInPCurve(void) : SmoothPCurve(HCT_BUMP_IN)
	{
	}

	const char* get_name(void) override
	{
		return CLSID_BumpIn_PCurve;
	}

	const char* get_description(void) override
	{
		return "Bump In";
	}
};

struct FreeFormPCurve : public SmoothPCurve
{
	FreeFormPCurve(void) : SmoothPCurve(HCT_FREE_FORM)
	{
	}

	const char* get_name(void) override
	{
		return CLSID_FreeForm_PCurve;
	}

	const char* get_description(void) override
	{
		return "Free Form";
	}
};

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//
//
// DllMain (THORN/DllMain.cpp) calls these registration hooks.

// Factories registered with DACOM; retained so Shutdown can unregister them.
struct RegisteredCurve
{
	IComponentFactory*	factory;
	const char*			clsid;
};

static std::vector<RegisteredCurve> g_curveFactories;

template <class Curve>
static void register_curve(ICOManager* DACOM, const char* clsid)
{
	IComponentFactory* factory = new DAComponentFactory<DAComponent<Curve>, AGGDESC>(clsid);

	if (DACOM->RegisterComponent(factory, clsid, DACOM_LOW_PRIORITY) == GR_OK)
	{
		g_curveFactories.push_back({ factory, clsid });
	}
	else
	{
		GENERAL_WARNING(TEMPSTR("ParamCurve: DllMain: unable to register %s component!\n", clsid));
	}

	// The manager keeps its own reference.
	factory->Release();
}

extern "C"
{
	/*
	 * Registers the parameter curve component factories with the component
	 * manager, in the order of the shipped DLL.
	 */
	void Register_ParamCurve()
	{
		ICOManager* DACOM = DACOM_Acquire();
		if (DACOM == nullptr)
		{
			GENERAL_WARNING("register_param_curve_components: unable to get DACOM!\n");
			return;
		}

		register_curve<CatmullRomPCurve>(DACOM, CLSID_CR_PCurve);
		register_curve<ThornParamCurve>(DACOM, CLSID_THORN_CR_PCurve);
		register_curve<LinearPCurve>(DACOM, CLSID_LinearPCurve);
		register_curve<ThornLPCurve>(DACOM, CLSID_ThornLPCurve);
		register_curve<SmoothPCurve>(DACOM, CLSID_Smooth_PCurve);
		register_curve<StepPCurve>(DACOM, CLSID_Step_PCurve);
		register_curve<HermiteLinearPCurve>(DACOM, CLSID_LinearPCurve);
		register_curve<RampUpPCurve>(DACOM, CLSID_RampUp_PCurve);
		register_curve<RampDownPCurve>(DACOM, CLSID_RampDown_PCurve);
		register_curve<BumpOutPCurve>(DACOM, CLSID_BumpOut_PCurve);
		register_curve<BumpInPCurve>(DACOM, CLSID_BumpIn_PCurve);
		register_curve<FreeFormPCurve>(DACOM, CLSID_FreeForm_PCurve);
	}

	/*
	 * Unregisters the parameter curve component factories.
	 */
	void Shutdown_ParamCurve()
	{
		for (auto it = g_curveFactories.rbegin(); it != g_curveFactories.rend(); ++it)
		{
			UnregisterComponentFactory(DACOM_LIBRARY_NAME, it->factory, it->clsid);
		}

		g_curveFactories.clear();
	}
}
