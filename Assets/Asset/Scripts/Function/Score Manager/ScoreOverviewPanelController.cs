/*
 * ================================================================
 *  ScoreOverviewPanelController  — lesson selection all-COC panel
 * ================================================================
 *  PLACEMENT
 *    Attach to a persistent (always-active) parent of ScoreOverviewPanel,
 *    or directly on ScoreOverviewPanel (Awake fires even on inactive
 *    scene objects).
 *    Wire a "Score Overview" button → LessonSelectionController.OpenScoreOverview()
 *
 *  HIERARCHY
 *    ScoreOverviewPanel  (starts inactive)
 *      ├── CloseButton              → OnClick: Close()
 *      └── COC Parent               HorizontalLayoutGroup — owns all card positions
 *            ├── COC IV Score Panel  (sibling 0 — deepest layer)
 *            │     ├── Image + Button   (whole card; button wired by this script)
 *            │     └── ContentGroup     (parent wrapping all TMP_Text children)
 *            │           ├── DifficultyLabel    TMP_Text
 *            │           ├── PerformanceValue   TMP_Text
 *            │           ├── AccuracyValue      TMP_Text
 *            │           ├── TimeDurationValue  TMP_Text
 *            │           ├── TotalValue         TMP_Text
 *            │           └── NotPlayedLabel     TMP_Text
 *            ├── COC III Score Panel  (sibling 1)
 *            ├── COC II Score Panel   (sibling 2)
 *            └── COC I Score Panel    (sibling 3 — top layer, starts active)
 *
 *  INSPECTOR — cocSections array
 *    [0] → COC I   components
 *    [1] → COC II  components
 *    [2] → COC III components
 *    [3] → COC IV  components
 *    cocParent → the COC Parent RectTransform (HLG owner)
 *
 *  STACK BEHAVIOUR
 *    HLG on COC Parent owns all card positions; negative spacing creates
 *    the peek/overlap effect. On click, SetAsLastSibling() reorders the
 *    card, ForceRebuildLayoutImmediate snaps HLG to the new order, then
 *    a coroutine fades color/opacity. This script never touches anchoredPosition.
 * ================================================================
 */

using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ScoreOverviewPanelController : MonoBehaviour
{
    public static ScoreOverviewPanelController Instance { get; private set; }

    [Serializable]
    public class COCSectionData
    {
        public Image      cardImage;
        public Button     cardButton;
        public GameObject contentGroup;
        public TMP_Text   difficultyLabel;
        public TMP_Text   performanceValue;
        public TMP_Text   accuracyValue;
        public TMP_Text   timeDurationValue;
        public TMP_Text   totalValue;
        public TMP_Text   notPlayedLabel;
        public TMP_Text   completionDateValue;
        public TMP_Text   timeAttemptValue;
    }

    [SerializeField] private GameObject       panel;
    [SerializeField] private RectTransform    cocParent;
    [SerializeField] private COCSectionData[] cocSections = new COCSectionData[4];

    [Header("Animation")]
    [SerializeField] private float animationDuration = 0.3f;

    [Header("Inactive Card Appearance")]
    [SerializeField] private Color inactiveColor = new Color(0.4f, 0.4f, 0.4f, 0.7f);

    private bool      _isAnimating;
    private Coroutine _animCoroutine;

    // ── Lifecycle ─────────────────────────────────────────────────────────────

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;

        for (int i = 0; i < 4; i++)
        {
            int idx = i;
            cocSections[i].cardButton.onClick.AddListener(() => OnCardClicked(idx));
        }
    }

    // ── Public API ────────────────────────────────────────────────────────────

    public void Open()
    {
        if (_animCoroutine != null) { StopCoroutine(_animCoroutine); _animCoroutine = null; }
        _isAnimating = false;

        Refresh();
        panel.SetActive(true);
        InitializeStack();
    }

    public void Close()
    {
        panel.SetActive(false);
    }

    // ── Stack initialisation (snap, no animation) ─────────────────────────────

    private void InitializeStack()
    {
        LayoutRebuilder.ForceRebuildLayoutImmediate(cocParent);

        for (int i = 0; i < 4; i++)
        {
            bool active = cocSections[i].cardButton.transform.GetSiblingIndex() == 3;

            cocSections[i].cardImage.color = active ? Color.white : inactiveColor;
            cocSections[i].contentGroup?.SetActive(active);
        }
    }

    // ── Card click ────────────────────────────────────────────────────────────

    private void OnCardClicked(int cocIndex)
    {
        if (_isAnimating) return;
        if (cocSections[cocIndex].cardButton.transform.GetSiblingIndex() == 3) return;

        // Disable content on the outgoing active card before reorder.
        for (int i = 0; i < 4; i++)
        {
            if (cocSections[i].cardButton.transform.GetSiblingIndex() == 3)
            {
                cocSections[i].contentGroup?.SetActive(false);
                break;
            }
        }

        cocSections[cocIndex].cardButton.transform.SetAsLastSibling();
        LayoutRebuilder.ForceRebuildLayoutImmediate(cocParent);

        if (_animCoroutine != null) StopCoroutine(_animCoroutine);
        _animCoroutine = StartCoroutine(AnimateStack(cocIndex));
    }

    // ── Animation coroutine (color/opacity only — HLG owns positions) ─────────

    private IEnumerator AnimateStack(int newActiveIdx)
    {
        _isAnimating = true;

        Color[] startColor = new Color[4];
        Color[] endColor   = new Color[4];

        for (int i = 0; i < 4; i++)
        {
            bool active    = cocSections[i].cardButton.transform.GetSiblingIndex() == 3;
            startColor[i]  = cocSections[i].cardImage.color;
            endColor[i]    = active ? Color.white : inactiveColor;
        }

        float elapsed = 0f;
        while (elapsed < animationDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / animationDuration));

            for (int i = 0; i < 4; i++)
                cocSections[i].cardImage.color = Color.Lerp(startColor[i], endColor[i], t);

            yield return null;
        }

        // Snap to final values, then update interactive state.
        for (int i = 0; i < 4; i++)
        {
            bool active = cocSections[i].cardButton.transform.GetSiblingIndex() == 3;
            cocSections[i].cardImage.color = endColor[i];
            cocSections[i].contentGroup?.SetActive(active);
        }

        _isAnimating = false;
    }

    // ── Data population ───────────────────────────────────────────────────────

    private void Refresh()
    {
        var mgr = COCScoreManager.Instance;
        if (mgr == null) return;

        for (int i = 0; i < 4; i++)
        {
            var section = cocSections[i];
            if (section == null) continue;

            COCScoreData data = mgr.GetSavedScore(i);

            if (!data.isPlayed)
            {
                SetText(section.difficultyLabel,    "—");
                SetText(section.performanceValue,   "0");
                SetText(section.accuracyValue,      "0");
                SetText(section.timeDurationValue,  "0");
                SetText(section.totalValue,         "0");
                SetText(section.completionDateValue, "—");
                SetText(section.timeAttemptValue,   "—");
                if (section.notPlayedLabel != null)
                    section.notPlayedLabel.gameObject.SetActive(true);
            }
            else
            {
                bool hard = data.difficulty == Difficulty.Hard;

                SetText(section.difficultyLabel,    data.difficulty.ToString());
                SetText(section.performanceValue,   $"{data.performancePts:F1}");
                SetText(section.accuracyValue,      $"{data.accuracyPts:F1}");
                SetText(section.timeDurationValue,  hard ? $"{data.timePts:F1}" : "N/A");
                SetText(section.totalValue,         $"{data.totalPts:F1}");
                SetText(section.completionDateValue, data.completionDateTime.ToString("M/d/yyyy"));
                SetText(section.timeAttemptValue,   data.completionDateTime.ToString("h:mm tt"));
                if (section.notPlayedLabel != null)
                    section.notPlayedLabel.gameObject.SetActive(false);
            }
        }
    }

    private static void SetText(TMP_Text tmp, string value)
    {
        if (tmp != null) tmp.text = value;
    }
}
