using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using H2V.AudioManager.Helpers;
using UnityEngine;

namespace H2V.AudioManager
{
    [RequireComponent(typeof(AudioSource))]
    public class AudioEmitter : MonoBehaviour
    {
        /// <summary>Raised when <see cref="Stop"/> or <see cref="StopImmediately"/> ends this use; cleared on release.</summary>
        public event Action AudioStopped;

        [field: SerializeField]
        public AudioSource AudioSource { get; private set; }

        public AudioEmitterPool Pool { get; set; }

        /// <summary>
        /// Changes each time the pool hands this emitter out: a holder from an earlier use compares it
        /// before stopping or releasing, so it never cuts the sound of whoever reuses the emitter.
        /// </summary>
        public int UseId { get; private set; }

        private float _fadeInTime;
        private float _fadeOutTime;
        private bool _isFadeIgnoringTimeScale;
        private CancellationTokenSource _fadeCts;

        private FadeConfig FadeInConfig => new(_fadeInTime, _isFadeIgnoringTimeScale);
        private FadeConfig FadeOutConfig => new(_fadeOutTime, _isFadeIgnoringTimeScale);

        private void OnValidate()
        {
            if (AudioSource == null)
                AudioSource = GetComponent<AudioSource>();
        }

        private void OnDestroy() => CancelFade();

        /// <summary>Plays <paramref name="clip"/>; completes when its fade-in has.</summary>
        public async UniTask Play(AudioClip clip)
        {
            if (clip == null) return;

            AudioSource.clip = clip;
            AudioSource.Play();
            await AudioFadeHelper.FadeInAsync(AudioSource, FadeInConfig, RestartFade());
        }

        /// <summary>Fades out, then returns the emitter to its pool. A later Stop or Play takes over the fade.</summary>
        public async UniTask Stop()
        {
            int useId = UseId;
            bool isDone = await AudioFadeHelper.FadeOutAsync(AudioSource, FadeOutConfig, RestartFade());
            if (!isDone || useId != UseId) return;

            EndUse();
        }

        public void StopImmediately()
        {
            if (!gameObject.activeSelf) return;

            CancelFade();
            AudioSource.Stop();
            EndUse();
        }

        public void SetFadeConfig(float fadeInTime, float fadeOutTime) => SetFadeConfig(fadeInTime, fadeOutTime, false);

        public void SetFadeConfig(float fadeInTime, float fadeOutTime, bool isIgnoringTimeScale)
        {
            _fadeInTime = fadeInTime;
            _fadeOutTime = fadeOutTime;
            _isFadeIgnoringTimeScale = isIgnoringTimeScale;
        }

        #region Internal Methods

        internal void EnsureAudioSource()
        {
            if (AudioSource == null) AudioSource = GetComponent<AudioSource>();
        }

        internal void OnTakenFromPool() => UseId++;

        /// <summary>A BGM use leaves loop on; an SFX reusing the emitter would then loop forever.</summary>
        internal void OnReturnedToPool()
        {
            CancelFade();
            AudioSource.Stop();
            AudioSource.clip = null;
            AudioSource.loop = false;
            AudioStopped = null;
        }

        #endregion

        #region Private Methods

        private void EndUse()
        {
            AudioStopped?.Invoke();
            if (Pool != null) Pool.ReleaseItem(this);
        }

        private CancellationToken RestartFade()
        {
            CancelFade();
            _fadeCts = new CancellationTokenSource();
            return _fadeCts.Token;
        }

        private void CancelFade()
        {
            if (_fadeCts == null) return;
            _fadeCts.Cancel();
            _fadeCts.Dispose();
            _fadeCts = null;
        }

        #endregion
    }
}
