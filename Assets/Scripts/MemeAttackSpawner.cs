using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class MemeAttackSpawner : MonoBehaviour
{
    [Header("Meme Waves (Course Mode)")]
    [Tooltip("등록된 유효한 MemeWaveData들을 점수 해금 조건 및 가중치 셔플백으로 순환 실행합니다.")]
    [SerializeField] private List<MemeWaveData> waves = new List<MemeWaveData>();

    [Header("Score Difficulty Scaling")]
    [Tooltip("점수 상승에 따라 웨이브 휴식 시간 단축 및 이동 속도 배율 상승을 적용합니다.")]
    [SerializeField] private bool enableScoreDifficultyScaling = true;
    [Tooltip("최대 난이도에 도달하는 기준 점수 (0 이하이면 난이도 상승 미적용)")]
    [SerializeField, Min(0)] private int maxDifficultyScore = 5000;
    [Tooltip("점수 상승 시 postWaveDelay가 기본값 대비 줄어드는 최소 비율 (예: 0.4 = 40%까지 단축)")]
    [SerializeField, Range(0.1f, 1f)] private float minPostWaveDelayScale = 0.4f;
    [Tooltip("웨이브 간 휴식 시간(postWaveDelay)의 최소 하한선(초)")]
    [SerializeField, Min(0f)] private float minPostWaveDelay = 0.45f;
    [Tooltip("점수 상승 시 장애물 이동 속도 최대 배율 상한선")]
    [SerializeField, Min(1f)] private float maxDifficultySpeedMultiplier = 1.6f;

    [Header("Timing")]
    [SerializeField] private float initialDelay = 1.5f;
    [Tooltip("false면 1번만 출력합니다. 반복 출력이 필요할 때만 켜세요.")]
    [SerializeField] private bool repeatSpawn = false;

    [Header("Warning Indicator")]
    [Tooltip("비워 두면 기본 '!' 경고 텍스트를 런타임에 생성해 깜빡입니다.")]
    [SerializeField] private GameObject warningPrefab = null;
    [Tooltip("궤적 경고(Trajectory / Both)에 사용할 반투명 띠 프리팹")]
    [SerializeField] private GameObject trajectoryWarningPrefab = null;
    [Tooltip("궤적 경고(WarningTrajectory)의 최소 Y축 두께 하한선 (localScale.y)")]
    [SerializeField, Min(0.01f)] private float minTrajectoryScaleY = 0.15f;
    [Tooltip("궤적 경고(WarningTrajectory)의 최대 Y축 두께 상한선 (localScale.y)")]
    [SerializeField, Min(0.01f)] private float maxTrajectoryScaleY = 2.0f;
    [Tooltip("Left 스폰 시 경고(!)가 표시될 X 월드 좌표")]
    [SerializeField] private float leftWarningX = -3.5f;
    [Tooltip("Right 스폰 시 경고(!)가 표시될 X 월드 좌표")]
    [SerializeField] private float rightWarningX = 3.5f;
    [Tooltip("경고(!)의 Y 좌표 오프셋 (스폰 Y + warningOffsetY)")]
    [SerializeField] private float warningOffsetY = 0.8f;
    [SerializeField, Min(1)] private int warningBlinkCount = 3;
    [SerializeField] private Color warningTextColor = new Color(1f, 0.1f, 0.1f, 1f);
    [SerializeField, Range(0f, 1f)] private float warningTextMinAlpha = 0.15f;
    [SerializeField, Range(0f, 1f)] private float warningTextMaxAlpha = 1f;
    [SerializeField] private float warningFontSize = 26f;
    [SerializeField] private int warningSortingOrder = 16;

    [Header("Spawn Positions (Left / Right)")]
    [SerializeField] private float leftSpawnX = -7.5f;
    [SerializeField] private float rightSpawnX = 7.5f;
    [SerializeField] private float horizontalMinY = -2.6f;
    [SerializeField] private float horizontalMaxY = 1.6f;

    // ponytail: 추후 다중 아이템 종류나 확률 테이블이 필요할 때 별도 ItemSpawner로 분리
    [Header("Heal Item Settings")]
    [Tooltip("점수 마일스톤 도달 시 랜덤으로 1개를 고정형 체력 회복 아이템으로 스폰할 패턴 목록 (isHealItem = true)")]
    [SerializeField] private List<MemePatternData> healItemPatterns = new List<MemePatternData>();
    [Tooltip("체력 회복 아이템이 등장하는 점수 간격 (0 이하이면 비활성)")]
    [SerializeField, Min(0)] private int healScoreInterval = 1000;
    [Tooltip("고정형 회복 아이템 스폰 최소 좌표 (X, Y)")]
    [SerializeField] private Vector2 healSpawnMin = new Vector2(-5.5f, -1.5f);
    [Tooltip("고정형 회복 아이템 스폰 최대 좌표 (X, Y)")]
    [SerializeField] private Vector2 healSpawnMax = new Vector2(5.5f, 1.8f);

    private const string DefaultTrajectoryWarningPrefabPath = "Assets/Prefabs/WarningTrajectory.prefab";
    private const float DefaultWarningDuration = 0.6f;
    private const float TrajectoryLength = 25f;
    private const float TrajectoryDimAlpha = 0.05f;
    private const float ExclamationDimAlpha = 0.1f;
    private const int DefaultTrajectorySortingOrder = 15;
    private const float BurstRandomOffsetRange = 0.45f;
    private const float DefaultDualHeightSeparation = 2.4f;
    private const float DefaultFanSpreadAngle = 45f;

    private struct SpawnShot
    {
        public MemeSpawnType SpawnType;
        public Vector3 SpawnPos;
        public Vector3 WarningPos;
        public Vector2 MoveDirection;
        public bool UseCustomDirection;
        public bool ShowExclamation;
    }

    private readonly List<int> waveShuffleBag = new List<int>();
    private readonly List<int> eligibleWaveIndicesBuffer = new List<int>();
    private readonly HashSet<int> knownUnlockedWaveIndices = new HashSet<int>();
    private readonly List<Coroutine> activeStepCoroutines = new List<Coroutine>();
    private readonly List<GameObject> activeWarningObjects = new List<GameObject>();
    private readonly List<GameObject> activeTrajectoryWarningObjects = new List<GameObject>();
    private readonly List<MemeAttackObstacle> activeHealItems = new List<MemeAttackObstacle>();
    private readonly List<MemePatternData> validHealPatternsBuffer = new List<MemePatternData>();

    private Coroutine spawnRoutine;
    private static Sprite fallbackSquareSprite;
    private int lastSpawnedWaveIndex = -1;
    private float lastWarningSfxTime = -999f;
    private Transform cachedPlayerTransform;
    private int nextHealMilestoneScore = int.MaxValue;

#if UNITY_EDITOR
    private void Reset()
    {
        AutoAssignTrajectoryWarningPrefab();
    }

    private void OnValidate()
    {
        AutoAssignTrajectoryWarningPrefab();
    }

    private void AutoAssignTrajectoryWarningPrefab()
    {
        if (trajectoryWarningPrefab == null)
        {
            trajectoryWarningPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(DefaultTrajectoryWarningPrefabPath);
        }
    }
#endif

    public IReadOnlyList<MemeWaveData> Waves => waves;
    public bool IsWaveModeActive => HasValidWave();
    public float CurrentDifficultyProgress => GetDifficultyProgress();
    public float CurrentDifficultySpeedMultiplier => GetDifficultySpeedMultiplier();
    public float MinTrajectoryScaleY => Mathf.Max(0.01f, minTrajectoryScaleY);
    public float MaxTrajectoryScaleY => Mathf.Max(MinTrajectoryScaleY, maxTrajectoryScaleY);

    private void OnEnable()
    {
        GameManager.OnScoreChanged += HandleScoreChanged;
    }

    private void Start()
    {
        ResetHealMilestone();

        if (GameManager.Instance != null)
        {
            if (GameManager.Instance.IsGameStarted)
            {
                StartSpawning();
            }

            return;
        }

        // GameManager 없이 스포너 단독 테스트 시 자동 스폰 fallback
        StartSpawning();
    }

    public void StartSpawning()
    {
        if (!isActiveAndEnabled || spawnRoutine != null)
        {
            return;
        }

        ClearActiveHealItems();
        ResetHealMilestone();

        if (!HasValidWave())
        {
            Debug.LogWarning("[MemeAttackSpawner] 등록된 유효한 MemeWaveData가 없습니다. 프로젝트 창에서 MemeGame/Meme Wave Data 에셋을 생성해 waves 목록에 등록해 주세요.");
            return;
        }

        spawnRoutine = StartCoroutine(AutoSpawnLoop());
    }

    public void ResetOrderState()
    {
        waveShuffleBag.Clear();
        knownUnlockedWaveIndices.Clear();
        lastSpawnedWaveIndex = -1;
        ClearActiveHealItems();
        ResetHealMilestone();
    }

    public void StopSpawning()
    {
        if (spawnRoutine != null)
        {
            StopCoroutine(spawnRoutine);
            spawnRoutine = null;
        }

        StopActiveStepCoroutines();
        ClearActiveWarning();
        ClearActiveHealItems();
    }

    private void OnDisable()
    {
        GameManager.OnScoreChanged -= HandleScoreChanged;
        StopActiveStepCoroutines();
        ClearActiveWarning();
        ClearActiveHealItems();
    }

    private void OnDestroy()
    {
        GameManager.OnScoreChanged -= HandleScoreChanged;
        StopActiveStepCoroutines();
        ClearActiveWarning();
        ClearActiveHealItems();
    }

    private void ResetHealMilestone()
    {
        nextHealMilestoneScore = healScoreInterval > 0 ? healScoreInterval : int.MaxValue;
    }

    private void HandleScoreChanged(int currentScore)
    {
        if (healScoreInterval <= 0 || healItemPatterns == null || healItemPatterns.Count == 0)
        {
            return;
        }

        if (GameManager.Instance == null || !GameManager.Instance.IsGameStarted || GameManager.Instance.IsGameOver)
        {
            return;
        }

        if (currentScore < nextHealMilestoneScore)
        {
            return;
        }

        while (currentScore >= nextHealMilestoneScore)
        {
            nextHealMilestoneScore += healScoreInterval;
        }

        SpawnStationaryHealItem();
    }

    private void SpawnStationaryHealItem()
    {
        MemePatternData selectedPattern = SelectRandomHealItemPattern();
        if (selectedPattern == null)
        {
            return;
        }

        float minX = Mathf.Min(healSpawnMin.x, healSpawnMax.x);
        float maxX = Mathf.Max(healSpawnMin.x, healSpawnMax.x);
        float minY = Mathf.Min(healSpawnMin.y, healSpawnMax.y);
        float maxY = Mathf.Max(healSpawnMin.y, healSpawnMax.y);
        Vector3 spawnPos = new Vector3(Random.Range(minX, maxX), Random.Range(minY, maxY), 0f);

        MemeAttackObstacle instance = Instantiate(selectedPattern.obstaclePrefab, spawnPos, Quaternion.identity);
        instance.SetSourcePattern(selectedPattern);
        instance.ApplyVisualOverride(selectedPattern.overrideSprite, selectedPattern.overrideMaterial);

        AudioClip spawnSfx = selectedPattern.warningSfx;
        float spawnVolume = selectedPattern.warningSoundVolume;
        instance.InitializeStationaryItem(
            selectedPattern,
            onSpawned: spawnSfx != null ? () => AudioManager.Instance?.PlaySFX(spawnSfx, spawnVolume) : null
        );

        PruneNullHealItems();
        activeHealItems.Add(instance);
    }

    private MemePatternData SelectRandomHealItemPattern()
    {
        validHealPatternsBuffer.Clear();
        if (healItemPatterns == null)
        {
            return null;
        }

        for (int i = 0; i < healItemPatterns.Count; i++)
        {
            MemePatternData candidate = healItemPatterns[i];
            if (candidate != null && candidate.obstaclePrefab != null)
            {
                validHealPatternsBuffer.Add(candidate);
            }
        }

        if (validHealPatternsBuffer.Count == 0)
        {
            return null;
        }

        return validHealPatternsBuffer[Random.Range(0, validHealPatternsBuffer.Count)];
    }

    private void PruneNullHealItems()
    {
        for (int i = activeHealItems.Count - 1; i >= 0; i--)
        {
            if (activeHealItems[i] == null)
            {
                activeHealItems.RemoveAt(i);
            }
        }
    }

    private void ClearActiveHealItems()
    {
        for (int i = 0; i < activeHealItems.Count; i++)
        {
            if (activeHealItems[i] != null)
            {
                Destroy(activeHealItems[i].gameObject);
            }
        }

        activeHealItems.Clear();
    }

    private IEnumerator AutoSpawnLoop()
    {
        if (initialDelay > 0f)
        {
            yield return new WaitForSeconds(initialDelay);
        }

        do
        {
            MemeWaveData wave = SelectNextWave();
            if (wave == null)
            {
                Debug.LogWarning("[MemeAttackSpawner] 등록된 유효한 MemeWaveData가 없어 스폰을 중단합니다.");
                break;
            }

            yield return PlayWaveRoutine(wave);

            if (repeatSpawn)
            {
                float postDelay = GetScaledPostWaveDelay(wave);
                if (postDelay > 0f)
                {
                    yield return new WaitForSeconds(postDelay);
                }
            }
        }
        while (repeatSpawn);

        spawnRoutine = null;
    }

    private IEnumerator PlayWaveRoutine(MemeWaveData wave)
    {
        if (wave == null || wave.steps == null || wave.steps.Count == 0)
        {
            yield break;
        }

        List<MemeWaveData.WaveStep> sortedSteps = new List<MemeWaveData.WaveStep>(wave.steps.Count);
        for (int i = 0; i < wave.steps.Count; i++)
        {
            MemeWaveData.WaveStep step = wave.steps[i];
            if (step != null && step.IsValid)
            {
                sortedSteps.Add(step);
            }
        }

        if (sortedSteps.Count == 0)
        {
            yield break;
        }

        bool mutedMainBgm = false;
        if (wave.MuteMainBgmDuringWave && AudioManager.Instance != null)
        {
            AudioManager.Instance.PauseMainBgmForWave();
            mutedMainBgm = true;
        }
        else if (wave.WaveBgm != null && AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayBgm(wave.WaveBgm);
        }

        sortedSteps.Sort((a, b) => a.EffectiveDelay.CompareTo(b.EffectiveDelay));

        int pendingSteps = sortedSteps.Count;
        float waveElapsed = 0f;

        for (int i = 0; i < sortedSteps.Count; i++)
        {
            MemeWaveData.WaveStep step = sortedSteps[i];
            float targetDelay = step.EffectiveDelay;
            float waitTime = targetDelay - waveElapsed;
            if (waitTime > 0f)
            {
                yield return new WaitForSeconds(waitTime);
                waveElapsed = targetDelay;
            }

            Coroutine stepRoutine = null;
            bool stepCompleted = false;
            stepRoutine = StartCoroutine(ExecuteWaveStep(step, () =>
            {
                stepCompleted = true;
                pendingSteps--;
                if (stepRoutine != null)
                {
                    activeStepCoroutines.Remove(stepRoutine);
                }
            }));

            if (stepRoutine != null && !stepCompleted)
            {
                activeStepCoroutines.Add(stepRoutine);
            }
        }

        while (pendingSteps > 0)
        {
            yield return null;
        }

        if (mutedMainBgm && AudioManager.Instance != null)
        {
            AudioManager.Instance.ResumeMainBgmAfterWave();
        }
        else if (wave.RestoreMainBgmOnEnd && AudioManager.Instance != null)
        {
            AudioManager.Instance.RestoreMainBgm();
        }
    }

    private IEnumerator ExecuteWaveStep(MemeWaveData.WaveStep step, System.Action onCompleted)
    {
        if (step != null && step.IsValid)
        {
            MemePatternData pattern = step.pattern;
            MemeSpawnType spawnType = ResolveWaveStepSpawnType(step);
            if (step.IsPeekRetreat)
            {
                spawnType = ResolveHorizontalSpawnType(spawnType);
            }
            float? overrideY = step.useRandomHeight
                ? (float?)null
                : ResolveNormalizedHeightY(step.height);
            float finalSpeedMultiplier = step.EffectiveSpeedMultiplier * GetDifficultySpeedMultiplier();

            yield return PlayMemeAttackSequence(
                pattern,
                spawnType,
                overrideSide: true,
                overrideY: overrideY,
                speedMultiplier: finalSpeedMultiplier,
                clearAllWarningsOnStart: false,
                trackingModeOverride: step.trackingMode,
                projectileCountOverride: step.EffectiveCount,
                formationOverride: step.formation,
                homingDurationOverride: step.EffectiveHomingDuration,
                turnSpeedOverride: step.EffectiveTurnSpeed,
                spawnIntervalOverride: step.EffectiveSpawnInterval,
                fanSpreadAngleOverride: step.EffectiveFanSpreadAngle,
                isPeekRetreat: step.IsPeekRetreat,
                peekInsetDistance: step.PeekInsetDistance,
                peekHoldDuration: step.PeekHoldDuration,
                flipX: step.FlipX);
        }

        onCompleted?.Invoke();
    }

    private IEnumerator PlayMemeAttackSequence(
        MemePatternData pattern,
        MemeSpawnType spawnType,
        bool overrideSide = false,
        float? overrideY = null,
        float speedMultiplier = 1f,
        bool clearAllWarningsOnStart = true,
        TrackingMode? trackingModeOverride = null,
        int? projectileCountOverride = null,
        MemeFormationType? formationOverride = null,
        float? homingDurationOverride = null,
        float? turnSpeedOverride = null,
        float? spawnIntervalOverride = null,
        float? fanSpreadAngleOverride = null,
        bool isPeekRetreat = false,
        float peekInsetDistance = 2.0f,
        float peekHoldDuration = 2.5f,
        bool flipX = false)
    {
        TrackingMode effectiveTrackingMode = isPeekRetreat
            ? TrackingMode.None
            : (trackingModeOverride ?? TrackingMode.None);
        int effectiveProjectileCount = projectileCountOverride.HasValue
            ? Mathf.Max(1, projectileCountOverride.Value)
            : 1;
        MemeFormationType effectiveFormation = formationOverride ?? MemeFormationType.Single;
        float effectiveSpawnInterval = spawnIntervalOverride.HasValue
            ? Mathf.Max(0f, spawnIntervalOverride.Value)
            : 0f;
        float effectiveFanSpreadAngle = fanSpreadAngleOverride.HasValue
            ? Mathf.Clamp(fanSpreadAngleOverride.Value, 5f, 180f)
            : DefaultFanSpreadAngle;
        bool useStaggeredSpawn = effectiveSpawnInterval > 0f && effectiveProjectileCount > 1;

        List<SpawnShot> shots = new List<SpawnShot>();
        BuildShotPlan(
            pattern,
            spawnType,
            shots,
            overrideSide,
            overrideY,
            effectiveTrackingMode,
            effectiveProjectileCount,
            effectiveFormation,
            effectiveSpawnInterval,
            effectiveFanSpreadAngle);
        if (shots.Count == 0)
        {
            yield break;
        }

        if (useStaggeredSpawn)
        {
            if (clearAllWarningsOnStart)
            {
                ClearActiveWarning();
            }

            int pendingShots = shots.Count;
            for (int i = 0; i < shots.Count; i++)
            {
                SpawnShot shot = shots[i];
                shot.ShowExclamation = true;

                Coroutine shotRoutine = null;
                bool shotCompleted = false;
                shotRoutine = StartCoroutine(SpawnSingleWithWarningRoutine(
                    pattern,
                    shot,
                    effectiveFormation,
                    speedMultiplier,
                    effectiveTrackingMode,
                    trackingModeOverride,
                    homingDurationOverride,
                    turnSpeedOverride,
                    isPeekRetreat,
                    peekInsetDistance,
                    peekHoldDuration,
                    flipX,
                    () =>
                    {
                        shotCompleted = true;
                        pendingShots--;
                        if (shotRoutine != null)
                        {
                            activeStepCoroutines.Remove(shotRoutine);
                        }
                    }));

                if (shotRoutine != null && !shotCompleted)
                {
                    activeStepCoroutines.Add(shotRoutine);
                }

                if (i < shots.Count - 1)
                {
                    yield return new WaitForSeconds(effectiveSpawnInterval);
                }
            }

            while (pendingShots > 0)
            {
                yield return null;
            }

            yield break;
        }

        float effectiveWarningDuration = GetEffectiveWarningDuration(pattern);
        bool hasTrajectoryWarning = effectiveWarningDuration > 0f
            && (pattern.warningStyle == WarningStyle.Trajectory || pattern.warningStyle == WarningStyle.Both);
        if (effectiveWarningDuration > 0f)
        {
            yield return ShowWarningRoutine(
                pattern,
                shots,
                effectiveWarningDuration,
                clearAllWarningsOnStart,
                effectiveTrackingMode,
                isPeekRetreat,
                peekInsetDistance);
        }

        if (effectiveFormation == MemeFormationType.FanSpread
            && effectiveTrackingMode == TrackingMode.AimAtPlayerOnSpawn
            && !hasTrajectoryWarning)
        {
            RefreshFanSpreadAimDirections(pattern, shots, effectiveFanSpreadAngle);
        }

        for (int i = 0; i < shots.Count; i++)
        {
            SpawnShot shot = shots[i];
            if (effectiveTrackingMode == TrackingMode.AimAtPlayerOnSpawn
                && !hasTrajectoryWarning
                && effectiveFormation != MemeFormationType.FanSpread)
            {
                ApplyAimAtPlayerDirection(ref shot);
            }

            SpawnObstacleShot(
                pattern,
                shot,
                playSfx: i == 0,
                speedMultiplier: speedMultiplier,
                trackingModeOverride: trackingModeOverride,
                homingDurationOverride: homingDurationOverride,
                turnSpeedOverride: turnSpeedOverride,
                isPeekRetreat: isPeekRetreat,
                peekInsetDistance: peekInsetDistance,
                peekHoldDuration: peekHoldDuration,
                flipX: flipX);
        }
    }

    private IEnumerator SpawnSingleWithWarningRoutine(
        MemePatternData pattern,
        SpawnShot shot,
        MemeFormationType effectiveFormation,
        float speedMultiplier,
        TrackingMode effectiveTrackingMode,
        TrackingMode? trackingModeOverride,
        float? homingDurationOverride,
        float? turnSpeedOverride,
        bool isPeekRetreat,
        float peekInsetDistance,
        float peekHoldDuration,
        bool flipX,
        System.Action onCompleted)
    {
        if (pattern != null && pattern.obstaclePrefab != null)
        {
            float effectiveWarningDuration = GetEffectiveWarningDuration(pattern);
            bool hasTrajectoryWarning = effectiveWarningDuration > 0f
                && (pattern.warningStyle == WarningStyle.Trajectory || pattern.warningStyle == WarningStyle.Both);

            if (effectiveTrackingMode == TrackingMode.AimAtPlayerOnSpawn
                && effectiveFormation != MemeFormationType.FanSpread)
            {
                ApplyAimAtPlayerDirection(ref shot);
            }

            if (effectiveWarningDuration > 0f)
            {
                List<SpawnShot> singleShotList = new List<SpawnShot>(1) { shot };
                yield return ShowWarningRoutine(
                    pattern,
                    singleShotList,
                    effectiveWarningDuration,
                    clearAllWarningsOnStart: false,
                    effectiveTrackingMode: effectiveTrackingMode,
                    isPeekRetreat: isPeekRetreat,
                    peekInsetDistance: peekInsetDistance);
            }

            if (effectiveTrackingMode == TrackingMode.AimAtPlayerOnSpawn
                && !hasTrajectoryWarning
                && effectiveFormation != MemeFormationType.FanSpread)
            {
                ApplyAimAtPlayerDirection(ref shot);
            }

            SpawnObstacleShot(
                pattern,
                shot,
                playSfx: true,
                speedMultiplier: speedMultiplier,
                trackingModeOverride: trackingModeOverride,
                homingDurationOverride: homingDurationOverride,
                turnSpeedOverride: turnSpeedOverride,
                isPeekRetreat: isPeekRetreat,
                peekInsetDistance: peekInsetDistance,
                peekHoldDuration: peekHoldDuration,
                flipX: flipX);
        }

        onCompleted?.Invoke();
    }

    private void BuildShotPlan(
        MemePatternData pattern,
        MemeSpawnType spawnType,
        List<SpawnShot> results,
        bool overrideSide = false,
        float? overrideY = null,
        TrackingMode? trackingModeOverride = null,
        int? projectileCountOverride = null,
        MemeFormationType? formationOverride = null,
        float? spawnIntervalOverride = null,
        float? fanSpreadAngleOverride = null)
    {
        results.Clear();
        if (pattern == null || pattern.obstaclePrefab == null)
        {
            return;
        }

        TrackingMode effectiveTrackingMode = trackingModeOverride ?? TrackingMode.None;
        int effectiveProjectileCount = projectileCountOverride.HasValue
            ? Mathf.Max(1, projectileCountOverride.Value)
            : 1;
        MemeFormationType effectiveFormation = formationOverride ?? MemeFormationType.Single;
        float effectiveSpawnInterval = spawnIntervalOverride.HasValue
            ? Mathf.Max(0f, spawnIntervalOverride.Value)
            : 0f;
        bool useStaggeredSpawn = effectiveSpawnInterval > 0f && effectiveProjectileCount > 1;

        switch (effectiveFormation)
        {
            case MemeFormationType.DualOpposite:
                BuildDualOppositePlan(results, effectiveProjectileCount, overrideY);
                break;

            case MemeFormationType.DualParallel:
                BuildDualParallelPlan(spawnType, results, effectiveProjectileCount, overrideY);
                break;

            case MemeFormationType.FanSpread:
                BuildFanSpreadPlan(spawnType, results, overrideY, effectiveTrackingMode, effectiveProjectileCount, fanSpreadAngleOverride);
                break;

            case MemeFormationType.Single:
            default:
            {
                ResolveDefaultPositions(spawnType, out Vector3 spawnPos, out Vector3 warningPos, overrideY);
                for (int i = 0; i < effectiveProjectileCount; i++)
                {
                    Vector3 shotSpawnPos = spawnPos;
                    Vector3 shotWarningPos = warningPos;
                    bool showExclamation = useStaggeredSpawn || i == 0;

                    if (i > 0 && !overrideY.HasValue)
                    {
                        shotSpawnPos = ApplyBurstOffset(spawnPos, spawnType);
                        shotWarningPos = ResolveWarningPositionForSpawn(shotSpawnPos, spawnType);
                        showExclamation = true;
                    }

                    results.Add(new SpawnShot
                    {
                        SpawnType = spawnType,
                        SpawnPos = shotSpawnPos,
                        WarningPos = shotWarningPos,
                        MoveDirection = Vector2.zero,
                        UseCustomDirection = false,
                        ShowExclamation = showExclamation
                    });
                }
                break;
            }
        }

        if (effectiveTrackingMode == TrackingMode.AimAtPlayerOnSpawn && effectiveFormation != MemeFormationType.FanSpread)
        {
            for (int i = 0; i < results.Count; i++)
            {
                SpawnShot shot = results[i];
                ApplyAimAtPlayerDirection(ref shot);
                results[i] = shot;
            }
        }
    }

    private void BuildDualOppositePlan(List<SpawnShot> results, int count, float? overrideY = null)
    {
        int shotCount = Mathf.Max(1, count);
        float separation = DefaultDualHeightSeparation;
        float leftY = 0f;
        float rightY = 0f;

        for (int i = 0; i < shotCount; i++)
        {
            if (i % 2 == 0)
            {
                ResolveDualHeights(separation, out float lowerY, out float upperY, overrideY);
                bool leftIsLower = Random.value < 0.5f;
                leftY = leftIsLower ? lowerY : upperY;
                rightY = leftIsLower ? upperY : lowerY;

                results.Add(new SpawnShot
                {
                    SpawnType = MemeSpawnType.Left,
                    SpawnPos = new Vector3(leftSpawnX, leftY, 0f),
                    WarningPos = new Vector3(leftWarningX, leftY + warningOffsetY, 0f),
                    MoveDirection = Vector2.zero,
                    UseCustomDirection = false,
                    ShowExclamation = true
                });
            }
            else
            {
                results.Add(new SpawnShot
                {
                    SpawnType = MemeSpawnType.Right,
                    SpawnPos = new Vector3(rightSpawnX, rightY, 0f),
                    WarningPos = new Vector3(rightWarningX, rightY + warningOffsetY, 0f),
                    MoveDirection = Vector2.zero,
                    UseCustomDirection = false,
                    ShowExclamation = true
                });
            }
        }
    }

    private void BuildDualParallelPlan(MemeSpawnType spawnType, List<SpawnShot> results, int count, float? overrideY = null)
    {
        int shotCount = Mathf.Max(1, count);
        MemeSpawnType horizontalType = ResolveHorizontalSpawnType(spawnType);
        float separation = DefaultDualHeightSeparation;

        float spawnX = horizontalType == MemeSpawnType.Left ? leftSpawnX : rightSpawnX;
        float warningX = horizontalType == MemeSpawnType.Left ? leftWarningX : rightWarningX;
        float lowerY = 0f;
        float upperY = 0f;

        for (int i = 0; i < shotCount; i++)
        {
            if (i % 2 == 0)
            {
                ResolveDualHeights(separation, out lowerY, out upperY, overrideY);
            }

            float shotY = i % 2 == 0 ? lowerY : upperY;
            results.Add(new SpawnShot
            {
                SpawnType = horizontalType,
                SpawnPos = new Vector3(spawnX, shotY, 0f),
                WarningPos = new Vector3(warningX, shotY + warningOffsetY, 0f),
                MoveDirection = Vector2.zero,
                UseCustomDirection = false,
                ShowExclamation = true
            });
        }
    }

    private void BuildFanSpreadPlan(
        MemeSpawnType spawnType,
        List<SpawnShot> results,
        float? overrideY = null,
        TrackingMode? trackingModeOverride = null,
        int? projectileCountOverride = null,
        float? fanSpreadAngleOverride = null)
    {
        ResolveDefaultPositions(spawnType, out Vector3 spawnPos, out Vector3 warningPos, overrideY);

        TrackingMode effectiveTrackingMode = trackingModeOverride ?? TrackingMode.None;
        Vector2 baseDirection = GetBaseDirection(spawnType);
        if (effectiveTrackingMode == TrackingMode.AimAtPlayerOnSpawn
            && TryGetAimDirectionToPlayer(spawnPos, out Vector2 aimedDirection))
        {
            baseDirection = aimedDirection;
        }
        float baseAngleDeg = Mathf.Atan2(baseDirection.y, baseDirection.x) * Mathf.Rad2Deg;
        int count = projectileCountOverride.HasValue
            ? Mathf.Max(1, projectileCountOverride.Value)
            : 1;
        float totalFanAngle = fanSpreadAngleOverride.HasValue
            ? Mathf.Clamp(fanSpreadAngleOverride.Value, 5f, 180f)
            : DefaultFanSpreadAngle;
        float halfFanAngle = totalFanAngle * 0.5f;

        for (int i = 0; i < count; i++)
        {
            float angleOffset = count == 1
                ? 0f
                : Mathf.Lerp(-halfFanAngle, halfFanAngle, (float)i / (count - 1));
            float angleRad = (baseAngleDeg + angleOffset) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(angleRad), Mathf.Sin(angleRad));

            results.Add(new SpawnShot
            {
                SpawnType = spawnType,
                SpawnPos = spawnPos,
                WarningPos = warningPos,
                MoveDirection = dir,
                UseCustomDirection = true,
                ShowExclamation = i == 0
            });
        }
    }

    private void RefreshFanSpreadAimDirections(MemePatternData pattern, List<SpawnShot> shots, float? fanSpreadAngleOverride = null)
    {
        if (pattern == null || shots == null || shots.Count == 0)
        {
            return;
        }

        Vector3 originPos = shots[0].SpawnPos;
        if (!TryGetAimDirectionToPlayer(originPos, out Vector2 aimedDirection))
        {
            return;
        }

        float baseAngleDeg = Mathf.Atan2(aimedDirection.y, aimedDirection.x) * Mathf.Rad2Deg;
        int count = shots.Count;
        float totalFanAngle = fanSpreadAngleOverride.HasValue
            ? Mathf.Clamp(fanSpreadAngleOverride.Value, 5f, 180f)
            : DefaultFanSpreadAngle;
        float halfFanAngle = totalFanAngle * 0.5f;

        for (int i = 0; i < count; i++)
        {
            float angleOffset = count == 1
                ? 0f
                : Mathf.Lerp(-halfFanAngle, halfFanAngle, (float)i / (count - 1));
            float angleRad = (baseAngleDeg + angleOffset) * Mathf.Deg2Rad;
            SpawnShot shot = shots[i];
            shot.MoveDirection = new Vector2(Mathf.Cos(angleRad), Mathf.Sin(angleRad));
            shot.UseCustomDirection = true;
            shots[i] = shot;
        }
    }

    private Vector3 ResolveWarningPositionForSpawn(Vector3 spawnPos, MemeSpawnType spawnType)
    {
        switch (spawnType)
        {
            case MemeSpawnType.Left:
                return new Vector3(leftWarningX, spawnPos.y + warningOffsetY, 0f);

            case MemeSpawnType.Right:
                return new Vector3(rightWarningX, spawnPos.y + warningOffsetY, 0f);

            case MemeSpawnType.Center:
            default:
                return new Vector3(spawnPos.x, spawnPos.y + warningOffsetY, 0f);
        }
    }

    private void ResolveDualHeights(float separation, out float lowerY, out float upperY, float? overrideCenterY = null)
    {
        float minY = Mathf.Min(horizontalMinY, horizontalMaxY);
        float maxY = Mathf.Max(horizontalMinY, horizontalMaxY);
        float maxLowerY = Mathf.Max(minY, maxY - separation);
        if (overrideCenterY.HasValue)
        {
            lowerY = Mathf.Clamp(overrideCenterY.Value - separation * 0.5f, minY, maxLowerY);
        }
        else
        {
            lowerY = Random.Range(minY, maxLowerY);
        }

        upperY = lowerY + separation;
    }

    private MemeSpawnType ResolveHorizontalSpawnType(MemeSpawnType requestedType)
    {
        if (requestedType == MemeSpawnType.Left || requestedType == MemeSpawnType.Right)
        {
            return requestedType;
        }

        return Random.value < 0.5f ? MemeSpawnType.Left : MemeSpawnType.Right;
    }

    private static Vector2 GetBaseDirection(MemeSpawnType spawnType)
    {
        switch (spawnType)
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

    private Vector3 ApplyBurstOffset(Vector3 basePos, MemeSpawnType spawnType)
    {
        if (spawnType == MemeSpawnType.Center)
        {
            float offsetX = Random.Range(-BurstRandomOffsetRange, BurstRandomOffsetRange);
            return new Vector3(basePos.x + offsetX, basePos.y, basePos.z);
        }

        float minY = Mathf.Min(horizontalMinY, horizontalMaxY);
        float maxY = Mathf.Max(horizontalMinY, horizontalMaxY);
        float offsetY = Random.Range(-BurstRandomOffsetRange, BurstRandomOffsetRange);
        float clampedY = Mathf.Clamp(basePos.y + offsetY, minY, maxY);
        return new Vector3(basePos.x, clampedY, basePos.z);
    }

    private void SpawnObstacleShot(
        MemePatternData pattern,
        SpawnShot shot,
        bool playSfx,
        float speedMultiplier = 1f,
        TrackingMode? trackingModeOverride = null,
        float? homingDurationOverride = null,
        float? turnSpeedOverride = null,
        bool isPeekRetreat = false,
        float peekInsetDistance = 2.0f,
        float peekHoldDuration = 2.5f,
        bool flipX = false)
    {
        MemeAttackObstacle instance = Instantiate(pattern.obstaclePrefab, shot.SpawnPos, Quaternion.identity);
        instance.SetSourcePattern(pattern);
        instance.SetTargetPlayer(ResolvePlayerTransform());
        instance.SetTrackingModeOverride(trackingModeOverride, homingDurationOverride, turnSpeedOverride);
        instance.ApplyVisualOverride(pattern.overrideSprite, pattern.overrideMaterial);

        System.Action onAttackBegin = playSfx
            ? (System.Action)instance.PlaySpawnAttackSfx
            : null;

        MemeSpawnType effectiveSpawnType = isPeekRetreat
            ? ResolveHorizontalSpawnType(shot.SpawnType)
            : shot.SpawnType;

        instance.Initialize(
            effectiveSpawnType,
            pattern.moveSpeed,
            speedMultiplier,
            shot.UseCustomDirection ? shot.MoveDirection : Vector2.zero,
            pattern.ProjectileScaleMultiplier,
            onAttackBegin: onAttackBegin,
            sourcePattern: pattern,
            isPeekRetreat: isPeekRetreat,
            peekInsetDistance: peekInsetDistance,
            peekHoldDuration: peekHoldDuration,
            flipX: flipX
        );
    }

    private Transform ResolvePlayerTransform()
    {
        if (cachedPlayerTransform != null)
        {
            return cachedPlayerTransform;
        }

        PlayerBoxController playerController = FindAnyObjectByType<PlayerBoxController>();
        if (playerController != null)
        {
            cachedPlayerTransform = playerController.transform;
            return cachedPlayerTransform;
        }

        GameObject taggedPlayer = GameObject.FindGameObjectWithTag("Player");
        if (taggedPlayer != null)
        {
            cachedPlayerTransform = taggedPlayer.transform;
            return cachedPlayerTransform;
        }

        return null;
    }

    private bool TryGetAimDirectionToPlayer(Vector3 originPos, out Vector2 direction)
    {
        Transform playerTransform = ResolvePlayerTransform();
        if (playerTransform != null)
        {
            Vector2 delta = (Vector2)(playerTransform.position - originPos);
            if (delta.sqrMagnitude > 0.0001f)
            {
                direction = delta.normalized;
                return true;
            }
        }

        direction = Vector2.zero;
        return false;
    }

    private void ApplyAimAtPlayerDirection(ref SpawnShot shot)
    {
        if (TryGetAimDirectionToPlayer(shot.SpawnPos, out Vector2 aimedDirection))
        {
            shot.MoveDirection = aimedDirection;
            shot.UseCustomDirection = true;
        }
    }

    private float GetEffectiveWarningDuration(MemePatternData pattern)
    {
        if (pattern != null && pattern.warningDuration > 0f)
        {
            return pattern.warningDuration;
        }

        return DefaultWarningDuration;
    }

    private IEnumerator ShowWarningRoutine(
        MemePatternData pattern,
        List<SpawnShot> shots,
        float duration,
        bool clearAllWarningsOnStart = true,
        TrackingMode effectiveTrackingMode = TrackingMode.None,
        bool isPeekRetreat = false,
        float peekInsetDistance = 2.0f)
    {
        if (clearAllWarningsOnStart)
        {
            ClearActiveWarning();
        }

        if (!Mathf.Approximately(lastWarningSfxTime, Time.time))
        {
            lastWarningSfxTime = Time.time;
            if (pattern != null && pattern.warningSfx != null)
            {
                AudioManager.Instance?.PlaySFX(pattern.warningSfx, pattern.warningSoundVolume);
            }
            else
            {
                AudioManager.Instance?.PlayWarningSFX();
            }
        }

        WarningStyle warningStyle = pattern != null ? pattern.warningStyle : WarningStyle.Trajectory;
        bool showExclamation = warningStyle == WarningStyle.Exclamation || warningStyle == WarningStyle.Both;
        bool showTrajectory = warningStyle == WarningStyle.Trajectory || warningStyle == WarningStyle.Both;

        List<GameObject> localWarningObjects = showExclamation ? new List<GameObject>(shots.Count) : null;
        List<TMP_Text[]> warningTextsList = showExclamation ? new List<TMP_Text[]>(shots.Count) : null;
        List<SpriteRenderer[]> warningSpritesList = showExclamation ? new List<SpriteRenderer[]>(shots.Count) : null;
        if (showExclamation)
        {
            for (int i = 0; i < shots.Count; i++)
            {
                if (!shots[i].ShowExclamation)
                {
                    continue;
                }

                GameObject warningObj;
                if (warningPrefab != null)
                {
                    warningObj = Instantiate(warningPrefab, shots[i].WarningPos, Quaternion.identity);
                    if (!warningObj.activeSelf)
                    {
                        warningObj.SetActive(true);
                    }
                    warningObj.transform.position = shots[i].WarningPos;
                }
                else
                {
                    TextMeshPro runtimeWarningText = CreateRuntimeWarningMark(shots[i].WarningPos, pattern != null ? pattern.obstaclePrefab : null);
                    warningObj = runtimeWarningText.gameObject;
                }

                if (warningObj != null)
                {
                    localWarningObjects.Add(warningObj);
                    activeWarningObjects.Add(warningObj);
                    warningTextsList.Add(warningObj.GetComponentsInChildren<TMP_Text>(true));
                    warningSpritesList.Add(warningObj.GetComponentsInChildren<SpriteRenderer>(true));
                }
            }
        }

        List<GameObject> localTrajectoryObjects = showTrajectory ? new List<GameObject>(shots.Count) : null;
        List<Vector3> trajectoryOrigins = showTrajectory ? new List<Vector3>(shots.Count) : null;
        List<float> trajectoryScaleYs = showTrajectory ? new List<float>(shots.Count) : null;
        List<SpriteRenderer> trajectoryRenderers = showTrajectory ? new List<SpriteRenderer>(shots.Count) : null;
        Color trajectoryBaseColor = pattern != null ? pattern.trajectoryColor : new Color(0f, 1f, 1f, 0.35f);
        int blinkCount = Mathf.Max(1, pattern != null ? pattern.blinkCount : warningBlinkCount);
        if (showTrajectory)
        {
            for (int i = 0; i < shots.Count; i++)
            {
                SpriteRenderer sr = CreateTrajectoryWarning(
                    pattern,
                    shots[i],
                    trajectoryBaseColor,
                    out GameObject trajectoryObj,
                    out Vector3 referenceCenter,
                    out float trajectoryScaleY,
                    isPeekRetreat,
                    peekInsetDistance);
                if (trajectoryObj != null)
                {
                    localTrajectoryObjects.Add(trajectoryObj);
                    trajectoryOrigins.Add(referenceCenter);
                    trajectoryScaleYs.Add(trajectoryScaleY);
                }
                if (sr != null)
                {
                    trajectoryRenderers.Add(sr);
                }
            }
        }

        float elapsed = 0f;

        while (elapsed < duration)
        {
            float cycleProgress = Mathf.Repeat((elapsed / duration) * blinkCount, 1f);
            bool isVisiblePhase = cycleProgress < 0.5f;

            if (showTrajectory && effectiveTrackingMode == TrackingMode.HomingForDuration && localTrajectoryObjects != null)
            {
                Transform playerTransform = ResolvePlayerTransform();
                if (playerTransform != null)
                {
                    for (int i = 0; i < localTrajectoryObjects.Count; i++)
                    {
                        GameObject trajectoryObj = localTrajectoryObjects[i];
                        if (trajectoryObj == null)
                        {
                            continue;
                        }

                        Vector3 origin = trajectoryOrigins[i];
                        Vector2 toPlayer = (Vector2)(playerTransform.position - origin);
                        if (toPlayer.sqrMagnitude <= 0.0001f)
                        {
                            continue;
                        }

                        Vector2 dir = toPlayer.normalized;
                        float angleDeg = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                        Vector3 centerPos = origin + new Vector3(dir.x, dir.y, 0f) * (TrajectoryLength * 0.5f);
                        ApplyTrajectoryTransform(trajectoryObj.transform, centerPos, angleDeg, TrajectoryLength, trajectoryScaleYs[i]);
                    }
                }
            }

            if (trajectoryRenderers != null)
            {
                Color color = trajectoryBaseColor;
                color.a = isVisiblePhase ? trajectoryBaseColor.a : TrajectoryDimAlpha;
                for (int i = 0; i < trajectoryRenderers.Count; i++)
                {
                    if (trajectoryRenderers[i] != null)
                    {
                        trajectoryRenderers[i].color = color;
                    }
                }
            }

            if (showExclamation)
            {
                for (int i = 0; i < localWarningObjects.Count; i++)
                {
                    GameObject warningObj = localWarningObjects[i];
                    if (warningObj != null)
                    {
                        ApplyExclamationBlinkState(warningObj, warningTextsList[i], warningSpritesList[i], isVisiblePhase);
                    }
                }
            }

            elapsed += Time.deltaTime;
            yield return null;
        }

        ReleaseWarningObjects(localWarningObjects, localTrajectoryObjects);
    }

    private static void ApplyExclamationBlinkState(
        GameObject warningObject,
        TMP_Text[] warningTexts,
        SpriteRenderer[] warningSprites,
        bool isVisible)
    {
        bool hasAlphaControlledComponent = false;
        float targetAlpha = isVisible ? 1f : ExclamationDimAlpha;

        if (warningTexts != null && warningTexts.Length > 0)
        {
            hasAlphaControlledComponent = true;
            for (int i = 0; i < warningTexts.Length; i++)
            {
                TMP_Text tmp = warningTexts[i];
                if (tmp == null)
                {
                    continue;
                }

                Color color = tmp.color;
                color.a = targetAlpha;
                tmp.color = color;
            }
        }

        if (warningSprites != null && warningSprites.Length > 0)
        {
            hasAlphaControlledComponent = true;
            for (int i = 0; i < warningSprites.Length; i++)
            {
                SpriteRenderer sr = warningSprites[i];
                if (sr == null)
                {
                    continue;
                }

                Color color = sr.color;
                color.a = targetAlpha;
                sr.color = color;
            }
        }

        if (!hasAlphaControlledComponent && warningObject != null && warningObject.activeSelf != isVisible)
        {
            warningObject.SetActive(isVisible);
        }
    }

    private SpriteRenderer CreateTrajectoryWarning(
        MemePatternData pattern,
        SpawnShot shot,
        Color baseColor,
        out GameObject trajectoryObj,
        out Vector3 referenceCenter,
        out float trajectoryScaleY,
        bool isPeekRetreat = false,
        float peekInsetDistance = 2.0f)
    {
        bool hasCustomDirection = shot.UseCustomDirection && shot.MoveDirection.sqrMagnitude > 0.0001f;
        trajectoryScaleY = CalculateTrajectoryScaleY(pattern, shot, out referenceCenter);

        Vector3 trajectoryPos;
        float trajectoryAngleDeg;
        float trajectoryLength = TrajectoryLength;

        if (isPeekRetreat)
        {
            Vector2 dir = GetBaseDirection(ResolveHorizontalSpawnType(shot.SpawnType));
            trajectoryLength = Mathf.Max(0.5f, peekInsetDistance);
            trajectoryAngleDeg = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            trajectoryPos = referenceCenter + new Vector3(dir.x, dir.y, 0f) * (trajectoryLength * 0.5f);
        }
        else if (hasCustomDirection)
        {
            Vector2 dir = shot.MoveDirection.normalized;
            trajectoryAngleDeg = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            trajectoryPos = referenceCenter + new Vector3(dir.x, dir.y, 0f) * (TrajectoryLength * 0.5f);
        }
        else if (shot.SpawnType == MemeSpawnType.Center)
        {
            trajectoryPos = new Vector3(referenceCenter.x, 0f, 0f);
            trajectoryAngleDeg = -90f;
        }
        else
        {
            trajectoryPos = new Vector3(0f, referenceCenter.y, 0f);
            trajectoryAngleDeg = 0f;
        }

        Quaternion trajectoryRotation = Quaternion.Euler(0f, 0f, trajectoryAngleDeg);

        if (trajectoryWarningPrefab != null)
        {
            trajectoryObj = Instantiate(trajectoryWarningPrefab, trajectoryPos, trajectoryRotation);
            if (!trajectoryObj.activeSelf)
            {
                trajectoryObj.SetActive(true);
            }
        }
        else
        {
            trajectoryObj = new GameObject("WarningTrajectory");
            SpriteRenderer fallbackRenderer = trajectoryObj.AddComponent<SpriteRenderer>();
            fallbackRenderer.sprite = GetFallbackSquareSprite();
            fallbackRenderer.sortingOrder = DefaultTrajectorySortingOrder;
        }

        ApplyTrajectoryTransform(trajectoryObj.transform, trajectoryPos, trajectoryAngleDeg, trajectoryLength, trajectoryScaleY);
        activeTrajectoryWarningObjects.Add(trajectoryObj);

        SpriteRenderer sr = trajectoryObj.GetComponentInChildren<SpriteRenderer>();
        if (sr != null)
        {
            sr.color = baseColor;
        }

        return sr;
    }

    private float CalculateTrajectoryScaleY(MemePatternData pattern, SpawnShot shot, out Vector3 referenceCenter)
    {
        referenceCenter = shot.SpawnPos;
        float minScaleY = MinTrajectoryScaleY;
        float maxScaleY = MaxTrajectoryScaleY;
        float rawThickness = minScaleY;

        if (pattern != null && pattern.obstaclePrefab != null
            && pattern.obstaclePrefab.TryGetTrajectoryBounds(
                shot.SpawnPos,
                pattern.ProjectileScaleMultiplier,
                pattern.overrideSprite,
                out Vector3 boundsCenter,
                out Vector3 boundsSize))
        {
            referenceCenter = boundsCenter;
            if (boundsSize.y > 0f)
            {
                rawThickness = boundsSize.y;
            }
        }

        return Mathf.Clamp(rawThickness, minScaleY, maxScaleY);
    }

    private void ApplyTrajectoryTransform(
        Transform trajectoryTransform,
        Vector3 position,
        float angleDeg,
        float length,
        float scaleY)
    {
        if (trajectoryTransform == null)
        {
            return;
        }

        float minScaleY = MinTrajectoryScaleY;
        float maxScaleY = MaxTrajectoryScaleY;
        float effectiveLength = Mathf.Max(0.01f, length);
        float effectiveScaleY = Mathf.Clamp(scaleY, minScaleY, maxScaleY);
        trajectoryTransform.position = position;
        trajectoryTransform.rotation = Quaternion.Euler(0f, 0f, angleDeg);
        trajectoryTransform.localScale = new Vector3(effectiveLength, effectiveScaleY, 1f);
    }

    private static Sprite GetFallbackSquareSprite()
    {
        if (fallbackSquareSprite == null)
        {
            Texture2D tex = Texture2D.whiteTexture;
            fallbackSquareSprite = Sprite.Create(
                tex,
                new Rect(0f, 0f, tex.width, tex.height),
                new Vector2(0.5f, 0.5f),
                tex.width
            );
        }

        return fallbackSquareSprite;
    }

    private TextMeshPro CreateRuntimeWarningMark(Vector3 warningPos, MemeAttackObstacle obstaclePrefab)
    {
        GameObject warningObj = new GameObject("WarningMark");
        warningObj.transform.position = warningPos;

        TextMeshPro warningText = warningObj.AddComponent<TextMeshPro>();
        warningText.text = "!";
        warningText.fontSize = warningFontSize;
        warningText.fontStyle = FontStyles.Bold;
        warningText.color = warningTextColor;
        warningText.alignment = TextAlignmentOptions.Center;
        warningText.textWrappingMode = TextWrappingModes.NoWrap;
        warningText.overflowMode = TextOverflowModes.Overflow;
        warningText.rectTransform.sizeDelta = new Vector2(3f, 3f);
        warningText.sortingOrder = warningSortingOrder;

        if (obstaclePrefab != null && obstaclePrefab.WarningText != null && obstaclePrefab.WarningText.font != null)
        {
            warningText.font = obstaclePrefab.WarningText.font;
        }

        return warningText;
    }

    private void ReleaseWarningObjects(List<GameObject> warningObjects, List<GameObject> trajectoryObjects)
    {
        if (warningObjects != null)
        {
            for (int i = 0; i < warningObjects.Count; i++)
            {
                GameObject obj = warningObjects[i];
                if (obj != null)
                {
                    activeWarningObjects.Remove(obj);
                    Destroy(obj);
                }
            }
        }

        if (trajectoryObjects != null)
        {
            for (int i = 0; i < trajectoryObjects.Count; i++)
            {
                GameObject obj = trajectoryObjects[i];
                if (obj != null)
                {
                    activeTrajectoryWarningObjects.Remove(obj);
                    Destroy(obj);
                }
            }
        }
    }

    private void StopActiveStepCoroutines()
    {
        for (int i = 0; i < activeStepCoroutines.Count; i++)
        {
            if (activeStepCoroutines[i] != null)
            {
                StopCoroutine(activeStepCoroutines[i]);
            }
        }

        activeStepCoroutines.Clear();
    }

    private void ClearActiveWarning()
    {
        for (int i = 0; i < activeWarningObjects.Count; i++)
        {
            if (activeWarningObjects[i] != null)
            {
                Destroy(activeWarningObjects[i]);
            }
        }
        activeWarningObjects.Clear();

        for (int i = 0; i < activeTrajectoryWarningObjects.Count; i++)
        {
            if (activeTrajectoryWarningObjects[i] != null)
            {
                Destroy(activeTrajectoryWarningObjects[i]);
            }
        }
        activeTrajectoryWarningObjects.Clear();
    }

    private bool HasValidWave()
    {
        if (waves == null || waves.Count == 0)
        {
            return false;
        }

        for (int i = 0; i < waves.Count; i++)
        {
            if (IsValidWaveIndex(i))
            {
                return true;
            }
        }

        return false;
    }

    private bool IsValidWaveIndex(int index)
    {
        return waves != null
            && index >= 0
            && index < waves.Count
            && waves[index] != null
            && waves[index].HasValidStep();
    }

    private int GetCurrentDifficultyScore()
    {
        if (GameManager.Instance != null)
        {
            return Mathf.Max(0, GameManager.Instance.Score);
        }

        return 0;
    }

    private float GetDifficultyProgress()
    {
        if (!enableScoreDifficultyScaling || maxDifficultyScore <= 0)
        {
            return 0f;
        }

        return Mathf.Clamp01((float)GetCurrentDifficultyScore() / maxDifficultyScore);
    }

    private float GetDifficultySpeedMultiplier()
    {
        if (!enableScoreDifficultyScaling || maxDifficultyScore <= 0)
        {
            return 1f;
        }

        float upperBound = Mathf.Max(1f, maxDifficultySpeedMultiplier);
        return Mathf.Lerp(1f, upperBound, GetDifficultyProgress());
    }

    private float GetScaledPostWaveDelay(MemeWaveData wave)
    {
        if (wave == null)
        {
            return 0f;
        }

        float baseDelay = Mathf.Max(0f, wave.postWaveDelay);
        if (baseDelay <= 0f)
        {
            return 0f;
        }

        if (!enableScoreDifficultyScaling || maxDifficultyScore <= 0)
        {
            return baseDelay;
        }

        float t = GetDifficultyProgress();
        float delayScale = Mathf.Lerp(1f, Mathf.Clamp(minPostWaveDelayScale, 0.1f, 1f), t);
        float scaledDelay = baseDelay * delayScale;
        float floorDelay = Mathf.Min(baseDelay, Mathf.Max(0f, minPostWaveDelay));
        return Mathf.Max(floorDelay, scaledDelay);
    }

    private MemeWaveData SelectNextWave()
    {
        int currentScore = GetCurrentDifficultyScore();
        CollectEligibleWaveIndices(currentScore);
        if (eligibleWaveIndicesBuffer.Count == 0)
        {
            return null;
        }

        int selectedIndex = SelectWaveShuffleBagIndex();
        if (!IsValidWaveIndex(selectedIndex))
        {
            return null;
        }

        return waves[selectedIndex];
    }

    private void CollectEligibleWaveIndices(int currentScore)
    {
        eligibleWaveIndicesBuffer.Clear();
        if (waves == null || waves.Count == 0)
        {
            return;
        }

        int lowestUnlockScore = int.MaxValue;
        for (int i = 0; i < waves.Count; i++)
        {
            if (!IsValidWaveIndex(i))
            {
                continue;
            }

            int unlockScore = Mathf.Max(0, waves[i].minUnlockScore);
            if (unlockScore < lowestUnlockScore)
            {
                lowestUnlockScore = unlockScore;
            }

            if (unlockScore <= currentScore)
            {
                eligibleWaveIndicesBuffer.Add(i);
            }
        }

        // 모든 유효 웨이브의 minUnlockScore가 현재 점수보다 높을 경우 가장 낮은 해금 점수의 웨이브로 폴백
        if (eligibleWaveIndicesBuffer.Count == 0 && lowestUnlockScore < int.MaxValue)
        {
            for (int i = 0; i < waves.Count; i++)
            {
                if (IsValidWaveIndex(i) && Mathf.Max(0, waves[i].minUnlockScore) == lowestUnlockScore)
                {
                    eligibleWaveIndicesBuffer.Add(i);
                }
            }
        }
    }

    private int SelectWaveShuffleBagIndex()
    {
        for (int i = waveShuffleBag.Count - 1; i >= 0; i--)
        {
            int idx = waveShuffleBag[i];
            if (!IsValidWaveIndex(idx) || !eligibleWaveIndicesBuffer.Contains(idx))
            {
                waveShuffleBag.RemoveAt(i);
            }
        }

        // 점수 상승으로 새로 해금된 웨이브가 있다면 현재 셔플백에 즉시 편입
        if (waveShuffleBag.Count > 0)
        {
            float minWeight = GetMinimumEligibleWaveWeight();
            for (int i = 0; i < eligibleWaveIndicesBuffer.Count; i++)
            {
                int idx = eligibleWaveIndicesBuffer[i];
                if (knownUnlockedWaveIndices.Add(idx))
                {
                    int tickets = CalculateWaveBagTickets(waves[idx], minWeight);
                    for (int t = 0; t < tickets; t++)
                    {
                        int insertPos = Random.Range(0, waveShuffleBag.Count + 1);
                        waveShuffleBag.Insert(insertPos, idx);
                    }
                }
            }
        }

        if (waveShuffleBag.Count == 0)
        {
            RefillWaveShuffleBag();
        }

        if (waveShuffleBag.Count == 0)
        {
            return -1;
        }

        int selectedIndex = waveShuffleBag[0];
        waveShuffleBag.RemoveAt(0);
        lastSpawnedWaveIndex = selectedIndex;
        return selectedIndex;
    }

    private void RefillWaveShuffleBag()
    {
        waveShuffleBag.Clear();
        knownUnlockedWaveIndices.Clear();

        float minWeight = GetMinimumEligibleWaveWeight();
        for (int i = 0; i < eligibleWaveIndicesBuffer.Count; i++)
        {
            int idx = eligibleWaveIndicesBuffer[i];
            knownUnlockedWaveIndices.Add(idx);
            int tickets = CalculateWaveBagTickets(waves[idx], minWeight);
            for (int t = 0; t < tickets; t++)
            {
                waveShuffleBag.Add(idx);
            }
        }

        for (int i = waveShuffleBag.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            int temp = waveShuffleBag[i];
            waveShuffleBag[i] = waveShuffleBag[j];
            waveShuffleBag[j] = temp;
        }

        // 웨이브 셔플백 리필 시 직전에 나온 웨이브가 바로 연속 출현하지 않도록 방지
        if (waveShuffleBag.Count > 1 && lastSpawnedWaveIndex >= 0 && waveShuffleBag[0] == lastSpawnedWaveIndex)
        {
            for (int i = 1; i < waveShuffleBag.Count; i++)
            {
                if (waveShuffleBag[i] != lastSpawnedWaveIndex)
                {
                    int temp = waveShuffleBag[0];
                    waveShuffleBag[0] = waveShuffleBag[i];
                    waveShuffleBag[i] = temp;
                    break;
                }
            }
        }
    }

    private float GetMinimumEligibleWaveWeight()
    {
        float minWeight = float.MaxValue;
        for (int i = 0; i < eligibleWaveIndicesBuffer.Count; i++)
        {
            int idx = eligibleWaveIndicesBuffer[i];
            float w = Mathf.Max(0.01f, waves[idx].weight);
            if (w < minWeight)
            {
                minWeight = w;
            }
        }

        return minWeight < float.MaxValue ? minWeight : 1f;
    }

    private static int CalculateWaveBagTickets(MemeWaveData wave, float minWeight)
    {
        if (wave == null)
        {
            return 1;
        }

        float safeWeight = Mathf.Max(0.01f, wave.weight);
        float safeMinWeight = Mathf.Max(0.01f, minWeight);
        return Mathf.Clamp(Mathf.RoundToInt(safeWeight / safeMinWeight), 1, 10);
    }

    private MemeSpawnType ResolveWaveStepSpawnType(MemeWaveData.WaveStep step)
    {
        if (step == null)
        {
            return Random.value < 0.5f ? MemeSpawnType.Left : MemeSpawnType.Right;
        }

        switch (step.spawnSide)
        {
            case SpawnSideOverride.Left:
                return MemeSpawnType.Left;

            case SpawnSideOverride.Right:
                return MemeSpawnType.Right;

            case SpawnSideOverride.Top:
                return MemeSpawnType.Center;

            case SpawnSideOverride.RandomHorizontal:
            default:
                return Random.value < 0.5f ? MemeSpawnType.Left : MemeSpawnType.Right;
        }
    }

    private float ResolveNormalizedHeightY(float normalizedHeight)
    {
        float minY = Mathf.Min(horizontalMinY, horizontalMaxY);
        float maxY = Mathf.Max(horizontalMinY, horizontalMaxY);
        return Mathf.Lerp(minY, maxY, Mathf.Clamp01(normalizedHeight));
    }

    private void ResolveDefaultPositions(MemeSpawnType spawnType, out Vector3 spawnPos, out Vector3 warningPos, float? overrideY = null)
    {
        switch (spawnType)
        {
            case MemeSpawnType.Left:
            {
                float spawnY = overrideY ?? Random.Range(horizontalMinY, horizontalMaxY);
                spawnPos = new Vector3(leftSpawnX, spawnY, 0f);
                warningPos = new Vector3(leftWarningX, spawnY + warningOffsetY, 0f);
                break;
            }

            case MemeSpawnType.Right:
            {
                float spawnY = overrideY ?? Random.Range(horizontalMinY, horizontalMaxY);
                spawnPos = new Vector3(rightSpawnX, spawnY, 0f);
                warningPos = new Vector3(rightWarningX, spawnY + warningOffsetY, 0f);
                break;
            }

            case MemeSpawnType.Center:
            {
                float topY = overrideY ?? Mathf.Max(horizontalMinY, horizontalMaxY);
                spawnPos = new Vector3(0f, topY, 0f);
                warningPos = new Vector3(0f, topY + warningOffsetY, 0f);
                break;
            }

            default:
                spawnPos = Vector3.zero;
                warningPos = Vector3.zero;
                break;
        }
    }

    private void OnDrawGizmosSelected()
    {
        const float markerRadius = 0.25f;

        // Default Left / Right Spawn (Cyan) & Warning (Red)
        float midY = (horizontalMinY + horizontalMaxY) * 0.5f;
        DrawVerticalRangeGizmo(leftSpawnX, horizontalMinY, horizontalMaxY, Color.cyan, markerRadius);
        DrawVerticalRangeGizmo(rightSpawnX, horizontalMinY, horizontalMaxY, Color.cyan, markerRadius);
        DrawVerticalRangeGizmo(leftWarningX, horizontalMinY + warningOffsetY, horizontalMaxY + warningOffsetY, Color.red, markerRadius * 0.8f);
        DrawVerticalRangeGizmo(rightWarningX, horizontalMinY + warningOffsetY, horizontalMaxY + warningOffsetY, Color.red, markerRadius * 0.8f);

        Gizmos.color = new Color(1f, 1f, 0f, 0.5f);
        Gizmos.DrawLine(new Vector3(leftSpawnX, midY, 0f), new Vector3(leftWarningX, midY + warningOffsetY, 0f));
        Gizmos.DrawLine(new Vector3(rightSpawnX, midY, 0f), new Vector3(rightWarningX, midY + warningOffsetY, 0f));

        // Stationary Heal Item Spawn Area (Green)
        Vector3 healCenter = new Vector3((healSpawnMin.x + healSpawnMax.x) * 0.5f, (healSpawnMin.y + healSpawnMax.y) * 0.5f, 0f);
        Vector3 healSize = new Vector3(Mathf.Abs(healSpawnMax.x - healSpawnMin.x), Mathf.Abs(healSpawnMax.y - healSpawnMin.y), 0.01f);
        Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.8f);
        Gizmos.DrawWireCube(healCenter, healSize);
    }

    private static void DrawVerticalRangeGizmo(float x, float minY, float maxY, Color color, float radius)
    {
        Gizmos.color = color;
        Vector3 minPoint = new Vector3(x, minY, 0f);
        Vector3 maxPoint = new Vector3(x, maxY, 0f);
        Gizmos.DrawWireSphere(minPoint, radius);
        if (!Mathf.Approximately(minY, maxY))
        {
            Gizmos.DrawWireSphere(maxPoint, radius);
            Gizmos.DrawLine(minPoint, maxPoint);
        }
    }
}
