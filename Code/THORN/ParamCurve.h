#pragma once

#ifndef PARAMCURVE_H
#define PARAMCURVE_H

#include <DACOM.h>

/*
 * ParamCurve.h
 *
 * IParamCurve: the parameter curve components of thorn.dll. A parameter curve
 * maps the normalized time of a script event (0 ... 1) to how far the event
 * has progressed; it is a list of keys { time, value, in tangent, out
 * tangent }. The keys with the ids 0 and 1 always exist (time 0 and time 1).
 *
 * A curve is created with an AGGDESC whose interface name is the CLSID of the
 * curve; what comes back is the IParamCurve. That is what the script reader
 * does for the "param_curve" of an event:
 *
 *	param_curve = { CLSID = "...", points = { { time, value, in, out }, ... } }
 *
 * The components, by CLSID (which is also what get_name returns) and by what
 * get_description returns:
 *
 *	"CatmullRomPCurve"		"CatmullRom"
 *	"ThornParamCurve"		"CatmullRom(non-negative)"
 *	"LinearPCurve"			"Linear"
 *	"ThornLPCurve"			"Linear(non-negative)"
 *	"SmoothPCurve"			"Smooth"
 *	"StepPCurve"			"Step"
 *	"RampUpPCurve"			"Ramp Up"
 *	"RampDownPCurve"		"Ramp Down"
 *	"BumpOutPCurve"			"Bump Out"
 *	"BumpInPCurve"			"Bump In"
 *	"FreeFormPCurve"		"Free Form"
 *
 * The interface is not part of the Conquest tree. The slot order and the
 * argument lists are those of the shipped DLL; the method names other than
 * get_name / get_description are not known and follow what the methods do.
 */

#define CLSID_CR_PCurve			"CatmullRomPCurve"
#define CLSID_THORN_CR_PCurve	"ThornParamCurve"
#define CLSID_LinearPCurve		"LinearPCurve"
#define CLSID_ThornLPCurve		"ThornLPCurve"
#define CLSID_Smooth_PCurve		"SmoothPCurve"
#define CLSID_Step_PCurve		"StepPCurve"
#define CLSID_RampUp_PCurve		"RampUpPCurve"
#define CLSID_RampDown_PCurve	"RampDownPCurve"
#define CLSID_BumpOut_PCurve	"BumpOutPCurve"
#define CLSID_BumpIn_PCurve		"BumpInPCurve"
#define CLSID_FreeForm_PCurve	"FreeFormPCurve"

// The methods are plain member functions (thiscall), not DACOM_API, as shipped.
#define IID_IParamCurve DACOM_MAKE_IID("IParamCurve")
struct IParamCurve : public IDAComponent
{
	// the value of the curve at t (0 ... 1)
	virtual SINGLE evaluate(SINGLE t) = 0;

	// changes a key; the keys 0 and 1 keep their times (0 and 1). false: no
	// such key, or the time is one of the two ends
	virtual bool set_key(S32 id, SINGLE time, SINGLE value, SINGLE in_tangent, SINGLE out_tangent) = 0;

	virtual bool get_key(S32 id, SINGLE& time, SINGLE& value, SINGLE& in_tangent, SINGLE& out_tangent) = 0;

	// returns the id of the new key (time 0 and time 1 set the keys 0 and 1),
	// -1 if time is out of range
	virtual S32 add_key(SINGLE time, SINGLE value, SINGLE in_tangent, SINGLE out_tangent) = 0;

	// the keys 0 and 1 cannot be removed
	virtual bool remove_key(S32 id) = 0;

	virtual U32 get_num_keys(void) = 0;

	// the id of the index'th key in time order, -1 if there is none
	virtual S32 get_key_id(U32 index) = 0;

	// the CLSID of the component
	virtual const char* get_name(void) = 0;

	// what an editor shows
	virtual const char* get_description(void) = 0;

	// the curve as a table of num_steps values: the value at
	// (step % num_steps) / num_steps
	virtual SINGLE evaluate_step(S32 step, S32 num_steps) = 0;
};

#endif // PARAMCURVE_H
