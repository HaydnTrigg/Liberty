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

    public static void SetMusic(ClientId client, in ClientAudio.MusicSet music)
    {
        ServerModule.Current.Client.SendSetMusic(client, music.SpaceMusic, music.DangerMusic, music.BattleMusic, music.OverrideMusic,
            music.PlayOnce, music.CrossFadeDuration);
    }

    public static void CancelMusic(ClientId client)
    {
        ServerModule.Current.Client.SendCancelMusic(client);
    }

    public static void PlaySoundEffect(ClientId client, uint sound)
    {
        ServerModule.Current.Client.SendPlaySoundEffect(client, sound);
    }
}
