using System;
using System.Collections.Generic;
using Cocoa.Lib.Sound;
using DesktopSchedule.Character;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Focus;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.UI.Theme;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 소리를 맡습니다. 전체 볼륨, 백그라운드 음소거, UI 소리, 캐릭터 애니메이션 소리, 알람 소리. 씬에 하나만 둡니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 재생과 볼륨 저장은 CocoaLib SoundManager 가 합니다. 볼륨은 Master 채널이며 SoundManager 가 PlayerPrefs 에 저장합니다.
    /// 백그라운드 음소거를 켜면 이 앱이 포커스를 잃은 동안(다른 창을 누른 동안) AudioListener 볼륨을 0 으로 둡니다. 저장된 볼륨은 바꾸지 않습니다.
    /// </para>
    /// <para>
    /// Ui Sounds 에 종류(UiSound)와 소리를 짝지으면 화면(UiControls)이 알릴 때 납니다. 스위치·열기·닫기 소리가 비어 있으면 Click 소리를 대신 내고,
    /// 완료·지우기·오류 소리가 비어 있으면 누를 때의 클릭 소리만 남습니다. 한 프레임에 여러 소리가 오면 결과 소리(완료·지우기·오류)를 골라 하나만 냅니다.
    /// Character Sounds 에 애니메이션 이름과 소리들을 짝지으면, 그 애니메이션이 시작될 때 Chance 확률로 하나를 랜덤으로 골라 냅니다. 둘 다 비워 두면 소리 없이 동작합니다.
    /// 걷기처럼 반복하는 애니메이션은 RepeatSeconds(한 바퀴 길이)를 넣으면 바퀴마다 다시 고릅니다. 애니메이션이 중간에 바뀌면 나던 소리는 짧게 줄이며 멈춥니다.
    /// </para>
    /// <para>
    /// 새 메시지 알림(PlayNotify)과 집중 타이머의 단계 끝에는 각자의 소리를 냅니다. 둘이 한 프레임에 오면 단계 끝 소리만 냅니다.
    /// </para>
    /// <para>
    /// 알람도 같은 SFX 채널이라 다른 소리는 채널 음소거가 아니라 IsUiSoundEnabled, IsCharacterSoundEnabled, IsNotifySoundEnabled 로 끕니다. 알람은 이 값과 상관없이 울립니다.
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
        public sealed class UiClipSound
        {
            public UiSound Kind;

            public AudioClip Sound;

            [Range(0f, 1f)]
            public float Volume = 0.6f;
        }

        [Serializable]
        public sealed class ClipSound
        {
            [Tooltip("캐릭터 애니메이션 이름. 예: touch_head")]
            public string Clip;

            [Tooltip("소리를 낼 확률. 1 이면 할 때마다, 0.5 면 두 번에 한 번.")]
            [Range(0f, 1f)]
            public float Chance = 1f;

            [Tooltip("반복하는 애니메이션이면 한 바퀴 길이(초). 바퀴마다 다시 고릅니다. 0 이면 시작할 때 한 번만.")]
            [Min(0f)]
            public float RepeatSeconds;

            [Tooltip("낼 소리들. 여럿이면 하나를 랜덤으로 고릅니다.")]
            public List<ClipVariant> Variants = new List<ClipVariant>();
        }

        [Serializable]
        public sealed class ClipVariant
        {
            public AudioClip Sound;

            [Range(0f, 1f)]
            public float Volume = 0.6f;

            [Tooltip("애니메이션(반복이면 그 바퀴)이 시작된 뒤 소리를 낼 때까지(초). 동작에 소리를 맞출 때.")]
            [Min(0f)]
            public float Delay;
        }

        //== 등록을 마친 애니메이션 소리. Ids 와 Delays 는 같은 순서
        private sealed class MotionSound
        {
            public float Chance;
            public float RepeatSeconds;
            public readonly List<string> Ids = new List<string>();
            public readonly List<float> Delays = new List<float>();
        }

        #endregion

        #region Constants

        private const string UiPrefix = "ui.";
        private const string CharacterPrefix = "character.";
        private const string NotifyId = "app.notify";
        private const string FocusEndId = "app.focus_end";

        //== 같은 소리를 다시 낼 때까지의 최소 간격(초). 연타하거나 여러 개를 한꺼번에 끝낼 때 겹치지 않게
        private const float UiMinInterval = 0.08f;
        private const float CharacterMinInterval = 0.3f;

        //== 결과 소리가 클릭보다 이 시간 안에 늦게 나면 클릭 소리를 끊는다
        private const float ClickCutSeconds = 0.15f;

        //== 애니메이션이 중간에 바뀌었을 때 나던 소리를 줄이는 시간
        private const float MotionFadeSeconds = 0.12f;

        #endregion

        #region Fields

        [Tooltip("화면에서 나는 소리. 종류마다 하나. 비우면 소리 없음.")]
        [SerializeField]
        private List<UiClipSound> _uiSounds = new List<UiClipSound>();

        [Tooltip("소리를 붙일 캐릭터.")]
        [SerializeField]
        private CharacterAnimator _character;

        [Tooltip("애니메이션이 시작될 때 낼 소리.")]
        [SerializeField]
        private List<ClipSound> _characterSounds = new List<ClipSound>();

        [Tooltip("단계가 끝나면 소리를 낼 집중 타이머.")]
        [SerializeField]
        private FocusController _focus;

        [Tooltip("새 메시지 알림이 왔을 때 소리.")]
        [SerializeField]
        private AudioClip _notifySound;

        [Range(0f, 1f)]
        [SerializeField]
        private float _notifyVolume = 0.6f;

        [Tooltip("집중 타이머의 단계(집중·휴식)가 끝났을 때 소리.")]
        [SerializeField]
        private AudioClip _focusEndSound;

        [Range(0f, 1f)]
        [SerializeField]
        private float _focusEndVolume = 0.6f;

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

        //== 소리가 있는 애니메이션
        private readonly Dictionary<string, MotionSound> _motionSounds = new Dictionary<string, MotionSound>(StringComparer.Ordinal);

        //== 지금 애니메이션의 소리(없으면 null)와 몇 바퀴째인지
        private MotionSound _motion;
        private int _motionCycle;

        //== 이번 바퀴에 고른 소리 순번. 내지 않기로 했거나 이미 냈으면 -1
        private int _motionPick = -1;

        //== 마지막으로 낸 애니메이션 소리. 애니메이션이 바뀌면 멈춘다
        private string _playingMotionId;

        //== 소리가 있는 UI 종류 → SoundManager Id
        private readonly Dictionary<UiSound, string> _uiSoundIds = new Dictionary<UiSound, string>();

        //== 소리 Id → 마지막으로 낸 시각. 겹침을 막는 데만 쓰고 저장하지 않는다
        private readonly Dictionary<string, float> _lastPlayTimes = new Dictionary<string, float>(StringComparer.Ordinal);

        //== 이번 프레임에 낼 UI 소리
        private UiSound? _pendingUiSound;

        //== 이번 프레임에 낼 알림·단계 끝 소리 Id
        private string _pendingAppId;

        //== 마지막으로 낸 누름 소리(클릭·스위치·열기·닫기)
        private string _lastPressId;
        private float _lastPressTime = float.MinValue;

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

        /// <summary>단추·완료·지우기·오류 등 화면 소리를 낼지.</summary>
        public bool IsUiSoundEnabled { get; set; } = true;

        /// <summary>캐릭터 애니메이션 소리를 낼지.</summary>
        public bool IsCharacterSoundEnabled { get; set; } = true;

        /// <summary>새 메시지 알림과 집중 단계 끝 소리를 낼지.</summary>
        public bool IsNotifySoundEnabled { get; set; } = true;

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
            RegisterUiSounds();

            RegisterMotionSounds();

            if (_notifySound != null)
            {
                Sound.RegisterClip(NotifyId, SoundChannel.SFX, _notifySound, _notifyVolume);
            }

            if (_focusEndSound != null)
            {
                Sound.RegisterClip(FocusEndId, SoundChannel.SFX, _focusEndSound, _focusEndVolume);
            }

            RegisterAlarmSounds();
            ApplyListener();
        }

        private void OnEnable()
        {
            UiControls.SoundRequested += OnUiSoundRequested;
            if (_focus != null)
            {
                _focus.PhaseFinished += OnFocusPhaseFinished;
            }
        }

        private void OnDisable()
        {
            UiControls.SoundRequested -= OnUiSoundRequested;
            _pendingUiSound = null;
            _pendingAppId = null;
            if (_focus != null)
            {
                _focus.PhaseFinished -= OnFocusPhaseFinished;
            }
        }

        #endregion

        #region Unity Events

        //== OnGUI 에서 받은 소리는 다음 Update 에서 낸다. 클릭과 그 결과가 한 프레임에 오면 결과 소리만 남는다
        private void Update()
        {
            if (_pendingUiSound.HasValue)
            {
                UiSound sound = _pendingUiSound.Value;
                _pendingUiSound = null;
                PlayUiSound(sound);
            }

            if (_pendingAppId != null)
            {
                string id = _pendingAppId;
                _pendingAppId = null;
                TryPlay(id, CharacterMinInterval);
            }
        }

        private void LateUpdate()
        {
            if (_character == null || _motionSounds.Count == 0)
            {
                return;
            }

            string clip = _character.CurrentClipName;
            if (clip != _lastClip)
            {
                _lastClip = clip;
                StopMotionSound();
                _motion = string.IsNullOrEmpty(clip) == false && _motionSounds.TryGetValue(clip, out MotionSound found) ? found : null;
                _motionCycle = 0;
                PickMotionSound();
            }

            if (_motion == null)
            {
                return;
            }

            //== 반복하는 애니메이션은 바퀴가 바뀔 때마다 다시 고른다
            float time = _character.CurrentClipTime;
            if (_motion.RepeatSeconds > 0f)
            {
                int cycle = Mathf.FloorToInt(time / _motion.RepeatSeconds);
                time -= cycle * _motion.RepeatSeconds;
                if (cycle != _motionCycle)
                {
                    _motionCycle = cycle;
                    PickMotionSound();
                }
            }

            if (_motionPick < 0 || time < _motion.Delays[_motionPick])
            {
                return;
            }

            string id = _motion.Ids[_motionPick];
            _motionPick = -1;
            if (IsCharacterSoundEnabled && TryPlay(id, CharacterMinInterval))
            {
                _playingMotionId = id;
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

        /// <summary>메시지 알림 소리. 재촉할 때 캐릭터가 소리 있는 동작으로 알리는 중이면 그 소리에 맡기고 내지 않습니다.</summary>
        /// <param name="isPoke">안 읽은 알림 재촉이면 true, 새 알림이면 false.</param>
        /// <param name="isCharacterReacting">캐릭터가 이 알림의 동작을 시작했는지.</param>
        public void PlayNotify(bool isPoke, bool isCharacterReacting)
        {
            if (IsNotifySoundEnabled == false || _notifySound == null || _pendingAppId == FocusEndId)
            {
                return;
            }

            if (isPoke && isCharacterReacting && IsCharacterSoundEnabled && _character != null)
            {
                string clip = _character.CurrentClipName;
                if (string.IsNullOrEmpty(clip) == false && _motionSounds.ContainsKey(clip))
                {
                    return;
                }
            }

            _pendingAppId = NotifyId;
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

        private void RegisterMotionSounds()
        {
            for (int i = 0; i < _characterSounds.Count; i++)
            {
                ClipSound source = _characterSounds[i];
                if (source == null || string.IsNullOrEmpty(source.Clip) || source.Variants == null || _motionSounds.ContainsKey(source.Clip))
                {
                    continue;
                }

                MotionSound motion = new MotionSound { Chance = source.Chance, RepeatSeconds = source.RepeatSeconds };
                for (int j = 0; j < source.Variants.Count; j++)
                {
                    ClipVariant variant = source.Variants[j];
                    if (variant == null || variant.Sound == null)
                    {
                        continue;
                    }

                    string id = $"{CharacterPrefix}{source.Clip}.{j}";
                    if (Sound.RegisterClip(id, SoundChannel.SFX, variant.Sound, variant.Volume))
                    {
                        motion.Ids.Add(id);
                        motion.Delays.Add(Mathf.Max(0f, variant.Delay));
                    }
                }

                if (motion.Ids.Count > 0)
                {
                    _motionSounds[source.Clip] = motion;
                }
            }
        }

        //== 이번에 낼 소리를 랜덤으로 고른다. Chance 에 걸리지 않으면 내지 않는다
        private void PickMotionSound()
        {
            _motionPick = -1;
            if (_motion != null && UnityEngine.Random.value <= _motion.Chance)
            {
                _motionPick = UnityEngine.Random.Range(0, _motion.Ids.Count);
            }
        }

        private void StopMotionSound()
        {
            if (_playingMotionId != null)
            {
                Sound.StopClip(_playingMotionId, MotionFadeSeconds);
                _playingMotionId = null;
            }
        }

        private void RegisterUiSounds()
        {
            for (int i = 0; i < _uiSounds.Count; i++)
            {
                UiClipSound sound = _uiSounds[i];
                if (sound == null || sound.Sound == null || _uiSoundIds.ContainsKey(sound.Kind))
                {
                    continue;
                }

                string id = UiPrefix + sound.Kind;
                if (Sound.RegisterClip(id, SoundChannel.SFX, sound.Sound, sound.Volume))
                {
                    _uiSoundIds[sound.Kind] = id;
                }
            }
        }

        //== 끝까지 마친 단계만. 건너뛴 것은 사용자가 이미 안다
        private void OnFocusPhaseFinished(FocusPhase phase, bool isCompleted)
        {
            if (isCompleted && IsNotifySoundEnabled && _focusEndSound != null)
            {
                _pendingAppId = FocusEndId;
            }
        }

        private void OnUiSoundRequested(UiSound sound)
        {
            if (IsUiSoundEnabled == false)
            {
                return;
            }

            if (_uiSoundIds.ContainsKey(sound) == false)
            {
                //== 결과 소리가 없으면 누를 때의 소리를 그대로 두고, 누름 소리가 없으면 Click 으로 대신한다
                if (IsResultSound(sound) || _uiSoundIds.ContainsKey(UiSound.Click) == false)
                {
                    return;
                }

                sound = UiSound.Click;
            }

            //== 결과 소리는 누름 소리로 덮지 않는다. 같은 무게면 나중 것
            if (_pendingUiSound.HasValue && IsResultSound(_pendingUiSound.Value) && IsResultSound(sound) == false)
            {
                return;
            }

            _pendingUiSound = sound;
        }

        private void PlayUiSound(UiSound sound)
        {
            string id = _uiSoundIds[sound];
            if (IsResultSound(sound))
            {
                //== 결과가 다음 프레임에 정해져 클릭 소리가 먼저 났으면 끊고 바꾼다
                if (_lastPressId != null && Time.unscaledTime - _lastPressTime < ClickCutSeconds)
                {
                    Sound.StopClip(_lastPressId);
                }

                _lastPressId = null;
                TryPlay(id, UiMinInterval);
                return;
            }

            if (TryPlay(id, UiMinInterval))
            {
                _lastPressId = id;
                _lastPressTime = Time.unscaledTime;
            }
        }

        private static bool IsResultSound(UiSound sound)
        {
            return sound == UiSound.Done || sound == UiSound.Delete || sound == UiSound.Error;
        }

        //== 같은 소리를 낸 지 minInterval 이 안 됐으면 내지 않는다
        private bool TryPlay(string id, float minInterval)
        {
            //== 발표·전체 화면·방해 금지 중에는 소리를 내지 않는다(QuietMode)
            if (QuietMode.IsQuiet)
            {
                return false;
            }

            float now = Time.unscaledTime;
            if (_lastPlayTimes.TryGetValue(id, out float last) && now - last < minInterval)
            {
                return false;
            }

            _lastPlayTimes[id] = now;
            Sound.Play(id);
            return true;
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
