using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DesktopSchedule.Mobile.UI
{
    /// <summary>탭 줄·머리줄에 쓰는 선 그림.</summary>
    public enum MobileIcon
    {
        Day,
        Month,
        Todo,
        Memo,
        Search,
        Settings,
        Plus,
        ChevronLeft,
        ChevronRight,
        ChevronDown,
        Close
    }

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

        //== 둥근 판은 단추·줄을 칠할 때마다 찾으므로 글 열쇠를 만들지 않고 값으로 찾는다
        private static readonly Dictionary<RoundedKey, Sprite> _rounded = new Dictionary<RoundedKey, Sprite>();
        private static readonly Dictionary<MobileIcon, Sprite> _icons = new Dictionary<MobileIcon, Sprite>();

        #endregion

        #region Public API

        /// <summary>둥근 사각형 스프라이트(9-slice). borderWidth 가 0 이면 테두리 없이 채우기만 합니다. 크기는 기준 해상도 픽셀.</summary>
        public static Sprite Rounded(Color fill, Color border, float radius, float borderWidth)
        {
            int r = Mathf.Max(1, Mathf.RoundToInt(radius * Supersample));
            int bw = Mathf.Clamp(Mathf.RoundToInt(borderWidth * Supersample), 0, r);
            RoundedKey key = new RoundedKey(fill, border, r, bw);
            if (_rounded.TryGetValue(key, out Sprite cached) && cached != null)
            {
                return cached;
            }

            int size = r * 2 + 2;
            Color32[] pixels = new Color32[size * size];
            float half = size * 0.5f;
            float innerRadius = Mathf.Max(0f, r - bw);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f - half, y + 0.5f - half);
                    float outerCoverage = Mathf.Clamp01(0.5f - RoundedBoxDistance(p, Square(half), r));
                    Color color = fill;
                    if (bw > 0)
                    {
                        float innerCoverage = Mathf.Clamp01(0.5f - RoundedBoxDistance(p, Square(half - bw), innerRadius));
                        color = Color.Lerp(border, fill, innerCoverage);
                    }

                    color.a *= outerCoverage;
                    pixels[y * size + x] = color;
                }
            }

            Sprite sprite = BuildSprite(size, pixels, false, PixelsPerUnit, r + 1);
            _rounded[key] = sprite;
            return sprite;
        }

        /// <summary>
        /// 부드러운 그림자(검은색, 가장자리로 갈수록 옅어짐). 9-slice 이므로 어떤 크기에도 늘려 쓰고, 색(알파)은 Image.color 로 정합니다.
        /// </summary>
        /// <param name="radius">그림자를 드리울 판의 모서리 반지름.</param>
        /// <param name="blur">판 밖으로 번지는 거리.</param>
        public static Sprite Shadow(float radius, float blur)
        {
            int r = Mathf.Max(1, Mathf.RoundToInt(radius * Supersample * 0.5f));
            int b = Mathf.Max(1, Mathf.RoundToInt(blur * Supersample * 0.5f));
            string key = $"shadow/{r}/{b}";
            if (_cache.TryGetValue(key, out Sprite cached) && cached != null)
            {
                return cached;
            }

            //== 반 크기로 그려 두고 늘려 쓴다(그림자는 흐려서 표가 나지 않음)
            int size = (r + b) * 2 + 2;
            Color32[] pixels = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f - half, y + 0.5f - half);
                    float distance = RoundedBoxDistance(p, Square(half - b), r);
                    float t = Mathf.Clamp01(distance / b);
                    float alpha = distance <= 0f ? 1f : (1f - t) * (1f - t);
                    pixels[y * size + x] = new Color(0f, 0f, 0f, alpha);
                }
            }

            Sprite sprite = BuildSprite(size, pixels, false, PixelsPerUnit * 0.5f, r + b + 1);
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

            Color32[] pixels = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f - half, y + 0.5f - half);
                    float outerCoverage = Mathf.Clamp01(0.5f - RoundedBoxDistance(p, Square(half - 1f), radius));
                    float innerCoverage = Mathf.Clamp01(0.5f - RoundedBoxDistance(p, Square(half - 1f - borderWidth), radius - borderWidth));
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

            Sprite sprite = BuildSprite(size, pixels, true, PixelsPerUnit, 0f);
            _cache[key] = sprite;
            return sprite;
        }

        /// <summary>
        /// 선 그림(24 칸 격자에 굵기 2 의 선으로 그린 아이콘)을 흰색으로 만듭니다. 색은 Image.color 로 입힙니다. 크게 그리고 밉맵으로 줄여 씁니다.
        /// </summary>
        public static Sprite Icon(MobileIcon icon)
        {
            if (_icons.TryGetValue(icon, out Sprite cached) && cached != null)
            {
                return cached;
            }

            const int size = 96;
            const float scale = size / 24f;
            const float halfStroke = 1f * scale;
            List<IconShape> shapes = IconShapes(icon);
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    //== 텍스처는 아래가 0, 격자는 위가 0
                    Vector2 p = new Vector2((x + 0.5f) / scale, 24f - (y + 0.5f) / scale);
                    float distance = float.MaxValue;
                    for (int i = 0; i < shapes.Count; i++)
                    {
                        distance = Mathf.Min(distance, shapes[i].Distance(p));
                    }

                    float coverage = Mathf.Clamp01(halfStroke + 0.5f - distance * scale);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, coverage);
                }
            }

            Sprite sprite = BuildSprite(size, pixels, true, PixelsPerUnit, 0f);
            _icons[icon] = sprite;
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

        //== 아이콘의 선(격자 좌표, 위가 0). 굵기는 Icon 이 입힌다
        private static List<IconShape> IconShapes(MobileIcon icon)
        {
            List<IconShape> shapes = new List<IconShape>();
            switch (icon)
            {
                case MobileIcon.Day:
                    shapes.Add(IconShape.Box(4f, 5f, 16f, 15f, 2f));
                    shapes.Add(IconShape.Line(4f, 10f, 20f, 10f));
                    shapes.Add(IconShape.Line(9f, 3f, 9f, 7f));
                    shapes.Add(IconShape.Line(15f, 3f, 15f, 7f));
                    break;
                case MobileIcon.Month:
                    shapes.Add(IconShape.Box(3f, 4f, 18f, 17f, 2f));
                    shapes.Add(IconShape.Line(3f, 9f, 21f, 9f));
                    for (int i = 0; i < 3; i++)
                    {
                        shapes.Add(IconShape.Line(7.5f + i * 4f, 13f, 8.5f + i * 4f, 13f));
                        shapes.Add(IconShape.Line(7.5f + i * 4f, 17f, 8.5f + i * 4f, 17f));
                    }

                    break;
                case MobileIcon.Todo:
                    shapes.Add(IconShape.Box(4f, 4f, 16f, 16f, 3f));
                    shapes.Add(IconShape.Line(8f, 12f, 11f, 15f));
                    shapes.Add(IconShape.Line(11f, 15f, 16f, 9f));
                    break;
                case MobileIcon.Memo:
                    shapes.Add(IconShape.Line(6f, 3f, 15f, 3f));
                    shapes.Add(IconShape.Line(15f, 3f, 19f, 7f));
                    shapes.Add(IconShape.Line(19f, 7f, 19f, 21f));
                    shapes.Add(IconShape.Line(19f, 21f, 6f, 21f));
                    shapes.Add(IconShape.Line(6f, 21f, 6f, 3f));
                    shapes.Add(IconShape.Line(9f, 11f, 16f, 11f));
                    shapes.Add(IconShape.Line(9f, 15f, 16f, 15f));
                    break;
                case MobileIcon.Search:
                    shapes.Add(IconShape.Ring(11f, 11f, 7f));
                    shapes.Add(IconShape.Line(16.5f, 16.5f, 20f, 20f));
                    break;
                case MobileIcon.Settings:
                    //== 톱니바퀴(이 8개가 붙은 외곽선 + 가운데 구멍)와 오른쪽 아래 렌치. 바퀴살만 그리면 해·문양처럼 보인다
                    AddGear(shapes, 9.2f, 9.2f, 8f, 6.1f, 8, 9f * Mathf.Deg2Rad);
                    shapes.Add(IconShape.Ring(9.2f, 9.2f, 2.5f));
                    shapes.Add(IconShape.Line(14.2f, 21.4f, 17.9f, 17.6f));
                    AddArc(shapes, 19.9f, 15.3f, 2.8f, -45f + 38f, -45f + 360f - 38f, 24);
                    break;
                case MobileIcon.ChevronLeft:
                    shapes.Add(IconShape.Line(15f, 5f, 8f, 12f));
                    shapes.Add(IconShape.Line(8f, 12f, 15f, 19f));
                    break;
                case MobileIcon.ChevronRight:
                    shapes.Add(IconShape.Line(9f, 5f, 16f, 12f));
                    shapes.Add(IconShape.Line(16f, 12f, 9f, 19f));
                    break;
                case MobileIcon.ChevronDown:
                    shapes.Add(IconShape.Line(6f, 9f, 12f, 15f));
                    shapes.Add(IconShape.Line(12f, 15f, 18f, 9f));
                    break;
                case MobileIcon.Close:
                    shapes.Add(IconShape.Line(6f, 6f, 18f, 18f));
                    shapes.Add(IconShape.Line(18f, 6f, 6f, 18f));
                    break;
                case MobileIcon.Plus:
                    shapes.Add(IconShape.Line(12f, 5f, 12f, 19f));
                    shapes.Add(IconShape.Line(5f, 12f, 19f, 12f));
                    break;
            }

            return shapes;
        }

        //== 정사각형 픽셀을 텍스처에 올려 스프라이트로 만든다. sliceEdge 가 0 보다 크면 그만큼을 9-slice 가장자리로 둔다(앱이 끝날 때까지 남김)
        private static Sprite BuildSprite(int size, Color32[] pixels, bool mipmaps, float pixelsPerUnit, float sliceEdge)
        {
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, mipmaps);
            texture.hideFlags = HideFlags.HideAndDontSave;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = mipmaps ? FilterMode.Trilinear : FilterMode.Bilinear;
            texture.SetPixels32(pixels);
            texture.Apply(mipmaps, true);
            Rect rect = new Rect(0f, 0f, size, size);
            Vector2 pivot = new Vector2(0.5f, 0.5f);
            Sprite sprite = sliceEdge > 0f
                ? Sprite.Create(texture, rect, pivot, pixelsPerUnit, 0, SpriteMeshType.FullRect, new Vector4(sliceEdge, sliceEdge, sliceEdge, sliceEdge))
                : Sprite.Create(texture, rect, pivot, pixelsPerUnit);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        private static Vector2 Square(float half)
        {
            return new Vector2(half, half);
        }

        //== 가운데가 원점인 둥근 사각형(반 너비·반 높이 half)까지의 거리(안쪽이 음수)
        private static float RoundedBoxDistance(Vector2 p, Vector2 half, float radius)
        {
            Vector2 q = new Vector2(Mathf.Abs(p.x) - (half.x - radius), Mathf.Abs(p.y) - (half.y - radius));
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

        //== 톱니바퀴 외곽선: 이 꼭대기(바깥 반지름)와 뿌리(안 반지름)를 번갈아 잇는다. 첫 이는 위쪽
        private static void AddGear(List<IconShape> shapes, float cx, float cy, float outer, float inner, int teeth, float topHalf)
        {
            List<Vector2> points = new List<Vector2>();
            float step = Mathf.PI / teeth;
            for (int i = 0; i < teeth; i++)
            {
                float center = 2f * Mathf.PI * i / teeth - Mathf.PI * 0.5f;
                AddPolar(points, cx, cy, center - step, inner);
                AddPolar(points, cx, cy, center - topHalf * 1.6f, inner);
                AddPolar(points, cx, cy, center - topHalf, outer);
                AddPolar(points, cx, cy, center + topHalf, outer);
                AddPolar(points, cx, cy, center + topHalf * 1.6f, inner);
                AddPolar(points, cx, cy, center + step, inner);
            }

            for (int i = 0; i < points.Count; i++)
            {
                Vector2 a = points[i];
                Vector2 b = points[(i + 1) % points.Count];
                shapes.Add(IconShape.Line(a.x, a.y, b.x, b.y));
            }
        }

        //== 원호(도 단위, 격자 좌표는 아래로 갈수록 y 가 커짐)
        private static void AddArc(List<IconShape> shapes, float cx, float cy, float radius, float fromDegrees, float toDegrees, int segments)
        {
            Vector2 previous = Vector2.zero;
            for (int i = 0; i <= segments; i++)
            {
                float angle = Mathf.Lerp(fromDegrees, toDegrees, i / (float)segments) * Mathf.Deg2Rad;
                Vector2 point = new Vector2(cx + radius * Mathf.Cos(angle), cy + radius * Mathf.Sin(angle));
                if (i > 0)
                {
                    shapes.Add(IconShape.Line(previous.x, previous.y, point.x, point.y));
                }

                previous = point;
            }
        }

        private static void AddPolar(List<Vector2> points, float cx, float cy, float angle, float radius)
        {
            points.Add(new Vector2(cx + radius * Mathf.Cos(angle), cy + radius * Mathf.Sin(angle)));
        }

        #endregion

        #region Nested Types

        //== 선분, 고리(원 둘레), 둥근 사각형 테두리. Distance 는 선의 가운데까지 거리
        private readonly struct IconShape
        {
            private readonly int _kind;
            private readonly Vector2 _a;
            private readonly Vector2 _b;
            private readonly float _radius;

            private IconShape(int kind, Vector2 a, Vector2 b, float radius)
            {
                _kind = kind;
                _a = a;
                _b = b;
                _radius = radius;
            }

            public static IconShape Line(float x1, float y1, float x2, float y2)
            {
                return new IconShape(0, new Vector2(x1, y1), new Vector2(x2, y2), 0f);
            }

            public static IconShape Ring(float cx, float cy, float radius)
            {
                return new IconShape(1, new Vector2(cx, cy), Vector2.zero, radius);
            }

            //== 왼쪽 위 (x, y), 너비·높이, 모서리 반지름
            public static IconShape Box(float x, float y, float width, float height, float radius)
            {
                return new IconShape(2, new Vector2(x + width * 0.5f, y + height * 0.5f), new Vector2(width * 0.5f, height * 0.5f), radius);
            }

            public float Distance(Vector2 p)
            {
                switch (_kind)
                {
                    case 0:
                        return SegmentDistance(p, _a, _b);
                    case 1:
                        return Mathf.Abs((p - _a).magnitude - _radius);
                    default:
                        return Mathf.Abs(RoundedBoxDistance(p - _a, _b, _radius));
                }
            }
        }

        //== 둥근 판 스프라이트를 찾는 열쇠(색은 8비트로 맞춘 값, 반지름·테두리는 텍스처 픽셀)
        private readonly struct RoundedKey : IEquatable<RoundedKey>
        {
            private readonly uint _fill;
            private readonly uint _border;
            private readonly int _radius;
            private readonly int _borderWidth;

            public RoundedKey(Color fill, Color border, int radius, int borderWidth)
            {
                _fill = Pack(fill);
                _border = Pack(border);
                _radius = radius;
                _borderWidth = borderWidth;
            }

            public bool Equals(RoundedKey other)
            {
                return _fill == other._fill && _border == other._border && _radius == other._radius && _borderWidth == other._borderWidth;
            }

            public override bool Equals(object obj)
            {
                return obj is RoundedKey other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = (int)_fill;
                    hash = hash * 397 ^ (int)_border;
                    hash = hash * 397 ^ _radius;
                    return hash * 397 ^ _borderWidth;
                }
            }

            //== ColorUtility.ToHtmlStringRGBA 와 같은 8비트 반올림
            private static uint Pack(Color color)
            {
                return (Channel(color.r) << 24) | (Channel(color.g) << 16) | (Channel(color.b) << 8) | Channel(color.a);
            }

            private static uint Channel(float value)
            {
                return (uint)Mathf.Clamp(Mathf.RoundToInt(value * 255f), 0, 255);
            }
        }

        #endregion
    }
}
