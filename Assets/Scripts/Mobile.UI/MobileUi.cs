using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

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
        #region Properties

        /// <summary>새로 만드는 글에 쓸 글꼴.</summary>
        public static Font Font { get; set; }

        /// <summary>굵은 글에 쓸 글꼴. null 이면 Font 를 FontStyle.Bold 로 그립니다(OS 글꼴을 쓰는 언어).</summary>
        public static Font BoldFont { get; set; }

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
            return canvas;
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
                if (image != null)
                {
                    MobileSkin.Apply(image, pressed, Color.clear, radius, 0f);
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
            colors.fadeDuration = 0.05f;
            button.colors = colors;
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
            RectTransform rect = line.rectTransform;
            float y = atTop ? 1f : 0f;
            rect.anchorMin = new Vector2(0f, y);
            rect.anchorMax = new Vector2(1f, y);
            rect.pivot = new Vector2(0.5f, y);
            rect.sizeDelta = new Vector2(0f, MobileTheme.EdgeLine);
            rect.anchoredPosition = Vector2.zero;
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
            return field;
        }

        /// <summary>화면 위에 붙는 머리줄(높이 HeaderHeight, 가로로 단추·제목을 늘어놓음).</summary>
        public static Image CreateHeader(Transform parent)
        {
            Image header = CreateImage("Header", parent, MobileTheme.TitleBar);
            RectTransform rect = header.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(0f, MobileTheme.HeaderHeight);
            rect.anchoredPosition = Vector2.zero;
            HorizontalLayoutGroup row = header.gameObject.AddComponent<HorizontalLayoutGroup>();
            int padding = Mathf.RoundToInt(MobileTheme.Gap);
            row.padding = new RectOffset(padding, padding, padding, padding);
            row.spacing = MobileTheme.Gap;
            row.childAlignment = TextAnchor.MiddleCenter;
            row.childControlWidth = true;
            row.childControlHeight = true;
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = true;
            AddEdgeLine(rect, false);
            return header;
        }

        /// <summary>머리줄 안 단추의 높이.</summary>
        public static float HeaderButtonHeight
        {
            get { return MobileTheme.HeaderHeight - MobileTheme.Gap * 2f; }
        }

        /// <summary>머리줄의 흰 단추(◀, ▶ 등). widthScale 로 너비를 늘입니다.</summary>
        public static Button CreateHeaderButton(Transform header, string name, string label, Action onClick, float widthScale = 1f)
        {
            Button button = CreateButton(name, header, label, MobileTheme.TitleSize, MobileTheme.Field, MobileTheme.RowPressed, MobileTheme.Ink, onClick);
            SetSize(button, HeaderButtonHeight, MobileTheme.HeaderButtonWidth * widthScale);
            return button;
        }

        /// <summary>머리줄 가운데를 채우는 굵은 제목.</summary>
        public static Text CreateHeaderTitle(Transform header)
        {
            Text title = CreateText("Title", header, string.Empty, MobileTheme.TitleSize, MobileTheme.Ink, TextAnchor.MiddleCenter);
            SetBold(title);
            SetSize(title, HeaderButtonHeight);
            return title;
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
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.sizeDelta = new Vector2(0f, MobileTheme.InputBarHeight);
            rect.anchoredPosition = Vector2.zero;
            HorizontalLayoutGroup row = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            int padding = Mathf.RoundToInt(MobileTheme.Gap);
            row.padding = new RectOffset(padding, padding, padding, padding);
            row.spacing = MobileTheme.Gap;
            row.childControlWidth = true;
            row.childControlHeight = true;
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = true;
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
            SetSize(button, height, MobileTheme.HeaderButtonWidth * 1.4f);
            return field;
        }

        /// <summary>머리줄 바로 아래에 붙는 검색 줄(높이 SearchBarHeight). 글이 바뀔 때마다 changed(글).</summary>
        public static InputField CreateSearchBar(Transform parent, Action<string> changed)
        {
            Image bar = CreateImage("SearchBar", parent, MobileTheme.Panel);
            RectTransform rect = bar.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(0f, MobileTheme.SearchBarHeight);
            rect.anchoredPosition = new Vector2(0f, -MobileTheme.HeaderHeight);

            InputField field = CreateInputField("Search", bar.transform, string.Empty, MobileTheme.BodySize, false);
            RectTransform fieldRect = (RectTransform)field.transform;
            Stretch(fieldRect);
            fieldRect.offsetMin = new Vector2(MobileTheme.Padding * 0.5f, MobileTheme.Gap);
            fieldRect.offsetMax = new Vector2(-MobileTheme.Padding * 0.5f, -MobileTheme.Gap);
            field.onValueChanged.AddListener(text => changed?.Invoke(text));
            return field;
        }

        /// <summary>검색 줄의 안내 글과 입력 글꼴을 지금 언어에 맞춥니다.</summary>
        public static void SetPlaceholder(InputField field, string text)
        {
            ApplyFont(field.textComponent);
            if (field.placeholder is Text hint)
            {
                ApplyFont(hint);
                hint.text = text;
            }
        }

        /// <summary>목록의 두 줄 행(위: 굵은 제목, 아래: 흐린 설명). 누르면 onClick. detail 이 비면 한 줄입니다.</summary>
        public static Button CreateTwoLineRow(Transform list, string title, string detail, Action onClick)
        {
            bool hasDetail = string.IsNullOrEmpty(detail) == false;
            Button row = CreateButton("Row", list, string.Empty, MobileTheme.BodySize, MobileTheme.Row, MobileTheme.RowPressed, MobileTheme.Ink, onClick);
            SetSize(row, hasDetail ? MobileTheme.RowHeight * 1.35f : MobileTheme.RowHeight);
            Text empty = row.GetComponentInChildren<Text>(true);
            if (empty != null)
            {
                empty.gameObject.SetActive(false);
            }

            float inset = MobileTheme.Padding * 0.75f;
            Text main = CreateText("Title", row.transform, title, MobileTheme.BodySize, MobileTheme.Ink);
            SetBold(main);
            main.horizontalOverflow = HorizontalWrapMode.Wrap;
            main.verticalOverflow = VerticalWrapMode.Truncate;
            RectTransform mainRect = main.rectTransform;
            mainRect.anchorMin = new Vector2(0f, hasDetail ? 0.45f : 0f);
            mainRect.anchorMax = new Vector2(1f, 1f);
            mainRect.offsetMin = new Vector2(inset, 0f);
            mainRect.offsetMax = new Vector2(-inset, 0f);
            main.raycastTarget = false;
            if (hasDetail)
            {
                Text sub = CreateText("Detail", row.transform, detail, MobileTheme.SmallSize, MobileTheme.InkMuted);
                sub.horizontalOverflow = HorizontalWrapMode.Wrap;
                sub.verticalOverflow = VerticalWrapMode.Truncate;
                RectTransform subRect = sub.rectTransform;
                subRect.anchorMin = new Vector2(0f, 0f);
                subRect.anchorMax = new Vector2(1f, 0.45f);
                subRect.offsetMin = new Vector2(inset, 0f);
                subRect.offsetMax = new Vector2(-inset, 0f);
                sub.raycastTarget = false;
            }

            return row;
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
            VerticalLayoutGroup layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            int padding = Mathf.RoundToInt(MobileTheme.Padding);
            layout.padding = new RectOffset(padding, padding, Mathf.RoundToInt(MobileTheme.Gap), padding);
            layout.spacing = MobileTheme.Gap;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            ContentSizeFitter fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;

            scroll.viewport = viewport;
            scroll.content = content;
            return content;
        }

        /// <summary>자식을 모두 지웁니다(목록 다시 만들기).</summary>
        public static void Clear(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Transform child = parent.GetChild(i);
                child.SetParent(null, false);
                UnityEngine.Object.Destroy(child.gameObject);
            }
        }

        #endregion

        #region Private Helpers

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
