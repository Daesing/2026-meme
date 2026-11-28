# AGENTS.md — 2026-meme Unity 프로젝트 AI 작업 규칙

이 문서는 본 Unity 2D 프로젝트(`2026-meme`)에서 AI 에이전트가 코드를 분석·수정·추가할 때 반드시 준수해야 하는 아키텍처 요약과 작업 규칙을 정의합니다.

---

## 1. 프로젝트 폴더 및 핵심 파일 구조

### `Assets/Scripts/`
- `Assets/Scripts/GameManager.cs`
- `Assets/Scripts/MemePatternData.cs`
- `Assets/Scripts/MemeWaveData.cs`
- `Assets/Scripts/MemeAttackSpawner.cs`
- `Assets/Scripts/MemeAttackObstacle.cs`
- `Assets/Scripts/HitFeelController.cs`
- `Assets/Scripts/PlayerBoxController.cs`
- `Assets/Scripts/AudioManager.cs`
- `Assets/Scripts/CameraFollow2D.cs`
- `Assets/Scripts/UI/ResultReportUI.cs`

### `Assets/Prefabs/`
- `Assets/Prefabs/UmmObstacle.prefab` — 밈 장애물 프리팹
- `Assets/Prefabs/YahoObstacle.prefab` — 밈 장애물 프리팹
- `Assets/Prefabs/WarningMark.prefab` — 느낌표(`!`) 경고 프리팹
- `Assets/Prefabs/WarningTrajectory.prefab` — 공격 궤적 반투명 띠 경고 프리팹

### 기타 주요 폴더 (참고)
- `Assets/Patterns/` — `MemePatternData` ScriptableObject 에셋 (`UmmPattern.asset`, `YahoPattern.asset`)
- `Assets/Scenes/` — `Main.unity`
- `Assets/Editor/` — 에디터 셋업 툴 및 프로퍼티 드로어 (`MemeSetupTool.cs`, `ResultReportUITool.cs`, `MemeWaveStepDrawer.cs`)
- `Assets/Scripts/Editor/` — 에디터 전용 커스텀 인스펙터 (`MemeWaveDataEditor.cs`)

---

## 2. 현재 프로젝트 아키텍처 요약

### 핵심 시스템 스크립트
- **`GameManager`** (`Assets/Scripts/GameManager.cs`)
  - 싱글톤(`GameManager.Instance`)으로 게임 전체 상태(`isGameOver`), 플레이어 체력(`maxHp`, `currentHp`), 생존 시간(`survivalTime`), 점수(`score`, `scorePerSecond` 기반)를 총괄합니다.
  - `MemeAttackObstacle.OnPlayerHit` 정적 이벤트를 구독하여 피격 처리(`HandleMemeAttackHit` → `ApplyPlayerDamage`)와 게임오버 시퀀스(`TriggerGameOver` → `GameOverSequenceRoutine`)를 실행합니다.
  - 씬 로드 직후 수험표 타이틀 화면 대기 상태(`useTitleScreen && !skipTitleOnNextLoad`)에서는 플레이어 입력 차단, 스포너 중단 및 `AudioManager.StopBgm()` 호출로 무음 대기 상태를 유지하며, 플레이어가 '시험 응시하기' 버튼을 눌러 실제 게임이 시작(`StartExam`)될 때만 `AudioManager.RestartMainBgm()`으로 `mainBgm`을 처음(`time = 0f`)부터 재생합니다.
  - 게임오버 시 플레이어 입력 비활성화, 스포너 중단, BGM 정지(`AudioManager.StopBgm`) 및 게임오버 효과음(`AudioManager.PlayGameOverSfx`) 재생, 히트 필 연출 대기, `Time.timeScale = 0f` 적용, `ResultReportUI.ShowReport` 호출 및 `OnGameOver` / `OnGameOverResultReady` 이벤트를 발행합니다.
  - **중요: 별도의 `PlayerHealth` 스크립트는 존재하지 않으며, 체력 시스템은 `GameManager`에 통합되어 있습니다. 별도의 체력 스크립트를 새로 만들지 마세요.**

- **`MemePatternData`** (`Assets/Scripts/MemePatternData.cs`)
  - 장애물 본체 스펙과 효과음을 정의하는 `ScriptableObject` (`CreateAssetMenu: MemeGame/Meme Pattern`)입니다.
  - 인스펙터 노출 데이터: 장애물 프리팹/비주얼/스케일(`obstaclePrefab`, `overrideSprite`, `overrideMaterial`, `projectileScaleMultiplier`), 기본 이동 속도(`moveSpeed`), 경고 설정(`warningStyle` [`WarningStyle`: `Exclamation` / `Trajectory` / `Both`], `warningDuration` [0 이하이면 스포너 기본값 사용], `trajectoryThickness`, `trajectoryColor`, `blinkCount`), 출력 시 효과음(`warningSfx`, `warningSoundVolume` [미지정 시 `AudioManager` 기본 경고 SFX 폴백], `attackSfx`, `soundVolume`), 성적표 정보(`memeTitle`, `failComment`).
  - `Waves`(`WaveStep`)로 이관된 스폰 위치/가중치(`spawnWeight`, `allowLeft`, `allowRight`, `allowCenter`, `useCustomPosition`, `customObstacleSpawnPos`, `customWarningSpawnPos`), 출력 개수/포메이션(`formation`, `projectileCount`, `dualHeightSeparation`, `fanTotalAngle`, `burstInterval`), 추적 설정(`trackingMode`, `homingDuration`, `turnSpeed`)은 기존 직렬화 데이터와 단품 폴백 호환을 유지한 채 `[HideInInspector]`로 숨김 처리되어 있습니다.

- **`MemeWaveData`** (`Assets/Scripts/MemeWaveData.cs`)
  - 기존 단품 `MemePatternData` 에셋을 조합해 '세트 코스요리' 형태의 웨이브를 정의하는 `ScriptableObject` (`CreateAssetMenu: MemeGame/Meme Wave Data`)입니다.
  - 메타데이터: `waveName`, `minUnlockScore`(점수 해금 조건), `weight`(가중치), `postWaveDelay`(코스 종료 후 휴식 시간).
  - 테마 BGM 설정: `waveBgm`(`WaveBgm`, 웨이브 시작 시 전환할 테마 BGM, 미지정 시 현재 BGM 유지), `restoreMainBgmOnEnd`(`RestoreMainBgmOnEnd`, 웨이브 종료 후 기본 `mainBgm` 복귀 여부).
  - 출격 단계(`List<WaveStep> steps`): 불필요한 `Override ~` 체크박스를 제거하고 4개 카테고리 `[Header]` + `[Space(4)]` 아래에 직접 값을 설정하는 구조입니다. 기존 웨이브 에셋 직렬화 값이 유실되지 않도록 변경된 필드명에는 `[FormerlySerializedAs]`가 적용되어 있습니다.
    1. `1. 기본 패턴 및 타이밍`: `pattern`(`Pattern`), `delay`(`Delay`, `[FormerlySerializedAs("delayFromWaveStart")]`), `speedMultiplier`(`Speed Multiplier`)
    2. `2. 스폰 위치 (Spawn)`: `spawnSide`(`Spawn Side`, `[FormerlySerializedAs("spawnSideOverride")]`), `useRandomHeight`(`Use Random Height`), `height`(`Height (0~1)`, `[FormerlySerializedAs("normalizedHeight")]`)
    3. `3. 개수 및 포메이션 (Formation)`: `count`(`Count`, 기본값 1, `[FormerlySerializedAs("projectileCountOverride")]`), `spawnInterval`(`Spawn Interval`, 기본값 `0f`, `0f`이면 `count`만큼 동시 발사, `0f` 초과 시 `count > 1`에서 해당 초 간격으로 1발씩 순차 연사), `formation`(`Formation`, `[FormerlySerializedAs("formationOverride")]`), `fanSpreadAngle`(`Fan Spread Angle`, `[Range(5f, 180f)]`, 기본값 `45f`, `FanSpread` 포메이션 시 부채꼴 전체 각도)
    4. `4. 플레이어 추적 (Tracking)`: `trackingMode`(`Tracking Mode`, 기본값 `TrackingMode.None`, `[FormerlySerializedAs("trackingModeOverride")]`), `homingDuration`(`Homing Duration`, 기본값 1.2f, `[FormerlySerializedAs("homingDurationOverride")]`), `turnSpeed`(`Turn Speed`, 기본값 160f, `[FormerlySerializedAs("turnSpeedOverride")]`)
  - 커스텀 인스펙터(`Assets/Scripts/Editor/MemeWaveDataEditor.cs`): `MemeWaveData` 전용 `[CustomEditor]`로 `steps` 리스트를 Unity 기본 `ReorderableList`의 파란색 포커스/선택 하이라이트 박스 없이 깔끔한 일반 패널(`helpBox`)과 구분선으로 직접 렌더링합니다. 각 스텝 헤더에 `Step N - [연결된 Pattern 이름]` 형식의 `Foldout` 제목, 순서 이동(`▲`/`▼`), `+ 스텝 추가` / `삭제` 버튼을 제공하며, `useRandomHeight` 체크 시 `height`를, `count <= 1`일 때 `spawnInterval`을, `trackingMode != HomingForDuration`일 때 `homingDuration`/`turnSpeed`를 비활성화 표시하고, `formation == FanSpread`일 때만 `fanSpreadAngle` 슬라이더를 조건부 노출합니다. (`Assets/Editor/MemeWaveStepDrawer.cs`도 동일한 직접 설정 필드 구조와 동기화되어 있습니다.)

- **`MemeAttackSpawner`** (`Assets/Scripts/MemeAttackSpawner.cs`)
  - **웨이브 전용 코디네이터(`Waves`)**: 단품 패턴 모드(`patterns`, `orderMode`), 중복 타이밍(`warningDuration`, `spawnInterval`), 구형 궤적 두께(`trajectoryWidth`), `Center` 스폰 좌표(`centerSpawnPosition`, `centerRandomOffsetX`) 및 로컬 `AudioSource` 없이 `waves` 전용으로만 동작합니다. 인스펙터 핵심 설정 항목은 **`Waves`**(`waves`), **`Score Difficulty Scaling`**(`enableScoreDifficultyScaling`, `maxDifficultyScore`, `minPostWaveDelayScale`, `minPostWaveDelay`, `maxDifficultySpeedMultiplier`), **`Timing`**(`initialDelay`, `repeatSpawn`), **`Warning Indicator`**(`warningPrefab`, `trajectoryWarningPrefab`, `minTrajectoryScaleY`, `maxTrajectoryScaleY`, `leftWarningX`, `rightWarningX`, `warningOffsetY`, `warningBlinkCount`, `warningTextColor`, `warningTextMinAlpha`, `warningTextMaxAlpha`, `warningFontSize`, `warningSortingOrder`), **`Spawn Positions`**(`leftSpawnX`, `rightSpawnX`, `horizontalMinY`, `horizontalMaxY`)로 구성됩니다.
  - **통합 스폰 파이프라인(`ExecuteWaveStep` → `PlayMemeAttackSequence` / `SpawnSingleWithWarningRoutine`)**: `GameManager.Instance.Score`를 기준으로 `minUnlockScore <= 현재점수`를 만족하는 웨이브들로 가중치 반영 셔플백을 구성해 순환 실행하며(직전 웨이브 연속 출현 방지 및 해금 시 즉시 편입), 각 `WaveStep`은 `ExecuteWaveStep`에서 스텝에 직접 설정된 스폰 방향(`spawnSide`), 높이(`useRandomHeight` 또는 `height`), 발사 개수(`count`), 시차 발사 간격(`spawnInterval`), 포메이션(`formation`, `FanSpread` 시 `fanSpreadAngle` 전체 각도를 기준 진행 방향 정중앙 기준으로 균등 분할하여 이동 방향 및 Trajectory 경고선 각도에 반영), 추적 모드(`trackingMode`, `homingDuration`, `turnSpeed`)와 속도 배율(`step.EffectiveSpeedMultiplier * GetDifficultySpeedMultiplier()`)을 반영해 `PlayMemeAttackSequence` 파이프라인으로 실행합니다. `spawnInterval > 0f` 및 `count > 1`일 때는 각 개별 장애물마다 `[경고 표시 + 경고 SFX → warningDuration 대기 → 장애물 스폰]`을 수행하는 독립 코루틴(`SpawnSingleWithWarningRoutine`)을 `WaitForSeconds(spawnInterval)` 간격으로 순차 실행(활성 코루틴 목록 `activeStepCoroutines`에 등록하여 게임 오버 시 일괄 중단 보장)하며, `spawnInterval <= 0f`일 때는 모든 경고를 동시에 띄우고 동시에 발사합니다. `DualOpposite` 및 `DualParallel` 포메이션도 `Mathf.Max(1, count)`만큼 스폰 계획을 생성하며, `DualOpposite`는 좌→우→좌→우(및 `DualParallel`은 하단→상단 교차) 순서로 `spawnInterval` 시차 경고·발사 또는 동시 발사를 수행합니다. 스폰 시 `MemePatternData`의 경고 SFX(`warningSfx`, 미지정 시 기본 경고 SFX 폴백)와 발사 SFX(`attackSfx`)는 모두 `AudioManager`를 통해 재생됩니다. 또한 웨이브 시작 시 `WaveBgm`이 지정되어 있으면 `AudioManager.Instance.PlayBgm`으로 페이드 전환하고, `RestoreMainBgmOnEnd`가 활성화되어 있으면 웨이브 종료 시 `AudioManager.Instance.RestoreMainBgm`으로 복귀합니다.
  - **점수 기반 난이도 상승(`Score Difficulty Scaling`)**: 점수가 `maxDifficultyScore`에 가까워질수록 `postWaveDelay`가 점진적으로 단축(`minPostWaveDelayScale` 및 `minPostWaveDelay` 하한선 적용)되고, 장애물 이동 속도 배율이 최대 `maxDifficultySpeedMultiplier`(기본 1.6배)까지 상승합니다.
  - 공격 전 `WarningStyle`에 따라 점멸 경고 연출(기본 3회 점멸, `blinkCount` 적용, `pattern.warningDuration`이 0 이하이면 내부 기본값 `0.6s` 폴백)을 수행하며 `WarningTrajectory`(`WarningTrajectory.prefab`)와 `WarningMark`(`WarningMark.prefab` 또는 런타임 TMP 경고 텍스트)를 스텝별로 안전하게 제어하고, `StopSpawning()`으로 게임 오버 시 모든 활성 스텝 코루틴과 경고를 정리합니다. `WarningTrajectory` 생성 및 `HomingForDuration` 실시간 추적 갱신 시에는 장애물의 실제 월드 높이(`MemeAttackObstacle.TryGetTrajectoryBounds`의 콜라이더 `bounds.size.y` 또는 스프라이트 바운드 높이, 스케일 반영)를 기준으로 Y축 두께를 산출한 뒤 `Mathf.Clamp`로 `[minTrajectoryScaleY(기본 0.15f), maxTrajectoryScaleY(기본 2.0f)]` 범위를 적용해 `localScale = (길이, clampedScaleY, 1f)`로 유지합니다(`Center` 수직 궤적도 `-90°` 회전으로 `localScale.y`에 동일 두께 유지).

- **`MemeAttackObstacle`** (`Assets/Scripts/MemeAttackObstacle.cs`)
  - 스포너(`MemeAttackSpawner`)로부터 속도·방향·스케일·추적 설정을 주입받아 이동, 화면 이탈(`offScreenLimitX`, `offScreenMinY`) 시 자동 파괴, 플레이어 충돌 감지만을 수행하는 순수 장애물 실행기입니다. (기존 `Warning Reference`, `Horizontal Dash`, `Center Lunge` 레거시 필드 및 개별 이동/스케일 확대 분기 제거됨)
  - `MemePatternData.TrackingMode`에 따른 추적 이동을 지원합니다(`None`: 주입 방향 또는 `MemeSpawnType` 기본 방향 직선 이동, `AimAtPlayerOnSpawn`: 스폰/조준 시점의 플레이어 위치를 향한 정규화 벡터로 직선 발사 및 `Trajectory` 경고선 각도 동기화, `HomingForDuration`: 발사 후 `homingDuration` 동안 `Quaternion.RotateTowards`로 초당 최대 `turnSpeed`(deg/sec) 한도 내에서 플레이어 방향으로 회전 추적 후 마지막 진행 방향으로 직진하여 화면 밖 이탈·파괴).
  - 원본 `MemePatternData` 참조(`SourcePattern`)를 보유하여 피격 시 탈락 주범 정보를 전달하며, `SetTargetPlayer(Transform)`로 스포너로부터 플레이어 `Transform`을 주입받습니다.
  - 스포너에서 속도 배율(`speedMultiplier`)과 좌표를 깔끔하게 전달할 수 있도록 `Initialize(..., float baseMoveSpeed, float speedMultiplier, ...)` 오버로드 및 `SetSpawnPosition`, `SetSpawnCoordinates`, `ApplySpeedMultiplier` 보조 메서드를 제공합니다.
  - `SpriteRenderer`, `BoxCollider2D`(Trigger), `Rigidbody2D`(Kinematic)를 요구하며, 플레이어 충돌 감지 시 정적 이벤트 `OnPlayerHit` 및 `UnityEvent`를 발행합니다.

- **`HitFeelController`** (`Assets/Scripts/HitFeelController.cs`)
  - `Main Camera`에 부착되어 피격 연출을 담당합니다(미부착 시 `GameManager`가 `Camera.main`에서 탐색하거나 동적으로 부착).
  - `PlayHitFeedback` 코루틴을 통해 히트스톱(`Time.timeScale = 0f` + `WaitForSecondsRealtime`) 후 `Time.unscaledDeltaTime` 기반 카메라 흔들림을 수행하며, 비활성화/파괴 시 `Time.timeScale` 및 카메라 위치를 원복(`RestoreState`)합니다.

- **`ResultReportUI`** (`Assets/Scripts/UI/ResultReportUI.cs`)
  - 게임 오버 시 **'2026 밈 능력 검정시험 성적통지표'** UI를 출력(`ShowReport`)합니다.
  - 점수 기준에 따른 급수 판정(`불합격`, `3급`, `2급`, `1급`, `특급`), `PlayerPrefs`(`MemeLicense_BestScore`) 기반 최고 기록 갱신/표시, 탈락 주범 `MemePatternData`의 스프라이트/`memeTitle`/`failComment` 표시, 재도전 버튼(`retryButton` → `GameManager.RestartGame()`) 바인딩을 담당합니다.

### 보조 시스템 스크립트
- **`PlayerBoxController`** (`Assets/Scripts/PlayerBoxController.cs`): 2D 플레이어 좌우 이동(`A`/`D`)과 다단 점프(`W`/`Space`, `maxJumps`), `BoxCastAll` 기반 지면 판정, `SetInputEnabled(bool)`을 통한 게임 오버 시 입력 차단을 담당합니다.
- **`AudioManager`** (`Assets/Scripts/AudioManager.cs`): 싱글톤(`AudioManager.Instance`, `DontDestroyOnLoad`)으로 초기화(`Awake`) 시 `bgmSource.playOnAwake = false` 및 `bgmSource.Stop()`을 강제하여 타이틀 화면에서 BGM 자동 재생을 방지하며, 외부에서 명시적으로 호출할 때만 BGM(`PlayBGM`, `Time.unscaledDeltaTime` 기반 페이드 전환 `PlayBgm`, 기본 BGM 복귀 `RestoreMainBgm`, 재시작 시 초기화 `ResetBgmOnRestart`, 정지/페이드아웃 `StopBgm`, 기본 BGM 처음부터 재시작 `RestartMainBgm`) 및 공통 SFX(`PlayWarningSFX`, `PlayJumpSFX`, `PlayHitSFX`, `PlayGameOverSfx`, `PlaySFX`) 재생을 담당합니다.
- **`CameraFollow2D`** (`Assets/Scripts/CameraFollow2D.cs`): Orthographic 2D 카메라가 `target`을 지정된 `offset`으로 추적하도록 처리합니다.

### 이벤트 및 데이터 흐름 요약
1. `MemeAttackSpawner` → 점수 해금 조건(`minUnlockScore`) 기반 `MemeWaveData` 셔플백 선택 → 각 `WaveStep`의 타이밍(`delay`)·스폰 방향(`spawnSide`)·높이(`useRandomHeight`/`height`)·개수/포메이션(`count`/`formation`)·추적(`trackingMode`)·점수 난이도 속도 배율 직접 적용 → 경고 연출(`WarningTrajectory` / `WarningMark`) → `MemeAttackObstacle` 스폰 및 `SourcePattern` 주입
2. `MemeAttackObstacle` 플레이어 충돌 감지 → `MemeAttackObstacle.OnPlayerHit` 발행
3. `GameManager` 수신 → HP 차감 및 `AudioManager.PlayHitSFX()`
   - 생존 시: `HitFeelController.PlayHitFeedback()` 호출
   - HP 0 시: `TriggerGameOver(sourcePattern)` → 입력 차단 & 스포너 중단(활성 웨이브 스텝 코루틴/경고 정리) → `AudioManager.StopBgm()` / `PlayGameOverSfx()` → `HitFeelController` 연출 → `Time.timeScale = 0f` → `ResultReportUI.ShowReport(...)` 출력 (재시작 시 `StartExam()`에서 `AudioManager.RestartMainBgm()` 호출)

---

## 3. 절대 수정 금지 규칙 (Strict Rules)

1. **직렬화된 Unity 에셋/씬/프리팹 수치 무단 수정 금지**
   - 사용자가 명시적으로 요청하지 않는 한 `.unity`, `.prefab`, `.asset` 파일의 직렬화된 인스펙터 수치(`Transform`, `Scale`, `Speed`, `Position`, 컴포넌트 참조 연결 등)를 **절대 수정하지 마세요**.
   - 코드 변경 시 기존 `[SerializeField]` 필드명을 임의로 변경하여 인스펙터 값이나 참조가 유실되지 않도록 주의하세요(불가피한 경우 `[FormerlySerializedAs]` 사용).

2. **중복·불필요한 새 스크립트 임의 생성 금지**
   - 새로운 스크립트를 만들기 전에 반드시 `Assets/Scripts/`의 기존 스크립트를 먼저 확인하세요.
   - `GameManager`에 이미 체력/피격/게임오버 로직이 구현되어 있으므로 `PlayerHealth` 같은 중복·불필요한 새 스크립트를 임의로 생성하지 마세요.
   - 기존 클래스의 책임 범위에 속하는 기능은 새 클래스를 난립시키지 말고 기존 아키텍처에 자연스럽게 확장하세요.

3. **시간 정지(`Time.timeScale = 0f`) 환경 유의**
   - 히트스톱(`HitFeelController`) 및 게임 오버 상태(`GameManager`)에서 `Time.timeScale = 0f`가 사용됩니다.
   - 피격 연출이나 게임 오버 이후 실행되는 코루틴/애니메이션은 `WaitForSecondsRealtime`과 `Time.unscaledDeltaTime`을 사용해야 하며, 재시작 시 `Time.timeScale = 1f` 복원을 보장하세요.

4. **타이틀 대기·게임 시작·게임 오버·재응시 BGM 라이프사이클 준수**
   - `AudioManager`는 `DontDestroyOnLoad` 싱글톤으로 초기화 시 `bgmSource.playOnAwake = false` 및 `bgmSource.Stop()`을 강제해 타이틀 화면 대기 상태에서 BGM이 자동 재생되지 않도록 유지해야 합니다.
   - 씬 로드 직후 수험표 타이틀 화면 대기 상태(`GameManager.Start()`)에서는 `AudioManager.Instance.StopBgm()`으로 무음 상태를 보장하고, 플레이어가 '시험 응시하기'를 눌러 인게임이 시작되는 시점(`GameManager.StartExam()`)에만 `AudioManager.Instance.RestartMainBgm()`을 호출하여 `mainBgm`을 처음(`time = 0f`)부터 기본 볼륨으로 재생하세요.
   - 게임 오버 시에는 반드시 `AudioManager.Instance.StopBgm()`으로 현재 BGM을 즉시 정지하고, '다시 시험 응시하기' 재시작 시에도 타이틀 화면으로 돌아가는 경우 무음 대기 후 '시험 응시하기' 클릭 시에만 BGM이 재생되도록 일관성을 유지하세요.

5. **Trajectory 경고선 두께(장애물 크기 비례 + 상한선 Clamp) 규칙**
   - `WarningTrajectory(Clone)`의 생성 및 `HomingForDuration` 실시간 추적 갱신(길이 X, 회전 Z 갱신 포함) 시 `Transform.localScale.y`는 생성될 장애물의 실제 월드 높이(`MemeAttackObstacle.TryGetTrajectoryBounds`로 산출한 콜라이더 `bounds.size.y` 또는 스프라이트 바운드 높이, 프리팹 고유 `Transform.localScale` 및 `projectileScaleMultiplier` 반영값; 계산 불가 시 `minTrajectoryScaleY` 폴백)에 비례해 자동 계산하되, 반드시 `Mathf.Clamp`로 `[minTrajectoryScaleY(기본값 0.15f), maxTrajectoryScaleY(기본값 2.0f)]` 범위로 제한하여 최대 `2.0f`를 넘지 않도록 유지하세요.
   - 수직(`Center`) 및 임의 각도 궤적도 X축을 길이(`TrajectoryLength`), Z축 회전을 진행 방향 각도로 통일하여 `localScale = new Vector3(length, clampedScaleY, 1f)` 구조를 일관되게 유지하세요.

6. **장애물 프리팹 고유 `Transform.localScale` 보존 규칙**
   - `MemeAttackSpawner`에서 장애물 프리팹을 `Instantiate`하거나 `MemeAttackObstacle`의 `Awake()`/`OnEnable()`/`Initialize()`를 실행할 때 `transform.localScale`을 `Vector3.one`이나 고정 값으로 덮어쓰지 마세요.
   - `MemePatternData.projectileScaleMultiplier` 등 크기 배율 옵션은 프리팹 원래 `Transform.localScale`(`initialLocalScale`)에 곱하는 방식(`initialLocalScale * activeScaleMultiplier`)으로 적용하고, 좌우 반전은 `SpriteRenderer.flipX`(또는 `Mathf.Abs(localScale.x)`를 보존한 부호 반전)로 처리하여 기존 스케일 절대값을 유지하세요.
   - `TryGetTrajectoryBounds` / `TryGetSpriteWorldBounds`의 바운드 계산에도 프리팹 고유 `Transform.localScale`과 배율이 함께 반영되도록 유지하세요.
