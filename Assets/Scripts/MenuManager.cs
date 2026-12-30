using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MenuManager : MonoBehaviour
{
    public static MenuManager Instance;
    public const string StartMenuId = "start";
    private const string MainMenuId = "main";
    public const string QuickPlayMenuId = "quickplay";
    private const string OptionsMenuId = "options";
    private const string ExitMenuId = "exit";

    public enum MenuAction
    {
        None,
        ShowMenu,
        StartGame,
        PlaySelectedSong,
        PlayCachedSong,
        PlaySongFromPath,
        Back,
        ConfirmExit,
        QuitGame,
        QualityZero,
        QualityOne,
        QualityTwo,
        QualityThree,
        QualityFour,
        RewiredRemap,
        ToggleAutoPlayMod,
        ToggleGamepadMod,
        ToggleNoFailMod,
        ToggleVenueMod,
        ToggleLiteMode,
        SwapInstrument,
        ToggleAnyFretMod,
        SwapDifficulty,
        ToggleVSync,
        AdjustNoteSpeed,
        ResumeSong,
        RestartSong,
        ExitMainMenu,
        ExitDesktop,
        PlayAllSongs,
        ToggleOSMod,
        ToggleHWMod,
        ToggleFullscreen,
        NotImplemented,
        IncrementAudioOffset,
        LaunchCalibration,
        LaunchFreestyleDrums,
        MMDFreeCam,
        LoadModelFromPath,
        LoadScene
    }

    [Serializable]
    public class MenuScreen
    {
        public string id;
        public GameObject panel;
        public bool showLogo = true;
        public bool enableBG = true;
        public Selectable firstSelected;
    }

    [Serializable]
    public class MenuButtonBinding
    {
        public Button button;
        public MenuAction action = MenuAction.ShowMenu;
        public string[] actionArgs;
        public string targetMenuId;
        public int legacySubmitIndex = -1;
        public string toolTip;
    }

    [Header("Scene References")]
    public GameObject logoObject;
    public GameObject toolTipObject;
    public string currentToolTip;

    [Header("Flexible Menu Setup")]
    public string firstMenuId = StartMenuId;
    public List<MenuScreen> menuScreens = new List<MenuScreen>();
    public List<MenuButtonBinding> menuButtons = new List<MenuButtonBinding>();
    public bool useDefaultSceneLayout = true;
    public bool selectFirstControlOnOpen = true;

    [Header("Song Selection")]
    public UGUIMenuList songList;
    public Color accentColor = Color.blue;
    public string currentPreviewingSongPath = string.Empty;
    public int currentPreviewingID = 0;

    private readonly Dictionary<string, MenuScreen> screensById = new Dictionary<string, MenuScreen>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<int, MenuButtonBinding> legacySubmitBindings = new Dictionary<int, MenuButtonBinding>();
    private string currentMenuId = string.Empty;
    private bool isLaunchingSong;
    private bool lastTextBoxFocusState;
    private GameObject lastTooltipSelection;

    private void Update()
    {
        GameObject selected = EventSystem.current != null
            ? EventSystem.current.currentSelectedGameObject
            : null;

        TMP_InputField inputField = selected != null
            ? selected.GetComponentInParent<TMP_InputField>()
            : null;
        bool isTextBoxFocused = inputField != null && inputField.isFocused;
        OldInputManager inputManager = OldInputManager.Instance;
        if (inputManager != null && isTextBoxFocused != lastTextBoxFocusState)
        {
            inputManager.SetIsTextBoxFocused(isTextBoxFocused);
            lastTextBoxFocusState = isTextBoxFocused;
        }

        if (isTextBoxFocused && Input.GetKeyDown(KeyCode.Tab))
        {
            SelectNextControl();
        }

        if (selected != lastTooltipSelection)
        {
            lastTooltipSelection = selected;
            UpdateToolTipText();
        }
    }

    public void UpdateToolTipText()
    {
        Button selectedButton = EventSystem.current != null &&
            EventSystem.current.currentSelectedGameObject != null
                ? EventSystem.current.currentSelectedGameObject.GetComponent<Button>()
                : null;

        currentToolTip = string.Empty;

        if (selectedButton != null)
        {
            foreach (MenuButtonBinding binding in menuButtons)
            {
                if (binding != null && binding.button == selectedButton)
                {
                    currentToolTip = binding.toolTip ?? string.Empty;
                    break;
                }
            }
        }

        if (toolTipObject != null)
        {
            TMP_Text tooltipText = toolTipObject.GetComponent<TMP_Text>();
            if (tooltipText == null)
            {
                tooltipText = toolTipObject.GetComponentInChildren<TMP_Text>(true);
            }

            if (tooltipText != null)
            {
                tooltipText.text = currentToolTip;
            }
        }
    }



    private void Awake()
    {
        Instance = this;
        RebuildLookups();
        WireButtons();
        ShowMenu(string.IsNullOrWhiteSpace(firstMenuId) ? StartMenuId : firstMenuId);
    }

    public void OpenMenu(string menuId)
    {
        ShowMenu(menuId);
    }

    public void OpenQuickPlayPanel()
    {
        ShowMenu(QuickPlayMenuId);
    }

    public void OpenOptionsPanel()
    {
        ShowMenu(OptionsMenuId);
    }

    public bool IsMenuOpen(string menuId)
    {
        return string.Equals(currentMenuId, menuId, StringComparison.OrdinalIgnoreCase);
    }

    public void SetCurrentPreview(string songPath, int cachedSongId)
    {
        currentPreviewingSongPath = songPath ?? string.Empty;
        currentPreviewingID = cachedSongId;
    }


    public void Submit(int menuIndex = 0)
    {
        if (isLaunchingSong)
        {
            return;
        }

        if (menuIndex == 1)
        {
            if (IsMenuOpen(QuickPlayMenuId))
            {
                PlaySelectedSong();
                return;
            }
            else
            {
                ShowMenu(QuickPlayMenuId);
                return;
            }
        }

        if (menuIndex == 4)
        {
            ShowMenu(OptionsMenuId);
            return;
        }

        if (legacySubmitBindings.TryGetValue(menuIndex, out MenuButtonBinding binding))
        {
            RunMenuAction(binding.action, binding.targetMenuId, binding.actionArgs);
            return;
        }

        if (IsMenuOpen(ExitMenuId))
        {
            ShowMenu(MainMenuId);
        }
        else if (IsMenuOpen(StartMenuId))
        {
            ShowMenu(MainMenuId);
        }
        SFXPlayer.Instance.PlayClip("submit");
    }

    public void SubmitCurrentSelection()
    {
        if (EventSystem.current == null || EventSystem.current.currentSelectedGameObject == null)
        {
            Submit();
            return;
        }

        Button button = EventSystem.current.currentSelectedGameObject.GetComponent<Button>();
        if (button != null && button.IsInteractable())
        {
            button.onClick.Invoke();
            return;
        }

        Submit();
    }

    public void SelectNextControl()
    {
        SelectSiblingControl(1);
    }

    public void SelectPreviousControl()
    {
        SelectSiblingControl(-1);
    }

    public void Exit()
    {
        SFXPlayer.Instance.PlayClip("exit");
        MMDCam.Instance.freeFly = false;
        if (IsMenuOpen(QuickPlayMenuId))
        {
            StopPreviewAudio();
            accentColor = Color.blue;
            ShowMenu(MainMenuId);
        }
        else if (IsMenuOpen(OptionsMenuId))
        {
            ShowMenu(MainMenuId);
        }
        else if (IsMenuOpen(MainMenuId))
        {
            ShowMenu(ExitMenuId);
        }
        else if (IsMenuOpen(ExitMenuId))
        {
            QuitGame();
        }
        else if (IsMenuOpen(StartMenuId))
        {
            ShowMenu(MainMenuId);
        }
        else if (IsMenuOpen("null"))
        {
            if (SceneManager.GetSceneByName("Gameplay").isLoaded && GameManager.Instance.inSong) // if null menu was loaded and in gameplay
            {
                return;
            }
            else
            {
                ShowMenu(MainMenuId);
            }
        }
        else if (IsMenuOpen(currentMenuId))
        {
            ShowMenu(MainMenuId);
        }
    }

    public void PlaySelectedSong()
    {
        if (!IsMenuOpen(QuickPlayMenuId))
        {
            return;
        }
        if (isLaunchingSong)
        {
            return;
        }

        if ((string.IsNullOrEmpty(currentPreviewingSongPath) || currentPreviewingID <= 0) && songList != null)
        {
            if (songList.TryGetSelectedSong(out string selectedPath, out int selectedId))
            {
                SetCurrentPreview(selectedPath, selectedId);
            }
        }

        if (string.IsNullOrEmpty(currentPreviewingSongPath) || currentPreviewingID <= 0)
        {
            if (GameManager.Instance.enableLogging) Debug.LogWarning("No song is selected yet.");
            return;
        }

        isLaunchingSong = true;
        try
        {
            GameManager.Instance.currentSongID = currentPreviewingID;
            GameManager.Instance.currentSongPath = currentPreviewingSongPath;
            if (GameManager.Instance.enableLogging) Debug.Log("[MenuManager] Loading selected song. (Include loading visual)");
            StopPreviewAudio();
            ShowMenu("songentry");
        }
        finally
        {
            isLaunchingSong = false;
        }
    }

    private void RebuildLookups()
    {
        screensById.Clear();
        legacySubmitBindings.Clear();

        foreach (MenuScreen screen in menuScreens)
        {
            if (screen == null || string.IsNullOrWhiteSpace(screen.id) || screen.panel == null)
            {
                continue;
            }

            screensById[screen.id] = screen;
        }

        foreach (MenuButtonBinding binding in menuButtons)
        {
            if (binding == null || binding.legacySubmitIndex < 0)
            {
                continue;
            }

            legacySubmitBindings[binding.legacySubmitIndex] = binding;
        }
    }

    private void WireButtons()
    {
        foreach (MenuButtonBinding binding in menuButtons)
        {
            if (binding == null || binding.button == null)
            {
                continue;
            }

            MenuButtonBinding capturedBinding = binding;
            binding.button.onClick.AddListener(() =>
            {
                RunMenuAction(capturedBinding.action, capturedBinding.targetMenuId, capturedBinding.actionArgs);
            });
        }
    }

    private void RunMenuAction(MenuAction action, string targetMenuId, string[] actionArgs)
    {
        try
        {
            SFXPlayer.Instance.PlayClip("submit");
            switch (action)
            {
                case MenuAction.ShowMenu:
                    ShowMenu(targetMenuId);
                    break;
                case MenuAction.StartGame:
                    ShowMenu(MainMenuId);
                    break;
                case MenuAction.PlaySelectedSong:
                    PlaySelectedSong();
                    break;
                case MenuAction.PlayCachedSong:
                    StartCoroutine(GameManager.Instance.PlaySongGlobal(currentPreviewingSongPath, false));
                    break;
                case MenuAction.PlaySongFromPath:
                    MouseInputCheck mouseInputCheck1 = FindAnyObjectByType<MouseInputCheck>();
                    mouseInputCheck1.allowMouseInput = true;
                    SimpleFileBrowser.FileBrowser.ShowLoadDialog( (paths) => {
                    MouseInputCheck mic = FindAnyObjectByType<MouseInputCheck>();
                    mic.allowMouseInput = false;
                    currentPreviewingSongPath = paths[0];
                    ShowMenu("songentry");
                    if (GameManager.Instance.enableLogging) Debug.Log("Folder selected: '" + paths[0] + "'"); },
			        	() => { if (GameManager.Instance.enableLogging) Debug.Log( "Canceled" ); },
			        	SimpleFileBrowser.FileBrowser.PickMode.Folders, false, null, null, "Select Folder", "Select" );
                    break;
                case MenuAction.QualityZero:
                    QualitySettings.SetQualityLevel(0);
                    break;
                case MenuAction.QualityOne:
                    QualitySettings.SetQualityLevel(1);
                    break;
                case MenuAction.QualityTwo:
                    QualitySettings.SetQualityLevel(2);
                    break;
                case MenuAction.QualityThree:
                    QualitySettings.SetQualityLevel(3);
                    break;
                case MenuAction.QualityFour:
                    QualitySettings.SetQualityLevel(4);
                    break;
                case MenuAction.RewiredRemap:
                    Rewired.UI.ControlMapper.ControlMapper mapper = FindFirstObjectByType<Rewired.UI.ControlMapper.ControlMapper>();
                    if (mapper) mapper.Open();
                    MouseInputCheck mouseInputCheck = FindAnyObjectByType<MouseInputCheck>();
                    mouseInputCheck.allowMouseInput = true;
                    break;
                case MenuAction.Back:
                    Exit();
                    break;
                case MenuAction.ConfirmExit:
                    ShowMenu(ExitMenuId);
                    break;
                case MenuAction.QuitGame:
                    QuitGame();
                    break;
                case MenuAction.ToggleAutoPlayMod:
                    LaneInputManager.Instance.ToggleAutoplay(!LaneInputManager.Instance.autoPlayEnabled ? true : false);
                    break;
                case MenuAction.ToggleGamepadMod:
                    OldInputManager oim = FindAnyObjectByType<OldInputManager>();
                    oim.ToggleGamepadMode(!oim.gamepadMode ? true : false);
                    break;
                case MenuAction.ToggleNoFailMod:
                    GameManager.Instance.ToggleNoFail(GameManager.Instance.allowFail ? false : true);
                    break;
                case MenuAction.ToggleVenueMod:
                    GameManager.Instance.ToggleVenue(GameManager.Instance.venueLoaded ? false : true);
                    break;
                case MenuAction.ToggleLiteMode:
                    GameManager.Instance.ToggleLiteMode(!GameManager.Instance.liteMode ? true : false);
                    break;
                case MenuAction.SwapInstrument:
                    GameManager.Instance.SwapInstrument(actionArgs[0]);
                    break;
                case MenuAction.ToggleAnyFretMod:
                    LaneInputManager.Instance.ToggleAnyFret(!LaneInputManager.Instance.anyFretMode ? true : false);
                    break;
                case MenuAction.SwapDifficulty:
                    GameManager.Instance.SwapDifficulty(actionArgs[0]);
                    break;
                case MenuAction.ToggleVSync:
                    GameManager.Instance.SetVSyncToggle(GameManager.Instance.GetVSyncToggle() ? false : true);
                    break;
                case MenuAction.AdjustNoteSpeed:
                    GameManager.Instance.SetNoteSpeed(GameManager.Instance.GetNoteSpeed() + float.Parse(actionArgs[0]));
                    break;
                case MenuAction.ResumeSong:
                    OldInputManager.Instance.PauseGame();
                    break;
                case MenuAction.RestartSong:
                    break;
                case MenuAction.ExitMainMenu:
                    var states = new List<GameManager.GameStates>{GameManager.GameStates.None};
                    StartCoroutine(MusicPlayer.Instance.EndSong(states));
                    SceneManager.UnloadSceneAsync("Gameplay");
                    ShowMenu("main");
                    break;
                case MenuAction.ExitDesktop:
                    QuitGame();
                    break;
                case MenuAction.PlayAllSongs:
                    StartCoroutine(GameManager.Instance.PlayAllSongs());
                    break;
                case MenuAction.ToggleOSMod:
                    LaneInputManager.Instance.ToggleOverstrumming(LaneInputManager.Instance.allowOverstrumming ? false : true);
                    break;
                case MenuAction.ToggleHWMod:
                    LaneInputManager.Instance.ToggleHitWindow(LaneInputManager.Instance.showHitWindow ? false : true);
                    break;
                case MenuAction.ToggleFullscreen:
                    GameManager.Instance.ToggleFullscreen();
                    break;
                case MenuAction.NotImplemented:
                    StartCoroutine(NotificationHandler.Instance.ShowNotifImmediatelyWithTimeout($"Not Implemented", 5f));
                    break;
                case MenuAction.IncrementAudioOffset:
                    GameManager.Instance.SetAudioOffset(GameManager.Instance.GetAudioOffset() + float.Parse(actionArgs[0]));
                    break;
                case MenuAction.LaunchCalibration:
                    ShowMenu("cal");
                    GameManager.Instance.InitCalibration();
                    StartCoroutine(GameManager.Instance.PlayRandomSong(true));
                    break;
                case MenuAction.LaunchFreestyleDrums:
                    StartCoroutine(GameManager.Instance.PlayDrumsFreestyle());
                    break;
                case MenuAction.MMDFreeCam:
                    ShowMenu("null");
                    MMDCam.Instance.freeFly = true;
                    break;
                case MenuAction.LoadModelFromPath:
                    MouseInputCheck mouseInputCheck2 = FindAnyObjectByType<MouseInputCheck>();
                    mouseInputCheck2.allowMouseInput = true;
                    SimpleFileBrowser.FileBrowser.ShowLoadDialog( (paths) => {
                    MouseInputCheck mic = FindAnyObjectByType<MouseInputCheck>();
                    mic.allowMouseInput = false;
                    VenueAnimationPlayer.Instance.LoadModelFile(paths[0], new Vector3(0, 0, 0), new Vector3(0, 0, 0));
                    if (GameManager.Instance.enableLogging) Debug.Log("File selected: '" + paths[0] + "'"); },
			        	() => { if (GameManager.Instance.enableLogging) Debug.Log( "Canceled" ); MouseInputCheck mic = FindAnyObjectByType<MouseInputCheck>();
                    mic.allowMouseInput = false; },
			        	SimpleFileBrowser.FileBrowser.PickMode.Files, false, null, null, "Select Model File (*.vrm | *.glb | *.gltf | *.fbx)", "Select" );
                    break;
                case MenuAction.LoadScene:
                    SceneManager.LoadScene(actionArgs[0], LoadSceneMode.Additive);
                    break;
            }
        }
        catch (Exception ex)
        {
            if (GameManager.Instance.enableLogging) Debug.LogException(ex);
        }
    }

    public async void ShowMenu(string menuId)
    {
        if (string.IsNullOrWhiteSpace(menuId))
        {
            return;
        }

        if (screensById.Count == 0)
        {
            RebuildLookups();
        }

        if (!screensById.TryGetValue(menuId, out MenuScreen targetScreen))
        {
            if (GameManager.Instance.enableLogging) Debug.LogWarning("Menu screen not configured: " + menuId);
            return;
        }

        foreach (MenuScreen screen in screensById.Values)
        {
            if (screen.panel != null)
            {
                screen.panel.SetActive(screen == targetScreen);
            }
        }

        currentMenuId = targetScreen.id;

        if (logoObject != null)
        {
            logoObject.SetActive(targetScreen.showLogo);
        }
        GameObject menuCameraGO = GameObject.Find("MainMenuCamera");
        if (menuCameraGO)
        {
            Camera menuCamera = menuCameraGO.GetComponent<Camera>();
            menuCamera.backgroundColor = new Color(menuCamera.backgroundColor.r, menuCamera.backgroundColor.g, menuCamera.backgroundColor.b, targetScreen.enableBG ? 1 : 0);
            menuCamera.clearFlags = targetScreen.enableBG ? CameraClearFlags.SolidColor : CameraClearFlags.Nothing;
        }

        if (selectFirstControlOnOpen && EventSystem.current != null)
        {
            Selectable selected = targetScreen.firstSelected != null
                ? targetScreen.firstSelected
                : targetScreen.panel.GetComponentInChildren<Selectable>(true);

            EventSystem.current.SetSelectedGameObject(selected != null ? selected.gameObject : null);
        }

        if (menuId == QuickPlayMenuId)
        {
            UGUIMenuList menuList = FindAnyObjectByType<UGUIMenuList>();
            await menuList.RebuildAsync();
        }
    }

    public GameObject ReturnMenuGO(string menuId)
    {
        if (string.IsNullOrWhiteSpace(menuId))
        {
            return null;
        }

        if (!screensById.TryGetValue(menuId, out MenuScreen targetScreen))
        {
            if (GameManager.Instance.enableLogging) Debug.LogWarning("Menu screen not configured: " + menuId);
            return null;
        }

        if (targetScreen != null)
        {
            ShowMenu(menuId);
            return targetScreen.panel;
        }
        else
        {
            return null;
        }
    }

    private void SelectSiblingControl(int direction)
    {
        if (EventSystem.current == null || string.IsNullOrEmpty(currentMenuId))
        {
            return;
        }

        if (!screensById.TryGetValue(currentMenuId, out MenuScreen screen) || screen.panel == null)
        {
            return;
        }

        Selectable[] controls = screen.panel.GetComponentsInChildren<Selectable>(false);
        if (controls == null || controls.Length == 0)
        {
            return;
        }

        GameObject current = EventSystem.current.currentSelectedGameObject;
        int currentIndex = -1;
        for (int i = 0; i < controls.Length; i++)
        {
            if (controls[i] != null && controls[i].gameObject == current)
            {
                currentIndex = i;
                break;
            }
        }

        int nextIndex = currentIndex < 0 ? 0 : WrapIndex(currentIndex + direction, controls.Length);
        EventSystem.current.SetSelectedGameObject(controls[nextIndex].gameObject);
        SFXPlayer.Instance.PlayClip("navigate");
    }

    private void StopPreviewAudio()
    {
        MusicPlayer musicPlayer = FindFirstObjectByType<MusicPlayer>();
        UGUIMenuList menuList = FindAnyObjectByType<UGUIMenuList>();
        if (musicPlayer != null && menuList != null && musicPlayer.previewAudioPlaying)
        {
            StartCoroutine(musicPlayer.StopPreviewAudio(menuList.previewVolume));
        }
    }

    private void QuitGame()
    {
        GameManager.Instance.ExitGame(true);
    }

    private static Button FindButton(GameObject root, string objectName)
    {
        GameObject child = root != null ? FindChildGameObject(root.transform, objectName) : null;
        return child != null ? child.GetComponent<Button>() : null;
    }

    private static GameObject FindChildGameObject(Transform root, string objectName)
    {
        if (root == null || string.IsNullOrEmpty(objectName))
        {
            return null;
        }

        Transform direct = root.Find(objectName);
        if (direct != null)
        {
            return direct.gameObject;
        }

        foreach (Transform child in root)
        {
            GameObject match = FindChildGameObject(child, objectName);
            if (match != null)
            {
                return match;
            }
        }

        return null;
    }

    private static T FindChildComponent<T>(Transform root, string objectName) where T : Component
    {
        GameObject child = FindChildGameObject(root, objectName);
        return child != null ? child.GetComponent<T>() : null;
    }

    private static int WrapIndex(int index, int count)
    {
        if (count <= 0)
        {
            return -1;
        }

        int wrapped = index % count;
        return wrapped < 0 ? wrapped + count : wrapped;
    }
}
