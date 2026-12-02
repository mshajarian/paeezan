using System.Collections.Generic;
using DG.Tweening;
using Enums;
using Progression;
using ScriptableObjects.GameEvents;
using ScriptableObjects.Services;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UI
{
    [RequireComponent(typeof(TabPanel))]
    public sealed class ShopPanel : MonoBehaviour
    {
        [SerializeField] private IntEvent onTabSelected;
        [SerializeField] private NullEvent onButtonClick;
        [SerializeField] private TMP_FontAsset font;
        [SerializeField] private Sprite roundedPanel;
        [SerializeField] private Sprite coinIcon;

        private const float CardHeight = 142f;
        private const float CardGap = 14f;
        private static readonly Color32 Ink = new Color32(28, 69, 113, 255);
        private static readonly Color32 Muted = new Color32(56, 83, 111, 255);
        private static readonly Color32 Card = new Color32(234, 241, 249, 255);
        private static readonly Color32 IconWell = new Color32(213, 227, 242, 255);
        private static readonly Color32 Positive = new Color32(28, 100, 70, 255);
        private static readonly Color32 Negative = new Color32(164, 47, 42, 255);
        private static readonly Color32 NegativeSurface = new Color32(255, 227, 229, 255);
        private static readonly Color32 PositiveSurface = new Color32(222, 247, 232, 255);
        private static readonly Color32 Gold = new Color32(252, 227, 167, 255);

        private readonly List<Row> rows = new List<Row>();
        private readonly List<SectionGrid> grids = new List<SectionGrid>();
        private TabPanel tabPanel;
        private ShopCatalog catalog;
        private ProgressionService progression;
        private RectTransform frame;
        private CanvasGroup frameInput;
        private Canvas canvas;
        private TextMeshProUGUI wallet;
        private TextMeshProUGUI feedback;
        private Image feedbackSurface;
        private Button freeCoinButton;

        private void Awake()
        {
            tabPanel = GetComponent<TabPanel>();
            canvas = GetComponentInParent<Canvas>();
        }

        private void OnEnable()
        {
            if (onTabSelected)
                onTabSelected.OnEventRaised += HandleTabSelected;
        }

        private void OnDisable()
        {
            if (onTabSelected)
                onTabSelected.OnEventRaised -= HandleTabSelected;
            if (wallet)
                ResetPulse(wallet.rectTransform);
            if (feedbackSurface)
                ResetPulse(feedbackSurface.rectTransform);
            foreach (Row row in rows)
            {
                if (row.Detail)
                    ResetPulse(row.Detail.rectTransform);
            }
        }

        private void HandleTabSelected(int selectedTab)
        {
            bool selected = selectedTab == (int)TabType.Shop;
            if (selected && !frame)
                Build();
            if (!frame)
                return;

            frameInput.interactable = selected;
            frameInput.blocksRaycasts = selected;
            if (selected)
            {
                Refresh();
                ShowAvailability();
            }
        }

        private void Build()
        {
            progression = PlayerPrefsSaveService.Progression;
            catalog = ShopCatalog.Main;
            frame = CreateRect("ShopContent", transform);
            frameInput = frame.gameObject.AddComponent<CanvasGroup>();

            TextMeshProUGUI heading = CreateText("Heading", frame, "Shop", 65, Ink, TextAlignmentOptions.MidlineLeft);
            Place(heading.rectTransform, Vector2.up, Vector2.one, new Vector2(0, -82), new Vector2(-310, 0));

            RectTransform walletPanel = CreateRect("Wallet", frame);
            Place(walletPanel, Vector2.one, Vector2.one, new Vector2(-300, -76), Vector2.zero);
            AddPanel(walletPanel, Ink);
            RectTransform walletIcon = CreateRect("Coin", walletPanel);
            Place(walletIcon, Vector2.zero, Vector2.up, new Vector2(16, 8), new Vector2(74, -8));
            PlaceCoinIcon(walletIcon);
            wallet = CreateText("Balance", walletPanel, string.Empty, 41, Color.white, TextAlignmentOptions.MidlineLeft);
            Place(wallet.rectTransform, Vector2.zero, Vector2.one, new Vector2(88, 4), new Vector2(-12, -4));

            float feedbackTop = 90f;
            if (catalog.FreeCoinAvailable)
            {
                BuildFreeCoinButton();
                feedbackTop = 184f;
            }

            RectTransform notice = CreateRect("FeedbackBackground", frame);
            Place(notice, Vector2.up, Vector2.one, new Vector2(0, -feedbackTop - 60), new Vector2(0, -feedbackTop));
            feedbackSurface = AddPanel(notice, Card);
            feedback = CreateText("Feedback", frame, string.Empty, 34, Muted, TextAlignmentOptions.MidlineLeft);
            feedback.textWrappingMode = TextWrappingModes.Normal;
            Place(feedback.rectTransform, Vector2.up, Vector2.one,
                new Vector2(18, -feedbackTop - 58), new Vector2(-18, -feedbackTop - 2));
            SetFeedback(string.Empty, Muted);

            RectTransform content = BuildScrollView(feedbackTop + 66f);
            foreach (ShopSection section in catalog.Sections)
            {
                TextMeshProUGUI label = CreateText("SectionHeading", content, section.DisplayName, 40, Ink,
                    TextAlignmentOptions.MidlineLeft);
                label.gameObject.AddComponent<LayoutElement>().preferredHeight = 48;

                RectTransform gridRect = CreateRect("Items", content);
                LayoutElement gridHeight = gridRect.gameObject.AddComponent<LayoutElement>();
                GridLayoutGroup grid = gridRect.gameObject.AddComponent<GridLayoutGroup>();
                grid.spacing = new Vector2(CardGap, CardGap);
                grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                foreach (ShopItem item in section.Items)
                    BuildRow(gridRect, item);

                grids.Add(new SectionGrid(grid, gridHeight, gridRect.childCount));
            }

            OnRectTransformDimensionsChange();
        }

        private void BuildFreeCoinButton()
        {
            RectTransform rect = CreateRect("FreeCoinButton", frame);
            Place(rect, Vector2.up, Vector2.one, new Vector2(0, -174), new Vector2(0, -88));
            Image face = AddPanel(rect, Color.white, true);
            freeCoinButton = rect.gameObject.AddComponent<Button>();
            freeCoinButton.targetGraphic = face;
            ColorBlock colors = freeCoinButton.colors;
            colors.normalColor = Gold;
            colors.highlightedColor = new Color32(255, 239, 192, 255);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = new Color32(244, 202, 117, 255);
            colors.disabledColor = IconWell;
            freeCoinButton.colors = colors;
            freeCoinButton.onClick.AddListener(ClaimFreeCoin);

            RectTransform icon = CreateRect("Coin", rect);
            Place(icon, Vector2.zero, Vector2.up, new Vector2(16, 6), new Vector2(85, -6));
            PlaceCoinIcon(icon);
            var title = CreateText("Title", rect, "Free test coin", 38, Ink, TextAlignmentOptions.MidlineLeft);
            Place(title.rectTransform, Vector2.zero, Vector2.one, new Vector2(97, 8), new Vector2(-177, -8));
            var action = CreateText("Label", rect, "Claim +1", 33, Ink, TextAlignmentOptions.Center);
            Place(action.rectTransform, Vector2.right, Vector2.one, new Vector2(-164, 8), new Vector2(-12, -8));
        }

        private RectTransform BuildScrollView(float topInset)
        {
            RectTransform scrollRoot = CreateRect("ItemsScroll", frame);
            Place(scrollRoot, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0, -topInset));
            ScrollRect scroll = scrollRoot.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 32;

            RectTransform viewport = CreateRect("Viewport", scrollRoot);
            Fill(viewport, 0, 0);
            AddImage(viewport, Color.clear, true).canvasRenderer.cullTransparentMesh = false;
            viewport.gameObject.AddComponent<RectMask2D>();

            RectTransform content = CreateRect("Content", viewport);
            content.pivot = Vector2.up;
            Place(content, Vector2.up, Vector2.one, Vector2.zero, Vector2.zero);
            VerticalLayoutGroup layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = CardGap;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandHeight = false;
            ContentSizeFitter fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = viewport;
            scroll.content = content;
            EventTrigger drag = scrollRoot.gameObject.AddComponent<EventTrigger>();
            var endDrag = new EventTrigger.Entry { eventID = EventTriggerType.EndDrag };
            endDrag.callback.AddListener(data =>
            {
                if (data is PointerEventData pointer)
                {
                    Vector2 distance = pointer.position - pointer.pressPosition;
                    if (Mathf.Abs(distance.x) > Mathf.Abs(distance.y))
                    {
                        scroll.StopMovement();
                        tabPanel.OnEndDrag(pointer);
                    }
                }
            });
            drag.triggers.Add(endDrag);
            return content;
        }

        private void BuildRow(RectTransform grid, ShopItem item)
        {
            RectTransform card = CreateRect(item.Id, grid);
            AddPanel(card, Card);

            RectTransform iconWell = CreateRect("IconWell", card);
            var leftCenter = new Vector2(0, 0.5f);
            var rightCenter = new Vector2(1, 0.5f);
            Place(iconWell, leftCenter, leftCenter, new Vector2(14, -53), new Vector2(120, 53));
            AddPanel(iconWell, item.Category == ShopItemCategory.WorldTheme ? item.BackgroundTint : (Color)IconWell);
            RectTransform iconRect = CreateRect("Icon", iconWell);
            Fill(iconRect, 8, 8);
            Image icon = AddImage(iconRect, item.Tint);
            icon.sprite = item.Icon;
            icon.preserveAspect = true;

            TextMeshProUGUI name = CreateText("ItemName", card, item.DisplayName, 40, Ink,
                TextAlignmentOptions.MidlineLeft);
            Place(name.rectTransform, leftCenter, rightCenter, new Vector2(134, 1), new Vector2(-184, 48));
            TextMeshProUGUI detail = CreateText("ItemState", card, string.Empty, 31, Muted,
                TextAlignmentOptions.MidlineLeft);
            Place(detail.rectTransform, leftCenter, rightCenter, new Vector2(134, -47), new Vector2(-184, 0));

            RectTransform action = CreateRect("Action", card);
            Place(action, rightCenter, rightCenter, new Vector2(-171, -49), new Vector2(-14, 49));
            Image actionBackground = AddPanel(action, Color.white, true);
            Button button = action.gameObject.AddComponent<Button>();
            button.targetGraphic = actionBackground;
            var colors = button.colors;
            colors.normalColor = Ink;
            colors.highlightedColor = new Color32(0, 109, 163, 255);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = new Color32(20, 52, 88, 255);
            colors.disabledColor = IconWell;
            button.colors = colors;

            TextMeshProUGUI actionLabel = CreateText("Label", action, string.Empty, 32, Color.white,
                TextAlignmentOptions.Center);
            Fill(actionLabel.rectTransform, 6, 4);

            var row = new Row(item, detail, actionLabel, button);
            rows.Add(row);
            button.onClick.AddListener(() => SelectItem(row));
        }

        private void OnRectTransformDimensionsChange()
        {
            if (!frame)
                return;

            float width = ((RectTransform)transform).rect.width;
            if (width <= 0f)
                return;

            float scale = canvas ? Mathf.Max(0.01f, canvas.scaleFactor) : 1f;
            Rect safeArea = Screen.safeArea;
            float safeLeft = safeArea.width > 0f ? safeArea.xMin / scale : 0f;
            float safeRight = safeArea.width > 0f ? (Screen.width - safeArea.xMax) / scale : 0f;
            float safeTop = safeArea.height > 0f ? (Screen.height - safeArea.yMax) / scale : 0f;
            float remainingWidth = width - safeLeft - safeRight;
            float inset = Mathf.Max(24, (remainingWidth - 1312) / 2);
            Vector2 min = new Vector2(inset + safeLeft, 18);
            Vector2 max = new Vector2(-inset - safeRight, -24 - safeTop);
            if (frame.anchorMin != Vector2.zero || frame.anchorMax != Vector2.one ||
                frame.offsetMin != min || frame.offsetMax != max)
                Place(frame, Vector2.zero, Vector2.one, min, max);

            float contentWidth = Mathf.Max(1, remainingWidth - inset * 2);
            int columns = contentWidth >= 1080 ? 2 : 1;
            float cardWidth = (contentWidth - (columns - 1) * CardGap) / columns;
            foreach (SectionGrid section in grids)
            {
                int rowCount = Mathf.CeilToInt(section.ItemCount / (float)columns);
                section.Layout.constraintCount = columns;
                section.Layout.cellSize = new Vector2(cardWidth, CardHeight);
                section.Height.preferredHeight = rowCount * CardHeight + Mathf.Max(0, rowCount - 1) * CardGap;
            }
        }

        private void Refresh()
        {
            wallet.text = $"Coins   {progression.Coins:N0}";
            if (freeCoinButton)
                freeCoinButton.interactable = progression.CanSave && catalog.FreeCoinAvailable;
            string playerTheme = catalog.ResolveTheme(progression, ThemeCategory.Player).Id;
            string worldTheme = catalog.ResolveTheme(progression, ThemeCategory.World).Id;
            foreach (Row row in rows)
            {
                ShopItem item = row.Item;
                if (item.Category == ShopItemCategory.Powerup)
                {
                    row.Detail.text = item.ForSale
                        ? $"Owned {progression.GetPowerupQuantity(item.Id):N0}  ·  {item.PriceCoins:N0} coins"
                        : $"Owned {progression.GetPowerupQuantity(item.Id):N0}";
                    SetAction(row, item.ForSale ? $"Buy +{item.QuantityPerPurchase:N0}" : "Unavailable",
                        catalog.IsValid && progression.CanSave && item.ForSale);
                    continue;
                }

                ThemeCategory category = ToThemeCategory(item);
                bool owned = progression.OwnsTheme(category, item.Id);
                bool equipped = owned && (category == ThemeCategory.Player ? playerTheme : worldTheme) == item.Id;
                string price = item.ForSale ? $"{item.PriceCoins:N0} coins" : "Delisted";
                if (item.IsDefault)
                    price = "Free";
                row.Detail.text = owned ? $"Owned  ·  {price}" : price;
                if (equipped)
                    SetAction(row, "Equipped", false);
                else if (owned)
                    SetAction(row, "Equip", progression.CanSave);
                else
                    SetAction(row, item.ForSale ? "Buy" : "Unavailable", catalog.IsValid && progression.CanSave && item.ForSale);
            }
        }

        private void ShowAvailability()
        {
            if (!progression.CanSave)
                SetFeedback("Progression save unavailable. Changes are disabled.", Negative);
            else if (!catalog.IsValid)
                SetFeedback("Shop catalog unavailable. Classic themes are still available.", Negative);
            else
                SetFeedback(string.Empty, Muted);
        }

        private void SelectItem(Row row)
        {
            if (onButtonClick)
                onButtonClick.Raise();

            ShopItem item = row.Item;
            bool equip = item.Category != ShopItemCategory.Powerup &&
                progression.OwnsTheme(ToThemeCategory(item), item.Id);
            ProgressionResult result = equip ? catalog.Equip(progression, item.Id) : catalog.Purchase(progression, item.Id);
            Refresh();
            if (result == ProgressionResult.Success)
            {
                SetFeedback(equip ? $"Equipped {item.DisplayName}." : $"Purchased {item.DisplayName}.", Positive, true);
                if (!equip)
                    Pulse(wallet.rectTransform);
                return;
            }

            string message = result switch
            {
                ProgressionResult.InsufficientFunds => $"Not enough coins. Need {item.PriceCoins - progression.Coins:N0} more.",
                ProgressionResult.AlreadyOwned => $"You already own {item.DisplayName}.",
                ProgressionResult.NotOwned => "Buy this theme before equipping it.",
                ProgressionResult.SaveUnavailable => progression.CanSave
                    ? "Could not save your change. Try again."
                    : "Progression save unavailable. Changes are disabled.",
                ProgressionResult.CatalogUnavailable => "Shop catalog unavailable. Try again later.",
                ProgressionResult.QuantityLimit => "Your inventory is full for this item.",
                _ => "This item is currently unavailable."
            };
            SetFeedback(message, Negative, true);
            Pulse(row.Detail.rectTransform);
        }

        private void ClaimFreeCoin()
        {
            if (onButtonClick)
                onButtonClick.Raise();

            ProgressionResult result = catalog.ClaimFreeCoin(progression);
            Refresh();
            if (result == ProgressionResult.Success)
            {
                SetFeedback("Added 1 free test coin.", Positive, true);
                Pulse(wallet.rectTransform);
                return;
            }

            string message = result == ProgressionResult.BalanceLimit
                ? "Your wallet is full." : "Could not add the test coin.";
            SetFeedback(message, Negative, true);
        }

        private void SetFeedback(string message, Color color, bool animate = false)
        {
            bool visible = !string.IsNullOrEmpty(message);
            feedbackSurface.gameObject.SetActive(visible);
            feedback.gameObject.SetActive(visible);
            feedback.text = message;
            feedback.color = color;
            feedbackSurface.color = color == (Color)Negative ? NegativeSurface
                : color == (Color)Positive ? PositiveSurface : Card;
            if (animate && visible)
                Pulse(feedbackSurface.rectTransform);
        }

        private static void Pulse(RectTransform target)
        {
            ResetPulse(target);
            target.DOPunchScale(new Vector3(0.025f, 0.09f, 0f), 0.24f, 6, 0.55f).SetUpdate(true);
        }

        private static void ResetPulse(RectTransform target)
        {
            target.DOKill();
            target.localScale = Vector3.one;
        }

        private static void SetAction(Row row, string label, bool interactable)
        {
            row.Button.interactable = interactable;
            row.Action.text = label;
            row.Action.color = interactable ? Color.white : (Color)Ink;
        }

        private static ThemeCategory ToThemeCategory(ShopItem item)
        {
            return item.Category == ShopItemCategory.PlayerTheme ? ThemeCategory.Player : ThemeCategory.World;
        }

        private static RectTransform CreateRect(string name, Transform parent)
        {
            var child = new GameObject(name, typeof(RectTransform));
            child.layer = parent.gameObject.layer;
            var rect = (RectTransform)child.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private TextMeshProUGUI CreateText(string name, Transform parent, string value, float size, Color color,
            TextAlignmentOptions alignment)
        {
            var text = CreateRect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
            if (font)
                text.font = font;
            text.text = value;
            text.color = color;
            text.fontSize = size;
            text.enableAutoSizing = true;
            text.fontSizeMax = size;
            text.fontSizeMin = Mathf.Min(23, size);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.alignment = alignment;
            text.richText = false;
            text.raycastTarget = false;
            return text;
        }

        private static Image AddImage(RectTransform rect, Color color, bool raycast = false)
        {
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = raycast;
            return image;
        }

        private Image AddPanel(RectTransform rect, Color color, bool raycast = false)
        {
            Image image = AddImage(rect, color, raycast);
            image.sprite = roundedPanel;
            if (roundedPanel && roundedPanel.border.sqrMagnitude > 0f)
                image.type = Image.Type.Sliced;
            return image;
        }

        private void PlaceCoinIcon(RectTransform rect)
        {
            Image image = AddImage(rect, Color.white);
            image.sprite = coinIcon;
            image.enabled = coinIcon;
            image.preserveAspect = true;
        }

        private static void Fill(RectTransform rect, float horizontal, float vertical)
        {
            var padding = new Vector2(horizontal, vertical);
            Place(rect, Vector2.zero, Vector2.one, padding, -padding);
        }

        private static void Place(RectTransform rect, Vector2 minAnchor, Vector2 maxAnchor, Vector2 min, Vector2 max)
        {
            rect.anchorMin = minAnchor;
            rect.anchorMax = maxAnchor;
            rect.offsetMin = min;
            rect.offsetMax = max;
        }

        private sealed class Row
        {
            public readonly ShopItem Item;
            public readonly TextMeshProUGUI Detail;
            public readonly TextMeshProUGUI Action;
            public readonly Button Button;

            public Row(ShopItem item, TextMeshProUGUI detail, TextMeshProUGUI action, Button button)
            {
                Item = item;
                Detail = detail;
                Action = action;
                Button = button;
            }
        }

        private sealed class SectionGrid
        {
            public readonly GridLayoutGroup Layout;
            public readonly LayoutElement Height;
            public readonly int ItemCount;

            public SectionGrid(GridLayoutGroup layout, LayoutElement height, int itemCount)
            {
                Layout = layout;
                Height = height;
                ItemCount = itemCount;
            }
        }
    }
}
