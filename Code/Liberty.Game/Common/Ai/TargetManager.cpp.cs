
namespace Liberty.Game.Common
{
    using static Liberty.Game.Common.TargetManager_cpp;

    public partial class TargetManager
    {
        public partial class ZoneDensity
        {
            public ZoneDensity()
            {
                clear();
            }

            public void clear()
            {
                for (int i = 0; i < 3; i++)
                {
                    levels[i] = 0;
                }
            }

            public int get_level()
            {
                for (int level = 0; level < 3; level++)
                {
                    bool fits = true;
                    for (int i = 0; i < 3; i++)
                    {
                        if (levels[i] > DENSITY_LEVELS[level][i])
                        {
                            fits = false;
                        }
                    }
                    if (fits)
                    {
                        return level;
                    }
                }
                return 3;
            }

            public int[] levels = new int[3];
        }

        public TargetManager()
        {
            subtarget_distance = float.MaxValue;
            subtarget = SUBOBJ_ID_NONE;
        }

        public IObjRW? get_target()
        {
            IObjRW? target = null;
            state.ship.get().get_target(ref target);
            return target;
        }

        public ushort get_subtarget()
        {
            ushort id = SUBOBJ_ID_NONE;
            state.ship.get().get_subtarget(ref id);
            return id;
        }

        public bool init(PilotState? s)
        {
            if (s == null || s.ship.get() == null)
            {
                return false;
            }
            state = s;
            mode = 2;
            forcedTargetCount = 0;
            threat = 0.5f;
            combat_position = default;
            drift_time = 0.0f;
            drifting = false;
            return true;
        }

        public bool get_zone_density(IObjRW? obj, TargetManager.ZoneDensity density)
        {
            Universe.ISystem? system = state.db.get_system();
            uint properties = system.get_zone_properties(new Geometry.Sphere(obj.get_position(), 20.0f));
            if ((properties & 0x40000) != 0)
            {
                return false;
            }

            density.clear();
            if ((properties & 1) != 0)
            {
                density.levels[0] = 1;
            }
            if ((properties & 2) != 0)
            {
                density.levels[0] = 2;
            }
            if ((properties & 4) != 0)
            {
                density.levels[0] = 3;
            }
            if ((properties & 8) != 0)
            {
                density.levels[1] = 1;
            }
            if ((properties & 0x10) != 0)
            {
                density.levels[1] = 2;
            }
            if ((properties & 0x20) != 0)
            {
                density.levels[1] = 3;
            }
            if ((properties & 0x8000) != 0)
            {
                density.levels[2] = 1;
            }
            return true;
        }

        public bool in_field_range(IObjRW? obj, int field_targeting)
        {
            TargetManager.ZoneDensity density = new TargetManager.ZoneDensity();
            if (!get_zone_density(obj, density))
            {
                return false;
            }
            return density.get_level() <= field_targeting;
        }

        public void set_db(IObjDB? arg0)
        {
        }

        public void update(float dt)
        {
            if (drifting)
            {
                drift_time += dt;
                if (drift_time > COMBAT_DRIFT_TIME)
                {
                    drift_time = 0.0f;
                    combat_position = default;
                    drifting = false;
                }
            }
        }

        public void choose_target()
        {
            PathfindManager? pathfind = state.manager.pathfindManager;

            counts.clear();

            IObjRW? leader = state.formation.get_formation_leader();
            IObjRW? leader_target = null;
            bool follower = false;
            if (leader != null && leader != state.ship.get())
            {
                if (state.formation.leader_holds_fire)
                {
                    set_target(null, SUBOBJ_ID_NONE);
                    return;
                }
                follower = true;
                leader.get_target(ref leader_target);
                if (state.personality.job.wait_for_leader_target && leader_target == null)
                {
                    return;
                }
            }
            else
            {
                IDirectiveInfo? directive = state.manager.get_current_directive();
                bool no_fire = directive.kind == 1 && directive.fireWeapons == 0;
                int behavior = directive.behavior;
                if (behavior != 20 && behavior != 6 && no_fire)
                {
                    return;
                }
            }

            if (drifting)
            {
                return;
            }

            Vector pos = state.ship.get().get_position();
            if (mode == 0 && fast_length(combat_position - pos) >= state.personality.job.combat_drift_distance)
            {
                Pub.AI.ContentCallback? callback = state.manager.contentCallback;
                if (callback != null)
                {
                    callback.combat_drift_event();
                }
                drifting = true;
                set_mode(2);
                set_target(null, SUBOBJ_ID_NONE);
                return;
            }

            bool field_check = in_field_range(state.info.ship, state.personality.job.field_targeting);

            float limit = Reputation.HOSTILE_REPUTATION;
            StdVector<ShipInfo> ships = state.surroundings.get_ships();
            foreach (ShipInfo ship in ships)
            {
                float mine = 0.0f, theirs = 0.0f;
                ship.get_attitude(ref mine, ref theirs);
                if (mine <= Reputation.HOSTILE_REPUTATION)
                {
                    counts.hostile++;
                    if (mine <= Reputation.MIN_REPUTATION)
                    {
                        counts.enemies++;
                        if (fast_length(ship.get_transform().Translation - pos) < state.personality.get_range_threshold_value())
                        {
                            limit = Reputation.MIN_REPUTATION;
                        }
                    }
                }
            }

            float ratio = state.personality.get_toughness_ratio(state.personality.job.scene_toughness_threshold);
            threat = get_threat();
            if (threat != 0.0f && threat > ratio)
            {
                set_mode(1);
                return;
            }

            Vector dir = default;
            bool anywhere = pathfind.get_user_zone_direction(ref dir) == 0;

            int count = 0;
            ShipInfo?[] candidates = new ShipInfo?[16];
            foreach (ShipInfo ship in ships)
            {
                if (ship.is_player())
                {
                    CShip? cship = CShip.cast(ship.ship.cobject());
                    if (cship != null)
                    {
                        counts.player_attackers = cship.get_targeted_enemy_count();
                    }
                }

                for (int i = 0; i < forcedTargetCount; i++)
                {
                    if (ship.ship.get_id() == forcedTargets[i] && count < 16)
                    {
                        candidates[count++] = ship;
                    }
                }

                if ((ship.get_type() & 0xFDFF) != 0)
                {
                    float hit_pts = 1.0f;
                    ship.ship.get_status(ref hit_pts);
                    if (hit_pts == 0.0f)
                    {
                        continue;
                    }
                }

                if (!state.personality.job.allow_player_targeting && ship.is_player())
                {
                    continue;
                }
                if (!(ship.get_my_attitude() <= limit))
                {
                    continue;
                }
                if (!(fast_length(ship.ship.get_transform().Translation - pos) < state.personality.get_range_threshold_value()))
                {
                    continue;
                }
                if (leader != null && leader != state.ship.get())
                {
                    Vector d = ship.ship.get_transform().Translation - leader.get_position();
                    if (fast_length(d) > state.personality.job.maximum_leader_target_distance)
                    {
                        continue;
                    }
                }
                if (field_check && !in_field_range(ship.ship, state.personality.job.field_targeting))
                {
                    continue;
                }
                if (anywhere || pathfind.in_user_zone(ship.get_center(), ship.get_radius()))
                {
                    if (count < 16)
                    {
                        candidates[count++] = ship;
                    }
                }
            }

            counts.candidates = count;
            uint attack_weapons = 15;
            if (count > 0)
            {
                ShipInfo? chosen = pick_target(candidates, count, get_target(), ref attack_weapons);
                if (chosen != null)
                {
                    if (chosen.is_player())
                    {
                        counts.target_is_player = true;
                    }
                    weapons = attack_weapons;
                    set_target(chosen.ship, SUBOBJ_ID_NONE);
                    set_mode(0);

                    if (state.personality.job.force_attack_formation)
                    {
                        if (follower)
                        {
                            if (leader_target != get_target())
                            {
                                set_target(leader_target, SUBOBJ_ID_NONE);
                            }
                        }
                        else
                        {
                            IObjRW?[] followers = new IObjRW?[32];
                            CShip? self = CShip.cast(state.ship.get().cobject());
                            uint n = (uint)self.get_formation_followers(followers, 32);
                            for (uint i = 0; i < n; i++)
                            {
                                if (followers[i] != null && !followers[i].is_player())
                                {
                                    followers[i].set_target(chosen.ship, SUBOBJ_ID_NONE, -1);
                                }
                            }
                        }
                    }
                    return;
                }
            }

            set_target(null, SUBOBJ_ID_NONE);
            set_mode(2);
        }

        public void set_mode(int new_mode)
        {
            if (mode == new_mode)
            {
                return;
            }

            mode = new_mode;
            Pub.AI.ContentCallback? callback = state.manager.contentCallback;
            switch (new_mode)
            {
                case 0:
                    if (callback != null)
                    {
                        uint target_id = 0;
                        IObjRW? target = get_target();
                        if (target != null)
                        {
                            target_id = target.get_id();
                        }
                        callback.combat_state_notification((Pub.AI.ContentCallback.CSNType)0, state.ship.get().get_id(),
                            target_id);
                    }
                    combat_position = state.info.get_transform().Translation;
                    break;

                case 1:
                    if (callback != null)
                    {
                        callback.combat_state_notification((Pub.AI.ContentCallback.CSNType)2, state.ship.get().get_id(), 0);
                    }
                    break;

                case 2:
                    if (callback != null)
                    {
                        callback.combat_state_notification((Pub.AI.ContentCallback.CSNType)4, state.ship.get().get_id(), 0);
                    }
                    break;
            }
        }

        public float get_threat()
        {
            float hostile = 0.0f;
            float friendly = (float)state.ship.get().get_toughness();

            foreach (ShipInfo ship in state.surroundings.get_ships())
            {
                if ((ship.get_type() & 0x7F8110) != 0)
                {
                    if (ship.get_their_attitude() <= Reputation.HOSTILE_REPUTATION ||
                        ship.get_my_attitude() <= Reputation.HOSTILE_REPUTATION)
                    {
                        hostile += (float)ship.ship.get_toughness();
                    }
                    else if (ship.get_their_attitude() >= Reputation.FRIENDLY_REPUTATION)
                    {
                        friendly += (float)ship.ship.get_toughness();
                    }
                }
            }

            float total = friendly + hostile;
            if (total > 0.01f)
            {
                return hostile / total;
            }
            return 0.0f;
        }

        public bool in_attack_order(ShipInfo? info)
        {
            int orders = count_attack_orders(state.personality);
            for (int i = 0; i < orders; i++)
            {
                if ((info.get_type() & ATTACK_TYPE_MASKS[state.personality.job.attack_order[i].type]) != 0)
                {
                    return true;
                }
            }
            return false;
        }

        public void set_player_enemy_clamp(int min, int max)
        {
            player_enemy_clamp_min = min;
            player_enemy_clamp_max = max;
        }

        public ShipInfo? pick_target(global::System.Span<ShipInfo?> candidates, int count, IObjRW? current, ref uint target_weapons)
        {
            int n = 0;
            target_weapons = 15;

            int orders = count_attack_orders(state.personality);
            ShipInfo?[] matches = new ShipInfo?[16];
            for (int i = 0; i < orders && n == 0; i++)
            {
                ref readonly Pub.AI.Personality.JobStruct.AttackOrder order = ref state.personality.job.attack_order[i];
                uint types = ATTACK_TYPE_MASKS[order.type];
                for (int j = 0; j < count; j++)
                {
                    ShipInfo? candidate = candidates[j];
                    bool match = (candidate.get_type() & types) != 0;
                    if (candidate.ship.is_player())
                    {
                        match = (types & 0x30000) != 0;
                    }
                    if (match && fast_length(candidate.get_center() - state.ship.get().get_position()) <= order.distance)
                    {
                        matches[n++] = candidate;
                        target_weapons = order.weapons;
                    }
                }
            }

            int pick = -1;
            for (int k = 0; k < n; k++)
            {
                if (!matches[k].is_player())
                {
                    continue;
                }
                CShip? ship = CShip.cast(matches[k].ship.cobject());
                if (ship == null)
                {
                    continue;
                }
                int attackers = ship.get_targeted_enemy_count();
                if (attackers > player_enemy_clamp_max)
                {
                    if (n > 1)
                    {
                        global::System.Array.Copy(matches, k + 1, matches, k, n - (k + 1));
                        n--;
                        k--;
                        counts.player_dropped = true;
                        continue;
                    }
                    else
                    {
                        counts.player_crowded = true;
                    }
                }
                if (attackers < player_enemy_clamp_min)
                {
                    pick = k;
                    break;
                }
            }

            if (n > 0)
            {
                int r = CRuntime.rand() * n / 0x8000;
                if (pick != -1)
                {
                    r = pick;
                }
                else if (current != null)
                {
                    for (int k = 0; k < n; k++)
                    {
                        if (matches[k].ship == current)
                        {
                            r = k;
                            break;
                        }
                    }
                }
                return matches[r];
            }
            return null;
        }

        public bool set_target(IObjRW? target, ushort subtarget_id)
        {
            IObjRW? current = get_target();
            if (current != target)
            {
                if (current == null || target == null || current.get_id() != target.get_id())
                {
                    state.ship.get().set_target(target, subtarget_id, -1);
                }
                return true;
            }
            return false;
        }

        public override bool equipment(ushort id, uint type)
        {
            float distance = float.MaxValue;
            if (type == 0x80)
            {
                IObjRW? target = get_target();
                ref readonly Vector center = ref state.info.get_center();
                Vector position = new Vector(0.0f, 0.0f, 0.0f);
                target.get_sub_obj_center_of_mass(id, ref position);
                Vector target_center = TurnHelper.get_center(target);
                if (TurnHelper.clamped_dot(position - target_center, target_center - center) < 0.0f)
                {
                    distance = (target_center - state.info.get_center()).MagnitudeSquared();
                }
            }

            if (distance < subtarget_distance)
            {
                subtarget_distance = distance;
                subtarget = id;
            }
            return true;
        }

        public override bool collision_group(ushort arg0, uint arg1)
        {
            return false;
        }

        public Pub.AI.ScanResponse get_scan_response(uint arg0)
        {
            state.surroundings.invalidate();
            if (get_threat() >= state.personality.get_toughness_ratio(state.personality.job.loot_flee_threshold))
            {
                return (Pub.AI.ScanResponse)0;
            }
            return (Pub.AI.ScanResponse)1;
        }

        public int submit_forced_target(uint target)
        {
            if (forcedTargetCount >= 8)
            {
                return 0;
            }
            for (int i = 0; i < forcedTargetCount; i++)
            {
                if (forcedTargets[i] == target)
                {
                    return 0;
                }
            }
            forcedTargets[forcedTargetCount++] = target;
            return 1;
        }

        public int remove_forced_target(uint target)
        {
            for (int i = 0; i < forcedTargetCount; i++)
            {
                if (forcedTargets[i] == target)
                {
                    for (int j = i; j < forcedTargetCount - 1; j++)
                    {
                        forcedTargets[j] = forcedTargets[j + 1];
                    }
                    forcedTargetCount--;
                    return 1;
                }
            }
            return 0;
        }
    }

    internal static partial class TargetManager_cpp
    {
        internal const float COMBAT_DRIFT_TIME = 10.0f;
        internal static readonly int[][] DENSITY_LEVELS =
        {
            new int[] { 0, 0, 0 },
            new int[] { 1, 0, 0 },
            new int[] { 2, 1, 1 }
        };
        internal static readonly uint[] ATTACK_TYPE_MASKS =
        {
            0x10000, 0x20000, 0x100000, 0x40000, 0x80000, 0x200000, 0x80, 0x40, 0x1000, 0x2000, 0xCD3F, 0xFFFFFFFF, 0
        };
        internal const int ATTACK_ORDER_END = 12;
        internal static int player_enemy_clamp_min = 2;
        internal static int player_enemy_clamp_max = 2;

        internal static int count_attack_orders(Pub.AI.Personality personality)
        {
            int orders = 0;
            while (personality.job.attack_order[orders].type != ATTACK_ORDER_END)
            {
                orders++;
            }
            return orders;
        }
    }
}

namespace Liberty.Game.Server
{
    public static partial class Pub
    {
    }
}
