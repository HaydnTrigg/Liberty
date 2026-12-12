using System;
using System.Collections.Generic;
using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public class StartEffectAction : ClientFuseAction
{
    public class Attachment
    {
        public CacheString Hardpoint = new();
        public Transform Offset = Transform.Identity;

        public Attachment Clone()
        {
            Attachment copy = new Attachment();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(Attachment other)
        {
            Hardpoint = other.Hardpoint;
            Offset = other.Offset;
        }
    }

    public StartEffectAction()
    {
        Attached = false;
        LoadedEffect = null;
    }

    public override FuseAction? Clone()
    {
        StartEffectAction action = new StartEffectAction();
        action.CopyArchetypeProperties(this);
        return action;
    }

    protected IdString Effect = new();
    protected bool Attached;
    protected List<StartEffectAction.Attachment> Attachments = [];
    protected EffectArchetype? LoadedEffect;
    protected EffectInstance Instance = new();

    internal static readonly string? s_rootHardpoint = "ROOT";

    protected override void Destruct()
    {
        Instance.Release();
        Instance.Delete();
        base.Destruct();
    }

    public override bool Read(IniFileReader ini)
    {
        while (ini.ReadValue())
        {
            if (ReadFuseActionValue(ini))
            {
                continue;
            }
            if (ini.IsValue("effect"))
            {
                Effect = new IdString(ini.GetValueString());
            }
            else if (ini.IsValue("attached"))
            {
                Attached = ini.GetValueBool(0);
            }
            else if (ini.IsValue("hardpoint"))
            {
                Attachment attachment = new Attachment();
                attachment.Hardpoint = new CacheString(ini.GetValueString());
                Attachments.Add(attachment);
            }
            else if (ini.IsValue("pos_offset"))
            {
                if (Attachments.Count != 0)
                {
                    Attachments[^1].Offset.Translation = ReadVector(ini);
                }
            }
            else if (ini.IsValue("ori_offset"))
            {
                if (Attachments.Count != 0)
                {
                    float pitch = ini.GetValueFloat(0);
                    float roll = ini.GetValueFloat(1);
                    float yaw = ini.GetValueFloat(2);
                    Attachments[^1].Offset.Orientation.SetOrientation(pitch, roll, yaw);
                }
            }
        }
        return true;
    }

    protected virtual void CopyArchetypeProperties(StartEffectAction source)
    {
        base.CopyArchetypeProperties(source);
        Effect = source.Effect;
        Attached = source.Attached;
        Attachments = source.Attachments.ConvertAll(attachment => attachment.Clone());
    }

    public override void Trigger(uint id, ushort subObject)
    {
        if (!IsTriggered())
        {
            int instanceIndex = -1;
            Transform transform = Transform.Identity;
            bool found = false;

            if (Attachments.Count == 0)
            {
                instanceIndex = Owner!.GetIndex();
                found = true;
            }
            else
            {
                int count = Attachments.Count;
                int attachmentIndex = GameRandom.Next(count);
                int firstAttachmentIndex = attachmentIndex;
                do
                {
                    Attachment attachment = Attachments[attachmentIndex];
                    if (string.Equals(attachment.Hardpoint, s_rootHardpoint, StringComparison.OrdinalIgnoreCase))
                    {
                        instanceIndex = Owner!.GetIndex();
                        transform = attachment.Offset;
                        found = true;
                    }
                    else
                    {
                        global::Liberty.Engine.Scene.HardpointInfo placement = default;
                        if (Hierarchy.FindHardpointInObjectSpace(Owner!.GetIndex(), attachment.Hardpoint, ref instanceIndex, ref placement))
                        {
                            transform.Translation = placement.Orientation * attachment.Offset.Translation + placement.Point;
                            transform.Orientation = placement.Orientation * attachment.Offset.Orientation;
                            found = true;
                        }
                    }

                    if (++attachmentIndex == count)
                    {
                        attachmentIndex = 0;
                    }
                }
                while (attachmentIndex != firstAttachmentIndex && !found);
            }

            if (found && Attached && instanceIndex != -1)
            {
                CreateEffectFactory.Basic.Create(Effect, Owner, instanceIndex, transform, Instance);
            }
            else if (found)
            {
                Transform worldTransform = EngineHost.Engine.GetTransform(instanceIndex) * transform;
                CreateEffectFactory.Basic.Create(Effect, worldTransform, Owner!.GetVelocity(), null);
            }
        }
        base.Trigger(id, subObject);
    }

    public override void Untrigger(ushort subObject)
    {
        base.Untrigger(subObject);
        if (TriggeredSubObjects.Count == 0)
        {
            if (!Owner!.Effects.Remove(Instance))
            {
                Instance.Release();
            }
            Triggered = false;
        }
    }

    public override int Load()
    {
        LoadedEffect = EffectArchetype.Find(Effect.Id);
        if (LoadedEffect != null)
        {
            LoadedEffect.AddRef();
        }
        return base.Load();
    }

    public override int Unload()
    {
        if (LoadedEffect != null)
        {
            LoadedEffect.Release();
        }
        return base.Unload();
    }
}
