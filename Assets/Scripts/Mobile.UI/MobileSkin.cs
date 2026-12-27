using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DesktopSchedule.Mobile.UI
{
    /// <summary>
    /// 모바일 UGUI 에 데스크톱과 같은 모양(둥근 모서리·테두리·체크 상자)을 입히는 스프라이트를 코드로 만들어 둡니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 데스크톱 UiTextures 와 같은 방식입니다. 반지름만큼의 모서리와 가운데 한 픽셀로 된 작은 텍스처를 그리고 9-slice(Image.Type.Sliced)로 늘입니다.
    /// 가장자리는 거리 함수로 부드럽게 칠하고, 같은 색·반지름 조합은 한 번만 만듭니다.
    /// </para>
    /// <para>
    /// 텍스처는 기준 해상도의 2배로 그리고 스프라이트 pixelsPerUnit 을 200 으로 둡니다(Canvas 기본 referencePixelsPerUnit 100).
    /// 크기는 기준 해상도 픽셀 그대로 보이면서, 1080 보다 큰 화면에서도 모서리가 흐려지지 않습니다.
    /// </para>
    /// </remarks>
    public static class MobileSkin
    {
        #region Constants

        private const int Supersample = 2;
        private const float PixelsPerUnit = 100f * Supersample;

        #endregion

        #region Static Fields

        private static readonly Dictionary<string, Sprite> _cache = new Dictionary<string, Sprite>();

        #endregion

        #region Public API

        /// <summary>둥근 사각형 스프라이트(9-slice). borderWidth 가 0 이면 테두리 없이 채우기만 합니다. 크기는 기준 해상도 픽셀.</summary>
        public static Sprite Rounded(Color fill, Color border, float radius, float borderWidth)
        {
            int r = Mathf.Max(1, Mathf.RoundToInt(radius * Supersample));
            int bw = Mathf.Clamp(Mathf.RoundToInt(borderWidth * Supersample), 0, r);
            string key = $"round/{ColorUtility.ToHtmlStringRGBA(fill)}/{ColorUtility.ToHtmlStringRGBA(border)}/{r}/{bw}";
            if (_cache.TryGetValue(key, out Sprite cached) && cached != null)
            {
                return cached;
            }

            int size = r * 2 + 2;
            Texture2D texture = NewTexture(size, false);
            Color32[] pixels = new Color32[size * size];
            float half = size * 0.5f;
            float innerRadius = Mathf.Max(0f, r - bw);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f - half, y + 0.5f - half);
                    float outerCoverage = Mathf.Clamp01(0.5f - RoundedBoxDistance(p, half, r));
                    Color color = fill;
                    if (bw > 0)
                    {
                        float innerCoverage = Mathf.Clamp01(0.5f - RoundedBoxDistance(p, half - bw, innerRadius));
                        color = Color.Lerp(border, fill, innerCoverage);
                    }

                    color.a *= outerCoverage;
                    pixels[y * size + x] = color;
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            float edge = r + 1;
            Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), PixelsPerUnit, 0, SpriteMeshType.FullRect, new Vector4(edge, edge, edge, edge));
            sprite.hideFlags = HideFlags.HideAndDontSave;
            _cache[key] = sprite;
            return sprite;
        }

        /// <summary>
        /// 체크 상자 스프라이트(데스크톱 UiTextures.Checkbox 와 같은 그림). 안 고름: 흰 바탕 + 하늘색 테두리, 고름: 강조색 바탕 + 흰 체크.
        /// 크게 그려 두고 줄여 쓰므로(밉맵) 어떤 크기에서도 가장자리가 부드럽습니다. Simple 로 씁니다.
        /// </summary>
        public static Sprite Checkbox(bool isChecked)
        {
            string key = isChecked ? "check/on" : "check/off";
            if (_cache.TryGetValue(key, out Sprite cached) && cached != null)
            {
                return cached;
            }

            const int size = 128;
            const float radius = 28f;
            const float borderWidth = 9f;
            const float stroke = 7f;
            Color fill = isChecked ? MobileTheme.Accent : MobileTheme.Field;
            Color border = isChecked ? MobileTheme.Accent : MobileTheme.Frame;

            //== 체크 꺾은선(왼쪽 아래가 원점인 텍스처 좌표)
            Vector2 a = new Vector2(34f, 66f);
            Vector2 b = new Vector2(56f, 42f);
            Vector2 c = new Vector2(96f, 88f);

            Texture2D texture = NewTexture(size, true);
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
                        color = Color.Lerp(color, MobileTheme.InkOnAccent, Mathf.Clamp01(stroke + 0.5f - distance));
                    }

                    color.a *= outerCoverage;
                    pixels[y * size + x] = color;
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            _cache[key] = sprite;
            return sprite;
        }

        /// <summary>그림에 둥근 사각형을 입힙니다(색은 스프라이트에 들어가므로 Image.color 는 흰색).</summary>
        public static void Apply(Image image, Color fill, Color border, float radius, float borderWidth)
        {
            image.sprite = Rounded(fill, border, radius, borderWidth);
            image.type = Image.Type.Sliced;
            image.fillCenter = true;
            image.pixelsPerUnitMultiplier = 1f;
            image.color = Color.white;
        }

        /// <summary>바탕색에 맞는 테두리. 데스크톱처럼 흰 칸·줄·옅은 바탕에는 하늘색 테두리, 진한 강조색과 창 틀색에는 테두리 없음(Color.clear).</summary>
        public static Color BorderFor(Color fill)
        {
            if (fill == MobileTheme.Field || fill == MobileTheme.Row || fill == MobileTheme.Panel)
            {
                return MobileTheme.RowBorder;
            }

            return Color.clear;
        }

        #endregion

        #region Private Helpers

        private static Texture2D NewTexture(int size, bool mipmaps)
        {
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, mipmaps);
            texture.hideFlags = HideFlags.HideAndDontSave;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = mipmaps ? FilterMode.Trilinear : FilterMode.Bilinear;
            return texture;
        }

        //== 가운데가 원점인 둥근 사각형까지의 거리(안쪽이 음수)
        private static float RoundedBoxDistance(Vector2 p, float half, float radius)
        {
            Vector2 q = new Vector2(Mathf.Abs(p.x) - (half - radius), Mathf.Abs(p.y) - (half - radius));
            Vector2 outside = new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f));
            return outside.magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - radius;
        }

        //== 점에서 선분까지 거리
        private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Vector2.Dot(ab, ab));
            return (p - (a + ab * t)).magnitude;
        }

        #endregion
    }
}
