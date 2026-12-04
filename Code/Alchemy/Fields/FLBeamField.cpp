#include "Fields/FLBeamField.h"

/*
 * FLBeamField.cpp
 *
 * The "FLBeamField" class (FLBeamField.h).
 */

GENRESULT FLBeamField::clone(IFxNode** copy)
{
	DAComponent<FLBeamField>* node = new DAComponent<FLBeamField>;
	node->copy_from(*this);
	*copy = node;
	return GR_OK;
}

void RegisterFLBeamField()
{
	FxRegisterClass<FLBeamField>("FLBeamField");
}
