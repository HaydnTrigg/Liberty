
namespace Liberty.Game.Server;
using static Liberty.Game.Server.SrvMisc_cpp;

public static partial class Globals
{
    public static void AddCargoToLoadout(Archetype.Ship? ship, SubObjectID.EquipIdMaker maker, OwnerList<Pub.SpaceObj.CargoDesc> cargo, EquipDescVector equipment)
    {
        equipment.equip.reserve((int)(equipment.equip.size() + cargo.count()));

        StdVector<CacheString>? legal = ship!.get_legal_hps((HpAttachmentType)14);
        if (legal != null && !legal.empty())
        {
            StdVector<CacheString> hardpoints = legal;
            int hardpointCount = hardpoints.size();
            int goods = 0;

            MetaNode<Pub.SpaceObj.CargoDesc>? node = null;
            while (cargo.traverse(ref node))
            {
                GoodInfo? good = GoodList.find_by_id(node!.data!.good);
                Archetype.Equipment? item = good != null ? Archetype.GetEquipment(good.archID) : null;
                if (item == null)
                {
                    return;
                }
                uint archID = good!.archID;

                Archetype.CargoPod? pod = item.get_pod_appearance();
                if (pod == null)
                {
                    SERVER_WARNING("Server/SrvMisc.cpp", 55, "Equipment(%s) has no pod_appearance.  Transport loadout aborted.", item.archID.get_string());
                    return;
                }

                uint count = node.data.count;
                int perPod = FloatToInt((float)count / hardpointCount);
                uint remaining = count;

                foreach (CacheString hardpoint in hardpoints)
                {
                    equipment.equip.push_back(new EquipDesc());
                    EquipDesc mount = equipment.equip.back();
                    mount.set_id(maker.CreateEquipID());
                    mount.set_arch_id(pod.get_id());
                    mount.set_count(1);
                    mount.set_status(1.0f);
                    mount.set_hardpoint(hardpoint);
                    mount.set_equipped(true);

                    equipment.equip.push_back(new EquipDesc());
                    EquipDesc contents = equipment.equip.back();
                    contents.set_id(maker.CreateEquipID());
                    contents.set_arch_id(archID);
                    contents.set_status(1.0f);
                    contents.set_hardpoint(hardpoint);
                    contents.set_equipped(false);
                    contents.set_count(perPod);

                    remaining -= (uint)perPod;
                }

                equipment.equip.back().set_count((int)remaining + perPod);

                if (++goods > 1)
                {
                    return;
                }
            }
        }
        else
        {
            MetaNode<Pub.SpaceObj.CargoDesc>? node = null;
            while (cargo.traverse(ref node))
            {
                equipment.equip.push_back(new EquipDesc());
                EquipDesc item = equipment.equip.back();
                item.set_id(maker.CreateEquipID());
                item.set_arch_id(Good2Arch(node!.data!.good));
                item.set_count((int)node.data.count);
                item.set_status(1.0f);
                item.make_internal();
                item.set_equipped(false);
            }
        }
    }
}

internal static partial class SrvMisc_cpp
{
}
