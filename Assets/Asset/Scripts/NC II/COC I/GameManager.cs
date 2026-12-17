using UnityEngine;
using UnityEngine.InputSystem;

public class GameManager : MonoBehaviour
{
    [Header("Drop Zones (UI rect checks only)")]
    public RectTransform workspaceArea;
    public RectTransform hardwareArea;

    [Header("World Parents")]
    public Transform worldRoot;
    public Transform hardwareStorage;

    [Header("Detail Panel Layers")]
    public GameObject firstLayer;   // top-level hardware editing (was EditingPanel)
    public GameObject secondLayer;  // inner component editing (was InnerEditingPanel)
    public GameObject thirdLayer;   // GPU Phase 1 cable panel (was ThirdLayerPanel)

    [Header("Shared UI")]
    public HardwareAngleIndicator angleIndicator;

    [Header("Cursor")]
    public Texture2D cursorTexture;
    public Vector2 cursorHotspot = Vector2.zero;

    public static GameManager Instance { get; private set; }

    public bool IsEditorOpen { get; private set; } = false;

    public Transform ActiveWorldContainer =>
        TopicManager.Instance != null
            ? (TopicManager.Instance.GetActiveWorldContainer() ?? worldRoot)
            : worldRoot;

    public Transform ActiveHardwareStorageContainer =>
        TopicManager.Instance != null
            ? (TopicManager.Instance.GetActiveHardwareStorageContainer() ?? hardwareStorage)
            : hardwareStorage;

    private PrefabInteraction _activeInteraction;
    private NetworkPrefabInteraction _activeNetworkInteraction;
    private Transform _prefabOriginalParent;
    private Vector3 _prefabOriginalWorldPos;
    private Vector3 _savedObjectLocalScale;

    private MotherboardDetailViewManager _activeMbdvm;
    private GPUPhase1CableInteraction _activeGpuPhase1Panel;
    private FrontPanelConnectorInteraction _activeFrontPanelInteraction;
    private IInPlaceInteraction _activeInPlaceInteraction;

    public void RegisterGPUPhase1Panel(GPUPhase1CableInteraction panel) =>
        _activeGpuPhase1Panel = panel;

    public void RegisterFrontPanelInteraction(FrontPanelConnectorInteraction panel) =>
        _activeFrontPanelInteraction = panel;

    public void RegisterMotherboardDetailView(MotherboardDetailViewManager mbdvm) =>
        _activeMbdvm = mbdvm;

    public void OpenEditorInPlace(IInPlaceInteraction interaction)
    {
        _activeInPlaceInteraction = interaction;
        IsEditorOpen = true;
        InlineNotificationGuide.Instance?.Show();
        interaction.ShowDetail();
        Debug.Log("[GameManager] In-place editor opened.");
    }

    public void RecenterActiveEditor() { }

    private void Update()
    {
        if (Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame) return;

        if (WalkthroughGuideManager.Instance != null && WalkthroughGuideManager.Instance.IsShowing) return;
        if (SpotlightGuideUIManager.Instance != null && SpotlightGuideUIManager.Instance.IsActive) return;

        // Close overlay panels from topmost to bottommost before touching the editor.
        if (HardwareInfoPanel.Instance != null && HardwareInfoPanel.Instance.gameObject.activeSelf)
        {
            HardwareInfoPanel.Instance.Hide();
            return;
        }

        if (UserGuideManager.Instance != null && UserGuideManager.Instance.IsOpen)
        {
            UserGuideManager.Instance.CloseGuide();
            return;
        }

        if (PPEInventoryManager.Instance != null && PPEInventoryManager.Instance.IsOpen)
        {
            PPEInventoryManager.Instance.CloseInventory();
            return;
        }

        if (MainSettingPanelController.Instance != null && MainSettingPanelController.Instance.IsOpen)
        {
            MainSettingPanelController.Instance.ClosePanel();
            return;
        }

        if (IsEditorOpen)
            CloseEditor();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;

        if (cursorTexture != null)
            Cursor.SetCursor(cursorTexture, cursorHotspot, CursorMode.Auto);
    }

    public void OpenNetworkEditor(NetworkPrefabInteraction interaction)
    {
        if (_activeNetworkInteraction != null && _activeNetworkInteraction != interaction)
            _activeNetworkInteraction.OnEditorClosed();

        _activeNetworkInteraction = interaction;
        IsEditorOpen = true;

        SimPanelLayoutManager.Instance?.SyncDetailLayersNow();
        _savedObjectLocalScale = interaction.transform.localScale;
        Canvas.ForceUpdateCanvases();

        _prefabOriginalParent  = interaction.transform.parent;
        _prefabOriginalWorldPos = interaction.transform.position;

        interaction.transform.SetParent(firstLayer.transform, true);
        interaction.ShowDetailCentered();

        if (firstLayer != null)
            firstLayer.SetActive(true);
        else
            Debug.LogError("[GameManager] firstLayer is not assigned.");
    }

    public void OpenEditor(PrefabInteraction interaction)
    {
        if (_activeInteraction != null && _activeInteraction != interaction)
            _activeInteraction.OnEditorClosed();

        _activeInteraction = interaction;
        IsEditorOpen = true;

        // Snap all detail layer rects to match the current workspace bounds (accounts for any
        // tray that may already be collapsed).  Must happen before SetParent so that CenterView
        // uses the correct firstLayer world-space centre.
        SimPanelLayoutManager.Instance?.SyncDetailLayersNow();

        // Save localScale before reparenting — worldPositionStays=true adjusts localScale to
        // maintain world scale relative to the new parent, and we restore it on close to prevent
        // any accumulated drift across open/close cycles.
        _savedObjectLocalScale = interaction.transform.localScale;

        // Force the Canvas to flush its layout before SetParent so world-scale is up-to-date.
        Canvas.ForceUpdateCanvases();

        _activeMbdvm = interaction.GetComponent<MotherboardDetailViewManager>();

        _prefabOriginalParent = interaction.transform.parent;
        _prefabOriginalWorldPos = interaction.transform.position;

        interaction.transform.SetParent(firstLayer.transform, true);
        InlineNotificationGuide.Instance?.Show();
        _activeInteraction.ShowDetailCentered(); // triggers side-effects (phase state, cover, etc.)

        if (firstLayer != null)
            firstLayer.SetActive(true);
        else
            Debug.LogError("GameManager: firstLayer is not assigned in the Inspector!");

        NCIITaskListManager.CheckConditions();
    }

    public void CloseEditor()
    {
        // In-place editor (T2Monitor / UEFI) — just hide the Canvas, no reparenting needed
        if (_activeInPlaceInteraction != null)
        {
            _activeInPlaceInteraction.HideDetail();
            _activeInPlaceInteraction = null;
            IsEditorOpen = false;
            InlineNotificationGuide.Instance?.Hide();
            Debug.Log("[GameManager] In-place editor closed.");
            return;
        }

        // Network editor (COC II hardware) — no inner panels, close directly
        if (_activeNetworkInteraction != null)
        {
            IsEditorOpen = false;
            _activeNetworkInteraction.transform.SetParent(_prefabOriginalParent, true);
            _activeNetworkInteraction.transform.position   = _prefabOriginalWorldPos;
            _activeNetworkInteraction.transform.localScale = _savedObjectLocalScale;
            _activeNetworkInteraction.OnEditorClosed();
            _activeNetworkInteraction = null;
            if (firstLayer  != null) firstLayer.SetActive(false);
            if (secondLayer != null) secondLayer.SetActive(false);
            if (thirdLayer  != null) thirdLayer.SetActive(false);
            return;
        }

        if (_activeGpuPhase1Panel != null && _activeGpuPhase1Panel.IsPanelOpen)
        {
            _activeGpuPhase1Panel.ClosePanel();
            return;
        }

        if (_activeFrontPanelInteraction != null && _activeFrontPanelInteraction.IsPanelOpen)
        {
            _activeFrontPanelInteraction.ClosePanel();
            return;
        }

        // MB's inner panel (Heatsink / CPU / RAM / SSD) must close before MB itself.
        // This handles both workspace (MB in firstLayer) and SU context (MB in secondLayer).
        if (_activeMbdvm != null && _activeMbdvm.IsInnerPanelOpen)
        {
            _activeMbdvm.CloseInnerPanel();
            return;
        }

        if (_activeInteraction != null)
        {
            DetailViewManager dvm = _activeInteraction.GetComponent<DetailViewManager>();
            if (dvm != null && dvm.IsInnerPanelOpen)
            {
                dvm.CloseInnerPanel();
                return;
            }
        }

        IsEditorOpen = false;

        if (_activeInteraction != null)
        {
            _activeInteraction.transform.SetParent(_prefabOriginalParent, true);
            _activeInteraction.transform.position   = _prefabOriginalWorldPos;
            _activeInteraction.transform.localScale = _savedObjectLocalScale;

            _activeInteraction.OnEditorClosed();
            _activeInteraction = null;
        }

        // Re-clamp in case the workspace was resized while the panel was open.
        WorkspaceZoomController.Instance?.ClampObjectsToWorkspace();

        _activeMbdvm = null;
        _activeGpuPhase1Panel = null;
        _activeFrontPanelInteraction = null;

        NCIITaskListManager.CheckConditions();

        // Layers are now siblings — close all explicitly
        if (firstLayer != null) firstLayer.SetActive(false);
        if (secondLayer != null) secondLayer.SetActive(false);
        if (thirdLayer != null) thirdLayer.SetActive(false);
        angleIndicator?.Hide();
        InlineNotificationGuide.Instance?.Hide();
    }
}
