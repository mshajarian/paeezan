using DG.Tweening;
using Enums;
using Progression;
using ScriptableObjects.GameEvents;
using ScriptableObjects.Services;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GameCore
{
    public class BallController : MonoBehaviour
    {
        [SerializeField] private IntEvent OnScoreChanged;
        [SerializeField] private IntEvent onStarCollected;
        [SerializeField] private NullEvent OnGameEnded;
        [SerializeField] private NullEvent OnStartMoving;
        [SerializeField] private PowerupRequestEvent powerupRequested;
        [SerializeField] private RunPowerupStateEvent powerupStateChanged;
        [SerializeField] private ParticleSystem dieParticle;
        [SerializeField] private Sprite shieldSprite;
        [SerializeField] private Sprite doubleScoreSprite;

        [SerializeField] private Transform center;
        [SerializeField] private float outsideRadius = 2f;
        [SerializeField] private float insideRadius = 1.3f;
        [SerializeField] private float moveTime = 0.2f;

        [Header("Rotation")]
        [SerializeField] private float speed = 360f;       
        [SerializeField] private float maxSpeed = 1200f;  
        [SerializeField] private float speedIncreaseRate = 50f; 

        [SerializeField] private int increasedScoreByPickingStars = 1;

        [Header("Death Animation")]
        [SerializeField] private float dieScaleTime = 0.5f;
        [SerializeField] private float dieRotationTime = 0.5f;
        [SerializeField] private float dieFadeTime = 0.5f;

        private int _score;
        private int _starsCollected;
        private long _runId;
        private bool _isDying;
        private readonly RunPowerups _powerups = new RunPowerups();
        private readonly HashSet<Collider2D> _shieldedHazards = new HashSet<Collider2D>();
        private readonly List<RaycastResult> _pointerHits = new List<RaycastResult>();
        private int _shownStartSeconds;
        private int _shownDoubleScoreSeconds;
        private Tween _laneSwitch;
        private float angle;
        private float radius;
        private bool isInside;
        private bool canMove; 

        private SpriteRenderer _spriteRenderer;
        private Vector3 _firstLocalScale;
        private float _firstSpeed ;
        private Color _firstColor;
        private SpriteRenderer _shieldVisual;
        private float _shieldVisualScale;
        private bool _shieldVisualActive;
        private Tween _shieldPulse;
        private SpriteRenderer _doubleScoreAura;
        private float _doubleScoreAuraScale;
        private bool _doubleScoreVisualActive;
        private Tween _doubleScoreAuraTween;
        private SpriteRenderer _doubleScoreBadge;
        private float _doubleScoreBadgeScale;
        private Tween _doubleScoreBadgeTween;
        private SpriteRenderer _activationPulseVisual;
        private Tween _activationPulseTween;

        public bool ShieldActive => _powerups.ShieldActive;
        public double DoubleScoreRemaining => _powerups.DoubleScoreRemaining(Time.timeAsDouble);

        private void Start()
        {
            _firstSpeed = speed;
            _spriteRenderer = GetComponent<SpriteRenderer>();
            _firstColor = _spriteRenderer.color;
            _firstLocalScale = transform.localScale;
            radius = outsideRadius* transform.parent.localScale.x;
            CreateShieldVisual();
            CreateDoubleScoreVisuals();
        }

        private void OnEnable()
        {
            OnGameEnded.OnEventRaised += Die;
            OnStartMoving.OnEventRaised += StartMovement;
            if (powerupRequested)
                powerupRequested.OnEventRaised += ActivatePowerup;
        }

        private void OnDisable()
        {
            OnGameEnded.OnEventRaised -= Die;
            OnStartMoving.OnEventRaised -= StartMovement;
            if (powerupRequested)
                powerupRequested.OnEventRaised -= ActivatePowerup;
            CloseRun();
        }

        private void StartMovement()
        {
            if (canMove || _isDying)
                return;

            _runId = PlayerPrefsSaveService.Progression.BeginRun();
            _starsCollected = 0;
            canMove = true;
            double time = Time.timeAsDouble;
            _powerups.BeginRun(time);
            RefreshPowerupState(time, force: true);
        }

        private void ActivatePowerup(string powerupId)
        {
            double time = Time.timeAsDouble;
            var result = _powerups.TryActivate(PlayerPrefsSaveService.Progression, powerupId, time);
            if (result == PowerupActivationResult.Activated)
                PlayPowerupActivationPulse(powerupId);
            RefreshPowerupState(time, result);
        }

        private void Update()
        {
            if (!canMove)
                return;

            if (speed < maxSpeed)
                speed = Mathf.Min(speed + speedIncreaseRate * Time.deltaTime, maxSpeed);

            angle += speed * Time.deltaTime;
            angle %= 360f;

            RefreshPowerupState(Time.timeAsDouble);
            if (TryGetPressPosition(out var position) && !PressedUiButton(position))
            {
                AudioManger.AudioManager.Instance.PlaySFX(SoundType.Move);
                isInside = !isInside;
                float target = isInside ? insideRadius * transform.parent.localScale.x : outsideRadius* transform.parent.localScale.x;
                _laneSwitch?.Kill();
                _laneSwitch = DOTween.To(() => radius, r => radius = r, target, moveTime).SetEase(Ease.OutBack);
            }

            float rad = angle * Mathf.Deg2Rad;
            transform.position = center.position + new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0) * radius;
        }

        private static bool TryGetPressPosition(out Vector2 position)
        {
            if (Input.touchCount > 0)
            {
                Touch touch = Input.GetTouch(0);
                position = touch.position;
                return touch.phase == TouchPhase.Began;
            }

            position = Input.mousePosition;
            return Input.GetMouseButtonDown(0);
        }

        private bool PressedUiButton(Vector2 position)
        {
            var eventSystem = EventSystem.current;
            if (!eventSystem)
                return false;

            var pointer = new PointerEventData(eventSystem) { position = position };
            eventSystem.RaycastAll(pointer, _pointerHits);
            bool buttonPressed = _pointerHits.Count > 0
                && _pointerHits[0].gameObject.GetComponentInParent<UnityEngine.UI.Button>();
            _pointerHits.Clear();
            return buttonPressed;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!canMove)
                return;

            if (other.CompareTag("Obsticle"))
            {
                if (_shieldedHazards.Contains(other))
                    return;

                double time = Time.timeAsDouble;
                if (_powerups.TryAbsorbHazard(time))
                {
                    _shieldedHazards.Add(other);
                    RefreshPowerupState(time, force: true, impact: true);
                    return;
                }

                CloseRun();
                ProgressionResult reward = PlayerPrefsSaveService.Progression.AwardRun(_runId, _starsCollected);
                if (reward != ProgressionResult.Success && reward != ProgressionResult.NoReward &&
                    reward != ProgressionResult.AlreadyRewarded)
                {
                    Debug.LogWarning($"Could not save this run's coin reward: {reward}", this);
                }

                OnGameEnded.Raise();
                return;
            }

            if (other.TryGetComponent<ScorePickup>(out var pickup) && pickup.TryCollect(other))
            {
                _starsCollected++;
                _score += _powerups.ScoreForStar(increasedScoreByPickingStars, Time.timeAsDouble);
                OnScoreChanged.Raise(_score);
                if (onStarCollected)
                    onStarCollected.Raise(increasedScoreByPickingStars);
                AudioManger.AudioManager.Instance.PlaySFX(SoundType.Score);
            }
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            _shieldedHazards.Remove(other);
        }

        private void CloseRun()
        {
            canMove = false;
            _laneSwitch?.Kill();
            _laneSwitch = null;
            _shieldedHazards.Clear();
            bool wasActive = _powerups.RunActive;
            _powerups.EndRun();
            _shieldPulse?.Kill();
            _shieldPulse = null;
            _shieldVisualActive = false;
            if (_shieldVisual)
                _shieldVisual.enabled = false;
            _doubleScoreAuraTween?.Kill();
            _doubleScoreAuraTween = null;
            _doubleScoreVisualActive = false;
            if (_doubleScoreAura)
                _doubleScoreAura.enabled = false;
            _doubleScoreBadgeTween?.Kill();
            _doubleScoreBadgeTween = null;
            if (_doubleScoreBadge)
            {
                _doubleScoreBadge.enabled = false;
                _doubleScoreBadge.transform.localScale = Vector3.zero;
            }
            _activationPulseTween?.Kill();
            _activationPulseTween = null;
            if (_activationPulseVisual)
                _activationPulseVisual.enabled = false;
            if (wasActive)
                RefreshPowerupState(Time.timeAsDouble, force: true);
        }

        private void RefreshPowerupState(double time, PowerupActivationResult? result = null, bool force = false,
            bool impact = false)
        {
            int startSeconds = Mathf.CeilToInt((float)_powerups.StartProtectionRemaining(time));
            int doubleScoreSeconds = Mathf.CeilToInt((float)_powerups.DoubleScoreRemaining(time));
            if (!force && !result.HasValue && startSeconds == _shownStartSeconds && doubleScoreSeconds == _shownDoubleScoreSeconds)
                return;

            _shownStartSeconds = startSeconds;
            _shownDoubleScoreSeconds = doubleScoreSeconds;
            AnimateShield(_powerups.ShieldActive || startSeconds > 0, impact);
            AnimateDoubleScore(doubleScoreSeconds > 0);

            if (!powerupStateChanged)
                return;

            var progression = PlayerPrefsSaveService.Progression;
            powerupStateChanged.Raise(new RunPowerupState(_powerups.RunActive, _powerups.ShieldActive,
                startSeconds, doubleScoreSeconds, progression.GetPowerupQuantity(ProgressionService.ShieldId),
                progression.GetPowerupQuantity(ProgressionService.DoubleScoreId), result));
        }

        private void CreateShieldVisual()
        {
            if (!shieldSprite || !_spriteRenderer.sprite)
                return;

            var visual = new GameObject("ShieldAura");
            visual.transform.SetParent(transform, false);
            _shieldVisualScale = 1.65f * _spriteRenderer.sprite.bounds.size.x / shieldSprite.bounds.size.x;
            _shieldVisual = visual.AddComponent<SpriteRenderer>();
            _shieldVisual.sprite = shieldSprite;
            _shieldVisual.sharedMaterial = _spriteRenderer.sharedMaterial;
            _shieldVisual.sortingLayerID = _spriteRenderer.sortingLayerID;
            _shieldVisual.sortingOrder = _spriteRenderer.sortingOrder + 1;
            _shieldVisual.enabled = false;
        }

        private void CreateDoubleScoreVisuals()
        {
            if (!shieldSprite || !_spriteRenderer || !_spriteRenderer.sprite)
                return;

            _doubleScoreAuraScale = _shieldVisualScale * 1.28f;
            _doubleScoreAura = CreateRingVisual("DoubleScoreAura", _spriteRenderer.sortingOrder + 2);
            _doubleScoreAura.color = new Color32(255, 190, 62, 0);
            _doubleScoreAura.transform.localScale = Vector3.one * _doubleScoreAuraScale;
            _doubleScoreAura.enabled = false;

            _activationPulseVisual = CreateRingVisual("PowerupActivationPulse", _spriteRenderer.sortingOrder + 4);
            _activationPulseVisual.color = new Color32(255, 255, 255, 0);
            _activationPulseVisual.transform.localScale = Vector3.one * _shieldVisualScale;
            _activationPulseVisual.enabled = false;

            if (!doubleScoreSprite)
                return;

            var badge = new GameObject("DoubleScoreBadge");
            badge.transform.SetParent(transform, false);
            badge.transform.localPosition = new Vector3(_spriteRenderer.sprite.bounds.size.x * .58f,
                _spriteRenderer.sprite.bounds.size.y * .54f, 0f);
            _doubleScoreBadge = badge.AddComponent<SpriteRenderer>();
            _doubleScoreBadge.sprite = doubleScoreSprite;
            _doubleScoreBadge.sharedMaterial = _spriteRenderer.sharedMaterial;
            _doubleScoreBadge.sortingLayerID = _spriteRenderer.sortingLayerID;
            _doubleScoreBadge.sortingOrder = _spriteRenderer.sortingOrder + 3;
            _doubleScoreBadgeScale = _spriteRenderer.sprite.bounds.size.x * .88f / doubleScoreSprite.bounds.size.x;
            _doubleScoreBadge.transform.localScale = Vector3.zero;
            _doubleScoreBadge.enabled = false;
        }

        private SpriteRenderer CreateRingVisual(string name, int sortingOrder)
        {
            var visual = new GameObject(name);
            visual.transform.SetParent(transform, false);
            var renderer = visual.AddComponent<SpriteRenderer>();
            renderer.sprite = shieldSprite;
            renderer.sharedMaterial = _spriteRenderer.sharedMaterial;
            renderer.sortingLayerID = _spriteRenderer.sortingLayerID;
            renderer.sortingOrder = sortingOrder;
            return renderer;
        }

        private void PlayPowerupActivationPulse(string powerupId)
        {
            if (!_activationPulseVisual)
                return;

            bool shield = powerupId == ProgressionService.ShieldId;
            _activationPulseTween?.Kill();
            _activationPulseVisual.enabled = true;
            _activationPulseVisual.color = shield
                ? new Color32(59, 220, 255, 225)
                : new Color32(255, 196, 58, 225);
            _activationPulseVisual.transform.localScale = Vector3.one * (_shieldVisualScale * .68f);

            _activationPulseTween = DOTween.Sequence()
                .Join(_activationPulseVisual.DOFade(0f, .56f))
                .Join(_activationPulseVisual.transform
                    .DOScale(_shieldVisualScale * 3.25f, .56f).SetEase(Ease.OutCubic))
                .OnComplete(() => _activationPulseVisual.enabled = false);
        }

        private void AnimateDoubleScore(bool active)
        {
            if (!_doubleScoreAura || _doubleScoreVisualActive == active)
                return;

            _doubleScoreVisualActive = active;
            _doubleScoreAuraTween?.Kill();
            _doubleScoreBadgeTween?.Kill();

            if (active)
            {
                _doubleScoreAura.enabled = true;
                _doubleScoreAura.color = new Color32(255, 190, 62, 0);
                _doubleScoreAura.transform.localScale = Vector3.one * (_doubleScoreAuraScale * .82f);
                _doubleScoreAuraTween = DOTween.Sequence()
                    .Join(_doubleScoreAura.DOFade(.82f, .22f))
                    .Join(_doubleScoreAura.transform.DOScale(_doubleScoreAuraScale, .3f).SetEase(Ease.OutBack));

                if (_doubleScoreBadge)
                {
                    _doubleScoreBadge.enabled = true;
                    _doubleScoreBadge.transform.localScale = Vector3.zero;
                    _doubleScoreBadgeTween = _doubleScoreBadge.transform
                        .DOScale(_doubleScoreBadgeScale, .34f).SetEase(Ease.OutBack);
                }
            }
            else
            {
                _doubleScoreAuraTween = DOTween.Sequence()
                    .Join(_doubleScoreAura.DOFade(0f, .18f))
                    .Join(_doubleScoreAura.transform.DOScale(_doubleScoreAuraScale * 1.18f, .18f).SetEase(Ease.InQuad))
                    .OnComplete(() => _doubleScoreAura.enabled = false);

                if (_doubleScoreBadge)
                {
                    _doubleScoreBadgeTween = _doubleScoreBadge.transform.DOScale(0f, .16f).SetEase(Ease.InBack)
                        .OnComplete(() => _doubleScoreBadge.enabled = false);
                }
            }
        }

        private void AnimateShield(bool active, bool impact)
        {
            if (!_shieldVisual || (_shieldVisualActive == active && !impact))
                return;

            bool wasActive = _shieldVisualActive;
            _shieldVisualActive = active;
            _shieldPulse?.Kill();
            _shieldVisual.enabled = true;
            _shieldVisual.color = new Color32(43, 206, 245, impact ? (byte)255 : wasActive ? (byte)235 : (byte)0);
            float startScale = wasActive ? 1f : .78f;
            float endScale = active ? (impact ? 1.25f : 1f) : 1.35f;
            _shieldVisual.transform.localScale = Vector3.one * (_shieldVisualScale * startScale);

            var pulse = DOTween.Sequence();
            pulse.Join(_shieldVisual.transform.DOScale(_shieldVisualScale * endScale, .16f).SetEase(Ease.OutQuad));
            pulse.Join(_shieldVisual.DOFade(active ? .82f : 0f, .16f));
            if (active && impact)
                pulse.Append(_shieldVisual.transform.DOScale(_shieldVisualScale, .13f).SetEase(Ease.OutQuad));
            _shieldPulse = pulse.OnComplete(() => _shieldVisual.enabled = active);
        }

        private void Die()
        {
            if (_isDying)
                return;

            _isDying = true;
            CloseRun();
            AudioManger.AudioManager.Instance.PlaySFX(SoundType.Explosion);
            speed = 0;

            if (dieParticle)
                dieParticle.Play();
            
            Sequence dieSequence = DOTween.Sequence();
            dieSequence.Append(transform.DOScale(Vector3.zero, dieScaleTime).SetEase(Ease.InBack));
            dieSequence.Join(transform.DORotate(new Vector3(0, 0, 720f), dieRotationTime, RotateMode.FastBeyond360));
            
            if (_spriteRenderer)
                dieSequence.Join(_spriteRenderer.DOFade(0f, dieFadeTime));

            dieSequence.OnComplete(() =>
            {
                float rad = 0f;
                transform.position = center.position + new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0) * radius;
                
                gameObject.SetActive(false);
                DOTween.Kill(transform);
                
                if (_spriteRenderer)
                    _spriteRenderer.color = _firstColor;
                
                angle = 0f;
                radius = outsideRadius* transform.parent.localScale.x;
                transform.localScale = _firstLocalScale;
                isInside = false;
                speed = _firstSpeed;
                _score = 0;
                _isDying = false;
            });
        }
    }
    
}
