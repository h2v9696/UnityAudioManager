using Cysharp.Threading.Tasks;
using H2V.AudioManager.AudioChannels;
using H2V.AudioManager.ScriptableObjects;
using H2V.AudioManager.ScriptableObjects.Events;
using H2V.ExtensionsCore.AssetReferences;
using H2V.ExtensionsCore.Events.ScriptableObjects;
using NUnit.Framework;
using UnityEngine;

namespace H2V.AudioManager.Tests.EditorMode
{
    [TestFixture, Category("Unit Tests")]
    public class BGMAudioChannelTests
    {
        private AudioTestRig _rig;
        private BGMAudioChannel _channel;
        private AudioCueEventChannelSO _play;
        private VoidEventChannelSO _stop;

        [SetUp]
        public void SetUp()
        {
            _rig = new AudioTestRig();
            _play = _rig.Own(ScriptableObject.CreateInstance<AudioCueEventChannelSO>());
            _stop = _rig.Own(ScriptableObject.CreateInstance<VoidEventChannelSO>());
            _channel = new BGMAudioChannel();
            AudioTestRig.SetField(_channel, "_playAudioCueEvent", _play);
            AudioTestRig.SetField(_channel, "_stopAudioEvent", _stop);
            _channel.Enable(_rig.Manager);
        }

        [TearDown]
        public void TearDown()
        {
            _channel.Disable();
            _rig.Dispose();
        }

        [Test]
        public void Stop_BeforeAnyPlay_DoesNotThrow()
        {
            Assert.DoesNotThrow(() => _stop.RaiseEvent());
        }

        [Test]
        public void Stop_ReturnsEmitterWithLoopOff()
        {
            AudioEmitter emitter = Play(NewCue());

            _stop.RaiseEvent();

            Assert.IsFalse(emitter.gameObject.activeSelf);
            Assert.IsFalse(emitter.AudioSource.loop, "An SFX reusing the emitter would loop.");
        }

        [Test]
        public void Play_AfterStop_DoesNotStopEmitterReusedMeanwhile()
        {
            Play(NewCue());
            _stop.RaiseEvent();
            AudioEmitter reused = _rig.Pool.GetItem();

            Play(NewCue());

            Assert.IsTrue(reused.gameObject.activeSelf, "The BGM channel stopped an emitter it no longer owns.");
        }

        [Test]
        public void Play_NewTrack_ReleasesPreviousClip()
        {
            AudioCueSO first = NewCue();
            Play(first);

            Play(NewCue());

            Assert.IsFalse(AudioClipCache.IsHeld(first.AudioClips[0]));
            Assert.AreEqual(1, AudioClipCache.Count);
        }

        [Test]
        public void Play_RaisedWhileLoading_OnlyLatestPlays()
        {
            _rig.IsLoadDeferred = true;
            AudioCueSO first = NewCue();
            AudioCueSO second = NewCue();
            AudioCueSO third = NewCue();

            UniTask<AudioEmitter> firstTask = _play.RaiseEvent(first);
            UniTask<AudioEmitter> secondTask = _play.RaiseEvent(second);
            UniTask<AudioEmitter> thirdTask = _play.RaiseEvent(third);
            _rig.CompleteLoad(first.AudioClips[0]);
            _rig.CompleteLoad(third.AudioClips[0]);

            Assert.IsNull(firstTask.GetAwaiter().GetResult());
            Assert.IsNull(secondTask.GetAwaiter().GetResult());
            AudioEmitter playing = thirdTask.GetAwaiter().GetResult();
            Assert.AreEqual(_rig.ClipOf(third.AudioClips[0]), playing.AudioSource.clip);
            Assert.AreEqual(2, _rig.LoadCount, "The overtaken second raise must not load.");
            Assert.AreEqual(1, AudioClipCache.Count);
        }

        [Test]
        public void Stop_WhileLoading_DropsTheRaise()
        {
            _rig.IsLoadDeferred = true;
            AudioCueSO cue = NewCue();
            UniTask<AudioEmitter> task = _play.RaiseEvent(cue);

            _stop.RaiseEvent();
            _rig.CompleteLoad(cue.AudioClips[0]);

            Assert.IsNull(task.GetAwaiter().GetResult());
            Assert.AreEqual(0, AudioClipCache.Count);
        }

        [Test]
        public void Disable_ReleasesPlayingClip()
        {
            AudioEmitter emitter = Play(NewCue());

            _channel.Disable();
            _channel.Enable(_rig.Manager);

            Assert.AreEqual(0, AudioClipCache.Count);
            Assert.IsFalse(emitter.gameObject.activeSelf);
        }

        private AudioCueSO NewCue() => _rig.CreateCue<AudioCueSO>(AudioTestRig.NewClipRef());

        private AudioEmitter Play(AudioCueSO cue)
        {
            UniTask<AudioEmitter> task = _play.RaiseEvent(cue);
            Assert.AreEqual(UniTaskStatus.Succeeded, task.Status, "Loads and fades finish at once in this rig.");
            return task.GetAwaiter().GetResult();
        }
    }
}
