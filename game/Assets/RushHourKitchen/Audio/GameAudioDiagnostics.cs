namespace RHK.Audio
{
    public readonly struct GameAudioDiagnostics
    {
        public int ActiveLeases { get; }
        public int ActiveVoices { get; }
        public bool RoomPlaying { get; }
        public bool StovePlaying { get; }
        public float MusicDb { get; }
        public float SfxDb { get; }
        public bool Disposed { get; }
        public GameAudioDiagnostics(int leases, int voices, bool room, bool stove, float musicDb, float sfxDb, bool disposed)
        { ActiveLeases = leases; ActiveVoices = voices; RoomPlaying = room; StovePlaying = stove; MusicDb = musicDb; SfxDb = sfxDb; Disposed = disposed; }
    }
}
