namespace NH44.Core
{
    public interface IWorldClockService
    {
        uint Day { get; }
        float MinuteOfDay { get; }
        bool IsPaused { get; }
        float TimeScale { get; }
        void Advance(float deltaSeconds);
        void SetPaused(bool paused);
        void SetTimeScale(float scale);
        void Reset(uint day = 1, float minuteOfDay = 995f);
    }

    /// <summary>
    /// Decoupled unified world clock managing day rollover, pause state, and time scale.
    /// </summary>
    public sealed class WorldClockService : IWorldClockService
    {
        public const float MinutesPerDay = 1440f;
        private readonly float _baseMinutesPerSecond;

        public uint Day { get; private set; }
        public float MinuteOfDay { get; private set; }
        public bool IsPaused { get; private set; }
        public float TimeScale { get; private set; } = 1f;

        public WorldClockService(uint startDay = 1, float startMinute = 995f, float baseMinutesPerSecond = 8f)
        {
            Day = startDay;
            MinuteOfDay = startMinute;
            _baseMinutesPerSecond = baseMinutesPerSecond;
        }

        public void Advance(float deltaSeconds)
        {
            if (IsPaused || deltaSeconds <= 0f) return;
            MinuteOfDay += deltaSeconds * _baseMinutesPerSecond * TimeScale;
            while (MinuteOfDay >= MinutesPerDay)
            {
                MinuteOfDay -= MinutesPerDay;
                Day += 1;
            }
        }

        public void SetPaused(bool paused) => IsPaused = paused;
        public void SetTimeScale(float scale) => TimeScale = scale < 0f ? 0f : scale;

        public void Reset(uint day = 1, float minuteOfDay = 995f)
        {
            Day = day;
            MinuteOfDay = minuteOfDay;
            IsPaused = false;
            TimeScale = 1f;
        }
    }
}
