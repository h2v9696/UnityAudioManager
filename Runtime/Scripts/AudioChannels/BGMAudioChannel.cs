using System;
using Cysharp.Threading.Tasks;
using H2V.AudioManager.ScriptableObjects;
using H2V.AudioManager.ScriptableObjects.Events;
using H2V.ExtensionsCore.AssetReferences;
using H2V.ExtensionsCore.Events.ScriptableObjects;
using UnityEngine;

namespace H2V.AudioManager.AudioChannels
{
    /// <summary>
    /// One looping track at a time. A raise stops the previous track (crossfading when the new
    /// cue's config says so) and plays the first clip of the cue.
    /// </summary>
    /// <remarks>
    /// Raises never overlap: one raised while another is switching waits for it, and only the
    /// latest plays; the raises it overtook return a null emitter. A stop drops pending raises.
    /// </remarks>
    [Serializable]
    public class BGMAudioChannel : BaseAudioChannel
    {
        [SerializeField] private AudioCueEventChannelSO _playAudioCueEvent;
        [SerializeField] private VoidEventChannelSO _stopAudioEvent;

        private AudioEmitter _audioEmitter;
        private AudioAssetReference _playingClipRef;
        private int _requestId;
        private UniTaskCompletionSource _switching;

        public override void Enable(AudioManager audioManager)
        {
            base.Enable(audioManager);
            _playAudioCueEvent.EventRaised += Play;
            _stopAudioEvent.EventRaised += Stop;
        }

        public override void Disable()
        {
            base.Disable();
            _requestId++;
            if (_audioEmitter != null) _audioEmitter.StopImmediately();
            AudioClipCache.Release(_playingClipRef);
            _audioEmitter = null;
            _playingClipRef = null;
            _playAudioCueEvent.EventRaised -= Play;
            _stopAudioEvent.EventRaised -= Stop;
        }

        private async UniTask<AudioEmitter> Play(AudioCueSO audioCue)
        {
            if (audioCue == null || audioCue.AudioClips.Length == 0)
            {
                Debug.LogWarning("BGMAudioChannel: Audio cue has no audio clips.");
                return null;
            }

            int requestId = ++_requestId;
            while (_switching != null) await _switching.Task;
            if (requestId != _requestId) return null;

            var switching = _switching = new UniTaskCompletionSource();
            AudioEmitter emitter;
            UniTask fadeIn;
            try
            {
                (emitter, fadeIn) = await SwitchTo(audioCue, requestId);
            }
            finally
            {
                _switching = null;
                switching.TrySetResult();
            }

            await fadeIn;
            return emitter;
        }

        /// <returns>The new emitter and its fade-in; no emitter when the load failed or a later raise or stop came in.</returns>
        private async UniTask<(AudioEmitter, UniTask)> SwitchTo(AudioCueSO audioCue, int requestId)
        {
            AudioConfigSO config = ConfigOf(audioCue);
            await StopCurrent(config != null && config.IsCrossFade);

            AudioAssetReference clipRef = audioCue.AudioClips[0];
            AudioClip clip = await AudioClipCache.AcquireAsync(clipRef);
            if (clip == null || requestId != _requestId)
            {
                AudioClipCache.Release(clipRef);
                return (null, UniTask.CompletedTask);
            }

            AudioEmitter emitter = GetAudioEmitter();
            emitter.AudioSource.loop = true;
            ApplyConfig(audioCue, emitter);
            _audioEmitter = emitter;
            _playingClipRef = clipRef;
            return (emitter, emitter.Play(clip));
        }

        /// <param name="isCrossFade">Returns at once and lets the track fade out under the next one.</param>
        private async UniTask StopCurrent(bool isCrossFade)
        {
            AudioEmitter emitter = _audioEmitter;
            AudioAssetReference clipRef = _playingClipRef;
            _audioEmitter = null;
            _playingClipRef = null;
            if (emitter == null) return;

            UniTask stop = StopAndRelease(emitter, clipRef);
            if (isCrossFade)
            {
                stop.Forget();
                return;
            }

            await stop;
        }

        private static async UniTask StopAndRelease(AudioEmitter emitter, AudioAssetReference clipRef)
        {
            await emitter.Stop();
            AudioClipCache.Release(clipRef);
        }

        private void Stop()
        {
            _requestId++;
            StopCurrent(false).Forget();
        }
    }
}
