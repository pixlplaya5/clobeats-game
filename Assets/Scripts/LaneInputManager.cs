using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Melanchall.DryWetMidi.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

// Enhanced input handler: shows a hit-window visual, supports strum/chords,
// hits multiple notes in a lane within the window, and supports sustained notes.
public class LaneInputManager : MonoBehaviour
{
    public static LaneInputManager Instance;

    [Serializable]
    public class InputSynchros
    {
        public string syncInPlain;
        public float syncInSeconds; // convert to ms for player view
    }

    public List<InputSynchros> synchros = new List<InputSynchros>();

    public GameObject synchroVisual;

    public float hitWindowSeconds = 0.15f; // +/- timing window in seconds

    // Optional: assign a simple transparent prefab (SpriteRenderer or UI Image) that will be
    // scaled/positioned to show the timing window at the strike line.
    public GameObject hitWindowPrefab;

    //NoteSpawner spawner;
    GameObject hitWindowInstance;

    // Tracks held frets (for chord/strum behavior)
    HashSet<int> heldLanes = new HashSet<int>();
    int _laneCount;

    int laneCount
    {
        get => _laneCount;
        set
        {
            if (_laneCount != value)
            {
                _laneCount = value;
                OnLaneHeldCountChanged();
            }
        }
    }

    // Active sustains that are currently being held after a successful hit
    class ActiveSustain
    {
        public GameObject note;
        public float endTime;
        public int lane;
        public float releaseTimeoutEndTime;
        public bool releaseTimeoutActive;
    }
    List<ActiveSustain> activeSustains = new List<ActiveSustain>();
    public float gamepadSustainTimeoutSeconds = 0.15f;
    //ImprovedStrikeline strikeline;

    //UIUpdater uiUpdater;
    

    public bool autoPlayEnabled = false;
    public bool showHitWindow = false;
    public bool anyFretMode = false;
    public bool allowOverstrumming = false;
    GameObject note = null;

    //MusicPlayer mp;
    public float secondsUntil;
    public int lastHitLane;

    List<GameManager.GameStates> gameStates = new List<GameManager.GameStates>
    {
        GameManager.GameStates.LaneIsChord
    };
    List<GameManager.GameStates> autoGameStates = new List<GameManager.GameStates>
    {
        GameManager.GameStates.LaneIsChord,
        GameManager.GameStates.Autoplay
    };


    void Start()
    {
        Instance = this;
        //spawner = FindAnyObjectByType<NoteSpawner>();
        //mp = FindAnyObjectByType<MusicPlayer>();
        if (hitWindowPrefab != null)
        {
            hitWindowInstance = Instantiate(hitWindowPrefab, transform);
            hitWindowInstance.name = "HitWindowVisual";
        }
    }

    public void ToggleAutoplay(bool toggle)
    {
        autoPlayEnabled = toggle;
        StartCoroutine(NotificationHandler.Instance.ShowNotifImmediatelyWithTimeout("Autoplay toggled to " + toggle.ToString(), 5f));
    }
    public void ToggleAnyFret(bool toggle)
    {
        anyFretMode = toggle;
        StartCoroutine(NotificationHandler.Instance.ShowNotifImmediatelyWithTimeout("Any Fret Hack toggled to " + toggle.ToString(), 5f));
    }
    public void ToggleOverstrumming(bool toggle)
    {
        allowOverstrumming = toggle;
        StartCoroutine(NotificationHandler.Instance.ShowNotifImmediatelyWithTimeout("Allow Overstrum Hack toggled to " + toggle.ToString(), 5f));
    }
    public void ToggleHitWindow(bool toggle)
    {
        showHitWindow = toggle;
        StartCoroutine(NotificationHandler.Instance.ShowNotifImmediatelyWithTimeout("Hit Window toggled to " + toggle.ToString(), 5f));
    }

    void Update()
    {
        //if (spawner == null) spawner = FindAnyObjectByType<NoteSpawner>();
        //if (strikeline == null) strikeline = FindAnyObjectByType<ImprovedStrikeline>();
        //if (uiUpdater == null) uiUpdater = FindAnyObjectByType<UIUpdater>();
        UpdateHitWindowVisual();
        UpdateActiveSustains();
        laneCount = heldLanes.Count;

        if (heldLanes.Contains(0))
        {
            if (ImprovedStrikeline.Instance != null)
            ImprovedStrikeline.Instance.HoldLane(0); // zero-based xOffset
        }
        else
        {
            if (ImprovedStrikeline.Instance != null)
            ImprovedStrikeline.Instance.ReleaseLane(0);
        }
        if (heldLanes.Contains(1))
        {
            if (ImprovedStrikeline.Instance != null)
            ImprovedStrikeline.Instance.HoldLane(1); // zero-based xOffset
        }
        else
        {
            if (ImprovedStrikeline.Instance != null)
            ImprovedStrikeline.Instance.ReleaseLane(1);
        }
        if (heldLanes.Contains(2))
        {
            if (ImprovedStrikeline.Instance != null)
            ImprovedStrikeline.Instance.HoldLane(2); // zero-based xOffset
        }
        else
        {
            if (ImprovedStrikeline.Instance != null)
            ImprovedStrikeline.Instance.ReleaseLane(2);
        }
        if (heldLanes.Contains(3))
        {
            if (ImprovedStrikeline.Instance != null)
            ImprovedStrikeline.Instance.HoldLane(3); // zero-based xOffset
        }
        else
        {
            if (ImprovedStrikeline.Instance != null)
            ImprovedStrikeline.Instance.ReleaseLane(3);
        }
        if (heldLanes.Contains(4))
        {
            if (ImprovedStrikeline.Instance != null)
            ImprovedStrikeline.Instance.HoldLane(4); // zero-based xOffset
        }
        else
        {
            if (ImprovedStrikeline.Instance != null)
            ImprovedStrikeline.Instance.ReleaseLane(4);
        }

        if (autoPlayEnabled)
        {           
            OldInputManager.Instance.denyInput = SceneManager.GetSceneByName("Gameplay").isLoaded;
            TryHitLane(0, 127, autoGameStates, NoteVisualChanger.NoteType.Forced);
            TryHitLane(1, 127, autoGameStates, NoteVisualChanger.NoteType.Forced);
            TryHitLane(2, 127, autoGameStates, NoteVisualChanger.NoteType.Forced);
            TryHitLane(3, 127, autoGameStates, NoteVisualChanger.NoteType.Forced);
            TryHitLane(4, 127, autoGameStates, NoteVisualChanger.NoteType.Forced);
            TryHitLane(7, 127, autoGameStates, NoteVisualChanger.NoteType.Forced);
            TryHitLane(8, 127, autoGameStates, NoteVisualChanger.NoteType.Forced);
        }
        if (OldInputManager.Instance.gamepadMode)
        {
            TryHitLane(7, 127, autoGameStates, NoteVisualChanger.NoteType.Forced);
        }
    }

    // Input handlers to wire from the Input System
    public void OnFretPressed(int laneIndex, int velocity)
    {
        heldLanes.Add(laneIndex);
        if (OldInputManager.Instance.gamepadMode)
        {
            List<GameManager.GameStates> freeGameStates = new List<GameManager.GameStates>
            {
                GameManager.GameStates.LaneIsFreestyle
            };
            ResetSustainTimeoutForLane(laneIndex);
            if (!TryHitLane(8, velocity, gameStates, NoteVisualChanger.NoteType.Any))
            TryHitLane(laneIndex, velocity, GameManager.Instance.inFreestyle ? freeGameStates : gameStates, NoteVisualChanger.NoteType.Any);
        }
        else if (laneIndex == 8)
        {
            TryHitLane(8, velocity, gameStates, NoteVisualChanger.NoteType.Any);
        }
        else if (CanHitTapOrHopo(laneIndex))
        {
            TryHitLane(laneIndex, velocity, gameStates, NoteVisualChanger.NoteType.Any);
        }
    }

    public void OnFretReleased(int laneIndex, int velocity)
    {
        if (OldInputManager.Instance.gamepadMode)
        {
            heldLanes.Remove(laneIndex);
            StartSustainTimeoutForLane(laneIndex);
            if (CanHitTapOrHopo(laneIndex) || laneIndex == 8)
            {
                TryHitLane(laneIndex, velocity, gameStates, NoteVisualChanger.NoteType.FretRelease);
            }
        }
        else
        {
            heldLanes.Remove(laneIndex);
            EndSustainForLane(laneIndex);
        }
    }

    bool CanHitTapOrHopo(int laneIndex)
    {
        var note = LaneManager.Instance.GetNextNoteInLane(laneIndex);
        if (note == null) return false;

        var visual = note.GetComponent<NoteVisualChanger>();
        if (visual == null) return false;

        return visual.currentNoteType == NoteVisualChanger.NoteType.Tap
            || visual.currentNoteType == NoteVisualChanger.NoteType.HOPO;
    }

    bool IsChordAtCurrentTick()
    {
        if (NoteSpawner.Instance == null || heldLanes.Count < 2) return false;

        List<float> noteTimes = new List<float>();
        for (int lane = 0; lane <= 4; lane++)
        {
            var note = LaneManager.Instance.GetNextNoteInLane(lane);
            if (note == null) continue;

            var sched = note.GetComponent<ScheduledTime>();
            if (sched == null) continue;

            float scheduledSeconds = sched.scheduledSeconds;
            float noteTick = NoteSpawner.Instance.GetTickAtTimeSeconds(scheduledSeconds, true);
            float currentTick = NoteSpawner.Instance.currentTick;
            if (Mathf.Abs(noteTick - currentTick) <= 1f)
            {
                noteTimes.Add(scheduledSeconds);
            }
        }

        if (noteTimes.Count < 2) return false;
        noteTimes.Sort();

        for (int i = 1; i < noteTimes.Count; i++)
        {
            if (Mathf.Abs(noteTimes[i] - noteTimes[0]) <= hitWindowSeconds)
            {
                if (GameManager.Instance.enableLogging) Debug.Log(Mathf.Abs(noteTimes[i] - noteTimes[0]) + " is less than or equal to " + hitWindowSeconds);
                return true;
            }
        }
        if (GameManager.Instance.enableLogging) Debug.Log("not a chord");
        return false;
    }

    // Called when the player strums; if the upcoming note is not a chord, only the highest held fret should be strummed.
    public void OnStrum()
    {
        if (anyFretMode)
        {
            // bypasses heldLanes
            List<int> anyLanes = new List<int>(8);
            foreach (int lane in anyLanes)
            {
                if (TryHitLane(lane, 127, gameStates, NoteVisualChanger.NoteType.Any))
                {
                
                }
                else
                {
                    OnOverstrum();
                }
            }
        }
        else
        {
            if (heldLanes.Count == 0)
            {
                if (TryHitLane(7, 127, gameStates, NoteVisualChanger.NoteType.Any) ||
                TryHitLane(8, 127, gameStates, NoteVisualChanger.NoteType.Any))
                {
                    
                }
                else
                {
                    OnOverstrum();
                }
            }

            if (heldLanes.Contains(8))
            {
                if (TryHitLane(8, 127, gameStates, NoteVisualChanger.NoteType.Any))
                {
                    
                }
                else
                {
                    OnOverstrum();
                }
            }

            var lanes = new List<int>(heldLanes);
            if (!IsChordAtCurrentTick())
            {
                int highestLane = -1;
                foreach (var lane in lanes)
                {
                    if (highestLane < lane)
                    {
                        highestLane = lane;
                    }
                }

                if (highestLane < 0) return;
                
                if (TryHitLane(highestLane, 127, gameStates, NoteVisualChanger.NoteType.Forced))
                {
                    
                }
                else
                {
                    OnOverstrum();
                }
                
            }
            else
            {
                
                foreach (int lane in heldLanes)
                {
                    if (TryHitLane(lane, 127, gameStates, NoteVisualChanger.NoteType.Forced))
                    {
                        
                    }
                    else
                    {
                        OnOverstrum();
                    }
                }
            }
        }
    }

    public void OnOverstrum()
    {
        if (allowOverstrumming) return;
        var sfx = FindAnyObjectByType<SFXPlayer>();
        sfx.PlayClip("miss");
        var ui = FindAnyObjectByType<UIUpdater>();
        ui.UpdateForNoteMiss();
    }

    // Backwards-compatible single-fret hit (e.g., mapping a single key without a strum action)
    public void OnFretHit(int laneIndex, int midiVelocity = 127)
    {
        TryHitLane(laneIndex, midiVelocity, gameStates, NoteVisualChanger.NoteType.Any);
    }
    public void OnFretHitFreestyle(int laneIndex, int midiVelocity = 127)
    {
        List<GameManager.GameStates> gameStates = new List<GameManager.GameStates>
        {
            GameManager.GameStates.LaneIsFreestyle
        };
        TryHitLane(laneIndex, midiVelocity, gameStates, NoteVisualChanger.NoteType.Any);
    }
    public void OnLaneHeldCountChanged()
    {
        
    }

    bool TryHitLane(int laneIndex, int midiVelocity, List<GameManager.GameStates> states, NoteVisualChanger.NoteType noteType = NoteVisualChanger.NoteType.Forced)
    {
        try
        {
            lastHitLane = laneIndex;
            bool autoHit = false;
            bool isChord = false;
            bool isFreestyle = false;
            foreach (var state in states)
            {
                if (state == GameManager.GameStates.Autoplay)
                {
                    autoHit = true;
                }
                else if (state == GameManager.GameStates.LaneIsChord)
                {
                    isChord = true;
                }
                else if (state == GameManager.GameStates.LaneIsFreestyle)
                {
                    isFreestyle = true;
                }
            }
            if (NoteSpawner.Instance == null) return false;
            if (isFreestyle)
            {
                ImprovedStrikeline.Instance.HitNote(laneIndex - 2, midiVelocity); // zero-based xOffset
                ImprovedStrikeline.Instance.SLTopHit(laneIndex);
                return true;
            }
            float spacingFactor = GameManager.Instance.GetNoteSpeed();
            float strikeY = NoteSpawner.Instance.GetStrikeLineY();
            // Use the same base Y as NoteSpawner so world Y <-> seconds mapping matches:
            float baseY = strikeY + NoteSpawner.Instance.startingYPosition + NoteSpawner.Instance.startingYOffset;
            note = LaneManager.Instance.GetNextNoteInLane(laneIndex);
            if (note == null) return false;
            float noteY = note.transform.position.y;
            // Prefer scheduled song time if available (more accurate and synced to audio DSP clock)
            var sched = note.GetComponent<ScheduledTime>();
            //mp = FindAnyObjectByType<MusicPlayer>();
            float currentSongSeconds = MusicPlayer.Instance != null ? (float)MusicPlayer.Instance.GetElapsedTimeDsp() : Time.time;
            var visual = note.GetComponent<NoteVisualChanger>();
            
            if (sched != null)
            {
                // scheduledSeconds is the song time when the note should be at the strike line
                secondsUntil = sched.scheduledSeconds - currentSongSeconds;
            }
            else
            {
                // Fallback to world-Y -> time mapping used by NoteSpawner
                // NoteSpawner: y = strikeY + startingYPosition + startingYOffset + (timeSeconds + spawnLeadSeconds) * spacingFactor
                // therefore timeSeconds = (y - baseY) / spacingFactor - spawnLeadSeconds
                secondsUntil = (noteY - baseY) / Mathf.Max(0.0001f, spacingFactor) - NoteSpawner.Instance.spawnLeadSeconds;
            }
            float autoHitWindowSeconds = Mathf.Min(0, hitWindowSeconds);
            if (Mathf.Abs(secondsUntil) <= hitWindowSeconds && !autoHit)
            {
                if (GameManager.Instance.enableLogging) Debug.Log("PlayerHit lane " + laneIndex + " note with " + secondsUntil + " seconds until strike line. (threshold: " + hitWindowSeconds + ")");
                GameObject syncro = Instantiate(synchroVisual);
                syncro.transform.position = new Vector3(laneIndex - 2, 0, 0);
                SyncIndObject syncInd = syncro.GetComponent<SyncIndObject>();
                if (syncInd)
                {
                    var sync = synchros.Find(s => s.syncInSeconds <= Mathf.Abs(secondsUntil));
                    syncInd.msText = secondsUntil * 1000;
                    syncInd.plainText = sync != null ? sync.syncInPlain : "null";
                }
                var sustainComp = note.GetComponent<SustainedNote>();
                if (visual != null)
                {
                    if (visual.currentNoteType == noteType)
                    {
                        LaneManager.Instance.UnregisterNote(note);
                    }
                    else if (noteType == NoteVisualChanger.NoteType.Any)
                    {
                        LaneManager.Instance.UnregisterNote(note);
                    }
                    else
                    {
                        return false;
                    }
                }
            

                Color sustainColor = Color.white;

                if (sustainComp != null && sustainComp.durationSeconds > 0f)
                {
                    NoteSpawner.Instance.ReturnObjectToPool(note);
                    // Start sustain tracking instead of immediately returning to pool.
                    activeSustains.Add(new ActiveSustain
                    {
                        note = note,
                        endTime = (float)MusicPlayer.Instance.currentTimeDSP + sustainComp.durationSeconds,
                        lane = laneIndex
                    });
                    // Optionally: play sustain start FX / scoring events here
                    if (ImprovedStrikeline.Instance != null)
                    {
                        ImprovedStrikeline.Instance.HitNote(laneIndex - 2, midiVelocity); // zero-based xOffset
                        ImprovedStrikeline.Instance.HitSustain(laneIndex - 2); // zero-based xOffset
                        ImprovedStrikeline.Instance.SLTopHold(laneIndex);
                    }
                    int visualLaneInd = 0;
                    switch (laneIndex)
                    {
                        case 0: sustainColor = Color.green; visualLaneInd = 0; break;
                        case 1: sustainColor = Color.red; visualLaneInd = 1; break;
                        case 2: sustainColor = Color.yellow; visualLaneInd = 2; break;
                        case 3: sustainColor = Color.blue; visualLaneInd = 3; break;
                        case 4: sustainColor = new Color(1f, 0.5f, 0f); visualLaneInd = 4; break;
                        case 7: sustainColor = Color.magenta; visualLaneInd = 2; break;
                        case 8: sustainColor = Color.green; visualLaneInd = 2; break;
                    }
                    // Spawn / show separate sustain visual managed by SustainManager
                    if (SustainManager.Instance != null)
                    {
                        SustainManager.Instance.StartSustain(visualLaneInd, sustainComp.durationSeconds, sustainColor, isChord);
                    }
                }
                else
                {
                    NoteSpawner.Instance.ReturnObjectToPool(note);
                    // Optionally: play tap FX / scoring events here
                    if (ImprovedStrikeline.Instance != null)
                    {
                        if (laneIndex == 7)
                        {
                            ImprovedStrikeline.Instance.HitNote(7, midiVelocity);
                            ImprovedStrikeline.Instance.SLTopHit(laneIndex);
                        }
                        else
                        {
                            ImprovedStrikeline.Instance.HitNote(laneIndex - 2, midiVelocity); // zero-based xOffset
                            ImprovedStrikeline.Instance.SLTopHit(laneIndex);
                        }
                    }
                }
                return true;
            }
            else if (secondsUntil <= autoHitWindowSeconds && autoHit)
            {
                if (GameManager.Instance.enableLogging) Debug.Log("AutoHit lane " + laneIndex + " note with " + secondsUntil + " seconds until strike line. (threshold: " + autoHitWindowSeconds + ")");
                GameObject syncro = Instantiate(synchroVisual);
                syncro.transform.position = new Vector3(laneIndex - 2, 0, 0);
                SyncIndObject syncInd = syncro.GetComponent<SyncIndObject>();
                if (syncInd)
                {
                    var sync = synchros.Find(s => s.syncInSeconds <= Mathf.Abs(secondsUntil));
                    syncInd.msText = secondsUntil * 1000;
                    syncInd.plainText = sync != null ? sync.syncInPlain : "null";
                }
                var sustainComp = note.GetComponent<SustainedNote>();
                LaneManager.Instance.UnregisterNote(note);
                Color sustainColor = Color.white;

                if (sustainComp != null && sustainComp.durationSeconds > 0f)
                {
                    NoteSpawner.Instance.ReturnObjectToPool(note);
                    // Start sustain tracking instead of immediately returning to pool.
                    activeSustains.Add(new ActiveSustain
                    {
                        note = note,
                        endTime = (float)MusicPlayer.Instance.currentTimeDSP + sustainComp.durationSeconds,
                        lane = laneIndex
                    });
                    // Optionally: play sustain start FX / scoring events here
                    if (ImprovedStrikeline.Instance != null)
                    {
                        if (laneIndex != 7) 
                        {
                            ImprovedStrikeline.Instance.HitNote(laneIndex - 2, midiVelocity); // zero-based xOffset
                        }
                        else
                        {
                            ImprovedStrikeline.Instance.HitNote(7, midiVelocity);
                        }
                        ImprovedStrikeline.Instance.HitSustain(laneIndex - 2); // zero-based xOffset
                        ImprovedStrikeline.Instance.SLTopHold(laneIndex);
                    }
                    int visualLaneInd = 0;
                    switch (laneIndex)
                    {
                        case 0: sustainColor = Color.green; visualLaneInd = 0; break;
                        case 1: sustainColor = Color.red; visualLaneInd = 1; break;
                        case 2: sustainColor = Color.yellow; visualLaneInd = 2; break;
                        case 3: sustainColor = Color.blue; visualLaneInd = 3; break;
                        case 4: sustainColor = new Color(1f, 0.5f, 0f); visualLaneInd = 4; break;
                        case 7: sustainColor = Color.magenta; visualLaneInd = 2; break;
                        case 8: sustainColor = Color.green; visualLaneInd = 2; break;
                    }
                    // Spawn / show separate sustain visual managed by SustainManager
                    if (SustainManager.Instance != null)
                    {
                        SustainManager.Instance.StartSustain(visualLaneInd, sustainComp.durationSeconds, sustainColor, isChord);
                    }
                }
                else
                {
                    NoteSpawner.Instance.ReturnObjectToPool(note);
                    // Optionally: play tap FX / scoring events here
                    if (ImprovedStrikeline.Instance != null)
                    {
                        if (laneIndex == 7)
                        {
                            ImprovedStrikeline.Instance.HitNote(7, midiVelocity);
                            ImprovedStrikeline.Instance.SLTopHit(laneIndex);
                        }
                        else
                        {
                            ImprovedStrikeline.Instance.HitNote(laneIndex - 2, midiVelocity); // zero-based xOffset
                            ImprovedStrikeline.Instance.SLTopHit(laneIndex);
                        }
                    }
                }
                return true;
            }
            else
            {
                return false;
            }
        }
        catch
        {
            return false;
        }
    }



    void UpdateActiveSustains()
    {
        if (activeSustains.Count == 0) return;
        float currentTime = (float)MusicPlayer.Instance.currentTimeDSP;

        for (int i = activeSustains.Count - 1; i >= 0; --i)
        {
            var s = activeSustains[i];
            if (s.note == null)
            {
                activeSustains.RemoveAt(i);
                continue;
            }

            // If sustain time elapsed, end it
            if (currentTime >= s.endTime || (s.releaseTimeoutActive && currentTime >= s.releaseTimeoutEndTime))
            {
                //Debug.Log(s.lane + " ended");
                if (NoteSpawner.Instance != null)
                {
                    NoteSpawner.Instance.ReturnObjectToPool(s.note);
                }
                activeSustains.RemoveAt(i);
                if (ImprovedStrikeline.Instance != null)
                {
                    ImprovedStrikeline.Instance.DisableSustainSparks(s.lane - 2);
                    ImprovedStrikeline.Instance.SLTopHit(s.lane);
                }
                if (SustainManager.Instance != null)
                {
                    SustainManager.Instance.EndSustain(s.lane);
                }
            }
            else
            {
                // sustain is ongoing; scoring / FX per-frame can be handled here
                if (UIUpdater.Instance != null)
                {
                    UIUpdater.Instance.UpdateForSustainHold(UIUpdater.Instance.inStar ? Time.deltaTime * 80f : Time.deltaTime * 40f); // e.g., score for holding sustain
                }
            }
        }
    }

    void StartSustainTimeoutForLane(int laneIndex)
    {
        foreach (var sustain in activeSustains)
        {
            if (sustain.lane == laneIndex)
            {
                sustain.releaseTimeoutEndTime = (float)MusicPlayer.Instance.currentTimeDSP + Mathf.Max(0f, gamepadSustainTimeoutSeconds);
                sustain.releaseTimeoutActive = true;
            }
        }
    }

    void ResetSustainTimeoutForLane(int laneIndex)
    {
        foreach (var sustain in activeSustains)
        {
            if (sustain.lane == laneIndex)
            {
                sustain.releaseTimeoutActive = false;
            }
        }
    }

    void EndSustainForLane(int laneIndex)
    {
        // Ends any active sustain that belongs to the released lane (player released fret early)
        for (int i = activeSustains.Count - 1; i >= 0; --i)
        {
            if (activeSustains[i].lane == laneIndex)
            {
                var note = activeSustains[i].note;
                if (note != null && NoteSpawner.Instance != null) NoteSpawner.Instance.ReturnObjectToPool(note);
                activeSustains.RemoveAt(i);
                if (ImprovedStrikeline.Instance != null)
                {
                    ImprovedStrikeline.Instance.DisableSustainSparks(laneIndex);
                    ImprovedStrikeline.Instance.SLTopHit(laneIndex);
                }
                if (SustainManager.Instance != null)
                {
                    SustainManager.Instance.EndSustain(laneIndex);
                }
            }
        }
    }

    void UpdateHitWindowVisual()
    {
        if (hitWindowInstance == null || NoteSpawner.Instance == null) return;

        float strikeY = NoteSpawner.Instance.GetStrikeLineY();
        float spacingFactor = GameManager.Instance.GetNoteSpeed();
        
        // visual height in world units approximated by seconds * spacingFactor
        float height = hitWindowSeconds * spacingFactor;
        // position at strike line
        Vector3 position = hitWindowInstance.transform.position;
        position.y = strikeY;
        hitWindowInstance.transform.position = position;

        // Scale: assume the prefab's localScale.y == 1 corresponds to height == 1 world unit.
        Vector3 scale = hitWindowInstance.transform.localScale;
        scale.y = height;
        hitWindowInstance.transform.localScale = scale;

        if (!showHitWindow)
        {
            hitWindowInstance.SetActive(false);
        }
        else
        {
            hitWindowInstance.SetActive(true);
        }
    }
}
