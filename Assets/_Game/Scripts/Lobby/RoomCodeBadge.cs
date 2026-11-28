using DG.Tweening;
using Nsc.Match;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Nsc.Lobby
{
    /// <summary>
    /// การ์ดโค้ดห้องมุมขวาบน: คัดลอก / ย่อเป็นแถบเล็ก (Tab หรือปุ่ม —) / ออกห้อง (กดสองครั้งยืนยัน)
    /// สร้าง UI ด้วยโค้ดทั้งหมด วางคอมโพเนนต์นี้ไว้ในฉากได้เลยไม่ต้องมี prefab
    /// </summary>
    public class RoomCodeBadge : MonoBehaviour
    {
        private const string CollapsedKey = "Lobby_RoomCodeCollapsed";
        private const float ArmSeconds = 3f;

        private static readonly Color Panel = new Color(0.06f, 0.08f, 0.11f, 0.9f);
        private static readonly Color Cyan = new Color(0.31f, 0.85f, 1f);
        private static readonly Color Red = new Color(0.85f, 0.26f, 0.23f);
        private static readonly Color Ink = new Color(0.05f, 0.07f, 0.1f);

        private static TMP_FontAsset headFont;
        public static TMP_FontAsset HeadFont
        {
            get
            {
                if (headFont == null)
                    foreach (TMP_FontAsset f in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
                        if (f.name.StartsWith("Oswald")) { headFont = f; break; }
                return headFont;
            }
        }

        private CanvasGroup card, pill;
        private TextMeshProUGUI codeLabel, pillLabel, copyLabel, leaveLabel;
        private string shownCode;
        private bool collapsed;
        private float copiedUntil, leaveArmedUntil;
        private Tween showTween, punchTween;

        private void Awake()
        {
            RectTransform root = CreateCanvas("RoomCodeCanvas", 20, transform);

            card = Make<CanvasGroup>("Card", root);
            Place(card.transform, new Vector2(1f, 1f), new Vector2(-24f, -24f), new Vector2(440f, 168f));
            Make<Image>("Bg", card.transform, stretch: true).color = Panel;
            Image strip = Make<Image>("Accent", card.transform);
            strip.color = Cyan;
            Place(strip.transform, new Vector2(0f, 1f), Vector2.zero, new Vector2(6f, 168f));

            Text("Title", card.transform, "ROOM CODE", 20f, Cyan, new Vector2(28f, -14f), new Vector2(300f, 28f)).characterSpacing = 8f;
            codeLabel = Text("Code", card.transform, "", 60f, Color.white, new Vector2(26f, -38f), new Vector2(340f, 70f));
            codeLabel.characterSpacing = 14f;

            Button min = MakeButton(card.transform, "—", new Color(1f, 1f, 1f, 0.08f), Color.white,
                new Vector2(384f, -10f), new Vector2(44f, 40f), () => SetCollapsed(true), out _);
            min.name = "Minimize";
            MakeButton(card.transform, "COPY", Cyan, Ink, new Vector2(28f, -112f), new Vector2(180f, 42f), Copy, out copyLabel);
            MakeButton(card.transform, "LEAVE", Red, Color.white, new Vector2(224f, -112f), new Vector2(188f, 42f), Leave, out leaveLabel);

            pill = Make<CanvasGroup>("Pill", root);
            Place(pill.transform, new Vector2(1f, 1f), new Vector2(-24f, -24f), new Vector2(260f, 52f));
            MakeButton(pill.transform, "", Panel, Color.white, Vector2.zero, new Vector2(260f, 52f), () => SetCollapsed(false), out pillLabel);

            collapsed = PlayerPrefs.GetInt(CollapsedKey, 0) == 1;
            card.gameObject.SetActive(!collapsed);
            pill.gameObject.SetActive(collapsed);
        }

        private void Start()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void Update()
        {
            string code = SessionService.Instance != null ? SessionService.Instance.JoinCode : string.Empty;
            if (code != shownCode)
            {
                shownCode = code;
                codeLabel.text = code;
                pillLabel.text = $"<color=#4FD8FF>ROOM</color>  {code}";
            }
            bool hasCode = !string.IsNullOrEmpty(code);
            if (card.transform.parent.gameObject.activeSelf != hasCode) card.transform.parent.gameObject.SetActive(hasCode);

            if (Input.GetKeyDown(KeyCode.Tab)) SetCollapsed(!collapsed);

            float t = Time.unscaledTime;
            copyLabel.text = t < copiedUntil ? "COPIED!" : "COPY";
            leaveLabel.text = t < leaveArmedUntil ? "SURE? CLICK AGAIN" : "LEAVE";
        }

        private void SetCollapsed(bool value)
        {
            collapsed = value;
            PlayerPrefs.SetInt(CollapsedKey, value ? 1 : 0);
            PlayerPrefs.Save();

            CanvasGroup show = value ? pill : card;
            (value ? card : pill).gameObject.SetActive(false);
            show.gameObject.SetActive(true);

            if (showTween != null && showTween.IsActive()) showTween.Kill(false);
            show.alpha = 0f;
            show.transform.localScale = Vector3.one * 0.96f;
            showTween = DOTween.Sequence().SetUpdate(true)
                .Join(show.DOFade(1f, 0.22f).SetEase(Ease.OutCubic))
                .Join(show.transform.DOScale(Vector3.one, 0.22f).SetEase(Ease.OutCubic));
        }

        private void Copy()
        {
            if (string.IsNullOrEmpty(shownCode)) return;
            GUIUtility.systemCopyBuffer = shownCode;
            copiedUntil = Time.unscaledTime + 1.2f;
            if (punchTween != null && punchTween.IsActive()) punchTween.Kill(true);
            punchTween = copyLabel.transform.parent.DOPunchScale(Vector3.one * 0.06f, 0.25f).SetUpdate(true);
        }

        private void Leave()
        {
            // Host ออก = ห้องปิดทุกคน จึงต้องกดยืนยันซ้ำ (ตามข้อกำหนดของ SessionService.LeaveAsync)
            if (Time.unscaledTime > leaveArmedUntil)
            {
                leaveArmedUntil = Time.unscaledTime + ArmSeconds;
                return;
            }
            leaveArmedUntil = 0f;
            if (SessionService.Instance != null) _ = SessionService.Instance.LeaveAsync();
        }

        private void OnDestroy()
        {
            if (showTween != null && showTween.IsActive()) showTween.Kill(false);
            if (punchTween != null && punchTween.IsActive()) punchTween.Kill(false);
        }

        // ================================================================ ตัวช่วยสร้าง UI (LobbyDirector ใช้ด้วย)

        public static RectTransform CreateCanvas(string name, int order, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            return (RectTransform)go.transform;
        }

        public static T Make<T>(string name, Transform parent, bool stretch = false) where T : Component
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            if (stretch)
            {
                var rt = (RectTransform)go.transform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = rt.offsetMax = Vector2.zero;
            }
            return go.AddComponent<T>();
        }

        /// <summary>anchor = pivot = จุดยึด, pos นับจากจุดนั้น</summary>
        public static void Place(Transform t, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var rt = (RectTransform)t;
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private static TextMeshProUGUI Text(string name, Transform parent, string text, float size, Color color, Vector2 pos, Vector2 box)
        {
            var label = Make<TextMeshProUGUI>(name, parent);
            Place(label.transform, new Vector2(0f, 1f), pos, box);
            if (HeadFont != null) label.font = HeadFont;
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = TextAlignmentOptions.Left;
            label.raycastTarget = false;
            return label;
        }

        public static Button MakeButton(Transform parent, string text, Color bg, Color fg, Vector2 pos, Vector2 size,
            UnityAction onClick, out TextMeshProUGUI label)
        {
            var image = Make<Image>(text + "Button", parent);
            image.color = bg;
            Place(image.transform, new Vector2(0f, 1f), pos, size);
            var button = image.gameObject.AddComponent<Button>();
            button.onClick.AddListener(onClick); // ถูกทำลายพร้อม GameObject ไม่ต้อง RemoveListener

            label = Make<TextMeshProUGUI>("Label", image.transform, stretch: true);
            if (HeadFont != null) label.font = HeadFont;
            label.text = text;
            label.fontSize = 24f;
            label.color = fg;
            label.characterSpacing = 4f;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            return button;
        }
    }
}
