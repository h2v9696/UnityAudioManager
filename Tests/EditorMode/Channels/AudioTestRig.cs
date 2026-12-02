using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Cysharp.Threading.Tasks;
using H2V.AudioManager.ScriptableObjects;
using H2V.ExtensionsCore.AssetReferences;
using UnityEngine;
using Object = UnityEngine.Object;

namespace H2V.AudioManager.Tests.EditorMode
{
    /// <summary>
    /// An AudioManager with an emitter pool, and a clip loader the test completes itself, so the
    /// channels run without Addressables or play mode.
    /// </summary>
    internal sealed class AudioTestRig : IDisposable
    {
        private const int MAX_FRAMES = 300;

        private readonly GameObject _root;
        private readonly GameObject _emitterPrefab;
        private readonly List<Object> _owned = new();
        private readonly Dictionary<object, UniTaskCompletionSource<AudioClip>> _pending = new();
        private readonly Dictionary<object, AudioClip> _clips = new();

        public AudioManager Manager { get; }
        public AudioEmitterPool Pool { get; }
        public AudioConfigSO Config { get; }

        /// <summary>Loads wait for <see cref="CompleteLoad"/> instead of finishing at once.</summary>
        public bool IsLoadDeferred { get; set; }
        public int LoadCount { get; private set; }
        public int ReleaseCount { get; private set; }

        public AudioTestRig()
        {
            AudioClipCache.ResetStatics();
            AudioClipCache.Loader = Load;

            _emitterPrefab = new GameObject("EmitterPrefab", typeof(AudioSource), typeof(AudioEmitter));
            _root = new GameObject("AudioManager");
            Pool = _root.AddComponent<AudioEmitterPool>();
            Manager = _root.AddComponent<AudioManager>();
            SetField(Pool, "_prefab", _emitterPrefab.GetComponent<AudioEmitter>());
            SetField(Manager, "<AudioEmitterPool>k__BackingField", Pool);
            Config = Own(ScriptableObject.CreateInstance<AudioConfigSO>());
        }

        public void Dispose()
        {
            AudioClipCache.ResetStatics();
            Object.DestroyImmediate(_root);
            Object.DestroyImmediate(_emitterPrefab);
            foreach (Object owned in _owned) Object.DestroyImmediate(owned);
            foreach (AudioClip clip in _clips.Values) Object.DestroyImmediate(clip);
        }

        #region Public Methods

        public T Own<T>(T obj) where T : Object
        {
            _owned.Add(obj);
            return obj;
        }

        public static AudioAssetReference NewClipRef() => new(Guid.NewGuid().ToString("N"));

        public T CreateCue<T>(params AudioAssetReference[] clips) where T : AudioCueSO
        {
            var cue = Own(ScriptableObject.CreateInstance<T>());
            SetField(cue, "_audioClips", clips);
            SetField(cue, "<AudioConfigSO>k__BackingField", Config);
            return cue;
        }

        public void CompleteLoad(AudioAssetReference clipRef) => _pending[clipRef.RuntimeKey].TrySetResult(_clips[clipRef.RuntimeKey]);

        public AudioClip ClipOf(AudioAssetReference clipRef) => _clips[clipRef.RuntimeKey];

        public static void SetField(object target, string name, object value)
        {
            for (Type type = target.GetType(); type != null; type = type.BaseType)
            {
                FieldInfo field = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (field == null) continue;
                field.SetValue(target, value);
                return;
            }

            throw new ArgumentException($"{target.GetType().Name} has no field {name}");
        }

        /// <summary>Editor frames until <paramref name="task"/> ends (the SFX channel waits on the player loop).</summary>
        public static IEnumerator WaitFor<T>(UniTask<T> task)
        {
            for (int i = 0; i < MAX_FRAMES && task.Status == UniTaskStatus.Pending; i++) yield return null;
        }

        #endregion

        private AudioClipCache.ClipLoad Load(object key)
        {
            LoadCount++;
            AudioClip clip = AudioClip.Create(key.ToString(), 64, 1, 44100, false);
            _clips[key] = clip;
            if (!IsLoadDeferred) return new AudioClipCache.ClipLoad(UniTask.FromResult(clip), () => ReleaseCount++);

            var source = new UniTaskCompletionSource<AudioClip>();
            _pending[key] = source;
            return new AudioClipCache.ClipLoad(AwaitOnceAsync(source), () => ReleaseCount++);
        }

        /// <summary>Like an Addressables load: an async UniTask, which allows a single await while pending.</summary>
        private static async UniTask<AudioClip> AwaitOnceAsync(UniTaskCompletionSource<AudioClip> source) => await source.Task;
    }
}
