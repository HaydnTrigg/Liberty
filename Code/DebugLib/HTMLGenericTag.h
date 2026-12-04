#pragma once

#ifndef HTMLGENERICTAG_H
#define HTMLGENERICTAG_H

#include "DebugLib.h"
#include "IHTML.h"

#include <TSmartPointer.h>		// COMPTR

#include <list>
#include <map>
#include <string>

/*
 * HTMLGenericTag.h
 *
 * The DACOM "HTMLGenericTag" component: an HTML element of any name, with
 * its attributes and the nodes inside it (see IHTML.h). A plain DACOM
 * component (the IDAComponent plumbing is supplied by the DAComponent<>
 * wrapper); the registration hooks are Register_/Shutdown_HTMLGenericTag in
 * HTMLGenericTag.cpp.
 */

struct HTMLGenericTag : public IHTMLTag
{
	BEGIN_DACOM_MAP_INBOUND(HTMLGenericTag)
	DACOM_INTERFACE_ENTRY2(IID_IHTMLTag, IHTMLTag)
	DACOM_INTERFACE_ENTRY2(IID_IHTMLNode, IHTMLNode)
	DACOM_INTERFACE_ENTRY2(IID_IDAComponent, IHTMLTag)
	END_DACOM_MAP()

	// Called by the DACOM factory immediately after construction.
	GENRESULT init(DACOMDESC* desc);

	// *** IHTMLNode methods ***

	DEFMETHOD(Write)(ICharStream* stream) override;
	DEFMETHOD(GetLength)(U32* length) override;

	// *** IHTMLTag methods ***

	DEFMETHOD(AddChild)(IHTMLNode* child) override;
	DEFMETHOD(RemoveChild)(IHTMLNode* child) override;
	DEFMETHOD(SetName)(const C8* name) override;
	DEFMETHOD(SetAttribute)(const C8* attribute, const C8* value) override;

protected:

	// Puts the two tags together again, after the name or an attribute has
	// changed.
	void buildTags(void);

	std::map<std::string, std::string>	attributes;
	std::list<COMPTR<IHTMLNode>>		children;
	std::string							name;
	std::string							openTag;		// "<name attribute="value" ... >\n"
	std::string							closeTag;		// "</name>\n"
};

/*
 * Component registration hooks, invoked from debuglib.dll's entry point
 * (DllMain.cpp). DEBUGLIB_DEC is the host module's export/import decoration.
 */
extern "C"
{
	DEBUGLIB_DEC void Register_HTMLGenericTag();
	DEBUGLIB_DEC void Shutdown_HTMLGenericTag();
}

#endif // HTMLGENERICTAG_H
