using System;
using System.Collections;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 트레이로 숨길 때 캐릭터가 바닥으로 쏙 들어가고, 꺼낼 때 쏙 올라오는 연출. 캐릭터 오브젝트에 붙입니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 피벗이 발 밑이라 세로 크기만 줄이면 작업 표시줄 속으로 가라앉아 보입니다. 숨길 때는 살짝 눌렸다가(웅크림) 세로로 줄며 흐려지고,
    /// 꺼낼 때는 세로로 자라며 조금 넘쳤다가 제 크기로 돌아옵니다. 그림(시트)은 건드리지 않으므로 어떤 동작 중이어도 됩니다.
    /// </para>
    /// <para>
    /// 시작할 때의 크기와 색을 기억했다가 끝나면 정확히 되돌립니다. 연출 중에 다른 연출을 시작하면 앞의 것은 끝난 것으로 치고(콜백은 부름) 새로 시작합니다.
    /// Time.timeScale 과 상관없이 실제 시간으로 움직입니다.
    /// </para>
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class CharacterVanishEffect : MonoBehaviour
    {
        #region Fields

        [Tooltip("숨기기 앞부분, 웅크리는 시간(초).")]
        [SerializeField]
        private float _crouchSeconds = 0.08f;

        [Tooltip("숨기기에서 가라앉는 시간(초).")]
        [SerializeField]
        private float _sinkSeconds = 0.22f;

        [Tooltip("꺼내기에서 올라오는 시간(초).")]
        [SerializeField]
        private float _riseSeconds = 0.28f;

        [Tooltip("웅크릴 때 가로·세로 배율.")]
        [SerializeField]
        private Vector2 _crouchScale = new Vector2(1.12f, 0.86f);

        [Tooltip("올라올 때 세로로 넘치는 정도.")]
        [SerializeField]
        private float _overshoot = 0.08f;

        private SpriteRenderer[] _renderers = Array.Empty<SpriteRenderer>();
        private Color[] _baseColors = Array.Empty<Color>();
        private Vector3 _baseScale;
        private Coroutine _running;
        private Action _onDone;

        #endregion

        #region Properties

        public bool IsPlaying
        {
            get { return _running != null; }
        }

        #endregion

        #region Unity Events

        private void OnDisable()
        {
            //== 오브젝트가 꺼지면 코루틴도 멈추므로 모양을 되돌리고 끝을 알린다
            Finish();
        }

        #endregion

        #region Public API

        /// <summary>쏙 들어가기. 끝나면 onDone. 끝난 뒤에도 모양은 원래대로 돌려 둡니다(곧 오브젝트를 끌 것이므로).</summary>
        public void PlayHide(Action onDone)
        {
            Begin(onDone);
            _running = StartCoroutine(HideRoutine());
        }

        /// <summary>쏙 올라오기. 오브젝트가 켜진 뒤에 부릅니다.</summary>
        public void PlayShow(Action onDone = null)
        {
            if (isActiveAndEnabled == false)
            {
                onDone?.Invoke();
                return;
            }

            Begin(onDone);
            _running = StartCoroutine(ShowRoutine());
        }

        #endregion

        #region Private Helpers

        private void Begin(Action onDone)
        {
            Finish();
            _onDone = onDone;
            _baseScale = transform.localScale;
            _renderers = GetComponentsInChildren<SpriteRenderer>(true);
            _baseColors = new Color[_renderers.Length];
            for (int i = 0; i < _renderers.Length; i++)
            {
                _baseColors[i] = _renderers[i].color;
            }
        }

        private IEnumerator HideRoutine()
        {
            yield return Animate(_crouchSeconds, t => Apply(Mathf.Lerp(1f, _crouchScale.x, t), Mathf.Lerp(1f, _crouchScale.y, t), 1f));
            yield return Animate(_sinkSeconds, t =>
            {
                float eased = t * t;
                Apply(Mathf.Lerp(_crouchScale.x, 0.9f, eased), Mathf.Lerp(_crouchScale.y, 0f, eased), 1f - eased);
            });
            Finish();
        }

        private IEnumerator ShowRoutine()
        {
            Apply(0.9f, 0f, 0f);
            yield return Animate(_riseSeconds, t =>
            {
                //== 끝에서 살짝 넘쳤다가 돌아오는 곡선(0 → 1+넘침 → 1)
                float eased = 1f - (1f - t) * (1f - t);
                float y = eased + _overshoot * Mathf.Sin(t * Mathf.PI);
                Apply(Mathf.Lerp(0.9f, 1f, eased), y, Mathf.Clamp01(t * 2f));
            });
            Finish();
        }

        private static IEnumerator Animate(float seconds, Action<float> step)
        {
            if (seconds <= 0f)
            {
                step(1f);
                yield break;
            }

            float elapsed = 0f;
            while (elapsed < seconds)
            {
                step(elapsed / seconds);
                yield return null;
                elapsed += Time.unscaledDeltaTime;
            }

            step(1f);
        }

        private void Apply(float x, float y, float alpha)
        {
            transform.localScale = new Vector3(_baseScale.x * x, _baseScale.y * Mathf.Max(0f, y), _baseScale.z);
            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] != null)
                {
                    Color color = _baseColors[i];
                    color.a *= Mathf.Clamp01(alpha);
                    _renderers[i].color = color;
                }
            }
        }

        //== 모양을 원래대로 돌리고, 기다리던 콜백을 한 번 부른다
        private void Finish()
        {
            if (_running == null && _onDone == null)
            {
                return;
            }

            if (_running != null)
            {
                StopCoroutine(_running);
                _running = null;
            }

            Apply(1f, 1f, 1f);
            Action done = _onDone;
            _onDone = null;
            done?.Invoke();
        }

        #endregion
    }
}
