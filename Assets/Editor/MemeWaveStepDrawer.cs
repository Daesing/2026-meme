using UnityEditor;
using UnityEngine;

[CustomPropertyDrawer(typeof(MemeWaveData.WaveStep))]
public class MemeWaveStepDrawer : PropertyDrawer
{
    private const float DividerTopPadding = 4f;
    private const float DividerHeight = 1f;
    private const float DividerBottomPadding = 2f;
    private const float MinLabelWidth = 118f;
    private const float MaxLabelWidth = 136f;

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

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        float lineHeight = EditorGUIUtility.singleLineHeight;
        float spacing = EditorGUIUtility.standardVerticalSpacing;

        if (!property.isExpanded)
        {
            return lineHeight;
        }

        float totalHeight = lineHeight + spacing;
        float dividerTotalHeight = DividerTopPadding + DividerHeight + DividerBottomPadding;

        // 1. 기본 패턴 및 타이밍
        totalHeight += GetFieldHeight(property.FindPropertyRelative("pattern"), PatternLabel);
        totalHeight += GetFieldHeight(property.FindPropertyRelative("delay"), DelayLabel);
        totalHeight += GetFieldHeight(property.FindPropertyRelative("speedMultiplier"), SpeedMultiplierLabel);

        // 2. 스폰 위치 (Spawn)
        totalHeight += dividerTotalHeight;
        totalHeight += GetFieldHeight(property.FindPropertyRelative("spawnSide"), SpawnSideLabel);
        totalHeight += GetFieldHeight(property.FindPropertyRelative("useRandomHeight"), UseRandomHeightLabel);
        totalHeight += GetFieldHeight(property.FindPropertyRelative("height"), HeightLabel);

        // 3. 개수 및 포메이션 (Formation)
        totalHeight += dividerTotalHeight;
        totalHeight += GetFieldHeight(property.FindPropertyRelative("count"), CountLabel);
        totalHeight += GetFieldHeight(property.FindPropertyRelative("spawnInterval"), SpawnIntervalLabel);
        SerializedProperty formationProp = property.FindPropertyRelative("formation");
        totalHeight += GetFieldHeight(formationProp, FormationLabel);
        if (formationProp != null && formationProp.enumValueIndex == (int)MemeFormationType.FanSpread)
        {
            totalHeight += GetFieldHeight(property.FindPropertyRelative("fanSpreadAngle"), FanSpreadAngleLabel);
        }

        // 4. 플레이어 추적 (Tracking)
        totalHeight += dividerTotalHeight;
        totalHeight += GetFieldHeight(property.FindPropertyRelative("trackingMode"), TrackingModeLabel);
        totalHeight += GetFieldHeight(property.FindPropertyRelative("homingDuration"), HomingDurationLabel);
        totalHeight += GetFieldHeight(property.FindPropertyRelative("turnSpeed"), TurnSpeedLabel);

        return totalHeight + 2f;
    }

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        EditorGUI.BeginProperty(position, label, property);

        float lineHeight = EditorGUIUtility.singleLineHeight;
        float spacing = EditorGUIUtility.standardVerticalSpacing;

        SerializedProperty patternProp = property.FindPropertyRelative("pattern");
        SerializedProperty delayProp = property.FindPropertyRelative("delay");
        SerializedProperty speedMultProp = property.FindPropertyRelative("speedMultiplier");

        SerializedProperty spawnSideProp = property.FindPropertyRelative("spawnSide");
        SerializedProperty useRandomHeightProp = property.FindPropertyRelative("useRandomHeight");
        SerializedProperty heightProp = property.FindPropertyRelative("height");

        SerializedProperty countProp = property.FindPropertyRelative("count");
        SerializedProperty spawnIntervalProp = property.FindPropertyRelative("spawnInterval");
        SerializedProperty formationProp = property.FindPropertyRelative("formation");
        SerializedProperty fanSpreadAngleProp = property.FindPropertyRelative("fanSpreadAngle");

        SerializedProperty trackingModeProp = property.FindPropertyRelative("trackingMode");
        SerializedProperty homingDurationProp = property.FindPropertyRelative("homingDuration");
        SerializedProperty turnSpeedProp = property.FindPropertyRelative("turnSpeed");

        string foldoutTitle = BuildFoldoutTitle(label.text, patternProp);
        Rect foldoutRect = new Rect(position.x, position.y, position.width, lineHeight);
        property.isExpanded = EditorGUI.Foldout(foldoutRect, property.isExpanded, foldoutTitle, true);

        if (property.isExpanded)
        {
            int previousIndent = EditorGUI.indentLevel;
            float previousLabelWidth = EditorGUIUtility.labelWidth;

            EditorGUI.indentLevel = previousIndent + 1;
            EditorGUIUtility.labelWidth = Mathf.Clamp(position.width * 0.42f, MinLabelWidth, MaxLabelWidth);

            float y = position.y + lineHeight + spacing;

            // 1. 기본 패턴 및 타이밍 ([Header]는 patternProp의 PropertyField가 함께 렌더링)
            DrawField(position, ref y, patternProp, PatternLabel);
            DrawField(position, ref y, delayProp, DelayLabel);
            DrawField(position, ref y, speedMultProp, SpeedMultiplierLabel);

            // 2. 스폰 위치 (Spawn)
            DrawDivider(position, ref y);
            DrawField(position, ref y, spawnSideProp, SpawnSideLabel);
            DrawField(position, ref y, useRandomHeightProp, UseRandomHeightLabel);
            bool isRandomHeight = useRandomHeightProp != null && useRandomHeightProp.boolValue;
            using (new EditorGUI.DisabledScope(isRandomHeight))
            {
                DrawField(position, ref y, heightProp, HeightLabel);
            }

            // 3. 개수 및 포메이션 (Formation)
            DrawDivider(position, ref y);
            DrawField(position, ref y, countProp, CountLabel);
            bool isSingleShot = countProp != null && countProp.intValue <= 1;
            using (new EditorGUI.DisabledScope(isSingleShot))
            {
                DrawField(position, ref y, spawnIntervalProp, SpawnIntervalLabel);
            }
            DrawField(position, ref y, formationProp, FormationLabel);
            bool isFanSpread = formationProp != null
                && formationProp.enumValueIndex == (int)MemeFormationType.FanSpread;
            if (isFanSpread)
            {
                DrawField(position, ref y, fanSpreadAngleProp, FanSpreadAngleLabel);
            }

            // 4. 플레이어 추적 (Tracking)
            DrawDivider(position, ref y);
            DrawField(position, ref y, trackingModeProp, TrackingModeLabel);
            bool isHomingActive = trackingModeProp != null
                && trackingModeProp.enumValueIndex == (int)TrackingMode.HomingForDuration;
            using (new EditorGUI.DisabledScope(!isHomingActive))
            {
                DrawField(position, ref y, homingDurationProp, HomingDurationLabel);
                DrawField(position, ref y, turnSpeedProp, TurnSpeedLabel);
            }

            EditorGUIUtility.labelWidth = previousLabelWidth;
            EditorGUI.indentLevel = previousIndent;
        }

        EditorGUI.EndProperty();
    }

    private static string BuildFoldoutTitle(string baseLabel, SerializedProperty patternProp)
    {
        string patternName = patternProp != null && patternProp.objectReferenceValue != null
            ? patternProp.objectReferenceValue.name
            : "Unassigned";
        return $"{baseLabel} - {patternName}";
    }

    private static float GetFieldHeight(SerializedProperty prop, GUIContent label)
    {
        if (prop == null)
        {
            return 0f;
        }

        return EditorGUI.GetPropertyHeight(prop, label, false) + EditorGUIUtility.standardVerticalSpacing;
    }

    private static void DrawDivider(Rect totalRect, ref float y)
    {
        y += DividerTopPadding;
        Rect dividerRect = EditorGUI.IndentedRect(new Rect(totalRect.x, y, totalRect.width, DividerHeight));
        Color dividerColor = EditorGUIUtility.isProSkin
            ? new Color(1f, 1f, 1f, 0.14f)
            : new Color(0f, 0f, 0f, 0.16f);
        EditorGUI.DrawRect(dividerRect, dividerColor);
        y += DividerHeight + DividerBottomPadding;
    }

    private static void DrawField(Rect totalRect, ref float y, SerializedProperty prop, GUIContent label)
    {
        if (prop == null)
        {
            return;
        }

        float height = EditorGUI.GetPropertyHeight(prop, label, false);
        Rect fieldRect = new Rect(totalRect.x, y, totalRect.width, height);
        EditorGUI.PropertyField(fieldRect, prop, label, false);
        y += height + EditorGUIUtility.standardVerticalSpacing;
    }
}
