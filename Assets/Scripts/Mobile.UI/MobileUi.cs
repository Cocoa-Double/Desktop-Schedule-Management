using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using DesktopSchedule.Shared.Graphics;

namespace DesktopSchedule.Mobile.UI
{
    /// <summary>
    /// 모바일 화면을 코드로 만드는 도우미(UGUI). 프리팹 없이 Canvas·글·단추·스크롤 목록을 만듭니다.
    /// </summary>
    /// <remarks>
    /// 크기는 MobileTheme 의 기준 해상도 픽셀입니다. 글꼴은 Font·BoldFont 에 넣은 것을 쓰므로 언어가 바뀌면 먼저 두 글꼴을 바꾸고 화면을 다시 만듭니다.
    /// 모양은 데스크톱과 같습니다(MobileSkin): 단추·줄·입력 칸은 둥근 모서리, 흰 칸과 옅은 줄에는 하늘색 테두리, 머리줄 아래와 탭 줄 위에는 창 틀색 선.
    /// 나중에 프리팹으로 옮길 때도 이 함수들이 만드는 구조(이름·레이아웃 그룹)를 그대로 따르면 됩니다.
    /// </remarks>
    public static class MobileUi
    {
        #region Constants

        /// <summary>눌린 색으로 바뀌는 시간. 짧게 톡 눌러도 한두 프레임은 보이게 합니다.</summary>
        private const float PressFadeSeconds = 0.08f;

        private const string DestroyedName = "(Destroyed)";

        /// <summary>한 줄 칸 높이 = 글자 크기 × 이 값. 어떤 글꼴이든 한 줄(줄 높이 0.9~1.75배)은 들어가고 두 줄은 들어가지 않습니다.</summary>
        private const float SingleLineRatio = 1.75f;

        /// <summary>이름 열이 가장 긴 이름에 맞춰 넓어질 수 있는 한계(그보다 긴 이름은 두 줄로 꺾임).</summary>
        private const float MaxLabelWidth = MobileTheme.LabelWidth * 1.7f;

        /// <summary>아래 입력 줄 [추가] 단추의 기본 너비(긴 언어에서는 SetLabelFitted 로 넓어짐).</summary>
        public const float InputBarButtonWidth = MobileTheme.HeaderButtonWidth * 1.4f;

        /// <summary>CreateDropdownButton 글 칸의 왼쪽(28)·오른쪽(▼ 자리 60) 여백 합. 글이 들어갈 너비 = 단추 너비 - 이 값.</summary>
        public const float DropdownTextInset = 88f;

        /// <summary>미리 그려 둘 글 크기(기준 해상도 픽셀). 화면에서 쓰는 크기들입니다.</summary>
        private static readonly int[] WarmSizes = { MobileTheme.TitleSize, MobileTheme.BodySize, MobileTheme.SmallSize, MobileTheme.SectionSize, MobileTheme.TabLabelSize, MobileTheme.SmallSize - 4 };

        #endregion

        #region Properties

        /// <summary>새로 만드는 글에 쓸 글꼴.</summary>
        public static Font Font { get; set; }

        /// <summary>굵은 글에 쓸 글꼴. null 이면 Font 를 FontStyle.Bold 로 그립니다(OS 글꼴을 쓰는 언어).</summary>
        public static Font BoldFont { get; set; }

        /// <summary>CreateCanvas 로 만든 화면 Canvas. 글자를 미리 그릴 때 크기 배율을 읽습니다.</summary>
        public static Canvas RootCanvas { get; private set; }

        #endregion

        #region Public API - Root

        /// <summary>화면 전체를 덮는 Canvas(1080×1920 기준으로 늘이고 줄임).</summary>
        public static Canvas CreateCanvas(string name)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(MobileTheme.ReferenceWidth, MobileTheme.ReferenceHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            RootCanvas = canvas;
            return canvas;
        }

        /// <summary>
        /// 화면 전체 크기 배율(글자 크기 설정). 기준 해상도를 1/배율로 바꿔 글·단추·여백이 같이 커지거나 작아집니다(배치가 깨지지 않음).
        /// </summary>
        public static void SetUiScale(float scale)
        {
            if (RootCanvas == null)
            {
                return;
            }

            CanvasScaler scaler = RootCanvas.GetComponent<CanvasScaler>();
            float safeScale = Mathf.Clamp(scale, 0.7f, 1.5f);
            scaler.referenceResolution = new Vector2(MobileTheme.ReferenceWidth / safeScale, MobileTheme.ReferenceHeight / safeScale);
        }

        /// <summary>
        /// 노치·펀치홀 띠와 아래 제스처 띠(안전 영역 밖)를 위는 머리줄 색, 아래는 탭 줄 색으로 칠합니다. 안전 영역보다 먼저(뒤에) 만듭니다.
        /// 화면은 안전 영역 안에만 그리므로 이 판은 바깥 띠에서만 보입니다.
        /// </summary>
        public static void CreateSafeAreaBleed(Transform canvas)
        {
            Image top = CreateImage("TopBleed", canvas, MobileTheme.TitleBar);
            Stretch(top.rectTransform);
            top.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            top.raycastTarget = false;
            Image bottom = CreateImage("BottomBleed", canvas, MobileTheme.Sidebar);
            Stretch(bottom.rectTransform);
            bottom.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            bottom.raycastTarget = false;
        }

        /// <summary>터치·클릭을 UI 로 보내는 EventSystem 이 없으면 만듭니다(Input System 모듈).</summary>
        public static void EnsureEventSystem()
        {
            if (EventSystem.current != null || UnityEngine.Object.FindAnyObjectByType<EventSystem>() != null)
            {
                return;
            }

            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }

        #endregion

        #region Public API - Elements

        public static RectTransform CreateRect(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        /// <summary>부모를 꽉 채웁니다.</summary>
        public static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        /// <summary>
        /// 판을 부모의 위(atTop)나 아래 가장자리에 가로로 꽉 채워 붙입니다(머리줄·검색 줄·입력 줄·탭 줄·단추 줄·가장자리 선).
        /// </summary>
        /// <param name="height">판 높이.</param>
        /// <param name="inset">가장자리에서 안쪽으로 띄울 거리(검색 줄은 머리줄 높이만큼 아래).</param>
        public static void DockEdge(RectTransform rect, bool atTop, float height, float inset = 0f)
        {
            float y = atTop ? 1f : 0f;
            rect.anchorMin = new Vector2(0f, y);
            rect.anchorMax = new Vector2(1f, y);
            rect.pivot = new Vector2(0.5f, y);
            rect.sizeDelta = new Vector2(0f, height);
            rect.anchoredPosition = new Vector2(0f, atTop ? -inset : inset);
        }

        /// <summary>판을 부모의 한 점(anchor)에 고정 크기로 놓습니다(떠 있는 단추·배지·아이콘·점 등).</summary>
        public static void Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 size, Vector2 position)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
        }

        public static Image CreateImage(string name, Transform parent, Color color)
        {
            RectTransform rect = CreateRect(name, parent);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            return image;
        }

        public static Text CreateText(string name, Transform parent, string text, int size, Color color, TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            RectTransform rect = CreateRect(name, parent);
            Text label = rect.gameObject.AddComponent<Text>();
            label.font = Font;
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.raycastTarget = false;
            return label;
        }

        /// <summary>배경색 단추와 가운데 글. 눌린 색은 pressed.</summary>
        public static Button CreateButton(string name, Transform parent, string label, int size, Color background, Color pressed, Color ink, Action onClick)
        {
            Image image = CreateImage(name, parent, Color.white);
            Button button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            SetButtonColors(button, background, pressed);
            if (onClick != null)
            {
                button.onClick.AddListener(() => onClick());
            }

            Text text = CreateText("Label", image.transform, label, size, ink, TextAnchor.MiddleCenter);
            Stretch(text.rectTransform);
            return button;
        }

        /// <summary>
        /// 단추의 바탕색과 눌린 색을 바꿉니다. 바탕은 둥근 스프라이트(테두리는 MobileSkin.BorderFor)로 그리고, 눌린 색은 그 위에 곱하는 색으로 맞춥니다.
        /// 바탕이 투명하면 그림 없이 눌렀을 때만 pressed 를 보입니다.
        /// </summary>
        public static void SetButtonColors(Button button, Color background, Color pressed, float radius = MobileTheme.SmallRadius)
        {
            Image image = button.targetGraphic as Image;
            ColorBlock colors = button.colors;
            if (background.a <= 0f)
            {
                //== 투명 단추는 어떤 바탕 위에 있어도 보이게 진한 반투명 판으로 누름을 보인다
                if (image != null)
                {
                    MobileSkin.Apply(image, MobileTheme.PressOverlay, Color.clear, radius, 0f);
                }

                colors.normalColor = Color.clear;
                colors.highlightedColor = Color.clear;
                colors.selectedColor = Color.clear;
                colors.pressedColor = Color.white;
                colors.disabledColor = Color.clear;
            }
            else
            {
                if (image != null)
                {
                    Color border = MobileSkin.BorderFor(background);
                    MobileSkin.Apply(image, background, border, radius, border.a > 0f ? MobileTheme.Line : 0f);
                }

                colors.normalColor = Color.white;
                colors.highlightedColor = Color.white;
                colors.selectedColor = Color.white;
                colors.pressedColor = Multiplier(background, pressed);
                colors.disabledColor = new Color(1f, 1f, 1f, 0.4f);
            }

            colors.colorMultiplier = 1f;

            //== 색을 바꾸면 Selectable 이 지금 색에서 새 색으로 서서히 바꾼다. 새로 만든 투명 단추는 그동안 눌린 판이 비쳐 번쩍이므로 먼저 바로 맞춘 뒤 누름용 시간을 넣는다
            colors.fadeDuration = 0f;
            button.colors = colors;
            colors.fadeDuration = PressFadeSeconds;
            button.colors = colors;
        }

        /// <summary>
        /// 단추의 바탕색·눌린 색과 테두리 색을 함께 정합니다(고른 옆 탭의 Surface + RowBorder, 펼침 단추의 Field + FieldBorder 처럼 BorderFor 와 다른 테두리).
        /// </summary>
        public static void SetButtonColors(Button button, Color background, Color pressed, Color border, float radius = MobileTheme.SmallRadius)
        {
            SetButtonColors(button, background, pressed, radius);
            Image image = button.targetGraphic as Image;
            if (image != null && background.a > 0f)
            {
                MobileSkin.Apply(image, background, border, radius, border.a > 0f ? MobileTheme.Line : 0f);
            }
        }

        /// <summary>
        /// 글에 들어갈 글자를 글꼴 글자판에 미리 그려 둡니다. 화면을 만들기 전에 부르면, 처음 보는 글자 때문에 글자판이 커질 때 화면의 모든 글이 한 번 깜빡이는 일을 이 시점(그리기 전)으로 옮깁니다.
        /// </summary>
        public static void WarmGlyphs(string characters)
        {
            if (string.IsNullOrEmpty(characters) || Font == null)
            {
                return;
            }

            float scale = RootCanvas != null && RootCanvas.scaleFactor > 0f ? RootCanvas.scaleFactor : 1f;
            for (int i = 0; i < WarmSizes.Length; i++)
            {
                float pixels = WarmSizes[i] * scale;
                int floor = Mathf.FloorToInt(pixels);
                int round = Mathf.RoundToInt(pixels);
                RequestGlyphs(characters, floor);
                if (round != floor)
                {
                    RequestGlyphs(characters, round);
                }
            }
        }

        /// <summary>둥근 판(줄·카드). 흰 칸과 옅은 바탕에는 하늘색 테두리를 두릅니다.</summary>
        public static Image CreateCard(string name, Transform parent, Color fill, float radius = MobileTheme.SmallRadius)
        {
            Image card = CreateImage(name, parent, fill);
            Color border = MobileSkin.BorderFor(fill);
            MobileSkin.Apply(card, fill, border, radius, border.a > 0f ? MobileTheme.Line : 0f);
            return card;
        }

        /// <summary>체크 상자 그림을 바꿉니다(데스크톱과 같은 그림).</summary>
        public static void SetCheckbox(Button check, bool isChecked)
        {
            Image image = check.targetGraphic as Image;
            if (image == null)
            {
                return;
            }

            image.sprite = MobileSkin.Checkbox(isChecked);
            image.type = Image.Type.Simple;
            image.preserveAspect = true;
            image.color = Color.white;
            ColorBlock colors = check.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Color.white;
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(0.85f, 0.9f, 0.95f, 1f);
            check.colors = colors;
        }

        /// <summary>판의 위나 아래 가장자리에 창 틀색 선을 긋습니다(머리줄 아래, 탭 줄·입력 줄 위). 레이아웃 그룹은 이 선을 건너뜁니다.</summary>
        public static Image AddEdgeLine(RectTransform bar, bool atTop)
        {
            Image line = CreateImage("Edge", bar, MobileTheme.Frame);
            line.raycastTarget = false;
            LayoutElement element = line.gameObject.AddComponent<LayoutElement>();
            element.ignoreLayout = true;
            DockEdge(line.rectTransform, atTop, MobileTheme.EdgeLine);
            return line;
        }

        /// <summary>글을 굵게(또는 보통으로). BoldFont 가 있으면 그 글꼴로 바꾸고, 없으면 FontStyle.Bold.</summary>
        public static void SetBold(Text text, bool isBold = true)
        {
            if (isBold && BoldFont != null)
            {
                text.font = BoldFont;
                text.fontStyle = FontStyle.Normal;
            }
            else
            {
                text.font = Font;
                text.fontStyle = isBold ? FontStyle.Bold : FontStyle.Normal;
            }
        }

        /// <summary>언어가 바뀐 뒤 글꼴을 지금 것으로 바꿉니다. 굵은 글은 굵게 둡니다.</summary>
        public static void ApplyFont(Text text)
        {
            SetBold(text, IsBold(text));
        }

        /// <summary>한 줄 입력 칸(흰 바탕, 회색 안내 글). isPassword 면 ● 로 가립니다.</summary>
        public static InputField CreateInputField(string name, Transform parent, string placeholder, int size, bool isPassword)
        {
            Image background = CreateImage(name, parent, MobileTheme.Field);
            MobileSkin.Apply(background, MobileTheme.Field, MobileTheme.FieldBorder, MobileTheme.SmallRadius, MobileTheme.Line);
            InputField field = background.gameObject.AddComponent<InputField>();
            field.targetGraphic = background;

            float inset = MobileTheme.Padding * 0.6f;
            Text hint = CreateText("Placeholder", background.transform, placeholder, size, MobileTheme.InkMuted);
            Stretch(hint.rectTransform);
            hint.rectTransform.offsetMin = new Vector2(inset, 0f);
            hint.rectTransform.offsetMax = new Vector2(-inset, 0f);

            Text text = CreateText("Text", background.transform, string.Empty, size, MobileTheme.Ink);
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            Stretch(text.rectTransform);
            text.rectTransform.offsetMin = new Vector2(inset, 0f);
            text.rectTransform.offsetMax = new Vector2(-inset, 0f);

            field.textComponent = text;
            field.placeholder = hint;
            field.lineType = InputField.LineType.SingleLine;
            field.contentType = isPassword ? InputField.ContentType.Password : InputField.ContentType.Standard;
            field.asteriskChar = '●';
            //== 커서·선택 색(데스크톱 입력 칸과 같은 강조색, 기본 검은 1px 커서는 잘 안 보임)
            field.customCaretColor = true;
            field.caretColor = MobileTheme.AccentText;
            field.caretWidth = 4;
            field.selectionColor = new Color(0.36f, 0.66f, 0.93f, 0.35f);
            return field;
        }

        /// <summary>화면 위에 붙는 머리줄(높이 HeaderHeight, 가로로 단추·제목을 늘어놓음).</summary>
        public static Image CreateHeader(Transform parent)
        {
            Image header = CreateImage("Header", parent, MobileTheme.TitleBar);
            RectTransform rect = header.rectTransform;
            DockEdge(rect, true, MobileTheme.HeaderHeight);
            HorizontalLayoutGroup row = AddRowLayout(header, MobileTheme.Gap, TextAnchor.MiddleCenter, false, true);
            int padding = Mathf.RoundToInt(MobileTheme.Gap);
            row.padding = new RectOffset(padding, padding, padding, padding);
            AddEdgeLine(rect, false);
            return header;
        }

        /// <summary>머리줄 안 단추의 높이.</summary>
        public static float HeaderButtonHeight
        {
            get { return MobileTheme.HeaderHeight - MobileTheme.Gap * 2f; }
        }

        /// <summary>머리줄 단추. 판 없이 글자만 보이고 누르면 옅은 판이 보입니다(데스크톱 창 제목줄 단추와 같음). widthScale 로 너비를 늘입니다.</summary>
        public static Button CreateHeaderButton(Transform header, string name, string label, Action onClick, float widthScale = 1f)
        {
            Button button = CreateButton(name, header, label, MobileTheme.TitleSize, Color.clear, MobileTheme.RowPressed, MobileTheme.Ink, onClick);
            SetSize(button, HeaderButtonHeight, MobileTheme.HeaderButtonWidth * widthScale);
            return button;
        }

        /// <summary>머리줄의 선 그림 단추(설정 등).</summary>
        public static Button CreateHeaderIconButton(Transform header, string name, MobileIcon icon, Action onClick)
        {
            Button button = CreateHeaderButton(header, name, string.Empty, onClick);
            CreateIcon(button.transform, icon, MobileTheme.Ink, MobileTheme.IconSize);
            return button;
        }

        /// <summary>가운데에 선 그림을 놓습니다(size 는 한 변의 길이).</summary>
        public static Image CreateIcon(Transform parent, MobileIcon icon, Color color, float size)
        {
            Image image = CreateImage("Icon", parent, color);
            image.sprite = MobileSkin.Icon(icon);
            image.preserveAspect = true;
            image.raycastTarget = false;
            LayoutElement element = image.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = size;
            element.preferredHeight = size;
            element.minHeight = size;
            element.flexibleWidth = 0f;
            element.flexibleHeight = 0f;
            RectTransform rect = image.rectTransform;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(size, size);
            rect.anchoredPosition = Vector2.zero;
            return image;
        }

        /// <summary>Neko 얼굴 그림(MobileTheme.NekoFace)을 anchor 점에 정사각형으로 놓습니다(빈 목록 안내·말풍선). 그림이 없으면 만들지 않고 null.</summary>
        public static Image CreateNekoFace(Transform parent, Vector2 anchor, float size, Vector2 position)
        {
            Sprite face = MobileTheme.NekoFace;
            if (face == null)
            {
                return null;
            }

            Image image = CreateImage("Neko", parent, Color.white);
            image.sprite = face;
            image.preserveAspect = true;
            image.raycastTarget = false;
            Place(image.rectTransform, anchor, anchor, new Vector2(size, size), position);
            return image;
        }

        /// <summary>"#RRGGBB" 정수 색을 Color 로.</summary>
        public static Color FromRgb(int rgb)
        {
            return ColorRgb.From(rgb);
        }

        /// <summary>
        /// 머리줄 제목. 제목은 줄 전체의 가운데에 놓고(양쪽 단추 수와 상관없이 가운데), 그 자리에는 늘어나는 빈칸을 넣어 앞 단추는 왼쪽 끝, 뒤 단추는 오른쪽 끝으로 밀립니다.
        /// </summary>
        /// <remarks>
        /// 제목 바로 옆 단추는 늘 선 그림 단추(◀▶·＋)라 그림 양옆이 비어 있으므로, 제목 칸은 그 빈자리까지 씁니다(긴 날짜가 덜 꺾이게).
        /// 글은 SetHeaderTitle 로 넣습니다(한 줄에 안 들어가면 한 단계 작은 글자).
        /// </remarks>
        /// <param name="buttonsPerSide">한쪽 단추 수(제목이 단추와 겹치지 않게 비울 폭).</param>
        public static Text CreateHeaderTitle(Transform header, int buttonsPerSide = 1)
        {
            RectTransform spacer = CreateRect("Spacer", header);
            LayoutElement spacerElement = spacer.gameObject.AddComponent<LayoutElement>();
            spacerElement.flexibleWidth = 1f;

            Text title = CreateText("Title", header, string.Empty, MobileTheme.TitleSize, MobileTheme.Ink, TextAnchor.MiddleCenter);
            SetBold(title);
            title.raycastTarget = false;
            //== 크기 자동 맞춤(resizeTextForBestFit)은 쓰지 않는다: 다시 그릴 때마다 여러 크기를 만들어 글꼴 글자판이 새로 만들어지고 화면 글자가 모두 깜빡인다
            title.horizontalOverflow = HorizontalWrapMode.Wrap;
            title.verticalOverflow = VerticalWrapMode.Truncate;
            LayoutElement element = title.gameObject.AddComponent<LayoutElement>();
            element.ignoreLayout = true;
            RectTransform rect = title.rectTransform;
            Stretch(rect);
            float side = MobileTheme.Gap + buttonsPerSide * (MobileTheme.HeaderButtonWidth + MobileTheme.Gap);
            if (buttonsPerSide > 0)
            {
                //== 옆 그림 단추의 그림 바깥 빈자리(반 Gap 은 남김)
                side -= (MobileTheme.HeaderButtonWidth - MobileTheme.IconSize) * 0.5f - MobileTheme.Gap * 0.5f;
            }

            rect.offsetMin = new Vector2(side, 0f);
            rect.offsetMax = new Vector2(-side, 0f);
            return title;
        }

        /// <summary>
        /// 머리줄 제목 글을 넣습니다. 제목 크기(TitleSize)로 한 줄에 들어가지 않으면 본문 크기(BodySize)로 한 단계 줄이고, 그래도 길면 두 줄로 꺾습니다(머리줄에 두 줄까지 들어감).
        /// </summary>
        /// <remarks>두 크기는 WarmGlyphs 가 미리 그려 두는 크기라 글자판을 새로 만들지 않습니다(resizeTextForBestFit 과 다름). 칸 너비를 아직 모르면(배치 전) 제목 크기로 둡니다.</remarks>
        public static void SetHeaderTitle(Text title, string text)
        {
            ApplyFont(title);
            title.text = text ?? string.Empty;
            title.fontSize = MobileTheme.TitleSize;
            float width = title.rectTransform.rect.width;
            if (width > 0f && title.preferredWidth > width)
            {
                title.fontSize = MobileTheme.BodySize;
            }
        }

        /// <summary>한 줄 칸의 높이(글자 크기 × 1.75). 이 높이의 Wrap + Truncate 글은 칸 너비에서 한 줄로 잘립니다.</summary>
        public static float SingleLineHeight(int fontSize)
        {
            return Mathf.Ceil(fontSize * SingleLineRatio);
        }

        /// <summary>
        /// 글을 한 줄 칸으로 만듭니다(목록 줄 제목, 펼침 단추 글 등). 칸 너비를 넘는 낱말은 줄을 바꾸지 않고 잘려 보이지 않으며, 칸 밖으로 넘치지도 않습니다(HorizontalWrapMode.Overflow 를 쓰지 않음).
        /// </summary>
        /// <remarks>
        /// 레이아웃 그룹 안의 글은 LayoutElement 높이를, 앵커로 놓인 글은 앵커 세로 위치 anchorY 에 한 줄 높이로 다시 놓습니다(가로 앵커·여백은 그대로). 글자 크기를 바꾼 뒤에 부릅니다.
        /// 앵커로 놓인 글의 offsetMax/offsetMin 을 나중에 바꿀 때는 y 값을 그대로 둡니다.
        /// </remarks>
        /// <param name="anchorY">앵커로 놓인 글의 세로 가운데(0 아래 ~ 1 위). 두 줄 행의 위 칸은 0.725 처럼 그 칸의 가운데.</param>
        public static void SetSingleLine(Text text, float anchorY = 0.5f)
        {
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            float height = SingleLineHeight(text.fontSize);
            LayoutElement element = text.GetComponent<LayoutElement>();
            Transform parent = text.transform.parent;
            bool isInLayout = parent != null && parent.GetComponent<LayoutGroup>() != null && (element == null || element.ignoreLayout == false);
            if (isInLayout)
            {
                if (element == null)
                {
                    element = text.gameObject.AddComponent<LayoutElement>();
                }

                element.minHeight = height;
                element.preferredHeight = height;
                element.flexibleHeight = 0f;
                return;
            }

            RectTransform rect = text.rectTransform;
            rect.anchorMin = new Vector2(rect.anchorMin.x, anchorY);
            rect.anchorMax = new Vector2(rect.anchorMax.x, anchorY);
            rect.pivot = new Vector2(rect.pivot.x, 0.5f);
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, height);
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, 0f);
        }

        /// <summary>
        /// 여러 줄 글(안내·오류·말풍선·빈 목록 글): 레이아웃 그룹 안에서 높이가 글 줄 수만큼 늘어납니다. minHeight 는 한 줄일 때의 높이(이보다 작아지지 않음).
        /// </summary>
        /// <remarks>부모가 childControlHeight 인 레이아웃 그룹이어야 합니다. 고정 높이(SetSize) 칸에 여러 줄 글을 넣지 않습니다(두 줄째가 잘림, UI_GUIDE 6장).</remarks>
        public static LayoutElement SetWrapped(Text text, float minHeight)
        {
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return SetMinHeight(text, minHeight);
        }

        /// <summary>레이아웃 그룹 안에서 최소 높이만 정합니다. 내용(글·자식 레이아웃)이 더 높으면 그만큼 늘어납니다.</summary>
        public static LayoutElement SetMinHeight(Component target, float minHeight)
        {
            LayoutElement element = target.GetComponent<LayoutElement>();
            if (element == null)
            {
                element = target.gameObject.AddComponent<LayoutElement>();
            }

            element.minHeight = minHeight;
            element.preferredHeight = -1f;
            element.flexibleHeight = 0f;
            return element;
        }

        /// <summary>
        /// 판의 높이를 안의 내용(세로 쌓기)에 맞춥니다: VerticalLayoutGroup + ContentSizeFitter. 판은 피벗 쪽(위·아래 붙임이면 그 가장자리)을 고정한 채 늘어납니다.
        /// </summary>
        public static VerticalLayoutGroup FitHeightToContent(RectTransform panel, RectOffset padding, TextAnchor alignment)
        {
            VerticalLayoutGroup layout = AddColumnLayout(panel, 0f, alignment);
            layout.padding = padding;
            ContentSizeFitter fitter = panel.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            return layout;
        }

        /// <summary>
        /// 글 단추의 글을 바꾸고 너비를 글에 맞춥니다(minWidth 보다 좁아지지 않음). 긴 언어(fr·de·ru 등)에서 고정 너비 단추 글이 두 줄로 꺾이지 않게 합니다.
        /// </summary>
        /// <param name="inset">글 양옆 여백(한쪽).</param>
        public static void SetLabelFitted(Button button, string text, float minWidth, float inset = MobileTheme.Padding * 0.6f)
        {
            SetLabel(button, text);
            Text label = button.GetComponentInChildren<Text>(true);
            if (label == null)
            {
                return;
            }

            float width = Mathf.Max(minWidth, Mathf.Ceil(label.preferredWidth) + inset * 2f);
            LayoutElement element = button.GetComponent<LayoutElement>();
            if (element == null)
            {
                element = button.gameObject.AddComponent<LayoutElement>();
            }

            if (element.preferredWidth != width)
            {
                element.minWidth = width;
                element.preferredWidth = width;
                element.flexibleWidth = 0f;
            }
        }

        /// <summary>reference 글과 같은 글꼴·크기·굵기로 text 를 한 줄로 쓸 때의 너비(배치와 상관없이 잴 수 있음).</summary>
        public static float MeasureWidth(Text reference, string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return 0f;
            }

            TextGenerationSettings settings = reference.GetGenerationSettings(Vector2.zero);
            return reference.cachedTextGeneratorForLayout.GetPreferredWidth(text, settings) / reference.pixelsPerUnit;
        }

        /// <summary>
        /// 너비 width 인 한 줄 칸에 들어가는 첫 글을 고릅니다(예: 연도가 있는 날짜 → 연도 없는 날짜). 다 넘치면 마지막 글, width 를 아직 모르면(0 이하) 첫 글.
        /// </summary>
        /// <param name="reference">칸에 쓸 글과 같은 글꼴·크기의 글(재기용).</param>
        public static string PickFitting(Text reference, float width, string preferred, string shorter)
        {
            if (width <= 0f || MeasureWidth(reference, preferred) <= width)
            {
                return preferred;
            }

            return shorter;
        }

        /// <summary>
        /// 켜기/끄기 스위치(데스크톱 UiControls 스위치와 같은 모양: 둥근 판 안에 손잡이와 '켜짐/꺼짐'). 누르면 onToggle(바뀐 값).
        /// </summary>
        public static MobileSwitch CreateSwitch(Transform parent, Action<bool> onToggle)
        {
            return new MobileSwitch(parent, onToggle);
        }

        /// <summary>스위치가 든 줄 전체를 누를 수 있게 합니다(이름 글을 눌러도 스위치가 바뀜). 스위치 자체를 누르면 스위치만 받습니다.</summary>
        public static void MakeRowToggle(RectTransform row, MobileSwitch toggle)
        {
            Image hit = row.GetComponent<Image>();
            if (hit == null)
            {
                hit = row.gameObject.AddComponent<Image>();
            }

            hit.color = Color.white;
            Button button = row.gameObject.AddComponent<Button>();
            button.targetGraphic = hit;
            SetButtonColors(button, Color.clear, Color.clear);
            button.onClick.AddListener(toggle.Flip);
        }

        /// <summary>머리줄 아래부터 아래쪽 bottom 만큼을 남기고 채웁니다.</summary>
        public static void FillBelowHeader(RectTransform rect, float bottom = 0f)
        {
            Stretch(rect);
            rect.offsetMin = new Vector2(0f, bottom);
            rect.offsetMax = new Vector2(0f, -MobileTheme.HeaderHeight);
        }

        /// <summary>머리줄과 검색 줄 아래를 채웁니다.</summary>
        public static void FillBelowSearchBar(RectTransform rect)
        {
            Stretch(rect);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = new Vector2(0f, -(MobileTheme.HeaderHeight + MobileTheme.SearchBarHeight));
        }

        /// <summary>아래에 붙는 입력 줄: [입력 칸][단추]. 단추를 누르거나 키보드 완료를 누르면 submit(글). 보낸 뒤 칸을 비웁니다.</summary>
        public static InputField CreateInputBar(Transform parent, string placeholder, string buttonLabel, Action<string> submit, out Button button)
        {
            Image bar = CreateImage("InputBar", parent, MobileTheme.Sidebar);
            RectTransform rect = bar.rectTransform;
            DockEdge(rect, false, MobileTheme.InputBarHeight);
            HorizontalLayoutGroup row = AddRowLayout(bar, MobileTheme.Gap, TextAnchor.UpperLeft, false, true);
            int padding = Mathf.RoundToInt(MobileTheme.Gap);
            row.padding = new RectOffset(padding, padding, padding, padding);
            AddEdgeLine(rect, true);

            float height = MobileTheme.InputBarHeight - MobileTheme.Gap * 2f;
            InputField field = CreateInputField("Input", bar.transform, placeholder, MobileTheme.BodySize, false);
            SetSize(field, height);
            void Send()
            {
                string text = field.text;
                if (string.IsNullOrWhiteSpace(text))
                {
                    return;
                }

                field.text = string.Empty;
                submit?.Invoke(text.Trim());
            }

            field.onSubmit.AddListener(_ => Send());
            button = CreateButton("Add", bar.transform, buttonLabel, MobileTheme.BodySize, MobileTheme.Accent, MobileTheme.AccentPressed, MobileTheme.InkOnAccent, Send);
            SetSize(button, height, InputBarButtonWidth);
            return field;
        }

        /// <summary>머리줄 바로 아래에 붙는 검색 줄(높이 SearchBarHeight). 글이 바뀔 때마다 changed(글).</summary>
        public static InputField CreateSearchBar(Transform parent, Action<string> changed)
        {
            Image bar = CreateImage("SearchBar", parent, MobileTheme.Panel);
            DockEdge(bar.rectTransform, true, MobileTheme.SearchBarHeight, MobileTheme.HeaderHeight);

            InputField field = CreateInputField("Search", bar.transform, string.Empty, MobileTheme.BodySize, false);
            RectTransform fieldRect = (RectTransform)field.transform;
            Stretch(fieldRect);
            fieldRect.offsetMin = new Vector2(MobileTheme.Padding * 0.5f, MobileTheme.Gap);
            fieldRect.offsetMax = new Vector2(-MobileTheme.Padding * 0.5f, -MobileTheme.Gap);
            field.onValueChanged.AddListener(text => changed?.Invoke(text));
            return field;
        }

        /// <summary>입력 칸(검색 줄·입력 줄)의 안내 글과 입력 글꼴을 지금 언어에 맞춥니다.</summary>
        public static void SetPlaceholder(InputField field, string text)
        {
            ApplyFont(field.textComponent);
            if (field.placeholder is Text hint)
            {
                ApplyFont(hint);
                hint.text = text;
            }
        }

        /// <summary>글 단추의 글을 지금 글꼴로 바꿉니다.</summary>
        public static void SetLabel(Button button, string text)
        {
            Text label = button.GetComponentInChildren<Text>(true);
            if (label != null)
            {
                ApplyFont(label);
                label.text = text;
            }
        }

        /// <summary>레이아웃 그룹 안에서의 높이(고정). width 가 0 보다 크면 너비도 고정합니다.</summary>
        public static LayoutElement SetSize(Component target, float height, float width = -1f)
        {
            LayoutElement element = target.GetComponent<LayoutElement>();
            if (element == null)
            {
                element = target.gameObject.AddComponent<LayoutElement>();
            }

            element.minHeight = height;
            element.preferredHeight = height;
            //== 남는 높이를 나눠 갖지 않게(부모가 childForceExpand 여도 이 높이 그대로)
            element.flexibleHeight = 0f;
            if (width > 0f)
            {
                element.minWidth = width;
                element.preferredWidth = width;
                element.flexibleWidth = 0f;
            }
            else
            {
                element.flexibleWidth = 1f;
            }

            return element;
        }

        /// <summary>세로 스크롤 목록. 돌려주는 content 에 줄을 차례로 붙이면 위에서부터 쌓입니다.</summary>
        public static RectTransform CreateScrollList(string name, Transform parent, out ScrollRect scroll)
        {
            RectTransform root = CreateRect(name, parent);
            scroll = root.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 40f;

            RectTransform viewport = CreateRect("Viewport", root);
            Stretch(viewport);
            viewport.gameObject.AddComponent<RectMask2D>();
            //== 빈 곳을 끌어도 스크롤되도록 투명한 그림을 깐다
            Image hit = viewport.gameObject.AddComponent<Image>();
            hit.color = new Color(1f, 1f, 1f, 0f);

            RectTransform content = CreateRect("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.offsetMin = Vector2.zero;
            content.offsetMax = Vector2.zero;
            VerticalLayoutGroup layout = AddColumnLayout(content, MobileTheme.Gap);
            int padding = Mathf.RoundToInt(MobileTheme.Padding);
            layout.padding = new RectOffset(padding, padding, Mathf.RoundToInt(MobileTheme.Gap), padding);
            ContentSizeFitter fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;

            scroll.viewport = viewport;
            scroll.content = content;
            return content;
        }

        /// <summary>스크롤을 멈추고 목록을 맨 위로 올립니다(목록 뿌리는 위쪽 고정이라 y=0 이 맨 위, 레이아웃을 미리 돌릴 필요 없음).</summary>
        public static void ResetScroll(ScrollRect scroll)
        {
            scroll.StopMovement();
            RectTransform content = scroll.content;
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, 0f);
        }

        /// <summary>자식을 모두 지웁니다(목록 다시 만들기). 끄면 레이아웃에서 바로 빠지므로 Canvas 밖으로 옮기지 않습니다(옮기면 그 아래 그림마다 계층 변경을 알림).</summary>
        public static void Clear(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                GameObject child = parent.GetChild(i).gameObject;
                if (child.activeSelf == false && child.name == DestroyedName)
                {
                    continue;
                }

                child.SetActive(false);
                child.name = DestroyedName;
                UnityEngine.Object.Destroy(child);
            }
        }

        /// <summary>CreateButton 이 만든 가운데 글을 숨깁니다(글 대신 직접 만든 글·그림을 올리는 단추·카드).</summary>
        public static void HideLabel(Button button)
        {
            Text label = button.GetComponentInChildren<Text>(true);
            if (label != null)
            {
                label.gameObject.SetActive(false);
            }
        }

        #endregion

        #region Public API - Layout

        /// <summary>
        /// 가로로 늘어놓는 레이아웃(자식 크기는 레이아웃이 정함). forceExpandWidth 면 칸을 똑같이 나누고, forceExpandHeight 면 줄 높이를 채웁니다.
        /// </summary>
        public static HorizontalLayoutGroup AddRowLayout(Component target, float spacing, TextAnchor alignment, bool forceExpandWidth, bool forceExpandHeight)
        {
            HorizontalLayoutGroup layout = target.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = spacing;
            layout.childAlignment = alignment;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = forceExpandWidth;
            layout.childForceExpandHeight = forceExpandHeight;
            return layout;
        }

        /// <summary>위에서부터 쌓는 레이아웃(너비는 채우고 높이는 자식 크기대로).</summary>
        public static VerticalLayoutGroup AddColumnLayout(Component target, float spacing, TextAnchor alignment = TextAnchor.UpperLeft)
        {
            VerticalLayoutGroup layout = target.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = spacing;
            layout.childAlignment = alignment;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return layout;
        }

        /// <summary>높이 고정, 칸을 똑같이 나누는 줄(고르기 판의 단추 줄, 요일 줄, 달력 한 주).</summary>
        public static RectTransform CreateEvenRow(string name, Transform parent, float height, float spacing)
        {
            RectTransform row = CreateRect(name, parent);
            AddRowLayout(row, spacing, TextAnchor.UpperLeft, true, true);
            SetSize(row, height);
            return row;
        }

        #endregion

        #region Public API - Field Rows

        /// <summary>
        /// [이름 열][내용] 한 줄(일정 고치기·할 일 고치기). 이름은 labelWidth(0 이하면 LabelWidth) 너비로 고정되고, 내용은 돌려주는 줄에 이어 붙입니다.
        /// </summary>
        /// <remarks>긴 언어에서 이름이 글자 단위로 꺾이지 않게 화면마다 MeasureLabelColumn 으로 잰 너비를 넘깁니다.</remarks>
        public static RectTransform CreateLabeledRow(string name, Transform parent, string label, float height, out Text labelText, float labelWidth = 0f)
        {
            RectTransform row = CreateRect(name, parent);
            AddRowLayout(row, MobileTheme.Gap, TextAnchor.MiddleLeft, false, true);
            SetSize(row, height);
            labelText = CreateText("Label", row, label, MobileTheme.BodySize, MobileTheme.Ink, TextAnchor.MiddleLeft);
            SetLabelWidth(labelText, labelWidth);
            return row;
        }

        /// <summary>CreateLabeledRow 이름 열의 너비를 바꿉니다(0 이하면 LabelWidth).</summary>
        public static void SetLabelWidth(Text label, float width)
        {
            float safeWidth = width > 0f ? width : MobileTheme.LabelWidth;
            LayoutElement element = label.GetComponent<LayoutElement>();
            if (element == null)
            {
                element = label.gameObject.AddComponent<LayoutElement>();
            }

            element.minWidth = safeWidth;
            element.preferredWidth = safeWidth;
            element.flexibleWidth = 0f;
        }

        /// <summary>
        /// 이름 열 너비: 이름들 중 가장 긴 것이 한 줄에 들어가는 너비(LabelWidth 보다 좁아지지 않고, LabelWidth × 1.7 을 넘으면 그 너비에서 두 줄로 꺾임).
        /// 보이는 줄과 상관없이 그 화면의 모든 이름으로 재므로 줄을 켜고 꺼도 열이 움직이지 않습니다.
        /// </summary>
        /// <param name="reference">이름과 같은 글꼴·크기의 글(BodySize 보통 굵기, 글꼴을 지금 언어로 맞춘 뒤).</param>
        public static float MeasureLabelColumn(Text reference, params string[] labels)
        {
            float width = MobileTheme.LabelWidth;
            for (int i = 0; i < labels.Length; i++)
            {
                width = Mathf.Max(width, Mathf.Ceil(MeasureWidth(reference, labels[i])) + 2f);
            }

            return Mathf.Min(width, MaxLabelWidth);
        }

        /// <summary>눌러서 고르는 칸: 흰 칸(Field + FieldBorder)에 왼쪽 글(한 줄, 넘치면 ▼ 앞에서 잘림), 오른쪽 작은 ▼. 늘어나며 줄을 채웁니다.</summary>
        public static Button CreateDropdownButton(Transform parent, string text, Action onClick)
        {
            Button button = CreateButton("Dropdown", parent, text, MobileTheme.BodySize, MobileTheme.Field, MobileTheme.RowPressed, MobileTheme.Ink, onClick);
            MobileSkin.Apply(button.image, MobileTheme.Field, MobileTheme.FieldBorder, MobileTheme.SmallRadius, MobileTheme.Line);
            Text label = button.GetComponentInChildren<Text>();
            label.alignment = TextAnchor.MiddleLeft;
            label.rectTransform.offsetMin = new Vector2(28f, 0f);
            label.rectTransform.offsetMax = new Vector2(28f - DropdownTextInset, 0f);
            SetSingleLine(label);
            Image arrow = CreateIcon(button.transform, MobileIcon.ChevronDown, MobileTheme.InkMuted, 36f);
            Place(arrow.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(36f, 36f), new Vector2(-20f, 0f));
            SetFlexibleWidth(button);
            return button;
        }

        /// <summary>줄 끝의 작은 × 단추(그 항목 빼기·비우기). 너비만 정하고 높이는 줄을 따릅니다.</summary>
        public static Button CreateRemoveButton(Transform parent, float width, Action onClick)
        {
            Button remove = CreateButton("Remove", parent, string.Empty, MobileTheme.BodySize, MobileTheme.Row, MobileTheme.RowPressed, MobileTheme.InkMuted, onClick);
            CreateIcon(remove.transform, MobileIcon.Close, MobileTheme.InkMuted, 48f);
            LayoutElement element = remove.gameObject.AddComponent<LayoutElement>();
            element.minWidth = width;
            element.preferredWidth = width;
            element.flexibleWidth = 0f;
            return remove;
        }

        /// <summary>가로 줄 안에서 남는 너비를 채우게 합니다(글이 길어도 줄을 넘지 않게 최소 너비 0).</summary>
        public static LayoutElement SetFlexibleWidth(Component target)
        {
            LayoutElement element = target.GetComponent<LayoutElement>();
            if (element == null)
            {
                element = target.gameObject.AddComponent<LayoutElement>();
            }

            element.flexibleWidth = 1f;
            element.minWidth = 0f;
            return element;
        }

        #endregion

        #region Private Helpers

        private static void RequestGlyphs(string characters, int size)
        {
            if (size <= 0)
            {
                return;
            }

            Font.RequestCharactersInTexture(characters, size, FontStyle.Normal);
            if (BoldFont != null)
            {
                BoldFont.RequestCharactersInTexture(characters, size, FontStyle.Normal);
            }
            else
            {
                Font.RequestCharactersInTexture(characters, size, FontStyle.Bold);
            }
        }

        //== 굵게 그린 글인지: 앱 굵은 글꼴이거나 FontStyle.Bold
        private static bool IsBold(Text text)
        {
            if (text.fontStyle == FontStyle.Bold)
            {
                return true;
            }

            Font bold = MobileTheme.BundledBoldFont;
            return bold != null && text.font == bold;
        }

        //== 흰 그림에 곱해 background 를 pressed 로 보이게 하는 색
        private static Color Multiplier(Color background, Color pressed)
        {
            return new Color(Ratio(pressed.r, background.r), Ratio(pressed.g, background.g), Ratio(pressed.b, background.b), 1f);
        }

        private static float Ratio(float target, float source)
        {
            return source <= 0.001f ? 1f : Mathf.Clamp01(target / source);
        }

        #endregion
    }
}
