using System.Collections.Generic;
using Liberty.Client.Screens;
using Liberty.Client.Common;
using Liberty.Client.Interface;

namespace Liberty.Client.Bases;

public class ScriptSequenceController : Event.IHandler
{
    public float GetVolume()
    {
        return Volume;
    }

    public void SetFade(float target, float rate)
    {
        TargetVolume = target;
        FadeRate = rate;
    }

    public LinkedList<ScriptSequence> Sequences = [];

    public float Volume = 0.0f;
    public float LastVolume = 0.0f;
    public float TargetVolume = 0.0f;

    public float FadeRate = 0.0f;
    public bool VolumeChanged = false;

    public void Init()
    {
        ((Event.IHandler)this).Add(UserCommand.Cancel);
    }

    public void Shutdown()
    {
        Clear();
        ((Event.IHandler)this).Remove(UserCommand.Cancel);
    }

    public ScriptSequence? Create(RoomObject? room, bool referable)
    {
        ScriptSequence sequence = new ScriptSequence();
        sequence.Scripts = Arrays.New<SequenceScript>(MaxSequenceScripts);
        sequence.Capacity = MaxSequenceScripts;
        sequence.Count = 0;
        sequence.Room = room;
        sequence.Referable = referable;
        Sequences.AddLast(sequence);
        return sequence;
    }

    public void Update(int milliseconds)
    {
        for (LinkedListNode<ScriptSequence>? node = Sequences.First; node != null;)
        {
            ScriptSequence sequence = node.Value;
            if (sequence.Update(milliseconds))
            {
                sequence.Delete();
                LinkedListNode<ScriptSequence>? next = node.Next;
                Sequences.Remove(node);
                node = next;
            }
            else
            {
                node = node.Next;
            }
        }

        if (!UpdateVolume((float)(milliseconds * 0.001)))
        {
            return;
        }

        foreach (ScriptSequence? sequence in Sequences)
        {
            if (!sequence.SequenceVolume || sequence.Current == -1)
            {
                continue;
            }

            ThornScript? script = sequence.Scripts[sequence.Current].Script;
            if (script == null)
            {
                continue;
            }
            for (int entityIndex = 0; entityIndex < script.ComponentCount; entityIndex++)
            {
                if (script.Components[entityIndex] != null)
                {
                    script.Components[entityIndex].UpdateSound();
                }
            }
        }
    }

    public void Draw(RoomObject? room, global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        foreach (ScriptSequence? sequence in Sequences)
        {
            if (sequence.Room == room && sequence.Started)
            {
                sequence.Scripts[sequence.Current].Script.Draw(camera);
            }
        }
    }

    public ThornComponent? Find(global::Liberty.Engine.Thorn.ThornEntityType type, string? label)
    {
        foreach (ScriptSequence? sequence in Sequences)
        {
            if (!sequence.Referable || sequence.Current == -1)
            {
                continue;
            }

            ThornScript? script = sequence.Scripts[sequence.Current].Script;
            if (script == null)
            {
                continue;
            }
            ThornComponent? component = script.Find(type, label);
            if (component != null)
            {
                return component;
            }
        }
        return null;
    }

    public virtual bool Handle(int @event)
    {
        if (@event != UserCommand.Cancel)
        {
            return false;
        }

        bool skipped = false;
        foreach (ScriptSequence? sequence in Sequences)
        {
            if (sequence.UsesLetterbox)
            {
                if (sequence.Started && sequence.Skippable)
                {
                    sequence.Skipping = true;
                }
                skipped = true;
            }
        }
        if (!skipped)
        {
            return false;
        }

        NeuroNetArrivalText.Finish();
        return true;
    }

    public bool AllSkippable()
    {
        foreach (ScriptSequence? sequence in Sequences)
        {
            if (sequence.UsesLetterbox && !sequence.Skippable)
            {
                return false;
            }
        }
        return true;
    }

    public void Destroy(ScriptSequence? sequence)
    {
        for (LinkedListNode<ScriptSequence>? node = Sequences.First; node != null; node = node.Next)
        {
            if (node.Value == sequence)
            {
                sequence.Delete();
                Sequences.Remove(node);
                return;
            }
        }
    }

    public void Clear()
    {
        while (Sequences.First != null)
        {
            Sequences.First.Value.Delete();
            Sequences.RemoveFirst();
        }
    }

    public static float DefaultFadeTime()
    {
        Sound.GetDuckingDefaults(out _, out _, out float time);
        return time;
    }

    public void SetVolume(float volume)
    {
        this.Volume = volume;
        TargetVolume = volume;
        FadeRate = 0;
        VolumeChanged = true;
    }

    public void FadeVolume(float target, float seconds)
    {
        if (seconds < 0.0)
        {
            Sound.GetDuckingDefaults(out _, out seconds, out _);
        }
        TargetVolume = target;
        if (seconds > 0.0)
        {
            FadeRate = (float)(global::System.Math.Abs((double)(target - Volume)) / seconds);
        }
        else
        {
            FadeRate = 1000000.0f;
        }
    }

    public bool UpdateVolume(float seconds)
    {
        if (Volume != TargetVolume && FadeRate != 0.0)
        {
            if (Volume < TargetVolume)
            {
                Volume += seconds * FadeRate;
                if (Volume > TargetVolume)
                {
                    Volume = TargetVolume;
                }
            }
            else if (Volume > TargetVolume)
            {
                Volume -= seconds * FadeRate;
                if (Volume < TargetVolume)
                {
                    Volume = TargetVolume;
                }
            }
        }

        bool changed = Volume != LastVolume || VolumeChanged;
        LastVolume = Volume;
        VolumeChanged = false;
        return changed;
    }

    public static ScriptSequenceController Instance = new ScriptSequenceController();

    internal const int MaxSequenceScripts = 32;
}
