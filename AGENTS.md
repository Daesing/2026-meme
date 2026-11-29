@'
# AGENTS.md — 2026-meme Unity 프로젝트 AI 작업 규칙

이 문서는 Unity 2D 프로젝트(`2026-meme`)에서 AI 에이전트가 코드를 분석·수정·추가할 때 매 턴 반드시 준수해야 하는 핵심 행동 규칙을 정의합니다.

---

## 1. 프로젝트 아키텍처 참조
- 전체 폴더 구조, 핵심 스크립트(`GameManager`, `MemePatternData`, `MemeWaveData`, `MemeAttackSpawner`, `MemeAttackObstacle`, `AudioManager` 등)의 상세 필드·메서드·이벤트 흐름은 **`docs/ARCHITECTURE.md`**를 먼저 확인한다.
- 새로운 스크립트를 생성하기 전 반드시 `docs/ARCHITECTURE.md`와 `Assets/Scripts/`를 확인해 기존 컴포넌트로 해결 가능한지 먼저 검증한다.

---

## 2. Ponytail Minimalism Rules (YAGNI)
코드를 작성하거나 수정하기 전 아래 4단계 의사결정 사다리를 위에서부터 점검하고, 해결되는 단계에서 즉시 멈춘다.

1. **필요성 검증:** 요청받지 않은 기능, 과도한 추상화 계층, 인터페이스, 팩토리 패턴은 만들지 않는다.
2. **Unity 내장 API 우선:** 별도 유틸리티나 외부 상태 머신 대신 `Mathf`, `Coroutine`, 기존 `ScriptableObject` 구조 등 Unity 기본 및 기존 설치 패키지로 먼저 해결한다.
3. **기존 코드 재사용:** `GameManager`, `MemeAttackSpawner`, 기존 스포너·UI 구조를 그대로 활용하고 새 `.cs` 파일 생성을 최소화한다.
4. **최소 변경:** 한 줄이나 최소한의 수정으로 끝낼 수 있다면 기존 메서드를 간결하게 고친다.

- 추후 확장을 위해 의도적으로 단순화한 부분에는 `// ponytail: [확장 조건]` 주석을 남긴다.
- `Update()` 및 `FixedUpdate()` 내부에서는 `GetComponent`, LINQ, 불필요한 GC 할당을 피하고 캐싱을 우선한다.

---

## 3. 절대 수정 금지 규칙 (Strict Rules)

1. **직렬화된 Unity 에셋/씬/프리팹 수치 무단 수정 금지**
   - 사용자가 명시적으로 요청하지 않는 한 `.unity`, `.prefab`, `.asset` 파일의 직렬화된 인스펙터 수치(`Transform`, `Scale`, `Speed`, `Position`, 컴포넌트 참조 연결 등)를 **절대 수정하지 마세요**.
   - 코드 변경 시 기존 `[SerializeField]` 및 `public` 인스펙터 노출 필드명을 임의로 변경하거나 참조가 없다는 이유로 삭제해 인스펙터 연결이 유실되지 않도록 주의하세요(불가피한 경우 `[FormerlySerializedAs]` 사용).

2. **중복·불필요한 새 스크립트 임의 생성 금지**
   - `GameManager`에 이미 체력/피격/게임오버 로직이 통합되어 있으므로 `PlayerHealth` 같은 중복·불필요한 새 스크립트를 임의로 생성하지 마세요.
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
'@ | Set-Content -Path "AGENTS.md" -Encoding UTF8