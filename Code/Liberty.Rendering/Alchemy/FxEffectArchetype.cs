using System.Collections.Generic;

namespace Liberty.Rendering.Alchemy;

public sealed class FxEffectArchetype
{
    private readonly List<FxNodeReference> _nodes = [];
    private readonly List<FxAssociation> _associations = [];
    private readonly Dictionary<uint, int> _indices = [];
    private int _highestId;

    public string Name { get; set; } = "";

    public IReadOnlyList<FxNodeReference> Nodes => _nodes;

    public IReadOnlyList<FxAssociation> Associations => _associations;

    public void AddNode(FxNodeReference node, uint id)
    {
        if (id != 0)
        {
            foreach (FxNodeReference entry in _nodes)
            {
                if (node.Id == entry.Id && node.NameHash == entry.NameHash && node.ParentId == entry.ParentId && node.PlainNode == entry.PlainNode)
                {
                    return;
                }
            }
        }
        if (id == 0)
        {
            id = (uint)++_highestId;
        }
        node.Id = id;
        _indices.TryAdd(id, _nodes.Count);
        _nodes.Add(node);
        if ((int)id > _highestId)
        {
            _highestId = (int)id;
        }
    }

    internal int IndexOf(uint id) => _indices.GetValueOrDefault(id, -1);

    public void AddAssociation(FxAssociation association)
    {
        foreach (FxAssociation entry in _associations)
        {
            if (entry.SourceId == association.SourceId && entry.TargetId == association.TargetId)
            {
                return;
            }
        }
        _associations.Add(association);
    }
}
