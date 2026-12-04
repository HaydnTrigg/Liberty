#pragma once

#ifndef LANCER_CMN_ALELIB_H
#define LANCER_CMN_ALELIB_H

#include <Common/CacheString.h>

/*
 * cmn/ALELib.h
 *
 * The register of the loaded Alchemy effect libraries (.ale files): a file is
 * read into DALib::Alchemy (its nodes) and DALib::FxEffectLibrary (its
 * effects) once and gets an id; loading it again only counts a reference.
 * The visual effects (cmn/VisEffectArch.h) load and release their libraries
 * here; the client shuts the register down at exit.
 */

namespace ALELib
{
	// The library's id (-1: no file, or it could not be read). The files are
	// told apart by name, without case.
	int Load(const UniqueCacheString& file);

	// One reference less; the references left (-1: no library of that id).
	// The library stays loaded at 0.
	int Release(int id);

	// Warns of every library still referenced and empties the register; the
	// number of those libraries.
	int Shutdown();
}

#endif // LANCER_CMN_ALELIB_H
