#pragma once

#ifndef FXNODELIBRARY_H
#define FXNODELIBRARY_H

#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <map>

#include "AlchemyInternal.h"
#include "ALIL/ImpFxUtil.h"

/*
 * FxNodeLibrary.h
 *
 * The node library: the prototype nodes of the loaded .ale files by the hash
 * of their name (FxCrc). Effects make their nodes as clones of them
 * (create_node). FxNodeLibraryImp<I> implements the IFxNodeLibrary methods on
 * the interface I; the "FxNodeLibrary" component is the library on its own,
 * the "Alchemy" component (Alchemy.h) a library as well. (FxNodeLibrary.cpp)
 *
 * The library holds a reference to each node and keeps them, in the order
 * they were added, in a list through the nodes' own sibling links (library
 * nodes are never part of a node tree, so the links are free).
 *
 * The section "AlchemyNodeLibrary" of an .ale file (a directory holding one
 * file of the same name):
 *
 *   float version (1.1; 1.0 files are read as well), int node count, then per
 *   node its class name (a library string, FxFileUtil.h) and its properties,
 *   each a u16 type (bit 15 holds a bool's value), a u32 key and the value,
 *   ended by a u16 0:
 *
 *   bool         in the type word
 *   int, float   4 bytes
 *   string       a library string
 *   blend        2 x u32
 *   ramp         u8 easing, u8 count, count x {f32 time, value} (f32 / 3 x f32)
 *   animated     f32 default, u16 extrapolation, u16 count,
 *                count x {f32 time, f32 value, f32 slope in, f32 slope out}
 *   ramp of curves  (1.1) u8 easing, u8 count, count x {f32 parameter, curve};
 *                (1.0) one curve, at parameter 0
 *   transform    3 x i8 order, u8 flags; with bit 7 of the flags its nine
 *                channels, each a ramp of animated curves
 *
 * Version 1.0 files store the curve types 0x100 - 0x102 where 1.1 has the
 * ramps of curves 0x200 - 0x202.
 */

typedef std::map<U32, COMPTR<IFxNode>> FxNodeMap;

template <class Interface>
class FxNodeLibraryImp : public Interface
{
public:
	FxNodeLibraryImp()
	{
	}

	~FxNodeLibraryImp()
	{
		clear_nodes();
	}

	// IFxNodeLibrary
	// The nodes of the section "AlchemyNodeLibrary" added to the library
	// (GR_FILE_ERROR when it cannot be opened; else the result of the last
	// node: a node that cannot be made ends the reading).
	GENRESULT DACOM_API read(IFileSystem* fileSystem) override;
	GENRESULT DACOM_API write(IFileSystem* fileSystem) override;
	U32 DACOM_API name_hash(const char* name) override
	{
		return FxCrc(name);
	}
	// Names the node and adds it; GR_OK without adding it when the name's hash
	// is taken ("Different name generates same Hash value!!" when by another
	// name).
	GENRESULT DACOM_API add(const char* name, IFxNode* node, U32* hash) override;
	GENRESULT DACOM_API remove(U32 hash) override;
	GENRESULT DACOM_API visit(IFxNodeLibrary::NODEPROC visitor, void* context) override;
	GENRESULT DACOM_API clear_nodes() override;
	// The name, or "<name>#<n><extension>" with the lowest free n, in a buffer
	// the next call overwrites.
	GENRESULT DACOM_API make_unique_name(const char* name, const char** unique) override;
	GENRESULT DACOM_API create_node(U32 hash, IFxNode** node) override;
	GENRESULT DACOM_API get_node(U32 hash, IFxNode** node) override;

private:
	// The order list.
	void append(IFxNode* node);
	void unlink(IFxNode* node);

	FxNodeMap nodes;
	IFxNode* first = nullptr;
	IFxNode* last = nullptr;
};

// The members are defined in FxNodeLibrary.cpp for the two libraries.
extern template class FxNodeLibraryImp<IFxNodeLibrary>;
extern template class FxNodeLibraryImp<IAlchemy>;

/*
 * The "FxNodeLibrary" component: the node library on its own.
 */
class FxNodeLibrary : public FxNodeLibraryImp<IFxNodeLibrary>
{
public:
	BEGIN_DACOM_MAP_INBOUND(FxNodeLibrary)
	DACOM_INTERFACE_ENTRY2(IID_IFxNodeLibrary, IFxNodeLibrary)
	DACOM_INTERFACE_ENTRY2(IID_IDAComponent, IFxNodeLibrary)
	END_DACOM_MAP()

	GENRESULT init(const DACOMDESC* descriptor)
	{
		clear_nodes();
		return GR_OK;
	}
};

/*
 * The unique name of the node and effect libraries: the name itself while
 * taken(hash) is false for its hash (FxCrc), else "<stem>#<n><extension>"
 * with the lowest n above the name's own "#<n>" that is free, written to
 * buffer (256 characters). The extension is the name from its last '.', the
 * stem the name before it up to its last '#'; both are cut short so that the
 * unique name fits the buffer.
 */
template <class Taken>
const char* FxMakeUniqueName(const char* name, char* buffer, Taken taken)
{
	char stem[256];
	char extension[32];
	int number = 0;

	while (taken(FxCrc(name)))
	{
		if (number == 0)
		{
			const char* dot = strrchr(name, '.');
			const int length = (dot != nullptr) ? static_cast<int>(dot - name) : static_cast<int>(strlen(name));
			// Room for "#<n>" (12) and the extension.
			snprintf(stem, sizeof(stem) - sizeof(extension) - 12, "%.*s", length, name);
			snprintf(extension, sizeof(extension), "%s", (dot != nullptr) ? dot : "");
			char* mark = strrchr(stem, '#');
			if (mark != nullptr)
			{
				*mark = 0;
				number = atoi(mark + 1);
			}
		}
		sprintf(buffer, "%s#%d%s", stem, ++number, extension);
		name = buffer;
	}
	return name;
}

#endif // FXNODELIBRARY_H
