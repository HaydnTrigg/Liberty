#pragma once

#ifndef CONTENT_PERSONALITIES_H
#define CONTENT_PERSONALITIES_H

#include <Common/ID_String.h>
#include <Common/INI_Reader.h>
#include <Common/Personality.h>

/*
 * Personalities.h
 *
 * The readers of the [<Block>] sections of the pilot files (Blocks.cpp):
 * each reads the keys of one section into the pub::AI::Personality block of
 * its kind and the section's nickname. The pilot loader (Pilots.cpp) keeps
 * the blocks by nickname.
 */

void ReadEvadeDodgeBlock(INI_Reader& ini, pub::AI::Personality::EvadeDodgeUseStruct& block, ID_String& nickname);
void ReadEvadeBreakBlock(INI_Reader& ini, pub::AI::Personality::EvadeBreakUseStruct& block, ID_String& nickname);
void ReadBuzzHeadTowardBlock(INI_Reader& ini, pub::AI::Personality::BuzzHeadTowardUseStruct& block, ID_String& nickname);
void ReadBuzzPassByBlock(INI_Reader& ini, pub::AI::Personality::BuzzPassByUseStruct& block, ID_String& nickname);
void ReadTrailBlock(INI_Reader& ini, pub::AI::Personality::TrailUseStruct& block, ID_String& nickname);
void ReadStrafeBlock(INI_Reader& ini, pub::AI::Personality::StrafeUseStruct& block, ID_String& nickname);
void ReadEngineKillBlock(INI_Reader& ini, pub::AI::Personality::EngineKillUseStruct& block, ID_String& nickname);
void ReadRepairBlock(INI_Reader& ini, pub::AI::Personality::RepairUseStruct& block, ID_String& nickname);
void ReadGunBlock(INI_Reader& ini, pub::AI::Personality::GunUseStruct& block, ID_String& nickname);
void ReadMineBlock(INI_Reader& ini, pub::AI::Personality::MineUseStruct& block, ID_String& nickname);
void ReadMissileBlock(INI_Reader& ini, pub::AI::Personality::MissileUseStruct& block, ID_String& nickname);
void ReadDamageReactionBlock(INI_Reader& ini, pub::AI::Personality::DamageReactionStruct& block, ID_String& nickname);
void ReadMissileReactionBlock(INI_Reader& ini, pub::AI::Personality::MissileReactionStruct& block, ID_String& nickname);
void ReadCountermeasureBlock(INI_Reader& ini, pub::AI::Personality::CountermeasureUseStruct& block, ID_String& nickname);
void ReadFormationBlock(INI_Reader& ini, pub::AI::Personality::FormationUseStruct& block, ID_String& nickname);
void ReadJobBlock(INI_Reader& ini, pub::AI::Personality::JobStruct& block, ID_String& nickname);

#endif // CONTENT_PERSONALITIES_H
