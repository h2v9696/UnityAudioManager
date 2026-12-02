using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using H2V.ExtensionsCore.AssetReferences;
using UnityEngine;

namespace H2V.AudioManager.ScriptableObjects
{
    [CreateAssetMenu(fileName = "AudioCue", menuName = "H2V/Audio Manager/Audio Cue")]
    public class AudioCueSO : ScriptableObject
    {
        [SerializeField] private AudioAssetReference[] _audioClips = default;
        public AudioAssetReference[] AudioClips => _audioClips;

        [Tooltip("Leave if null to use the channel's default audio config")]
        [field: SerializeField] public AudioConfigSO AudioConfigSO { get; private set; }

        [NonSerialized] private readonly List<AudioAssetReference> _preloaded = new();
        [NonSerialized] private int _preloadId;

        /// <summary>The clips are held by <see cref="PreloadAsync"/> until <see cref="ReleasePreload"/>.</summary>
        public bool IsPreloaded { get; private set; }

        // The asset outlives Play sessions in the Editor.
        private void OnEnable()
        {
            _preloaded.Clear();
            IsPreloaded = false;
        }

        /// <summary>
        /// Loads every clip and decodes its audio data, and keeps them loaded until
        /// <see cref="ReleasePreload"/>, so the first play neither loads nor decodes on the main
        /// thread. Call it under a loading screen. A second call while preloaded does nothing.
        /// </summary>
        public async UniTask PreloadAsync()
        {
            if (IsPreloaded) return;

            IsPreloaded = true;
            int preloadId = ++_preloadId;
            foreach (AudioAssetReference reference in _audioClips)
            {
                _preloaded.Add(reference);
                AudioClip clip = await AudioClipCache.AcquireAsync(reference);
                if (preloadId != _preloadId) return;
                if (clip == null) continue;

                if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
                if (clip.loadState != AudioDataLoadState.Loading) continue;

                await UniTask.WaitWhile(() => clip != null && clip.loadState == AudioDataLoadState.Loading);
                if (preloadId != _preloadId) return;
            }
        }

        /// <summary>Lets go of the clips <see cref="PreloadAsync"/> holds; playing sounds keep theirs.</summary>
        public void ReleasePreload()
        {
            if (!IsPreloaded) return;

            IsPreloaded = false;
            _preloadId++;
            foreach (AudioAssetReference reference in _preloaded) AudioClipCache.Release(reference);
            _preloaded.Clear();
        }
    }
}
