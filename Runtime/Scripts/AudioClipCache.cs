using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace H2V.AudioManager
{
    /// <summary>
    /// Audio clips loaded through Addressables, one handle per clip shared by all its holders: the
    /// clip is released when the last holder lets go. Every <see cref="AcquireAsync"/> of a valid
    /// reference needs one <see cref="Release"/>, whatever clip it returned.
    /// </summary>
    /// <remarks>
    /// The channels load through here rather than through the reference's own handle
    /// (GeneralAssetReference.TryLoadAsset), which keeps one handle per reference: a second load
    /// while the first runs overwrites it, and that load is never released.
    /// </remarks>
    public static class AudioClipCache
    {
        internal readonly struct ClipLoad
        {
            /// <summary>Awaited once, by the cache.</summary>
            public readonly UniTask<AudioClip> Task;
            public readonly Action Release;

            public ClipLoad(UniTask<AudioClip> task, Action release)
            {
                Task = task;
                Release = release;
            }
        }

        private sealed class Entry
        {
            public ClipLoad Load;
            /// <summary>Every holder awaits this (a UniTask allows one await while pending).</summary>
            public readonly UniTaskCompletionSource<AudioClip> Clip = new();
            public int Holders;
        }

        private static readonly Dictionary<object, Entry> _entries = new();

        /// <summary>Tests swap in a load they complete themselves.</summary>
        internal static Func<object, ClipLoad> Loader = LoadWithAddressables;

        /// <summary>Clips loaded or loading.</summary>
        public static int Count => _entries.Count;

        // A disabled domain reload keeps statics across Editor play sessions.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetStatics()
        {
            _entries.Clear();
            Loader = LoadWithAddressables;
        }

        #region Public Methods

        /// <returns>The clip, or null when the reference is empty or the load failed.</returns>
        public static UniTask<AudioClip> AcquireAsync(AssetReference reference)
        {
            if (reference == null || !reference.RuntimeKeyIsValid()) return UniTask.FromResult<AudioClip>(null);

            object key = reference.RuntimeKey;
            if (!_entries.TryGetValue(key, out Entry entry))
            {
                entry = new Entry { Load = Loader(key) };
                _entries.Add(key, entry);
                CompleteAsync(entry).Forget();
            }

            entry.Holders++;
            return entry.Clip.Task;
        }

        public static void Release(AssetReference reference)
        {
            if (reference == null || !reference.RuntimeKeyIsValid()) return;

            object key = reference.RuntimeKey;
            if (!_entries.TryGetValue(key, out Entry entry)) return;
            if (--entry.Holders > 0) return;

            _entries.Remove(key);
            ReleaseWhenLoadedAsync(entry).Forget();
        }

        public static bool IsHeld(AssetReference reference)
            => reference != null && reference.RuntimeKeyIsValid() && _entries.ContainsKey(reference.RuntimeKey);

        #endregion

        #region Private Methods

        private static async UniTaskVoid CompleteAsync(Entry entry)
        {
            AudioClip clip = null;
            try
            {
                clip = await entry.Load.Task;
            }
            catch (Exception exception)
            {
                if (exception is not OperationCanceledException) Debug.LogException(exception);
            }

            entry.Clip.TrySetResult(clip);
        }

        private static async UniTaskVoid ReleaseWhenLoadedAsync(Entry entry)
        {
            await entry.Clip.Task;
            entry.Load.Release();
        }

        private static ClipLoad LoadWithAddressables(object key)
        {
            AsyncOperationHandle<AudioClip> handle = Addressables.LoadAssetAsync<AudioClip>(key);
            return new ClipLoad(WaitForAsync(handle), () =>
            {
                if (handle.IsValid()) Addressables.Release(handle);
            });
        }

        private static async UniTask<AudioClip> WaitForAsync(AsyncOperationHandle<AudioClip> handle)
        {
            if (!handle.IsDone) await UniTask.WaitUntil(() => handle.IsDone);
            return handle.Status == AsyncOperationStatus.Succeeded ? handle.Result : null;
        }

        #endregion
    }
}
