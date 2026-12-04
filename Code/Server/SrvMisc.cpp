#include <Common/Archetype.h>
#include <Common/CacheString.h>
#include <Common/EquipDesc.h>
#include <Common/EquipDescVector.h>
#include <Common/GoodInfo.h>
#include <Common/GoodList.h>
#include <Common/MetaList.h>
#include <Common/SubObjectID.h>

#include "ServerInternal.h"

/*
 * SrvMisc.cpp
 *
 * The cargo of the ships pub::SpaceObj::Create makes, turned into equipment;
 * and the list of cargo descriptions Server.dll exports.
 */

// The content's ships carry their cargo in this list (ShipInfo::cargo). Its
// base is instantiated first, so that it is not exported along with it.
template class MetaList<pub::SpaceObj::CargoDesc>;
template class SERVER_DEC OwnerList<pub::SpaceObj::CargoDesc>;

void AddCargoToLoadout(const Archetype::Ship* ship, SubObjectID::EquipIdMaker& maker,
	const OwnerList<pub::SpaceObj::CargoDesc>& cargo, EquipDescVector& equipment)
{
	equipment.equip.reserve(equipment.equip.size() + cargo.count());

	// The cargo pod hardpoints of the ship.
	const std::vector<CacheString>* legal = ship->get_legal_hps(static_cast<HpAttachmentType>(14));
	if (legal != nullptr && !legal->empty())
	{
		// One pod on every hardpoint for each of the first two goods, with the
		// good inside, the amount spread over the pods.
		const std::vector<CacheString>& hardpoints = *legal;
		const int hardpointCount = static_cast<int>(hardpoints.size());
		int goods = 0;

		MetaNode<pub::SpaceObj::CargoDesc>* node = nullptr;
		while (cargo.traverse(node))
		{
			// (A good without equipment ends it, as one without a pod does;
			// the original read through a null pointer.)
			const GoodInfo* good = GoodList::find_by_id(node->data->good);
			Archetype::Equipment* item = good != nullptr ? Archetype::GetEquipment(good->archID) : nullptr;
			if (item == nullptr)
			{
				return;
			}
			const unsigned int archID = good->archID;

			Archetype::CargoPod* pod = item->get_pod_appearance();
			if (pod == nullptr)
			{
				SERVER_WARNING("Equipment(%s) has no pod_appearance.  Transport loadout aborted.", item->archID.get_string());
				return;
			}

			const unsigned int count = node->data->count;
			const int perPod = static_cast<int>(static_cast<float>(count) / hardpointCount);
			unsigned int remaining = count;

			for (const CacheString& hardpoint : hardpoints)
			{
				equipment.equip.push_back(EquipDesc());
				EquipDesc& mount = equipment.equip.back();
				mount.set_id(maker.CreateEquipID());
				mount.set_arch_id(pod->get_id());
				mount.set_count(1);
				mount.set_status(1.0f);
				mount.set_hardpoint(hardpoint);
				mount.set_equipped(true);

				equipment.equip.push_back(EquipDesc());
				EquipDesc& contents = equipment.equip.back();
				contents.set_id(maker.CreateEquipID());
				contents.set_arch_id(archID);
				contents.set_status(1.0f);
				contents.set_hardpoint(hardpoint);
				contents.set_equipped(false);
				contents.set_count(perPod);

				remaining -= perPod;
			}

			// The last pod takes what the division left over.
			equipment.equip.back().set_count(static_cast<int>(remaining) + perPod);

			if (++goods > 1)
			{
				return;
			}
		}
	}
	else
	{
		// The goods as internal cargo.
		MetaNode<pub::SpaceObj::CargoDesc>* node = nullptr;
		while (cargo.traverse(node))
		{
			equipment.equip.push_back(EquipDesc());
			EquipDesc& item = equipment.equip.back();
			item.set_id(maker.CreateEquipID());
			item.set_arch_id(Good2Arch(node->data->good));
			item.set_count(node->data->count);
			item.set_status(1.0f);
			item.make_internal();
			item.set_equipped(false);
		}
	}
}
