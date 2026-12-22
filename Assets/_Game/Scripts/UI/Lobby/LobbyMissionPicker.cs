using System.Collections.Generic;
using DG.Tweening;
using Nsc.Robots;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Nsc.Lobby
{
    /// <summary>
    /// หน้าเลือกภารกิจ (กด E ที่โฮโลแกรมลูกโลกกลางห้อง): การ์ดแมพเรียงแนวนอน เลื่อนดูได้ถ้ามีหลายแมพ
    /// Host คลิกการ์ด = เลือก (ทุกเครื่องเห็นผ่าน LobbyDirector.SelectedMission) แล้วกด LAUNCH
    /// ด้านล่างแสดงลูกเรือว่าใครเลือกชิ้นไหนแล้ว — ยังมีคนไม่เลือกชิ้น = ออกภารกิจไม่ได้
    /// แมพมาจากรายการ Missions ใน LobbyDirector (เพิ่มแมพใหม่ใน Inspector)
    /// </summary>
    public class LobbyMissionPicker : MonoBehaviour
    {
        private static readonly Color Panel = new Color(0.06f, 0.08f, 0.11f, 1f);   // ทึบ: โปรเจกต์ Linear ทำให้ alpha 0.95 ดูโปร่งกว่าที่คิด
        private static readonly Color Cyan = new Color(0.31f, 0.85f, 1f);
        private static readonly Color Ink = new Color(0.05f, 0.07f, 0.1f);
        private const float CardW = 400f, CardH = 400f, CardGap = 28f;
        private const int MinCards = 3;   // ช่องว่างเติมเป็น COMING SOON ให้รู้ว่าจะมีแมพเพิ่ม

        public bool IsOpen { get; private set; }

        private LobbyDirector director;
        private RectTransform root;
        private CanvasGroup group;
        private Tween showTween;
        private readonly List<(int index, Image frame, CanvasGroup body, TextMeshProUGUI badge)> cards =
            new List<(int, Image, CanvasGroup, TextMeshProUGUI)>();
        private TextMeshProUGUI crew, status, launchLabel;
        private Button launch;

        public void Init(LobbyDirector owner) => director = owner;

        public void Open()
        {
            if (IsOpen) return;
            if (root == null) Build();
            IsOpen = true;
            root.gameObject.SetActive(true);
            UiFocus.Push(this);
            if (LobbyRanger.Local != null) LobbyRanger.Local.ViewingMissions = true;

            if (showTween != null && showTween.IsActive()) showTween.Kill(false);
            group.alpha = 0f;
            group.transform.localScale = Vector3.one * 0.96f;
            showTween = DOTween.Sequence().SetUpdate(true)
                .Join(group.DOFade(1f, 0.22f).SetEase(Ease.OutCubic))
                .Join(group.transform.DOScale(Vector3.one, 0.22f).SetEase(Ease.OutCubic));
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            UiFocus.Pop(this);
            if (LobbyRanger.Local != null) LobbyRanger.Local.ViewingMissions = false;   // ลูกโลกจมกลับลงโต๊ะ
            if (showTween != null && showTween.IsActive()) showTween.Kill(false);
            root.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!IsOpen || director == null) return;
            bool host = director.IsServer;
            int selected = director.SelectedMission.Value;

            foreach (var c in cards)
            {
                bool available = director.MissionAvailable(c.index), isSel = c.index == selected;
                c.frame.color = isSel ? Cyan : new Color(1f, 1f, 1f, 0.08f);
                c.body.alpha = available ? 1f : 0.4f;
                c.badge.text = isSel ? "SELECTED" : available ? (host ? "CLICK TO SELECT" : "") : "LOCKED";
                c.badge.color = isSel ? Cyan : new Color(1f, 1f, 1f, 0.5f);
            }

            // ลูกเรือ: P1 LEFT ARM · P2 — ...
            var sb = new System.Text.StringBuilder("CREW   ");
            foreach (LobbyRanger p in LobbyRanger.All)
            {
                bool ok = LimbSlots.IsValid(p.Limb.Value);
                string hex = ColorUtility.ToHtmlStringRGB(LobbyRanger.PaletteColor(p.PaletteIndex));
                sb.Append($"<color=#{hex}>P{p.Seat.Value + 1}</color> ")
                  .Append(ok ? LobbyRanger.LimbName(p.Limb.Value) : "<color=#FF6B5E>NO PART</color>")
                  .Append("     ");
            }
            crew.text = sb.ToString();

            bool ready = director.CanLaunch(out string reason);
            status.text = ready ? $"<color=#7CFFB2>{reason}</color>" : $"<color=#FF6B5E>{reason}</color>";
            launch.gameObject.SetActive(host);
            launch.interactable = ready;
            launchLabel.text = ready ? "LAUNCH" : "NOT READY";
            if (!host) status.text += "     <color=#FFFFFF88>ONLY THE HOST CAN LAUNCH</color>";
        }

        // ================================================================ สร้าง UI

        private void Build()
        {
            root = RoomCodeBadge.CreateCanvas("MissionPickerCanvas", 30, transform);
            RoomCodeBadge.Make<Image>("Dim", root, stretch: true).color = new Color(0f, 0f, 0f, 0.45f);

            group = RoomCodeBadge.Make<CanvasGroup>("Panel", root);
            RoomCodeBadge.Place(group.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -30f), new Vector2(1400f, 720f));   // ต่ำกว่าการ์ดโค้ดห้องมุมขวาบน
            RoomCodeBadge.Make<Image>("Bg", group.transform, stretch: true).color = Panel;
            var accent = RoomCodeBadge.Make<Image>("Accent", group.transform);
            accent.color = Cyan;
            RoomCodeBadge.Place(accent.transform, new Vector2(0f, 1f), Vector2.zero, new Vector2(1400f, 6f));

            var title = Label(group.transform, "MISSIONS", 52f, new Vector2(48f, -36f), new Vector2(700f, 64f));
            title.characterSpacing = 8f;
            var sub = Label(group.transform, "CHOOSE WHERE YOUR ROBOT DEPLOYS", 20f, new Vector2(50f, -100f), new Vector2(700f, 28f));
            sub.color = new Color(1f, 1f, 1f, 0.55f);

            // ---- การ์ดแมพ (เลื่อนแนวนอนได้เมื่อเกิน 3 ใบ)
            var view = RoomCodeBadge.Make<RectMask2D>("Cards", group.transform);
            RoomCodeBadge.Place(view.transform, new Vector2(0f, 1f), new Vector2(48f, -150f), new Vector2(1304f, CardH + 20f));
            view.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0f); // รับลากเลื่อน
            var content = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
            content.SetParent(view.transform, false);
            content.anchorMin = content.anchorMax = content.pivot = new Vector2(0f, 1f);

            var shown = new List<int>();
            for (int i = 0; i < director.Missions.Count; i++)
                if (director.MissionShown(i)) shown.Add(i);
            int slots = Mathf.Max(MinCards, shown.Count);
            for (int s = 0; s < slots; s++)
            {
                var pos = new Vector2(s * (CardW + CardGap), -10f);
                if (s < shown.Count) BuildCard(content, shown[s], pos);
                else BuildComingSoon(content, pos);
            }
            content.sizeDelta = new Vector2(slots * (CardW + CardGap) - CardGap, CardH + 20f);
            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.horizontal = true;
            scroll.vertical = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;

            // ---- ลูกเรือ + สถานะ + ปุ่ม
            crew = Label(group.transform, "", 22f, new Vector2(50f, -592f), new Vector2(1000f, 32f));
            crew.richText = true;
            status = Label(group.transform, "", 22f, new Vector2(50f, -632f), new Vector2(1000f, 32f));
            launch = RoomCodeBadge.MakeButton(group.transform, "LAUNCH", Cyan, Ink, new Vector2(1112f, -600f), new Vector2(240f, 64f),
                () => { if (director != null) director.HostLaunch(); }, out launchLabel);
            launchLabel.fontSize = 30f;
            var keys = Label(group.transform, "[E] / ESC  CLOSE", 18f, new Vector2(1112f, -676f), new Vector2(240f, 24f));
            keys.alignment = TextAlignmentOptions.Center;
            keys.color = new Color(1f, 1f, 1f, 0.45f);
        }

        private void BuildCard(Transform parent, int index, Vector2 pos)
        {
            LobbyDirector.Mission m = director.Missions[index];

            var frame = RoomCodeBadge.Make<Image>($"Card{index}", parent);
            RoomCodeBadge.Place(frame.transform, new Vector2(0f, 1f), pos, new Vector2(CardW, CardH));
            frame.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                if (director == null || !director.IsServer) return;
                director.HostSelectMission(index);
                frame.transform.DOKill(true);
                frame.transform.DOPunchScale(Vector3.one * 0.03f, 0.25f).SetUpdate(true);
            });

            var body = RoomCodeBadge.Make<CanvasGroup>("Body", frame.transform);
            var bodyRt = (RectTransform)body.transform;
            bodyRt.anchorMin = Vector2.zero;
            bodyRt.anchorMax = Vector2.one;
            bodyRt.offsetMin = new Vector2(4f, 4f);
            bodyRt.offsetMax = new Vector2(-4f, -4f);
            body.blocksRaycasts = false;
            RoomCodeBadge.Make<Image>("Bg", body.transform, stretch: true).color = new Color(0.09f, 0.12f, 0.17f, 1f);

            // ภาพแมพ (ไม่มีภาพ = ตัวอักษรตัวแรกจางๆ)
            var art = RoomCodeBadge.Make<Image>("Preview", body.transform);
            RoomCodeBadge.Place(art.transform, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(CardW - 8f, 210f));
            art.sprite = m.preview;
            art.color = m.preview != null ? Color.white : new Color(Cyan.r, Cyan.g, Cyan.b, 0.10f);
            art.preserveAspect = false;
            if (m.preview == null)
            {
                var glyph = Label(art.transform, string.IsNullOrEmpty(m.title) ? "?" : m.title.Substring(0, 1), 150f, Vector2.zero, new Vector2(CardW - 8f, 210f));
                RoomCodeBadge.Place(glyph.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(CardW - 8f, 210f));
                glyph.alignment = TextAlignmentOptions.Center;
                glyph.color = new Color(1f, 1f, 1f, 0.12f);
            }

            var tag = Label(body.transform, m.pvp ? "PVP  ·  TEAMS" : "CO-OP  ·  4 RANGERS", 16f, new Vector2(20f, -222f), new Vector2(360f, 22f));
            tag.color = Cyan;
            tag.characterSpacing = 4f;
            var name = Label(body.transform, m.title, 34f, new Vector2(18f, -246f), new Vector2(370f, 44f));
            name.characterSpacing = 4f;
            var desc = Label(body.transform, m.description, 18f, new Vector2(20f, -294f), new Vector2(356f, 70f));
            desc.color = new Color(1f, 1f, 1f, 0.65f);
            desc.textWrappingMode = TextWrappingModes.Normal;
            var badge = Label(body.transform, "", 16f, new Vector2(20f, -366f), new Vector2(360f, 22f));
            badge.characterSpacing = 4f;

            cards.Add((index, frame, body, badge));
        }

        private static void BuildComingSoon(Transform parent, Vector2 pos)
        {
            var frame = RoomCodeBadge.Make<Image>("ComingSoon", parent);
            RoomCodeBadge.Place(frame.transform, new Vector2(0f, 1f), pos, new Vector2(CardW, CardH));
            frame.color = new Color(0.09f, 0.11f, 0.15f, 1f);
            var label = Label(frame.transform, "COMING SOON", 28f, Vector2.zero, new Vector2(CardW, CardH));
            RoomCodeBadge.Place(label.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(CardW, 60f));
            label.alignment = TextAlignmentOptions.Center;
            label.characterSpacing = 8f;
            label.color = new Color(1f, 1f, 1f, 0.25f);
        }

        private static TextMeshProUGUI Label(Transform parent, string text, float size, Vector2 pos, Vector2 box)
        {
            var label = RoomCodeBadge.Make<TextMeshProUGUI>("Label", parent);
            RoomCodeBadge.Place(label.transform, new Vector2(0f, 1f), pos, box);
            if (RoomCodeBadge.HeadFont != null) label.font = RoomCodeBadge.HeadFont;
            label.text = text;
            label.fontSize = size;
            label.color = Color.white;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            return label;
        }

        private void OnDestroy()
        {
            UiFocus.Pop(this);
            if (showTween != null && showTween.IsActive()) showTween.Kill(false);
            foreach (var c in cards) if (c.frame != null) c.frame.transform.DOKill();
        }
    }
}
