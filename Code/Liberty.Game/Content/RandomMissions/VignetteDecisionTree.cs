using System.Collections.Generic;
using Liberty.Game.Content.Encounters;
using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.RandomMissions;

public class VignetteDecisionTree : VignetteGenerator
{
    internal bool _built;

    internal uint _root;

    internal List<uint> _leaves = new();

    internal SortedDictionary<uint, VignetteNode> _nodes = new();

    public VignetteDecisionTree()
    {
        _built = false;
        _root = unchecked((uint)-1);

        IniFileReader ini = new();

        if (ContentData.OpenIni("RandomMissions\\NpcRankToDiff.ini", ini))
        {
            VignetteTables.LoadRankDifficulties(ini);
            ini.Close();
        }

        if (ContentData.OpenIni("RandomMissions\\Diff2Money.ini", ini))
        {
            ReadDifficultyToMoney(ini);
            ini.Close();
        }

        if (ContentData.OpenIni("RandomMissions\\RMLootInfo.ini", ini))
        {
            BonusLoot.Read(ini);
            ini.Close();
        }

        if (ContentData.OpenIni("RandomMissions\\SolarFormations.ini", ini))
        {
            SolarFormation.ReadAll(ini);
            ini.Close();
        }

        if (ContentData.OpenIni("RandomMissions\\KillableSolars.ini", ini))
        {
            KillableSolar.ReadAll(ini);
            ini.Close();
        }

        if (ContentData.OpenIni("RandomMissions\\VignetteCriticalLoot.ini", ini))
        {
            CriticalLoot.Read(ini);
            ini.Close();
        }

        if (ContentData.OpenIni("RandomMissions\\VignetteParams.ini", ini))
        {
            Load(ini);
            ini.Close();
        }
    }

    public void Load(IniFileReader ini)
    {
        while (ini.ReadHeader())
        {
            VignetteNode node = new();
            if (ini.IsHeader("DecisionNode") || ini.IsHeader("DocumentationNode") || ini.IsHeader("DataNode"))
            {
                node.Read(ini);
            }
            _nodes.TryAdd(node.Id, node);
        }

        Build();
    }

    public override bool Create(VignetteParameters parameters, CountedReference<EncounterDescription> description, VignetteTreePath path)
    {
        MissionBoard.LoadPendingSystem(parameters.System);
        description.Release();

        if (parameters.OfferGroup == ReputationGroupId.None || parameters.EnemyGroup == ReputationGroupId.None ||
            parameters.Reward <= 0 || !(parameters.ReputationReward > 0.0f) || !(parameters.ReputationHit < 0.0f) || parameters.OfferBase == BaseId.None ||
            !(parameters.Difficulty >= Difficulty.Minimum) || !(parameters.Difficulty <= Difficulty.Maximum) || parameters.Zone == 0 ||
            parameters.Position.X * parameters.Position.X + parameters.Position.Y * parameters.Position.Y +
            parameters.Position.Z * parameters.Position.Z == 0.0f || parameters.Player == ClientId.None || parameters.System == SystemId.None)
        {
            return false;
        }

        uint leaf = PickLeaf(parameters);
        if (leaf == unchecked((uint)-1) || !FindPath(path, leaf, parameters.Difficulty, parameters.OfferGroup))
        {
            return false;
        }
        return MakeEncounter(path, parameters, description);
    }

    internal uint PickLeaf(VignetteParameters parameters)
    {
        WeightedVector<uint> found = [];
        foreach (uint id in _leaves)
        {
            VignetteNode node = _nodes[id];
            if (node.Fits(parameters))
            {
                found.Add((node.Id, node.Data.Weight));
            }
        }

        int pick = found.Pick();
        return pick != -1 ? found[pick].value : unchecked((uint)-1);
    }

    internal void FindPaths(List<VignetteTreePath> paths, List<bool> stepsBelow, uint id, VignetteRange range, ReputationGroupId group)
    {
        VignetteNode node = _nodes[id];

        if (node.Parents.Count == 0)
        {
            VignetteTreePath steps = new();
            paths.Add(steps);
            foreach (bool step in stepsBelow)
            {
                steps.Add(step);
            }
            return;
        }

        foreach (uint parentId in node.Parents)
        {
            VignetteNode parent = _nodes[parentId];
            bool first = parent.Children[0] == id;

            if (parent.Ranges.Overlaps(in range) &&
                (parent.Data.OfferGroups.Count == 0 || parent.Data.OfferGroups.Contains(group)))
            {
                VignetteRange above = new();
                above.Low = range.Low - parent.Data.Difficulty.High;
                above.High = range.High - parent.Data.Difficulty.Low;

                stepsBelow.Insert(0, first);
                FindPaths(paths, stepsBelow, parent.Id, above, group);
                stepsBelow.RemoveAt(0);
            }
        }
    }

    internal VignetteTreePath? PickPath(List<VignetteTreePath> paths)
    {
        WeightedVector<VignetteTreePath?> chances = [];

        foreach (VignetteTreePath path in paths)
        {
            float chance = 1.0f;
            uint id = _root;
            foreach (bool first in path)
            {
                VignetteNode node = _nodes[id];
                chance *= first ? node.GetFirstChance() : 1.0f - node.GetFirstChance();
                id = StepChild(node, first);
            }
            chances.Add((path, chance));
        }

        int pick = chances.Pick();
        return pick != -1 ? chances[pick].value : null;
    }

    internal bool FindPath(VignetteTreePath path, uint leaf, float difficulty, ReputationGroupId group)
    {
        List<VignetteTreePath> paths = new();
        List<bool> steps = new();
        FindPaths(paths, steps, leaf, new VignetteRange(difficulty, difficulty), group);

        VignetteTreePath? picked = PickPath(paths);
        if (picked == null)
        {
            return false;
        }
        path.CopyFrom(picked);
        return true;
    }

    internal void Disable(List<uint> children)
    {
        foreach (uint id in children)
        {
            VignetteNode child = _nodes[id];
            if (child.Implemented)
            {
                child.Implemented = false;
                Disable(child.Children);
            }
        }
    }

    internal void AddRanges(uint id)
    {
        VignetteNode node = _nodes[id];

        if (node.Ranges.Ranges.Count == 0)
        {
            node.Ranges.Add(in node.Data.Difficulty);
        }

        foreach (uint childId in node.Children)
        {
            VignetteNode child = _nodes[childId];
            VignetteRangeList childRanges = node.Ranges.Clone();
            childRanges.Shift(in child.Data.Difficulty);
            child.Ranges.Add(childRanges);
            AddRanges(child.Id);
        }
    }

    internal void Build()
    {
        if (_built)
        {
            return;
        }

        foreach (VignetteNode node in new List<VignetteNode>(_nodes.Values))
        {
            foreach (uint child in node.Children)
            {
                if (!_nodes.TryGetValue(child, out VignetteNode? linked))
                {
                    linked = new VignetteNode();
                    _nodes.Add(child, linked);
                }
                linked.Parents.Add(node.Id);
            }
        }

        foreach (uint first in _nodes.Keys)
        {
            _root = first;
            break;
        }
        while (_nodes[_root].Parents.Count != 0)
        {
            _root = _nodes[_root].Parents[0];
        }

        foreach (VignetteNode node in _nodes.Values)
        {
            if (!node.Implemented)
            {
                Disable(node.Children);
            }
        }

        foreach (VignetteNode node in _nodes.Values)
        {
            if (node.Implemented && node.Children.Count == 0)
            {
                _leaves.Add(node.Id);
            }
        }

        AddRanges(_root);
        _built = true;
    }

    internal void AddRules(VignetteParameters parameters, CountedReference<EncounterDescription> description, VignetteObjectiveTexts objectives)
    {
        BattleEncounterDescription battle = (BattleEncounterDescription)description.Required;

        foreach (KeyValuePair<EncounterObjectiveKind, EncounterText> text in objectives)
        {
            EncounterObjective? rule;
            if (text.Key == EncounterObjectiveKind.GuideToPreBattle || text.Key == EncounterObjectiveKind.GuideToMainBattle ||
                text.Key == EncounterObjectiveKind.GuideToMainFromPre)
            {
                EncounterObjective objective = new(text.Value);
                objective.SetTarget(parameters.System, EncounterObjective.MarkerValue, parameters.Position);
                rule = objective;
            }
            else
            {
                rule = new EncounterObjectsObjective(text.Value);
            }

            EncounterRuleTable? table = null;
            switch (text.Key)
            {
                case EncounterObjectiveKind.GuideToPreBattle:
                case EncounterObjectiveKind.GuideToMainBattle:
                case EncounterObjectiveKind.ReturnToBattle:
                case EncounterObjectiveKind.DestroyLoot:
                case EncounterObjectiveKind.TractorLoot:
                case EncounterObjectiveKind.ReturnLoot:
                case EncounterObjectiveKind.JettisonLoot:
                    table = battle.Spawner.Table;
                    break;
                case EncounterObjectiveKind.KillBigSolar:
                case EncounterObjectiveKind.KillOtherSolars:
                    table = battle.MainSolars.Table;
                    break;
                case EncounterObjectiveKind.GuideToMainFromPre:
                case EncounterObjectiveKind.PreBattleKillShips:
                case EncounterObjectiveKind.PreBattleKillBigShips:
                case EncounterObjectiveKind.PreBattleDontKillShips:
                    table = battle.PreBattle.Table;
                    break;
                case EncounterObjectiveKind.MainBattleKillShips:
                case EncounterObjectiveKind.MainBattleKillBigShips:
                case EncounterObjectiveKind.MainBattleDontKillShips:
                    table = battle.MainBattle.Table;
                    break;
            }
            if (table == null)
            {
                rule.Delete();
                continue;
            }

            EncounterObjectiveKind type = text.Key;
            switch (type)
            {
                case EncounterObjectiveKind.PreBattleKillShips:
                case EncounterObjectiveKind.MainBattleKillShips:
                    type = EncounterObjectiveKind.KillShips;
                    break;
                case EncounterObjectiveKind.PreBattleKillBigShips:
                case EncounterObjectiveKind.MainBattleKillBigShips:
                    type = EncounterObjectiveKind.KillBigShips;
                    break;
                case EncounterObjectiveKind.PreBattleDontKillShips:
                case EncounterObjectiveKind.MainBattleDontKillShips:
                    type = EncounterObjectiveKind.DontKillShips;
                    break;
            }

            table.TryAdd(type, rule);
        }
    }

    internal void AddTexts(VignetteParameters parameters, VignetteTreePath path, CountedReference<EncounterDescription> description)
    {
        EncounterDescription encounter = description.Required;
        FormattedText title = encounter.Title;
        FactionProperties? offerProperties = FactionProperties.Find(parameters.OfferGroup);
        FactionProperties? enemyProperties = FactionProperties.Find(parameters.EnemyGroup);
        bool offerSingular = offerProperties != null && offerProperties.Singular;
        bool enemySingular = enemyProperties != null && enemyProperties.Singular;
        VignetteNode node = _nodes[_root];
        VignetteObjectiveTexts objectives = new();

        title.BeginMadLib(OfferFrameStringId);

        for (int step = 0; ; step++)
        {
            foreach (KeyValuePair<EncounterObjectiveKind, EncounterText> text in node.Data.ObjectiveTexts)
            {
                objectives.ForType(text.Key).CopyFrom(text.Value);
            }

            if (node.Data.OfferTexts.Count != 0)
            {
                VignetteOfferText text = node.Data.OfferTexts[GameRandom.ElementIndex(node.Data.OfferTexts)];
                if (!text.AppendMode)
                {
                    title.Clear();
                    title.BeginMadLib(OfferFrameStringId);
                }
                text.Append(offerSingular, enemySingular, title, encounter);
            }

            if (!node.Data.RewardText.IsEmpty())
            {
                encounter.RewardText.CopyFrom(node.Data.RewardText);
            }
            if (!node.Data.FailureText.IsEmpty())
            {
                encounter.FailureText.CopyFrom(node.Data.FailureText);
            }

            if (node.Children.Count == 0)
            {
                break;
            }
            node = _nodes[StepChild(node, path[step])];
        }

        AddRules(parameters, description, objectives);
    }

    internal void AddComms(VignetteTreePath path, BattleEncounterDescription battle)
    {
        VignetteNode node = _nodes[_root];

        for (int step = 0; ; step++)
        {
            foreach (VignetteCommLine line in node.Data.CommSequence)
            {
                EncounterCondition condition = new();
                battle.Spawner.Conditions.Add(condition);
                condition.Event = line.Event;
                condition.Delay = GameRandom.Between(line.MinDelay, line.MaxDelay);

                foreach ((EncounterCommReceiver speaker, string text) in line.Lines)
                {
                    EncounterCommLine comm = new();
                    comm.Audience = line.Audience;
                    comm.Speaker = speaker;
                    comm.Line = text;
                    condition.Lines.Add(comm);
                }
            }

            if (node.Children.Count == 0)
            {
                break;
            }
            node = _nodes[StepChild(node, path[step])];
        }
    }

    internal bool MakeEncounter(VignetteTreePath path, VignetteParameters parameters, CountedReference<EncounterDescription> description)
    {
        SystemInfo? system = SystemInfo.Get(parameters.System);
        SystemZone? zone = system != null ? system.FindZone(parameters.Zone) : null;
        if (zone == null)
        {
            return false;
        }

        VignetteStage stage = new VignetteStage();
        VignetteZoneTypes zoneType = zone.Type;
        VignetteNode node = _nodes[_root];

        foreach (bool first in path)
        {
            if ((zoneType & node.Data.ZoneTypes) == VignetteZoneTypes.None)
            {
                stage.Delete();
                return false;
            }

            if (stage.Select(node, first) && stage.Decided())
            {
                VignetteStage next = stage.Next();
                stage.Delete();
                stage = next;
            }

            node = _nodes[StepChild(node, first)];
        }

        bool succeeded = stage.Create(parameters, description);
        stage.Delete();
        if (!succeeded || description.Object == null)
        {
            return false;
        }

        description.Required.System = SystemInfo.Get(parameters.System);
        description.Required.OfferGroup = parameters.OfferGroup;
        description.Required.EnemyGroup = parameters.EnemyGroup;

        description.Required.Level = DifficultyLevel(parameters.Difficulty);

        description.Required.Reward = parameters.Reward;
        description.Required.ReputationHit = parameters.ReputationHit;
        description.Required.ReputationReward = parameters.ReputationReward;
        description.Required.OfferBase = parameters.OfferBase;
        FactionProperties? offerProperties = FactionProperties.Find(parameters.OfferGroup);
        description.Required.McCostume = offerProperties != null ? offerProperties.McCostume : 0;
        GameApi.GetVoiceId(ref description.Required.Voice, "mc_leg_m01");
        AddTexts(parameters, path, description);

        if (description.Required is BattleEncounterDescription battle)
        {
            AddComms(path, battle);
        }
        return true;
    }

    internal static float DifficultyLevel(float difficulty)
    {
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
        return 1.0f < rounded ? rounded : 1.0f;
    }

    internal static void ReadDifficultyToMoney(IniFileReader ini)
    {
        while (ini.ReadHeader())
        {
            if (!ini.IsHeader("Diff2Money"))
            {
                continue;
            }

            while (ini.ReadValue())
            {
                if (ini.IsValue("Diff2Money"))
                {
                    float difficulty = ini.GetValueFloat(0);
                    int money = ini.GetValueInt(1);
                    ContentModule.Current._difficultyMoney.TryAdd(difficulty, money);
                }
            }
        }
    }

    internal const StringId OfferFrameStringId = (StringId)0x50001;

    internal static uint StepChild(VignetteNode node, bool first)
    {
        return first ? node.Children[0] : node.Children[1];
    }
}
