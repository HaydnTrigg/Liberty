#pragma once

#ifndef WEAPONMODDB_H
#define WEAPONMODDB_H

/*
 * WeaponModDB.h
 *
 * Private to Common.dll: the [WeaponType] database of weapon_equip.ini (how
 * much damage a weapon type does to a shield type), loaded and released by
 * DataConfig's startup / shutdown.
 */

struct ID_String;

// Returns 0.
int WeaponModDB_load(const char* file_name);
void WeaponModDB_destroy();

// The modifier of a weapon type against a shield type (the shield
// generator archetype's shield_type); 1 when either is not listed.
float WeaponModDB_get_modifier(const ID_String& weapon_type, const ID_String& shield_type);

#endif // WEAPONMODDB_H
