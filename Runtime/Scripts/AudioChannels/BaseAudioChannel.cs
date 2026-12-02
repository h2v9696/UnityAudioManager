using H2V.AudioManager.ScriptableObjects;
using UnityEngine;

namespace H2V.AudioManager.AudioChannels
{
    public abstract class BaseAudioChannel : IAudioChannel
    {
        [Tooltip("Applied to cues without an audio config of their own.")]
        [SerializeField] protected AudioConfigSO _defaultAudioConfig;

        protected AudioManager _audioManager;

        public virtual void Enable(AudioManager audioManager)
        {
            _audioManager = audioManager;
        }

        public virtual void Disable() { }

        protected AudioEmitter GetAudioEmitter()
        {
            var pool = _audioManager.AudioEmitterPool;
            var audioEmitter = pool.GetItem();
            audioEmitter.Pool = pool;
            return audioEmitter;
        }

        protected AudioConfigSO ConfigOf(AudioCueSO audioCue)
            => audioCue.AudioConfigSO != null ? audioCue.AudioConfigSO : _defaultAudioConfig;

        protected void ApplyConfig(AudioCueSO audioCue, AudioEmitter audioEmitter)
        {
            AudioConfigSO config = ConfigOf(audioCue);
            if (config != null)
            {
                config.ApplyTo(audioEmitter);
                return;
            }

            Debug.LogWarning($"{GetType().Name}: {audioCue.name} has no audio config and the channel no default one.");
            audioEmitter.SetFadeConfig(0f, 0f);
        }
    }
}
