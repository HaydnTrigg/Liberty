using System.Collections.Generic;
using Liberty.Client.Common;
using Liberty.Client.Flight;

namespace Liberty.Client.Screens;

public static class Messaging
{
    public static void Say(uint line) => Enqueue(line);

    public static void SayByName(string? line) => Enqueue(NicknameId.Create(line));

    public static void Initialize()
    {
        s_voiceId = NicknameId.Create("NNVoice");
        s_voice = VoiceProfile.Find(s_voiceId);
    }

    public static void Update()
    {
        List<Message> messages = Messages();
        if (messages.Count == 0 || messages[0].Playing())
        {
            return;
        }

        messages[0].Delete();
        messages.RemoveAt(0);
        if (messages.Count != 0)
        {
            messages[0].Play();
        }
    }

    internal static uint s_voiceId;
    internal static List<Message>? s_messages;

    internal static void Enqueue(uint line)
    {
        List<Message> messages = Messages();
        int count = messages.Count;
        if (count >= MessageQueueLimit)
        {
            Log.Warning("NN Message inbox overflow!");
            return;
        }

        foreach (Message message in messages)
        {
            if (message.Line == line)
            {
                return;
            }
        }
        messages.Add(new Message(line));
        if (count == 0)
        {
            messages[0].Play();
        }
    }

    internal const int MessageQueueLimit = 4;
    internal static VoiceProfile? s_voice;

    public class Message
    {
        public Message(uint line) => this.Line = line;

        public virtual void Delete() => Stop();

        public void Stop()
        {
            if (SoundSource != null)
            {
                SoundSource.Stop();
                SoundSource.Release();
                SoundSource = null;
            }
        }

        public void Play()
        {
            if (Letterbox.IsOn() || s_voice == null)
            {
                return;
            }

            if (Space.GetPlayer() != null && !CurrentSystem.IsVoiceLinePreloaded(s_voiceId, Line))
            {
                CurrentSystem.PreloadVoiceLine(s_voiceId, Line);
            }
            if (s_voice.FindLine(Line) is { } sound)
            {
                PlayOptions soundParameters = new();
                Sound.PlayOnce(sound, soundParameters, ref SoundSource);
                SoundSource?.Type = SoundClass.DuckedVoice;
            }
        }

        public bool Playing() => SoundSource != null && !SoundSource.IsFinished();

        public uint Line;
        public Sound.Source? SoundSource;
    }

    internal static List<Message> Messages()
    {
        s_messages ??= [];
        return s_messages;
    }
}
