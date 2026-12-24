using Unity.Profiling;
using UnityEngine;
using VContainer.Unity;

namespace Pit.Presentation.Hits
{
    /// <summary>
    /// Readies what the first hits of a session need, once, at the game's start, so that the frame that shows them is as short
    /// as any other: the pools of <see cref="HitNumbers"/> and <see cref="HitEffects"/>, and the graphics card's programs for
    /// the numbers and the flash (<see cref="PresentationConfig.HitPipelines"/>). Not at the entry into a location, whose frame
    /// is long enough.
    /// </summary>
    public sealed class HitPrewarm : IStartable
    {
        private readonly HitNumbers _numbers;
        private readonly HitEffects _effects;
        private readonly PresentationConfig _config;
        private readonly ProfilerMarker _startMarker = new ProfilerMarker("Pit.HitPrewarm.Start");

        public HitPrewarm(HitNumbers numbers, HitEffects effects, PresentationConfig config)
        {
            _numbers = numbers;
            _effects = effects;
            _config = config;
        }

        public void Start()
        {
            using var marker = _startMarker.Auto();
            _numbers.Prewarm();
            _effects.Prewarm();
            // Only on the API it was recorded on, by choice: the states were checked on no other. The programs are made on worker
            // threads, long before the first hit; without the recording the first hits make them.
            var pipelines = _config.HitPipelines;
            if (pipelines != null && pipelines.graphicsDeviceType == SystemInfo.graphicsDeviceType)
            {
                pipelines.WarmUp();
            }
        }
    }
}
