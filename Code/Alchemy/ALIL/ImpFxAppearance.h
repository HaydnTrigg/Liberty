#pragma once

#ifndef IMPFXAPPEARANCE_H
#define IMPFXAPPEARANCE_H

#include <vector>

#include "ALIL/ImpFxNode.h"
#include "ALIL/ImpFxPool.h"
#include "ALIL/ImpFxDrawContext.h"
#include "ALIL/ImpFxTexInfo.h"

/*
 * ImpFxAppearance.h
 *
 * The base of the appearance classes (FLBeam, FLDust, FxBasic, FxMesh,
 * FxOriented, FxParticle, FxPerp, FxRect): the fields attached to the
 * appearance and the emission protocol that passes new particles through
 * them, and the property set every appearance's set derives from.
 * (ImpFxAppearance.cpp)
 */

#define FXKEY_BASICAPP_LODCURVE		0x0C53B008	// "BasicApp_LODCurve"

// The node's properties and BasicApp_LODCurve: a single ramp, by default the
// constant 1.
class ImpFxAppearancePropertySet : public ImpFxNodePropertySet
{
public:
	ImpFxAppearancePropertySet();

	GENRESULT DACOM_API get_ramp_single_ramp(U32 key, IRampSingleRamp** value) override;
	// As shipped: the node's rows only; BasicApp_LODCurve is not reported.
	GENRESULT DACOM_API enumerate(ENUMPROC callback, void* context) override;

	COMPTR<IRampSingleRamp> lodCurve;	// BasicApp_LODCurve
};

class ImpFxAppearance : public ImpFxNode<IFxAppearance>
{
public:
	BEGIN_DACOM_MAP_INBOUND(ImpFxAppearance)
	DACOM_INTERFACE_ENTRY2(IID_IFxAppearance, IFxAppearance)
	DACOM_INTERFACE_ENTRY2(IID_IFxNode, IFxAppearance)
	DACOM_INTERFACE_ENTRY2(IID_IDAComponent, IFxAppearance)
	END_DACOM_MAP()

	ImpFxAppearance()
	{
		kindAppearance = 1;
	}

	// The node's property set and the attached fields of another appearance
	// (a clone's start).
	void copy_from(const ImpFxAppearance& other);

	// IFxNode
	int DACOM_API get_class_id() override { return 100; }

	// IFxAppearance
	GENRESULT DACOM_API begin_batch(int vertexCount, int indexCount) override { return GR_OK; }
	GENRESULT DACOM_API submit_batch() override { return GR_OK; }
	GENRESULT DACOM_API append_to_batch() override { return GR_OK; }
	GENRESULT DACOM_API reserved() override { return GR_NOT_IMPLEMENTED; }
	GENRESULT DACOM_API attach_field(IFxField* field) override;
	GENRESULT DACOM_API detach_field(IFxField* field) override;
	// prepare(this) of every field.
	GENRESULT DACOM_API begin_emission() override;
	// The particle through every field's affect (on a copy): GR_GENERIC when
	// its life span is below 0.01 or a field moves its age beyond it, else
	// GR_OK. The appearances call it before they make the particle.
	GENRESULT DACOM_API admit_particle(const FxParticleMotion* motion, float age, float lifeSpan) override;
	GENRESULT DACOM_API emit_particle(const FxParticleMotion* motion, float age, float lifeSpan) override { return GR_OK; }
	// end_pass of every field.
	GENRESULT DACOM_API end_emission() override;
	GENRESULT DACOM_API add_emitter() override
	{
		++emitters;
		return GR_OK;
	}
	GENRESULT DACOM_API remove_emitter() override
	{
		--emitters;
		return GR_OK;
	}
	GENRESULT DACOM_API get_vertex_count(int* count) override
	{
		*count = 0;
		return GR_OK;
	}
	GENRESULT DACOM_API get_index_count(int* count) override
	{
		*count = 0;
		return GR_OK;
	}
	GENRESULT get_field_count(int* count) override
	{
		*count = static_cast<int>(fields.size());
		return GR_OK;
	}
	// ("Index range over." for an index out of range)
	GENRESULT get_field(int index, IFxField** field) override;

	std::vector<COMPTR<IFxField>> fields;		// the attached fields
	ImpFxAppearancePropertySet* appearanceProperties = nullptr;	// the property set (the class's own type)
	int emitters = 0;							// the emitters bound to it (add_emitter / remove_emitter)

	// The links of the batch queue the appearance is in (IAlchemy::add_to_batch).
	ImpFxAppearance* batchPrevious = nullptr;
	ImpFxAppearance* batchNext = nullptr;
};

#endif // IMPFXAPPEARANCE_H
