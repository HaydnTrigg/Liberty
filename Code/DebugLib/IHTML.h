#pragma once

#ifndef IHTML_H
#define IHTML_H

#include <DACOM.h>

#include "ICharStream.h"

/*
 * IHTML.h
 *
 * Public DACOM interfaces of the HTML document components of debuglib.dll:
 * the building blocks a request handler of the HTTP server (IHTTP.h) puts a
 * page together from, and writes to the stream of the request.
 *
 * The original header did not ship; the interface names are the ones the DLL
 * answers to, the method names go by what the methods do.
 */

#define CLSID_HTMLGenericTag	"HTMLGenericTag"
#define CLSID_HTMLText			"HTMLText"

//--------------------------------------------------------------------------//
// IHTMLNode
//--------------------------------------------------------------------------//

#define IID_IHTMLNode DACOM_MAKE_IID("IHTMLNode")
DACOM_INTERFACE(IHTMLNode, IID_IHTMLNode);

// Anything that can be written into an HTML document.
struct DACOM_NO_VTABLE IHTMLNode : public IDAComponent
{
	// Writes the node to the stream. Fails when the stream does not take
	// all of it.
	DEFMETHOD(Write)(ICharStream* stream) = 0;

	// The number of characters Write() writes (what a "Content-Length"
	// header wants to know).
	DEFMETHOD(GetLength)(U32* length) = 0;
};

//--------------------------------------------------------------------------//
// IHTMLTag
//--------------------------------------------------------------------------//

#define IID_IHTMLTag DACOM_MAKE_IID("IHTMLTag")
DACOM_INTERFACE(IHTMLTag, IID_IHTMLTag);

// An element with its children:
//
//		<name attribute="value" ... >
//		children
//		</name>
//
// The attributes are written in the order of their names. Nothing is
// escaped.
struct DACOM_NO_VTABLE IHTMLTag : public IHTMLNode
{
	// Appends a node to the children. The tag keeps a reference to it.
	DEFMETHOD(AddChild)(IHTMLNode* child) = 0;

	// As shipped, not implemented.
	DEFMETHOD(RemoveChild)(IHTMLNode* child) = 0;

	DEFMETHOD(SetName)(const C8* name) = 0;

	// Adds an attribute, or changes its value. As shipped, an attribute can
	// not be taken away again: a NULL value is not implemented.
	DEFMETHOD(SetAttribute)(const C8* attribute, const C8* value) = 0;
};

//--------------------------------------------------------------------------//
// IHTMLText
//--------------------------------------------------------------------------//

#define IID_IHTMLText DACOM_MAKE_IID("IHTMLText")
DACOM_INTERFACE(IHTMLText, IID_IHTMLText);

// A piece of text, written as it is.
struct DACOM_NO_VTABLE IHTMLText : public IHTMLNode
{
	DEFMETHOD(SetText)(const C8* text) = 0;
};

#endif // IHTML_H
