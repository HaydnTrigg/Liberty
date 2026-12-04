#pragma once

#ifndef LANCER_PRODUCT_H
#define LANCER_PRODUCT_H

/*
 * Product.h
 *
 * The names under which the game client presents itself: its configuration
 * file and section, its window, its registry key, its single-instance mutex
 * and the captions of its error boxes. Liberty renamed them from
 * "Freelancer"; the registry key stays under Microsoft Games\Freelancer so
 * that it sits next to the original game's.
 *
 * PRODUCT_NAME is also the section of the configuration file the client and
 * the list server settings are read from ([Liberty] in Liberty.ini): the
 * name and the file have to agree, or the client finds no data path and
 * hangs on a black screen.
 */

// The configuration file's section, the window's class and title, the name
// of the global id maker.
inline constexpr char PRODUCT_NAME[] = "Liberty";

// The configuration file, next to the program.
inline constexpr char PRODUCT_INI_FILE[] = "Liberty.ini";

// The game's key under HKEY_CURRENT_USER (the license agreement, the
// character and server tables, the multiplayer logins).
inline constexpr char PRODUCT_REGISTRY_KEY[] = "Software\\Microsoft\\Microsoft Games\\Freelancer\\Liberty";

// The texts of the client's messages that name it.
inline constexpr char PRODUCT_CONFIG_ERROR[] = "%s(%d) : *** ERROR: Unable to read Liberty config file (%s)";
inline constexpr char PRODUCT_ENVIRONMENT_ERROR[] = "ComputeInitialEnvironment() failed - exiting Liberty";
inline constexpr char PRODUCT_KEYMAP_HEADER[] = "; Liberty - User Key Commands\n";
inline constexpr wchar_t PRODUCT_ERROR_TITLE[] = L"Liberty Encountered an Error";
inline constexpr wchar_t PRODUCT_FATAL_CAPTION[] = L"Liberty Fatal Error";
inline constexpr wchar_t PRODUCT_FATAL_MESSAGE[] = L"Liberty has encountered a fatal error and will now terminate.\n";
inline constexpr wchar_t PRODUCT_WARNING_CAPTION[] = L"Liberty Critical Warning";
inline constexpr wchar_t PRODUCT_WARNING_MESSAGE[] = L"Liberty has encountered an unknown issue.\n";

#endif // LANCER_PRODUCT_H
