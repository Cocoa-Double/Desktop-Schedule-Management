using System;
using System.Collections.Generic;
using UnityEngine;

namespace DesktopSchedule.Character
{
    /// <summary>
    /// 화면의 한 점이 캐릭터의 어느 부위(머리, 몸, 꼬리)인지 판정합니다. 캐릭터 오브젝트에 붙입니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 부위는 시트 한 프레임(132x136) 안의 픽셀 사각형으로 정합니다. 좌표는 프레임 왼쪽 위가 원점이라 그림 도구에서 읽은 값을 그대로 넣으면 됩니다.
    /// 목록 위쪽이 먼저 판정됩니다. 겹치는 곳은 위에 있는 부위가 이깁니다(꼬리가 몸 사각형 안에 있어 꼬리를 먼저 둠).
    /// </para>
    /// <para>
    /// 사각형은 서 있는 자세(idle, walk) 기준입니다. 매달림이나 식빵 자세처럼 모양이 다른 동작에서는 맞지 않으므로 쓰는 쪽에서 동작을 보고 판정할지 정합니다.
    /// 불투명 픽셀 판정은 창의 PixelAlphaHitTester 가 이미 하므로 여기서는 사각형만 봅니다.
    /// SpriteRenderer.flipX 와 오브젝트 크기·회전을 반영합니다. 선택하면 씬 뷰에 부위 사각형을 그립니다.
    /// </para>
    /// <para>
    /// 타임라인으로 구운 애니메이션(idle, touch_head 등)은 투명한 가장자리를 잘라 내(trim) 프레임마다 크기가 다르지만, 피벗은 원래 프레임의 피벗 자리에 맞춰 굽습니다.
    /// 그래서 스프라이트 크기 대신 원래 프레임 크기(Frame Size)와 피벗(Frame Pivot)으로 좌표를 바꿉니다. 자르지 않은 프레임을 만나면 그 피벗을 씁니다.
    /// </para>
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class CharacterBodyRegions : MonoBehaviour
    {
        #region Nested Types

        [Serializable]
        private struct Region
        {
            [SerializeField]
            private CharacterPart _part;

            [Tooltip("프레임 픽셀 사각형. 왼쪽 위 원점, 아래로 갈수록 y 증가.")]
            [SerializeField]
            private RectInt _pixelRect;

            public Region(CharacterPart part, RectInt pixelRect)
            {
                _part = part;
                _pixelRect = pixelRect;
            }

            public CharacterPart Part
            {
                get { return _part; }
            }

            public RectInt PixelRect
            {
                get { return _pixelRect; }
            }
        }

        #endregion

        #region Fields

        [Tooltip("화면 좌표를 월드 좌표로 바꿀 카메라. 비우면 Camera.main.")]
        [SerializeField]
        private Camera _camera;

        [Tooltip("판정에 쓸 렌더러. 비우면 같은 오브젝트의 SpriteRenderer.")]
        [SerializeField]
        private SpriteRenderer _renderer;

        [Tooltip("원래(자르기 전) 프레임 크기(픽셀).")]
        [SerializeField]
        private Vector2Int _frameSize = new Vector2Int(132, 136);

        [Tooltip("원래 프레임의 피벗(픽셀, 왼쪽 아래 원점). 잘라 낸 프레임도 이 자리에 맞춰 놓입니다. 자르지 않은 프레임을 만나면 그 값으로 바꿔 씁니다.")]
        [SerializeField]
        private Vector2 _framePivot = new Vector2(57f, 6f);

        [Tooltip("부위 사각형. 위에 있을수록 먼저 판정합니다.")]
        [SerializeField]
        private List<Region> _regions = CreateDefaultRegions();

        #endregion

        #region Properties

        private SpriteRenderer Renderer
        {
            get
            {
                if (_renderer == null)
                {
                    _renderer = GetComponent<SpriteRenderer>();
                }

                return _renderer;
            }
        }

        #endregion

        #region Initialization

        private void Awake()
        {
            if (_renderer == null)
            {
                _renderer = GetComponent<SpriteRenderer>();
            }
        }

        //== 컴포넌트를 붙이면 Neko idle 기준 값으로 채운다
        private void Reset()
        {
            _regions = CreateDefaultRegions();
        }

        #endregion

        #region Unity Events

        private void OnDrawGizmosSelected()
        {
            SpriteRenderer target = Renderer;
            if (target == null || target.sprite == null)
            {
                return;
            }

            for (int i = 0; i < _regions.Count; i++)
            {
                RectInt rect = _regions[i].PixelRect;
                Gizmos.color = GetGizmoColor(_regions[i].Part);
                Vector2 pivot = GetFramePivot(target.sprite);
                Vector3 a = FramePixelToWorld(target, new Vector2(rect.xMin, rect.yMin), pivot, _frameSize.y);
                Vector3 b = FramePixelToWorld(target, new Vector2(rect.xMax, rect.yMin), pivot, _frameSize.y);
                Vector3 c = FramePixelToWorld(target, new Vector2(rect.xMax, rect.yMax), pivot, _frameSize.y);
                Vector3 d = FramePixelToWorld(target, new Vector2(rect.xMin, rect.yMax), pivot, _frameSize.y);
                Gizmos.DrawLine(a, b);
                Gizmos.DrawLine(b, c);
                Gizmos.DrawLine(c, d);
                Gizmos.DrawLine(d, a);
            }
        }

        #endregion

        #region Public API

        /// <summary>화면 좌표(왼쪽 아래 원점, 픽셀)가 어느 부위인지. 캐릭터 밖이거나 판정할 수 없으면 None.</summary>
        public CharacterPart GetPartAtScreen(Vector2 screenPosition)
        {
            Camera targetCamera = _camera != null ? _camera : Camera.main;
            if (targetCamera == null)
            {
                return CharacterPart.None;
            }

            Vector3 world = targetCamera.ScreenToWorldPoint(new Vector3(screenPosition.x, screenPosition.y, 0f));
            return GetPartAtWorld(world);
        }

        /// <summary>월드 좌표가 어느 부위인지. 깊이(z)는 무시합니다.</summary>
        public CharacterPart GetPartAtWorld(Vector3 world)
        {
            SpriteRenderer target = Renderer;
            if (target == null || target.sprite == null || target.enabled == false)
            {
                return CharacterPart.None;
            }

            Vector2 framePixel = WorldToFramePixel(target, world, GetFramePivot(target.sprite), _frameSize.y);
            for (int i = 0; i < _regions.Count; i++)
            {
                RectInt rect = _regions[i].PixelRect;
                if (framePixel.x >= rect.xMin && framePixel.x < rect.xMax && framePixel.y >= rect.yMin && framePixel.y < rect.yMax)
                {
                    return _regions[i].Part;
                }
            }

            return CharacterPart.None;
        }

        #endregion

        #region Private Helpers

        private static List<Region> CreateDefaultRegions()
        {
            //== Neko idle·walk 프레임에서 잰 값(꼬리는 흔들리는 범위 전체). 꼬리 → 머리 → 몸 순서
            return new List<Region>
            {
                new Region(CharacterPart.Tail, new RectInt(80, 72, 40, 38)),
                new Region(CharacterPart.Head, new RectInt(26, 2, 78, 69)),
                new Region(CharacterPart.Body, new RectInt(26, 71, 90, 62)),
            };
        }

        //== 자르지 않은 프레임이면 그 피벗을 기억해 두고, 잘라 낸 프레임이면 기억한(또는 넣어 둔) 원래 프레임 피벗을 쓴다
        private Vector2 GetFramePivot(Sprite sprite)
        {
            Rect rect = sprite.rect;
            if (Mathf.RoundToInt(rect.width) == _frameSize.x && Mathf.RoundToInt(rect.height) == _frameSize.y)
            {
                _framePivot = sprite.pivot;
            }

            return _framePivot;
        }

        //== 월드 → 스프라이트 로컬 → 원래 프레임 픽셀(왼쪽 아래 원점, 피벗 기준) → 프레임 픽셀(왼쪽 위 원점)
        private static Vector2 WorldToFramePixel(SpriteRenderer target, Vector3 world, Vector2 framePivot, float frameHeight)
        {
            Sprite sprite = target.sprite;
            Vector3 local = target.transform.InverseTransformPoint(world);
            if (target.flipX)
            {
                local.x = -local.x;
            }

            if (target.flipY)
            {
                local.y = -local.y;
            }

            Vector2 spritePixel = new Vector2(local.x, local.y) * sprite.pixelsPerUnit + framePivot;
            return new Vector2(spritePixel.x, frameHeight - spritePixel.y);
        }

        private static Vector3 FramePixelToWorld(SpriteRenderer target, Vector2 framePixel, Vector2 framePivot, float frameHeight)
        {
            Sprite sprite = target.sprite;
            Vector2 spritePixel = new Vector2(framePixel.x, frameHeight - framePixel.y);
            Vector2 local = (spritePixel - framePivot) / sprite.pixelsPerUnit;
            if (target.flipX)
            {
                local.x = -local.x;
            }

            if (target.flipY)
            {
                local.y = -local.y;
            }

            return target.transform.TransformPoint(local);
        }

        private static Color GetGizmoColor(CharacterPart part)
        {
            switch (part)
            {
                case CharacterPart.Head:
                    return Color.yellow;
                case CharacterPart.Body:
                    return Color.cyan;
                case CharacterPart.Tail:
                    return Color.magenta;
                default:
                    return Color.white;
            }
        }

        #endregion
    }
}
