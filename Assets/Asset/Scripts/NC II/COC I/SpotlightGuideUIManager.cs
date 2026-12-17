/*
 * ================================================================
 *  UNITY SETUP GUIDE — SpotlightGuideUIManager
 * ================================================================
 *
 *  Product-tour / spotlight overlay that highlights each major UI
 *  element one at a time. Shown every time the scene is entered.
 *  Close button is locked until the player reaches the last entry.
 *
 * ----------------------------------------------------------------
 *  STEP 1 — Create SpotlightOverlayCanvas (dark panel)
 *    a) New GameObject: "SpotlightOverlayCanvas"
 *    b) Canvas:  Render Mode = Screen Space - Camera
 *                Render Camera = <same camera used by your game canvases>
 *    c) CanvasScaler: match your project settings
 *    d) GraphicRaycaster (blocks input to game UI below)
 *    e) Child Image: "DarkPanel"
 *         Anchor/Stretch = full screen
 *         Color = (0, 0, 0, 0.75)
 *         Raycast Target = true
 *    f) Starts INACTIVE
 *
 *  STEP 2 — Create SpotlightCanvas (description + nav)
 *    a) New GameObject: "SpotlightCanvas"
 *    b) Canvas:  Render Mode = Screen Space - Camera
 *                Render Camera = <same camera>
 *    c) CanvasScaler: match your project settings
 *    d) GraphicRaycaster
 *    e) Build the UI hierarchy (starts INACTIVE):
 *
 *       SpotlightCanvas
 *         └─ DescriptionPanel  (anchored bottom-center, e.g. 900×160px)
 *              ├─ TitleText       (TMP_Text)   ← bold entry title
 *              ├─ DescriptionText (TMP_Text)   ← explanation text
 *              ├─ CounterText     (TMP_Text)   ← "2 / 6"
 *              └─ NavigationBar
 *                   ├─ PrevButton   (Button)
 *                   ├─ NextButton   (Button)
 *                   └─ CloseButton  (Button)   ← non-interactable until last entry reached
 *
 *  STEP 3 — Add SpotlightGuideUIManager to any scene GameObject
 *    Wire all Inspector fields below.
 *    Set overlayCanvas  → SpotlightOverlayCanvas
 *    Set spotlightCanvas → SpotlightCanvas
 *
 *  STEP 4 — Fill "Entries" in the Inspector
 *    Each entry: target RectTransform, title, description.
 *    Order = spotlight order.
 *
 *  STEP 5 — Integrate GameManager ESC guard
 *    In GameManager.Update(), the first line already checks
 *    WalkthroughGuideManager.IsShowing — a matching guard for
 *    SpotlightGuideUIManager.IsActive has been added there too.
 *
 *  SORT ORDER NOTE:
 *    Sort orders are assigned dynamically at StartTour() by scanning
 *    all active root Canvases and placing the three spotlight layers
 *    (+1, +2, +3) above the current maximum. No hardcoded values.
 *
 *  DEV SHORTCUT:
 *    Hold Ctrl + Shift + 8 + 9 to force-dismiss the tour without
 *    marking it as seen (so it shows again on next play).
 * ================================================================
 */

using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class SpotlightGuideUIManager : MonoBehaviour
{
    public static SpotlightGuideUIManager Instance { get; private set; }


    // ----------------------------------------------------------------
    //  Data model
    // ----------------------------------------------------------------

    [System.Serializable]
    public class SpotlightEntry
    {
        [Tooltip("The UI element to spotlight. Must NOT be inside a RectMask2D/ScrollRect parent.")]
        public RectTransform target;
        public string title = "Entry Title";
        [TextArea(2, 5)]
        public string description = string.Empty;
    }

    // ----------------------------------------------------------------
    //  Inspector — Canvases
    // ----------------------------------------------------------------

    [Header("Canvases")]
    [Tooltip("Screen Space - Camera canvas containing only the full-screen dark panel.")]
    [SerializeField] private Canvas overlayCanvas;
    [Tooltip("Screen Space - Camera canvas containing the description panel and navigation buttons.")]
    [SerializeField] private Canvas spotlightCanvas;

    // ----------------------------------------------------------------
    //  Inspector — Spotlight UI
    // ----------------------------------------------------------------

    [Header("Description Panel")]
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text descriptionText;
    [SerializeField] private TMP_Text counterText;

    [Header("Navigation")]
    [SerializeField] private Button prevButton;
    [SerializeField] private Button nextButton;
    [SerializeField] private Button closeButton;

    // ----------------------------------------------------------------
    //  Inspector — Entries
    // ----------------------------------------------------------------

    [Header("Entries")]
    [SerializeField] private List<SpotlightEntry> entries = new();

    // ----------------------------------------------------------------
    //  Inspector — Pulse Animation
    // ----------------------------------------------------------------

    [Header("Pulse Animation")]
    [Tooltip("How much larger the element grows at peak. 1.08 = 8% bigger than normal.")]
    [SerializeField] private float pulseScale = 1.08f;
    [Tooltip("Duration of one full pulse cycle (grow → shrink) in seconds.")]
    [SerializeField] private float pulseDuration = 0.7f;

    // ----------------------------------------------------------------
    //  Private state
    // ----------------------------------------------------------------

    private int _currentIndex;
    private int _maxIndexReached;

    // Tracks the Canvas component added/modified on the current target.
    private Canvas _tempCanvas;
    private bool   _tempCanvasWasPreExisting;
    private bool   _originalOverrideSorting;
    private int    _originalSortingOrder;

    // Pulse animation state.
    private Coroutine _pulseCoroutine;
    private Vector3   _originalScale;

    public bool IsActive { get; private set; }

    // ----------------------------------------------------------------
    //  Unity lifecycle
    // ----------------------------------------------------------------

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    private void Start()
    {
        if (prevButton  != null) prevButton.onClick.AddListener(OnPrev);
        if (nextButton  != null) nextButton.onClick.AddListener(OnNext);
        if (closeButton != null) closeButton.onClick.AddListener(OnClose);

        SetCanvasesActive(false);

        if (entries.Count > 0)
            Invoke(nameof(StartTour), 0.5f);
    }

    private void Update()
    {
        if (!IsActive) return;

        var kb = Keyboard.current;
        if (kb != null &&
            kb.ctrlKey.isPressed  &&
            kb.shiftKey.isPressed &&
            kb.digit8Key.isPressed &&
            kb.digit9Key.isPressed)
        {
            ForceSkip();
        }
    }

    // ----------------------------------------------------------------
    //  Tour control
    // ----------------------------------------------------------------

    public void StartTour()
    {
        if (entries.Count == 0) return;

        IsActive         = true;
        _currentIndex    = 0;
        _maxIndexReached = 0;

        ApplyDynamicSortOrders();
        SetCanvasesActive(true);
        ShowEntry(0);
    }

    private void ApplyDynamicSortOrders()
    {
        int highest = 0;

        Canvas[] allCanvases = FindObjectsByType<Canvas>(FindObjectsSortMode.None);
        foreach (Canvas c in allCanvases)
        {
            if (c == overlayCanvas || c == spotlightCanvas) continue;
            if (!c.isRootCanvas) continue;
            if (c.sortingOrder > highest)
                highest = c.sortingOrder;
        }

        // Layer stack:
        //   highest + 1 → overlayCanvas   (dark panel, hides game UI)
        //   highest + 2 → target element  (assigned in ShowEntry)
        //   highest + 3 → spotlightCanvas (description + nav, above target)
        overlayCanvas.sortingOrder   = highest + 1;
        spotlightCanvas.sortingOrder = highest + 3;
    }

    private void ShowEntry(int index)
    {
        RemoveTempCanvas();

        _currentIndex = index;
        if (_currentIndex > _maxIndexReached)
            _maxIndexReached = _currentIndex;

        SpotlightEntry entry = entries[index];

        if (entry.target != null)
            AttachTempCanvas(entry.target.gameObject);

        if (titleText       != null) titleText.text       = entry.title;
        if (descriptionText != null) descriptionText.text = entry.description;
        if (counterText     != null) counterText.text     = $"{index + 1} / {entries.Count}";

        RefreshButtons();
    }

    // ----------------------------------------------------------------
    //  Temp Canvas management
    // ----------------------------------------------------------------

    private void AttachTempCanvas(GameObject target)
    {
        // If the target already has a Canvas, preserve its original values.
        _tempCanvas = target.GetComponent<Canvas>();
        _tempCanvasWasPreExisting = _tempCanvas != null;

        if (!_tempCanvasWasPreExisting)
            _tempCanvas = target.AddComponent<Canvas>();

        _originalOverrideSorting = _tempCanvas.overrideSorting;
        _originalSortingOrder    = _tempCanvas.sortingOrder;

        _tempCanvas.overrideSorting = true;
        _tempCanvas.sortingOrder    = overlayCanvas.sortingOrder + 1; // between overlay and spotlightCanvas

        _originalScale   = target.transform.localScale;
        _pulseCoroutine  = StartCoroutine(PulseTarget(target.transform));
    }

    private IEnumerator PulseTarget(Transform target)
    {
        float t = 0f;
        while (true)
        {
            t += Time.unscaledDeltaTime;
            // Sine wave: 0 → 1 → 0 over pulseDuration seconds.
            float sin   = (Mathf.Sin(t * Mathf.PI * 2f / pulseDuration) + 1f) * 0.5f;
            float scale = Mathf.Lerp(1f, pulseScale, sin);
            target.localScale = _originalScale * scale;
            yield return null;
        }
    }

    private void RemoveTempCanvas()
    {
        if (_tempCanvas == null) return;

        if (_pulseCoroutine != null)
        {
            StopCoroutine(_pulseCoroutine);
            _pulseCoroutine = null;
            _tempCanvas.transform.localScale = _originalScale;
        }

        if (_tempCanvasWasPreExisting)
        {
            // Restore the original values instead of destroying.
            _tempCanvas.overrideSorting = _originalOverrideSorting;
            _tempCanvas.sortingOrder    = _originalSortingOrder;
        }
        else
        {
            Destroy(_tempCanvas);
        }

        _tempCanvas = null;
    }

    // ----------------------------------------------------------------
    //  Navigation
    // ----------------------------------------------------------------

    private void OnPrev()
    {
        if (_currentIndex > 0)
            ShowEntry(_currentIndex - 1);
    }

    private void OnNext()
    {
        if (_currentIndex < entries.Count - 1)
            ShowEntry(_currentIndex + 1);
    }

    private void OnClose()
    {
        RemoveTempCanvas();
        IsActive = false;
        SetCanvasesActive(false);
    }

    private void RefreshButtons()
    {
        bool isFirst = _currentIndex == 0;
        bool isLast  = _currentIndex == entries.Count - 1;
        bool allSeen = _maxIndexReached >= entries.Count - 1;

        if (prevButton  != null) prevButton.interactable  = !isFirst;
        if (nextButton  != null) nextButton.interactable  = !isLast;
        if (closeButton != null) closeButton.interactable = allSeen;
    }

    // ----------------------------------------------------------------
    //  Helpers
    // ----------------------------------------------------------------

    private void SetCanvasesActive(bool active)
    {
        if (overlayCanvas   != null) overlayCanvas.gameObject.SetActive(active);
        if (spotlightCanvas != null) spotlightCanvas.gameObject.SetActive(active);
    }

    private void ForceSkip()
    {
        RemoveTempCanvas();
        IsActive = false;
        SetCanvasesActive(false);
        Debug.Log("[SpotlightGuideUIManager] Force-skipped via dev shortcut (Ctrl+Shift+8+9). Tour NOT marked as seen.");
    }
}
