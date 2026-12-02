using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace H2V.AudioManager.Helpers
{
    public struct FadeConfig
    {
        public float Duration;
        public bool IsIgnoreTimeScale;

        public FadeConfig(float duration, bool isIgnoreTimeScale = false)
        {
            Duration = duration;
            IsIgnoreTimeScale = isIgnoreTimeScale;
        }
    }

    public static class AudioFadeHelper
    {
        public static async UniTask FadeIn(AudioSource source, FadeConfig fadeConfig)
            => await FadeInAsync(source, fadeConfig, CancellationToken.None);

        public static async UniTask FadeOut(AudioSource source, FadeConfig fadeConfig)
            => await FadeOutAsync(source, fadeConfig, CancellationToken.None);

        /// <summary>Raises the volume from 0 to the volume the source has now.</summary>
        /// <returns>False when cancelled; the volume stays where the fade left it.</returns>
        public static async UniTask<bool> FadeInAsync(AudioSource source, FadeConfig fadeConfig, CancellationToken ct)
        {
            float target = source.volume;
            return await FadeAsync(source, 0f, target, fadeConfig, ct);
        }

        /// <summary>Lowers the volume to 0, then stops the source (at once without a duration).</summary>
        /// <returns>False when cancelled: the source keeps playing.</returns>
        public static async UniTask<bool> FadeOutAsync(AudioSource source, FadeConfig fadeConfig, CancellationToken ct)
        {
            bool isDone = await FadeAsync(source, source.volume, 0f, fadeConfig, ct);
            if (isDone && source != null) source.Stop();
            return isDone;
        }

        private static async UniTask<bool> FadeAsync(AudioSource source, float from, float to, FadeConfig fadeConfig,
            CancellationToken ct)
        {
            float duration = fadeConfig.Duration;
            if (duration <= 0f) return !ct.IsCancellationRequested;

            float timer = 0f;
            while (timer < duration)
            {
                if (ct.IsCancellationRequested || source == null) return false;

                timer += fadeConfig.IsIgnoreTimeScale ? Time.unscaledDeltaTime : Time.deltaTime;
                source.volume = Mathf.Lerp(from, to, timer / duration);
                bool isCancelled = await UniTask.Yield(PlayerLoopTiming.Update, ct).SuppressCancellationThrow();
                if (isCancelled) return false;
            }

            if (source == null) return false;
            source.volume = to;
            return true;
        }
    }
}
