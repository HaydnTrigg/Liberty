
namespace Liberty.Client;
using static Liberty.Client.NN_Messaging_cpp;

public static partial class Globals
{
    public static void Messaging_Init()
    {
        voiceID = CreateID("NNVoice");
        voice = Voice_Find(voiceID);
    }

    public static void Messaging_Update(float delta)
    {
        StdList<Message> messages = Messages();
        if (messages.empty() || messages.front().playing())
        {
            return;
        }

        messages.front().Delete();
        messages.pop_front();
        if (!messages.empty())
        {
            messages.front().play();
        }
    }

    public static void Messaging_Say(uint line, bool streamed)
    {
        Say(line, streamed);
    }

    public static void Messaging_SayByName(string? line)
    {
        Say(CreateID(line), false);
    }
}

internal static partial class NN_Messaging_cpp
{
    internal const int MESSAGE_QUEUE_LIMIT = 4;
    internal static uint voiceID;
    internal static VoiceProfile? voice;

    public partial class Message
    {
        public Message(uint line, bool streamed)
        {
            this.line = line;
            this.streamed = streamed;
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
                @params.streamed = (byte)(streamed ? 1 : 0);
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
        public bool streamed;
        public Sound.Source? instance;
    }

    internal static StdList<Message>? Messages_messages;

    internal static StdList<Message> Messages()
    {
        Messages_messages ??= new StdList<Message>();
        return Messages_messages;
    }

    internal static void Say(uint line, bool streamed)
    {
        StdList<Message> messages = Messages();
        int count = messages.size();
        if (count >= MESSAGE_QUEUE_LIMIT)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Lancer/nn/NN_Messaging.cpp", 103, "NN Message inbox overflow!");
            return;
        }

        foreach (Message message in messages)
        {
            if (message.line == line)
            {
                return;
            }
        }
        messages.emplace_back(new Message(line, streamed));
        if (count == 0)
        {
            messages.front().play();
        }
    }
}
