using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using H2V.AudioManager.ScriptableObjects;
using H2V.AudioManager.ScriptableObjects.Events;
using H2V.ExtensionsCore.AssetReferences;
using H2V.ExtensionsCore.Events.ScriptableObjects;
using UnityEngine;

namespace H2V.AudioManager.AudioChannels
{
    /// <summary>
    /// One-shot sounds: each raise takes its own emitter and plays the clips its cue's selector
    /// picks, one after another, until the selector ends or the channel's stop event.
    /// </summary>
    [Serializable]
    public class SFXAudioChannel : BaseAudioChannel
    {
        [SerializeField] private SFXAudioCueEventChannelSO _playSFXAudioCueEvent;
        [SerializeField] private VoidEventChannelSO _stopAudioEvent;

        [Tooltip("Optional: cues routed to a muted mixer group (or below a muted one) are skipped, not played silently.")]
        [SerializeField] private AudioSettingSO _audioSettings;

        [Tooltip("Release each clip when its play ends. Off: a clip stays loaded until the AudioManager is disabled, so repeats start at once.")]
        [SerializeField] private bool _isReleasingClipsAfterPlay;

        private readonly List<AudioEmitter> _audioEmitters = new();
        private readonly Dictionary<object, AudioAssetReference> _keptClips = new();
        private int _stopId;

        public override void Enable(AudioManager audioManager)
        {
            base.Enable(audioManager);

            _playSFXAudioCueEvent.EventRaised += Play;
            _stopAudioEvent.EventRaised += Stop;
        }

        public override void Disable()
        {
            base.Disable();
            _stopId++;
            foreach (AudioEmitter emitter in _audioEmitters.ToArray()) emitter.StopImmediately();
            _audioEmitters.Clear();
            foreach (AudioAssetReference clipRef in _keptClips.Values) AudioClipCache.Release(clipRef);
            _keptClips.Clear();

            _playSFXAudioCueEvent.EventRaised -= Play;
            _stopAudioEvent.EventRaised -= Stop;
        }

        /// <returns>The emitter once the cue has played (released by then); null when nothing played.</returns>
        private async UniTask<AudioEmitter> Play(SFXAudioCueSO audioCue)
        {
            if (audioCue == null || audioCue.AudioClips.Length == 0)
            {
                Debug.LogWarning("SFXAudioChannel: Audio cue has no audio clips.");
                return null;
            }

            if (IsMuted(audioCue)) return null;
            return await InternalPlay(audioCue);
        }

        private async UniTask<AudioEmitter> InternalPlay(SFXAudioCueSO audioCue)
        {
            int stopId = _stopId;
            var audioClipSelector = audioCue.CreateAudioSelector();
            var audioEmitter = GetAudioEmitter();
            int useId = audioEmitter.UseId;
            _audioEmitters.Add(audioEmitter);
            ApplyConfig(audioCue, audioEmitter);

            while (stopId == _stopId)
            {
                AudioAssetReference clipRef = audioClipSelector.GetAudioClipRef();
                if (clipRef == null) break;

                AudioClip audioClip = await AcquireAsync(clipRef);
                bool isStillOurs = stopId == _stopId && audioEmitter.UseId == useId;
                if (audioClip == null || !isStillOurs)
                {
                    AudioClipCache.Release(clipRef);
                    break;
                }

                await audioEmitter.Play(audioClip);
                // isPlaying rather than the clip length: it follows pitch, and holds no emitter while timeScale is 0.
                await UniTask.WaitWhile(() => audioEmitter != null && audioEmitter.UseId == useId
                    && audioEmitter.AudioSource.isPlaying);
                AudioClipCache.Release(clipRef);
            }

            _audioEmitters.Remove(audioEmitter);
            if (audioEmitter != null && audioEmitter.UseId == useId && stopId == _stopId)
                audioEmitter.StopImmediately();
            return audioEmitter;
        }

        private bool IsMuted(AudioCueSO audioCue)
        {
            if (_audioSettings == null) return false;
            AudioConfigSO config = ConfigOf(audioCue);
            return config != null && _audioSettings.IsMuted(config.OutputAudioMixerGroup);
        }

        /// <summary>Per-play hold, plus a hold kept until disable on a clip's first play unless clips are released after play.</summary>
        private UniTask<AudioClip> AcquireAsync(AudioAssetReference clipRef)
        {
            if (!_isReleasingClipsAfterPlay && clipRef.RuntimeKeyIsValid() && _keptClips.TryAdd(clipRef.RuntimeKey, clipRef))
                AudioClipCache.AcquireAsync(clipRef).Forget();
            return AudioClipCache.AcquireAsync(clipRef);
        }

        private void Stop()
        {
            _stopId++;
            foreach (var audioEmitter in _audioEmitters.ToArray())
            {
                audioEmitter.Stop().Forget();
            }
            _audioEmitters.Clear();
        }
    }
}
