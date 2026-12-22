using System;
using System.Collections.Generic;
using DG.Tweening;
using Nsc.Match;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Nsc.Shop
{
    public sealed class MovesetShopUI : MonoBehaviour
    {
        [SerializeField] MoveCatalog catalog;
        [SerializeField] Sprite shopkeeper;
        [SerializeField] Sprite cutPanel;
        [SerializeField] TMP_FontAsset displayFont;
        [SerializeField] TMP_FontAsset bodyFont;

        static readonly Color Ink = new Color32(20, 23, 28, 255);
        static readonly Color Cream = new Color32(247, 231, 201, 255);
        static readonly Color Red = new Color32(199, 65, 55, 255);
        static readonly Color Teal = new Color32(56, 119, 120, 255);
        static readonly Color Grey = new Color32(65, 68, 70, 255);

        readonly List<(Button button, UnityAction action)> listeners = new List<(Button, UnityAction)>();
        readonly List<Tween> tweens = new List<Tween>();
        RectTransform canvasRoot;
        RectTransform contentRoot;
        TextMeshProUGUI balanceText;
        TextMeshProUGUI speechText;
        Button buyButton;
        Button sellButton;
        Button[] slots = new Button[MoveProgress.SlotCount];
        MoveDefinition selected;
        MovePart part;
        int activeSlot;
        bool loadoutOpen;
        CanvasGroup windowGroup;

        void Awake()
        {
            BuildFrame();
            ShowShop();
        }

        public void Open()
        {
            gameObject.SetActive(true);
            Refresh();
            KillTweens();
            windowGroup.alpha = 0f;
            contentRoot.localScale = Vector3.one * 0.96f;
            tweens.Add(windowGroup.DOFade(1f, 0.22f).SetEase(Ease.OutCubic).SetUpdate(true));
            tweens.Add(contentRoot.DOScale(1f, 0.22f).SetEase(Ease.OutCubic).SetUpdate(true));
        }

        void OnEnable()
        {
            if (windowGroup != null) Open();
        }

        void KillTweens()
        {
            foreach (var tween in tweens) if (tween != null && tween.IsActive()) tween.Kill(false);
            tweens.Clear();
        }

        void OnDestroy()
        {
            KillTweens();
            foreach (var pair in listeners) if (pair.button != null) pair.button.onClick.RemoveListener(pair.action);
        }

        void BuildFrame()
        {
            var canvas = gameObject.GetComponent<Canvas>() ?? gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 200;
            var scaler = gameObject.GetComponent<CanvasScaler>() ?? gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            if (gameObject.GetComponent<GraphicRaycaster>() == null) gameObject.AddComponent<GraphicRaycaster>();
            canvasRoot = GetComponent<RectTransform>() ?? gameObject.AddComponent<RectTransform>();
            var backdrop = Panel(canvasRoot, "Backdrop", new Vector2(0, 0), new Vector2(1920, 1080), Ink, 0);
            backdrop.GetComponent<Graphic>().raycastTarget = true;
            windowGroup = backdrop.gameObject.AddComponent<CanvasGroup>();
            contentRoot = Panel(backdrop, "Window", Vector2.zero, new Vector2(1920, 1080), Ink, 0);
            Label(contentRoot, "MOVESET / SHOP", new Vector2(54, 35), new Vector2(620, 86), 60, Cream, true);
            Panel(contentRoot, "Top rule", new Vector2(54, 124), new Vector2(1812, 8), Red, 0);
            balanceText = Label(contentRoot, "", new Vector2(1410, 43), new Vector2(450, 72), 43, Cream, true, TextAlignmentOptions.Right);
            Button(contentRoot, "SHOP", new Vector2(48, 160), new Vector2(200, 62), Red, Cream, () => ShowShop());
            Button(contentRoot, "LOADOUT", new Vector2(258, 160), new Vector2(250, 62), Teal, Cream, () => ShowLoadout());
            Button(contentRoot, "QUIT", new Vector2(1650, 936), new Vector2(210, 72), Cream, Ink, () => gameObject.SetActive(false));
        }

        void ClearContent()
        {
            for (int i = contentRoot.childCount - 1; i >= 0; i--)
            {
                var child = contentRoot.GetChild(i);
                if (child.name == "Page") { child.gameObject.SetActive(false); Destroy(child.gameObject); }
            }
            listeners.RemoveAll(pair => pair.button == null);
        }

        void ShowShop()
        {
            loadoutOpen = false;
            ClearContent();
            var page = Empty(contentRoot, "Page", Vector2.zero, new Vector2(1920, 1080));
            Panel(page, "Portrait backing", new Vector2(54, 245), new Vector2(680, 665), Cream, 36);
            Panel(page, "Portrait accent", new Vector2(70, 260), new Vector2(646, 635), Teal, 24);
            if (shopkeeper != null)
            {
                var portrait = Empty(page, "Shopkeeper", new Vector2(107, 258), new Vector2(580, 610));
                var image = portrait.gameObject.AddComponent<Image>();
                image.sprite = shopkeeper;
                image.preserveAspect = true;
                image.raycastTarget = false;
            }
            Panel(page, "Speech edge", new Vector2(82, 765), new Vector2(654, 145), Ink, 14);
            Panel(page, "Speech", new Vector2(90, 773), new Vector2(638, 129), Cream, 10);
            speechText = Label(page, "Pick a move for your robot.", new Vector2(116, 793), new Vector2(590, 92), 28, Ink, false);
            Panel(page, "List backing", new Vector2(775, 245), new Vector2(1092, 665), Cream, 38);
            Panel(page, "List", new Vector2(785, 255), new Vector2(1072, 645), Ink, 30);
            Button(page, "LEG MOVES", new Vector2(813, 280), new Vector2(245, 68), Red, Cream, () => { part = MovePart.Leg; selected = null; ShowShop(); });
            Button(page, "ARM MOVES", new Vector2(1065, 280), new Vector2(245, 68), Teal, Cream, () => { part = MovePart.Arm; selected = null; ShowShop(); });
            var list = Empty(page, "Rows", new Vector2(810, 368), new Vector2(1018, 420));
            PopulateRows(list, false);
            buyButton = Button(page, "BUY", new Vector2(1295, 812), new Vector2(250, 72), Red, Cream, BuySelected);
            sellButton = Button(page, "SELL", new Vector2(1562, 812), new Vector2(250, 72), Cream, Ink, SellSelected);
            Refresh();
        }

        void ShowLoadout()
        {
            loadoutOpen = true;
            ClearContent();
            var page = Empty(contentRoot, "Page", Vector2.zero, new Vector2(1920, 1080));
            Panel(page, "Owned backing", new Vector2(54, 245), new Vector2(1020, 665), Cream, 38);
            Panel(page, "Owned list", new Vector2(64, 255), new Vector2(1000, 645), Ink, 30);
            Label(page, "OWNED MOVES", new Vector2(95, 280), new Vector2(800, 68), 48, Cream, true);
            var list = Empty(page, "Rows", new Vector2(95, 368), new Vector2(945, 420));
            PopulateRows(list, true);
            Panel(page, "Slots backing", new Vector2(1100, 245), new Vector2(767, 665), Teal, 38);
            Label(page, "EQUIPPED / 3 SLOTS", new Vector2(1130, 280), new Vector2(700, 67), 45, Cream, true);
            for (int i = 0; i < slots.Length; i++)
            {
                int slot = i;
                slots[i] = Button(page, "", new Vector2(1135, 370 + i * 155), new Vector2(690, 125), i == activeSlot ? Red : Ink, Cream,
                    () => { activeSlot = slot; ShowLoadout(); });
                var move = catalog != null ? catalog.Find(MoveProgress.EquippedId(i)) : null;
                slots[i].GetComponentInChildren<TextMeshProUGUI>().text = $"0{i + 1}   {(move == null ? "EMPTY" : move.DisplayName.ToUpperInvariant())}";
            }
            Button(page, "REMOVE SLOT", new Vector2(1135, 838), new Vector2(340, 62), Cream, Ink,
                () => { MoveProgress.ClearSlot(activeSlot); ShowLoadout(); });
            speechText = Label(page, "Select a slot, then pick an owned move.", new Vector2(92, 850), new Vector2(950, 55), 28, Cream, false);
            Refresh();
        }

        void PopulateRows(RectTransform parent, bool ownedOnly)
        {
            int row = 0;
            if (catalog == null) return;
            foreach (var move in catalog.Moves)
            {
                if (move == null || (ownedOnly ? !MoveProgress.Owns(move) : move.Part != part)) continue;
                var captured = move;
                var color = selected == move ? Red : Grey;
                var button = Button(parent, "", new Vector2(0, row * 79), new Vector2(parent.rect.width, 70), color, Cream,
                    () => {
                        selected = captured;
                        if (loadoutOpen) { MoveProgress.Equip(activeSlot, captured); ShowLoadout(); }
                        else ShowShop();
                    });
                if (ownedOnly)
                {
                    button.GetComponentInChildren<TextMeshProUGUI>().text = $"{move.DisplayName.ToUpperInvariant()}   /   {move.Part.ToString().ToUpperInvariant()}";
                }
                else
                {
                    button.GetComponentInChildren<TextMeshProUGUI>().text = move.DisplayName.ToUpperInvariant();
                    Label(button.transform, $"{move.Price:N0} C", new Vector2(parent.rect.width - 245, 2), new Vector2(215, 66), 41, Cream, true, TextAlignmentOptions.Right);
                }
                row++;
            }
            if (row == 0) Label(parent, ownedOnly ? "NO MOVES OWNED YET" : "NO MOVES IN THIS CATEGORY", new Vector2(0, 10), new Vector2(900, 70), 30, Cream, false);
        }

        void BuySelected()
        {
            if (selected == null) return;
            if (MoveProgress.Buy(selected)) speechText.text = $"{selected.DisplayName} is yours. Equip it in LOADOUT.";
            else speechText.text = MoveProgress.Owns(selected) ? "You already own that move." : "Not enough credits.";
            Refresh();
        }

        void SellSelected()
        {
            if (selected == null) return;
            if (MoveProgress.Sell(selected)) speechText.text = $"Sold {selected.DisplayName} for {selected.Price / 2:N0} C.";
            else speechText.text = "You do not own that move.";
            Refresh();
        }

        void Refresh()
        {
            if (balanceText != null) balanceText.text = $"CREDITS  {PlayerWallet.Balance:N0}";
            if (loadoutOpen) return;
            if (buyButton != null) buyButton.interactable = selected != null && !MoveProgress.Owns(selected) && PlayerWallet.Balance >= selected.Price;
            if (sellButton != null) sellButton.interactable = selected != null && MoveProgress.Owns(selected);
        }

        static RectTransform Empty(Transform parent, string name, Vector2 topLeft, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(topLeft.x, -topLeft.y);
            rect.sizeDelta = size;
            return rect;
        }

        RectTransform Panel(Transform parent, string name, Vector2 topLeft, Vector2 size, Color color, float cut)
        {
            var rect = Empty(parent, name, topLeft, size);
            var image = rect.gameObject.AddComponent<Image>();
            if (cut > 0 && cutPanel != null) { image.sprite = cutPanel; image.type = Image.Type.Sliced; }
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        TextMeshProUGUI Label(Transform parent, string value, Vector2 topLeft, Vector2 size, float fontSize, Color color, bool headline,
            TextAlignmentOptions alignment = TextAlignmentOptions.Left)
        {
            var rect = Empty(parent, "Label", topLeft, size);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.text = value;
            text.font = headline ? displayFont : bodyFont;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = alignment;
            text.verticalAlignment = VerticalAlignmentOptions.Middle;
            text.enableWordWrapping = false;
            // Oswald สูงเกินกล่องหัวข้อ ถ้าใช้ Ellipsis ข้อความจะหายทั้งบรรทัด
            text.overflowMode = headline ? TextOverflowModes.Overflow : TextOverflowModes.Ellipsis;
            text.raycastTarget = false;
            return text;
        }

        Button Button(Transform parent, string title, Vector2 topLeft, Vector2 size, Color fill, Color ink, UnityAction action)
        {
            var rect = Panel(parent, title, topLeft, size, fill, 12);
            rect.GetComponent<Image>().raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = rect.GetComponent<Image>();
            button.transition = Selectable.Transition.ColorTint;
            var colors = button.colors;
            colors.highlightedColor = new Color(1f, 0.85f, 0.65f);
            colors.disabledColor = new Color(0.45f, 0.45f, 0.45f);
            button.colors = colors;
            Label(rect, title, new Vector2(12, 2), size - new Vector2(24, 4), title.Length > 20 ? 31 : 36, ink, true);
            button.onClick.AddListener(action);
            listeners.Add((button, action));
            return button;
        }
    }
}
