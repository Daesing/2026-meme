using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

public enum SpawnSideOverride
{
    Left,
    Right,
    Top,
    RandomHorizontal
}

[CreateAssetMenu(fileName = "NewMemeWave", menuName = "MemeGame/Meme Wave Data")]
public class MemeWaveData : ScriptableObject
{
    [System.Serializable]
    public class WaveStep
    {
        [Header("1. 기본 패턴 및 타이밍")]
        [Tooltip("출격시킬 기존 단품 밈 패턴 에셋 (MemePatternData)")]
        public MemePatternData pattern;

        [FormerlySerializedAs("delayFromWaveStart")]
        [Tooltip("웨이브 시작 후 몇 초 뒤에 이 패턴을 발사할지 (0이면 즉시 동시 출격)")]
        [Min(0f)] public float delay = 0f;

        [Tooltip("코스 연출용 개별 이동 속도 배율 (기본값 1)")]
        [Min(0.1f)] public float speedMultiplier = 1f;

        [Space(4)]
        [Header("2. 스폰 위치 (Spawn)")]
        [FormerlySerializedAs("spawnSideOverride")]
        [Tooltip("장애물이 등장할 스폰 방향")]
        public SpawnSideOverride spawnSide = SpawnSideOverride.RandomHorizontal;

        [Tooltip("체크하면 지정한 Height 대신 스포너의 좌/우 스폰 높이 범위 내에서 랜덤 높이로 등장합니다.")]
        public bool useRandomHeight = false;

        [FormerlySerializedAs("normalizedHeight")]
        [Tooltip("정규화 스폰 높이 (0.0 = 최하단, 0.5 = 중단, 1.0 = 최상단)")]
        [Range(0f, 1f)] public float height = 0.5f;

        [Tooltip("체크하면 스프라이트를 좌우 반전(flipX = true)합니다. 기본값(해제)은 항상 원본 방향을 유지합니다.")]
        [SerializeField] private bool flipX = false;

        [Space(4)]
        [Header("3. 개수 및 포메이션 (Formation)")]
        [FormerlySerializedAs("projectileCountOverride")]
        [Tooltip("이 스텝에서 발사할 장애물 개수 (기본값 1)")]
        [Min(1)] public int count = 1;

        [Tooltip("Count가 2 이상일 때 발사 간격(초). 0이면 동시 발사, 0보다 크면 해당 초 간격으로 1발씩 순차 발사합니다.")]
        [Min(0f)] public float spawnInterval = 0f;

        [FormerlySerializedAs("formationOverride")]
        [Tooltip("이 스텝에 적용할 포메이션")]
        public MemeFormationType formation = MemeFormationType.Single;

        [Tooltip("Formation이 FanSpread일 때 부채꼴이 퍼지는 전체 각도(도)")]
        [Range(5f, 180f)] public float fanSpreadAngle = 45f;

        [Space(4)]
        [Header("4. 플레이어 추적 (Tracking)")]
        [FormerlySerializedAs("trackingModeOverride")]
        [Tooltip("이 스텝에 적용할 플레이어 추적 모드")]
        public TrackingMode trackingMode = TrackingMode.None;

        [FormerlySerializedAs("homingDurationOverride")]
        [Tooltip("Tracking Mode가 HomingForDuration일 때 플레이어를 추적할 지속 시간(초)")]
        [Min(0f)] public float homingDuration = 1.2f;

        [FormerlySerializedAs("turnSpeedOverride")]
        [Tooltip("Tracking Mode가 HomingForDuration일 때 초당 최대 회전 각속도(deg/sec)")]
        [Min(0f)] public float turnSpeed = 160f;

        [Space(4)]
        [Header("5. 등장 후 복귀 (Peek & Retreat)")]
        [Tooltip("체크하면 화면 좌/우 끝에서 슬쩍 나와 멈췄다가 다시 들어가는 Peek & Retreat 패턴으로 동작합니다.")]
        public bool isPeekRetreat = false;

        [Tooltip("화면 경계에서 안쪽으로 들어올 거리(월드 유닛)")]
        [Min(0.1f)] public float peekInsetDistance = 2.0f;

        [Tooltip("나온 상태로 멈춰 있을 시간(초)")]
        [Min(0f)] public float peekHoldDuration = 2.5f;

        public bool IsValid => pattern != null && pattern.obstaclePrefab != null;
        public float EffectiveDelay => Mathf.Max(0f, delay);
        public float EffectiveSpeedMultiplier => speedMultiplier > 0f ? speedMultiplier : 1f;
        public int EffectiveCount => Mathf.Max(1, count);
        public float EffectiveSpawnInterval => Mathf.Max(0f, spawnInterval);
        public float EffectiveFanSpreadAngle => fanSpreadAngle > 0f ? Mathf.Clamp(fanSpreadAngle, 5f, 180f) : 45f;
        public float EffectiveHomingDuration => Mathf.Max(0f, homingDuration);
        public float EffectiveTurnSpeed => Mathf.Max(0f, turnSpeed);
        public bool IsPeekRetreat => isPeekRetreat;
        public float PeekInsetDistance => Mathf.Max(0.1f, peekInsetDistance);
        public float PeekHoldDuration => Mathf.Max(0f, peekHoldDuration);
        public bool FlipX => flipX;
    }

    [Header("웨이브 메타데이터")]
    [Tooltip("코스 이름 (예: 상하 봉쇄 코스, 예 아니오 티키타카)")]
    public string waveName;

    [Tooltip("이 점수 이상일 때부터 셔플백 후보에 해금됩니다.")]
    [Min(0)] public int minUnlockScore = 0;

    [Tooltip("웨이브 추첨 가중치")]
    [Min(0.01f)] public float weight = 1f;

    [Tooltip("이 코스가 끝난 뒤 다음 코스 시작 전 휴식 시간(초)")]
    [Min(0f)] public float postWaveDelay = 1.2f;

    [Header("테마 BGM 설정")]
    [Tooltip("이 웨이브 시작 시 재생할 테마 BGM. 비어 있으면 현재 재생 중인 BGM을 유지합니다.")]
    [SerializeField] private AudioClip waveBgm;

    [Tooltip("체크 시 이 웨이브가 끝난 뒤 기본 mainBgm으로 복귀합니다. 해제 시 다음 테마 BGM이 나올 때까지 유지됩니다.")]
    [SerializeField] private bool restoreMainBgmOnEnd = false;

    [Tooltip("체크 시 이 웨이브 실행 동안 메인 BGM을 일시 정지하고, 웨이브가 끝나면 쇼츠 트랙을 정지한 뒤 메인 BGM을 재개합니다.")]
    [SerializeField] private bool muteMainBgmDuringWave = false;

    [Header("코스 출격 단계")]
    [Tooltip("웨이브 내에서 순차/동시 출격할 단품 패턴 단계 목록")]
    public List<WaveStep> steps = new List<WaveStep>();

    public AudioClip WaveBgm => waveBgm;
    public bool RestoreMainBgmOnEnd => restoreMainBgmOnEnd;
    public bool MuteMainBgmDuringWave => muteMainBgmDuringWave;

    public bool HasValidStep()
    {
        if (steps == null || steps.Count == 0)
        {
            return false;
        }

        for (int i = 0; i < steps.Count; i++)
        {
            if (steps[i] != null && steps[i].IsValid)
            {
                return true;
            }
        }

        return false;
    }
}
