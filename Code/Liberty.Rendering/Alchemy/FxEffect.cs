using Liberty.Engine.Cameras;
using System.Collections.Generic;
using Liberty.Engine.Mathematics;
using Liberty.Platform;

namespace Liberty.Rendering.Alchemy;

public sealed class FxEffectArchetype
{
    private readonly List<FxNodeReference> nodes = [];
    private readonly List<FxAssociation> associations = [];
    private int highestId;

    public string Name { get; set; } = "";

    public FxSphere Extra { get; set; }

    public IReadOnlyList<FxNodeReference> Nodes => nodes;

    public IReadOnlyList<FxAssociation> Associations => associations;

    public bool AddNode(FxNodeReference node, uint id)
    {
        if (id != 0)
        {
            foreach (FxNodeReference entry in nodes)
            {
                if (node.Id == entry.Id && node.NameHash == entry.NameHash && node.ParentId == entry.ParentId && node.DacomNode == entry.DacomNode)
                {
                    return false;
                }
            }
        }
        if (id == 0)
        {
            id = (uint)++highestId;
        }
        node.Id = id;
        nodes.Add(node);
        if ((int)id > highestId)
        {
            highestId = (int)id;
        }
        return true;
    }

    public bool AddAssociation(FxAssociation association)
    {
        foreach (FxAssociation entry in associations)
        {
            if (entry.SourceId == association.SourceId && entry.TargetId == association.TargetId)
            {
                return false;
            }
        }
        associations.Add(association);
        return true;
    }
}

public sealed class FxEffect
{
    public const uint AttachmentParent = 0x8000;

    private const uint AttachmentNodeHash = 0xEE223B51;

    private readonly record struct Entry(FxNode Node, uint DacomNode, uint Id, uint ParentId);

    private readonly AlchemyRenderer renderer;
    private readonly List<Entry> nodes = [];
    private int rootCount;
    private int attachment = -1;

    internal FxEffect(AlchemyRenderer renderer, FxEffectArchetype archetype)
    {
        this.renderer = renderer;
        Archetype = archetype;
    }

    public FxEffectArchetype Archetype { get; }

    public IEnumerable<(uint Id, FxNode Node)> Nodes
    {
        get
        {
            foreach (Entry entry in nodes)
            {
                yield return (entry.Id, entry.Node);
            }
        }
    }

    private FxNode? Find(uint id)
    {
        foreach (Entry entry in nodes)
        {
            if (entry.Id == id)
            {
                return entry.Node;
            }
        }
        return null;
    }

    internal bool Initialize(FxNode? attachmentNode)
    {
        uint attachmentId = AttachmentParent;
        nodes.Clear();
        int roots = 0;
        foreach (FxNodeReference reference in Archetype.Nodes)
        {
            FxNode node;
            if (reference.DacomNode == 0)
            {
                FxNode? clone = renderer.Nodes.CreateNode(reference.NameHash);
                if (clone == null)
                {
                    Log.Error("couldn't create instace of node\n");
                    return false;
                }
                node = clone;
            }
            else
            {
                node = renderer.CreateNode();
                if (reference.NameHash == AttachmentNodeHash)
                {
                    attachmentId = reference.Id;
                }
            }

            if (reference.ParentId == AttachmentParent)
            {
                int position = 0;
                if (roots != 0)
                {
                    int classId = node.ClassId;
                    while (position < roots && nodes[position].Node.ClassId <= classId)
                    {
                        position++;
                    }
                }
                nodes.Insert(position, new Entry(node, reference.DacomNode, reference.Id, AttachmentParent));
                roots++;
            }
            else
            {
                nodes.Add(new Entry(node, reference.DacomNode, reference.Id, reference.ParentId));
            }
        }

        attachment = -1;
        if (attachmentId != AttachmentParent)
        {
            attachment = nodes.FindIndex(entry => entry.Id == attachmentId);
        }

        rootCount = 0;
        foreach (Entry entry in nodes)
        {
            FxNode? parent = attachmentNode;
            if (entry.ParentId != AttachmentParent)
            {
                parent = Find(entry.ParentId);
                if (parent == null)
                {
                    Log.Warning($"Effect {Archetype.Name}: node {entry.Id} names an unknown parent {entry.ParentId}\n");
                    continue;
                }
            }
            else
            {
                rootCount++;
            }
            renderer.AddNode(parent, entry.Node);
        }

        foreach (FxAssociation association in Archetype.Associations)
        {
            FxNode? node = Find(association.SourceId);
            FxNode? target = Find(association.TargetId);
            if (target == null)
            {
                Log.Warning($"Effect {Archetype.Name}: an association names an unknown node {association.TargetId}\n");
            }
            else if (node is FxEmitter emitter)
            {
                emitter.SetAppearance(target as FxAppearance);
            }
            else if (node is FxAppearance appearance)
            {
                appearance.AttachField((FxField)target);
            }
            else
            {
                Log.Error("Unknown associate combination\n");
            }
        }

        foreach (Entry entry in nodes)
        {
            if (entry.DacomNode == 1)
            {
                entry.Node.LifeSpan = BranchLifeSpan(entry.Node.firstChild);
            }
        }
        return true;
    }

    private static float BranchLifeSpan(FxNode? node)
    {
        float lifeSpan = 0.0f;
        for (; node != null; node = node.nextSibling)
        {
            if (node.lifeSpan > lifeSpan)
            {
                lifeSpan = node.lifeSpan;
            }
            FxNode? child = node.firstChild;
            if (child != null)
            {
                float childSpan = BranchLifeSpan(child);
                if (!(childSpan < lifeSpan))
                {
                    lifeSpan = childSpan;
                }
            }
        }
        return lifeSpan;
    }

    public void SetTransform(FxTransformSelector selector, in Transform transform)
    {
        if (attachment >= 0)
        {
            nodes[attachment].Node.SetTransform(selector, transform);
            return;
        }
        for (int index = 0; index < rootCount; index++)
        {
            FxNode node = nodes[index].Node;
            if (!node.IsDetached)
            {
                node.SetTransform(selector, transform);
            }
        }
    }

    public bool GetTransform(FxTransformSelector selector, out Transform transform)
    {
        if (attachment < 0 && nodes.Count == 0)
        {
            transform = Transform.Identity;
            return false;
        }
        transform = nodes[attachment >= 0 ? attachment : 0].Node.GetTransform(selector);
        return true;
    }

    public void UpdateTransforms(float seconds)
    {
        for (int index = 0; index < rootCount; index++)
        {
            FxNode node = nodes[index].Node;
            if (!node.IsDetached)
            {
                renderer.UpdateTransforms(seconds, node);
            }
        }
    }

    public void Update(float seconds)
    {
        for (int index = 0; index < rootCount; index++)
        {
            FxNode node = nodes[index].Node;
            if (!node.IsDetached)
            {
                renderer.Update(seconds, node);
            }
        }
    }

    public void Draw(IFxCamera camera)
    {
        for (int index = 0; index < rootCount; index++)
        {
            FxNode node = nodes[index].Node;
            if (!node.IsDetached)
            {
                renderer.Draw(camera, node);
            }
        }
    }

    public void SetAge(float seconds)
    {
        foreach (Entry entry in nodes)
        {
            entry.Node.Age = seconds;
        }
    }

    public void SetSParam(float sparam)
    {
        foreach (Entry entry in nodes)
        {
            entry.Node.SetParameter(sparam);
        }
    }

    public void SetLod(float lod)
    {
        foreach (Entry entry in nodes)
        {
            entry.Node.SetIntensity(lod);
        }
    }

    public bool GetBounds(out FxSphere bounds)
    {
        bounds = default;
        int found = 0;
        foreach (Entry entry in nodes)
        {
            if (found == 0)
            {
                if (entry.Node.GetBoundingSphere(out bounds))
                {
                    found = 1;
                }
            }
            else if (entry.Node.GetBoundingSphere(out FxSphere other))
            {
                found++;
                FxMath.GrowSphere(ref bounds, other);
            }
        }
        return found != 0;
    }

    public FxNode? GetNode(uint id) => Find(id);

    public bool LacksNodes(FxNodeKinds kinds)
    {
        for (int index = 0; index < nodes.Count; index++)
        {
            FxNode node = nodes[index].Node;
            if ((attachment >= 0 && node == nodes[attachment].Node) || node.IsDetached)
            {
                continue;
            }
            if (kinds == FxNodeKinds.All)
            {
                return false;
            }
            if (((kinds & FxNodeKinds.Emitter) != 0 && node is FxEmitter) ||
                ((kinds & FxNodeKinds.Field) != 0 && node is FxField) ||
                ((kinds & FxNodeKinds.Appearance) != 0 && node is FxAppearance))
            {
                return false;
            }
        }
        return true;
    }

    public void RemoveNodes(FxNodeKinds kinds)
    {
        if (kinds == FxNodeKinds.All)
        {
            for (int index = 0; index < rootCount && index < nodes.Count; index++)
            {
                FxNode node = nodes[index].Node;
                if (!node.IsDetached)
                {
                    renderer.Retire(node);
                }
            }
            ReleaseNodes();
            rootCount = 0;
            attachment = -1;
            return;
        }
        foreach (Entry entry in nodes)
        {
            FxNode node = entry.Node;
            if (node.IsDetached)
            {
                continue;
            }
            if ((kinds & FxNodeKinds.Emitter) != 0 && node is FxEmitter)
            {
                renderer.Retire(node);
            }
            if ((kinds & FxNodeKinds.Field) != 0 && node is FxField)
            {
                renderer.Retire(node);
            }
            if ((kinds & FxNodeKinds.Appearance) != 0 && node is FxAppearance)
            {
                renderer.Retire(node);
            }
        }
    }

    public void Release() => ReleaseNodes();

    private void ReleaseNodes()
    {
        List<Entry> released = [.. nodes];
        nodes.Clear();
        foreach (Entry entry in released)
        {
            entry.Node.Release();
        }
    }
}
