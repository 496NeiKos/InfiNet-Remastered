using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;
using System.Collections.Generic;

public class CSSModuleManager : MonoBehaviour
{
    [Header("Viewer UI")]
    public TMP_Dropdown moduleDropdown;
    public Image contentImage;
    public Button prevButton;
    public Button nextButton;
    public TMP_Text pageCounterText;

    [Header("Builder UI")]
    public Button builderToggleButton;
    public GameObject builderButtons;   // parent containing newModuleButton + editModuleButton
    public Button newModuleButton;
    public Button editModuleButton;

    [Header("Panel")]
    public ModuleSetupPanel setupPanel;

    [Header("Built-in Module Content")]
    public ModuleData[] modules;

    [Serializable]
    public class ModuleData
    {
        public string moduleName;
        public Sprite[] pages;
    }

    private UserModuleRepository _repo;
    private List<RuntimeModule> _runtimeModules = new List<RuntimeModule>();
    private int _currentPage;

    // ─────────────────────────────────────────────────────────────
    // Lifecycle
    // ─────────────────────────────────────────────────────────────

    void Start()
    {
        _repo = new UserModuleRepository();
        _repo.Initialize(modules);
        setupPanel.Initialize(_repo, this);

        moduleDropdown.onValueChanged.AddListener(OnModuleSelected);
        prevButton.onClick.AddListener(OnPrev);
        nextButton.onClick.AddListener(OnNext);
        builderToggleButton.onClick.AddListener(ToggleBuilderMode);
        newModuleButton.onClick.AddListener(OnNewModule);
        editModuleButton.onClick.AddListener(OnEditModule);

        builderButtons.SetActive(false);

        RefreshModuleList();

        int savedIndex = Mathf.Clamp(ModuleSessionData.SelectedModuleIndex, 0, Mathf.Max(0, _runtimeModules.Count - 1));
        moduleDropdown.SetValueWithoutNotify(savedIndex);
        LoadModule(savedIndex);
    }

    void OnDestroy()
    {
        moduleDropdown.onValueChanged.RemoveListener(OnModuleSelected);
        prevButton.onClick.RemoveListener(OnPrev);
        nextButton.onClick.RemoveListener(OnNext);
        builderToggleButton.onClick.RemoveListener(ToggleBuilderMode);
        newModuleButton.onClick.RemoveListener(OnNewModule);
        editModuleButton.onClick.RemoveListener(OnEditModule);
    }

    // ─────────────────────────────────────────────────────────────
    // Module List
    // ─────────────────────────────────────────────────────────────

    public void RefreshModuleList()
    {
        _runtimeModules = _repo.LoadAll();

        moduleDropdown.onValueChanged.RemoveListener(OnModuleSelected);
        moduleDropdown.ClearOptions();

        var options = new List<string>();
        foreach (var rm in _runtimeModules)
            options.Add(rm.data.name);

        moduleDropdown.AddOptions(options);
        moduleDropdown.onValueChanged.AddListener(OnModuleSelected);
    }

    // Called by ModuleSetupPanel after a commit (Done or Add).
    public void OnPanelClosed()
    {
        int prevIndex = moduleDropdown.value;
        RefreshModuleList();

        int clampedIndex = Mathf.Clamp(prevIndex, 0, Mathf.Max(0, _runtimeModules.Count - 1));
        moduleDropdown.SetValueWithoutNotify(clampedIndex);
        ModuleSessionData.SelectedModuleIndex = clampedIndex;
        LoadModule(clampedIndex);
    }

    // ─────────────────────────────────────────────────────────────
    // Viewer
    // ─────────────────────────────────────────────────────────────

    void OnModuleSelected(int index)
    {
        ModuleSessionData.SelectedModuleIndex = index;
        LoadModule(index);
    }

    void LoadModule(int index)
    {
        _currentPage = 0;
        RefreshPage();
    }

    void OnPrev()
    {
        if (_runtimeModules.Count == 0) return;
        _currentPage = Mathf.Max(0, _currentPage - 1);
        RefreshPage();
    }

    void OnNext()
    {
        if (_runtimeModules.Count == 0) return;
        int index = Mathf.Clamp(moduleDropdown.value, 0, _runtimeModules.Count - 1);
        int total = _runtimeModules[index].pages.Count;
        _currentPage = Mathf.Min(total - 1, _currentPage + 1);
        RefreshPage();
    }

    void RefreshPage()
    {
        if (_runtimeModules.Count == 0)
        {
            contentImage.gameObject.SetActive(false);
            pageCounterText.text = "0 / 0";
            prevButton.interactable = false;
            nextButton.interactable = false;
            return;
        }

        int index = Mathf.Clamp(moduleDropdown.value, 0, _runtimeModules.Count - 1);
        var mod = _runtimeModules[index];
        int total = mod.pages.Count;

        if (total == 0)
        {
            contentImage.gameObject.SetActive(false);
            pageCounterText.text = "0 / 0";
            prevButton.interactable = false;
            nextButton.interactable = false;
            return;
        }

        contentImage.gameObject.SetActive(true);
        contentImage.sprite = mod.pages[_currentPage].sprite;
        pageCounterText.text = $"{_currentPage + 1} / {total}";
        prevButton.interactable = _currentPage > 0;
        nextButton.interactable = _currentPage < total - 1;
    }

    // ─────────────────────────────────────────────────────────────
    // Builder Mode
    // ─────────────────────────────────────────────────────────────

    void ToggleBuilderMode()
    {
        bool active = !builderButtons.activeSelf;
        builderButtons.SetActive(active);
    }

    void OnNewModule()
    {
        setupPanel.OpenForCreate();
    }

    void OnEditModule()
    {
        setupPanel.OpenForEdit(_runtimeModules);
    }
}
