using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class ModuleSetupPanel : MonoBehaviour
{
    public enum PanelMode { Create, Edit }

    [Header("Panel Root")]
    public GameObject panelRoot;

    [Header("Common UI")]
    public TMP_InputField nameInput;
    public Image previewImage;
    public Button prevButton;
    public Button nextButton;
    public TMP_Text pageLabel;
    public Button addImageButton;
    public Button exitButton;
    public Sprite defaultPreviewSprite;

    [Header("Create Mode UI")]
    public Button addModuleButton;

    [Header("Edit Mode UI")]
    public TMP_Dropdown editModuleDropdown;
    public Button contentDeleteButton;
    public Button moduleDeleteButton;
    public Button restoreOriginalButton;
    public Button doneButton;

    private UserModuleRepository _repo;
    private CSSModuleManager _manager;
    private PanelMode _mode;

    // ── Create mode state ────────────────────────────────────────
    private string _newModuleId;
    private List<RuntimePage> _createPages = new List<RuntimePage>();
    private int _createCurrentPage;

    // ── Edit mode state ──────────────────────────────────────────
    private List<RuntimeModule> _sessionModules;
    private List<string> _editPendingFiles = new List<string>();     // new files copied this session
    private List<string> _editDeletedFiles = new List<string>();     // pre-existing files removed this session
    private int _editCurrentModuleIndex = -1;
    private int _editCurrentPage;
    private bool _suppressDropdown;

    // ─────────────────────────────────────────────────────────────
    // Init
    // ─────────────────────────────────────────────────────────────

    public void Initialize(UserModuleRepository repo, CSSModuleManager manager)
    {
        _repo = repo;
        _manager = manager;

        addImageButton.onClick.AddListener(OnAddImage);
        exitButton.onClick.AddListener(OnExit);
        prevButton.onClick.AddListener(OnPrev);
        nextButton.onClick.AddListener(OnNext);

        addModuleButton.onClick.AddListener(OnAddModule);

        editModuleDropdown.onValueChanged.AddListener(OnEditDropdownChanged);
        contentDeleteButton.onClick.AddListener(OnContentDelete);
        moduleDeleteButton.onClick.AddListener(OnModuleDelete);
        restoreOriginalButton.onClick.AddListener(OnRestoreOriginal);
        doneButton.onClick.AddListener(OnDone);

        panelRoot.SetActive(false);
    }

    // ─────────────────────────────────────────────────────────────
    // Open
    // ─────────────────────────────────────────────────────────────

    public void OpenForCreate()
    {
        _mode = PanelMode.Create;
        _newModuleId = Guid.NewGuid().ToString("N");
        _createPages.Clear();
        _createCurrentPage = 0;
        nameInput.text = "";

        SetModeUI(PanelMode.Create);
        RefreshCreateView();
        panelRoot.SetActive(true);
    }

    public void OpenForEdit(List<RuntimeModule> currentModules)
    {
        _mode = PanelMode.Edit;
        _editPendingFiles.Clear();
        _editDeletedFiles.Clear();
        _editCurrentModuleIndex = -1;
        _editCurrentPage = 0;

        _sessionModules = new List<RuntimeModule>();
        foreach (var rm in currentModules)
            _sessionModules.Add(rm.DeepCopy());

        SetModeUI(PanelMode.Edit);
        PopulateEditDropdown();

        nameInput.text = "";
        RefreshEditView();
        panelRoot.SetActive(true);
    }

    void ClosePanel(bool refreshManager)
    {
        panelRoot.SetActive(false);
        if (refreshManager)
            _manager.OnPanelClosed();
    }

    // ─────────────────────────────────────────────────────────────
    // UI mode switch
    // ─────────────────────────────────────────────────────────────

    void SetModeUI(PanelMode mode)
    {
        bool isCreate = mode == PanelMode.Create;
        addModuleButton.gameObject.SetActive(isCreate);
        editModuleDropdown.gameObject.SetActive(!isCreate);
        contentDeleteButton.gameObject.SetActive(!isCreate);
        moduleDeleteButton.gameObject.SetActive(!isCreate);
        restoreOriginalButton.gameObject.SetActive(!isCreate);
        doneButton.gameObject.SetActive(!isCreate);
    }

    // ─────────────────────────────────────────────────────────────
    // Shared — Add Image (NativeFilePicker)
    // ─────────────────────────────────────────────────────────────

    void OnAddImage()
    {
#if UNITY_EDITOR
        string path = UnityEditor.EditorUtility.OpenFilePanelWithFilters(
            "Select Image", "",
            new string[] { "Image files", "png,jpg,jpeg", "All files", "*" });
        if (!string.IsNullOrEmpty(path))
            OnFilesPicked(new string[] { path });
#else
        if (!NativeFilePicker.IsFilePickerBusy())
        {
            NativeFilePicker.PickMultipleFiles(OnFilesPicked,
                NativeFilePicker.ConvertExtensionToFileType("jpg"),
                NativeFilePicker.ConvertExtensionToFileType("jpeg"),
                NativeFilePicker.ConvertExtensionToFileType("png"));
        }
#endif
    }

    void OnFilesPicked(string[] paths)
    {
        if (paths == null || paths.Length == 0) return;

        if (_mode == PanelMode.Create)
        {
            foreach (var path in paths)
                AddImageToCreate(path);
        }
        else
        {
            foreach (var path in paths)
                AddImageToEdit(path);
        }
    }

    // ─────────────────────────────────────────────────────────────
    // Shared — Navigation
    // ─────────────────────────────────────────────────────────────

    void OnPrev()
    {
        if (_mode == PanelMode.Create)
        {
            _createCurrentPage = Mathf.Max(0, _createCurrentPage - 1);
            RefreshCreateView();
        }
        else
        {
            _editCurrentPage = Mathf.Max(0, _editCurrentPage - 1);
            RefreshEditView();
        }
    }

    void OnNext()
    {
        if (_mode == PanelMode.Create)
        {
            _createCurrentPage = Mathf.Min(_createPages.Count - 1, _createCurrentPage + 1);
            RefreshCreateView();
        }
        else
        {
            if (_editCurrentModuleIndex < 0) return;
            int total = _sessionModules[_editCurrentModuleIndex].pages.Count;
            _editCurrentPage = Mathf.Min(total - 1, _editCurrentPage + 1);
            RefreshEditView();
        }
    }

    // ─────────────────────────────────────────────────────────────
    // Create Mode Logic
    // ─────────────────────────────────────────────────────────────

    void AddImageToCreate(string sourcePath)
    {
        var (destPath, sprite) = _repo.CopyAndLoadImage(sourcePath, _newModuleId);
        if (sprite == null) return;

        var pageData = new ModulePageData { type = "file", filePath = destPath };
        _createPages.Add(new RuntimePage { data = pageData, sprite = sprite, isPendingFile = true });
        _createCurrentPage = _createPages.Count - 1;
        RefreshCreateView();
    }

    void RefreshCreateView()
    {
        int total = _createPages.Count;

        if (total == 0)
        {
            previewImage.sprite = defaultPreviewSprite;
            pageLabel.text = "0 / 0";
            prevButton.interactable = false;
            nextButton.interactable = false;
            return;
        }

        previewImage.sprite = _createPages[_createCurrentPage].sprite ?? defaultPreviewSprite;
        pageLabel.text = $"{_createCurrentPage + 1} / {total}";
        prevButton.interactable = _createCurrentPage > 0;
        nextButton.interactable = _createCurrentPage < total - 1;
    }

    void OnAddModule()
    {
        string moduleName = nameInput.text.Trim();
        if (string.IsNullOrEmpty(moduleName) || _createPages.Count == 0) return;

        var entry = new ModuleEntryData
        {
            id = _newModuleId,
            name = moduleName,
            isBuiltIn = false,
            builtInArrayIndex = -1,
            pages = new List<ModulePageData>()
        };

        foreach (var pg in _createPages)
            entry.pages.Add(pg.data);

        _repo.AppendModule(entry);
        ClosePanel(true);
    }

    // ─────────────────────────────────────────────────────────────
    // Edit Mode Logic
    // ─────────────────────────────────────────────────────────────

    void PopulateEditDropdown()
    {
        _suppressDropdown = true;
        editModuleDropdown.ClearOptions();

        var options = new List<string>();
        foreach (var rm in _sessionModules)
            if (!rm.pendingDelete)
                options.Add(rm.data.name);

        editModuleDropdown.AddOptions(options);
        _suppressDropdown = false;
    }

    void OnEditDropdownChanged(int dropdownIndex)
    {
        if (_suppressDropdown) return;

        // Apply any pending rename before switching away
        ApplyPendingRename();

        int sessionIndex = DropdownIndexToSessionIndex(dropdownIndex);
        _editCurrentModuleIndex = sessionIndex;
        _editCurrentPage = 0;

        nameInput.text = sessionIndex >= 0 ? _sessionModules[sessionIndex].data.name : "";
        RefreshEditView();
    }

    void AddImageToEdit(string sourcePath)
    {
        if (_editCurrentModuleIndex < 0) return;
        var mod = _sessionModules[_editCurrentModuleIndex];

        var (destPath, sprite) = _repo.CopyAndLoadImage(sourcePath, mod.data.id);
        if (sprite == null) return;

        var pageData = new ModulePageData { type = "file", filePath = destPath };
        mod.data.pages.Add(pageData);
        mod.pages.Add(new RuntimePage { data = pageData, sprite = sprite, isPendingFile = true });
        _editPendingFiles.Add(destPath);

        _editCurrentPage = mod.pages.Count - 1;
        RefreshEditView();
    }

    void OnContentDelete()
    {
        if (_editCurrentModuleIndex < 0) return;
        var mod = _sessionModules[_editCurrentModuleIndex];
        if (mod.pages.Count == 0) return;

        var page = mod.pages[_editCurrentPage];

        // Track file for deletion on commit if it was pre-existing (not added this session)
        if (page.data.type == "file" && !page.isPendingFile)
            _editDeletedFiles.Add(page.data.filePath);

        mod.pages.RemoveAt(_editCurrentPage);
        mod.data.pages.RemoveAt(_editCurrentPage);

        _editCurrentPage = Mathf.Clamp(_editCurrentPage, 0, Mathf.Max(0, mod.pages.Count - 1));
        RefreshEditView();
    }

    void OnModuleDelete()
    {
        if (_editCurrentModuleIndex < 0) return;
        var mod = _sessionModules[_editCurrentModuleIndex];

        // Collect pre-existing file pages for deletion on commit
        foreach (var pg in mod.pages)
            if (pg.data.type == "file" && !pg.isPendingFile)
                _editDeletedFiles.Add(pg.data.filePath);

        mod.pendingDelete = true;
        _editCurrentModuleIndex = -1;
        _editCurrentPage = 0;

        PopulateEditDropdown();
        nameInput.text = "";
        RefreshEditView();
    }

    void OnRestoreOriginal()
    {
        if (_editCurrentModuleIndex < 0) return;
        var mod = _sessionModules[_editCurrentModuleIndex];
        if (!mod.data.isBuiltIn) return;

        // Track any user-added file pages on this module for cleanup on commit
        foreach (var pg in mod.pages)
            if (pg.data.type == "file" && !pg.isPendingFile)
                _editDeletedFiles.Add(pg.data.filePath);

        var restored = _repo.GetDefaultBuiltIn(mod.data.builtInArrayIndex);
        if (restored == null) return;

        _sessionModules[_editCurrentModuleIndex] = restored;
        _editCurrentPage = 0;
        nameInput.text = restored.data.name;

        // Update the dropdown label for this entry
        int dropdownIndex = SessionIndexToDropdownIndex(_editCurrentModuleIndex);
        if (dropdownIndex >= 0 && dropdownIndex < editModuleDropdown.options.Count)
        {
            editModuleDropdown.options[dropdownIndex].text = restored.data.name;
            editModuleDropdown.RefreshShownValue();
        }

        RefreshEditView();
    }

    void ApplyPendingRename()
    {
        if (_editCurrentModuleIndex < 0) return;
        string newName = nameInput.text.Trim();
        if (string.IsNullOrEmpty(newName)) return;

        var mod = _sessionModules[_editCurrentModuleIndex];
        if (mod.data.name == newName) return;

        mod.data.name = newName;

        int dropdownIndex = SessionIndexToDropdownIndex(_editCurrentModuleIndex);
        if (dropdownIndex >= 0 && dropdownIndex < editModuleDropdown.options.Count)
        {
            editModuleDropdown.options[dropdownIndex].text = newName;
            editModuleDropdown.RefreshShownValue();
        }
    }

    void RefreshEditView()
    {
        bool hasModule = _editCurrentModuleIndex >= 0;

        contentDeleteButton.interactable = hasModule;
        moduleDeleteButton.interactable = hasModule;
        addImageButton.interactable = hasModule;
        restoreOriginalButton.gameObject.SetActive(hasModule && _editCurrentModuleIndex >= 0
            && _sessionModules[_editCurrentModuleIndex].data.isBuiltIn);

        if (!hasModule)
        {
            previewImage.sprite = defaultPreviewSprite;
            pageLabel.text = "0 / 0";
            prevButton.interactable = false;
            nextButton.interactable = false;
            return;
        }

        var mod = _sessionModules[_editCurrentModuleIndex];
        int total = mod.pages.Count;

        if (total == 0)
        {
            previewImage.sprite = defaultPreviewSprite;
            pageLabel.text = "0 / 0";
            prevButton.interactable = false;
            nextButton.interactable = false;
        }
        else
        {
            previewImage.sprite = mod.pages[_editCurrentPage].sprite ?? defaultPreviewSprite;
            pageLabel.text = $"{_editCurrentPage + 1} / {total}";
            prevButton.interactable = _editCurrentPage > 0;
            nextButton.interactable = _editCurrentPage < total - 1;
        }
    }

    // ─────────────────────────────────────────────────────────────
    // Done / Exit
    // ─────────────────────────────────────────────────────────────

    void OnDone()
    {
        ApplyPendingRename();
        _repo.Commit(_sessionModules, _editPendingFiles, _editDeletedFiles);
        ClosePanel(true);
    }

    void OnExit()
    {
        if (_mode == PanelMode.Create)
        {
            _repo.CleanupCreateSession(_newModuleId);
        }
        else
        {
            _repo.CleanupEditSession(_editPendingFiles);
        }
        ClosePanel(false);
    }

    // ─────────────────────────────────────────────────────────────
    // Index Helpers
    // ─────────────────────────────────────────────────────────────

    int DropdownIndexToSessionIndex(int dropdownIndex)
    {
        int count = 0;
        for (int i = 0; i < _sessionModules.Count; i++)
        {
            if (_sessionModules[i].pendingDelete) continue;
            if (count == dropdownIndex) return i;
            count++;
        }
        return -1;
    }

    int SessionIndexToDropdownIndex(int sessionIndex)
    {
        int count = 0;
        for (int i = 0; i < _sessionModules.Count; i++)
        {
            if (_sessionModules[i].pendingDelete) continue;
            if (i == sessionIndex) return count;
            count++;
        }
        return -1;
    }

    // ─────────────────────────────────────────────────────────────
    // Cleanup
    // ─────────────────────────────────────────────────────────────

    void OnDestroy()
    {
        addImageButton.onClick.RemoveListener(OnAddImage);
        exitButton.onClick.RemoveListener(OnExit);
        prevButton.onClick.RemoveListener(OnPrev);
        nextButton.onClick.RemoveListener(OnNext);
        addModuleButton.onClick.RemoveListener(OnAddModule);
        editModuleDropdown.onValueChanged.RemoveListener(OnEditDropdownChanged);
        contentDeleteButton.onClick.RemoveListener(OnContentDelete);
        moduleDeleteButton.onClick.RemoveListener(OnModuleDelete);
        restoreOriginalButton.onClick.RemoveListener(OnRestoreOriginal);
        doneButton.onClick.RemoveListener(OnDone);
    }
}
