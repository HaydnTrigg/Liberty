namespace Liberty.Game.Server;

public static class ClientAudio
{
    public struct MusicSet
    {
        public MusicSet()
        {
            SpaceMusic = 0;
            DangerMusic = 0;
            BattleMusic = 0;
            OverrideMusic = 0;
            PlayOnce = false;
            CrossFadeDuration = -1.0f;
        }

        public uint SpaceMusic;
        public uint DangerMusic;
        public uint BattleMusic;
        public uint OverrideMusic;
        public bool PlayOnce;
        public float CrossFadeDuration;
    }

    public static void SetMusic(uint client, in ClientAudio.MusicSet music)
    {
        ServerModule.Current._client.SendSetMusic(client, music.SpaceMusic, music.DangerMusic, music.BattleMusic, music.OverrideMusic,
            music.PlayOnce, music.CrossFadeDuration);
    }

    public static void CancelMusic(uint client)
    {
        ServerModule.Current._client.SendCancelMusic(client);
    }

    public static void PlaySoundEffect(uint client, uint sound)
    {
        ServerModule.Current._client.SendPlaySoundEffect(client, sound);
    }
}
