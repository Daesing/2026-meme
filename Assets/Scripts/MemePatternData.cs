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
    [Tooltip("이 패턴의 경고 지속 시간(초). 0 이하이면 스포너 기본값을 사용합니다.")]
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
    [Tooltip("체크 시 일반 중첩 SFX 대신 쇼츠 단일 채널(AudioManager.PlayShortsClip)로 이전 곡을 즉시 정지하고 새 곡을 재생합니다.")]
    [SerializeField] private bool playAsShortsTrack = false;

    [Header("Report Card")]
    [Tooltip("게임 오버 성적표에 표시될 밈 이름")]
    public string memeTitle;
    [Tooltip("게임 오버 성적표에 표시될 탈락 한줄평")]
    [TextArea(2, 4)] public string failComment;

    [Header("Item Settings")]
    [Tooltip("체크하면 피격 시 데미지 대신 플레이어 체력을 회복하는 아이템으로 동작합니다.")]
    [SerializeField] private bool isHealItem = false;
    [Tooltip("획득 시 회복할 체력량")]
    [SerializeField, Min(1)] private int healAmount = 1;
    [Tooltip("이미 최대 체력일 때 아이템 획득 시 지급할 보너스 점수")]
    [SerializeField, Min(0)] private int fullHpBonusScore = 500;
    [Tooltip("고정형 아이템으로 스폰된 뒤 자동 소멸할 때까지 유지되는 시간(초)")]
    [SerializeField, Min(0f)] private float itemLifetime = 8f;

    [Header("Peek & Retreat Settings")]
    [Tooltip("체크하면 화면 좌/우 끝에서 슬쩍 나와 멈췄다가 다시 들어가는 Peek & Retreat 패턴으로 동작합니다.")]
    [SerializeField] private bool isPeekRetreat = false;
    [Tooltip("화면 경계에서 안쪽으로 들어올 거리(월드 유닛)")]
    [SerializeField, Min(0.1f)] private float peekInsetDistance = 2.0f;
    [Tooltip("나온 상태로 멈춰 있을 시간(초)")]
    [SerializeField, Min(0f)] private float peekHoldDuration = 2.5f;

    public AudioClip AttackSfx => attackSfx;
    public bool PlayAsShortsTrack => playAsShortsTrack;
    public float ProjectileScaleMultiplier => projectileScaleMultiplier > 0f ? projectileScaleMultiplier : 1f;
    public bool IsHealItem => isHealItem;
    public int HealAmount => Mathf.Max(1, healAmount);
    public int FullHpBonusScore => Mathf.Max(0, fullHpBonusScore);
    public float ItemLifetime => Mathf.Max(0f, itemLifetime);
    public bool IsPeekRetreat => isPeekRetreat;
    public float PeekInsetDistance => Mathf.Max(0.1f, peekInsetDistance);
    public float PeekHoldDuration => Mathf.Max(0f, peekHoldDuration);
}
