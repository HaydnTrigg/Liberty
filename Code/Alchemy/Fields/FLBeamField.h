#pragma once

#ifndef FLBEAMFIELD_H
#define FLBEAMFIELD_H

#include "ALIL/ImpFxField.h"

/*
 * FLBeamField.h
 *
 * "FLBeamField": Freelancer's beam field. It has no properties of its own
 * (the class-less field property set) and does nothing to the particles it
 * is given. (FLBeamField.cpp)
 */

class FLBeamField : public ImpFxField
{
public:
	// IFxNode
	GENRESULT DACOM_API clone(IFxNode** copy) override;

	// IFxField
	GENRESULT DACOM_API prepare(IFxAppearance* appearance) override { return GR_OK; }
	GENRESULT DACOM_API affect(FxParticleMotion* particle, float* particleAge) override { return GR_OK; }
};

#endif // FLBEAMFIELD_H
