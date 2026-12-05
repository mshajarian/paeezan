using DG.Tweening;
using Progression;
using ScriptableObjects.GameEvents;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UI
{
    [RequireComponent(typeof(RectTransform))]
    public sealed class RunPowerupHud : MonoBehaviour
    {
        [SerializeField] private PowerupRequestEvent powerupRequested;
        [SerializeField] private RunPowerupStateEvent powerupStateChanged;
        [SerializeField] private NullEvent onButtonClick;
        [SerializeField] private Sprite roundedPanel;
        [SerializeField] private Sprite shieldIcon;
        [SerializeField] private Sprite doubleScoreIcon;

        private static readonly Color Ink = new Color32(24, 53, 81, 255);
        private static readonly Color Ready = new Color32(32, 90, 142, 255);
        private static readonly Color Armed = new Color32(21, 107, 108, 255);
        private static readonly Color Unavailable = new Color32(215, 225, 233, 255);
        private static readonly Color Warning = new Color32(146, 34, 57, 255);
        private static readonly Color GuardNotice = new Color32(212, 247, 241, 255);
        private static readonly Color ErrorNotice = new Color32(255, 229, 234, 255);
        private static readonly Color ShieldNotice = new Color32(138, 241, 255, 255);
        private static readonly Color DoubleScoreNotice = new Color32(255, 215, 112, 255);

        private RectTransform controls;
        private RectTransform parentRect;
        private Canvas canvas;
        private ButtonView shield;
        private ButtonView doubleScore;
        private TextMeshProUGUI statusLabel;
        private UnityEngine.UI.Image statusBackground;
        private RunPowerupState previousState;
        private string activationMessage;
        private float activationMessageExpiresAt;
        private Color activationMessageColor;
        private bool activationMessageIsError;
        private Rect lastSafeArea;
        private Vector2 lastScreenSize;
        private float lastCanvasScale;
        private float lastParentWidth;

        private void Awake()
        {
            parentRect = (RectTransform)transform;
            canvas = GetComponentInParent<Canvas>();
            var sampleLabel = GetComponentInChildren<TextMeshProUGUI>(true);
            TMP_FontAsset font = sampleLabel ? sampleLabel.font : TMP_Settings.defaultFontAsset;

            controls = CreateRect("PowerupControls", parentRect);
            controls.anchorMin = controls.anchorMax = new Vector2(0.5f, 0f);
            controls.pivot = new Vector2(0.5f, 0f);
            controls.sizeDelta = new Vector2(920f, 212f);

            shield = CreateButton("ShieldButton", "Shield", 0f, 0.5f, shieldIcon, font);
            doubleScore = CreateButton("DoubleScoreButton", "Double score", 0.5f, 1f, doubleScoreIcon, font);
            shield.Button.onClick.AddListener(ActivateShield);
            doubleScore.Button.onClick.AddListener(ActivateDoubleScore);

            RectTransform status = CreateRect("ActivationFeedback", controls);
            Place(status, new Vector2(0f, 1f), Vector2.one, new Vector2(8f, -54f), new Vector2(-8f, 0f));
            statusBackground = AddPanel(status, GuardNotice, false);
            statusLabel = CreateLabel("Message", status, font, 32, Ink);
            Place(statusLabel.rectTransform, Vector2.zero, Vector2.one, new Vector2(14f, 4f), new Vector2(-14f, -4f));
            statusLabel.alignment = TextAlignmentOptions.Center;
            controls.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            if (powerupStateChanged)
                powerupStateChanged.OnEventRaised += Display;
        }

        private void OnDisable()
        {
            if (powerupStateChanged)
                powerupStateChanged.OnEventRaised -= Display;
            if (controls)
                HideControls();
        }

        private void OnDestroy()
        {
            if (shield != null && shield.Button)
                shield.Button.onClick.RemoveListener(ActivateShield);
            if (doubleScore != null && doubleScore.Button)
                doubleScore.Button.onClick.RemoveListener(ActivateDoubleScore);
        }

        private void LateUpdate()
        {
            if (controls.gameObject.activeSelf)
            {
                PositionControls();
                RefreshStatus(previousState);
            }
        }

        private void ActivateShield()
        {
            Request(ProgressionService.ShieldId);
        }

        private void ActivateDoubleScore()
        {
            Request(ProgressionService.DoubleScoreId);
        }

        private void Request(string id)
        {
            if (!previousState.RunActive || !powerupRequested)
                return;

            if (onButtonClick)
                onButtonClick.Raise();
            powerupRequested.Raise(id);
        }

        private void Display(RunPowerupState state)
        {
            if (!state.RunActive)
            {
                HideControls();
                return;
            }

            if (!controls.gameObject.activeSelf)
            {
                PositionControls();
                controls.gameObject.SetActive(true);
                controls.localScale = Vector3.one * 0.94f;
                controls.DOScale(1f, 0.22f).SetEase(Ease.OutBack).SetUpdate(true);
            }

            SetButton(shield, state.ShieldQuantity, state.ShieldActive ? "Armed" : null);
            SetButton(doubleScore, state.DoubleScoreQuantity, state.DoubleScoreSeconds > 0
                ? $"{state.DoubleScoreSeconds}s active" : null);

            if (state.ActivationResult.HasValue)
            {
                switch (state.ActivationResult.Value)
                {
                    case PowerupActivationResult.Activated:
                        if (state.ShieldActive && !previousState.ShieldActive)
                        {
                            ShowActivationFeedback("SHIELD ACTIVE  ·  NEXT HIT BLOCKED", ShieldNotice);
                            Pulse(shield.IconRect);
                        }
                        else if (state.DoubleScoreSeconds > 0 && previousState.DoubleScoreSeconds == 0)
                        {
                            ShowActivationFeedback($"DOUBLE SCORE  x2  ·  {state.DoubleScoreSeconds}s", DoubleScoreNotice);
                            Pulse(doubleScore.IconRect);
                        }
                        else
                        {
                            ShowActivationError("This powerup could not be activated.");
                        }
                        break;
                    case PowerupActivationResult.AlreadyActive:
                        ShowActivationError("This powerup is already active.");
                        break;
                    case PowerupActivationResult.OutOfStock:
                        ShowActivationError("This powerup is out of stock.");
                        break;
                    case PowerupActivationResult.SaveUnavailable:
                        ShowActivationError("Could not save inventory. Try again.");
                        break;
                    default:
                        ShowActivationError("This powerup is unavailable.");
                        break;
                }
            }

            previousState = state;
            RefreshStatus(state);
        }

        private void ShowActivationFeedback(string message, Color color)
        {
            activationMessage = message;
            activationMessageColor = color;
            activationMessageIsError = false;
            activationMessageExpiresAt = Time.unscaledTime + 2.4f;
            statusBackground.rectTransform.DOKill();
            statusBackground.rectTransform.localScale = Vector3.one * .88f;
            statusBackground.rectTransform.DOScale(Vector3.one, .28f).SetEase(Ease.OutBack).SetUpdate(true);
        }

        private void ShowActivationError(string message)
        {
            activationMessage = message;
            activationMessageColor = ErrorNotice;
            activationMessageIsError = true;
            activationMessageExpiresAt = Time.unscaledTime + 2.4f;
        }

        private void RefreshStatus(RunPowerupState state)
        {
            bool showFeedback = !string.IsNullOrEmpty(activationMessage)
                && Time.unscaledTime < activationMessageExpiresAt;
            if (!showFeedback)
                activationMessage = null;

            bool showStartShield = state.StartProtectionSeconds > 0;
            bool showStatus = showFeedback || showStartShield;
            statusBackground.gameObject.SetActive(showStatus);
            if (showStatus)
            {
                statusBackground.color = showFeedback ? activationMessageColor : GuardNotice;
                statusLabel.color = showFeedback && activationMessageIsError ? Warning : Ink;
                statusLabel.text = showFeedback ? activationMessage : $"START SHIELD  ·  {state.StartProtectionSeconds}s";
            }
        }

        private void HideControls()
        {
            previousState = default;
            activationMessage = null;
            activationMessageExpiresAt = 0f;
            controls.DOKill();
            statusBackground.rectTransform.DOKill();
            shield.IconRect.DOKill();
            doubleScore.IconRect.DOKill();
            shield.IconRect.localScale = doubleScore.IconRect.localScale = Vector3.one;
            statusBackground.rectTransform.localScale = Vector3.one;
            controls.localScale = Vector3.one;
            controls.gameObject.SetActive(false);
        }

        private void PositionControls()
        {
            Rect safeArea = Screen.safeArea;
            Vector2 screenSize = new Vector2(Screen.width, Screen.height);
            float canvasScale = canvas ? Mathf.Max(0.01f, canvas.scaleFactor) : 1f;
            float parentWidth = parentRect.rect.width;
            if (safeArea == lastSafeArea && screenSize == lastScreenSize && canvasScale == lastCanvasScale
                && parentWidth == lastParentWidth)
                return;

            lastSafeArea = safeArea;
            lastScreenSize = screenSize;
            lastCanvasScale = canvasScale;
            lastParentWidth = parentWidth;

            float left = safeArea.xMin / canvasScale;
            float right = (screenSize.x - safeArea.xMax) / canvasScale;
            controls.anchoredPosition = new Vector2((left - right) * 0.5f, 30f + safeArea.yMin / canvasScale);
            float width = Mathf.Clamp(parentWidth - left - right - 48f, 0f, 920f);
            controls.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            PositionButtonContents(shield, width);
            PositionButtonContents(doubleScore, width);
        }

        private ButtonView CreateButton(string name, string titleValue, float left, float right, Sprite icon, TMP_FontAsset font)
        {
            RectTransform rect = CreateRect(name, controls);
            Place(rect, new Vector2(left, 0f), new Vector2(right, 1f),
                new Vector2(8f, 0f), new Vector2(-8f, -68f));

            var face = AddPanel(rect, Color.white, true);
            var button = rect.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = face;

            RectTransform iconWell = CreateRect("IconWell", rect);
            AddPanel(iconWell, Color.white, false);
            RectTransform symbolRect = CreateRect("Icon", iconWell);
            Place(symbolRect, Vector2.zero, Vector2.one, new Vector2(7f, 7f), new Vector2(-7f, -7f));
            var symbol = symbolRect.gameObject.AddComponent<UnityEngine.UI.Image>();
            symbol.sprite = icon;
            symbol.enabled = icon;
            symbol.preserveAspect = true;
            symbol.raycastTarget = false;

            var title = CreateLabel("Title", rect, font, 42f, Color.white);
            title.text = titleValue;
            var detail = CreateLabel("Status", rect, font, 33f, Color.white);
            return new ButtonView(button, iconWell, title, detail);
        }

        private static void PositionButtonContents(ButtonView view, float controlsWidth)
        {
            float size = controlsWidth < 680f ? 76f : 103f;
            var leftCenter = new Vector2(0f, 0.5f);
            var rightCenter = new Vector2(1f, 0.5f);
            Place(view.IconRect, leftCenter, leftCenter, new Vector2(14f, -size / 2f), new Vector2(14f + size, size / 2f));
            Place(view.Title.rectTransform, leftCenter, rightCenter, new Vector2(size + 27f, 0f), new Vector2(-10f, 48f));
            Place(view.Detail.rectTransform, leftCenter, rightCenter, new Vector2(size + 27f, -46f), new Vector2(-10f, -2f));
        }

        private static void SetButton(ButtonView view, int quantity, string activeStatus)
        {
            bool active = activeStatus != null;
            view.Detail.text = active ? $"{activeStatus}  |  {quantity} left" : $"{quantity} left";
            Color text = active || quantity > 0 ? Color.white : Ink;
            view.Title.color = view.Detail.color = text;

            ColorBlock colors = view.Button.colors;
            colors.normalColor = Ready;
            colors.highlightedColor = new Color32(39, 110, 169, 255);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = Ink;
            colors.disabledColor = active ? Armed : Unavailable;
            view.Button.colors = colors;
            view.Button.interactable = quantity > 0 && !active;
        }

        private static void Pulse(RectTransform icon)
        {
            icon.DOKill();
            icon.localScale = Vector3.one;
            icon.DOPunchScale(new Vector3(0.2f, 0.2f, 0f), 0.36f, 7, 0.58f).SetUpdate(true);
        }

        private UnityEngine.UI.Image AddPanel(RectTransform rect, Color color, bool raycast)
        {
            var image = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.sprite = roundedPanel;
            image.type = roundedPanel && roundedPanel.border.sqrMagnitude > 0f
                ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            image.color = color;
            image.raycastTarget = raycast;
            return image;
        }

        private static RectTransform CreateRect(string name, Transform parent)
        {
            var child = new GameObject(name, typeof(RectTransform));
            child.layer = parent.gameObject.layer;
            child.transform.SetParent(parent, false);
            return (RectTransform)child.transform;
        }

        private static TextMeshProUGUI CreateLabel(string name, RectTransform parent, TMP_FontAsset font, float size, Color color)
        {
            var label = CreateRect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSize = size;
            label.fontSizeMax = size;
            label.fontSizeMin = 22f;
            label.enableAutoSizing = true;
            label.color = color;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.raycastTarget = false;
            return label;
        }

        private static void Place(RectTransform rect, Vector2 minAnchor, Vector2 maxAnchor, Vector2 min, Vector2 max)
        {
            rect.anchorMin = minAnchor;
            rect.anchorMax = maxAnchor;
            rect.offsetMin = min;
            rect.offsetMax = max;
        }

        private sealed class ButtonView
        {
            public readonly UnityEngine.UI.Button Button;
            public readonly RectTransform IconRect;
            public readonly TextMeshProUGUI Title;
            public readonly TextMeshProUGUI Detail;

            public ButtonView(UnityEngine.UI.Button button, RectTransform iconRect, TextMeshProUGUI title, TextMeshProUGUI detail)
            {
                Button = button;
                IconRect = iconRect;
                Title = title;
                Detail = detail;
            }
        }
    }
}
