using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Nsc.Lobby
{
    /// <summary>
    /// หน้าจองสีชุด (กด E ที่จุดเปลี่ยนสีหน้าห้องน้ำ): ซ้าย = เรนเจอร์ตัวอย่างหมุนโชว์ (ลากเมาส์หมุนได้),
    /// ขวา = ช่องสี 10 สี สีที่คนอื่นจองแล้วขึ้นชื่อผู้เล่นและกดไม่ได้ — server ตัดสินไม่ให้ซ้ำ (LobbyRanger.RequestColorRpc)
    /// เรนเจอร์ตัวอย่างเป็นโมเดลแยกวางไกลจากห้อง ถ่ายด้วยกล้องของตัวเองลง RenderTexture
    /// </summary>
    public class LobbyColorPicker : MonoBehaviour
    {
        private static readonly Color Panel = new Color(0.06f, 0.08f, 0.11f, 1f);
        private static readonly Color Cyan = new Color(0.31f, 0.85f, 1f);
        private static readonly Color Ink = new Color(0.05f, 0.07f, 0.1f);
        private static readonly Vector3 StagePos = new Vector3(0f, -1000f, 0f);

        public bool IsOpen { get; private set; }

        private GameObject previewModel;
        private RectTransform root;
        private CanvasGroup group;
        private Tween showTween;
        private readonly Image[] swatches = new Image[10], rings = new Image[10], locks = new Image[10];
        private readonly TextMeshProUGUI[] owners = new TextMeshProUGUI[10];
        private TextMeshProUGUI colorName, status;
        private readonly Image[] trims = new Image[10], trimRings = new Image[10];
        private int hovered = -1, hoveredTrim = -1;
        private float statusUntil;

        private Transform stage, mannequin;
        private Camera previewCam;
        private RenderTexture rt;
        private Ranger.RangerSuitColor suit;
        private float spin;
        private bool dragging;

        public void Init(GameObject model) => previewModel = model;

        public void Open()
        {
            if (IsOpen) return;
            if (root == null) Build();
            IsOpen = true;
            root.gameObject.SetActive(true);
            if (stage != null) stage.gameObject.SetActive(true);
            UiFocus.Push(this);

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
            hovered = hoveredTrim = -1;
            UiFocus.Pop(this);
            if (showTween != null && showTween.IsActive()) showTween.Kill(false);
            root.gameObject.SetActive(false);
            if (stage != null) stage.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!IsOpen) return;
            LobbyRanger me = LobbyRanger.Local;
            int mine = me != null ? me.PaletteIndex : 0;

            for (int i = 0; i < swatches.Length; i++)
            {
                LobbyRanger owner = LobbyRanger.ColorOwner(i);
                bool taken = owner != null && owner != me;
                rings[i].enabled = i == mine || i == hovered;
                rings[i].color = i == mine ? Color.white : new Color(1f, 1f, 1f, 0.45f);
                locks[i].enabled = taken;
                owners[i].text = owner == null ? "" : owner == me ? "YOU" : $"P{owner.Seat.Value + 1}";
                owners[i].color = taken ? Color.white : Ink;
            }

            int myTrim = me != null ? me.AccentIndex.Value : LobbyRanger.WhiteIndex;
            for (int i = 0; i < trims.Length; i++)
            {
                trimRings[i].enabled = i == myTrim || i == hoveredTrim;
                trimRings[i].color = i == myTrim ? Color.white : new Color(1f, 1f, 1f, 0.45f);
            }

            int show = hovered >= 0 && LobbyRanger.ColorOwner(hovered) is var o && (o == null || o == me) ? hovered : mine;
            int showTrim = hoveredTrim >= 0 ? hoveredTrim : myTrim;
            colorName.text = $"{LobbyRanger.PaletteNames[show]}<size=55%><color=#FFFFFF99> / {LobbyRanger.PaletteNames[showTrim]}</color></size>";
            colorName.color = LobbyRanger.PaletteColor(show);
            Color main = LobbyRanger.PaletteColor(show), trim = LobbyRanger.PaletteColor(showTrim);
            if (suit != null && (suit.suitColor != main || suit.accentColor != trim))
            {
                suit.suitColor = main;
                suit.accentColor = trim;
                suit.Apply();
            }
            if (Time.unscaledTime > statusUntil) status.text = "EACH COLOR BELONGS TO ONE RANGER";

            if (mannequin != null && !dragging) spin += 25f * Time.unscaledDeltaTime;
            if (mannequin != null) mannequin.localRotation = Quaternion.Euler(0f, 180f + spin, 0f);
        }

        private void Pick(int index)
        {
            LobbyRanger me = LobbyRanger.Local;
            if (me == null) return;
            LobbyRanger owner = LobbyRanger.ColorOwner(index);
            swatches[index].transform.DOKill(true);
            if (owner != null && owner != me)
            {
                status.text = $"<color=#FF6B5E>{LobbyRanger.PaletteNames[index]} IS TAKEN BY P{owner.Seat.Value + 1}</color>";
                statusUntil = Time.unscaledTime + 1.5f;
                swatches[index].transform.DOPunchPosition(new Vector3(8f, 0f, 0f), 0.25f, 12).SetUpdate(true);
                return;
            }
            me.RequestColorRpc(index);
            swatches[index].transform.DOPunchScale(Vector3.one * 0.06f, 0.25f).SetUpdate(true);
        }

        private void PickTrim(int index)
        {
            if (LobbyRanger.Local == null) return;
            LobbyRanger.Local.RequestAccentRpc(index);
            trims[index].transform.DOKill(true);
            trims[index].transform.DOPunchScale(Vector3.one * 0.1f, 0.25f).SetUpdate(true);
        }

        // ================================================================ สร้าง UI + เวทีเรนเจอร์ตัวอย่าง

        private void Build()
        {
            root = RoomCodeBadge.CreateCanvas("ColorPickerCanvas", 30, transform);
            var dim = RoomCodeBadge.Make<Image>("Dim", root, stretch: true);
            dim.color = new Color(0f, 0f, 0f, 0.45f);

            group = RoomCodeBadge.Make<CanvasGroup>("Panel", root);
            RoomCodeBadge.Place(group.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(1240f, 680f));   // ต่ำกว่าการ์ดโค้ดห้องมุมขวาบน
            RoomCodeBadge.Make<Image>("Bg", group.transform, stretch: true).color = Panel;
            var accent = RoomCodeBadge.Make<Image>("Accent", group.transform);
            accent.color = Cyan;
            RoomCodeBadge.Place(accent.transform, new Vector2(0f, 1f), Vector2.zero, new Vector2(1240f, 6f));

            // ---- ซ้าย: เรนเจอร์ตัวอย่าง
            var well = RoomCodeBadge.Make<Image>("PreviewWell", group.transform);
            well.color = new Color(1f, 1f, 1f, 0.04f);
            RoomCodeBadge.Place(well.transform, new Vector2(0f, 1f), new Vector2(36f, -36f), new Vector2(480f, 608f));
            var preview = RoomCodeBadge.Make<RawImage>("Preview", well.transform, stretch: true);
            preview.gameObject.AddComponent<PreviewDrag>().onDrag = (dx, held) => { spin -= dx * 0.4f; dragging = held; };
            colorName = Label(well.transform, "", 44f, new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(440f, 56f));
            colorName.alignment = TextAlignmentOptions.Center;
            colorName.characterSpacing = 10f;
            var dragHint = Label(well.transform, "DRAG TO ROTATE", 16f, new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(440f, 24f));
            dragHint.alignment = TextAlignmentOptions.Center;
            dragHint.color = new Color(1f, 1f, 1f, 0.4f);

            // ---- ขวา: ช่องสี
            var title = Label(group.transform, "SUIT COLOR", 52f, new Vector2(0f, 1f), new Vector2(560f, -40f), new Vector2(600f, 64f));
            title.characterSpacing = 8f;
            status = Label(group.transform, "", 20f, new Vector2(0f, 1f), new Vector2(562f, -106f), new Vector2(620f, 30f));
            status.color = new Color(1f, 1f, 1f, 0.6f);

            const float size = 100f, gap = 20f;
            for (int i = 0; i < swatches.Length; i++)
            {
                int index = i;
                var pos = new Vector2(562f + (i % 5) * (size + gap), -170f - (i / 5) * (size + gap + 26f));

                rings[i] = RoomCodeBadge.Make<Image>($"Ring{i}", group.transform);
                RoomCodeBadge.Place(rings[i].transform, new Vector2(0f, 1f), pos + new Vector2(-6f, 6f), new Vector2(size + 12f, size + 12f));
                rings[i].raycastTarget = false;

                swatches[i] = RoomCodeBadge.Make<Image>($"Swatch{i}", group.transform);
                swatches[i].color = LobbyRanger.PaletteColor(i);
                RoomCodeBadge.Place(swatches[i].transform, new Vector2(0f, 1f), pos, new Vector2(size, size));
                swatches[i].gameObject.AddComponent<Button>().onClick.AddListener(() => Pick(index));
                var hover = swatches[i].gameObject.AddComponent<PreviewDrag>();
                hover.onHover = on => { if (on) hovered = index; else if (hovered == index) hovered = -1; };

                locks[i] = RoomCodeBadge.Make<Image>("Taken", swatches[i].transform, stretch: true);
                locks[i].color = new Color(0f, 0f, 0f, 0.72f);
                locks[i].raycastTarget = false;
                owners[i] = Label(swatches[i].transform, "", 30f, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
                owners[i].alignment = TextAlignmentOptions.Center;

                var name = Label(group.transform, LobbyRanger.PaletteNames[i], 16f, new Vector2(0f, 1f), pos + new Vector2(0f, -size - 4f), new Vector2(size, 22f));
                name.alignment = TextAlignmentOptions.Center;
                name.color = new Color(1f, 1f, 1f, 0.55f);
            }

            // ---- สีรอง (ส่วนสีขาว) ซ้ำกับคนอื่นได้
            var trimTitle = Label(group.transform, "TRIM  <size=70%><alpha=#88>WHITE PARTS · CAN BE SHARED</size>", 24f,
                new Vector2(0f, 1f), new Vector2(562f, -462f), new Vector2(640f, 32f));
            trimTitle.characterSpacing = 4f;
            const float small = 52f, smallGap = 12f;
            for (int i = 0; i < trims.Length; i++)
            {
                int index = i;
                var pos = new Vector2(562f + i * (small + smallGap), -504f);
                trimRings[i] = RoomCodeBadge.Make<Image>($"TrimRing{i}", group.transform);
                RoomCodeBadge.Place(trimRings[i].transform, new Vector2(0f, 1f), pos + new Vector2(-4f, 4f), new Vector2(small + 8f, small + 8f));
                trimRings[i].raycastTarget = false;
                trims[i] = RoomCodeBadge.Make<Image>($"Trim{i}", group.transform);
                trims[i].color = LobbyRanger.PaletteColor(i);
                RoomCodeBadge.Place(trims[i].transform, new Vector2(0f, 1f), pos, new Vector2(small, small));
                trims[i].gameObject.AddComponent<Button>().onClick.AddListener(() => PickTrim(index));
                trims[i].gameObject.AddComponent<PreviewDrag>().onHover = on =>
                {
                    if (on) hoveredTrim = index; else if (hoveredTrim == index) hoveredTrim = -1;
                };
            }

            RoomCodeBadge.MakeButton(group.transform, "DONE", Cyan, Ink, new Vector2(1004f, -598f), new Vector2(200f, 50f), Close, out _);
            var keys = Label(group.transform, "[E] / ESC  CLOSE", 18f, new Vector2(0f, 1f), new Vector2(562f, -612f), new Vector2(400f, 26f));
            keys.color = new Color(1f, 1f, 1f, 0.45f);

            BuildStage(preview);
        }

        private void BuildStage(RawImage target)
        {
            if (previewModel == null) return;
            stage = new GameObject("ColorPreviewStage").transform;
            stage.SetParent(transform, false);
            stage.position = StagePos;

            mannequin = Instantiate(previewModel, stage).transform;
            mannequin.localPosition = Vector3.zero;
            foreach (Animator a in mannequin.GetComponentsInChildren<Animator>()) a.enabled = false;
            HangArms(mannequin.GetComponentInChildren<Animator>());
            suit = mannequin.gameObject.AddComponent<Ranger.RangerSuitColor>();

            // กรอบภาพตามขนาดโมเดลจริง
            Bounds b = new Bounds(mannequin.position, Vector3.zero);
            foreach (Renderer r in mannequin.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);

            rt = new RenderTexture(960, 1216, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            target.texture = rt;
            previewCam = new GameObject("PreviewCam").AddComponent<Camera>();
            previewCam.transform.SetParent(stage, false);
            previewCam.targetTexture = rt;
            previewCam.clearFlags = CameraClearFlags.SolidColor;
            previewCam.backgroundColor = new Color(0.10f, 0.14f, 0.20f, 1f);   // ทึบ: URP ไม่เก็บ alpha ของ RenderTexture ให้
            previewCam.fieldOfView = 30f;
            previewCam.nearClipPlane = 0.1f;
            previewCam.farClipPlane = 50f;
            float dist = b.extents.y * 1.45f / Mathf.Tan(previewCam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            Vector3 look = b.center + Vector3.down * b.extents.y * 0.08f;   // เผื่อที่ชื่อสีด้านล่าง
            previewCam.transform.position = look + new Vector3(0f, b.extents.y * 0.15f, -dist);
            previewCam.transform.LookAt(look);

            var key = new GameObject("KeyLight").AddComponent<Light>();
            key.transform.SetParent(stage, false);
            key.type = LightType.Point;
            key.range = dist * 3f;
            key.intensity = 6f;
            key.transform.position = look + new Vector3(dist * 0.4f, b.extents.y, -dist * 0.6f);
            stage.gameObject.SetActive(false);
        }

        /// <summary>โมเดลยืนท่า A แขนกาง — หมุนต้นแขนลงให้ห้อยข้างตัวแบบเดียวกับ RangerRagdoll</summary>
        private static void HangArms(Animator a)
        {
            if (a == null || !a.isHuman) return;
            Transform rootT = a.transform;
            Quaternion toRoot = Quaternion.Inverse(rootT.rotation);
            foreach (var (upper, lower) in new[] { (HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm), (HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm) })
            {
                Transform u = a.GetBoneTransform(upper), l = a.GetBoneTransform(lower);
                if (u == null || l == null) continue;
                Vector3 dir = toRoot * (l.position - u.position);
                Quaternion hang = Quaternion.FromToRotation(dir, new Vector3(Mathf.Sign(dir.x) * 0.4f, -1f, 0f));
                u.rotation = rootT.rotation * hang * toRoot * u.rotation;
            }
        }

        private static TextMeshProUGUI Label(Transform parent, string text, float size, Vector2 anchor, Vector2 pos, Vector2 box)
        {
            var label = RoomCodeBadge.Make<TextMeshProUGUI>("Label", parent);
            RoomCodeBadge.Place(label.transform, anchor, pos, box);
            if (RoomCodeBadge.HeadFont != null) label.font = RoomCodeBadge.HeadFont;
            label.text = text;
            label.fontSize = size;
            label.color = Color.white;
            label.raycastTarget = false;
            return label;
        }

        private void OnDestroy()
        {
            UiFocus.Pop(this);
            if (showTween != null && showTween.IsActive()) showTween.Kill(false);
            foreach (Image s in swatches) if (s != null) s.transform.DOKill();
            foreach (Image s in trims) if (s != null) s.transform.DOKill();
            if (rt != null) { rt.Release(); Destroy(rt); }
        }

        /// <summary>รับลากเมาส์ (หมุนเรนเจอร์) และชี้เมาส์ (ดูสีก่อนกด)</summary>
        private class PreviewDrag : MonoBehaviour, IDragHandler, IBeginDragHandler, IEndDragHandler, IPointerEnterHandler, IPointerExitHandler
        {
            public Action<float, bool> onDrag;
            public Action<bool> onHover;
            public void OnBeginDrag(PointerEventData e) => onDrag?.Invoke(0f, true);
            public void OnDrag(PointerEventData e) => onDrag?.Invoke(e.delta.x, true);
            public void OnEndDrag(PointerEventData e) => onDrag?.Invoke(0f, false);
            public void OnPointerEnter(PointerEventData e) => onHover?.Invoke(true);
            public void OnPointerExit(PointerEventData e) => onHover?.Invoke(false);
        }
    }
}
