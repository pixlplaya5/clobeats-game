using UnityEngine;
using UnityEngine.SceneManagement;
using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;
using Rewired;
using Melanchall.DryWetMidi.Core;
using Melanchall.DryWetMidi.Multimedia;
using System.Collections.Generic;


public class OldInputManager : MonoBehaviour
{
    public static OldInputManager Instance;
    public enum InputUpdateType
    {
        PerFrame,
        Fixed,
        Late
    }

    public InputUpdateType updateType = InputUpdateType.PerFrame;
    public int rewiredPlayerId = 1;
    private Player player;
    public GameObject pauseMenu;
    private LaneInputManager laneInputManager;
    public bool isPaused = false;
    public bool denyInput = false;
    public bool gamepadMode = false;
    public float currentTimeScale = 1;
    public float whammyAmount = -1;
    public float tiltAmount = -1;
    public float scrollAxis = 0f;

    public bool isTextBoxFocused = false;

    [Header("MIDI Input")]
    [Tooltip("Exact DryWetMidi input device name. Leave blank to use the first available input.")]
    public string midiInputDeviceName = "";
    [Tooltip("MIDI note numbers for Green, Red, Yellow, Blue, and Orange, in that order.")]
    public int[] midiNoteNumbers = { 60, 61, 62, 63, 64 };

    private InputDevice midiInputDevice;
    private readonly ConcurrentQueue<MidiNoteMessage> midiMessages = new ConcurrentQueue<MidiNoteMessage>();

    private struct MidiNoteMessage
    {
        public int lane;
        public int pressure;
        public bool pressed;

        public MidiNoteMessage(int lane, int pressure, bool pressed)
        {
            this.lane = lane;
            this.pressure = pressure;
            this.pressed = pressed;
        }
    }

    public bool GetIsTextBoxFocused()
    {
        return isTextBoxFocused;
    }
    public void SetIsTextBoxFocused(bool isIt)
    {
        isTextBoxFocused = isIt;
        denyInput = isIt; // dont conflict with existing keybinds
        if (isIt) NotificationHandler.Instance.ShowDefaultNotifWithTimeout("Press TAB to focus out of text control. Controller input is disabled.", 5f);
    }


    // Start is called before the first frame update
    void Start()
    {
        Instance = this;
        StartMidiInput();
    }

    void Awake()
    {
        rewiredPlayerId = ReInput.players.GetPlayerId("Player0");
        player = ReInput.players.GetPlayer(rewiredPlayerId);
        DontDestroyOnLoad(this.gameObject);
        laneInputManager = FindFirstObjectByType<LaneInputManager>();
    }

    private void StartMidiInput()
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(midiInputDeviceName))
            {
                midiInputDevice = InputDevice.GetByName(midiInputDeviceName);
            }
            else if (InputDevice.GetDevicesCount() > 0)
            {
                midiInputDevice = InputDevice.GetByIndex(0);
            }
            else
            {
                if (GameManager.Instance.enableLogging) Debug.Log("No MIDI input devices are available.");
                return;
            }

            midiInputDevice.EventReceived += OnMidiEventReceived;
            midiInputDevice.StartEventsListening();
            if (GameManager.Instance.enableLogging) Debug.Log("Listening for MIDI input from " + midiInputDevice.Name + ".");
        }
        catch (Exception exception)
        {
            if (GameManager.Instance.enableLogging) Debug.LogError("Unable to start MIDI input" +
                (string.IsNullOrWhiteSpace(midiInputDeviceName) ? "." : " from '" + midiInputDeviceName + "'.") +
                " " + exception.Message);
            if (midiInputDevice != null)
            {
                midiInputDevice.Dispose();
                midiInputDevice = null;
            }
        }
    }

    private void OnMidiEventReceived(object sender, MidiEventReceivedEventArgs eventArgs)
    {
        if (eventArgs.Event is NoteOnEvent noteOn)
        {
            int velocity = noteOn.Velocity;
            QueueMidiNote(noteOn.NoteNumber, velocity, velocity > 0);
        }
        else if (eventArgs.Event is NoteOffEvent noteOff)
        {
            QueueMidiNote(noteOff.NoteNumber, noteOff.Velocity, false);
        }
    }

    private void QueueMidiNote(int noteNumber, int pressure, bool pressed)
    {
        if (midiNoteNumbers == null) return;

        int laneCount = Mathf.Min(midiNoteNumbers.Length, 5);
        for (int lane = 0; lane < laneCount; lane++)
        {
            if (midiNoteNumbers[lane] == noteNumber)
            {
                midiMessages.Enqueue(new MidiNoteMessage(lane, pressure, pressed));
                return;
            }
        }
    }

    private void ProcessMidiMessages(bool acceptInput)
    {
        while (midiMessages.TryDequeue(out MidiNoteMessage message))
        {
            if (!acceptInput || laneInputManager == null) continue;

            if (message.pressed)
                laneInputManager.OnFretPressed(message.lane, message.pressure);
            else
                laneInputManager.OnFretReleased(message.lane, message.pressure);
        }
    }

    private void OnDestroy()
    {
        if (midiInputDevice == null) return;

        midiInputDevice.EventReceived -= OnMidiEventReceived;
        try
        {
            if (midiInputDevice.IsListeningForEvents)
                midiInputDevice.StopEventsListening();
        }
        catch (Exception exception)
        {
            if (GameManager.Instance.enableLogging) Debug.LogWarning("Unable to stop MIDI input cleanly: " + exception.Message);
        }
        finally
        {
            midiInputDevice.Dispose();
            midiInputDevice = null;
        }
    }

    private int GetControllerPressure(string actionName, bool isPressed)
    {
        if (!isPressed) return 127;

        float axisValue = Mathf.Abs(player.GetAxis(actionName));
        if (axisValue <= Mathf.Epsilon) return 127;
        int finalValue = Mathf.Clamp(Mathf.RoundToInt(axisValue * 127f), 1, 127);
        if (GameManager.Instance.enableLogging) Debug.Log(actionName + " " + finalValue);
        return finalValue;
    }

    public void ToggleGamepadMode(bool yes)
    {
        gamepadMode = yes;
        GameManager.Instance.gamepadMode = yes;
        StartCoroutine(NotificationHandler.Instance.ShowNotifImmediatelyWithTimeout("Gamepad Mode toggled to " + yes.ToString(), 5f));
    }

    private async Task InputNoteDown(int value, int pressure)
    {
        if (laneInputManager != null)
        {
            laneInputManager.OnFretPressed(value, pressure);
            await Task.Yield();
        }
    }
    private async Task InputNoteUp(int value, int pressure)
    {
        if (laneInputManager != null)
        {
            laneInputManager.OnFretReleased(value, pressure);
            await Task.Yield();
        }
    }

    private async Task InputNote(int value, int pressure, bool held)
    {
        if (laneInputManager != null)
        {
            if (held)
            {
                laneInputManager.OnFretPressed(value, pressure);
            }
            else
            {
                laneInputManager.OnFretReleased(value, pressure);
            }
            await Task.Yield();
        }
    }
    private async Task InputStrum()
    {
        if (laneInputManager != null)
        {
            if (GameManager.Instance.inSong)
                laneInputManager.OnStrum();
            
            await Task.Yield();
        }
    }

    
    // Update is called once per frame
    async void Update()
    {   
        laneInputManager = FindFirstObjectByType<LaneInputManager>();
        bool acceptMidiInput = laneInputManager != null
            && SceneManager.GetSceneByName("Gameplay").isLoaded
            && !isPaused
            && !denyInput
            && !GameManager.Instance.isLoading;
        ProcessMidiMessages(acceptMidiInput);
        if (laneInputManager == null) return;
        if (player == null)
        {
            player = ReInput.players.GetPlayer(rewiredPlayerId);
        }
        Time.timeScale = currentTimeScale;
            
        if (updateType == InputUpdateType.PerFrame)
        {
            await GetInput();
        }
    }

    async void FixedUpdate()
    {
        if (updateType == InputUpdateType.Fixed)
        {
            await GetInput();
        }
    }
    async void LateUpdate()
    {
        if (updateType == InputUpdateType.Late)
        {
            await GetInput();
        }
    }

    public void TriggerVibration(float leftMotor, float rightMotor, float duration)
    {   
        // Pass motor index, motor level (0.0 to 1.0), and duration in seconds
        // Motor 0 is typically the Left/Low-Frequency motor
        player.SetVibration(0, leftMotor, duration);
        
        // Motor 1 is typically the Right/High-Frequency motor
        player.SetVibration(1, rightMotor, duration);
    }

    public void MobileVibrate()
    {
        //Handheld.Vibrate(); // untested, may vibrate continuously
        Solo.MOST_IN_ONE.MOST_HapticFeedback.Generate(Solo.MOST_IN_ONE.MOST_HapticFeedback.HapticTypes.MediumImpact);
    }

    private async Task GetInput()
    {
        if (GameManager.Instance.isLoading)
        {
            return;
        }
        scrollAxis = player.GetAxis("ScrollWheel");
        whammyAmount = player.GetAxis("Whammy");
        tiltAmount = player.GetAxis("Tilt");
        if (SceneManager.GetSceneByName("HS_Screen").isLoaded)
        {
            return;
        }
        if (SceneManager.GetSceneByName("Gameplay").isLoaded)
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (GameManager.Instance.enableLogging) Debug.Log("ESC pressed");
                var states = new List<GameManager.GameStates>{GameManager.GameStates.None};
                StartCoroutine(MusicPlayer.Instance.EndSong(states));
                SceneManager.UnloadSceneAsync("Gameplay");
                MenuManager.Instance.ShowMenu("main");
            }
            if (isPaused)
            {
                if (player.GetButtonDown("Green"))
                {
                    MenuManager.Instance.SubmitCurrentSelection();
                }
                if (player.GetButtonDown("Red"))
                {
                    MenuManager.Instance.Exit();
                }
                if (player.GetButtonUp("Start")) PauseGame();
                if (player.GetButtonDown("StrumDown"))
                {
                    MenuManager.Instance.SelectNextControl();
                }
                else if (player.GetButtonDown("StrumUp"))
                {
                    MenuManager.Instance.SelectPreviousControl();
                }
            }
            else
            {
                if (!gamepadMode)
                {
                    await InputNote(0, GetControllerPressure("Green", player.GetButton("Green")), player.GetButton("Green"));
                    await InputNote(1, GetControllerPressure("Red", player.GetButton("Red")), player.GetButton("Red"));
                    await InputNote(2, GetControllerPressure("Yellow", player.GetButton("Yellow")), player.GetButton("Yellow"));
                    await InputNote(3, GetControllerPressure("Blue", player.GetButton("Blue")), player.GetButton("Blue"));
                    await InputNote(4, GetControllerPressure("Orange", player.GetButton("Orange")), player.GetButton("Orange"));
                    await InputNote(7, GetControllerPressure("Kick", player.GetButton("Kick")), player.GetButton("Kick"));

                    if (player.GetButtonDown("StrumUp")) await InputStrum();
                    if (player.GetButtonDown("StrumDown")) await InputStrum();

                    if (player.GetButtonUp("Start")) PauseGame();
                    if (player.GetButtonUp("Select")) ReleaseSP();

                
                    if (tiltAmount == 1)
                    {
                        ReleaseSP();
                    }
                }
                else if (denyInput)
                {
                    if (player.GetButtonUp("Start")) PauseGame();
                    if (player.GetButtonUp("Select")) ReleaseSP();
                }
                else
                {
                    await InputNote(0, GetControllerPressure("Green", player.GetButtonDown("Green")), player.GetButtonDown("Green"));
                    await InputNote(1, GetControllerPressure("Red", player.GetButtonDown("Red")), player.GetButtonDown("Red"));
                    await InputNote(2, GetControllerPressure("Yellow", player.GetButtonDown("Yellow")), player.GetButtonDown("Yellow"));
                    await InputNote(3, GetControllerPressure("Blue", player.GetButtonDown("Blue")), player.GetButtonDown("Blue"));
                    await InputNote(4, GetControllerPressure("Orange", player.GetButtonDown("Orange")), player.GetButtonDown("Orange"));
                    await InputNote(7, GetControllerPressure("Kick", player.GetButtonDown("Kick")), player.GetButtonDown("Kick"));

                    if (player.GetButtonUp("Start")) PauseGame();
                    if (player.GetButtonUp("Select")) ReleaseSP();
                }
            }
        }
        else if (SceneManager.GetSceneByName("MainMenu").isLoaded)
        {
            if (MenuManager.Instance != null)
            {
                if (player.GetButtonDown("Green"))
                {
                    if (MenuManager.Instance.IsMenuOpen(MenuManager.StartMenuId))
                    {
                        MenuManager.Instance.Submit(2);
                    }
                    else if (MenuManager.Instance.IsMenuOpen(MenuManager.QuickPlayMenuId))
                    {
                        MenuManager.Instance.Submit(1);
                    }
                    else
                    {
                        MenuManager.Instance.SubmitCurrentSelection();
                    }
                }
                if (player.GetButtonDown("Red"))
                {
                    MenuManager.Instance.Exit();
                }
                if (MenuManager.Instance.IsMenuOpen(MenuManager.QuickPlayMenuId))
                {
                    if (player.GetButtonDown("StrumDown") || scrollAxis == 1)
                    {
                        UGUIMenuList menuList = FindAnyObjectByType<UGUIMenuList>();
                        if (menuList != null) menuList.SelectNext();
                    }
                    else if (player.GetButtonDown("StrumUp") || scrollAxis == -1)
                    {
                        UGUIMenuList menuList = FindAnyObjectByType<UGUIMenuList>();
                        if (menuList != null) menuList.SelectPrevious();
                    }
                }
                else
                {
                    if (player.GetButtonDown("StrumDown"))
                    {
                        MenuManager.Instance.SelectNextControl();
                    }
                    else if (player.GetButtonDown("StrumUp"))
                    {
                        MenuManager.Instance.SelectPreviousControl();
                    }
                }
            }
        }
    }
    public void ReleaseSP()
    {
        // automatically handled by just releasing whenever star power hits 100% just like in regular roBeats
        if (SceneManager.GetSceneByName("Gameplay").isLoaded)
        {
            StarMeter spmeter = FindAnyObjectByType<StarMeter>();
            if (spmeter != null)
            {
                if (spmeter.value >= 50 && !UIUpdater.Instance.inStar)
                {
                    UIUpdater.Instance.StarPowerToggle(GameManager.Instance.currentPart.ToLower(), true);
                }
                else
                {
                    return;
                }
            }
        }
    }
    public void PauseGame()
    {
        if (SceneManager.GetSceneByName("Gameplay").isLoaded)
        {
            MusicPlayer musicPlayer = FindAnyObjectByType<MusicPlayer>();
            if (isPaused)
            {
                if (musicPlayer != null)
                {
                    //musicPlayer.resumeAudio();
                    musicPlayer.PlayAllStems();
                }
                //currentTimeScale = 1.0f; // Resume game
                MenuManager menu = FindAnyObjectByType<MenuManager>();
                if (menu != null)
                {
                    menu.ShowMenu("null");
                }
                ImprovedStrikeline strikeline = FindAnyObjectByType<ImprovedStrikeline>();
                if (strikeline != null)
                {
                    strikeline.ResetAnims();
                }
                VenueAnimationPlayer venue = FindAnyObjectByType<VenueAnimationPlayer>();
                if (venue)
                {
                    venue.TryToggleCamera(true);
                }
                isPaused = false;
            }
            else
            {
                if (musicPlayer != null)
                {
                    //musicPlayer.pauseAudio();
                    musicPlayer.PauseAllStems();
                }
                //currentTimeScale = 1.0f; // Pause game
                MenuManager menu = FindAnyObjectByType<MenuManager>();
                if (menu != null)
                {
                    menu.ShowMenu("pause");
                }
                ImprovedStrikeline strikeline = FindAnyObjectByType<ImprovedStrikeline>();
                if (strikeline != null)
                {
                    strikeline.ResetAnims();
                }
                VenueAnimationPlayer venue = FindAnyObjectByType<VenueAnimationPlayer>();
                if (venue)
                {
                    venue.TryToggleCamera(false);
                }
                isPaused = true;
            }
        }
        
    }
    
}
