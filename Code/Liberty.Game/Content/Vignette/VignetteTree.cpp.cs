
namespace Liberty.Game.Content;
using static Liberty.Game.Content.VignetteTree_cpp;

public partial class VignetteParams
{
    public VignetteParams()
    {
        offer_group = unchecked((uint)-1);
        enemy_group = unchecked((uint)-1);
        reward = 0;
        rep_reward = 0.0f;
        rep_hit = 0.0f;
        offer_base = 0;
        difficulty = 0.0f;
        zone = 0;
        position = new Vector(0.0f, 0.0f, 0.0f);
        player = 0;
        system = 0;
    }
}

public partial class VignetteDecisionTree
{
    public VignetteDecisionTree()
    {
        loaded = false;
        built = false;
        root = unchecked((uint)-1);

        using INI_Reader ini = new();

        if (OpenDataIni("RandomMissions\\NpcRankToDiff.ini", ini))
        {
            LoadRankDifficulties(ini);
            ini.close();
        }

        if (OpenDataIni("RandomMissions\\Diff2Money.ini", ini))
        {
            ReadDiff2Money(ini);
            ini.close();
        }

        if (OpenDataIni("RandomMissions\\RMLootInfo.ini", ini))
        {
            ReadBonusLoot(ini);
            ini.close();
        }

        if (OpenDataIni("RandomMissions\\SolarFormations.ini", ini))
        {
            ReadSolarFormations(ini);
            ini.close();
        }

        if (OpenDataIni("RandomMissions\\KillableSolars.ini", ini))
        {
            ReadKillableSolars(ini);
            ini.close();
        }

        if (OpenDataIni("RandomMissions\\VignetteCriticalLoot.ini", ini))
        {
            ReadVignetteCriticalLoot(ini);
            ini.close();
        }

        if (OpenDataIni("RandomMissions\\VignetteParams.ini", ini))
        {
            load(ini);
            ini.close();
        }
    }

    protected override void Destruct()
    {
        if (loaded)
        {
            reset();
        }
        base.Destruct();
    }

    public override void load(INI_Reader ini)
    {
        while (ini.read_header())
        {
            VignetteNode node = new();
            if (ini.is_header("DecisionNode") || ini.is_header("DocumentationNode") || ini.is_header("DataNode"))
            {
                node.read(ini);
            }
            nodes.insert(new StdPair<uint, VignetteNode>(node.id, node));
        }

        build();
        loaded = true;
    }

    public override void reset()
    {
        loaded = false;
        built = false;
        root = unchecked((uint)-1);
        leaves.clear();
        nodes.clear();
    }

    public override bool create(VignetteParams @params, RefPtr<EncounterDesc> desc, VignetteTreePath path)
    {
        LoadPendingSystem(@params.system);
        desc.release();

        if (@params.offer_group == unchecked((uint)-1) || @params.enemy_group == unchecked((uint)-1) ||
            @params.reward <= 0 || !(@params.rep_reward > 0.0f) || !(@params.rep_hit < 0.0f) || @params.offer_base == 0 ||
            !(@params.difficulty >= DIFFICULTY_MIN) || !(@params.difficulty <= DIFFICULTY_MAX) || @params.zone == 0 ||
            @params.position.X * @params.position.X + @params.position.Y * @params.position.Y +
            @params.position.Z * @params.position.Z == 0.0f || @params.player == 0 || @params.system == 0)
        {
            return false;
        }

        uint leaf = pick_leaf(@params);
        if (leaf == unchecked((uint)-1) || !find_path(path, leaf, @params.difficulty, @params.offer_group))
        {
            return false;
        }
        return make_encounter(path, @params, desc);
    }

    internal uint pick_leaf(VignetteParams @params)
    {
        weighted_vector<uint> found = new();
        foreach (uint id in leaves)
        {
            VignetteNode node = nodes.find(id).Value.second;
            if (node.fits(@params))
            {
                found.push_back(new StdPair<uint, float>(node.id, node.data.weight));
            }
        }

        StdVector<StdPair<uint, float>>.Iterator pick = found.Pick();
        return pick != found.end() ? pick.Value.first : unchecked((uint)-1);
    }

    internal void find_paths(StdVector<VignetteTreePath> paths, StdList<bool> path, uint id, VignetteRange range, uint group)
    {
        VignetteNode node = nodes.find(id).Value.second;

        if (node.parents.empty())
        {
            paths.push_back(new VignetteTreePath());
            VignetteTreePath steps = paths.back();
            foreach (bool step in path)
            {
                steps.push_back(step);
            }
            return;
        }

        foreach (uint parent_id in node.parents)
        {
            VignetteNode parent = nodes.find(parent_id).Value.second;
            bool first = parent.children[0] == id;

            if (parent.ranges.overlaps(in range) &&
                (parent.data.offer_groups.empty() || parent.data.offer_groups.contains(group)))
            {
                VignetteRange above = new();
                above.low = range.low - parent.data.difficulty.high;
                above.high = range.high - parent.data.difficulty.low;

                path.push_front(first);
                find_paths(paths, path, parent.id, above, group);
                path.pop_front();
            }
        }
    }

    internal VignetteTreePath? pick_path(StdVector<VignetteTreePath> paths)
    {
        weighted_vector<VignetteTreePath?> chances = new();

        foreach (VignetteTreePath path in paths)
        {
            float chance = 1.0f;
            uint id = root;
            foreach (bool first in path)
            {
                VignetteNode node = nodes.find(id).Value.second;
                chance *= first ? node.get_first_chance() : 1.0f - node.get_first_chance();
                id = StepChild(node, first);
            }
            chances.push_back(new StdPair<VignetteTreePath?, float>(path, chance));
        }

        StdVector<StdPair<VignetteTreePath?, float>>.Iterator pick = chances.Pick();
        return pick != chances.end() ? pick.Value.first : null;
    }

    internal bool find_path(VignetteTreePath path, uint leaf, float difficulty, uint group)
    {
        StdVector<VignetteTreePath> paths = new(() => new VignetteTreePath());
        StdList<bool> steps = new();
        find_paths(paths, steps, leaf, new VignetteRange(difficulty, difficulty), group);

        VignetteTreePath? picked = pick_path(paths);
        if (picked == null)
        {
            return false;
        }
        path.CopyFrom(picked);
        return true;
    }

    internal void disable(StdVector<uint> children)
    {
        foreach (uint id in children)
        {
            VignetteNode child = nodes.find(id).Value.second;
            if (child.implemented)
            {
                child.implemented = false;
                disable(child.children);
            }
        }
    }

    internal void add_ranges(uint id)
    {
        VignetteNode node = nodes.find(id).Value.second;

        if (node.ranges.ranges.empty())
        {
            node.ranges.add(in node.data.difficulty);
        }

        foreach (uint child_id in node.children)
        {
            VignetteNode child = nodes.find(child_id).Value.second;
            VignetteRangeList child_ranges = node.ranges.Clone();
            child_ranges.shift(in child.data.difficulty);
            child.ranges.add(child_ranges);
            add_ranges(child.id);
        }
    }

    internal void build()
    {
        if (built)
        {
            return;
        }

        for (StdMap<uint, VignetteNode>.Iterator entry = nodes.begin(); entry != nodes.end(); ++entry)
        {
            foreach (uint child in entry.Value.second.children)
            {
                nodes[child].parents.push_back(entry.Value.second.id);
            }
        }

        root = nodes.begin().Value.first;
        while (!nodes.find(root).Value.second.parents.empty())
        {
            root = nodes.find(root).Value.second.parents[0];
        }

        foreach (ref StdPair<uint, VignetteNode> entry in nodes)
        {
            if (!entry.second.implemented)
            {
                disable(entry.second.children);
            }
        }

        foreach (ref StdPair<uint, VignetteNode> entry in nodes)
        {
            if (entry.second.implemented && entry.second.children.empty())
            {
                leaves.push_back(entry.second.id);
            }
        }

        add_ranges(root);
        built = true;
    }

    internal void add_rules(VignetteParams @params, RefPtr<EncounterDesc> desc, VignetteObjectiveTexts objectives)
    {
        BattleEncounterDesc? battle = (BattleEncounterDesc?)desc.@object;

        foreach (ref StdPair<int, EncounterText> text in objectives)
        {
            EncounterObjective? rule;
            if (text.first == OBJECTIVE_GUIDE_TO_PRE_BATTLE || text.first == OBJECTIVE_GUIDE_TO_MAIN_BATTLE ||
                text.first == OBJECTIVE_GUIDE_TO_MAIN_FROM_PRE)
            {
                EncounterObjective objective = new(text.second);
                objective.set_target(@params.system, OBJECTIVE_MARKER_VALUE, @params.position);
                rule = objective;
            }
            else
            {
                rule = new EncounterObjectsObjective(text.second);
            }

            EncounterRuleTable? table = null;
            switch (text.first)
            {
                case OBJECTIVE_GUIDE_TO_PRE_BATTLE:
                case OBJECTIVE_GUIDE_TO_MAIN_BATTLE:
                case OBJECTIVE_RETURN_TO_BATTLE:
                case OBJECTIVE_DESTROY_LOOT:
                case OBJECTIVE_TRACTOR_LOOT:
                case OBJECTIVE_RETURN_LOOT:
                case OBJECTIVE_JETTISON_LOOT:
                    table = battle!.spawner.table;
                    break;
                case OBJECTIVE_KILL_BIG_SOLAR:
                case OBJECTIVE_KILL_OTHER_SOLARS:
                    table = battle!.main_solars.table;
                    break;
                case OBJECTIVE_GUIDE_TO_MAIN_FROM_PRE:
                case OBJECTIVE_PB_KILL_SHIPS:
                case OBJECTIVE_PB_KILL_BIG_SHIPS:
                case OBJECTIVE_PB_DONT_KILL_SHIPS:
                    table = battle!.pre_battle.table;
                    break;
                case OBJECTIVE_MB_KILL_SHIPS:
                case OBJECTIVE_MB_KILL_BIG_SHIPS:
                case OBJECTIVE_MB_DONT_KILL_SHIPS:
                    table = battle!.main_battle.table;
                    break;
            }
            if (table == null)
            {
                rule.Delete();
                continue;
            }

            int type = text.first;
            switch (type)
            {
                case OBJECTIVE_PB_KILL_SHIPS:
                case OBJECTIVE_MB_KILL_SHIPS:
                    type = OBJECTIVE_KILL_SHIPS;
                    break;
                case OBJECTIVE_PB_KILL_BIG_SHIPS:
                case OBJECTIVE_MB_KILL_BIG_SHIPS:
                    type = OBJECTIVE_KILL_BIG_SHIPS;
                    break;
                case OBJECTIVE_PB_DONT_KILL_SHIPS:
                case OBJECTIVE_MB_DONT_KILL_SHIPS:
                    type = OBJECTIVE_DONT_KILL_SHIPS;
                    break;
            }

            table.insert(new StdPair<int, EncounterObjective?>(type, rule));
        }
    }

    internal void add_texts(VignetteParams @params, VignetteTreePath path, RefPtr<EncounterDesc> desc)
    {
        EncounterDesc? encounter = desc.@object;
        FmtStr title = encounter!.title;
        FactionProps? offer_props = FindFactionProps(@params.offer_group);
        FactionProps? enemy_props = FindFactionProps(@params.enemy_group);
        bool offer_singular = offer_props != null && offer_props.singular;
        bool enemy_singular = enemy_props != null && enemy_props.singular;
        VignetteNode? node = nodes.find(root).Value.second;
        VignetteObjectiveTexts objectives = new();

        title.begin_mad_lib(OFFER_TEXT);

        for (StdVector<bool>.Iterator step = path.begin(); ; ++step)
        {
            foreach (ref StdPair<int, EncounterText> text in node!.data.objective_texts)
            {
                objectives[text.first].CopyFrom(text.second);
            }

            if (!node.data.offer_texts.empty())
            {
                StdVector<VignetteOfferText>.Iterator text = RandomElement(ref node.data.offer_texts);
                if (!text.Value.append_mode)
                {
                    title.clear();
                    title.begin_mad_lib(OFFER_TEXT);
                }
                text.Value.append(offer_singular, enemy_singular, title, encounter);
            }

            if (!node.data.reward_text.is_empty())
            {
                encounter.reward_text.CopyFrom(node.data.reward_text);
            }
            if (!node.data.failure_text.is_empty())
            {
                encounter.failure_text.CopyFrom(node.data.failure_text);
            }

            if (node.children.empty())
            {
                break;
            }
            node = nodes.find(StepChild(node, step.Value)).Value.second;
        }

        add_rules(@params, desc, objectives);
        title.end_mad_lib();
    }

    internal void add_comms(VignetteTreePath path, BattleEncounterDesc? battle)
    {
        VignetteNode? node = nodes.find(root).Value.second;
        StdVector<bool>.Iterator step = path.begin();

        for (;;)
        {
            foreach (VignetteCommLine line in node!.data.comm_sequence)
            {
                battle!.spawner.conditions.push_back(new EncounterCondition());
                EncounterCondition condition = battle.spawner.conditions.back();
                condition.@event = line.@event;
                condition.delay = RandomBetween(line.min_delay, line.max_delay);

                foreach (SceneString voice in line.lines)
                {
                    EncounterCommLine comm = new();
                    comm.audience = line.receiver;
                    comm.speaker = voice.id;
                    comm.line = Text.Fit(voice.text, 64 - 1);
                    condition.lines.push_back(comm);
                }
            }

            if (node.children.empty())
            {
                break;
            }
            node = nodes.find(StepChild(node, step.Value)).Value.second;
            ++step;
        }
    }

    internal bool make_encounter(VignetteTreePath path, VignetteParams @params, RefPtr<EncounterDesc> desc)
    {
        SystemInfo? system = GetSystemInfo(@params.system);
        SystemZone? zone = system != null ? system.find_zone(@params.zone) : null;
        if (zone == null)
        {
            return false;
        }

        VignetteStage? stage = new VignetteStage();
        uint zone_type = zone.type;
        VignetteNode? node = nodes.find(root).Value.second;

        foreach (bool first in path)
        {
            if ((zone_type & node!.data.zone_types) == 0)
            {
                stage?.Delete();
                return false;
            }

            if (stage!.select(node, first) && stage.decided())
            {
                VignetteStage? next = stage.next();
                stage.Delete();
                stage = next;
            }

            node = nodes.find(StepChild(node, first)).Value.second;
        }

        bool ok = stage!.create(@params, desc);
        stage.Delete();
        if (!ok || desc.@object == null)
        {
            return false;
        }

        desc.@object.system = GetSystemInfo(@params.system);
        desc.@object.offer_group = @params.offer_group;
        desc.@object.enemy_group = @params.enemy_group;

        float difficulty = @params.difficulty;
        float level;
        if (difficulty < 0.900376)
        {
            level = (float)(15.193 * difficulty * difficulty * difficulty - 28.236 * difficulty * difficulty +
                28.682 * difficulty - 1.0113);
        }
        else
        {
            level = (float)(global::System.Math.Log(difficulty) * 6.3693 + 13.668);
        }
        if (level < 0.0f)
        {
            level = 0.0f;
        }
        float rounded = (float)DoubleToInt(global::System.Math.Floor(level + 0.5));
        desc.@object.level = 1.0f < rounded ? rounded : 1.0f;

        desc.@object.reward = @params.reward;
        desc.@object.rep_hit = @params.rep_hit;
        desc.@object.rep_reward = @params.rep_reward;
        desc.@object.offer_base = @params.offer_base;
        FactionProps? offer_props = FindFactionProps(@params.offer_group);
        desc.@object.mc_costume = offer_props != null ? offer_props.mc_costume : 0;
        Pub.GetVoiceID(ref desc.@object.voice, "mc_leg_m01");
        add_texts(@params, path, desc);

        if (desc.@object.kind > 0 && desc.@object.kind <= 3)
        {
            add_comms(path, (BattleEncounterDesc?)desc.@object);
        }
        return true;
    }
}

internal static partial class VignetteTree_cpp
{
    internal static VignetteDecisionTree s_vignette_tree;

    internal static void ReadDiff2Money(INI_Reader ini)
    {
        while (ini.read_header())
        {
            if (!ini.is_header("Diff2Money"))
            {
                continue;
            }

            while (ini.read_value())
            {
                if (ini.is_value("Diff2Money"))
                {
                    float difficulty = ini.get_value_float(0);
                    int money = ini.get_value_int(1);
                    VignetteGenerator.money.insert(new StdPair<float, int>(difficulty, money));
                }
            }
        }
    }

    internal const uint OFFER_TEXT = 0x50001;

    internal static uint StepChild(VignetteNode node, bool first)
    {
        return first ? node.children[0] : node.children[1];
    }
}
