using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(MemeWaveData))]
public class MemeWaveDataEditor : Editor
{
    private SerializedProperty scriptProp;
    private SerializedProperty waveNameProp;
    private SerializedProperty minUnlockScoreProp;
    private SerializedProperty weightProp;
    private SerializedProperty postWaveDelayProp;
    private SerializedProperty waveBgmProp;
    private SerializedProperty restoreMainBgmOnEndProp;
    private SerializedProperty muteMainBgmDuringWaveProp;
    private SerializedProperty stepsProp;

    private GUIStyle stepFoldoutStyle;

    // 1. 기본 패턴 및 타이밍
    private static readonly GUIContent PatternLabel = new GUIContent(
        "Pattern",
        "출격시킬 기존 단품 밈 패턴 에셋 (MemePatternData)");

    private static readonly GUIContent DelayLabel = new GUIContent(
        "Delay",
        "웨이브 시작 후 몇 초 뒤에 이 패턴을 발사할지 (0이면 즉시 동시 출격)");

    private static readonly GUIContent SpeedMultiplierLabel = new GUIContent(
        "Speed Multiplier",
        "코스 연출용 개별 이동 속도 배율 (기본값 1)");

    // 2. 스폰 위치 (Spawn)
    private static readonly GUIContent SpawnSideLabel = new GUIContent(
        "Spawn Side",
        "장애물이 등장할 스폰 방향");

    private static readonly GUIContent UseRandomHeightLabel = new GUIContent(
        "Use Random Height",
        "체크하면 지정한 Height 대신 스포너의 좌/우 스폰 높이 범위 내에서 랜덤 높이로 등장합니다.");

    private static readonly GUIContent HeightLabel = new GUIContent(
        "Height (0~1)",
        "정규화 스폰 높이 (0.0 = 최하단, 0.5 = 중단, 1.0 = 최상단)");

    private static readonly GUIContent FlipXLabel = new GUIContent(
        "Flip X (체크 시 좌우 반전)",
        "체크하면 스프라이트를 좌우 반전(flipX = true)합니다. 기본값(해제)은 항상 원본 방향을 유지합니다.");

    // 3. 개수 및 포메이션 (Formation)
    private static readonly GUIContent CountLabel = new GUIContent(
        "Count",
        "이 스텝에서 발사할 장애물 개수 (기본값 1)");

    private static readonly GUIContent SpawnIntervalLabel = new GUIContent(
        "Spawn Interval",
        "Count가 2 이상일 때 발사 간격(초). 0이면 동시 발사, 0보다 크면 해당 초 간격으로 1발씩 순차 발사합니다.");

    private static readonly GUIContent FormationLabel = new GUIContent(
        "Formation",
        "이 스텝에 적용할 포메이션");

    private static readonly GUIContent FanSpreadAngleLabel = new GUIContent(
        "Fan Spread Angle",
        "Formation이 FanSpread일 때 부채꼴이 퍼지는 전체 각도(도)");

    // 4. 플레이어 추적 (Tracking)
    private static readonly GUIContent TrackingModeLabel = new GUIContent(
        "Tracking Mode",
        "이 스텝에 적용할 플레이어 추적 모드");

    private static readonly GUIContent HomingDurationLabel = new GUIContent(
        "Homing Duration",
        "Tracking Mode가 HomingForDuration일 때 플레이어를 추적할 지속 시간(초)");

    private static readonly GUIContent TurnSpeedLabel = new GUIContent(
        "Turn Speed",
        "Tracking Mode가 HomingForDuration일 때 초당 최대 회전 각속도(deg/sec)");

    // 5. 등장 후 복귀 (Peek & Retreat)
    private static readonly GUIContent IsPeekRetreatLabel = new GUIContent(
        "Is Peek Retreat",
        "체크하면 화면 좌/우 끝에서 슬쩍 나와 멈췄다가 다시 들어가는 Peek & Retreat 패턴으로 동작합니다.");

    private static readonly GUIContent PeekInsetDistanceLabel = new GUIContent(
        "Peek Inset Distance",
        "화면 경계에서 안쪽으로 들어올 거리(월드 유닛)");

    private static readonly GUIContent PeekHoldDurationLabel = new GUIContent(
        "Peek Hold Duration",
        "나온 상태로 멈춰 있을 시간(초)");

    private void OnEnable()
    {
        scriptProp = serializedObject.FindProperty("m_Script");
        waveNameProp = serializedObject.FindProperty("waveName");
        minUnlockScoreProp = serializedObject.FindProperty("minUnlockScore");
        weightProp = serializedObject.FindProperty("weight");
        postWaveDelayProp = serializedObject.FindProperty("postWaveDelay");
        waveBgmProp = serializedObject.FindProperty("waveBgm");
        restoreMainBgmOnEndProp = serializedObject.FindProperty("restoreMainBgmOnEnd");
        muteMainBgmDuringWaveProp = serializedObject.FindProperty("muteMainBgmDuringWave");
        stepsProp = serializedObject.FindProperty("steps");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        EnsureStyles();

        if (scriptProp != null)
        {
            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.PropertyField(scriptProp);
            }
        }

        // 웨이브 메타데이터 및 테마 BGM 설정
        DrawPropertyIfFound(waveNameProp);
        DrawPropertyIfFound(minUnlockScoreProp);
        DrawPropertyIfFound(weightProp);
        DrawPropertyIfFound(postWaveDelayProp);
        DrawPropertyIfFound(waveBgmProp);
        DrawPropertyIfFound(restoreMainBgmOnEndProp);
        DrawPropertyIfFound(muteMainBgmDuringWaveProp);

        EditorGUILayout.Space(10f);
        DrawStepsSection();

        serializedObject.ApplyModifiedProperties();
    }

    private void EnsureStyles()
    {
        if (stepFoldoutStyle == null)
        {
            stepFoldoutStyle = new GUIStyle(EditorStyles.foldout)
            {
                fontStyle = FontStyle.Bold
            };
        }
    }

    private void DrawStepsSection()
    {
        if (stepsProp == null)
        {
            return;
        }

        // 섹션 헤더 및 상단 '+ 스텝 추가' 버튼
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField($"코스 출격 단계 ({stepsProp.arraySize}개)", EditorStyles.boldLabel);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("+ 스텝 추가", GUILayout.Width(92f), GUILayout.Height(20f)))
            {
                AddNewStep();
            }
        }

        EditorGUILayout.Space(4f);

        if (stepsProp.arraySize == 0)
        {
            EditorGUILayout.HelpBox("등록된 출격 단계가 없습니다. '+ 스텝 추가' 버튼으로 스텝을 추가해 주세요.", MessageType.Info);
            return;
        }

        int deleteIndex = -1;
        int moveFromIndex = -1;
        int moveToIndex = -1;

        for (int i = 0; i < stepsProp.arraySize; i++)
        {
            SerializedProperty stepProp = stepsProp.GetArrayElementAtIndex(i);
            DrawStepPanel(stepProp, i, stepsProp.arraySize, ref deleteIndex, ref moveFromIndex, ref moveToIndex);
            EditorGUILayout.Space(4f);
        }

        if (moveFromIndex >= 0 && moveToIndex >= 0)
        {
            stepsProp.MoveArrayElement(moveFromIndex, moveToIndex);
        }
        else if (deleteIndex >= 0 && deleteIndex < stepsProp.arraySize)
        {
            stepsProp.DeleteArrayElementAtIndex(deleteIndex);
        }

        EditorGUILayout.Space(2f);
        if (GUILayout.Button("+ 스텝 추가", GUILayout.Height(24f)))
        {
            AddNewStep();
        }
    }

    private void DrawStepPanel(
        SerializedProperty stepProp,
        int index,
        int totalCount,
        ref int deleteIndex,
        ref int moveFromIndex,
        ref int moveToIndex)
    {
        SerializedProperty patternProp = stepProp.FindPropertyRelative("pattern");
        SerializedProperty delayProp = stepProp.FindPropertyRelative("delay");
        SerializedProperty speedMultProp = stepProp.FindPropertyRelative("speedMultiplier");

        SerializedProperty spawnSideProp = stepProp.FindPropertyRelative("spawnSide");
        SerializedProperty useRandomHeightProp = stepProp.FindPropertyRelative("useRandomHeight");
        SerializedProperty heightProp = stepProp.FindPropertyRelative("height");
        SerializedProperty flipXProp = stepProp.FindPropertyRelative("flipX");

        SerializedProperty countProp = stepProp.FindPropertyRelative("count");
        SerializedProperty spawnIntervalProp = stepProp.FindPropertyRelative("spawnInterval");
        SerializedProperty formationProp = stepProp.FindPropertyRelative("formation");
        SerializedProperty fanSpreadAngleProp = stepProp.FindPropertyRelative("fanSpreadAngle");

        SerializedProperty trackingModeProp = stepProp.FindPropertyRelative("trackingMode");
        SerializedProperty homingDurationProp = stepProp.FindPropertyRelative("homingDuration");
        SerializedProperty turnSpeedProp = stepProp.FindPropertyRelative("turnSpeed");

        SerializedProperty isPeekRetreatProp = stepProp.FindPropertyRelative("isPeekRetreat");
        SerializedProperty peekInsetDistanceProp = stepProp.FindPropertyRelative("peekInsetDistance");
        SerializedProperty peekHoldDurationProp = stepProp.FindPropertyRelative("peekHoldDuration");

        string patternName = patternProp != null && patternProp.objectReferenceValue != null
            ? patternProp.objectReferenceValue.name
            : "Unassigned";
        string headerTitle = $"Step {index} - {patternName}";

        // 파란색 선택 하이라이트 박스 없이 깔끔한 일반 패널(helpBox)로 렌더링
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            // 스텝 헤더 바: Foldout 제목 + 순서 이동 + 삭제 버튼
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(12f);
                stepProp.isExpanded = EditorGUILayout.Foldout(stepProp.isExpanded, headerTitle, true, stepFoldoutStyle);

                using (new EditorGUI.DisabledScope(index <= 0))
                {
                    if (GUILayout.Button("▲", GUILayout.Width(24f), GUILayout.Height(18f)))
                    {
                        moveFromIndex = index;
                        moveToIndex = index - 1;
                    }
                }

                using (new EditorGUI.DisabledScope(index >= totalCount - 1))
                {
                    if (GUILayout.Button("▼", GUILayout.Width(24f), GUILayout.Height(18f)))
                    {
                        moveFromIndex = index;
                        moveToIndex = index + 1;
                    }
                }

                if (GUILayout.Button("삭제", GUILayout.Width(44f), GUILayout.Height(18f)))
                {
                    deleteIndex = index;
                }
            }

            if (!stepProp.isExpanded)
            {
                return;
            }

            DrawDivider();

            int previousIndent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = previousIndent + 1;

            // 1. 기본 패턴 및 타이밍 ([Header]는 pattern 필드의 PropertyField가 자동 렌더링)
            DrawField(patternProp, PatternLabel);
            DrawField(delayProp, DelayLabel);
            DrawField(speedMultProp, SpeedMultiplierLabel);

            // 2. 스폰 위치 (Spawn)
            DrawDivider();
            DrawField(spawnSideProp, SpawnSideLabel);
            DrawField(useRandomHeightProp, UseRandomHeightLabel);
            bool isRandomHeight = useRandomHeightProp != null && useRandomHeightProp.boolValue;
            using (new EditorGUI.DisabledScope(isRandomHeight))
            {
                DrawField(heightProp, HeightLabel);
            }
            DrawField(flipXProp, FlipXLabel);

            // 3. 개수 및 포메이션 (Formation)
            DrawDivider();
            DrawField(countProp, CountLabel);
            bool isSingleShot = countProp != null && countProp.intValue <= 1;
            using (new EditorGUI.DisabledScope(isSingleShot))
            {
                DrawField(spawnIntervalProp, SpawnIntervalLabel);
            }
            DrawField(formationProp, FormationLabel);
            bool isFanSpread = formationProp != null
                && formationProp.enumValueIndex == (int)MemeFormationType.FanSpread;
            if (isFanSpread)
            {
                DrawField(fanSpreadAngleProp, FanSpreadAngleLabel);
            }

            // 4. 플레이어 추적 (Tracking)
            DrawDivider();
            DrawField(trackingModeProp, TrackingModeLabel);
            bool isHomingActive = trackingModeProp != null
                && trackingModeProp.enumValueIndex == (int)TrackingMode.HomingForDuration;
            using (new EditorGUI.DisabledScope(!isHomingActive))
            {
                DrawField(homingDurationProp, HomingDurationLabel);
                DrawField(turnSpeedProp, TurnSpeedLabel);
            }

            // 5. 등장 후 복귀 (Peek & Retreat)
            DrawDivider();
            DrawField(isPeekRetreatProp, IsPeekRetreatLabel);
            bool isPeekActive = isPeekRetreatProp != null && isPeekRetreatProp.boolValue;
            using (new EditorGUI.DisabledScope(!isPeekActive))
            {
                DrawField(peekInsetDistanceProp, PeekInsetDistanceLabel);
                DrawField(peekHoldDurationProp, PeekHoldDurationLabel);
            }

            EditorGUI.indentLevel = previousIndent;
            EditorGUILayout.Space(2f);
        }
    }

    private void AddNewStep()
    {
        int newIndex = stepsProp.arraySize;
        stepsProp.InsertArrayElementAtIndex(newIndex);
        SerializedProperty newStep = stepsProp.GetArrayElementAtIndex(newIndex);
        InitializeNewStepDefaults(newStep);
    }

    private static void InitializeNewStepDefaults(SerializedProperty stepProp)
    {
        if (stepProp == null)
        {
            return;
        }

        stepProp.isExpanded = true;

        SetObjectRef(stepProp, "pattern", null);
        SetFloat(stepProp, "delay", 0f);
        SetFloat(stepProp, "speedMultiplier", 1f);

        SetEnumIndex(stepProp, "spawnSide", (int)SpawnSideOverride.RandomHorizontal);
        SetBool(stepProp, "useRandomHeight", false);
        SetFloat(stepProp, "height", 0.5f);
        SetBool(stepProp, "flipX", false);

        SetInt(stepProp, "count", 1);
        SetFloat(stepProp, "spawnInterval", 0f);
        SetEnumIndex(stepProp, "formation", (int)MemeFormationType.Single);
        SetFloat(stepProp, "fanSpreadAngle", 45f);

        SetEnumIndex(stepProp, "trackingMode", (int)TrackingMode.None);
        SetFloat(stepProp, "homingDuration", 1.2f);
        SetFloat(stepProp, "turnSpeed", 160f);

        SetBool(stepProp, "isPeekRetreat", false);
        SetFloat(stepProp, "peekInsetDistance", 2.0f);
        SetFloat(stepProp, "peekHoldDuration", 2.5f);
    }

    private static void DrawPropertyIfFound(SerializedProperty prop)
    {
        if (prop != null)
        {
            EditorGUILayout.PropertyField(prop);
        }
    }

    private static void DrawField(SerializedProperty prop, GUIContent label)
    {
        if (prop != null)
        {
            EditorGUILayout.PropertyField(prop, label, false);
        }
    }

    private static void DrawDivider()
    {
        EditorGUILayout.Space(3f);
        Rect rect = EditorGUILayout.GetControlRect(false, 1f);
        Color dividerColor = EditorGUIUtility.isProSkin
            ? new Color(1f, 1f, 1f, 0.14f)
            : new Color(0f, 0f, 0f, 0.16f);
        EditorGUI.DrawRect(rect, dividerColor);
        EditorGUILayout.Space(2f);
    }

    private static void SetObjectRef(SerializedProperty parent, string name, Object value)
    {
        SerializedProperty prop = parent.FindPropertyRelative(name);
        if (prop != null)
        {
            prop.objectReferenceValue = value;
        }
    }

    private static void SetFloat(SerializedProperty parent, string name, float value)
    {
        SerializedProperty prop = parent.FindPropertyRelative(name);
        if (prop != null)
        {
            prop.floatValue = value;
        }
    }

    private static void SetInt(SerializedProperty parent, string name, int value)
    {
        SerializedProperty prop = parent.FindPropertyRelative(name);
        if (prop != null)
        {
            prop.intValue = value;
        }
    }

    private static void SetBool(SerializedProperty parent, string name, bool value)
    {
        SerializedProperty prop = parent.FindPropertyRelative(name);
        if (prop != null)
        {
            prop.boolValue = value;
        }
    }

    private static void SetEnumIndex(SerializedProperty parent, string name, int index)
    {
        SerializedProperty prop = parent.FindPropertyRelative(name);
        if (prop != null)
        {
            prop.enumValueIndex = index;
        }
    }
}
