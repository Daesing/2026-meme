using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

public enum MemeSpawnType
{
    Left,
    Right,
    Center
}

[RequireComponent(typeof(SpriteRenderer))]
[RequireComponent(typeof(Collider2D))]
[RequireComponent(typeof(Rigidbody2D))]
public class MemeAttackObstacle : MonoBehaviour
{
    public static event Action<MemeAttackObstacle> OnAttackStart;
    public static event Action<MemeAttackObstacle> OnPlayerHit;

    [Header("Components")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Collider2D obstacleCollider;
    [SerializeField] private TextMeshPro warningText;

    [Header("Despawn Bounds")]
    [SerializeField] private float offScreenLimitX = 15f;
    [SerializeField] private float offScreenMinY = -10f;

    [Header("Events")]
    [SerializeField] private UnityEvent onAttackStart = new UnityEvent();
    [SerializeField] private UnityEvent onPlayerHit = new UnityEvent();

    private Rigidbody2D rb;
    private MemeSpawnType spawnType = MemeSpawnType.Left;
    private float activeMoveSpeed = 10f;
    private Vector2 activeMoveDirection = Vector2.right;
    private float activeScaleMultiplier = 1f;
    private Vector3 initialLocalScale = Vector3.one;
    private bool initialLocalScaleCached;
    private Color baseColor = Color.white;
    private bool baseColorCached;
    private Action onAttackBeginCallback;
    private bool isAttacking;
    private Transform targetPlayer;
    private TrackingMode? trackingModeOverride;
    private float? homingDurationOverride;
    private float? turnSpeedOverride;
    private TrackingMode activeTrackingMode = TrackingMode.None;
    private float activeHomingDuration;
    private float activeTurnSpeed;
    private float homingElapsed;
    // ponytail: 추후 자석 흡수나 특수 아이템 효과가 필요할 때 별도 ItemPickup 컴포넌트로 분리
    private bool isStationaryMode;
    private float stationaryLifetime;
    private float stationaryElapsed;
    private Vector3 stationaryBasePos;
    // ponytail: 추후 복잡한 보스 연출 상태 머신이 필요할 때 별도 BossActController로 분리
    private bool isPeekMode;
    private Vector3 peekStartPos;
    private Vector3 peekTargetPos;
    private float peekHoldDuration;
    private float peekElapsed;
    private bool flipX;
    private Vector2[][] originalPolygonPaths;
    private Vector2[][] mirroredPolygonPaths;
    private bool polygonPathsCached;
    private bool polygonColliderFlipped;

    private const float StationaryBobAmplitude = 0.15f;
    private const float StationaryBobSpeed = 3.5f;
    private const float StationaryExpireBlinkWindow = 2f;
    private const float PeekEnterDuration = 0.4f;
    private const float PeekRetreatDuration = 0.4f;

    public MemePatternData SourcePattern { get; private set; }
    public bool IsHealItem => SourcePattern != null && SourcePattern.IsHealItem;
    public bool IsPeekRetreat => isPeekMode;
    public MemeSpawnType SpawnType => spawnType;
    public float ActiveMoveSpeed => activeMoveSpeed;
    public bool IsAttacking => isAttacking;
    public TextMeshPro WarningText => warningText;
    public Collider2D ObstacleCollider => obstacleCollider != null ? obstacleCollider : GetComponent<Collider2D>();

    public void SetSourcePattern(MemePatternData pattern)
    {
        SourcePattern = pattern;
    }

    public void SetTargetPlayer(Transform playerTransform)
    {
        targetPlayer = playerTransform;
    }

    public void SetTrackingModeOverride(
        TrackingMode? trackingMode,
        float? homingDuration = null,
        float? turnSpeed = null)
    {
        trackingModeOverride = trackingMode;
        homingDurationOverride = homingDuration;
        turnSpeedOverride = turnSpeed;
    }

    public bool TryGetCurrentColliderBounds(out Vector3 boundsCenter, out Vector3 boundsSize)
    {
        Collider2D col = ObstacleCollider;
        if (col != null && gameObject.scene.IsValid() && gameObject.activeInHierarchy && col.enabled)
        {
            Physics2D.SyncTransforms();
            Bounds colliderBounds = col.bounds;
            if (colliderBounds.size.x > 0f || colliderBounds.size.y > 0f)
            {
                boundsCenter = colliderBounds.center;
                boundsSize = colliderBounds.size;
                return true;
            }
        }

        boundsCenter = transform.position;
        boundsSize = Vector3.zero;
        return false;
    }

    public bool TryGetTrajectoryBounds(
        Vector3 spawnPos,
        float scaleMultiplier,
        Sprite overrideSprite,
        out Vector3 boundsCenter,
        out Vector3 boundsSize)
    {
        Collider2D col = ObstacleCollider;
        if (col != null && gameObject.scene.IsValid() && gameObject.activeInHierarchy && col.enabled)
        {
            Physics2D.SyncTransforms();
            Bounds colliderBounds = col.bounds;
            if (colliderBounds.size.x > 0f || colliderBounds.size.y > 0f)
            {
                Vector3 centerOffset = colliderBounds.center - transform.position;
                boundsCenter = spawnPos + centerOffset;
                boundsSize = colliderBounds.size;
                return true;
            }
        }

        if (col != null && TryGetLocalColliderBounds(col, overrideSprite, out Vector2 localCenter, out Vector2 localSize))
        {
            Vector3 effectiveScale = GetEffectiveWorldScale(scaleMultiplier);
            boundsCenter = new Vector3(
                spawnPos.x + localCenter.x * effectiveScale.x,
                spawnPos.y + localCenter.y * effectiveScale.y,
                spawnPos.z
            );
            boundsSize = new Vector3(
                Mathf.Abs(localSize.x * effectiveScale.x),
                Mathf.Abs(localSize.y * effectiveScale.y),
                0f
            );
            if (boundsSize.x > 0f || boundsSize.y > 0f)
            {
                return true;
            }
        }

        if (TryGetSpriteWorldBounds(spawnPos, scaleMultiplier, overrideSprite, out boundsCenter, out boundsSize))
        {
            return true;
        }

        boundsCenter = spawnPos;
        boundsSize = Vector3.zero;
        return false;
    }

    public bool TryGetWorldHeight(
        Vector3 spawnPos,
        float scaleMultiplier,
        Sprite overrideSprite,
        out float worldHeight)
    {
        if (TryGetTrajectoryBounds(spawnPos, scaleMultiplier, overrideSprite, out _, out Vector3 boundsSize)
            && boundsSize.y > 0f)
        {
            worldHeight = boundsSize.y;
            return true;
        }

        worldHeight = 0f;
        return false;
    }

    private bool TryGetSpriteWorldBounds(
        Vector3 spawnPos,
        float scaleMultiplier,
        Sprite overrideSprite,
        out Vector3 boundsCenter,
        out Vector3 boundsSize)
    {
        SpriteRenderer sr = spriteRenderer != null ? spriteRenderer : GetComponent<SpriteRenderer>();

        if (sr != null && gameObject.scene.IsValid() && gameObject.activeInHierarchy && sr.sprite != null)
        {
            Bounds spriteBounds = sr.bounds;
            if (spriteBounds.size.x > 0f || spriteBounds.size.y > 0f)
            {
                Vector3 centerOffset = spriteBounds.center - transform.position;
                boundsCenter = spawnPos + centerOffset;
                boundsSize = spriteBounds.size;
                return true;
            }
        }

        Sprite targetSprite = overrideSprite != null ? overrideSprite : (sr != null ? sr.sprite : null);
        if (targetSprite != null)
        {
            Vector3 effectiveScale = GetEffectiveWorldScale(scaleMultiplier);
            Bounds localBounds = targetSprite.bounds;
            boundsCenter = new Vector3(
                spawnPos.x + localBounds.center.x * effectiveScale.x,
                spawnPos.y + localBounds.center.y * effectiveScale.y,
                spawnPos.z
            );
            boundsSize = new Vector3(
                Mathf.Abs(localBounds.size.x * effectiveScale.x),
                Mathf.Abs(localBounds.size.y * effectiveScale.y),
                0f
            );
            return boundsSize.x > 0f || boundsSize.y > 0f;
        }

        boundsCenter = spawnPos;
        boundsSize = Vector3.zero;
        return false;
    }

    private Vector3 GetEffectiveWorldScale(float scaleMultiplier)
    {
        float effectiveMultiplier = scaleMultiplier > 0f ? scaleMultiplier : 1f;
        Vector3 baseScale = initialLocalScaleCached ? initialLocalScale : transform.localScale;
        return new Vector3(
            baseScale.x * effectiveMultiplier,
            baseScale.y * effectiveMultiplier,
            baseScale.z * effectiveMultiplier
        );
    }

    private static bool TryGetLocalColliderBounds(
        Collider2D col,
        Sprite overrideSprite,
        out Vector2 localCenter,
        out Vector2 localSize)
    {
        if (overrideSprite != null && col is BoxCollider2D)
        {
            Vector2 spriteSize = overrideSprite.bounds.size;
            localSize = new Vector2(
                Mathf.Max(0.5f, spriteSize.x * 0.75f),
                Mathf.Max(0.5f, spriteSize.y * 0.75f)
            );
            localCenter = overrideSprite.bounds.center;
            return true;
        }

        if (col is BoxCollider2D box)
        {
            localCenter = box.offset;
            localSize = box.size;
            return true;
        }

        if (col is CapsuleCollider2D capsule)
        {
            localCenter = capsule.offset;
            float sizeX = Mathf.Abs(capsule.size.x);
            float sizeY = Mathf.Abs(capsule.size.y);
            localSize = capsule.direction == CapsuleDirection2D.Vertical
                ? new Vector2(sizeX, Mathf.Max(sizeX, sizeY))
                : new Vector2(Mathf.Max(sizeX, sizeY), sizeY);
            return true;
        }

        if (col is CircleCollider2D circle)
        {
            localCenter = circle.offset;
            float diameter = Mathf.Abs(circle.radius) * 2f;
            localSize = new Vector2(diameter, diameter);
            return true;
        }

        if (col is PolygonCollider2D polygon && polygon.pathCount > 0)
        {
            bool hasPoint = false;
            Vector2 min = Vector2.zero;
            Vector2 max = Vector2.zero;

            for (int pathIndex = 0; pathIndex < polygon.pathCount; pathIndex++)
            {
                Vector2[] points = polygon.GetPath(pathIndex);
                if (points == null)
                {
                    continue;
                }

                for (int i = 0; i < points.Length; i++)
                {
                    Vector2 point = points[i];
                    if (!hasPoint)
                    {
                        min = point;
                        max = point;
                        hasPoint = true;
                    }
                    else
                    {
                        min = Vector2.Min(min, point);
                        max = Vector2.Max(max, point);
                    }
                }
            }

            if (hasPoint)
            {
                localCenter = polygon.offset + (min + max) * 0.5f;
                localSize = max - min;
                return true;
            }
        }

        if (col is EdgeCollider2D edge && edge.pointCount > 0)
        {
            Vector2[] points = edge.points;
            Vector2 min = points[0];
            Vector2 max = points[0];
            for (int i = 1; i < points.Length; i++)
            {
                min = Vector2.Min(min, points[i]);
                max = Vector2.Max(max, points[i]);
            }

            localCenter = edge.offset + (min + max) * 0.5f;
            localSize = max - min;
            return true;
        }

        localCenter = Vector2.zero;
        localSize = Vector2.zero;
        return false;
    }

    private void Awake()
    {
        EnsureComponents();
        HideWarningText();
    }

    public void ApplyVisualOverride(Sprite overrideSprite, Material overrideMaterial)
    {
        EnsureComponents();

        if (overrideSprite != null && spriteRenderer != null)
        {
            spriteRenderer.sprite = overrideSprite;

            if (obstacleCollider is BoxCollider2D boxCollider)
            {
                Vector2 spriteSize = overrideSprite.bounds.size;
                boxCollider.size = new Vector2(
                    Mathf.Max(0.5f, spriteSize.x * 0.75f),
                    Mathf.Max(0.5f, spriteSize.y * 0.75f)
                );
                boxCollider.offset = overrideSprite.bounds.center;
            }
        }

        if (overrideMaterial != null && spriteRenderer != null)
        {
            spriteRenderer.sharedMaterial = overrideMaterial;
        }
    }

    public void Initialize(
        MemeSpawnType type,
        float baseMoveSpeed,
        float speedMultiplier,
        Vector2 moveDirection,
        float scaleMultiplier = 1f,
        Action onAttackBegin = null,
        MemePatternData sourcePattern = null,
        bool isPeekRetreat = false,
        float peekInsetDistance = 2.0f,
        float peekHoldDuration = 2.5f,
        bool flipX = false)
    {
        EnsureComponents();

        if (sourcePattern != null)
        {
            SourcePattern = sourcePattern;
        }

        float effectiveSpeedMultiplier = speedMultiplier > 0f ? speedMultiplier : 1f;
        spawnType = type;
        bool healItemMode = IsHealItem;
        bool peekMode = !healItemMode && isPeekRetreat;
        activeMoveSpeed = (healItemMode || peekMode) ? 0f : Mathf.Max(0f, baseMoveSpeed) * effectiveSpeedMultiplier;
        activeScaleMultiplier = scaleMultiplier > 0f ? scaleMultiplier : 1f;
        bool hasExplicitDirection = moveDirection.sqrMagnitude > 0.0001f;
        activeMoveDirection = hasExplicitDirection ? moveDirection.normalized : GetDefaultDirection(spawnType);
        activeTrackingMode = (healItemMode || peekMode) ? TrackingMode.None : (trackingModeOverride ?? TrackingMode.None);
        activeHomingDuration = homingDurationOverride.HasValue
            ? Mathf.Max(0f, homingDurationOverride.Value)
            : 0f;
        activeTurnSpeed = turnSpeedOverride.HasValue
            ? Mathf.Max(0f, turnSpeedOverride.Value)
            : 0f;
        homingElapsed = 0f;

        if (activeTrackingMode != TrackingMode.None)
        {
            EnsureTargetPlayer();

            if (activeTrackingMode == TrackingMode.AimAtPlayerOnSpawn
                && !hasExplicitDirection
                && TryGetDirectionToTarget(out Vector2 aimedDirection))
            {
                activeMoveDirection = aimedDirection;
            }
        }

        onAttackBeginCallback = onAttackBegin;
        isStationaryMode = healItemMode;
        stationaryBasePos = transform.position;
        stationaryLifetime = healItemMode ? SourcePattern.ItemLifetime : 0f;
        stationaryElapsed = 0f;

        isPeekMode = peekMode;
        peekStartPos = transform.position;
        if (peekMode)
        {
            Vector2 peekDir = GetDefaultDirection(spawnType);
            peekTargetPos = peekStartPos + new Vector3(peekDir.x, peekDir.y, 0f) * Mathf.Max(0.1f, peekInsetDistance);
            this.peekHoldDuration = Mathf.Max(0f, peekHoldDuration);
        }
        else
        {
            peekTargetPos = peekStartPos;
            this.peekHoldDuration = 0f;
        }
        peekElapsed = 0f;

        isAttacking = false;
        this.flipX = flipX;

        ApplyFacingAndScale(!healItemMode && this.flipX);

        BeginAttack();
    }

    public void InitializeStationaryItem(
        MemePatternData sourcePattern,
        float lifetimeOverride = -1f,
        Action onSpawned = null)
    {
        EnsureComponents();

        if (sourcePattern != null)
        {
            SourcePattern = sourcePattern;
        }

        activeMoveSpeed = 0f;
        activeTrackingMode = TrackingMode.None;
        activeScaleMultiplier = sourcePattern != null ? sourcePattern.ProjectileScaleMultiplier : 1f;
        isStationaryMode = true;
        isPeekMode = false;
        stationaryBasePos = transform.position;
        stationaryLifetime = lifetimeOverride >= 0f
            ? lifetimeOverride
            : (sourcePattern != null ? sourcePattern.ItemLifetime : 0f);
        stationaryElapsed = 0f;
        onAttackBeginCallback = onSpawned;
        isAttacking = false;
        this.flipX = false;

        ApplyFacingAndScale(false);

        BeginAttack();
    }

    private void ApplyFacingAndScale(bool shouldFlipX)
    {
        if (spriteRenderer != null)
        {
            spriteRenderer.flipX = shouldFlipX;
        }

        ApplyPolygonColliderFlip(shouldFlipX);
        transform.localScale = initialLocalScale * activeScaleMultiplier;
    }

    private void ApplyPolygonColliderFlip(bool shouldFlipX)
    {
        if (!(obstacleCollider is PolygonCollider2D polygon) || polygon.pathCount == 0)
        {
            return;
        }

        if (!polygonPathsCached)
        {
            int pathCount = polygon.pathCount;
            originalPolygonPaths = new Vector2[pathCount][];
            for (int i = 0; i < pathCount; i++)
            {
                originalPolygonPaths[i] = polygon.GetPath(i);
            }

            polygonPathsCached = true;
            polygonColliderFlipped = false;
        }

        if (polygonColliderFlipped == shouldFlipX)
        {
            return;
        }

        if (shouldFlipX)
        {
            if (mirroredPolygonPaths == null)
            {
                int pathCount = originalPolygonPaths.Length;
                mirroredPolygonPaths = new Vector2[pathCount][];
                for (int i = 0; i < pathCount; i++)
                {
                    Vector2[] sourcePath = originalPolygonPaths[i];
                    Vector2[] mirroredPath = new Vector2[sourcePath.Length];
                    for (int j = 0; j < sourcePath.Length; j++)
                    {
                        Vector2 point = sourcePath[j];
                        mirroredPath[j] = new Vector2(-point.x, point.y);
                    }

                    mirroredPolygonPaths[i] = mirroredPath;
                }
            }

            for (int i = 0; i < mirroredPolygonPaths.Length; i++)
            {
                polygon.SetPath(i, mirroredPolygonPaths[i]);
            }
        }
        else
        {
            for (int i = 0; i < originalPolygonPaths.Length; i++)
            {
                polygon.SetPath(i, originalPolygonPaths[i]);
            }
        }

        polygonColliderFlipped = shouldFlipX;
    }

    private void Update()
    {
        if (!isAttacking)
        {
            return;
        }

        UpdateAttackPhase();
    }

    public void PlaySpawnAttackSfx()
    {
        if (SourcePattern == null || SourcePattern.AttackSfx == null || AudioManager.Instance == null)
        {
            return;
        }

        if (SourcePattern.PlayAsShortsTrack)
        {
            AudioManager.Instance.PlayShortsClip(SourcePattern.AttackSfx, SourcePattern.soundVolume);
        }
        else
        {
            AudioManager.Instance.PlaySFX(SourcePattern.AttackSfx, SourcePattern.soundVolume);
        }
    }

    private void BeginAttack()
    {
        if (isAttacking)
        {
            return;
        }

        isAttacking = true;
        HideWarningText();
        spriteRenderer.color = baseColor;

        if (obstacleCollider != null)
        {
            obstacleCollider.enabled = true;
        }

        Action callback = onAttackBeginCallback;
        onAttackBeginCallback = null;
        callback?.Invoke();

        OnAttackStart?.Invoke(this);
        onAttackStart?.Invoke();
    }

    private void UpdateAttackPhase()
    {
        if (isStationaryMode)
        {
            UpdateStationaryPhase();
            return;
        }

        if (isPeekMode)
        {
            UpdatePeekAndRetreatPhase();
            return;
        }

        Vector3 pos = transform.position;

        if (activeMoveDirection.sqrMagnitude < 0.0001f)
        {
            activeMoveDirection = GetDefaultDirection(spawnType);
        }

        if (activeTrackingMode == TrackingMode.HomingForDuration && homingElapsed < activeHomingDuration)
        {
            homingElapsed += Time.deltaTime;
            UpdateHomingDirection(pos);
        }

        pos.x += activeMoveDirection.x * activeMoveSpeed * Time.deltaTime;
        pos.y += activeMoveDirection.y * activeMoveSpeed * Time.deltaTime;
        transform.position = pos;

        float upperLimitY = Mathf.Abs(offScreenMinY);
        if (Mathf.Abs(pos.x) > offScreenLimitX || pos.y < offScreenMinY || pos.y > upperLimitY)
        {
            Destroy(gameObject);
        }
    }

    private void UpdateStationaryPhase()
    {
        stationaryElapsed += Time.deltaTime;

        float bobOffset = Mathf.Sin(stationaryElapsed * StationaryBobSpeed) * StationaryBobAmplitude;
        transform.position = new Vector3(stationaryBasePos.x, stationaryBasePos.y + bobOffset, stationaryBasePos.z);

        if (stationaryLifetime > 0f)
        {
            float remaining = stationaryLifetime - stationaryElapsed;
            if (remaining <= 0f)
            {
                Destroy(gameObject);
                return;
            }

            if (remaining <= StationaryExpireBlinkWindow && spriteRenderer != null)
            {
                Color blinkColor = baseColor;
                blinkColor.a = baseColor.a * (Mathf.PingPong(stationaryElapsed * 10f, 1f) > 0.5f ? 1f : 0.25f);
                spriteRenderer.color = blinkColor;
            }
        }
    }

    private void UpdatePeekAndRetreatPhase()
    {
        peekElapsed += Time.deltaTime;

        // a) Enter: 스폰된 좌/우 화면 끝에서 안쪽으로 peekInsetDistance만큼 부드럽게 진입
        if (peekElapsed < PeekEnterDuration)
        {
            float t = Mathf.Clamp01(peekElapsed / PeekEnterDuration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            transform.position = Vector3.LerpUnclamped(peekStartPos, peekTargetPos, eased);
            return;
        }

        // b) Hold: 진입 위치에서 peekHoldDuration초 동안 정지
        float holdEndTime = PeekEnterDuration + peekHoldDuration;
        if (peekElapsed < holdEndTime)
        {
            transform.position = peekTargetPos;
            return;
        }

        // c) Retreat: 원래 스폰된 화면 바깥 방향으로 빠져나간 뒤 자동 Destroy
        float retreatElapsed = peekElapsed - holdEndTime;
        if (retreatElapsed < PeekRetreatDuration)
        {
            float t = Mathf.Clamp01(retreatElapsed / PeekRetreatDuration);
            float eased = t * t;
            transform.position = Vector3.LerpUnclamped(peekTargetPos, peekStartPos, eased);
            return;
        }

        transform.position = peekStartPos;
        Destroy(gameObject);
    }

    private void UpdateHomingDirection(Vector3 currentPos)
    {
        if (activeTurnSpeed <= 0f)
        {
            return;
        }

        if (targetPlayer == null)
        {
            EnsureTargetPlayer();
        }

        if (targetPlayer == null)
        {
            return;
        }

        Vector2 toTarget = (Vector2)(targetPlayer.position - currentPos);
        if (toTarget.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        Vector2 desiredDirection = toTarget.normalized;
        float currentAngle = Mathf.Atan2(activeMoveDirection.y, activeMoveDirection.x) * Mathf.Rad2Deg;
        float targetAngle = Mathf.Atan2(desiredDirection.y, desiredDirection.x) * Mathf.Rad2Deg;
        Quaternion currentRotation = Quaternion.Euler(0f, 0f, currentAngle);
        Quaternion targetRotation = Quaternion.Euler(0f, 0f, targetAngle);
        Quaternion nextRotation = Quaternion.RotateTowards(currentRotation, targetRotation, activeTurnSpeed * Time.deltaTime);
        Vector3 rotated = nextRotation * Vector3.right;
        if (rotated.sqrMagnitude > 0.0001f)
        {
            activeMoveDirection = new Vector2(rotated.x, rotated.y).normalized;
        }
    }

    private void EnsureTargetPlayer()
    {
        if (targetPlayer != null)
        {
            return;
        }

        PlayerBoxController playerController = FindAnyObjectByType<PlayerBoxController>();
        if (playerController != null)
        {
            targetPlayer = playerController.transform;
            return;
        }

        GameObject taggedPlayer = GameObject.FindGameObjectWithTag("Player");
        if (taggedPlayer != null)
        {
            targetPlayer = taggedPlayer.transform;
        }
    }

    private bool TryGetDirectionToTarget(out Vector2 direction)
    {
        if (targetPlayer != null)
        {
            Vector2 delta = (Vector2)(targetPlayer.position - transform.position);
            if (delta.sqrMagnitude > 0.0001f)
            {
                direction = delta.normalized;
                return true;
            }
        }

        direction = Vector2.zero;
        return false;
    }

    private static Vector2 GetDefaultDirection(MemeSpawnType type)
    {
        switch (type)
        {
            case MemeSpawnType.Left:
                return Vector2.right;

            case MemeSpawnType.Right:
                return Vector2.left;

            case MemeSpawnType.Center:
            default:
                return Vector2.down;
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        TryHandlePlayerHit(other);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        TryHandlePlayerHit(other);
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision != null)
        {
            TryHandlePlayerHit(collision.collider);
        }
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        if (collision != null)
        {
            TryHandlePlayerHit(collision.collider);
        }
    }

    private void TryHandlePlayerHit(Collider2D other)
    {
        if (!isAttacking || other == null)
        {
            return;
        }

        if (!IsPlayerCollider(other))
        {
            return;
        }

        if (IsHealItem)
        {
            isAttacking = false;
            GameManager.Instance?.HealPlayer(SourcePattern.HealAmount, SourcePattern.FullHpBonusScore);
            if (SourcePattern.attackSfx != null)
            {
                AudioManager.Instance?.PlaySFX(SourcePattern.attackSfx, SourcePattern.soundVolume);
            }

            Destroy(gameObject);
            return;
        }

        if (GameManager.Instance != null && (GameManager.Instance.IsGameOver || GameManager.Instance.IsInvincible))
        {
            return;
        }

        string patternName = SourcePattern != null ? SourcePattern.name : "None";
        int listenerCount = OnPlayerHit != null ? OnPlayerHit.GetInvocationList().Length : 0;
        Debug.Log($"[MemeAttackObstacle] 플레이어 충돌 감지! 대상={other.name}(Tag={other.tag}), 출현={spawnType}, 패턴={patternName}, OnPlayerHit구독자={listenerCount}");

        OnPlayerHit?.Invoke(this);
        onPlayerHit?.Invoke();
    }

    private static bool IsPlayerCollider(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            return true;
        }

        return other.GetComponent<PlayerBoxController>() != null
            || other.GetComponentInParent<PlayerBoxController>() != null;
    }

    private void HideWarningText()
    {
        if (warningText != null)
        {
            warningText.gameObject.SetActive(false);
        }
    }

    private void EnsureComponents()
    {
        if (!initialLocalScaleCached)
        {
            initialLocalScale = transform.localScale;
            initialLocalScaleCached = true;
        }

        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
        }

        if (!baseColorCached && spriteRenderer != null)
        {
            baseColor = spriteRenderer.color;
            baseColorCached = true;
        }

        if (obstacleCollider == null)
        {
            obstacleCollider = GetComponent<Collider2D>();
        }
        if (obstacleCollider != null)
        {
            obstacleCollider.isTrigger = true;
        }

        if (rb == null)
        {
            rb = GetComponent<Rigidbody2D>();
        }
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;

        if (warningText == null)
        {
            warningText = GetComponentInChildren<TextMeshPro>(true);
        }
    }
}
