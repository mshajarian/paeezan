using DG.Tweening;
using Enums;
using Progression;
using ScriptableObjects.GameEvents;
using ScriptableObjects.Services;
using UnityEngine;

namespace GameCore
{
    public class BallController : MonoBehaviour
    {
        [SerializeField] private IntEvent OnScoreChanged;
        [SerializeField] private NullEvent OnGameEnded;
        [SerializeField] private NullEvent OnStartMoving;
        [SerializeField] private ParticleSystem dieParticle;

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
        private ObstacleManager _obstacleManager;
        private float angle;
        private float radius;
        private bool isInside;
        private bool canMove; 

        private SpriteRenderer _spriteRenderer;
        private Vector3 _firstLocalScale;
        private float _firstSpeed ;
        private Color _firstColor;

        private void Start()
        {
            if (center)
                _obstacleManager = center.GetComponent<ObstacleManager>();

            _firstSpeed = speed;
            _spriteRenderer = GetComponent<SpriteRenderer>();
            _firstColor = _spriteRenderer.color;
            _firstLocalScale = transform.localScale;
            radius = outsideRadius* transform.parent.localScale.x;
        }

        private void OnEnable()
        {
            OnGameEnded.OnEventRaised += Die;
            OnStartMoving.OnEventRaised += StartMovement; 
        }

        private void OnDisable()
        {
            OnGameEnded.OnEventRaised -= Die;
            OnStartMoving.OnEventRaised -= StartMovement;
        }

        private void StartMovement()
        {
            if (canMove || _isDying)
                return;

            _runId = PlayerPrefsSaveService.Progression.BeginRun();
            _starsCollected = 0;
            canMove = true;
        }

        private void Update()
        {
            if (!canMove)
                return;

            if (speed < maxSpeed)
                speed = Mathf.Min(speed + speedIncreaseRate * Time.deltaTime, maxSpeed);

            angle += speed * Time.deltaTime;
            angle %= 360f;

            if (Input.GetMouseButtonDown(0))
            {
                AudioManger.AudioManager.Instance.PlaySFX(SoundType.Move);
                isInside = !isInside;
                float target = isInside ? insideRadius * transform.parent.localScale.x : outsideRadius* transform.parent.localScale.x;
                DOTween.To(() => radius, r => radius = r, target, moveTime)
                       .SetEase(Ease.OutBack);
            }

            float rad = angle * Mathf.Deg2Rad;
            transform.position = center.position + new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0) * radius;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!canMove)
                return;

            if (other.CompareTag("Obsticle"))
            {
                canMove = false;
                ProgressionResult reward = PlayerPrefsSaveService.Progression.AwardRun(_runId, _starsCollected);
                if (reward != ProgressionResult.Success && reward != ProgressionResult.NoReward &&
                    reward != ProgressionResult.AlreadyRewarded)
                {
                    Debug.LogWarning($"Could not save this run's coin reward: {reward}", this);
                }

                OnGameEnded.Raise();
                return;
            }

            if (_obstacleManager && _obstacleManager.TryConsumeScoreItem(other))
            {
                _starsCollected++;
                _score += increasedScoreByPickingStars;
                OnScoreChanged.Raise(_score);
                AudioManger.AudioManager.Instance.PlaySFX(SoundType.Score);
            }
        }

        private void Die()
        {
            if (_isDying)
                return;

            _isDying = true;
            canMove = false;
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
