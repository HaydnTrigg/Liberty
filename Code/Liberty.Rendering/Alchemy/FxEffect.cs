using System.Collections.Generic;
using Liberty.Engine.Cameras;
using Liberty.Engine.Mathematics;
using Liberty.Platform;

namespace Liberty.Rendering.Alchemy;

public sealed class FxEffect
{
    public const uint AttachmentParent = 0x8000;

    private const uint AttachmentNodeHash = 0xEE223B51;

    private readonly record struct Entry(FxNode Node, uint PlainNode, uint Id, uint ParentId);

    private readonly AlchemyRenderer _renderer;
    private readonly List<Entry> _nodes = [];
    private int _rootCount;
    private int _attachment = -1;

    internal FxEffect(AlchemyRenderer renderer, FxEffectArchetype archetype)
    {
        _renderer = renderer;
        Archetype = archetype;
    }

    public FxEffectArchetype Archetype { get; }

    private FxNode? Find(uint id)
    {
        foreach (Entry entry in _nodes)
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
        _nodes.Clear();
        int roots = 0;
        foreach (FxNodeReference reference in Archetype.Nodes)
        {
            FxNode node;
            if (reference.PlainNode == 0)
            {
                FxNode? clone = _renderer.Nodes.CreateNode(reference.NameHash);
                if (clone == null)
                {
                    Log.Error("couldn't create instace of node\n");
                    return false;
                }
                node = clone;
            }
            else
            {
                node = _renderer.CreateNode();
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
                    while (position < roots && _nodes[position].Node.ClassId <= classId)
                    {
                        position++;
                    }
                }
                _nodes.Insert(position, new Entry(node, reference.PlainNode, reference.Id, AttachmentParent));
                roots++;
            }
            else
            {
                _nodes.Add(new Entry(node, reference.PlainNode, reference.Id, reference.ParentId));
            }
        }

        _attachment = -1;
        if (attachmentId != AttachmentParent)
        {
            _attachment = _nodes.FindIndex(entry => entry.Id == attachmentId);
        }

        _rootCount = 0;
        foreach (Entry entry in _nodes)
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
                _rootCount++;
            }
            _renderer.AddNode(parent, entry.Node);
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

        foreach (Entry entry in _nodes)
        {
            if (entry.PlainNode == 1)
            {
                entry.Node._lifeSpan = BranchLifeSpan(entry.Node._firstChild);
            }
        }
        return true;
    }

    private static float BranchLifeSpan(FxNode? node)
    {
        float lifeSpan = 0.0f;
        for (; node != null; node = node._nextSibling)
        {
            if (node._lifeSpan > lifeSpan)
            {
                lifeSpan = node._lifeSpan;
            }
            FxNode? child = node._firstChild;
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
        if (_attachment >= 0)
        {
            _nodes[_attachment].Node.SetTransform(selector, transform);
            return;
        }
        for (int index = 0; index < _rootCount; index++)
        {
            FxNode node = _nodes[index].Node;
            if (!node.IsDetached)
            {
                node.SetTransform(selector, transform);
            }
        }
    }

    public void UpdateTransforms()
    {
        for (int index = 0; index < _rootCount; index++)
        {
            FxNode node = _nodes[index].Node;
            if (!node.IsDetached)
            {
                _renderer.UpdateTransforms(node);
            }
        }
    }

    public void Update(float seconds)
    {
        for (int index = 0; index < _rootCount; index++)
        {
            FxNode node = _nodes[index].Node;
            if (!node.IsDetached)
            {
                _renderer.Update(seconds, node);
            }
        }
    }

    public void Draw(IFxCamera camera)
    {
        for (int index = 0; index < _rootCount; index++)
        {
            FxNode node = _nodes[index].Node;
            if (!node.IsDetached)
            {
                _renderer.Draw(camera, node);
            }
        }
    }

    public void SetParameter(float parameter)
    {
        foreach (Entry entry in _nodes)
        {
            entry.Node.SetParameter(parameter);
        }
    }

    public void SetLod(float lod)
    {
        foreach (Entry entry in _nodes)
        {
            entry.Node.SetIntensity(lod);
        }
    }

    public bool GetBounds(out FxSphere bounds)
    {
        bounds = default;
        bool found = false;
        foreach (Entry entry in _nodes)
        {
            if (!found)
            {
                found = entry.Node.GetBoundingSphere(out bounds);
            }
            else if (entry.Node.GetBoundingSphere(out FxSphere nodeBounds))
            {
                FxMath.GrowSphere(ref bounds, nodeBounds);
            }
        }
        return found;
    }

    public bool LacksNodes(FxNodeKinds kinds)
    {
        for (int index = 0; index < _nodes.Count; index++)
        {
            FxNode node = _nodes[index].Node;
            if ((_attachment >= 0 && node == _nodes[_attachment].Node) || node.IsDetached)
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
            for (int index = 0; index < _rootCount && index < _nodes.Count; index++)
            {
                FxNode node = _nodes[index].Node;
                if (!node.IsDetached)
                {
                    _renderer.Retire(node);
                }
            }
            ReleaseNodes();
            _rootCount = 0;
            _attachment = -1;
            return;
        }
        foreach (Entry entry in _nodes)
        {
            FxNode node = entry.Node;
            if (node.IsDetached)
            {
                continue;
            }
            if ((kinds & FxNodeKinds.Emitter) != 0 && node is FxEmitter)
            {
                _renderer.Retire(node);
            }
            if ((kinds & FxNodeKinds.Field) != 0 && node is FxField)
            {
                _renderer.Retire(node);
            }
            if ((kinds & FxNodeKinds.Appearance) != 0 && node is FxAppearance)
            {
                _renderer.Retire(node);
            }
        }
    }

    public void Release() => ReleaseNodes();

    private void ReleaseNodes()
    {
        List<Entry> released = [.. _nodes];
        _nodes.Clear();
        foreach (Entry entry in released)
        {
            entry.Node.Release();
        }
    }
}
