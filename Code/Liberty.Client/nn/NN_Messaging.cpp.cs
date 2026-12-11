
using System.Collections.Generic;

namespace Liberty.Client;
using static Liberty.Client.NN_Messaging_cpp;

public static partial class Globals
{
    public static void Messaging_Init()
    {
        voiceID = CreateID("NNVoice");
        voice = Voice_Find(voiceID);
    }

    public static void Messaging_Update()
    {
        List<Message> messages = Messages();
        if (messages.Count == 0 || messages[0].playing())
        {
            return;
        }

        messages[0].Delete();
        messages.RemoveAt(0);
        if (messages.Count != 0)
        {
            messages[0].play();
        }
    }

    public static void Messaging_Say(uint line)
    {
        Say(line);
    }

    public static void Messaging_SayByName(string? line)
    {
        Say(CreateID(line));
    }
}

internal static partial class NN_Messaging_cpp
{
    internal const int MESSAGE_QUEUE_LIMIT = 4;
    internal static uint voiceID;
    internal static VoiceProfile? voice;

    public partial class Message
    {
        public Message(uint line)
        {
            this.line = line;
            instance = null;
        }

        protected virtual void Destruct()
        {
            stop();
        }

        public void Delete() => Destruct();

        public void stop()
        {
            if (instance != null)
            {
                instance.stop();
                instance.Release();
                instance = null;
            }
        }

        public void play()
        {
            if (Letterbox_IsOn() || voice == null)
            {
                return;
            }

            if (Space_GetPlayer() != null && !StarSys_IsVoiceLinePreloaded(voiceID, line))
            {
                StarSys_PreloadVoiceLine(voiceID, line);
            }
            Archetype_Client.ISound? sound = voice.find_line(line);
            if (sound != null)
            {
                SoundParams @params = new();
                Sound_PlayOnce(sound, @params, ref instance);
                if (instance != null)
                {
                    instance.type = SOUND_DUCKED_VOICE;
                }
            }
        }

        public bool playing()
        {
            return instance != null && !instance.is_finished();
        }

        public uint line;
        public Sound.Source? instance;
    }

    internal static List<Message>? Messages_messages;

    internal static List<Message> Messages()
    {
        Messages_messages ??= [];
        return Messages_messages;
    }

    internal static void Say(uint line)
    {
        List<Message> messages = Messages();
        int count = messages.Count;
        if (count >= MESSAGE_QUEUE_LIMIT)
        {
            GameLog.Warning("Lancer/nn/NN_Messaging.cpp(103) : WARNING:General:NN Message inbox overflow!");
            return;
        }

        foreach (Message message in messages)
        {
            if (message.line == line)
            {
                return;
            }
        }
        messages.Add(new Message(line));
        if (count == 0)
        {
            messages[0].play();
        }
    }
}
