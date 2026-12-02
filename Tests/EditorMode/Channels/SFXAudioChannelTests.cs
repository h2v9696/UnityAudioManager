using System.Collections;
using System.Linq;
using Cysharp.Threading.Tasks;
using H2V.AudioManager.AudioChannels;
using H2V.AudioManager.ScriptableObjects;
using H2V.AudioManager.ScriptableObjects.Events;
using H2V.ExtensionsCore.Events.ScriptableObjects;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.TestTools;

namespace H2V.AudioManager.Tests.EditorMode
{
    [TestFixture, Category("Unit Tests")]
    public class SFXAudioChannelTests
    {
        private const string MIXER_PATH = "Packages/h2v.audio-manager/Runtime/AudioMixer.mixer";

        private AudioTestRig _rig;
        private SFXAudioChannel _channel;
        private SFXAudioCueEventChannelSO _play;
        private VoidEventChannelSO _stop;

        [SetUp]
        public void SetUp()
        {
            _rig = new AudioTestRig();
            _play = _rig.Own(ScriptableObject.CreateInstance<SFXAudioCueEventChannelSO>());
            _stop = _rig.Own(ScriptableObject.CreateInstance<VoidEventChannelSO>());
            _channel = new SFXAudioChannel();
            AudioTestRig.SetField(_channel, "_playSFXAudioCueEvent", _play);
            AudioTestRig.SetField(_channel, "_stopAudioEvent", _stop);
        }

        [TearDown]
        public void TearDown()
        {
            _channel.Disable();
            _rig.Dispose();
        }

        [Test]
        public void Play_AfterStopWithNothingPlaying_StillPlays()
        {
            _channel.Enable(_rig.Manager);
            _stop.RaiseEvent();

            _play.RaiseEvent(NewCue()).Forget();

            Assert.AreEqual(1, _rig.LoadCount, "The stop was applied to the next sound.");
        }

        [UnityTest]
        public IEnumerator Play_SameCueTwice_LoadsClipOnceAndKeepsIt()
        {
            _channel.Enable(_rig.Manager);
            SFXAudioCueSO cue = NewCue();

            yield return AudioTestRig.WaitFor(_play.RaiseEvent(cue));
            yield return AudioTestRig.WaitFor(_play.RaiseEvent(cue));

            Assert.AreEqual(1, _rig.LoadCount);
            Assert.IsTrue(AudioClipCache.IsHeld(cue.AudioClips[0]));
        }

        [UnityTest]
        public IEnumerator Play_ReleasingAfterPlay_ReleasesClipWhenDone()
        {
            AudioTestRig.SetField(_channel, "_isReleasingClipsAfterPlay", true);
            _channel.Enable(_rig.Manager);

            yield return AudioTestRig.WaitFor(_play.RaiseEvent(NewCue()));

            Assert.AreEqual(0, AudioClipCache.Count);
        }

        [UnityTest]
        public IEnumerator Play_Done_ReturnsEmitterToPool()
        {
            _channel.Enable(_rig.Manager);
            UniTask<AudioEmitter> task = _play.RaiseEvent(NewCue());

            yield return AudioTestRig.WaitFor(task);

            Assert.IsFalse(task.GetAwaiter().GetResult().gameObject.activeSelf);
        }

        [Test]
        public void Play_MutedGroup_SkipsWithoutLoading()
        {
            AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MIXER_PATH);
            AudioMixerGroup master = mixer.FindMatchingGroups("Master").First();
            AudioMixerGroup sfx = mixer.FindMatchingGroups("SFX").First();
            var settings = _rig.Own(ScriptableObject.CreateInstance<AudioSettingSO>());
            var masterSetting = new AudioMixerGroupSetting(master, "MasterVolume");
            AudioTestRig.SetField(masterSetting, "_isMuted", true);
            AudioTestRig.SetField(settings, "_audioMixerGroupSettings", new[] { masterSetting });
            AudioTestRig.SetField(_rig.Config, "_outputAudioMixerGroup", sfx);
            AudioTestRig.SetField(_channel, "_audioSettings", settings);
            _channel.Enable(_rig.Manager);

            UniTask<AudioEmitter> task = _play.RaiseEvent(NewCue());

            Assert.IsNull(task.GetAwaiter().GetResult());
            Assert.AreEqual(0, _rig.LoadCount);
        }

        [UnityTest]
        public IEnumerator Disable_ReleasesKeptClips()
        {
            _channel.Enable(_rig.Manager);
            UniTask<AudioEmitter> task = _play.RaiseEvent(NewCue());

            _channel.Disable();
            _channel.Enable(_rig.Manager);
            yield return AudioTestRig.WaitFor(task);

            Assert.AreEqual(0, AudioClipCache.Count);
        }

        private SFXAudioCueSO NewCue() => _rig.CreateCue<SFXAudioCueSO>(AudioTestRig.NewClipRef());
    }
}
