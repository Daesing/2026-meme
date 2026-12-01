using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class TitleScreenUI : MonoBehaviour
{
    private const string BestScorePrefsKey = "MemeLicense_BestScore";
    private const string FilledGaugeHex = "#00E5FF";
    private const string EmptyGaugeHex = "#7A9EA6";

    private sealed class ButtonFeedbackState
    {
        public Button Button;
        public RectTransform Rect;
        public Vector3 BaseScale = Vector3.one;
        public bool HasCachedScale;
        public bool IsHovered;
        public bool IsPressed;
        public float PunchTimer;
        public EventTrigger Trigger;
        public EventTrigger.Entry EnterEntry;
        public EventTrigger.Entry ExitEntry;
        public EventTrigger.Entry DownEntry;
        public EventTrigger.Entry UpEntry;
    }

    [Header("UI References")]
    [SerializeField] private GameObject titlePanel;
    [SerializeField] private Button startExamButton;
    [SerializeField] private TMP_Text bestScoreText;
    [SerializeField] private string bestScoreFormat = "{0:N0}점";
    [SerializeField] private TMP_Text examCodeText;
    [SerializeField] private RectTransform titleTextRect;

    [Header("Volume Settings")]
    [SerializeField] private Button bgmVolumeButton;
    [SerializeField] private TMP_Text bgmVolumeText;
    [SerializeField] private Button sfxVolumeButton;
    [SerializeField] private TMP_Text sfxVolumeText;

    [Header("Title Animation")]
    [SerializeField, Min(0f)] private float titleFloatAmplitude = 8f;
    [SerializeField, Min(0f)] private float titleFloatSpeed = 2.2f;
    [SerializeField, Min(0f)] private float titleScaleAmplitude = 0.035f;
    [SerializeField, Min(0f)] private float titleScaleSpeed = 1.8f;

    [Header("Start Button Feedback")]
    [SerializeField, Min(0.5f)] private float buttonHoverScale = 1.05f;
    [SerializeField, Min(0.5f)] private float buttonPressScale = 0.95f;
    [SerializeField, Min(1f)] private float buttonScaleLerpSpeed = 16f;
    [SerializeField] private AudioClip buttonHoverSfx;
    [SerializeField] private AudioClip buttonClickSfx;
    [SerializeField, Range(0f, 1f)] private float buttonSfxVolume = 1f;

    [Header("Input Options")]
    [SerializeField] private bool allowKeyboardStart = true;

    private readonly ButtonFeedbackState startButtonFeedback = new ButtonFeedbackState();
    private readonly ButtonFeedbackState bgmButtonFeedback = new ButtonFeedbackState();
    private readonly ButtonFeedbackState sfxButtonFeedback = new ButtonFeedbackState();

    private bool areButtonsBound;
    private bool isTitleVisible;
    private bool hasTriggeredStart;
    private bool hasCachedTitleTransform;
    private float animationTime;
    private int currentBgmLevel = AudioManager.MaxVolumeLevel;
    private int currentSfxLevel = AudioManager.MaxVolumeLevel;
    private Vector2 titleBaseAnchoredPos;
    private Vector3 titleBaseScale = Vector3.one;
    private GameManager subscribedGameManager;

    private void Awake()
    {
        CacheAnimationTargets();
        BindButtons();
    }

    private void OnEnable()
    {
        UpdateBestScoreDisplay();
        SyncVolumeDisplaysFromState();
    }

    private void Start()
    {
        CacheAnimationTargets();
        BindButtons();

        GameManager manager = GameManager.Instance;
        if (manager != null)
        {
            SubscribeExamStarted(manager);

            if (manager.IsGameStarted || !manager.ShouldWaitForTitle)
            {
                hasTriggeredStart = true;
                SetTitleVisible(false);
                return;
            }
        }

        Time.timeScale = 1f;
        UpdateBestScoreDisplay();
        SyncVolumeDisplaysFromState();
        EnsureDefaultExamCodeText();
        SetTitleVisible(true);
    }

    private void Update()
    {
        if (!isTitleVisible || hasTriggeredStart)
        {
            return;
        }

        if (GameManager.Instance != null && GameManager.Instance.IsGameStarted)
        {
            SetTitleVisible(false);
            return;
        }

        UpdateTitleVisuals(Time.unscaledDeltaTime);

        if (allowKeyboardStart && IsKeyboardStartPressed())
        {
            HandleStartExamClicked();
        }
    }

    private void OnDisable()
    {
        ResetAnimatedTransforms();
    }

    private void OnDestroy()
    {
        UnbindButtons();
        UnsubscribeExamStarted();
    }

    public void HandleStartExamClicked()
    {
        if (hasTriggeredStart)
        {
            return;
        }

        hasTriggeredStart = true;
        startButtonFeedback.IsHovered = false;
        startButtonFeedback.IsPressed = false;
        PlayButtonClickSfx();
        Time.timeScale = 1f;
        SetTitleVisible(false);

        if (GameManager.Instance != null)
        {
            GameManager.Instance.StartExam();
        }
    }

    public void HandleBgmVolumeClicked()
    {
        if (!isTitleVisible || hasTriggeredStart)
        {
            return;
        }

        currentBgmLevel = (currentBgmLevel + 1) % (AudioManager.MaxVolumeLevel + 1);
        ApplyBgmVolumeLevel(currentBgmLevel);
        TriggerClickPunch(bgmButtonFeedback);
        PlayButtonClickSfx();
    }

    public void HandleSfxVolumeClicked()
    {
        if (!isTitleVisible || hasTriggeredStart)
        {
            return;
        }

        currentSfxLevel = (currentSfxLevel + 1) % (AudioManager.MaxVolumeLevel + 1);
        ApplySfxVolumeLevel(currentSfxLevel);
        TriggerClickPunch(sfxButtonFeedback);
        PlayButtonClickSfx();
    }

    private void HandleExamStarted()
    {
        hasTriggeredStart = true;
        SetTitleVisible(false);
    }

    private void UpdateBestScoreDisplay()
    {
        if (bestScoreText == null)
        {
            return;
        }

        float savedBestScore = Mathf.Max(0f, PlayerPrefs.GetFloat(BestScorePrefsKey, 0f));
        int displayBestScore = Mathf.FloorToInt(savedBestScore);
        string format = string.IsNullOrEmpty(bestScoreFormat) ? "{0:N0}점" : bestScoreFormat;
        bestScoreText.text = string.Format(format, displayBestScore);
    }

    private void SyncVolumeDisplaysFromState()
    {
        if (AudioManager.Instance != null)
        {
            currentBgmLevel = AudioManager.Instance.BgmVolumeLevel;
            currentSfxLevel = AudioManager.Instance.SfxVolumeLevel;
        }
        else
        {
            currentBgmLevel = Mathf.Clamp(PlayerPrefs.GetInt(AudioManager.BgmVolumeLevelPrefsKey, AudioManager.MaxVolumeLevel), 0, AudioManager.MaxVolumeLevel);
            currentSfxLevel = Mathf.Clamp(PlayerPrefs.GetInt(AudioManager.SfxVolumeLevelPrefsKey, AudioManager.MaxVolumeLevel), 0, AudioManager.MaxVolumeLevel);
        }

        RefreshVolumeTexts();
    }

    private void ApplyBgmVolumeLevel(int level)
    {
        int clampedLevel = Mathf.Clamp(level, 0, AudioManager.MaxVolumeLevel);
        currentBgmLevel = clampedLevel;

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.SetBgmVolumeLevel(clampedLevel, savePrefs: true);
        }
        else
        {
            PlayerPrefs.SetInt(AudioManager.BgmVolumeLevelPrefsKey, clampedLevel);
            PlayerPrefs.Save();
        }

        RefreshVolumeTexts();
    }

    private void ApplySfxVolumeLevel(int level)
    {
        int clampedLevel = Mathf.Clamp(level, 0, AudioManager.MaxVolumeLevel);
        currentSfxLevel = clampedLevel;

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.SetSfxVolumeLevel(clampedLevel, savePrefs: true);
        }
        else
        {
            PlayerPrefs.SetInt(AudioManager.SfxVolumeLevelPrefsKey, clampedLevel);
            PlayerPrefs.Save();
        }

        RefreshVolumeTexts();
    }

    private void RefreshVolumeTexts()
    {
        if (bgmVolumeText != null)
        {
            bgmVolumeText.text = $"② 사운드 설정 (BGM)  [ - {BuildVolumeGauge(currentBgmLevel)} + ]";
        }

        if (sfxVolumeText != null)
        {
            sfxVolumeText.text = $"③ 효과음 설정 (SFX)  [ - {BuildVolumeGauge(currentSfxLevel)} + ]";
        }
    }

    private static string BuildVolumeGauge(int level)
    {
        int filledCount = Mathf.Clamp(level, 0, AudioManager.MaxVolumeLevel);
        int emptyCount = AudioManager.MaxVolumeLevel - filledCount;

        string filled = filledCount > 0 ? $"<color={FilledGaugeHex}>{new string('■', filledCount)}</color>" : string.Empty;
        string empty = emptyCount > 0 ? $"<color={EmptyGaugeHex}>{new string('□', emptyCount)}</color>" : string.Empty;
        return filled + empty;
    }

    private void EnsureDefaultExamCodeText()
    {
        if (examCodeText != null && string.IsNullOrWhiteSpace(examCodeText.text))
        {
            examCodeText.text = "수험번호 : 2026-MEME-0001";
        }
    }

    private void SetTitleVisible(bool visible)
    {
        isTitleVisible = visible;
        if (!visible)
        {
            ResetAnimatedTransforms();
        }

        GameObject targetPanel = titlePanel != null ? titlePanel : gameObject;
        if (targetPanel != null && targetPanel.activeSelf != visible)
        {
            targetPanel.SetActive(visible);
        }
    }

    private void CacheAnimationTargets()
    {
        if (!hasCachedTitleTransform && titleTextRect != null)
        {
            titleBaseAnchoredPos = titleTextRect.anchoredPosition;
            titleBaseScale = titleTextRect.localScale;
            hasCachedTitleTransform = true;
        }

        CacheButtonFeedbackTarget(startButtonFeedback, startExamButton);
        CacheButtonFeedbackTarget(bgmButtonFeedback, bgmVolumeButton);
        CacheButtonFeedbackTarget(sfxButtonFeedback, sfxVolumeButton);
    }

    private static void CacheButtonFeedbackTarget(ButtonFeedbackState state, Button button)
    {
        state.Button = button;
        if (state.HasCachedScale || button == null)
        {
            return;
        }

        state.Rect = button.GetComponent<RectTransform>();
        if (state.Rect != null)
        {
            state.BaseScale = state.Rect.localScale;
            state.HasCachedScale = true;
        }
    }

    private void UpdateTitleVisuals(float unscaledDeltaTime)
    {
        animationTime += unscaledDeltaTime;

        if (hasCachedTitleTransform && titleTextRect != null)
        {
            float floatOffsetY = Mathf.Sin(animationTime * titleFloatSpeed) * titleFloatAmplitude;
            float scaleFactor = 1f + Mathf.Sin(animationTime * titleScaleSpeed) * titleScaleAmplitude;
            titleTextRect.anchoredPosition = titleBaseAnchoredPos + new Vector2(0f, floatOffsetY);
            titleTextRect.localScale = titleBaseScale * scaleFactor;
        }

        UpdateButtonScale(startButtonFeedback, unscaledDeltaTime);
        UpdateButtonScale(bgmButtonFeedback, unscaledDeltaTime);
        UpdateButtonScale(sfxButtonFeedback, unscaledDeltaTime);
    }

    private void UpdateButtonScale(ButtonFeedbackState state, float unscaledDeltaTime)
    {
        if (!state.HasCachedScale || state.Rect == null)
        {
            return;
        }

        if (state.PunchTimer > 0f)
        {
            state.PunchTimer = Mathf.Max(0f, state.PunchTimer - unscaledDeltaTime);
        }

        float targetScaleMultiplier = (state.IsPressed || state.PunchTimer > 0f)
            ? buttonPressScale
            : (state.IsHovered ? buttonHoverScale : 1f);
        Vector3 targetScale = state.BaseScale * targetScaleMultiplier;
        float lerpFactor = 1f - Mathf.Exp(-buttonScaleLerpSpeed * unscaledDeltaTime);
        state.Rect.localScale = Vector3.Lerp(state.Rect.localScale, targetScale, lerpFactor);
    }

    private static void TriggerClickPunch(ButtonFeedbackState state)
    {
        if (state == null)
        {
            return;
        }

        state.PunchTimer = 0.08f;
    }

    private void ResetAnimatedTransforms()
    {
        animationTime = 0f;

        if (hasCachedTitleTransform && titleTextRect != null)
        {
            titleTextRect.anchoredPosition = titleBaseAnchoredPos;
            titleTextRect.localScale = titleBaseScale;
        }

        ResetButtonFeedback(startButtonFeedback);
        ResetButtonFeedback(bgmButtonFeedback);
        ResetButtonFeedback(sfxButtonFeedback);
    }

    private static void ResetButtonFeedback(ButtonFeedbackState state)
    {
        state.IsHovered = false;
        state.IsPressed = false;
        state.PunchTimer = 0f;

        if (state.HasCachedScale && state.Rect != null)
        {
            state.Rect.localScale = state.BaseScale;
        }
    }

    private void BindButtons()
    {
        if (areButtonsBound)
        {
            return;
        }

        if (startExamButton != null)
        {
            startExamButton.onClick.AddListener(HandleStartExamClicked);
            BindButtonPointerEvents(startButtonFeedback, startExamButton);
        }

        if (bgmVolumeButton != null)
        {
            bgmVolumeButton.onClick.AddListener(HandleBgmVolumeClicked);
            BindButtonPointerEvents(bgmButtonFeedback, bgmVolumeButton);
        }

        if (sfxVolumeButton != null)
        {
            sfxVolumeButton.onClick.AddListener(HandleSfxVolumeClicked);
            BindButtonPointerEvents(sfxButtonFeedback, sfxVolumeButton);
        }

        areButtonsBound = true;
    }

    private void UnbindButtons()
    {
        if (!areButtonsBound)
        {
            return;
        }

        if (startExamButton != null)
        {
            startExamButton.onClick.RemoveListener(HandleStartExamClicked);
        }

        if (bgmVolumeButton != null)
        {
            bgmVolumeButton.onClick.RemoveListener(HandleBgmVolumeClicked);
        }

        if (sfxVolumeButton != null)
        {
            sfxVolumeButton.onClick.RemoveListener(HandleSfxVolumeClicked);
        }

        UnbindButtonPointerEvents(startButtonFeedback);
        UnbindButtonPointerEvents(bgmButtonFeedback);
        UnbindButtonPointerEvents(sfxButtonFeedback);
        areButtonsBound = false;
    }

    // ponytail: 추후 다른 화면에도 동일 버튼 연출이 필요해지면 공용 UIButtonFeedback 컴포넌트로 분리
    private void BindButtonPointerEvents(ButtonFeedbackState state, Button button)
    {
        if (button == null || state.Trigger != null)
        {
            return;
        }

        EventTrigger trigger = button.GetComponent<EventTrigger>();
        if (trigger == null)
        {
            trigger = button.gameObject.AddComponent<EventTrigger>();
        }

        state.Button = button;
        state.Trigger = trigger;
        state.EnterEntry = CreateTriggerEntry(EventTriggerType.PointerEnter, _ => HandleButtonPointerEnter(state));
        state.ExitEntry = CreateTriggerEntry(EventTriggerType.PointerExit, _ => HandleButtonPointerExit(state));
        state.DownEntry = CreateTriggerEntry(EventTriggerType.PointerDown, _ => HandleButtonPointerDown(state));
        state.UpEntry = CreateTriggerEntry(EventTriggerType.PointerUp, _ => HandleButtonPointerUp(state));

        trigger.triggers.Add(state.EnterEntry);
        trigger.triggers.Add(state.ExitEntry);
        trigger.triggers.Add(state.DownEntry);
        trigger.triggers.Add(state.UpEntry);
    }

    private static void UnbindButtonPointerEvents(ButtonFeedbackState state)
    {
        if (state.Trigger == null)
        {
            return;
        }

        state.Trigger.triggers.Remove(state.EnterEntry);
        state.Trigger.triggers.Remove(state.ExitEntry);
        state.Trigger.triggers.Remove(state.DownEntry);
        state.Trigger.triggers.Remove(state.UpEntry);

        state.EnterEntry = null;
        state.ExitEntry = null;
        state.DownEntry = null;
        state.UpEntry = null;
        state.Trigger = null;
    }

    private static EventTrigger.Entry CreateTriggerEntry(EventTriggerType eventType, UnityEngine.Events.UnityAction<BaseEventData> callback)
    {
        EventTrigger.Entry entry = new EventTrigger.Entry { eventID = eventType };
        entry.callback.AddListener(callback);
        return entry;
    }

    private void HandleButtonPointerEnter(ButtonFeedbackState state)
    {
        if (!isTitleVisible || hasTriggeredStart || state.Button == null || !state.Button.interactable)
        {
            return;
        }

        state.IsHovered = true;
        PlayButtonHoverSfx();
    }

    private static void HandleButtonPointerExit(ButtonFeedbackState state)
    {
        state.IsHovered = false;
        state.IsPressed = false;
    }

    private void HandleButtonPointerDown(ButtonFeedbackState state)
    {
        if (!isTitleVisible || hasTriggeredStart || state.Button == null || !state.Button.interactable)
        {
            return;
        }

        state.IsPressed = true;
    }

    private static void HandleButtonPointerUp(ButtonFeedbackState state)
    {
        state.IsPressed = false;
    }

    private void PlayButtonHoverSfx()
    {
        if (AudioManager.Instance == null || buttonHoverSfx == null)
        {
            return;
        }

        AudioManager.Instance.PlaySFX(buttonHoverSfx, buttonSfxVolume);
    }

    private void PlayButtonClickSfx()
    {
        if (AudioManager.Instance == null)
        {
            return;
        }

        if (buttonClickSfx != null)
        {
            AudioManager.Instance.PlaySFX(buttonClickSfx, buttonSfxVolume);
            return;
        }

        AudioManager.Instance.PlayButtonClickSfx(buttonSfxVolume);
    }

    private void SubscribeExamStarted(GameManager manager)
    {
        if (manager == null || subscribedGameManager == manager)
        {
            return;
        }

        UnsubscribeExamStarted();
        manager.OnExamStarted += HandleExamStarted;
        subscribedGameManager = manager;
    }

    private void UnsubscribeExamStarted()
    {
        if (subscribedGameManager != null)
        {
            subscribedGameManager.OnExamStarted -= HandleExamStarted;
            subscribedGameManager = null;
        }
    }

    private static bool IsKeyboardStartPressed()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            return keyboard.enterKey.wasPressedThisFrame
                || keyboard.numpadEnterKey.wasPressedThisFrame
                || keyboard.spaceKey.wasPressedThisFrame;
        }

        return false;
#else
        return Input.GetKeyDown(KeyCode.Return)
            || Input.GetKeyDown(KeyCode.KeypadEnter)
            || Input.GetKeyDown(KeyCode.Space);
#endif
    }
}
