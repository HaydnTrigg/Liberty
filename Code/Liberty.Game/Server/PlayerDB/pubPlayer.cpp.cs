
namespace Liberty.Game.Server;
using static Liberty.Game.Server.pubPlayer_cpp;

public static partial class Pub
{
    public static partial class Player
    {
        public static int MarkObj(uint client, uint @object, int mark)
        {
            if (!Players.is_valid(client))
            {
                return -2;
            }

            GameObject? found = null;
            StarSystem? system = null;
            if (!FindObject(@object, ref found, ref system) || found == null)
            {
                return -3;
            }
            found.set_flag(client, mark);
            pClient.Send_FLPACKET_SERVER_MARKOBJ(client, @object, (uint)mark);
            return 0;
        }

        public static void GetShip(uint client, ref uint ship)
        {
            if (!Players.is_valid(client))
            {
                return;
            }
            ship = Players[client].ship;
        }

        public static void GetShipID(uint client, ref uint arch_id)
        {
            if (!Players.is_valid(client))
            {
                return;
            }
            arch_id = Players[client].shipArchetype;
        }

        public static int GetRep(uint client, ref int vibe)
        {
            vibe = -1;
            if (!Players.is_valid(client))
            {
                return -2;
            }
            vibe = Players[client].reputation;
            return 0;
        }

        public static void EnumerateCargo(uint client, Pub.CargoEnumerator enumerator)
        {
            if (!Players.is_valid(client))
            {
                return;
            }

            foreach (EquipDesc item in Players[client].get_equip_desc_list().equip)
            {
                if (!item.is_equipped())
                {
                    enumerator.cargo(Arch2Good(item.get_arch_id()), item.get_id());
                }
            }
        }

        public static void GetAssetValue(uint client, ref float value)
        {
            value = 0.0f;
            uint archID = 0;
            GetShipID(client, ref archID);
            if ((archID & ID_MASK) == 0)
            {
                return;
            }
            GoodInfo? shipGood = GoodList_get().find_by_ship_arch(archID);
            if (shipGood == null)
            {
                return;
            }

            value = SHIP_VALUE * shipGood.price;
            foreach (EquipDesc item in Players[client].get_equip_desc_list().equip)
            {
                if ((item.get_arch_id() & ID_MASK) == 0)
                {
                    continue;
                }
                GoodInfo? good = GoodList.find_by_archetype(item.get_arch_id());
                if (good == null)
                {
                    continue;
                }
                if (good.multiCount)
                {
                    value += item.get_count() * good.price;
                }
                else
                {
                    value += FloatToInt(item.get_status() * good.price) * item.get_count() * CARGO_VALUE;
                }
            }
        }

        public static void InspectCash(uint client, ref int cash)
        {
            cash = 0;
            if (!Players.is_valid(client))
            {
                return;
            }
            cash = Players[client].get_money();
        }

        public static void AdjustCash(uint client, int amount)
        {
            if (!Players.is_valid(client))
            {
                return;
            }
            Players[client].adjust_cash(amount, true);
        }

        public static void GetRank(uint client, ref int rank)
        {
            rank = 0;
            if (!Players.is_valid(client))
            {
                return;
            }
            rank = Players[client].get_rank();
        }

        public static void SetRank(uint client, int rank)
        {
            if (!Players.is_valid(client))
            {
                return;
            }
            Players[client].rank = rank;
            pClient.Send_FLPACKET_SERVER_MISCOBJUPDATE_PLAYER_RANK(client, client, (uint)rank);
        }

        public static void GetMoneyNeededToNextRank(uint client, ref int money)
        {
            if (!Players.is_valid(client))
            {
                return;
            }
            money = Players[client].moneyNeededToNextRank;
        }

        public static void SetMoneyNeededToNextRank(uint client, int money)
        {
            if (!Players.is_valid(client))
            {
                return;
            }
            Players[client].moneyNeededToNextRank = money;
        }

        public static void RemoveCargo(uint client, ushort id, uint count)
        {
            if (!Players.is_valid(client))
            {
                return;
            }

            PlayerData player = Players[client];
            if (player.ship != 0)
            {
                GameObject? @object = null;
                StarSystem? system = null;
                if (!FindObject(player.ship, ref @object, ref system))
                {
                    return;
                }
                system.remove_cargo(@object, id, count);
                return;
            }
            player.remove_item(id, (int)count, true);
        }

        public static void SetShipAndLoadout(uint client, uint ship, EquipDescVector equipment)
        {
            if (!Players.is_valid(client))
            {
                return;
            }

            PlayerData player = Players[client];
            player.set_ship_archetype(ship);
            EquipDescList list = new EquipDescList();
            foreach (EquipDesc item in equipment.equip)
            {
                list.equip.push_back(item.Clone());
                list.equip.back().set_id(SUBOBJ_ID_NONE);
            }
            player.set_equipment(list);
        }

        public static int SetInitialPos(uint client, in Vector position)
        {
            if (!Players.is_valid(client))
            {
                return -2;
            }
            Players[client].position = position;
            return 0;
        }

        public static void SetInitialOrnt(uint client, in Matrix3 orientation)
        {
            if (!Players.is_valid(client))
            {
                return;
            }
            Players[client].orientation = orientation;
        }

        public static void ForceLand(uint client, uint @base)
        {
            Globals.Server.Dock(@base, client);
        }

        public static void DisplayMissionMessage(uint client, FmtStr text, MissionMessageType type, bool toGroup)
        {
            if (!Players.is_valid(client))
            {
                return;
            }

            CSetMissionMessage message = new CSetMissionMessage();
            message.text.CopyFrom(text);
            message.type = (uint)type;

            PlayerData player = Players[client];
            if ((int)type == 0)
            {
                player.set_skip_autosave();
            }

            if (toGroup && player.group != null)
            {
                player.group.SetMissionMessage(message);
            }
            else
            {
                pClient.Send_FLPACKET_SERVER_SET_MISSION_MESSAGE(client, message);
            }
        }

        public static void SetMissionObjectives(uint client, uint missionId, global::System.ReadOnlySpan<Pub.Player.MissionObjective> objectives, uint count, FmtStr title, byte missionType, FmtStr text)
        {
            if (!Players.is_valid(client))
            {
                return;
            }

            FLPACKET_SETMISSIONOBJECTIVES packet = new FLPACKET_SETMISSIONOBJECTIVES();
            packet.missionId = missionId;
            packet.objectiveCount = count;
            packet.title.CopyFrom(title);
            packet.missionType = missionType;
            packet.text.CopyFrom(text);
            packet.objectives = count != 0 ? Arrays.New<FLPACKET_MISSIONOBJECTIVE>((int)count) : null;
            for (uint i = 0; i < count; i++)
            {
                packet.objectives[i].text.CopyFrom(objectives[(int)i].text);
                packet.objectives[i].state = objectives[(int)i].state;
            }

            pClient.Send_FLPACKET_SERVER_SETMISSIONOBJECTIVES(client, packet);
            if (packet.objectives != null)
            {
                foreach (FLPACKET_MISSIONOBJECTIVE objective in packet.objectives)
                {
                    objective.Delete();
                }
            }
        }

        public static void SetMissionObjectiveState(uint client, uint missionId, int objective, uint state)
        {
            if (!Players.is_valid(client))
            {
                return;
            }

            FLPACKET_SETMISSIONOBJECTIVESTATE packet = new FLPACKET_SETMISSIONOBJECTIVESTATE();
            packet.missionId = missionId;
            packet.objective = (byte)objective;
            packet.state = state;
            pClient.Send_FLPACKET_SERVER_SETMISSIONOBJECTIVESTATE(client, packet);
        }

        public static void SetMsnID(uint client, uint mission, uint set_by, bool notifySave, uint saveStringId)
        {
            if (Players.is_valid(client))
            {
                PlayerData player = Players[client];
                player.missionID = mission;
                player.missionSetBy = set_by;
                if (notifySave)
                {
                    pClient.Send_FLPACKET_SERVER_MISSIONSAVEA(player.client, saveStringId);
                }
                pClient.Send_FLPACKET_SERVER_MISCOBJUPDATE_GROUP_MISSION(client, mission, set_by);
            }
        }

        public static void SendNNMessage(uint client, uint message)
        {
            if (message == 0 || !Players.is_valid(client))
            {
                return;
            }
            pClient.Send_FLPACKET_SERVER_SENDNNMESSAGE(client, message);
        }

        public static void PopUpDialog(uint client, FmtStr title, FmtStr text, uint buttons)
        {
            pClient.Send_FLPACKET_COMMON_POP_UP_DIALOG(client, title, text, buttons);
        }

        public static void ReturnBestPath(uint client, BestPath path)
        {
            pClient.Send_FLPACKET_COMMON_REQUEST_BEST_PATH(client, path);
        }

        public static void ReturnPlayerStats(uint client, PlayerStats stats)
        {
            pClient.Send_FLPACKET_COMMON_REQUEST_PLAYER_STATS(client, stats);
        }

        public static int SetCamera(uint client, in Transform transform)
        {
            if (!Players.is_valid(client))
            {
                return -2;
            }

            FLPACKET_SETCAMERA packet = new FLPACKET_SETCAMERA();
            packet.position = transform.Translation;
            packet.orientation = new Quaternion(transform.Orientation);
            pClient.Send_FLPACKET_SERVER_SET_CAMERA(client, packet);
            return 0;
        }

        public static int RevertCamera(uint client)
        {
            if (!Players.is_valid(client))
            {
                return -2;
            }
            pClient.Send_FLPACKET_SERVER_REVERT_CAMERA(client);
            return 0;
        }

        public static void LoadHint(uint client, CostumeHint hint)
        {
            pClient.Send_FLPACKET_SERVER_LOADHINT(client, hint);
        }

        public static void GetName(uint client, ref string name)
        {
            if (Players.is_valid(client))
            {
                string? text = Players.GetActiveCharacterName(client);
                name = text != null ? text : "<bad name>";
            }
        }

        public static void GetGroupMembers(uint client, StdVector<uint> members)
        {
            if (!Players.is_valid(client))
            {
                return;
            }
            CPlayerGroup? group = Players[client].group;
            if (group != null)
            {
                group.StoreMemberList(members);
            }
            else
            {
                members.push_back(client);
            }
        }

        public static void GetGroupSize(uint client, ref uint size)
        {
            if (!Players.is_valid(client))
            {
                return;
            }
            CPlayerGroup? group = Players[client].group;
            size = group != null ? group.GetMemberCount() : 1;
        }

        public static void IsGroupMember(uint client, uint other, ref bool member)
        {
            if (client == other)
            {
                member = true;
                return;
            }
            if (!Players.is_valid(client))
            {
                return;
            }
            CPlayerGroup? group = Players[client].group;
            member = group != null && group.IsMember(other);
        }

        public static void RemoveFromGroup(uint client)
        {
            if (!Players.is_valid(client))
            {
                return;
            }
            CPlayerGroup? group = Players[client].group;
            if (group == null)
            {
                return;
            }
            group.DelMember(client);
        }

        public static void RewardGroup(uint client, int money)
        {
            if (!Players.is_valid(client))
            {
                return;
            }
            CPlayerGroup? group = Players[client].group;
            if (group != null)
            {
                group.RewardMembers(money);
            }
            else
            {
                AdjustCash(client, money);
            }
        }
    }
}

internal static partial class pubPlayer_cpp
{
}
