using System;
using UnityEngine;
using UnityEngine.Audio;
using System.Collections.Generic;
using H2V.ExtensionsCore.EditorTools;


#if UNITY_EDITOR
using UnityEditor;
# endif

namespace H2V.AudioManager.ScriptableObjects
{
    /// <summary>
    /// Setting audio mixer group's volume, mute
    /// </summary>
    public class AudioSettingSO : ScriptableObject
    {
        [SerializeField] private AudioMixer _audioMixer;
        public AudioMixer AudioMixer => _audioMixer;

        [SerializeField] private AudioMixerGroupSetting[] _audioMixerGroupSettings = Array.Empty<AudioMixerGroupSetting>();
        public AudioMixerGroupSetting[] AudioMixerGroupSettings => _audioMixerGroupSettings;

        public Dictionary<AudioMixerGroup, AudioMixerGroupSetting> GroupMapping
            { get; private set; } = new();

        /// <summary>Raised after a group's volume or mute changed.</summary>
        public event Action<AudioMixerGroupSetting> SettingChanged;

        private void OnEnable()
        {
            GroupMapping.Clear();
            if (_audioMixerGroupSettings == null) return;

            foreach (var setting in _audioMixerGroupSettings)
            {
                if (setting.MixerGroup != null) GroupMapping[setting.MixerGroup] = setting;
            }
        }

        public void SetVolume(AudioMixerGroup group, float volume)
        {
            if (!GroupMapping.TryGetValue(group, out var setting))
                return;
            setting.Volume = volume;
            SettingChanged?.Invoke(setting);
        }

        public void SetMute(AudioMixerGroup group, bool isMute)
        {
            if (!GroupMapping.TryGetValue(group, out var setting))
                return;
            setting.IsMuted = isMute;
            SettingChanged?.Invoke(setting);
        }

        /// <summary>True when <paramref name="group"/> or a group above it (Master) is muted.</summary>
        public bool IsMuted(AudioMixerGroup group)
        {
            if (group == null) return false;

            foreach (var setting in _audioMixerGroupSettings)
            {
                if (setting.IsMuted && setting.Contains(group)) return true;
            }
            return false;
        }

        /// <summary>Pushes every group's volume and mute to the mixer (after loading saved settings).</summary>
        public void ApplyAll()
        {
            foreach (var setting in _audioMixerGroupSettings) setting.Apply();
        }

# if UNITY_EDITOR
        private void OnValidate()
        {
            if (_audioMixerGroupSettings != null && _audioMixerGroupSettings.Length != 0) return;
            if (_audioMixer == null) return;
            FindAndAddAllGroups();
            OnEnable();
        }

        private void FindAndAddAllGroups()
        {
            var groups = _audioMixer.FindMatchingGroups(string.Empty);
            var exposedParams = GetExposedParameters();

            _audioMixerGroupSettings = new AudioMixerGroupSetting[0];
            foreach (var group in groups)
            {
                var exposedVolumeName = $"{group.name}Volume";
                if (!exposedParams.Contains(exposedVolumeName))
                {
                    Debug.LogError($"Exposed Param {exposedVolumeName} not found");
                    Debug.LogWarning($"Please expose volume parameter of {group.name} and rename it to {exposedVolumeName}");
                    return;
                }
                var setting = new AudioMixerGroupSetting(group, exposedVolumeName);
                ArrayUtility.Add(ref _audioMixerGroupSettings, setting);
            }
        }

        private List<string> GetExposedParameters()
        {
            var parameters = (Array) _audioMixer.GetType().GetProperty("exposedParameters")
                .GetValue(_audioMixer, null);

            List<string> exposedParams = new();
            for(int i = 0; i < parameters.Length; i++)
            {
                var obj = parameters.GetValue(i);
                var Param = (string) obj.GetType().GetField("name").GetValue(obj);
                exposedParams.Add(Param);
            }
            return exposedParams;
        }
# endif
    }

    /// <summary>
    /// Linear volume and mute of one mixer group. Mute keeps the volume: unmuting brings it back.
    /// </summary>
    [Serializable]
    public class AudioMixerGroupSetting
    {
        private static readonly float VolumeStep = 20f;
        private static readonly float MinVolume = 0.0001f;

        [field: SerializeField, ReadOnly] public AudioMixerGroup MixerGroup { get; private set; }
        [field: SerializeField, ReadOnly] public string ExposedVolumeName { get; private set; }

        [Range(0f, 1f)]
        [SerializeField] private float _volume = 0.5f;
        [Range(0f, 1f)]
        [SerializeField] private float _defaultVolume = 0.5f;
        [SerializeField] private bool _isMuted = false;

        [NonSerialized] private HashSet<AudioMixerGroup> _groupsBelow;

        public AudioMixer AudioMixer => MixerGroup.audioMixer;
        public float DefaultVolume => _defaultVolume;

        public float Volume
        {
            get => _volume;
            set
            {
                _volume = value;
                Apply();
            }
        }

        public bool IsMuted
        {
            get => _isMuted;
            set
            {
                _isMuted = value;
                Apply();
            }
        }

        public AudioMixerGroupSetting(AudioMixerGroup mixerGroup, string exposedVolumeName)
        {
            MixerGroup = mixerGroup;
            ExposedVolumeName = exposedVolumeName;
        }

        public void Apply()
        {
            float volume = _isMuted ? 0f : _volume;
            AudioMixer.SetFloat(ExposedVolumeName, Mathf.Log10(volume <= 0 ? MinVolume : volume) * VolumeStep);
        }

        /// <summary>This group or one below it.</summary>
        /// <remarks>
        /// The runtime API has no group hierarchy; group paths ("Master/SFX/UI") are matched by this
        /// group's name, so a group whose name contains it ("SFXLoud") counts as below it too.
        /// </remarks>
        public bool Contains(AudioMixerGroup group)
        {
            if (group == MixerGroup) return true;
            if (MixerGroup == null) return false;

            _groupsBelow ??= new HashSet<AudioMixerGroup>(AudioMixer.FindMatchingGroups(MixerGroup.name));
            return _groupsBelow.Contains(group);
        }
    }
}
