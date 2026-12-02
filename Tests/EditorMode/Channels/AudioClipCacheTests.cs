using Cysharp.Threading.Tasks;
using H2V.AudioManager.ScriptableObjects;
using H2V.ExtensionsCore.AssetReferences;
using NUnit.Framework;

namespace H2V.AudioManager.Tests.EditorMode
{
    [TestFixture, Category("Unit Tests")]
    public class AudioClipCacheTests
    {
        private AudioTestRig _rig;

        [SetUp]
        public void SetUp() => _rig = new AudioTestRig();

        [TearDown]
        public void TearDown() => _rig.Dispose();

        [Test]
        public void Acquire_SameClipTwice_LoadsOnce()
        {
            AudioAssetReference clipRef = AudioTestRig.NewClipRef();
            var sameClipRef = new AudioAssetReference(clipRef.AssetGUID);

            AudioClipCache.AcquireAsync(clipRef).Forget();
            AudioClipCache.AcquireAsync(sameClipRef).Forget();

            Assert.AreEqual(1, _rig.LoadCount);
        }

        [Test]
        public void Acquire_TwoHoldersWhileLoading_BothGetTheClip()
        {
            _rig.IsLoadDeferred = true;
            AudioAssetReference clipRef = AudioTestRig.NewClipRef();
            UniTask<UnityEngine.AudioClip> first = AudioClipCache.AcquireAsync(clipRef);
            UniTask<UnityEngine.AudioClip> second = AudioClipCache.AcquireAsync(clipRef);
            UnityEngine.AudioClip firstClip = null;
            UnityEngine.AudioClip secondClip = null;
            UniTask.Void(async () => firstClip = await first);
            UniTask.Void(async () => secondClip = await second);

            _rig.CompleteLoad(clipRef);

            Assert.IsNotNull(firstClip);
            Assert.AreSame(firstClip, secondClip);
        }

        [Test]
        public void Release_LastHolder_ReleasesClip()
        {
            AudioAssetReference clipRef = AudioTestRig.NewClipRef();
            AudioClipCache.AcquireAsync(clipRef).Forget();
            AudioClipCache.AcquireAsync(clipRef).Forget();

            AudioClipCache.Release(clipRef);
            Assert.AreEqual(0, _rig.ReleaseCount);
            Assert.IsTrue(AudioClipCache.IsHeld(clipRef));

            AudioClipCache.Release(clipRef);
            Assert.AreEqual(1, _rig.ReleaseCount);
            Assert.IsFalse(AudioClipCache.IsHeld(clipRef));
        }

        [Test]
        public void Release_WhileLoading_ReleasesOnceLoaded()
        {
            _rig.IsLoadDeferred = true;
            AudioAssetReference clipRef = AudioTestRig.NewClipRef();
            AudioClipCache.AcquireAsync(clipRef).Forget();

            AudioClipCache.Release(clipRef);
            Assert.AreEqual(0, _rig.ReleaseCount);

            _rig.CompleteLoad(clipRef);
            Assert.AreEqual(1, _rig.ReleaseCount);
        }

        [Test]
        public void Acquire_EmptyReference_ReturnsNullWithoutLoading()
        {
            UniTask<UnityEngine.AudioClip> task = AudioClipCache.AcquireAsync(new AudioAssetReference(string.Empty));

            Assert.IsNull(task.GetAwaiter().GetResult());
            Assert.AreEqual(0, _rig.LoadCount);
        }

        [Test]
        public void PreloadAsync_HoldsClipsUntilReleased()
        {
            AudioAssetReference clipRef = AudioTestRig.NewClipRef();
            var cue = _rig.CreateCue<AudioCueSO>(clipRef);

            cue.PreloadAsync().Forget();
            Assert.IsTrue(AudioClipCache.IsHeld(clipRef));

            cue.ReleasePreload();
            Assert.IsFalse(AudioClipCache.IsHeld(clipRef));
        }

        [Test]
        public void ReleasePreload_WhileLoading_ReleasesOnceLoaded()
        {
            _rig.IsLoadDeferred = true;
            AudioAssetReference clipRef = AudioTestRig.NewClipRef();
            var cue = _rig.CreateCue<AudioCueSO>(clipRef, AudioTestRig.NewClipRef());
            cue.PreloadAsync().Forget();

            cue.ReleasePreload();
            _rig.CompleteLoad(clipRef);

            Assert.AreEqual(0, AudioClipCache.Count);
            Assert.AreEqual(1, _rig.LoadCount, "The second clip must not load after the release.");
        }
    }
}
