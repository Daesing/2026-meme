using UnityEngine;
using UnityEngine.Serialization;

public enum WarningStyle
{
    Exclamation,
    Trajectory,
    Both
}

public enum MemeFormationType
{
    Single = 0,         // 기존 단일 스폰 (기본값)
    DualOpposite = 1,   // 좌우 양쪽에서 동시에 2개 등장 (서로 다른 높이 오프셋 적용 가능)
    DualParallel = 2,   // 같은 방향에서 상하 2줄로 동시에 2개 등장
    FanSpread = 3       // 한 지점에서 부채꼴 각도로 여러 발 동시 발사
}

public enum TrackingMode
{
    None,
    AimAtPlayerOnSpawn,
    HomingForDuration
}

[CreateAssetMenu(fileName = "NewMemePattern", menuName = "MemeGame/Meme Pattern")]
public class MemePatternData : ScriptableObject
{
    [Header("Obstacle & Visual")]
    public MemeAttackObstacle obstaclePrefab;
    public Sprite overrideSprite;
    public Material overrideMaterial;
    [SerializeField] private float projectileScaleMultiplier = 1f;

    [Header("Movement")]
    [Min(0f)] public float moveSpeed = 10f;

    [Header("Warning Settings")]
    public WarningStyle warningStyle = WarningStyle.Trajectory;
    [Tooltip("이 패턴의 경고 지속 시간(초). 0 이하이면 스포너 또는 프리팹 기본값을 사용합니다.")]
    [Min(0f)] public float warningDuration = 0f;
    [Min(0.1f)] public float trajectoryThickness = 1.5f;
    public Color trajectoryColor = new Color(0f, 1f, 1f, 0.35f);
    [Min(1)] public int blinkCount = 3;

    [Header("Audio (SFX)")]
    [Tooltip("경고 연출 시 재생할 패턴 전용 효과음(SFX). 비워 두면 AudioManager의 기본 경고 SFX를 사용합니다.")]
    public AudioClip warningSfx;
    [Range(0f, 1f)] public float warningSoundVolume = 1f;
    [FormerlySerializedAs("attackSound")]
    [Tooltip("장애물 발사(출격) 시 재생할 패턴 전용 효과음(SFX)")]
    public AudioClip attackSfx;
    [Range(0f, 1f)] public float soundVolume = 1f;

    [Header("Report Card")]
    [Tooltip("게임 오버 성적표에 표시될 밈 이름")]
    public string memeTitle;
    [Tooltip("게임 오버 성적표에 표시될 탈락 한줄평")]
    [TextArea(2, 4)] public string failComment;

    // --- Waves(WaveStep)로 이관된 설정 (기존 직렬화 데이터 및 단품 폴백 호환용으로 숨김 유지) ---
    [HideInInspector, Min(0.01f)] public float spawnWeight = 1f;
    [HideInInspector] public bool allowLeft = true;
    [HideInInspector] public bool allowRight = true;
    [HideInInspector] public bool allowCenter = true;

    [HideInInspector] public bool useCustomPosition;
    [HideInInspector] public Vector2 customObstacleSpawnPos;
    [HideInInspector] public Vector2 customWarningSpawnPos;

    [HideInInspector, SerializeField] private MemeFormationType formation = MemeFormationType.Single;
    [HideInInspector, SerializeField, Min(1)] private int projectileCount = 1;
    [HideInInspector, SerializeField] private float dualHeightSeparation = 2.4f;
    [HideInInspector, SerializeField] private float fanTotalAngle = 35f;
    [HideInInspector, SerializeField, Min(0f)] private float burstInterval = 0f;

    [HideInInspector, SerializeField] private TrackingMode trackingMode = TrackingMode.None;
    [HideInInspector, SerializeField, Min(0f)] private float homingDuration = 1.2f;
    [HideInInspector, SerializeField, Min(0f)] private float turnSpeed = 160f;

    public MemeFormationType Formation => formation;
    public int ProjectileCount => Mathf.Max(1, projectileCount);
    public float DualHeightSeparation => dualHeightSeparation;
    public float FanTotalAngle => fanTotalAngle;
    public float BurstInterval => Mathf.Max(0f, burstInterval);
    public float ProjectileScaleMultiplier => projectileScaleMultiplier > 0f ? projectileScaleMultiplier : 1f;
    public TrackingMode TrackingMode => trackingMode;
    public float HomingDuration => Mathf.Max(0f, homingDuration);
    public float TurnSpeed => Mathf.Max(0f, turnSpeed);
}
