#pragma once

#ifndef HTMLTEXT_H
#define HTMLTEXT_H

#include "DebugLib.h"
#include "IHTML.h"

#include <string>

/*
 * HTMLText.h
 *
 * The DACOM "HTMLText" component: a piece of text in an HTML document (see
 * IHTML.h). A plain DACOM component (the IDAComponent plumbing is supplied
 * by the DAComponent<> wrapper); the registration hooks are
 * Register_/Shutdown_HTMLText in HTMLText.cpp.
 */

struct HTMLText : public IHTMLText
{
	BEGIN_DACOM_MAP_INBOUND(HTMLText)
	DACOM_INTERFACE_ENTRY2(IID_IHTMLText, IHTMLText)
	DACOM_INTERFACE_ENTRY2(IID_IHTMLNode, IHTMLNode)
	DACOM_INTERFACE_ENTRY2(IID_IDAComponent, IHTMLText)
	END_DACOM_MAP()

	// Called by the DACOM factory immediately after construction.
	GENRESULT init(DACOMDESC* desc);

	// *** IHTMLNode methods ***

	DEFMETHOD(Write)(ICharStream* stream) override;
	DEFMETHOD(GetLength)(U32* length) override;

	// *** IHTMLText methods ***

	DEFMETHOD(SetText)(const C8* text) override;

protected:

	std::string text;
};

/*
 * Component registration hooks, invoked from debuglib.dll's entry point
 * (DllMain.cpp). DEBUGLIB_DEC is the host module's export/import decoration.
 */
extern "C"
{
	DEBUGLIB_DEC void Register_HTMLText();
	DEBUGLIB_DEC void Shutdown_HTMLText();
}

#endif // HTMLTEXT_H
