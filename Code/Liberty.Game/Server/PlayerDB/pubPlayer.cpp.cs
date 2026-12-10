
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

        public static int CfgInterfaceNotification(uint client, uint unknown, bool flag, int value)
        {
            if (!Players.is_valid(client))
            {
                return -2;
            }

            FLPACKET_CFGINTERFACENOTIFICATION info = new FLPACKET_CFGINTERFACENOTIFICATION();
            info.unknown00 = unknown;
            info.unknown08 = (byte)(flag ? 1 : 0);
            info.unknown04 = (uint)value;
            pClient.Send_FLPACKET_SERVER_CFGINTERFACENOTIFICATION(client, info);
            return 0;
        }

        public static int GetSystem(uint client, ref uint system)
        {
            if (!Players.is_valid(client))
            {
                return -2;
            }
            system = Players[client].system;
            return 0;
        }

        public static int GetShip(uint client, ref uint ship)
        {
            if (!Players.is_valid(client))
            {
                return -2;
            }
            ship = Players[client].ship;
            return 0;
        }

        public static int GetShipID(uint client, ref uint arch_id)
        {
            if (!Players.is_valid(client))
            {
                return -2;
            }
            arch_id = Players[client].shipArchetype;
            return 0;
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

        public static int GetBase(uint client, ref uint @base)
        {
            if (!Players.is_valid(client))
            {
                return -2;
            }
            @base = Players[client].@base;
            return 0;
        }

        public static int GetLocation(uint client, ref uint location)
        {
            if (!Players.is_valid(client))
            {
                return -2;
            }
            location = Players[client].location;
            return 0;
        }

        public static int GetCharacter(uint client, ref uint character)
        {
            if (!Players.is_valid(client))
            {
                return -2;
            }
            character = Players[client].unknown3FC;
            return 0;
        }

        public static int GetRelativeHealth(uint client, ref float health)
        {
            health = -1.0f;
            if (!Players.is_valid(client))
            {
                return -2;
            }
            health = Players[client].get_relative_health();
            return 0;
        }

        public static int EnumerateCargo(uint client, Pub.CargoEnumerator enumerator)
        {
            if (!Players.is_valid(client))
            {
                return -2;
            }

            foreach (EquipDesc item in Players[client].get_equip_desc_list().equip)
            {
                if (!item.is_equipped())
                {
                    enumerator.cargo(Arch2Good(item.get_arch_id()), item.get_count(), item.get_id());
                }
            }
            return 0;
        }

        public static int GetRemainingHoldSize(uint client, ref float volume)
        {
            uint archID = 0;
            uint holdSize = 0;
            GetShipID(client, ref archID);
            Pub.GetCargoHoldSize(archID, ref holdSize);

            int result = -2;
            float occupied = 0.0f;
            if (Players.is_valid(client))
            {
                occupied = Players[client].get_equip_desc_list().get_cargo_space_occupied();
                result = 0;
            }
            volume = holdSize - occupied;
            return result;
        }

        public static int GetAssetValue(uint client, ref float value)
        {
            value = 0.0f;
            uint archID = 0;
            GetShipID(client, ref archID);
            if ((archID & ID_MASK) == 0)
            {
                return -2;
            }
            GoodInfo? shipGood = GoodList_get().find_by_ship_arch(archID);
            if (shipGood == null)
            {
                return -2;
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
            return 0;
        }

        public static int InspectCash(uint client, ref int cash)
        {
            cash = 0;
            if (!Players.is_valid(client))
            {
                return -2;
            }
            cash = Players[client].get_money();
            return 0;
        }

        public static int AdjustCash(uint client, int amount)
        {
            if (!Players.is_valid(client))
            {
                return -2;
            }
            Players[client].adjust_cash(amount, true);
            return 0;
        }

        public static int GetRank(uint client, ref int rank)
        {
            rank = 0;
            if (!Players.is_valid(client))
            {
                return -2;
            }
            rank = Players[client].get_rank();
            return 0;
        }

        public static int SetRank(uint client, int rank)
        {
            if (!Players.is_valid(client))
            {
                return -2;
            }
            Players[client].rank = rank;
            pClient.Send_FLPACKET_SERVER_MISCOBJUPDATE_3(client, client, (uint)rank);
            return 0;
        }

        public static int GetMoneyNeededToNextRank(uint client, ref int money)
        {
            if (!Players.is_valid(client))
            {
                return -2;
            }
            money = Players[client].moneyNeededToNextRank;
            return 0;
        }

        public static int SetMoneyNeededToNextRank(uint client, int money)
        {
            if (!Players.is_valid(client))
            {
                return -2;
            }
            Players[client].moneyNeededToNextRank = money;
            return 0;
        }

        public static int GetNumKills(uint client, ref int kills)
        {
            if (!Players.is_valid(client))
            {
                kills = -1;
                return -2;
            }
            kills = Players[client].numKills;
            return 0;
        }

        public static int SetNumKills(uint client, int kills)
        {
            if (!Players.is_valid(client))
            {
                return -2;
            }
            PlayerData player = Players[client];
            player.numKills = kills;
            pClient.Send_FLPACKET_SERVER_SETNUMKILLS(player.client, (uint)kills);
            return 0;
        }

        public static int GetNumMissionSuccesses(uint client, ref int count)
        {
            if (!Players.is_valid(client))
            {
                count = -1;
                return -2;
            }
            count = Players[client].numMissionSuccesses;
            return 0;
        }

        public static int SetNumMissionSuccesses(uint client, int count)
        {
            if (!Players.is_valid(client))
            {
                return -2;
            }
            PlayerData player = Players[client];
            player.numMissionSuccesses = count;
            pClient.Send_FLPACKET_SERVER_SETMISSIONSUCCESSES(player.client, (uint)count);
            return 0;
        }

        public static int GetNumMissionFailures(uint client, ref int count)
        {
            if (!Players.is_valid(client))
            {
                count = -1;
                return -2;
            }
            count = Players[client].numMissionFailures;
            return 0;
        }

        public static int SetNumMissionFailures(uint client, int count)
        {
            if (!Players.is_valid(client))
            {
                return -2;
            }
            PlayerData player = Players[client];
            player.numMissionFailures = count;
            pClient.Send_FLPACKET_SERVER_SETMISSIONFAILURES(player.client, (uint)count);
            return 0;
        }

        public static int AddCargo(uint client, uint good, uint count, float status, bool mission)
        {
            if (!Players.is_valid(client))
            {
                return -2;
            }
            if (status < 0.0f || status > 1.0f)
            {
                return -4;
            }

            PlayerData player = Players[client];
            if (player.ship != 0)
            {
                GameObject? @object = null;
                StarSystem? system = null;
                if (!FindObject(player.ship, ref @object, ref system))
                {
                    return -2;
                }
                system.add_cargo(@object, Good2Arch(good), count, status, mission);
                return 0;
            }
            player.add_cargo(Good2Arch(good), (int)count, status, mission, true);
            return 0;
        }

        public static int RemoveCargo(uint client, ushort id, uint count)
        {
            if (!Players.is_valid(client))
            {
                return -2;
            }

            PlayerData player = Players[client];
            if (player.ship != 0)
            {
                GameObject? @object = null;
                StarSystem? system = null;
                if (!FindObject(player.ship, ref @object, ref system))
                {
                    return -2;
                }
                system.remove_cargo(@object, id, count);
                return 0;
            }
            player.remove_item(id, (int)count, true);
            return 0;
        }

        public static int SetShipAndLoadout(uint client, uint ship, EquipDescVector equipment)
        {
            if (!Players.is_valid(client))
            {
                return -2;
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
            return 0;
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

        public static int SetInitialOrnt(uint client, in Matrix3 orientation)
        {
            if (!Players.is_valid(client))
            {
                return -2;
            }
            Players[client].orientation = orientation;
            return 0;
        }

        public static int ForceLand(uint client, uint @base)
        {
            Globals.Server.Dock(@base, client);
            return 0;
        }

        public static int DisplayMissionMessage(uint client, FmtStr text, MissionMessageType type, bool flag)
        {
            if (!Players.is_valid(client))
            {
                return -2;
            }

            CSetMissionMessage message = new CSetMissionMessage();
            message.text.CopyFrom(text);
            message.unknown18 = (uint)type;

            PlayerData player = Players[client];
            if ((int)type == 0)
            {
                player.set_skip_autosave();
            }

            if (flag && player.group != null)
            {
                player.group.SetMissionMessage(message);
            }
            else
            {
                pClient.Send_FLPACKET_SERVER_SET_MISSION_MESSAGE(client, message);
            }
            return 0;
        }

        public static int SetMissionObjectives(uint client, uint unknown, global::System.ReadOnlySpan<Pub.Player.MissionObjective> objectives, uint count, FmtStr title, byte flag, FmtStr text)
        {
            if (!Players.is_valid(client))
            {
                return -2;
            }

            FLPACKET_SETMISSIONOBJECTIVES packet = new FLPACKET_SETMISSIONOBJECTIVES();
            packet.unknown00 = unknown;
            packet.objectiveCount = count;
            packet.unknown0C.CopyFrom(title);
            packet.unknown3C = flag;
            packet.unknown24.CopyFrom(text);
            packet.objectives = count != 0 ? Arrays.New<FLPACKET_MISSIONOBJECTIVE>((int)count) : null;
            for (uint i = 0; i < count; i++)
            {
                packet.objectives[i].text.CopyFrom(objectives[(int)i].text);
                packet.objectives[i].unknown18 = objectives[(int)i].unknown00;
            }

            pClient.Send_FLPACKET_SERVER_SETMISSIONOBJECTIVES(client, packet);
            if (packet.objectives != null)
            {
                foreach (FLPACKET_MISSIONOBJECTIVE objective in packet.objectives)
                {
                    objective.Delete();
                }
            }
            return 0;
        }

        public static int ReplaceMissionObjective(uint client, uint unknown, uint index, Pub.Player.MissionObjective objective)
        {
            if (!Players.is_valid(client))
            {
                return -2;
            }

            FLPACKET_REPLACEMISSIONOBJECTIVE packet = new FLPACKET_REPLACEMISSIONOBJECTIVE();
            packet.unknown00 = unknown;
            packet.unknown20 = (byte)index;
            packet.text.CopyFrom(objective.text);
            packet.unknown1C = objective.unknown00;
            pClient.Send_FLPACKET_SERVER_REPLACEMISSIONOBJECTIVE(client, packet);
            return 0;
        }

        public static int SetMissionObjectiveState(uint client, uint unknown, int state, uint index)
        {
            if (!Players.is_valid(client))
            {
                return -2;
            }

            FLPACKET_SETMISSIONOBJECTIVESTATE packet = new FLPACKET_SETMISSIONOBJECTIVESTATE();
            packet.unknown00 = unknown;
            packet.unknown04 = (byte)state;
            packet.unknown08 = index;
            pClient.Send_FLPACKET_SERVER_SETMISSIONOBJECTIVESTATE(client, packet);
            return 0;
        }

        public static int GetMsnID(uint client, ref uint mission)
        {
            if (Players.is_valid(client))
            {
                mission = Players[client].missionID;
            }
            return 0;
        }

        public static int SetMsnID(uint client, uint mission, uint set_by, bool flag, uint unknown)
        {
            if (Players.is_valid(client))
            {
                PlayerData player = Players[client];
                player.missionID = mission;
                player.missionSetBy = set_by;
                if (flag)
                {
                    pClient.Send_FLPACKET_SERVER_MISSIONSAVEA(player.client, unknown);
                }
                pClient.Send_FLPACKET_SERVER_MISCOBJUPDATE_7(client, mission, set_by);
            }
            return 0;
        }

        public static int SetStoryCue(uint client, uint cue)
        {
            if (!Players.is_valid(client))
            {
                return -2;
            }
            pClient.Send_FLPACKET_SERVER_SET_STORY_CUE(client, cue);
            return 0;
        }

        public static int SendNNMessage(uint client, uint message)
        {
            if (message == 0 || !Players.is_valid(client))
            {
                return -4;
            }
            pClient.Send_FLPACKET_SERVER_SENDNNMESSAGE(client, message);
            return 0;
        }

        public static int PopUpDialog(uint client, FmtStr title, FmtStr text, uint buttons)
        {
            pClient.Send_FLPACKET_COMMON_POP_UP_DIALOG(client, title, text, buttons);
            return 0;
        }

        public static int ReturnBestPath(uint client, BestPath path)
        {
            pClient.Send_FLPACKET_COMMON_REQUEST_BEST_PATH(client, path);
            return 0;
        }

        public static int ReturnPlayerStats(uint client, PlayerStats stats)
        {
            pClient.Send_FLPACKET_COMMON_REQUEST_PLAYER_STATS(client, stats);
            return 0;
        }

        public static int SetCamera(uint client, in Transform transform, float fov, float unknown)
        {
            if (!Players.is_valid(client))
            {
                return -2;
            }

            FLPACKET_SETCAMERA packet = new FLPACKET_SETCAMERA();
            packet.unknown00 = transform.Translation;
            packet.unknown0C = new Quaternion(transform.Orientation);
            packet.unknown1C = fov;
            packet.unknown20 = unknown;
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

        public static int LoadHint(uint client, CostumeHint hint)
        {
            pClient.Send_FLPACKET_SERVER_LOADHINT(client, hint);
            return 0;
        }

        public static int SetMonkey(uint client)
        {
            if (!Players.is_valid(client))
            {
                return -2;
            }
            Players[client].baseCostume.head = MONKEY_HEAD;
            return 0;
        }

        public static int SetRobot(uint client)
        {
            if (!Players.is_valid(client))
            {
                return -2;
            }
            ref Costume costume = ref Players[client].baseCostume;
            costume.head = 0;
            costume.body = ROBOT_BODY;
            costume.leftHand = ROBOT_LEFT_HAND;
            costume.rightHand = ROBOT_RIGHT_HAND;
            return 0;
        }

        public static int SetTrent(uint client)
        {
            if (!Players.is_valid(client))
            {
                return -2;
            }
            GetCostumeDescriptions().get_costume(TRENT_COSTUME, ref Players[client].baseCostume);
            return 0;
        }

        public static int GetGender(uint arg0, ref int gender)
        {
            gender = 1;
            return 0;
        }

        public static int GetBody(uint arg0, ref uint body)
        {
            body = 0;
            return 0;
        }

        public static int SetCostume(uint arg0, int arg1)
        {
            return 0;
        }

        public static int GetName(uint client, ref string name)
        {
            if (Players.is_valid(client))
            {
                string? text = Players.GetActiveCharacterName(client);
                name = text != null ? text : "<bad name>";
            }
            return 0;
        }

        public static int GetGroupMembers(uint client, StdVector<uint> members)
        {
            if (!Players.is_valid(client))
            {
                return -2;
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
            return 0;
        }

        public static int GetGroupSize(uint client, ref uint size)
        {
            if (!Players.is_valid(client))
            {
                return -2;
            }
            CPlayerGroup? group = Players[client].group;
            size = group != null ? group.GetMemberCount() : 1;
            return 0;
        }

        public static int IsGroupMember(uint client, uint other, ref bool member)
        {
            if (client == other)
            {
                member = true;
                return 0;
            }
            if (!Players.is_valid(client))
            {
                return -2;
            }
            CPlayerGroup? group = Players[client].group;
            member = group != null && group.IsMember(other);
            return 0;
        }

        public static int RemoveFromGroup(uint client)
        {
            if (!Players.is_valid(client))
            {
                return -2;
            }
            CPlayerGroup? group = Players[client].group;
            if (group == null)
            {
                return -3;
            }
            group.DelMember(client);
            return 0;
        }

        public static int RewardGroup(uint client, int money)
        {
            if (!Players.is_valid(client))
            {
                return -2;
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
            return 0;
        }
    }
}

internal static partial class pubPlayer_cpp
{
    internal const uint MONKEY_HEAD = 0x88DB0044;
    internal const uint ROBOT_BODY = 0x8DFFC147;
    internal const uint ROBOT_LEFT_HAND = 0x9DC4C883;
    internal const uint ROBOT_RIGHT_HAND = 0x93582D4F;
    internal const int TRENT_COSTUME = -1205559545;
}
