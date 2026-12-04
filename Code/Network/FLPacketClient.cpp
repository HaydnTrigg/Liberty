#include "FLPacketClient.h"

#include <wchar.h>

#include <Common/Common.h>

#include "DAPacketFactory.h"

/*
 * FLPacketClient.cpp
 *
 * The packets the client sends (FLPACKET_CLIENT_*).
 */

//--------------------------------------------------------------------------//
// Login and characters
//--------------------------------------------------------------------------//

CDAPLogin::CDAPLogin()
{
	SetType(FLPACKET_CLIENT_LOGIN);
}

int CDAPLogin::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	const unsigned char accountLength = static_cast<unsigned char>(wcslen(AsWide(data.account)));
	const unsigned char unknownLength = static_cast<unsigned char>(wcslen(AsWide(data.unknown200)));
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<bool>(data.unknown400) ||
		!Write<unsigned char>(accountLength) ||
		!Write<unsigned char>(unknownLength))
	{
		return PACKET_E_WRITE;
	}

	// The account goes out in lower case (and stays so in the packet): A - Z,
	// as the C library of the shipped code does it in the "C" locale.
	if (accountLength != 0)
	{
		for (unsigned short* c = data.account; *c != 0; c++)
		{
			if (*c >= 'A' && *c <= 'Z')
			{
				*c += 'a' - 'A';
			}
		}
	}

	if (!WriteBytes(data.account, WideBytes(accountLength)) ||
		!WriteBytes(data.unknown200, WideBytes(unknownLength)))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPLogin::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	memset(&data, 0, sizeof(data));

	unsigned char accountLength;
	unsigned char unknownLength;
	if (!Read<bool>(data.unknown400) ||
		!Read<unsigned char>(accountLength) ||
		!Read<unsigned char>(unknownLength) ||
		!ReadBytes(data.account, WideBytes(accountLength)) ||
		!ReadBytes(data.unknown200, WideBytes(unknownLength)))
	{
		return stream.error;
	}
	data.account[accountLength] = 0;
	data.unknown200[unknownLength] = 0;
	return EndRead(read);
}

CDAPRequestCharInfo::CDAPRequestCharInfo()
{
	SetType(FLPACKET_CLIENT_REQUESTCHARINFO);
}

int CDAPCharacterIdPacket::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	const unsigned short length = static_cast<unsigned short>(strlen(id.charFilename));
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned short>(length) ||
		!WriteBytes(id.charFilename, length))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPCharacterIdPacket::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	unsigned short length;
	if (!Read<unsigned short>(length))
	{
		return stream.error;
	}
	if (length >= sizeof(id.charFilename))
	{
		return PACKET_E_TOO_LONG;
	}
	if (!ReadBytes(id.charFilename, length))
	{
		return stream.error;
	}
	id.charFilename[length] = 0;
	return EndRead(read);
}

CDAPSelectCharacter::CDAPSelectCharacter()
{
	SetType(FLPACKET_CLIENT_SELECTCHARACTER);
}

CDAPDestroyChar::CDAPDestroyChar()
{
	SetType(FLPACKET_CLIENT_DESTROYCHAR);
}

CDAPRequestNewCharInfo::CDAPRequestNewCharInfo()
{
	SetType(FLPACKET_CLIENT_REQUESTNEWCHARINFO);
}

CDAPCreateNewChar::CDAPCreateNewChar()
{
	SetType(FLPACKET_CLIENT_CREATENEWCHAR);
}

int CDAPCreateNewChar::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!WriteString(data.name) ||
		!Write<unsigned int>(data.nickName) ||
		!Write<unsigned int>(data.base) ||
		!Write<unsigned int>(data.package) ||
		!Write<unsigned int>(data.pilot))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPCreateNewChar::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	unsigned short* name;
	if (!ReadString(name))
	{
		return stream.error;
	}
	if (name != nullptr)
	{
		const size_t capacity = sizeof(data.name) / sizeof(data.name[0]);
		wcsncpy(reinterpret_cast<wchar_t*>(data.name), AsWide(name), capacity);
		data.name[capacity - 1] = 0;
		delete[] name;
	}

	if (!Read<unsigned int>(data.nickName) ||
		!Read<unsigned int>(data.base) ||
		!Read<unsigned int>(data.package) ||
		!Read<unsigned int>(data.pilot))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPSaveGame::CDAPSaveGame()
{
	SetType(FLPACKET_CLIENT_SAVEGAME);
}

CDAPSaveGame::~CDAPSaveGame()
{
	delete[] description;
}

void CDAPSaveGame::SetDescription(const unsigned short* string, unsigned int length)
{
	if (length > 0 && string != nullptr)
	{
		delete[] description;
		description = new unsigned short[length];
		memcpy(description, string, WideBytes(length));
		descriptionLength = length;
	}
}

int CDAPSaveGame::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(descriptionLength) ||
		!WriteBytes(description, WideBytes(descriptionLength)))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPSaveGame::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(descriptionLength))
	{
		return stream.error;
	}
	if (descriptionLength > 0)
	{
		delete[] description;
		if (!ReadArray(description, descriptionLength))
		{
			return stream.error;
		}
	}
	return EndRead(read);
}

CDAPSkipAutosave::CDAPSkipAutosave()
{
	SetType(FLPACKET_CLIENT_SKIP_AUTOSAVE);
}

CDAPMissionSaveB::CDAPMissionSaveB()
{
	SetType(FLPACKET_CLIENT_MISSIONSAVEB);
}

//--------------------------------------------------------------------------//
// Bases and locations
//--------------------------------------------------------------------------//

CDAPEnterBase::CDAPEnterBase()
{
	SetType(FLPACKET_CLIENT_ENTERBASE);
}

CDAPExitBase::CDAPExitBase()
{
	SetType(FLPACKET_CLIENT_EXITBASE);
}

CDAPEnterLocation::CDAPEnterLocation()
{
	SetType(FLPACKET_CLIENT_ENTERLOCATION);
}

CDAPExitLocation::CDAPExitLocation()
{
	SetType(FLPACKET_CLIENT_EXITLOCATION);
}

int CDAPInfoRequestPacket::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!Write<bool>(unknown24))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPInfoRequestPacket::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown20) ||
		!Read<bool>(unknown24))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPRequestBaseInfo::CDAPRequestBaseInfo()
{
	SetType(FLPACKET_CLIENT_REQUESTBASEINFO);
}

CDAPRequestLocationInfo::CDAPRequestLocationInfo()
{
	SetType(FLPACKET_CLIENT_REQUESTLOCATIONINFO);
}

CDAPRequestLaunch::CDAPRequestLaunch()
{
	SetType(FLPACKET_CLIENT_REQUESTLAUNCH);
}

CDAPLaunchComplete::CDAPLaunchComplete()
{
	SetType(FLPACKET_CLIENT_LAUNCHCOMPLETE);
}

CDAPJumpInComplete::CDAPJumpInComplete()
{
	SetType(FLPACKET_CLIENT_JUMPINCOMPLETE);
}

CDAPSystemSwitchOutComplete::CDAPSystemSwitchOutComplete()
{
	SetType(FLPACKET_CLIENT_SYSTEM_SWITCH_OUT_COMPLETE);
}

CDAPRequestCreateShip::CDAPRequestCreateShip()
{
	SetType(FLPACKET_CLIENT_REQUESTCREATESHIP);
}

CDAPDock::CDAPDock()
{
	SetType(FLPACKET_CLIENT_DOCK);
}

CDAPGFRequestShipInfo::CDAPGFRequestShipInfo()
{
	SetType(FLPACKET_CLIENT_GFREQUESTSHIPINFO);
}

CDAPGFSelectObject::CDAPGFSelectObject()
{
	SetType(FLPACKET_CLIENT_GFSELECTOBJECT);
}

CDAPGFGoodBuy::CDAPGFGoodBuy()
{
	SetType(FLPACKET_CLIENT_GFGOODBUY);
}

int CDAPGFGoodBuy::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!Write<unsigned int>(unknown24) ||
		!Write<unsigned int>(unknown28) ||
		!Write<unsigned int>(unknown2C))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPGFGoodBuy::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown20) ||
		!Read<unsigned int>(unknown24) ||
		!Read<unsigned int>(unknown28) ||
		!Read<unsigned int>(unknown2C))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPGFGoodSell::CDAPGFGoodSell()
{
	SetType(FLPACKET_CLIENT_GFGOODSELL);
}

CDAPGFGoodVaporized::CDAPGFGoodVaporized()
{
	SetType(FLPACKET_CLIENT_GFGOODVAPORIZED);
}

//--------------------------------------------------------------------------//
// Equipment, cargo, money
//--------------------------------------------------------------------------//

CDAPReqShipArch::CDAPReqShipArch()
{
	SetType(FLPACKET_CLIENT_REQSHIPARCH);
}

CDAPReqEquipment::CDAPReqEquipment()
{
	SetType(FLPACKET_CLIENT_REQEQUIPMENT);
}

CDAPReqCargo::CDAPReqCargo()
{
	SetType(FLPACKET_CLIENT_REQCARGO);
}

CDAPReqAddItem::CDAPReqAddItem()
{
	SetType(FLPACKET_CLIENT_REQADDITEM);
}

CDAPReqAddItem::~CDAPReqAddItem()
{
	delete[] hardpoint;
}

void CDAPReqAddItem::SetHardpoint(const char* string, unsigned int length)
{
	if (length > 0 && string != nullptr)
	{
		delete[] hardpoint;
		hardpoint = new char[length];
		memcpy(hardpoint, string, length);
		hardpointLength = length;
	}
}

int CDAPReqAddItem::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(goodID) ||
		!Write<int>(count) ||
		!Write<float>(status) ||
		!Write<bool>(mounted) ||
		!Write<unsigned int>(hardpointLength) ||
		!WriteBytes(hardpoint, hardpointLength))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPReqAddItem::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(goodID) ||
		!Read<int>(count) ||
		!Read<float>(status) ||
		!Read<bool>(mounted) ||
		!Read<unsigned int>(hardpointLength))
	{
		return stream.error;
	}
	if (hardpointLength > 0)
	{
		delete[] hardpoint;
		if (!ReadArray(hardpoint, hardpointLength))
		{
			return stream.error;
		}
	}
	return EndRead(read);
}

CDAPReqModifyItem::CDAPReqModifyItem()
{
	SetType(FLPACKET_CLIENT_REQMODIFYITEM);
}

CDAPReqModifyItem::~CDAPReqModifyItem()
{
	delete[] hardpoint;
}

void CDAPReqModifyItem::SetHardpoint(const char* string, unsigned int length)
{
	if (length > 0 && string != nullptr)
	{
		delete[] hardpoint;
		hardpoint = new char[length];
		memcpy(hardpoint, string, length);
		hardpointLength = length;
	}
}

int CDAPReqModifyItem::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(slotID) ||
		!Write<int>(count) ||
		!Write<float>(status) ||
		!Write<bool>(mounted) ||
		!Write<unsigned int>(hardpointLength) ||
		!WriteBytes(hardpoint, hardpointLength))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPReqModifyItem::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(slotID) ||
		!Read<int>(count) ||
		!Read<float>(status) ||
		!Read<bool>(mounted) ||
		!Read<unsigned int>(hardpointLength))
	{
		return stream.error;
	}
	if (hardpointLength > 0)
	{
		delete[] hardpoint;
		if (!ReadArray(hardpoint, hardpointLength))
		{
			return stream.error;
		}
	}
	return EndRead(read);
}

CDAPReqRemoveItem::CDAPReqRemoveItem()
{
	SetType(FLPACKET_CLIENT_REQREMOVEITEM);
	unknown24 = 0xFFFFFFFF;
}

CDAPReqSetCash::CDAPReqSetCash()
{
	SetType(FLPACKET_CLIENT_REQSETCASH);
}

CDAPReqChangeCash::CDAPReqChangeCash()
{
	SetType(FLPACKET_CLIENT_REQCHANGECASH);
}

CDAPCargoScan::CDAPCargoScan()
{
	SetType(FLPACKET_CLIENT_CARGOSCAN);
}

//--------------------------------------------------------------------------//
// Space
//--------------------------------------------------------------------------//

CDAPMunCollision::CDAPMunCollision() : unknown2C(SUBOBJ_ID_NONE)
{
	SetType(FLPACKET_CLIENT_MUNCOLLISION);
}

int CDAPMunCollision::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!Write<unsigned int>(unknown24) ||
		!Write<unsigned int>(unknown28) ||
		!Write<unsigned short>(unknown2C) ||
		!Write<PacketVector>(pos))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPMunCollision::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown20) ||
		!Read<unsigned int>(unknown24) ||
		!Read<unsigned int>(unknown28) ||
		!Read<unsigned short>(unknown2C) ||
		!Read<PacketVector>(pos))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPObjCollision::CDAPObjCollision()
{
	SetType(FLPACKET_CLIENT_OBJCOLLISION);
}

int CDAPObjCollision::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!Write<unsigned short>(unknown24) ||
		!Write<unsigned int>(unknown28) ||
		!Write<unsigned short>(unknown2C) ||
		!Write<float>(unknown30))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPObjCollision::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown20) ||
		!Read<unsigned short>(unknown24) ||
		!Read<unsigned int>(unknown28) ||
		!Read<unsigned short>(unknown2C) ||
		!Read<float>(unknown30))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPBadLandsObjCollision::CDAPBadLandsObjCollision()
{
	SetType(FLPACKET_CLIENT_BADLANDSOBJCOLLISION);
}

int CDAPBadLandsObjCollision::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!Write<unsigned short>(unknown24) ||
		!Write<unsigned int>(unknown28))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPBadLandsObjCollision::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown20) ||
		!Read<unsigned short>(unknown24) ||
		!Read<unsigned int>(unknown28))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPMineAsteroid::CDAPMineAsteroid()
{
	SetType(FLPACKET_CLIENT_MINEASTEROID);
}

int CDAPMineAsteroid::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(systemID) ||
		!Write<PacketVector>(pos) ||
		!Write<unsigned int>(crateID) ||
		!Write<unsigned int>(lootID) ||
		!Write<unsigned int>(count))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPMineAsteroid::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(systemID) ||
		!Read<PacketVector>(pos) ||
		!Read<unsigned int>(crateID) ||
		!Read<unsigned int>(lootID) ||
		!Read<unsigned int>(count))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPRequestUseItem::CDAPRequestUseItem()
{
	SetType(FLPACKET_CLIENT_REQUEST_USE_ITEM);
}

int CDAPRequestUseItem::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!Write<unsigned short>(unknown24) ||
		!Write<unsigned short>(unknown26))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPRequestUseItem::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown20) ||
		!Read<unsigned short>(unknown24) ||
		!Read<unsigned short>(unknown26))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPReqCollisionGroups::CDAPReqCollisionGroups()
{
	SetType(FLPACKET_CLIENT_REQCOLLISIONGROUPS);
}

CDAPReqHullStatus::CDAPReqHullStatus()
{
	SetType(FLPACKET_CLIENT_REQHULLSTATUS);
}

CDAPReqInvincibility::CDAPReqInvincibility()
{
	SetType(FLPACKET_CLIENT_REQINVINCIBILITY);
}

int CDAPReqInvincibility::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!Write<unsigned char>(unknown24) ||
		!Write<bool>(unknown25))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPReqInvincibility::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown20) ||
		!Read<unsigned char>(unknown24) ||
		!Read<bool>(unknown25))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPReqDifficultyScale::CDAPReqDifficultyScale()
{
	SetType(FLPACKET_CLIENT_REQDIFFICULTYSCALE);
	unknown20 = 1.0f;
}

CDAPSetManeuver::CDAPSetManeuver()
{
	SetType(FLPACKET_CLIENT_SETMANEUVER);
}

//--------------------------------------------------------------------------//
// Missions, comms
//--------------------------------------------------------------------------//

CDAPMissionResponse::CDAPMissionResponse()
{
	SetType(FLPACKET_CLIENT_MISSIONRESPONSE);
}

int CDAPMissionResponse::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!Write<unsigned int>(unknown24) ||
		!Write<bool>(unknown28))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPMissionResponse::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown20) ||
		!Read<unsigned int>(unknown24) ||
		!Read<bool>(unknown28))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPRequestEvent::CDAPRequestEvent()
{
	SetType(FLPACKET_CLIENT_REQUEST_EVENT);
}

int CDAPRequestEvent::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned char>(unknown20) ||
		!Write<unsigned int>(unknown24) ||
		!Write<unsigned int>(unknown28) ||
		!Write<unsigned int>(unknown2C) ||
		!Write<char>(unknown30))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPRequestEvent::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned char>(unknown20) ||
		!Read<unsigned int>(unknown24) ||
		!Read<unsigned int>(unknown28) ||
		!Read<unsigned int>(unknown2C) ||
		!Read<char>(unknown30))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPRequestCancel::CDAPRequestCancel()
{
	SetType(FLPACKET_CLIENT_REQUEST_CANCEL);
}

int CDAPRequestCancel::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned char>(unknown20) ||
		!Write<unsigned int>(unknown24) ||
		!Write<unsigned int>(unknown28) ||
		!Write<char>(unknown2C))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPRequestCancel::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned char>(unknown20) ||
		!Read<unsigned int>(unknown24) ||
		!Read<unsigned int>(unknown28) ||
		!Read<char>(unknown2C))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPCommComplete::CDAPCommComplete()
{
	SetType(FLPACKET_CLIENT_COMMCOMPLETE);
}

int CDAPCommComplete::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!Write<unsigned int>(unknown24) ||
		!Write<unsigned int>(unknown28) ||
		!Write<unsigned int>(unknown2C))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPCommComplete::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown20) ||
		!Read<unsigned int>(unknown24) ||
		!Read<unsigned int>(unknown28) ||
		!Read<unsigned int>(unknown2C))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPHail::CDAPHail()
{
	SetType(FLPACKET_CLIENT_HAIL);
}

CDAPInterfaceItemUsed::CDAPInterfaceItemUsed()
{
	SetType(FLPACKET_CLIENT_INTERFACEITEMUSED);
}

CDAPAbortMission::CDAPAbortMission()
{
	SetType(FLPACKET_CLIENT_ABORT_MISSION);
}

CDAPRTCDone::CDAPRTCDone()
{
	SetType(FLPACKET_CLIENT_RTCDONE);
}

//--------------------------------------------------------------------------//
// Debugging
//--------------------------------------------------------------------------//

CDAPDbgCreateShip::CDAPDbgCreateShip()
{
	SetType(FLPACKET_CLIENT_DBGCREATESHIP);
}

CDAPDbgCreateShip::~CDAPDbgCreateShip()
{
	delete[] unknown60;
	delete[] unknown88;
	delete[] unknown8C;
	delete[] unknown84;
}

int CDAPDbgCreateShip::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!Write<unsigned int>(unknown24) ||
		!Write<unsigned int>(unknown28) ||
		!Write<unsigned int>(unknown2C) ||
		!Write<unsigned int>(unknown30) ||
		!Write<PacketVector>(unknown34) ||
		!Write<PacketVector>(unknown40) ||
		!Write<PacketQuaternion>(unknown4C) ||
		!Write<unsigned int>(unknown5C) ||
		!Write<unsigned int>(unknown64) ||
		!WriteBytes(unknown60, WideBytes(unknown64)) ||
		!Write<unsigned int>(unknown68) ||
		!WriteBytes(unknown88, unknown68) ||
		!Write<unsigned int>(unknown6C) ||
		!WriteBytes(unknown8C, unknown6C) ||
		!Write<unsigned int>(unknown70) ||
		!Write<unsigned int>(unknown74) ||
		!Write<unsigned int>(unknown78) ||
		!Write<unsigned int>(unknown7C) ||
		!Write<unsigned int>(unknown80) ||
		!WriteBytes(unknown84, unknown80 * sizeof(unsigned int)))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPDbgCreateShip::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown20) ||
		!Read<unsigned int>(unknown24) ||
		!Read<unsigned int>(unknown28) ||
		!Read<unsigned int>(unknown2C) ||
		!Read<unsigned int>(unknown30) ||
		!Read<PacketVector>(unknown34) ||
		!Read<PacketVector>(unknown40) ||
		!Read<PacketQuaternion>(unknown4C) ||
		!Read<unsigned int>(unknown5C) ||
		!Read<unsigned int>(unknown64))
	{
		return stream.error;
	}
	if (unknown64 > 0)
	{
		delete[] unknown60;
		if (!ReadArray(unknown60, unknown64))
		{
			return stream.error;
		}
	}

	if (!Read<unsigned int>(unknown68))
	{
		return stream.error;
	}
	if (unknown68 > 0)
	{
		delete[] unknown88;
		if (!ReadArray(unknown88, unknown68))
		{
			return stream.error;
		}
	}

	if (!Read<unsigned int>(unknown6C))
	{
		return stream.error;
	}
	if (unknown6C > 0)
	{
		delete[] unknown8C;
		if (!ReadArray(unknown8C, unknown6C))
		{
			return stream.error;
		}
	}

	if (!Read<unsigned int>(unknown70) ||
		!Read<unsigned int>(unknown74) ||
		!Read<unsigned int>(unknown78) ||
		!Read<unsigned int>(unknown7C) ||
		!Read<unsigned int>(unknown80))
	{
		return stream.error;
	}
	if (unknown80 > 0)
	{
		delete[] unknown84;
		if (!ReadArray(unknown84, unknown80))
		{
			return stream.error;
		}
	}
	return EndRead(read);
}

CDAPDbgLoadSystem::CDAPDbgLoadSystem()
{
	SetType(FLPACKET_CLIENT_DBGLOADSYSTEM);
}

CDAPDbgLoadSystem::~CDAPDbgLoadSystem()
{
	delete[] unknown20;
}

int CDAPDbgLoadSystem::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown24) ||
		!WriteBytes(unknown20, unknown24))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPDbgLoadSystem::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown24))
	{
		return stream.error;
	}
	if (unknown24 > 0)
	{
		delete[] unknown20;
		if (!ReadArray(unknown20, unknown24))
		{
			return stream.error;
		}
	}
	return EndRead(read);
}

CDAPDbgFreeSystem::CDAPDbgFreeSystem()
{
	SetType(FLPACKET_CLIENT_DBGFREESYSTEM);
}

CDAPDbgDestroyObject::CDAPDbgDestroyObject()
{
	SetType(FLPACKET_CLIENT_DBGDESTROYOBJECT);
}

int CDAPDbgDestroyObject::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!Write<unsigned short>(unknown24))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPDbgDestroyObject::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown20) ||
		!Read<unsigned short>(unknown24))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPDbgRelocateShip::CDAPDbgRelocateShip()
{
	SetType(FLPACKET_CLIENT_DBGRELOCATE_SHIP);
}

int CDAPDbgRelocateShip::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!Write<PacketVector>(unknown24))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPDbgRelocateShip::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown20) ||
		!Read<PacketVector>(unknown24))
	{
		return stream.error;
	}
	return EndRead(read);
}

CDAPDbgConsole::CDAPDbgConsole()
{
	SetType(FLPACKET_CLIENT_DBGCONSOLE);
}

int CDAPDbgConsole::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize) ||
		!Write<unsigned int>(unknown20) ||
		!WriteBytes(text, sizeof(text)))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPDbgConsole::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	if (!Read<unsigned int>(unknown20) ||
		!ReadBytes(text, sizeof(text)))
	{
		return stream.error;
	}
	return EndRead(read);
}

//--------------------------------------------------------------------------//
// Registration
//--------------------------------------------------------------------------//

int RegisterClientPackets(CDAPacketFactory* factory)
{
	if (factory == nullptr)
	{
		return PACKET_E_INVALID_ARG;
	}

	factory->Register(FLPACKET_CLIENT_REQCHANGECASH, "FLPACKET_CLIENT_REQCHANGECASH", CreatePacketOf<CDAPReqChangeCash>);
	factory->Register(FLPACKET_CLIENT_REQSETCASH, "FLPACKET_CLIENT_REQSETCASH", CreatePacketOf<CDAPReqSetCash>);
	factory->Register(FLPACKET_CLIENT_REQREMOVEITEM, "FLPACKET_CLIENT_REQREMOVEITEM", CreatePacketOf<CDAPReqRemoveItem>);
	factory->Register(FLPACKET_CLIENT_REQMODIFYITEM, "FLPACKET_CLIENT_REQMODIFYITEM", CreatePacketOf<CDAPReqModifyItem>);
	factory->Register(FLPACKET_CLIENT_REQCARGO, "FLPACKET_CLIENT_REQCARGO", CreatePacketOf<CDAPReqCargo>);
	factory->Register(FLPACKET_CLIENT_REQADDITEM, "FLPACKET_CLIENT_REQADDITEM", CreatePacketOf<CDAPReqAddItem>);
	factory->Register(FLPACKET_CLIENT_REQSHIPARCH, "FLPACKET_CLIENT_REQSHIPARCH", CreatePacketOf<CDAPReqShipArch>);
	factory->Register(FLPACKET_CLIENT_REQEQUIPMENT, "FLPACKET_CLIENT_REQEQUIPMENT", CreatePacketOf<CDAPReqEquipment>);
	factory->Register(FLPACKET_CLIENT_MUNCOLLISION, "FLPACKET_CLIENT_MUNCOLLISION", CreatePacketOf<CDAPMunCollision>);
	factory->Register(FLPACKET_CLIENT_BADLANDSOBJCOLLISION, "FLPACKET_CLIENT_BADLANDSOBJCOLLISION", CreatePacketOf<CDAPBadLandsObjCollision>);
	factory->Register(FLPACKET_CLIENT_OBJCOLLISION, "FLPACKET_CLIENT_OBJCOLLISION", CreatePacketOf<CDAPObjCollision>);
	factory->Register(FLPACKET_CLIENT_REQUEST_EVENT, "FLPACKET_CLIENT_REQUEST_EVENT", CreatePacketOf<CDAPRequestEvent>);
	factory->Register(FLPACKET_CLIENT_REQUEST_CANCEL, "FLPACKET_CLIENT_REQUEST_CANCEL", CreatePacketOf<CDAPRequestCancel>);
	factory->Register(FLPACKET_CLIENT_CARGOSCAN, "FLPACKET_CLIENT_CARGOSCAN", CreatePacketOf<CDAPCargoScan>);
	factory->Register(FLPACKET_CLIENT_REQUESTLAUNCH, "FLPACKET_CLIENT_REQUESTLAUNCH", CreatePacketOf<CDAPRequestLaunch>);
	factory->Register(FLPACKET_CLIENT_REQUESTCHARINFO, "FLPACKET_CLIENT_REQUESTCHARINFO", CreatePacketOf<CDAPRequestCharInfo>);
	factory->Register(FLPACKET_CLIENT_SKIP_AUTOSAVE, "FLPACKET_CLIENT_SKIP_AUTOSAVE", CreatePacketOf<CDAPSkipAutosave>);
	factory->Register(FLPACKET_CLIENT_SELECTCHARACTER, "FLPACKET_CLIENT_SELECTCHARACTER", CreatePacketOf<CDAPSelectCharacter>);
	factory->Register(FLPACKET_CLIENT_COMMCOMPLETE, "FLPACKET_CLIENT_COMMCOMPLETE", CreatePacketOf<CDAPCommComplete>);
	factory->Register(FLPACKET_CLIENT_REQUESTNEWCHARINFO, "FLPACKET_CLIENT_REQUESTNEWCHARINFO", CreatePacketOf<CDAPRequestNewCharInfo>);
	factory->Register(FLPACKET_CLIENT_CREATENEWCHAR, "FLPACKET_CLIENT_CREATENEWCHAR", CreatePacketOf<CDAPCreateNewChar>);
	factory->Register(FLPACKET_CLIENT_DESTROYCHAR, "FLPACKET_CLIENT_DESTROYCHAR", CreatePacketOf<CDAPDestroyChar>);
	factory->Register(FLPACKET_CLIENT_LOGIN, "FLPACKET_CLIENT_LOGIN", CreatePacketOf<CDAPLogin>);
	factory->Register(FLPACKET_CLIENT_ENTERBASE, "FLPACKET_CLIENT_ENTERBASE", CreatePacketOf<CDAPEnterBase>);
	factory->Register(FLPACKET_CLIENT_REQUESTBASEINFO, "FLPACKET_CLIENT_REQUESTBASEINFO", CreatePacketOf<CDAPRequestBaseInfo>);
	factory->Register(FLPACKET_CLIENT_REQUESTLOCATIONINFO, "FLPACKET_CLIENT_REQUESTLOCATIONINFO", CreatePacketOf<CDAPRequestLocationInfo>);
	factory->Register(FLPACKET_CLIENT_GFREQUESTSHIPINFO, "FLPACKET_CLIENT_GFREQUESTSHIPINFO", CreatePacketOf<CDAPGFRequestShipInfo>);
	factory->Register(FLPACKET_CLIENT_SYSTEM_SWITCH_OUT_COMPLETE, "FLPACKET_CLIENT_SYSTEM_SWITCH_OUT_COMPLETE", CreatePacketOf<CDAPSystemSwitchOutComplete>);
	factory->Register(FLPACKET_CLIENT_EXITBASE, "FLPACKET_CLIENT_EXITBASE", CreatePacketOf<CDAPExitBase>);
	factory->Register(FLPACKET_CLIENT_ENTERLOCATION, "FLPACKET_CLIENT_ENTERLOCATION", CreatePacketOf<CDAPEnterLocation>);
	factory->Register(FLPACKET_CLIENT_EXITLOCATION, "FLPACKET_CLIENT_EXITLOCATION", CreatePacketOf<CDAPExitLocation>);
	factory->Register(FLPACKET_CLIENT_REQUESTCREATESHIP, "FLPACKET_CLIENT_REQUESTCREATESHIP", CreatePacketOf<CDAPRequestCreateShip>);
	factory->Register(FLPACKET_CLIENT_INTERFACEITEMUSED, "FLPACKET_CLIENT_INTERFACEITEMUSED", CreatePacketOf<CDAPInterfaceItemUsed>);
	factory->Register(FLPACKET_CLIENT_RTCDONE, "FLPACKET_CLIENT_RTCDONE", CreatePacketOf<CDAPRTCDone>);
	factory->Register(FLPACKET_CLIENT_ABORT_MISSION, "FLPACKET_CLIENT_ABORT_MISSION", CreatePacketOf<CDAPAbortMission>);
	factory->Register(FLPACKET_CLIENT_LAUNCHCOMPLETE, "FLPACKET_CLIENT_LAUNCHCOMPLETE", CreatePacketOf<CDAPLaunchComplete>);
	factory->Register(FLPACKET_CLIENT_JUMPINCOMPLETE, "FLPACKET_CLIENT_JUMPINCOMPLETE", CreatePacketOf<CDAPJumpInComplete>);
	factory->Register(FLPACKET_CLIENT_HAIL, "FLPACKET_CLIENT_HAIL", CreatePacketOf<CDAPHail>);
	factory->Register(FLPACKET_CLIENT_GFGOODBUY, "FLPACKET_CLIENT_GFGOODBUY", CreatePacketOf<CDAPGFGoodBuy>);
	factory->Register(FLPACKET_CLIENT_GFGOODSELL, "FLPACKET_CLIENT_GFGOODSELL", CreatePacketOf<CDAPGFGoodSell>);
	factory->Register(FLPACKET_CLIENT_GFGOODVAPORIZED, "FLPACKET_CLIENT_GFGOODVAPORIZED", CreatePacketOf<CDAPGFGoodVaporized>);
	factory->Register(FLPACKET_CLIENT_GFSELECTOBJECT, "FLPACKET_CLIENT_GFSELECTOBJECT", CreatePacketOf<CDAPGFSelectObject>);
	factory->Register(FLPACKET_CLIENT_SAVEGAME, "FLPACKET_CLIENT_SAVEGAME", CreatePacketOf<CDAPSaveGame>);
	factory->Register(FLPACKET_CLIENT_MINEASTEROID, "FLPACKET_CLIENT_MINEASTEROID", CreatePacketOf<CDAPMineAsteroid>);
	factory->Register(FLPACKET_CLIENT_MISSIONRESPONSE, "FLPACKET_CLIENT_MISSIONRESPONSE", CreatePacketOf<CDAPMissionResponse>);
	factory->Register(FLPACKET_CLIENT_DBGCREATESHIP, "FLPACKET_CLIENT_DBGCREATESHIP", CreatePacketOf<CDAPDbgCreateShip>);
	factory->Register(FLPACKET_CLIENT_DBGLOADSYSTEM, "FLPACKET_CLIENT_DBGLOADSYSTEM", CreatePacketOf<CDAPDbgLoadSystem>);
	factory->Register(FLPACKET_CLIENT_DBGFREESYSTEM, "FLPACKET_CLIENT_DBGFREESYSTEM", CreatePacketOf<CDAPDbgFreeSystem>);
	factory->Register(FLPACKET_CLIENT_DOCK, "FLPACKET_CLIENT_DOCK", CreatePacketOf<CDAPDock>);
	factory->Register(FLPACKET_CLIENT_DBGCONSOLE, "FLPACKET_CLIENT_DBGCONSOLE", CreatePacketOf<CDAPDbgConsole>);
	factory->Register(FLPACKET_CLIENT_DBGDESTROYOBJECT, "FLPACKET_CLIENT_DBGDESTROYOBJECT", CreatePacketOf<CDAPDbgDestroyObject>);
	factory->Register(FLPACKET_CLIENT_DBGRELOCATE_SHIP, "FLPACKET_CLIENT_DBGRELOCATE_SHIP", CreatePacketOf<CDAPDbgRelocateShip>);
	factory->Register(FLPACKET_CLIENT_SETMANEUVER, "FLPACKET_CLIENT_SETMANEUVER", CreatePacketOf<CDAPSetManeuver>);
	factory->Register(FLPACKET_CLIENT_REQCOLLISIONGROUPS, "FLPACKET_CLIENT_REQCOLLISIONGROUPS", CreatePacketOf<CDAPReqCollisionGroups>);
	factory->Register(FLPACKET_CLIENT_REQHULLSTATUS, "FLPACKET_CLIENT_REQHULLSTATUS", CreatePacketOf<CDAPReqHullStatus>);
	factory->Register(FLPACKET_CLIENT_REQUEST_USE_ITEM, "FLPACKET_CLIENT_REQUEST_USE_ITEM", CreatePacketOf<CDAPRequestUseItem>);
	factory->Register(FLPACKET_CLIENT_REQINVINCIBILITY, "FLPACKET_CLIENT_REQINVINCIBILITY", CreatePacketOf<CDAPReqInvincibility>);
	factory->Register(FLPACKET_CLIENT_MISSIONSAVEB, "FLPACKET_CLIENT_MISSIONSAVEB", CreatePacketOf<CDAPMissionSaveB>);
	factory->Register(FLPACKET_CLIENT_REQDIFFICULTYSCALE, "FLPACKET_CLIENT_REQDIFFICULTYSCALE", CreatePacketOf<CDAPReqDifficultyScale>);
	return PACKET_OK;
}
