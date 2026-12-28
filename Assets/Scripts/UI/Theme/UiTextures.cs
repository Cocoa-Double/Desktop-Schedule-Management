using System.Collections.Generic;
using UnityEngine;

namespace DesktopSchedule.UI.Theme
{
    /// <summary>
    /// 둥근 사각형 텍스처를 만들어 둡니다. GUIStyle 배경(9-slice)으로 씁니다.
    /// </summary>
    /// <remarks>
    /// 반지름만큼의 모서리와 가운데 한 픽셀로 이뤄진 작은 텍스처를 그리고, GUIStyle.border 를 반지름으로 두면 어떤 크기로도 늘어납니다.
    /// 가장자리는 거리 함수로 부드럽게(안티에일리어싱) 칠합니다. 같은 색·반지름 조합은 한 번만 만듭니다.
    /// </remarks>
    public static class UiTextures
    {
        #region Static Fields

        private static readonly Dictionary<string, Texture2D> _cache = new Dictionary<string, Texture2D>();

        #endregion

        #region Public API

        /// <summary>둥근 사각형. borderWidth 가 0 이면 테두리 없이 채우기만 합니다.</summary>
        public static Texture2D Rounded(Color fill, Color border, int radius, int borderWidth)
        {
            radius = Mathf.Max(0, radius);
            borderWidth = Mathf.Clamp(borderWidth, 0, radius > 0 ? radius : 8);
            string key = $"{ColorUtility.ToHtmlStringRGBA(fill)}/{ColorUtility.ToHtmlStringRGBA(border)}/{radius}/{borderWidth}";
            if (_cache.TryGetValue(key, out Texture2D cached) && cached != null)
            {
                return cached;
            }

            int size = Mathf.Max(radius, borderWidth) * 2 + 2;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.hideFlags = HideFlags.HideAndDontSave;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;

            Color32[] pixels = new Color32[size * size];
            float half = size * 0.5f;
            float innerRadius = Mathf.Max(0f, radius - borderWidth);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f - half, y + 0.5f - half);
                    float outer = RoundedBoxDistance(p, half, radius);
                    float outerCoverage = Mathf.Clamp01(0.5f - outer);
                    Color color = fill;
                    if (borderWidth > 0)
                    {
                        float inner = RoundedBoxDistance(p, half - borderWidth, innerRadius);
                        float innerCoverage = Mathf.Clamp01(0.5f - inner);
                        color = Color.Lerp(border, fill, innerCoverage);
                    }

                    color.a *= outerCoverage;
                    pixels[y * size + x] = color;
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            _cache[key] = texture;
            return texture;
        }

        /// <summary>
        /// 체크 상자 그림(64x64). 안 고름: 흰 바탕 + 하늘색 테두리, 고름: 강조색 바탕 + 흰 체크. 글꼴의 ☐☑ 는 크기에 따라 뭉개져서 직접 그립니다.
        /// 크게 그려 두고 줄여 쓰므로(쌍선형) 어떤 배율에서도 가장자리가 부드럽습니다.
        /// </summary>
        public static Texture2D Checkbox(bool isChecked)
        {
            string key = (isChecked ? "checkbox/on/" : "checkbox/off/") + UiTheme.Version;
            if (_cache.TryGetValue(key, out Texture2D cached) && cached != null)
            {
                return cached;
            }

            const int size = 64;
            const float radius = 14f;
            const float borderWidth = 5f;
            const float stroke = 3.6f;
            Color fill = isChecked ? UiTheme.Accent : UiTheme.Field;
            Color border = isChecked ? UiTheme.Accent : UiTheme.Frame;

            //== 체크 표시 꺾은선(왼쪽 아래가 원점인 텍스처 좌표)
            Vector2 a = new Vector2(17f, 33f);
            Vector2 b = new Vector2(28f, 21f);
            Vector2 c = new Vector2(48f, 44f);

            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, true);
            texture.hideFlags = HideFlags.HideAndDontSave;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Trilinear;

            Color32[] pixels = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f - half, y + 0.5f - half);
                    float outerCoverage = Mathf.Clamp01(0.5f - RoundedBoxDistance(p, half - 1f, radius));
                    float innerCoverage = Mathf.Clamp01(0.5f - RoundedBoxDistance(p, half - 1f - borderWidth, radius - borderWidth));
                    Color color = Color.Lerp(border, fill, innerCoverage);
                    if (isChecked)
                    {
                        Vector2 q = new Vector2(x + 0.5f, y + 0.5f);
                        float distance = Mathf.Min(SegmentDistance(q, a, b), SegmentDistance(q, b, c));
                        float mark = Mathf.Clamp01(stroke + 0.5f - distance);
                        color = Color.Lerp(color, UiTheme.InkOnAccent, mark);
                    }

                    color.a *= outerCoverage;
                    pixels[y * size + x] = color;
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            _cache[key] = texture;
            return texture;
        }

        /// <summary>9-slice 테두리. Rounded 로 만든 텍스처와 짝입니다.</summary>
        public static RectOffset Border(int radius, int borderWidth)
        {
            int edge = Mathf.Max(radius, borderWidth) + 1;
            return new RectOffset(edge, edge, edge, edge);
        }

        #endregion

        #region Private Helpers

        //== 점에서 선분까지 거리
        private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - (a + ab * t)).magnitude;
        }

        //== 가운데 원점, 반 크기 half 인 둥근 사각형까지의 부호 거리. 안쪽이 음수
        private static float RoundedBoxDistance(Vector2 p, float half, float radius)
        {
            float bx = half - radius;
            float qx = Mathf.Abs(p.x) - bx;
            float qy = Mathf.Abs(p.y) - bx;
            float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
            float inside = Mathf.Min(Mathf.Max(qx, qy), 0f);
            return outside + inside - radius;
        }

        #endregion
    }
}
