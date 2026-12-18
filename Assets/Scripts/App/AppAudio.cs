using System;
using System.Collections.Generic;
using Cocoa.Lib.Sound;
using DesktopSchedule.Character;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.UI.Theme;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 소리를 맡습니다. 전체 볼륨, 백그라운드 음소거, UI 클릭 소리, 캐릭터 애니메이션 소리, 알람 소리. 씬에 하나만 둡니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 재생과 볼륨 저장은 CocoaLib SoundManager 가 합니다. 볼륨은 Master 채널이며 SoundManager 가 PlayerPrefs 에 저장합니다.
    /// 백그라운드 음소거를 켜면 이 앱이 포커스를 잃은 동안(다른 창을 누른 동안) AudioListener 볼륨을 0 으로 둡니다. 저장된 볼륨은 바꾸지 않습니다.
    /// </para>
    /// <para>
    /// UI Click 에 소리를 넣으면 테마 버튼(UiControls)을 누를 때마다 납니다. Character Sounds 에 애니메이션 이름과 소리를 짝지으면,
    /// 그 애니메이션이 시작될 때 한 번 재생합니다. 둘 다 비워 두면 소리 없이 동작합니다.
    /// </para>
    /// <para>
    /// 알람 소리(IAlarmSounds): 코드로 만든 기본 소리(AlarmTones: 차임·삐삐·종)에 Alarm Library(CocoaLib SoundLibrary)의 SoundDefinition 들을 더해 고르게 합니다.
    /// 알람이 울리는 동안(SetAlarmAudible)은 백그라운드 음소거를 잠시 풉니다. 다른 창을 쓰는 중에 울리는 것이 알람의 목적이기 때문입니다.
    /// </para>
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class AppAudio : MonoBehaviour, IAlarmSounds
    {
        #region Nested Types

        [Serializable]
        public sealed class ClipSound
        {
            [Tooltip("캐릭터 애니메이션 이름. 예: touch_head")]
            public string Clip;

            public AudioClip Sound;

            [Range(0f, 1f)]
            public float Volume = 1f;
        }

        #endregion

        #region Constants

        private const string UiClickId = "ui.click";
        private const string CharacterPrefix = "character.";

        #endregion

        #region Fields

        [Tooltip("UI 버튼을 누를 때 소리. 비우면 소리 없음.")]
        [SerializeField]
        private AudioClip _uiClick;

        [Range(0f, 1f)]
        [SerializeField]
        private float _uiClickVolume = 0.6f;

        [Tooltip("소리를 붙일 캐릭터.")]
        [SerializeField]
        private CharacterAnimator _character;

        [Tooltip("애니메이션이 시작될 때 낼 소리.")]
        [SerializeField]
        private List<ClipSound> _characterSounds = new List<ClipSound>();

        [Tooltip("알람 소리로 고를 수 있게 더할 소리 묶음(SFX 채널). 비우면 기본 소리만.")]
        [SerializeField]
        private SoundLibrary _alarmLibrary;

        private readonly List<string> _alarmIds = new List<string>();
        private readonly Dictionary<string, string> _alarmNames = new Dictionary<string, string>(StringComparer.Ordinal);
        private bool _isAlarmAudible;

        private SoundManager _sound;
        private bool _isBackgroundMuted;
        private bool _isFocused = true;
        private string _lastClip;
        private readonly HashSet<string> _soundClips = new HashSet<string>(StringComparer.Ordinal);

        #endregion

        #region Properties

        /// <summary>전체 볼륨(0~1). 바꾸면 SoundManager 가 저장합니다.</summary>
        public float Volume
        {
            get { return Sound.GetState(SoundChannel.Master).Volume; }
            set
            {
                Sound.SetVolume(SoundChannel.Master, Mathf.Clamp01(value));
                ApplyListener();
            }
        }

        /// <summary>일정에서 '기본' 을 골랐을 때 낼 알람 소리 Id. 설정 창이 넣습니다.</summary>
        public string DefaultAlarmSound { get; set; } = AlarmTones.Chime;

        public IReadOnlyList<string> Ids
        {
            get { return _alarmIds; }
        }

        /// <summary>켜면 다른 창을 쓰는 동안 소리를 끕니다.</summary>
        public bool IsBackgroundMuted
        {
            get { return _isBackgroundMuted; }
            set
            {
                _isBackgroundMuted = value;
                ApplyListener();
            }
        }

        private SoundManager Sound
        {
            get
            {
                if (_sound == null)
                {
                    _sound = SoundManager.Default;
                    if (_sound.IsInitialized == false)
                    {
                        _sound.Initialize(null);
                    }
                }

                return _sound;
            }
        }

        #endregion

        #region Initialization

        private void Awake()
        {
            if (_uiClick != null)
            {
                Sound.RegisterClip(UiClickId, SoundChannel.SFX, _uiClick, _uiClickVolume);
            }

            for (int i = 0; i < _characterSounds.Count; i++)
            {
                ClipSound sound = _characterSounds[i];
                if (sound == null || string.IsNullOrEmpty(sound.Clip) || sound.Sound == null)
                {
                    continue;
                }

                if (Sound.RegisterClip(CharacterPrefix + sound.Clip, SoundChannel.SFX, sound.Sound, sound.Volume))
                {
                    _soundClips.Add(sound.Clip);
                }
            }

            RegisterAlarmSounds();
            ApplyListener();
        }

        private void OnEnable()
        {
            UiControls.Clicked += OnUiClicked;
        }

        private void OnDisable()
        {
            UiControls.Clicked -= OnUiClicked;
        }

        #endregion

        #region Unity Events

        private void LateUpdate()
        {
            if (_character == null || _soundClips.Count == 0)
            {
                return;
            }

            //== 애니메이션이 바뀐 순간에만 한 번 낸다
            string clip = _character.CurrentClipName;
            if (clip == _lastClip)
            {
                return;
            }

            _lastClip = clip;
            if (_soundClips.Contains(clip))
            {
                Sound.Play(CharacterPrefix + clip);
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            _isFocused = hasFocus;
            ApplyListener();
        }

        #endregion

        #region Public API

        public string GetLabel(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return Texts.Format("sound.alarm.default", GetLabel(DefaultAlarmSound));
            }

            if (id == AlarmSounds.None)
            {
                return Texts.Get("sound.alarm.none");
            }

            return _alarmNames.TryGetValue(id, out string name) ? name : Texts.Get("sound." + id);
        }

        public void Preview(string id)
        {
            PlayAlarm(id);
        }

        /// <summary>알람 소리를 한 번 냅니다. 기본·모르는 소리는 설정의 기본 소리로. 낸 소리 Id, 소리 없음이면 null.</summary>
        public string PlayAlarm(string id)
        {
            string resolved = Resolve(id);
            if (resolved == null)
            {
                return null;
            }

            Sound.Play(resolved);
            return resolved;
        }

        public void StopAlarm(string resolvedId)
        {
            if (string.IsNullOrEmpty(resolvedId) == false)
            {
                Sound.StopClip(resolvedId, 0.15f);
            }
        }

        /// <summary>알람이 울리는 동안 true. 백그라운드 음소거를 잠시 풉니다.</summary>
        public void SetAlarmAudible(bool isAudible)
        {
            _isAlarmAudible = isAudible;
            ApplyListener();
        }

        #endregion

        #region Private Helpers

        private string Resolve(string id)
        {
            if (id == AlarmSounds.None)
            {
                return null;
            }

            if (string.IsNullOrEmpty(id) || _alarmIds.Contains(id) == false)
            {
                id = DefaultAlarmSound;
            }

            if (id == AlarmSounds.None || _alarmIds.Contains(id) == false)
            {
                return id == AlarmSounds.None ? null : (_alarmIds.Count > 0 ? _alarmIds[0] : null);
            }

            return id;
        }

        private void RegisterAlarmSounds()
        {
            for (int i = 0; i < AlarmTones.Ids.Length; i++)
            {
                string id = AlarmTones.Ids[i];
                AudioClip clip = AlarmTones.Create(id);
                if (clip != null && Sound.RegisterClip(id, SoundChannel.SFX, clip))
                {
                    _alarmIds.Add(id);
                }
            }

            if (_alarmLibrary == null)
            {
                return;
            }

            IReadOnlyList<SoundDefinition> definitions = _alarmLibrary.Definitions;
            for (int i = 0; i < definitions.Count; i++)
            {
                SoundDefinition definition = definitions[i];
                if (definition == null || string.IsNullOrEmpty(definition.Id) || definition.Clip == null || _alarmIds.Contains(definition.Id))
                {
                    continue;
                }

                if (Sound.RegisterClip(definition))
                {
                    _alarmIds.Add(definition.Id);
                    _alarmNames[definition.Id] = definition.name;
                }
            }
        }

        private void OnUiClicked()
        {
            if (_uiClick != null)
            {
                Sound.Play(UiClickId);
            }
        }

        //== SoundManager 는 Master 를 AudioListener 볼륨으로 적용한다. 백그라운드 음소거는 저장 없이 그 위에 덮는다
        private void ApplyListener()
        {
            SoundState master = Sound.GetState(SoundChannel.Master);
            bool isSilent = master.IsMuted || (_isBackgroundMuted && _isFocused == false && _isAlarmAudible == false);
            AudioListener.volume = isSilent ? 0f : master.Volume;
        }

        #endregion
    }
}
