using UnityEngine;
using System;
using System.Collections.Generic;
using UnityEngine.SceneManagement;
using UnityEngine.Video;
using ManagedBass;
using System.Threading.Tasks;
using System.Collections;
using UnityEngine.Networking;
using Melanchall.DryWetMidi.Core;
using Melanchall.DryWetMidi.Multimedia;
using Melanchall.DryWetMidi.Interaction;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using UnityEngine.Audio;

public class MusicPlayer : MonoBehaviour
{
    static MusicPlayer _instance;
    public static MusicPlayer Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindAnyObjectByType<MusicPlayer>();
                if (_instance == null)
                {
                    var go = new GameObject("_MusicPlayer");
                    #if UNITY_EDITOR
                    go.hideFlags = HideFlags.HideAndDontSave;
                    #endif
                    _instance = go.AddComponent<MusicPlayer>();
                }
            }
            return _instance;
        }
    }
    public enum AudioSubsystemType
    {
        BASS,
        Unity
    }
    public AudioSubsystemType audioSubsystemType = AudioSubsystemType.BASS;
    public double musicVolume = 1.0;
    public VideoPlayer videoPlayer;
    public bool previewAudioPlaying = false;
    public double dspSongStart = 0.0;
    public bool isPaused = false;
    public double pausedElapsedDsp = 0.0;
    private Coroutine bassScheduledCoroutine = null;
    string videoURL;
    //NoteSpawner noteSpawner;
    bool bassInitialized = false;
    // ManagedBass stream handles
    private int songStreamHandle = 0;
    private AudioSource unitySongSource;
    public AudioSource previewAudioStream;
    public AudioMixer unityAudioMixer;
    public double currentTimeDSP = 0;
    public double currentTime = 0;
    public float previousTime = 0f;
    public float NSSonglength = 0;
    public double songLength = 0;
    public double graceEndSeconds = 4.0;
    float[] spectrumData = new float[512];
    int reverbFX = 0;
    // DSP fallback for platforms / channels that don't support ChannelSetFX
    int reverbDSP = 0;
    //ManagedBass.DSPProcedure reverbDspProc = null;
    // per-channel delay buffers for stereo wet output
    float[][] reverbDelayBuffers = null;
    int reverbFramePos = 0; // frame index into per-channel delay buffers
    int reverbDelayLen = 0; // number of frames in delay buffer
    int reverbDspChannels = 0;
    bool reverbUsingDspFallback = false;
    // Fallback parameters
    float reverbFallbackDelaySeconds = 0.12f;
    float reverbFallbackFeedback = 0.45f;
    float reverbFallbackMix = 0.4f; // wet mix (scale applied to delayed signal)
    float reverbWetGain = 1.2f; // amplify wet signal slightly
    int[] reverbChannelOffset = null; // per-channel stereo offset in frames
    // temporary buffers used by the DSP (cached to avoid allocations)
    float[] reverbTmpFloat = null;
    short[] reverbTmpShort = null;

    public bool seamlessMode = true;

    // DryWetMidi playback
    private Playback midiPlayback = null;
    private OutputDevice midiOutput = null;
    private MidiFile currentMidiFile = null;
    private Coroutine midiScheduledCoroutine = null;

    [System.Serializable]
    public class AudioStem
    {
        public string name;
        public int handle;
        public List<int> childHandles = new List<int>();
        [NonSerialized] public AudioSource audioSource;
        [NonSerialized] public List<AudioSource> childAudioSources = new List<AudioSource>();
        [NonSerialized] public Playback midiPlayback;
        public bool isMidi;
        public bool isPlaying;
        public float volume = 1f;
        public bool reverbEnabled;
        public int reverbFxHandle;
        public int reverbDspHandle;
    }

    private readonly Dictionary<string, AudioStem> stemChannels = new Dictionary<string, AudioStem>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<int, int> stemReverbFxByHandle = new Dictionary<int, int>();
    private readonly Dictionary<int, int> stemReverbDspByHandle = new Dictionary<int, int>();
    private readonly Dictionary<int, bool> stemReverbDspFallbackByHandle = new Dictionary<int, bool>();

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        DontDestroyOnLoad(this.gameObject);
    }

    
    private void InitBASS()
    {
        try
        {
            if (!Bass.Init())
            {
                if (Bass.LastError == Errors.Already)
                {
                    if (GameManager.Instance.enableLogging) Debug.Log("BASS already initialized.");
                    bassInitialized = true;
                }
                else
                {
                    if (GameManager.Instance.enableLogging) Debug.LogError("BASS init failed: " + Bass.LastError);
                    bassInitialized = false;
                }
            }
            else
            {
                bassInitialized = true;
                if (GameManager.Instance.enableLogging) Debug.Log("BASS initialized.");
            }
        }
        catch (Exception ex)
        {
            if (GameManager.Instance.enableLogging) Debug.LogError("BASS initialization exception: " + ex.Message);
            bassInitialized = false;
        }
    }

    public async Task TestFullAudio()
    {
        if (GameManager.Instance.enableLogging) Debug.Log("[MusicPlayer.TestFullAudio] Testing BASS Audio");
        await Task.Delay(Mathf.CeilToInt((float)await TestBASSAudio(Path.Combine(Application.streamingAssetsPath, "soundcheck.wav")) * 1000));
        if (GameManager.Instance.enableLogging) Debug.Log("[MusicPlayer.TestFullAudio] Testing Unity Audio");
        await Task.Delay(Mathf.CeilToInt(await TestUnityAudio(Path.Combine(Application.streamingAssetsPath, "soundcheck.wav")) * 1000));
    }

    public async Task<double> TestBASSAudio(string audioPath)
    {
        int testStream = await LoadRegularAudio(audioPath);
        if (testStream != 0)
        {
            Bass.ChannelPlay(testStream);
            long byteLength = Bass.ChannelGetLength(testStream);
            double secsLength = Bass.ChannelBytes2Seconds(testStream, byteLength);
            return secsLength;
        }
        else
        {
            if (GameManager.Instance.enableLogging) Debug.LogError("[MusicPlayer.TestBASS] Failed to test BASS audio playback: " + Bass.LastError);
            return 0.0;
        }
    }

    public async Task<float> TestUnityAudio(string audioPath)
    {
        AudioClip testClip = await LoadUnityAudioFile(audioPath);
        if (testClip == null) return 0f;
        GameObject go = new GameObject("TestClip");
        //go.transform.SetParent(this.transform, false);
        var src = go.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.spatialBlend = 0f;
        src.clip = testClip;
        src.volume = 1;
        src.Play();
        return testClip.length;
    }

    public async Task<AudioClip> LoadUnityAudioFile(string filePath)
    {
        if (string.IsNullOrEmpty(filePath)) return null;

        string uriPath = filePath.Contains("://") ? filePath : new Uri(Path.GetFullPath(filePath)).AbsoluteUri;
        using (UnityWebRequest uwr = UnityWebRequestMultimedia.GetAudioClip(uriPath, GetUnityAudioType(filePath)))
        {
            var oper = uwr.SendWebRequest();
            while (!oper.isDone) await Task.Yield();

            if (uwr.result != UnityWebRequest.Result.Success)
            {
                if (GameManager.Instance.enableLogging) Debug.LogError("Error loading audio clip: " + uwr.error);
                return null;
            }

            AudioClip clip = DownloadHandlerAudioClip.GetContent(uwr);
            if (clip != null)
            {
                clip.name = Path.GetFileNameWithoutExtension(filePath);
                return clip;
            }

            return null;
        }
    }

    private AudioType GetUnityAudioType(string filePath)
    {
        switch (Path.GetExtension(filePath).ToLowerInvariant())
        {
            case ".wav": return AudioType.WAV;
            case ".ogg": return AudioType.OGGVORBIS;
            case ".mp3": return AudioType.MPEG;
            case ".aiff":
            case ".aif": return AudioType.AIFF;
            case ".egg": return AudioType.OGGVORBIS; // Beat Saber custom song format (same as .ogg)
            default: return AudioType.UNKNOWN;
        }
    }

    private AudioMixerGroup GetAudioMixerGroupByName(string name)
    {
        AudioMixerGroup[] groups = unityAudioMixer.FindMatchingGroups(name);
        if (groups.Length > 0)
        {
            AudioMixerGroup sfxGroup = groups[0];
            return sfxGroup;
        }
        return null;
    }

    private AudioSource CreateUnityAudioSource(AudioClip clip, AudioMixerGroup amg, string sourceName, float volume)
    {
        GameObject sourceObject = new GameObject(sourceName);
        sourceObject.transform.SetParent(transform, false);
        AudioSource source = sourceObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.loop = false;
        source.clip = clip;
        source.outputAudioMixerGroup = amg;
        source.volume = Mathf.Clamp01(volume);
        return source;
    }

    private void SeekUnitySource(AudioSource source, double time)
    {
        if (source == null || source.clip == null) return;
        source.time = Mathf.Clamp((float)time, 0f, source.clip.length);
    }

    private void ResumeUnitySource(AudioSource source, double time)
    {
        if (source == null || source.clip == null) return;
        SeekUnitySource(source, time);
        source.Play();
    }

    private void SetUnityEcho(AudioSource source, bool enabled)
    {
        if (source == null) return;
        // Echo
        AudioEchoFilter echo = source.GetComponent<AudioEchoFilter>();
        if (enabled && echo == null) echo = source.gameObject.AddComponent<AudioEchoFilter>();
        if (echo == null) return;
        echo.delay = 120f;
        echo.decayRatio = reverbFallbackFeedback;
        echo.dryMix = 1f;
        echo.wetMix = reverbFallbackMix;
        echo.enabled = enabled;

        // Reverb
        AudioReverbFilter reverb = source.GetComponent<AudioReverbFilter>();
        if (enabled && reverb == null) reverb = source.gameObject.AddComponent<AudioReverbFilter>();
        if (reverb == null) return;
        // using default values for now
        reverb.enabled = enabled;
    }

    public async Task<int> LoadRegularAudio(string audioClipPath)
    {
        if (audioClipPath != null)
        {
            if (!bassInitialized) InitBASS();
            if (bassInitialized)
            {
                if (GameManager.Instance.enableLogging) Debug.Log("Loading regular audio (ManagedBass) from path: " + audioClipPath);
                try
                {
                    await Task.Yield();
                    // Create stream for file path
                    int streamHandle = Bass.CreateStream(audioClipPath, 0, 0, BassFlags.Prescan);
                    if (streamHandle == 0)
                    { 
                        if (GameManager.Instance.enableLogging) Debug.LogError("Failed to create BASS stream: " + Bass.LastError);
                        MessageBox.Instance.Show("Failed to create BASS stream: " + Bass.LastError + "<br>Audio playback Failed.", "Error", null);
                        return 0;
                    }
                    else
                    {
                        return streamHandle;
                    }
                }
                catch (Exception ex)
                {
                    if (GameManager.Instance.enableLogging) Debug.LogError("Exception creating BASS stream: " + ex.Message);
                    return 0;
                }
            }
            else
            {
                return 0;
            }
        }
        else
        {
            if (GameManager.Instance.enableLogging) Debug.LogError("No AudioClip provided to loadAudio.");
            return 0;
        }
    }
    public async Task loadSongAudio(string audioClipPath)
    {
        if (audioClipPath != null)
        {
            if (audioSubsystemType == AudioSubsystemType.Unity)
            {
                AudioClip clip = await LoadUnityAudioFile(audioClipPath);
                if (clip == null) return;
                if (unitySongSource != null) Destroy(unitySongSource.gameObject);
                unitySongSource = CreateUnityAudioSource(clip, GetAudioMixerGroupByName("Legacy Song Audio"), "Unity Song Audio", (float)musicVolume);
                NSSonglength = NoteSpawner.Instance != null ? NoteSpawner.Instance.songLengthInTicks : NSSonglength;
            }
            else
            {
                if (!bassInitialized) InitBASS();
                if (bassInitialized)
                {
                    if (GameManager.Instance.enableLogging) Debug.Log("Loading song audio (ManagedBass) from path: " + audioClipPath);
                    NSSonglength = NoteSpawner.Instance != null ? NoteSpawner.Instance.songLengthInTicks : NSSonglength;
                    try
                    {
                        await Task.Yield();
                        if (songStreamHandle != 0) { Bass.StreamFree(songStreamHandle); songStreamHandle = 0; }
                        songStreamHandle = Bass.CreateStream(audioClipPath, 0, 0, BassFlags.Prescan);
                        if (songStreamHandle == 0) { if (GameManager.Instance.enableLogging) Debug.LogError("Failed to create BASS stream: " + Bass.LastError); MessageBox.Instance.Show("Failed to create BASS stream: " + Bass.LastError + "<br>Audio playback Failed.", "Error", null); }
                    }
                    catch (Exception ex)
                    {
                        if (GameManager.Instance.enableLogging) Debug.LogError("Exception creating BASS stream: " + ex.Message);
                    }
                }
            }
        }
        else
        {
            if (GameManager.Instance.enableLogging) Debug.LogError("No AudioClip provided to loadAudio.");
        }
    }
    public async Task loadSongMidi(string audioClipPath)
    {
        if (string.IsNullOrEmpty(audioClipPath))
        {
            if (GameManager.Instance.enableLogging) Debug.LogError("No AudioClip provided to loadAudio.");
            return;
        }

        NSSonglength = NoteSpawner.Instance != null ? NoteSpawner.Instance.songLengthInTicks : NSSonglength;

        await Task.Yield();
        LoadMidiStemAudio("song", audioClipPath);
    }

    private OutputDevice GetMidiOutput()
    {
        if (midiOutput != null) return midiOutput;

        try
        {
            try
            {
                midiOutput = OutputDevice.GetByName("Microsoft GS Wavetable Synth");
            }
            catch
            {
                int deviceCount = OutputDevice.GetDevicesCount();
                if (deviceCount > 0) midiOutput = OutputDevice.GetByIndex(0);
            }
        }
        catch (Exception ex)
        {
            if (GameManager.Instance.enableLogging) Debug.LogError("Failed to select MIDI output device: " + ex.Message);
        }

        if (midiOutput == null)
        {
            if (GameManager.Instance.enableLogging) Debug.LogError("No MIDI output devices available on system.");
        }

        return midiOutput;
    }

    private AudioStem LoadMidiStemAudio(string stemName, string midiPath, float volume = 1f)
    {
        if (stemChannels.TryGetValue(stemName, out var existingStem))
        {
            StopStem(stemName, true);
        }

        try
        {
            OutputDevice output = GetMidiOutput();
            if (output == null) return null;

            MidiFile midiFile = MidiFile.Read(midiPath);
            Playback playback = midiFile.GetPlayback(output);
            var stem = new AudioStem
            {
                name = stemName,
                midiPlayback = playback,
                isMidi = true,
                isPlaying = false,
                volume = Mathf.Clamp01(volume),
                reverbEnabled = false
            };
            stemChannels[stemName] = stem;
            currentMidiFile = midiFile;
            midiPlayback = playback;
            return stem;
        }
        catch (Exception ex)
        {
            if (GameManager.Instance.enableLogging) Debug.LogError("Failed to load MIDI stem '" + stemName + "': " + ex.Message);
            return null;
        }
    }
    
    public void loadVideo(string videoClipPath)
    {
        if (!string.IsNullOrEmpty(videoClipPath))
        {
            videoURL = videoClipPath;
            if (videoPlayer != null)
            {
                if (!videoPlayer.isPrepared)
                {
                    videoPlayer.url = videoClipPath;
                    videoPlayer.Prepare();
                }
            }
            else
            {
                if (GameManager.Instance.enableLogging) Debug.LogError("No VideoPlayer found in the scene to load video.");
            }
        }
        else
        {
            if (GameManager.Instance.enableLogging) Debug.LogError("No videoClipPath provided to loadVideo.");
        }
    }

    // Schedule playback at a DSP time (AudioSettings.dspTime + offset)
    public void PlayScheduled(double dspTime)
    {
        dspSongStart = dspTime;
        // clear any paused state so DSP elapsed advances normally
        isPaused = false;
        pausedElapsedDsp = 0.0;

        // Do not start Video immediately — schedule audio, and start video when DSP time reaches dspSongStart
        if (videoPlayer != null)
        {
            try
            {
                videoPlayer.time = 0;
                videoPlayer.Pause();
            }
            catch { }
        }

        
        // Schedule BASS playback: wait until the DSP time is reached then start BASS streams
        if (bassScheduledCoroutine != null) StopCoroutine(bassScheduledCoroutine);
        bassScheduledCoroutine = StartCoroutine(StartBASSAt(dspTime));
    }

    private System.Collections.IEnumerator StartBASSAt(double dspStart)
    {
        // wait until the system DSP clock reaches the start time
        while (AudioSettings.dspTime < dspStart)
        {
            yield return null;
        }
        PlayAllStems();
        bassScheduledCoroutine = null;
        yield break;
    }

    private System.Collections.IEnumerator StartMidiAt(double dspStart)
    {
        while (AudioSettings.dspTime < dspStart)
        {
            yield return null;
        }
        if (midiPlayback != null)
        {
            try
            {
                midiPlayback.Start();
            }
            catch (Exception ex)
            {
                if (GameManager.Instance.enableLogging) Debug.LogError("Failed to start MIDI playback at scheduled time: " + ex.Message);
            }
        }
        midiScheduledCoroutine = null;
        yield break;
    }
    

    // Return elapsed song time in seconds according to the DSP clock.
    // If audio hasn't started yet this returns a negative time until dspSongStart.
    public double GetElapsedTimeDsp()
    {
        if (isPaused) return pausedElapsedDsp;
        return (AudioSettings.dspTime - dspSongStart) + GameManager.Instance.GetAudioOffset();
    }

    // Convenience: returns 0..end for code expecting non-negative elapsed seconds
    public double GetClampedElapsedTimeDsp()
    {
        return Math.Max(0.0, GetElapsedTimeDsp());
    }

    public IEnumerator PlayPooledPreviewAudio(AudioClip audioClip, float startPoint = 0, float volume = 1.0f)
    {
        if (audioClip != null)
        {
            previewAudioStream.clip = audioClip;
            previewAudioStream.time = startPoint / 1000;
            previewAudioStream.loop = true;
            previewAudioStream.Play();
            previewAudioPlaying = true;
            //yield return StartCoroutine(FadeInCoroutine(volume));
            //yield return new WaitForSeconds(1.0f);
            yield return null;
        }
    }
    public IEnumerator StopPreviewAudio(float fadeFromVol)
    {
        if (previewAudioStream != null)
        {
            //yield return StartCoroutine(FadeOutCoroutine(fadeFromVol));
            //yield return new WaitForSeconds(1.0f); // coroutines dont give execution length
            previewAudioStream.Stop();
            previewAudioStream.clip = null;
            previewAudioStream.time = 0;
            previewAudioPlaying = false;
            yield return null;
        }
    }
    IEnumerator FadeOutCoroutine(float lerpFromVol)
    {
        float duration = 1f; // Duration for the fill animation
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float fillAmount = Mathf.Lerp(lerpFromVol, 0f, elapsed / duration);
            if (previewAudioStream != null)
            {
                previewAudioStream.volume = fillAmount;
            }
            yield return null;
        }
    }
    IEnumerator FadeInCoroutine(float lerpToVol)
    {
        float duration = 1f; // Duration for the fill animation
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float fillAmount = Mathf.Lerp(0f, lerpToVol, elapsed / duration);
            if (previewAudioStream != null)
            {
                previewAudioStream.volume = fillAmount;
            }
            yield return null;
        }
    }

    public void resumeAudio()
    {
        if (audioSubsystemType == AudioSubsystemType.Unity)
        {
            ResumeUnitySource(unitySongSource, previousTime);
        }
        else if (bassInitialized)
        {
            try
            {
                if (songStreamHandle != 0)
                {
                    long pos = Bass.ChannelSeconds2Bytes(songStreamHandle, previousTime);
                    Bass.ChannelSetPosition(songStreamHandle, pos);
                    Bass.ChannelPlay(songStreamHandle);
                }
            }
            catch (Exception ex)
            {
                if (GameManager.Instance.enableLogging) Debug.LogError("Failed to resume BASS streams: " + ex.Message);
            }
        }

        if (isPaused)
        {
            double stemResumeTime = Math.Max(0.0, pausedElapsedDsp);
            foreach (var pair in stemChannels)
            {
                if (pair.Value == null || pair.Value.isMidi) continue;
                try
                {
                    if (audioSubsystemType == AudioSubsystemType.Unity)
                    {
                        ResumeUnitySource(pair.Value.audioSource, stemResumeTime);
                        foreach (var childSource in pair.Value.childAudioSources) ResumeUnitySource(childSource, stemResumeTime);
                    }
                    else
                    {
                        if (pair.Value.handle != 0)
                        {
                            Bass.ChannelSetPosition(pair.Value.handle, Bass.ChannelSeconds2Bytes(pair.Value.handle, stemResumeTime));
                            Bass.ChannelPlay(pair.Value.handle);
                        }
                        foreach (var childHandle in pair.Value.childHandles)
                        {
                            if (childHandle != 0)
                            {
                                Bass.ChannelSetPosition(childHandle, Bass.ChannelSeconds2Bytes(childHandle, stemResumeTime));
                                Bass.ChannelPlay(childHandle);
                            }
                        }
                    }
                    pair.Value.isPlaying = true;
                }
                catch (Exception ex)
                {
                    if (GameManager.Instance.enableLogging) Debug.LogError("Failed to resume stem '" + pair.Key + "' from paused time: " + ex.Message);
                }
            }
        }
        // Resume MIDI playback if available
        if (midiPlayback != null)
        {
            try
            {
                midiPlayback.MoveToTime(new MetricTimeSpan(TimeSpan.FromSeconds(pausedElapsedDsp)));
                midiPlayback.Start();
            }
            catch (Exception ex)
            {
                if (GameManager.Instance.enableLogging) Debug.LogError("Failed to resume MIDI playback: " + ex.Message);
            }
        }
        // Adjust DSP anchor so DSP-derived elapsed time continues from where we paused
        dspSongStart = AudioSettings.dspTime - pausedElapsedDsp;
        isPaused = false;
        if (videoPlayer != null)
        {
            try
            {
                videoPlayer.time = pausedElapsedDsp;
                videoPlayer.Play();
            }
            catch { }
        }
    }
    public void stopAudio(bool freeBass = true)
    {
        if (bassScheduledCoroutine != null)
        {
            StopCoroutine(bassScheduledCoroutine);
            bassScheduledCoroutine = null;
        }
        if (midiScheduledCoroutine != null)
        {
            StopCoroutine(midiScheduledCoroutine);
            midiScheduledCoroutine = null;
        }
        if (songStreamHandle != 0 && bassInitialized)
        {
            try { previousTime = (float)Bass.ChannelBytes2Seconds(songStreamHandle, Bass.ChannelGetPosition(songStreamHandle)); } catch { }
            try
            {
                if (reverbFX != 0)
                {
                    try { Bass.ChannelRemoveFX(songStreamHandle, reverbFX); } catch { }
                    reverbFX = 0;
                }
                if (reverbUsingDspFallback || reverbDSP != 0)
                {
                    try { Bass.ChannelRemoveDSP(songStreamHandle, reverbDSP); } catch { }
                    reverbDSP = 0;
                    reverbUsingDspFallback = false;
                }
            }
            catch { }
            try { Bass.ChannelStop(songStreamHandle); } catch { }
            try { Bass.StreamFree(songStreamHandle); } catch { }
            songStreamHandle = 0;
        }
        if (unitySongSource != null)
        {
            unitySongSource.Stop();
            Destroy(unitySongSource.gameObject);
            unitySongSource = null;
        }
        if (midiPlayback != null)
        {
            try { midiPlayback.Stop(); midiPlayback.Dispose(); } catch { }
            midiPlayback = null;
        }
        if (midiOutput != null)
        {
            try { midiOutput.Dispose(); } catch { }
            midiOutput = null;
        }
        if (videoPlayer != null) videoPlayer.Stop();
        if (freeBass && audioSubsystemType == AudioSubsystemType.BASS && bassInitialized)
        {
            try { Bass.Free(); } catch { }
            bassInitialized = false;
        }
    }
    public void pauseAudio()
    { 
        
        if (videoPlayer != null) videoPlayer.Pause();
        if (audioSubsystemType == AudioSubsystemType.Unity)
        {
            if (unitySongSource != null)
            {
                previousTime = unitySongSource.time;
                unitySongSource.Pause();
            }
        }
        else if (bassInitialized)
        {
            if (songStreamHandle != 0)
            {
                try { previousTime = (float)Bass.ChannelBytes2Seconds(songStreamHandle, Bass.ChannelGetPosition(songStreamHandle)); } catch { }
                try { Bass.ChannelPause(songStreamHandle); } catch { }
            }
        }
        if (midiPlayback != null)
        {
            try { midiPlayback.Stop(); } catch { }
        }
        

        // record paused elapsed DSP time and stop visuals
        pausedElapsedDsp = GetElapsedTimeDsp();
        isPaused = true;
    }
    public void MuteAllAudio(bool toggle)
    {
        if (toggle)
        {
            if (audioSubsystemType == AudioSubsystemType.Unity && unitySongSource != null) unitySongSource.volume = 0f;
            if (audioSubsystemType == AudioSubsystemType.BASS && bassInitialized)
            {
                if (songStreamHandle != 0)
                {
                    try { Bass.ChannelSetAttribute(songStreamHandle, ChannelAttribute.Volume, 0.0); } catch { }
                }
            }
            if (previewAudioPlaying)
            {
                previewAudioStream.volume = 0f;
            }
        }
        else
        {
            if (audioSubsystemType == AudioSubsystemType.Unity && unitySongSource != null) unitySongSource.volume = 1f;
            if (audioSubsystemType == AudioSubsystemType.BASS && bassInitialized)
            {
                if (songStreamHandle != 0)
                {
                    try { Bass.ChannelSetAttribute(songStreamHandle, ChannelAttribute.Volume, 1.0); } catch { }
                }
            }
            if (previewAudioPlaying)
            {
                previewAudioStream.volume = 1f;
            }
        }
    }

    public void SetMusicVolume(double amount)
    {
        if (audioSubsystemType == AudioSubsystemType.Unity && unitySongSource != null)
        {
            unitySongSource.volume = Mathf.Clamp01((float)amount);
        }
        if (audioSubsystemType == AudioSubsystemType.BASS && bassInitialized)
        {
            if (songStreamHandle != 0)
            {
                try { Bass.ChannelSetAttribute(songStreamHandle, ChannelAttribute.Volume, amount); } catch { }
            }
        }
    }
    public void RestartAt(double time)
    {
        if (isPaused) return;
        if (audioSubsystemType == AudioSubsystemType.BASS && bassInitialized)
        {
            if (songStreamHandle != 0)
            {
                long restartPos = Bass.ChannelSeconds2Bytes(songStreamHandle, time);
                Bass.ChannelStop(songStreamHandle);
                Bass.ChannelSetPosition(songStreamHandle, restartPos);
                Bass.ChannelPlay(songStreamHandle);
            }
        }
        if (audioSubsystemType == AudioSubsystemType.Unity)
        {
            SeekUnitySource(unitySongSource, time);
            foreach (var stem in stemChannels.Values)
            {
                if (stem == null || stem.isMidi) continue;
                SeekUnitySource(stem.audioSource, time);
                foreach (var childSource in stem.childAudioSources) SeekUnitySource(childSource, time);
            }
        }
        if (midiPlayback != null)
        {
            try
            {
                midiPlayback.Stop();
                midiPlayback.MoveToTime(new MetricTimeSpan(TimeSpan.FromSeconds(time)));
                midiPlayback.Start();
            }
            catch (Exception ex)
            {
                if (GameManager.Instance.enableLogging) Debug.LogError("Failed to restart MIDI playback: " + ex.Message);
            }
        }
    }

    // Update is called once per frame
    void Update()
    {
        //SetAllStemVolume((float)musicVolume);
        if (NoteSpawner.Instance != null)
        {
            // Provide DSP-derived elapsed seconds (may be negative before scheduled start)
            double dspElapsed = GetElapsedTimeDsp();
            if (GameManager.Instance.inSong) 
            {
                NoteSpawner.Instance.UpdateCurrentTick((float)dspElapsed);
            }
            else
            {
                NoteSpawner.Instance.UpdateCurrentTick(-0.01f);
            }
            currentTimeDSP = dspElapsed;
            songLength = NoteSpawner.Instance.songLengthInTicks / 1000;
            if (GameManager.Instance.inSong && currentTimeDSP >= songLength + graceEndSeconds)
            {
                if (GameManager.Instance.inSetlist)
                {
                    var states = new List<GameManager.GameStates>{GameManager.GameStates.PlayNextSong};
                    if (GameManager.Instance.autoSave) states.Add(GameManager.GameStates.Autosave);
                    StartCoroutine(EndSong(states));
                }
                else
                {
                    var states = new List<GameManager.GameStates>{GameManager.GameStates.SongCleared};
                    if (GameManager.Instance.autoSave) states.Add(GameManager.GameStates.Autosave);
                    StartCoroutine(EndSong(states));
                }
            }
            if (GameManager.Instance.inSong && LaneInputManager.Instance.autoPlayEnabled)
            {
                OldInputManager inputManager = FindAnyObjectByType<OldInputManager>();
                inputManager.denyInput = true;
            }
            else if (!GameManager.Instance.inSong)
            {
                OldInputManager inputManager = FindAnyObjectByType<OldInputManager>();
                inputManager.denyInput = false;
            }
        }
        videoPlayer = FindFirstObjectByType<VideoPlayer>();
        // Start video playback exactly when the DSP start time is reached
        if (videoPlayer != null && !videoPlayer.isPlaying && dspSongStart > 0.0 && AudioSettings.dspTime >= dspSongStart && !isPaused)
        {
            try
            {
                // align video to audio elapsed
                double elapsed = GetClampedElapsedTimeDsp();
                videoPlayer.time = elapsed;
                videoPlayer.Play();
            }
            catch { }
        }
        if (videoPlayer != null && !videoPlayer.isPlaying && videoPlayer.isPrepared && currentTimeDSP > previousTime && !isPaused && GameManager.Instance.inSong)
        {
            if (GameManager.Instance.enableLogging) Debug.Log("Syncing video to audio at time: " + currentTimeDSP);
            videoPlayer.time = currentTimeDSP;
            videoPlayer.Play();
        }
        else if (videoPlayer != null && videoPlayer.isPrepared && !videoPlayer.isPlaying && videoPlayer.time == videoPlayer.length)
        {
            videoPlayer.Stop();
            videoPlayer.url = string.Empty;
            videoPlayer.enabled = false;
        }
    }
    // Unloads song resources and plays "You Rock" animation if player successfully cleared the song
    public IEnumerator EndSong(List<GameManager.GameStates> states)
    {
        if (GameManager.Instance.enableLogging) Debug.Log("[MusicPlayer.EndSong] Unloading song...");
        UIUpdater.Instance.ScoreVisibility(false);
        GameManager.Instance.inSong = false;
        GameManager.Instance.currentSongLengthInTicks = 0;
        NoteSpawner.Instance.songLengthInTicks = 0;
        StopAllStems(true);
        if (videoPlayer != null)
        {
            videoPlayer.Stop();
        }
        List<string> savedData = new List<string>
        {
            $"songId = {GameManager.Instance.currentSongID}",
            $"songPath = {GameManager.Instance.currentSongPath}",
            $"username = {GameManager.Instance.currentSignedInUser}",
            $"playerType = {GameManager.Instance.currentPart}",
            $"playerDiff = {GameManager.Instance.ddst}",
            $"score = {UIUpdater.Instance.savedScore}",
            $"nAll = {UIUpdater.Instance.savedGeneralNotesHit}",
            $"nPerfect = {UIUpdater.Instance.savedPerfectNotesHit}",
            $"nGood = {UIUpdater.Instance.savedGoodNotesHit}",
            $"nOkay = {UIUpdater.Instance.savedOkayNotesHit}",
            $"nBad = {UIUpdater.Instance.savedBadNotesHit}",
            $"nMissed = {UIUpdater.Instance.savedMissedNotes}",
            $"nSustain = {UIUpdater.Instance.savedSustainScore}",
            $"nMaxStreak = {UIUpdater.Instance.maxCombo}"
        };
        List<SaveData.DataEntry> dataEntries = new List<SaveData.DataEntry>
        {
            { new SaveData.DataEntry { key = "teir", value = SaveData.CalculateTeir((Mathf.Max(1, UIUpdater.Instance.savedGeneralNotesHit) / Mathf.Max(1, GameManager.Instance.currentSongNotes.Count)) * 100) } },
            { new SaveData.DataEntry { key = "acc", value = ((float)((Mathf.Max(1, UIUpdater.Instance.savedGeneralNotesHit) / Mathf.Max(1, GameManager.Instance.currentSongNotes.Count)) * 100)).ToString() } },
            { new SaveData.DataEntry { key = "name", value = GameManager.Instance.currentSongTitle } },
            { new SaveData.DataEntry { key = "score", value = UIUpdater.Instance.savedScore.ToString() } },
            { new SaveData.DataEntry { key = "perfect", value = UIUpdater.Instance.savedPerfectNotesHit.ToString() } },
            { new SaveData.DataEntry { key = "good", value = UIUpdater.Instance.savedGoodNotesHit.ToString() } },
            { new SaveData.DataEntry { key = "okay", value = UIUpdater.Instance.savedOkayNotesHit.ToString() } },
            { new SaveData.DataEntry { key = "bad", value = UIUpdater.Instance.savedBadNotesHit.ToString() } },
            { new SaveData.DataEntry { key = "miss", value = UIUpdater.Instance.savedMissedNotes.ToString() } },
            { new SaveData.DataEntry { key = "mns", value = UIUpdater.Instance.maxCombo.ToString() } },
            { new SaveData.DataEntry { key = "sb", value = UIUpdater.Instance.savedSustainScore.ToString() } },
            { new SaveData.DataEntry { key = "cm", value = GameManager.Instance.currentPart } }
        };
        GameManager.Instance.ResetAllValues();
        ImprovedStrikeline.Instance.ResetAnims();
        VenueAnimationPlayer.Instance.Unload();
        VenueAnimationPlayer.Instance.TryToggleHighwayCam(false);
        if (GameManager.Instance.enableLogging) Debug.Log("[MusicPlayer.EndSong] Song unloaded.");

        foreach (var state in states)
        {
            if (state == GameManager.GameStates.Autosave)
            {
                Scoring.Save(savedData);
                SaveData.Instance.UpdateInfo(dataEntries);
            }
            else if (state == GameManager.GameStates.SongCleared)
            {
                StartCoroutine(GameManager.Instance.PlayerRocksAnim());
            }
            else if (state == GameManager.GameStates.PlayNextSong)
            {
                try
                {
                    GameManager.Instance.currentSetlistIndex++;
                    StartCoroutine(GameManager.Instance.PlaySongGlobal(GameManager.Instance.currentSetlistPaths[GameManager.Instance.currentSetlistIndex], false));
                }
                catch
                {
                    GameManager.Instance.currentSetlistIndex = 0;
                    GameManager.Instance.currentSetlistPaths.Clear();
                    if (GameManager.Instance.enableLogging) Debug.Log("[MusicPlayer.EndSong] Assuming end of setlist, setlist will be cleared");
                    StartCoroutine(GameManager.Instance.PlayerRocksAnim("Setlist Cleared!"));
                }
            }
        }
        yield return null;
    }
    // returns non-DSP elapsed time
    public double GetElapsedTime()
    {
        if (midiPlayback != null)
        {
            try
            {
                var mt = midiPlayback.GetCurrentTime<MetricTimeSpan>();
                return mt.TotalSeconds;
            }
            catch { return 0f; }
        }
        if (audioSubsystemType == AudioSubsystemType.Unity)
        {
            AudioSource source = unitySongSource ?? stemChannels.Values.FirstOrDefault(stem => stem != null && !stem.isMidi && stem.audioSource != null)?.audioSource;
            return source != null ? source.time : 0f;
        }
        if (bassInitialized && songStreamHandle != 0)
        {
            try
            {
                long pos = Bass.ChannelGetPosition(songStreamHandle);
                double secs = Bass.ChannelBytes2Seconds(songStreamHandle, pos);
                return secs;
            }
            catch { return 0f; }
        }
        return 0f;
    }
    // returns song audio length
    public double GetSongLength()
    {
        if (midiPlayback != null)
        {
            try
            {
                var dur = midiPlayback.GetDuration<MetricTimeSpan>();
                return dur.TotalSeconds;
            }
            catch { return 0f; }
        }
        if (audioSubsystemType == AudioSubsystemType.Unity)
        {
            AudioSource source = unitySongSource ?? stemChannels.Values.FirstOrDefault(stem => stem != null && !stem.isMidi && stem.audioSource != null)?.audioSource;
            return source != null && source.clip != null ? source.clip.length : 0f;
        }
        if (bassInitialized && songStreamHandle != 0)
        {
            try
            {
                long length = Bass.ChannelGetLength(songStreamHandle);
                double secs = Bass.ChannelBytes2Seconds(songStreamHandle, length);
                return secs;
            }
            catch { return 0f; }
        }
        return 0f;
    }
    // unused, returns non-stem song peak amplitude
    public short GetSongAudioLevel()
    {
        if (bassInitialized && songStreamHandle != 0)
        {
            try
            {
                short level = (short)Bass.ChannelGetLevel(songStreamHandle);
                return level;
            }
            catch { return 0; }
        }
        return 0;
    }
    // unused, returns sample data
    public int GetSongData()
    {
        if (bassInitialized && songStreamHandle != 0)
        {
            try
            {

                int level = Bass.ChannelGetData(songStreamHandle, spectrumData, 1);
                return level;
            }
            catch { return 0; }
        }
        return 0;
    }
    #region Stem API
    private string GetSupportedStemFilePath(string songFolderPath, string stemName)
    {
        if (string.IsNullOrEmpty(songFolderPath) || !Directory.Exists(songFolderPath))
        {
            return null;
        }

        var loader = SongFolderLoader.Instance;
        var supportedExtensions = loader != null && loader.supportedFormats != null && loader.supportedFormats.Count > 0
            ? loader.supportedFormats
            : new List<string> { "wav", "ogg", "mp3", "opus", "mid", "midi" };

        foreach (var extension in supportedExtensions)
        {
            var candidatePath = Path.Combine(songFolderPath, stemName + "." + extension.TrimStart('.'));
            if (File.Exists(candidatePath))
            {
                return candidatePath;
            }
        }

        foreach (var file in Directory.GetFiles(songFolderPath))
        {
            var fileStem = Path.GetFileNameWithoutExtension(file);
            var extension = Path.GetExtension(file).TrimStart('.').ToLowerInvariant();
            if (string.Equals(fileStem, stemName, StringComparison.OrdinalIgnoreCase)
                && supportedExtensions.Any(ext => string.Equals(ext, extension, StringComparison.OrdinalIgnoreCase)))
            {
                return file;
            }
        }

        return null;
    }

    private List<string> GetStemFilesByName(string songFolderPath, string stemName)
    {
        if (string.IsNullOrEmpty(songFolderPath) || !Directory.Exists(songFolderPath))
        {
            return new List<string>();
        }

        var loader = SongFolderLoader.Instance;
        var supportedExtensions = loader != null && loader.supportedFormats != null && loader.supportedFormats.Count > 0
            ? loader.supportedFormats
            : new List<string> { "wav", "ogg", "mp3", "opus", "mid", "midi" };

        var matchingFiles = Directory.GetFiles(songFolderPath)
            .Where(file =>
            {
                var fileStem = Path.GetFileNameWithoutExtension(file);
                var extension = Path.GetExtension(file).TrimStart('.').ToLowerInvariant();
                return supportedExtensions.Any(ext => string.Equals(ext, extension, StringComparison.OrdinalIgnoreCase))
                    && string.Equals(fileStem, stemName, StringComparison.OrdinalIgnoreCase);
            })
            .OrderBy(file => file)
            .ToList();

        if (matchingFiles.Count > 0)
        {
            return matchingFiles;
        }

        if (string.Equals(stemName, "drums", StringComparison.OrdinalIgnoreCase))
        {
            return Directory.GetFiles(songFolderPath)
                .Where(file =>
                {
                    var fileStem = Path.GetFileNameWithoutExtension(file);
                    var extension = Path.GetExtension(file).TrimStart('.').ToLowerInvariant();
                    return supportedExtensions.Any(ext => string.Equals(ext, extension, StringComparison.OrdinalIgnoreCase))
                        && fileStem.StartsWith("drums_", StringComparison.OrdinalIgnoreCase)
                        && fileStem.Length > "drums_".Length;
                })
                .OrderBy(file => file)
                .ToList();
        }

        return new List<string>();
    }

    private bool IsMidiPath(string audioClipPath)
    {
        string extension = Path.GetExtension(audioClipPath).TrimStart('.');
        return string.Equals(extension, "mid", StringComparison.OrdinalIgnoreCase)
            || string.Equals(extension, "midi", StringComparison.OrdinalIgnoreCase);
    }

    private bool IsLoadedStem(AudioStem stem)
    {
        return stem != null && (stem.handle != 0 || stem.audioSource != null || stem.midiPlayback != null);
    }

    public IEnumerator LoadAvailableStemsInPath(string songFolderPath)
    {
        if (string.IsNullOrEmpty(songFolderPath) || !Directory.Exists(songFolderPath))
        {
            if (GameManager.Instance.enableLogging) Debug.LogError("[MusicPlayer.LoadAvailableStemsInPath] Invalid song folder path: " + songFolderPath);
            yield return null;
        }

        string[] stemNames = { "song", "guitar", "rhythm", "bass", "keys", "drums", "vocals" };
        foreach (var stemName in stemNames)
        {
            if (string.Equals(stemName, "drums", StringComparison.OrdinalIgnoreCase))
            {
                var drumFiles = GetStemFilesByName(songFolderPath, stemName);
                if (drumFiles.Count > 1)
                {
                    if (_ = LoadSplitStemAudio(stemName, drumFiles) != null)
                    {
                        if (GameManager.Instance.enableLogging) Debug.Log("[MusicPlayer.LoadAvailableStemsInPath] Loaded mixed-down drums audio from " + drumFiles.Count + " split files.");
                    }
                    continue;
                }
            }

            string stemPath = GetSupportedStemFilePath(songFolderPath, stemName);
            if (string.IsNullOrEmpty(stemPath))
            {
                continue;
            }

            if (_ = LoadStemAudio(stemName, stemPath) != null)
            {
                if (GameManager.Instance.enableLogging) Debug.Log("[MusicPlayer.LoadAvailableStemsInPath] Loaded " + stemName + " audio from " + Path.GetFileName(stemPath) + ".");
                yield return null;
            }
        }
    }

    private async Task<AudioStem> LoadSplitStemAudio(string stemName, List<string> drumFiles)
    {
        if (drumFiles == null || drumFiles.Count == 0)
        {
            return null;
        }

        if (stemChannels.TryGetValue(stemName, out var existingStem) && IsLoadedStem(existingStem))
        {
            StopStem(stemName, true);
        }

        var primaryStem = await LoadStemAudio(stemName, drumFiles[0]);
        if (primaryStem == null)
        {
            return null;
        }

        primaryStem.childHandles.Clear();
        primaryStem.childAudioSources.Clear();
        for (int i = 1; i < drumFiles.Count; i++)
        {
            if (audioSubsystemType == AudioSubsystemType.Unity)
            {
                AudioClip childClip = await LoadUnityAudioFile(drumFiles[i]);
                if (childClip == null)
                {
                    if (GameManager.Instance.enableLogging) Debug.LogWarning("LoadSplitStemAudio: failed to load split drums clip '" + drumFiles[i] + "'.");
                    continue;
                }
                AudioSource childSource = CreateUnityAudioSource(childClip, GetAudioMixerGroupByName(stemName + " Split " + i), stemName + " Split " + i, primaryStem.volume);
                primaryStem.childAudioSources.Add(childSource);
                continue;
            }

            int childHandle = Bass.CreateStream(drumFiles[i], 0, 0, BassFlags.Prescan);
            if (childHandle == 0)
            {
                if (GameManager.Instance.enableLogging) Debug.LogWarning("LoadSplitStemAudio: failed to create split drums handle for '" + drumFiles[i] + "': " + Bass.LastError);
                continue;
            }

            Bass.ChannelSetAttribute(childHandle, ChannelAttribute.Volume, 1f);
            primaryStem.childHandles.Add(childHandle);
        }

        return primaryStem;
    }

    public async Task<AudioStem> LoadStemAudio(string stemName, string audioClipPath, float volume = 1f, bool autoplay = false)
    {
        if (string.IsNullOrWhiteSpace(stemName))
        {
            if (GameManager.Instance.enableLogging) Debug.LogError("LoadStemAudio: stemName is required.");
            return null;
        }
        if (string.IsNullOrEmpty(audioClipPath))
        {
            if (GameManager.Instance.enableLogging) Debug.LogError("LoadStemAudio: audioClipPath is required for stem '" + stemName + "'.");
            return null;
        }

        if (IsMidiPath(audioClipPath))
        {
            AudioStem midiStem = LoadMidiStemAudio(stemName, audioClipPath, volume);
            if (midiStem != null && autoplay)
            {
                PlayStem(stemName);
            }
            return midiStem;
        }

        if (stemChannels.TryGetValue(stemName, out var existingStem) && IsLoadedStem(existingStem))
        {
            StopStem(stemName, true);
        }

        if (audioSubsystemType == AudioSubsystemType.Unity)
        {
            AudioClip clip = await LoadUnityAudioFile(audioClipPath);
            if (clip == null)
            {
                if (GameManager.Instance.enableLogging) Debug.LogError("LoadStemAudio: failed to load Unity audio clip for stem '" + stemName + "'.");
                return null;
            }

            AudioSource source = CreateUnityAudioSource(clip, GetAudioMixerGroupByName(stemName + " Audio"), stemName + " Audio", volume);
            var unityStem = new AudioStem
            {
                name = stemName,
                audioSource = source,
                volume = Mathf.Clamp01(volume),
                isPlaying = false,
                reverbEnabled = false
            };
            stemChannels[stemName] = unityStem;
            if (autoplay) PlayStem(stemName);
            return unityStem;
        }

        if (!bassInitialized) InitBASS();
        if (!bassInitialized) return null;

#if UNITY_STANDALONE_WIN && UNITY_64
        if (Path.GetExtension(audioClipPath) == "opus")
        {
            Bass.PluginLoad(Application.streamingAssetsPath + Path.DirectorySeparatorChar + "bassopus_x64.dll"); // try to load manually
        }
#endif

        int stemHandle = Bass.CreateStream(audioClipPath, 0, 0, BassFlags.Prescan);
        if (stemHandle == 0)
        {
            if (GameManager.Instance.enableLogging) Debug.LogError("LoadStemAudio: failed to create stem handle for '" + stemName + "': " + Bass.LastError);
            return null;
        }

        Bass.ChannelSetAttribute(stemHandle, ChannelAttribute.Volume, Mathf.Clamp01(volume));

        var stem = new AudioStem
        {
            name = stemName,
            handle = stemHandle,
            volume = Mathf.Clamp01(volume),
            isPlaying = autoplay,
            reverbEnabled = false,
            reverbFxHandle = 0,
            reverbDspHandle = 0
        };

        stemChannels[stemName] = stem;

        if (autoplay)
        {
            Bass.ChannelPlay(stemHandle);
        }

        return stem;
    }

    public async Task<AudioStem> LoadNonStemmedAudio(string audioClipPath, float volume = 1f, bool autoplay = false)
    {
        string unStemmedName = "song";
        if (string.IsNullOrEmpty(audioClipPath))
        {
            if (GameManager.Instance.enableLogging) Debug.LogError("LoadStemAudio: audioClipPath is required.");
            return null;
        }

        if (IsMidiPath(audioClipPath))
        {
            AudioStem midiStem = LoadMidiStemAudio(unStemmedName, audioClipPath, volume);
            if (midiStem != null && autoplay)
            {
                PlayStem(unStemmedName);
            }
            return midiStem;
        }

        if (stemChannels.TryGetValue(unStemmedName, out var existingStem) && IsLoadedStem(existingStem))
        {
            StopStem(unStemmedName, true);
        }

        if (audioSubsystemType == AudioSubsystemType.Unity)
        {
            AudioClip clip = await LoadUnityAudioFile(audioClipPath);
            if (clip == null)
            {
                if (GameManager.Instance.enableLogging) Debug.LogError("LoadStemAudio: failed to load Unity audio clip for stem '" + unStemmedName + "'.");
                return null;
            }

            AudioSource source = CreateUnityAudioSource(clip, GetAudioMixerGroupByName(unStemmedName + " Audio"), unStemmedName + " Audio", volume);
            var unityStem = new AudioStem
            {
                name = unStemmedName,
                audioSource = source,
                volume = Mathf.Clamp01(volume),
                isPlaying = false,
                reverbEnabled = false
            };
            stemChannels[unStemmedName] = unityStem;
            if (autoplay) PlayStem(unStemmedName);
            return unityStem;
        }

        if (!bassInitialized) InitBASS();
        if (!bassInitialized) return null;

#if UNITY_STANDALONE_WIN && UNITY_64
        if (Path.GetExtension(audioClipPath) == "opus")
        {
            Bass.PluginLoad(Application.streamingAssetsPath + Path.DirectorySeparatorChar + "bassopus_x64.dll"); // try to load manually
        }
#endif

        int stemHandle = Bass.CreateStream(audioClipPath, 0, 0, BassFlags.Prescan);
        if (stemHandle == 0)
        {
            if (GameManager.Instance.enableLogging) Debug.LogError("LoadStemAudio: failed to create stem handle for '" + unStemmedName + "': " + Bass.LastError);
            return null;
        }

        Bass.ChannelSetAttribute(stemHandle, ChannelAttribute.Volume, Mathf.Clamp01(volume));

        var stem = new AudioStem
        {
            name = unStemmedName,
            handle = stemHandle,
            volume = Mathf.Clamp01(volume),
            isPlaying = autoplay,
            reverbEnabled = false,
            reverbFxHandle = 0,
            reverbDspHandle = 0
        };

        stemChannels[unStemmedName] = stem;

        if (autoplay)
        {
            Bass.ChannelPlay(stemHandle);
        }

        return stem;
    }

    private void ResumeStemChannel(int handle, double resumeSeconds)
    {
        if (handle == 0) return;

        try
        {
            if (isPaused && resumeSeconds >= 0.0)
            {
                long pos = Bass.ChannelSeconds2Bytes(handle, resumeSeconds);
                Bass.ChannelSetPosition(handle, pos);
            }

            Bass.ChannelPlay(handle);
        }
        catch (Exception ex)
        {
            if (GameManager.Instance.enableLogging) Debug.LogError("ResumeStemChannel failed for handle '" + handle + "': " + ex.Message);
        }
    }

    private void PlayUnityStemSource(AudioSource source, double resumeSeconds)
    {
        if (source == null) return;
        if (resumeSeconds >= 0.0) SeekUnitySource(source, resumeSeconds);
        source.Play();
    }

    public void PlayStem(string stemName)
    {
        if (stemChannels.TryGetValue(stemName, out var stem) && IsLoadedStem(stem))
        {
            try
            {
                double resumeSeconds = isPaused ? Math.Max(0.0, pausedElapsedDsp) : -1.0;
                if (stem.isMidi)
                {
                    if (resumeSeconds >= 0.0)
                    {
                        stem.midiPlayback.MoveToTime(new MetricTimeSpan(TimeSpan.FromSeconds(resumeSeconds)));
                    }
                    stem.midiPlayback.Start();
                }
                else
                {
                    if (audioSubsystemType == AudioSubsystemType.Unity)
                    {
                        PlayUnityStemSource(stem.audioSource, resumeSeconds);
                        foreach (var childSource in stem.childAudioSources) PlayUnityStemSource(childSource, resumeSeconds);
                    }
                    else
                    {
                        ResumeStemChannel(stem.handle, resumeSeconds);
                        foreach (var childHandle in stem.childHandles)
                        {
                            if (childHandle != 0) ResumeStemChannel(childHandle, resumeSeconds);
                        }
                    }
                }
                stem.isPlaying = true;
            }
            catch (Exception ex)
            {
                if (GameManager.Instance.enableLogging) Debug.LogError("PlayStem failed for '" + stemName + "': " + ex.Message);
            }
        }
    }


    public void PauseStem(string stemName)
    {
        if (stemChannels.TryGetValue(stemName, out var stem) && IsLoadedStem(stem))
        {
            pausedElapsedDsp = GetElapsedTimeDsp();
            isPaused = true;
            try
            {
                if (stem.isMidi)
                {
                    stem.midiPlayback.Stop();
                }
                else
                {
                    if (audioSubsystemType == AudioSubsystemType.Unity)
                    {
                        if (stem.audioSource != null) stem.audioSource.Pause();
                        foreach (var childSource in stem.childAudioSources)
                        {
                            if (childSource != null) childSource.Pause();
                        }
                    }
                    else
                    {
                        if (stem.handle != 0) Bass.ChannelPause(stem.handle);
                        foreach (var childHandle in stem.childHandles)
                        {
                            if (childHandle != 0) Bass.ChannelPause(childHandle);
                        }
                    }
                }
                stem.isPlaying = false;
            }
            catch (Exception ex)
            {
                if (GameManager.Instance.enableLogging) Debug.LogError("PauseStem failed for '" + stemName + "': " + ex.Message);
            }
        }
    }

    public void PlayAllStems()
    {
        bool wasPaused = isPaused;
        double resumeSeconds = isPaused ? Math.Max(0.0, pausedElapsedDsp) : -1.0;
        if (audioSubsystemType == AudioSubsystemType.Unity)
        {
            PlayUnityStemSource(unitySongSource, resumeSeconds);
        }
        isPaused = false;
        if (wasPaused) dspSongStart = AudioSettings.dspTime - pausedElapsedDsp;
        foreach (var pair in stemChannels)
        {
            if (!IsLoadedStem(pair.Value)) continue;
            try
            {
                if (pair.Value.isMidi)
                {
                    if (resumeSeconds >= 0.0)
                    {
                        pair.Value.midiPlayback.MoveToTime(new MetricTimeSpan(TimeSpan.FromSeconds(resumeSeconds)));
                    }
                    pair.Value.midiPlayback.Start();
                }
                else
                {
                    if (audioSubsystemType == AudioSubsystemType.Unity)
                    {
                        PlayUnityStemSource(pair.Value.audioSource, resumeSeconds);
                        foreach (var childSource in pair.Value.childAudioSources) PlayUnityStemSource(childSource, resumeSeconds);
                    }
                    else
                    {
                        ResumeStemChannel(pair.Value.handle, resumeSeconds);
                        foreach (var childHandle in pair.Value.childHandles)
                        {
                            if (childHandle != 0) ResumeStemChannel(childHandle, resumeSeconds);
                        }
                    }
                }
                pair.Value.isPlaying = true;
            }
            catch (Exception ex)
            {
                if (GameManager.Instance.enableLogging) Debug.LogError("PlayAllStems failed for '" + pair.Key + "': " + ex.Message);
            }
        }
    }

    public void PauseAllStems()
    {
        pausedElapsedDsp = GetElapsedTimeDsp();
        isPaused = true;
        if (audioSubsystemType == AudioSubsystemType.Unity && unitySongSource != null)
        {
            previousTime = unitySongSource.time;
            unitySongSource.Pause();
        }

        foreach (var pair in stemChannels)
        {
            if (!IsLoadedStem(pair.Value)) continue;
            try
            {
                if (pair.Value.isMidi)
                {
                    pair.Value.midiPlayback.Stop();
                }
                else
                {
                    if (audioSubsystemType == AudioSubsystemType.Unity)
                    {
                        if (pair.Value.audioSource != null) pair.Value.audioSource.Pause();
                        foreach (var childSource in pair.Value.childAudioSources)
                        {
                            if (childSource != null) childSource.Pause();
                        }
                    }
                    else
                    {
                        if (pair.Value.handle != 0) Bass.ChannelPause(pair.Value.handle);
                        foreach (var childHandle in pair.Value.childHandles)
                        {
                            if (childHandle != 0) Bass.ChannelPause(childHandle);
                        }
                    }
                }
                pair.Value.isPlaying = false;
            }
            catch (Exception ex)
            {
                if (GameManager.Instance.enableLogging) Debug.LogError("PauseAllStems failed for '" + pair.Key + "': " + ex.Message);
            }
        }
    }

    public void StopAllStems(bool freeStems = true)
    {
        foreach (var pair in new List<KeyValuePair<string, AudioStem>>(stemChannels))
        {
            if (!IsLoadedStem(pair.Value)) continue;
            try
            {
                if (pair.Value.isMidi)
                {
                    pair.Value.midiPlayback.Stop();
                    if (freeStems)
                    {
                        pair.Value.midiPlayback.Dispose();
                    }
                }
                else
                {
                    if (audioSubsystemType == AudioSubsystemType.Unity)
                    {
                        if (pair.Value.audioSource != null)
                        {
                            SetUnityEcho(pair.Value.audioSource, false);
                            pair.Value.audioSource.Stop();
                            if (freeStems) Destroy(pair.Value.audioSource.gameObject);
                        }
                        foreach (var childSource in pair.Value.childAudioSources)
                        {
                            if (childSource == null) continue;
                            SetUnityEcho(childSource, false);
                            childSource.Stop();
                            if (freeStems) Destroy(childSource.gameObject);
                        }
                    }
                    else
                    {
                        ToggleReverb(false, pair.Value.handle);
                        foreach (var childHandle in pair.Value.childHandles)
                        {
                            if (childHandle == 0) continue;
                            ToggleReverb(false, childHandle);
                            Bass.ChannelStop(childHandle);
                            if (freeStems) Bass.StreamFree(childHandle);
                        }
                        if (pair.Value.handle != 0) Bass.ChannelStop(pair.Value.handle);
                        if (freeStems && pair.Value.handle != 0) Bass.StreamFree(pair.Value.handle);
                    }
                }
            }
            catch (Exception ex)
            {
                if (GameManager.Instance.enableLogging) Debug.LogWarning("StopAllStems failed for '" + pair.Key + "': " + ex.Message);
            }
            finally
            {
                pair.Value.isPlaying = false;
                if (freeStems)
                {
                    pair.Value.childHandles.Clear();
                    pair.Value.childAudioSources.Clear();
                    pair.Value.handle = 0;
                    pair.Value.audioSource = null;
                    pair.Value.midiPlayback = null;
                    stemChannels.Remove(pair.Key);
                }
            }
        }
        if (freeStems)
        {
            midiPlayback = null;
            currentMidiFile = null;
            if (midiOutput != null)
            {
                try { midiOutput.Dispose(); } catch { }
                midiOutput = null;
            }
        }
    }

    public void StopStem(string stemName, bool freeStem = true)
    {
        if (stemChannels.TryGetValue(stemName, out var stem) && IsLoadedStem(stem))
        {
            Playback stoppedMidiPlayback = stem.midiPlayback;
            try
            {
                if (stem.isMidi)
                {
                    stem.midiPlayback.Stop();
                    if (freeStem)
                    {
                        stem.midiPlayback.Dispose();
                    }
                }
                else
                {
                    if (audioSubsystemType == AudioSubsystemType.Unity)
                    {
                        if (stem.audioSource != null)
                        {
                            SetUnityEcho(stem.audioSource, false);
                            stem.audioSource.Stop();
                            if (freeStem) Destroy(stem.audioSource.gameObject);
                        }
                        foreach (var childSource in stem.childAudioSources)
                        {
                            if (childSource == null) continue;
                            SetUnityEcho(childSource, false);
                            childSource.Stop();
                            if (freeStem) Destroy(childSource.gameObject);
                        }
                    }
                    else
                    {
                        ToggleReverb(false, stem.handle);
                        if (stem.handle != 0) Bass.ChannelStop(stem.handle);
                        foreach (var childHandle in stem.childHandles)
                        {
                            if (childHandle == 0) continue;
                            ToggleReverb(false, childHandle);
                            Bass.ChannelStop(childHandle);
                            if (freeStem) Bass.StreamFree(childHandle);
                        }
                        if (freeStem && stem.handle != 0) Bass.StreamFree(stem.handle);
                    }
                }
            }
            catch (Exception ex)
            {
                if (GameManager.Instance.enableLogging) Debug.LogWarning("StopStem failed for '" + stemName + "': " + ex.Message);
            }
            finally
            {
                stem.isPlaying = false;
                stem.childHandles.Clear();
                stem.childAudioSources.Clear();
                stem.handle = 0;
                stem.audioSource = null;
                stem.midiPlayback = null;
                stemChannels.Remove(stemName);
                if (ReferenceEquals(midiPlayback, stoppedMidiPlayback)) midiPlayback = null;
            }
        }
        if (freeStem && midiOutput != null && !stemChannels.Values.Any(stem => stem != null && stem.isMidi))
        {
            try { midiOutput.Dispose(); } catch { }
            midiOutput = null;
            currentMidiFile = null;
        }
    }

    public void SetStemVolume(string stemName, float volume)
    {
        if (stemChannels.TryGetValue(stemName, out var stem) && IsLoadedStem(stem))
        {
            var clamped = Mathf.Clamp01(volume);
            stem.volume = clamped;
            if (stem.isMidi) return;
            if (audioSubsystemType == AudioSubsystemType.Unity)
            {
                if (stem.audioSource != null) stem.audioSource.volume = clamped;
                foreach (var childSource in stem.childAudioSources)
                {
                    if (childSource != null) childSource.volume = clamped;
                }
                return;
            }
            try { Bass.ChannelSetAttribute(stem.handle, ChannelAttribute.Volume, clamped); } catch { }
            foreach (var childHandle in stem.childHandles)
            {
                if (childHandle != 0)
                {
                    try { Bass.ChannelSetAttribute(childHandle, ChannelAttribute.Volume, clamped); } catch { }
                }
            }
        }
    }

    public void SetAllStemVolume(float volume)
    {
        var clamped = Mathf.Clamp01(volume);
        foreach (var pair in stemChannels)
        {
            if (!IsLoadedStem(pair.Value)) continue;
            pair.Value.volume = clamped;
            if (pair.Value.isMidi) continue;
            if (audioSubsystemType == AudioSubsystemType.Unity)
            {
                if (pair.Value.audioSource != null) pair.Value.audioSource.volume = clamped;
                foreach (var childSource in pair.Value.childAudioSources)
                {
                    if (childSource != null) childSource.volume = clamped;
                }
                continue;
            }
            try { Bass.ChannelSetAttribute(pair.Value.handle, ChannelAttribute.Volume, clamped); } catch { }
            foreach (var childHandle in pair.Value.childHandles)
            {
                if (childHandle != 0)
                {
                    try { Bass.ChannelSetAttribute(childHandle, ChannelAttribute.Volume, clamped); } catch { }
                }
            }
        }
    }

    public void ToggleStemReverb(string stemName, bool on)
    {
        if (stemChannels.TryGetValue(stemName, out var stem))
        {
            if (stem.isMidi)
            {
                stem.reverbEnabled = false;
                return;
            }
            if (audioSubsystemType == AudioSubsystemType.Unity)
            {
                SetUnityEcho(stem.audioSource, on);
                foreach (var childSource in stem.childAudioSources) SetUnityEcho(childSource, on);
                stem.reverbEnabled = on;
                return;
            }
            ToggleReverb(on, stem.handle);
            foreach (var childHandle in stem.childHandles)
            {
                if (childHandle != 0)
                {
                    ToggleReverb(on, childHandle);
                }
            }
            stem.reverbEnabled = on;
        }
    }

    public int GetStemHandle(string stemName)
    {
        return stemChannels.TryGetValue(stemName, out var stem) ? stem.handle : 0;
    }
    #endregion

    // starpower reverb (per handle, so stems can be affected independently from the main song stream)
    public void ToggleReverb(bool on, int handleToAffect)
    {
        if (bassInitialized && handleToAffect != 0)
        {
            if (on)
            {
                try
                {
                    if (stemReverbFxByHandle.TryGetValue(handleToAffect, out var existingFx) && existingFx != 0)
                    {
                        return;
                    }

                    int fxHandle = Bass.ChannelSetFX(handleToAffect, EffectType.Echo, 0);
                    if (fxHandle == 0)
                    {
                        var lastErr = Bass.LastError;
                        if (GameManager.Instance.enableLogging) Debug.LogError($"ChannelSetFX failed: {lastErr} ({(int)lastErr}). This usually means the effect type/format isn't supported for that channel.");
                        try
                        {
                            ChannelInfo info;
                            Bass.ChannelGetInfo(handleToAffect, out info);
                            if (GameManager.Instance.enableLogging) Debug.Log($"Channel info - Freq: {info.Frequency}, Chans: {info.Channels}, Flags: {info.Flags}, Resolution: {info.Resolution}");
                        }
                        catch (Exception ex)
                        {
                            if (GameManager.Instance.enableLogging) Debug.LogWarning("Failed to retrieve channel info: " + ex.Message);
                        }
                        EnableReverbDspFallback(handleToAffect);
                    }
                    else
                    {
                        stemReverbFxByHandle[handleToAffect] = fxHandle;
                        if (GameManager.Instance.enableLogging) Debug.Log(fxHandle + " Added reverb/echo to handle " + handleToAffect + ". LastError: " + Bass.LastError);
                    }
                }
                catch (Exception ex)
                {
                    if (GameManager.Instance.enableLogging) Debug.LogError("Exception adding reverb FX: " + ex.Message);
                }
            }
            else
            {
                try
                {
                    if (stemReverbFxByHandle.TryGetValue(handleToAffect, out var fxHandle) && fxHandle != 0)
                    {
                        Bass.ChannelRemoveFX(handleToAffect, fxHandle);
                        stemReverbFxByHandle.Remove(handleToAffect);
                    }
                    if (stemReverbDspFallbackByHandle.TryGetValue(handleToAffect, out var isFallback) && isFallback)
                    {
                        DisableReverbDspFallback(handleToAffect);
                    }
                }
                catch (Exception ex)
                {
                    if (GameManager.Instance.enableLogging) Debug.LogWarning("Failed to remove reverb FX: " + ex.Message);
                }
            }
        }
    }
    // DSP fallback for starpower reverb if BASS ChannelSetFX doesn't work (enables)
    private void EnableReverbDspFallback(int handleToAffect)
    {
        try
        {
            ChannelInfo info;
            if (!Bass.ChannelGetInfo(handleToAffect, out info))
            {
                if (GameManager.Instance.enableLogging) Debug.LogWarning("EnableReverbDspFallback: Failed to get channel info.");
                return;
            }

            int dspChannels = Math.Max(1, info.Channels);
            int freq = Math.Max(4000, info.Frequency);
            int delayLen = Math.Max(64, (int)(freq * reverbFallbackDelaySeconds));

            var delayBuffers = new float[dspChannels][];
            for (int c = 0; c < dspChannels; c++)
            {
                delayBuffers[c] = new float[delayLen];
            }

            var channelOffset = new int[dspChannels];
            if (dspChannels >= 2)
            {
                int stereoOffset = Math.Max(1, (int)(freq * 0.006f));
                channelOffset[0] = 0;
                channelOffset[1] = stereoOffset;
                for (int c = 2; c < dspChannels; c++) channelOffset[c] = stereoOffset * (c % 2 == 0 ? -1 : 1);
            }
            else
            {
                channelOffset[0] = 0;
            }

            var dspProc = new ManagedBass.DSPProcedure((h, ch, buffer, length, user) =>
            {
                try
                {
                    bool floatDsp = Bass.FloatingPointDSP;
                    if (floatDsp)
                    {
                        int floats = length / 4;
                        if (floats <= 0) return;
                        var tmpFloat = new float[floats];
                        Marshal.Copy(buffer, tmpFloat, 0, floats);

                        int frames = floats / Math.Max(1, dspChannels);
                        for (int f = 0; f < frames; f++)
                        {
                            int idx = f * dspChannels;
                            for (int c = 0; c < dspChannels; c++)
                            {
                                int s = idx + c;
                                float inC = tmpFloat[s];
                                float delayed = 0f;
                                int readPos = (reverbFramePos + channelOffset[c]) % delayLen;
                                if (readPos < 0) readPos += delayLen;
                                if (delayBuffers[c].Length > 0)
                                {
                                    delayed = delayBuffers[c][readPos];
                                }
                                float wetAdd = delayed * reverbFallbackMix * reverbWetGain;
                                float outSample = inC + wetAdd;
                                outSample = Mathf.Clamp(outSample, -1f, 1f);
                                tmpFloat[s] = outSample;
                                delayBuffers[c][reverbFramePos] = inC + delayed * reverbFallbackFeedback;
                            }
                            reverbFramePos++;
                            if (reverbFramePos >= delayLen) reverbFramePos = 0;
                        }
                        Marshal.Copy(tmpFloat, 0, buffer, floats);
                    }
                    else
                    {
                        int shorts = length / 2;
                        if (shorts <= 0) return;
                        var tmpShort = new short[shorts];
                        Marshal.Copy(buffer, tmpShort, 0, shorts);

                        int frames = shorts / Math.Max(1, dspChannels);
                        for (int f = 0; f < frames; f++)
                        {
                            int idx = f * dspChannels;
                            for (int c = 0; c < dspChannels; c++)
                            {
                                int s = idx + c;
                                float inC = tmpShort[s] / 32768f;
                                float delayed = 0f;
                                int readPos = (reverbFramePos + channelOffset[c]) % delayLen;
                                if (readPos < 0) readPos += delayLen;
                                if (delayBuffers[c].Length > 0)
                                {
                                    delayed = delayBuffers[c][readPos];
                                }
                                float wetAdd = delayed * reverbFallbackMix * reverbWetGain;
                                float outSample = inC + wetAdd;
                                outSample = Mathf.Clamp(outSample, -1f, 1f);
                                int v = (int)Mathf.Clamp(outSample * 32767f, short.MinValue, short.MaxValue);
                                tmpShort[s] = (short)v;
                                delayBuffers[c][reverbFramePos] = inC + delayed * reverbFallbackFeedback;
                            }
                            reverbFramePos++;
                            if (reverbFramePos >= delayLen) reverbFramePos = 0;
                        }
                        Marshal.Copy(tmpShort, 0, buffer, shorts);
                    }
                }
                catch { }
            });

            int dspHandle = Bass.ChannelSetDSP(handleToAffect, dspProc, IntPtr.Zero, 0);
            if (dspHandle == 0)
            {
                if (GameManager.Instance.enableLogging) Debug.LogError("EnableReverbDspFallback: ChannelSetDSP failed: " + Bass.LastError);
                stemReverbDspFallbackByHandle[handleToAffect] = false;
            }
            else
            {
                stemReverbDspFallbackByHandle[handleToAffect] = true;
                stemReverbDspByHandle[handleToAffect] = dspHandle;
                if (GameManager.Instance.enableLogging) Debug.Log($"Enabled DSP reverb fallback (handle={dspHandle}) delaySamples={delayLen} channels={dspChannels}");
            }
        }
        catch (Exception ex)
        {
            if (GameManager.Instance.enableLogging) Debug.LogError("EnableReverbDspFallback exception: " + ex.Message);
        }
    }
    // DSP fallback for starpower reverb if BASS ChannelSetFX doesn't work (disables)
    private void DisableReverbDspFallback(int handleToAffect)
    {
        try
        {
            if (stemReverbDspByHandle.TryGetValue(handleToAffect, out var dspHandle) && dspHandle != 0)
            {
                Bass.ChannelRemoveDSP(handleToAffect, dspHandle);
                stemReverbDspByHandle.Remove(handleToAffect);
            }
        }
        catch (Exception ex)
        {
            if (GameManager.Instance.enableLogging) Debug.LogWarning("DisableReverbDspFallback exception: " + ex.Message);
        }
        stemReverbDspFallbackByHandle[handleToAffect] = false;
    }

    // Simple mono delay-based reverb/echo DSP callback (applies same effect to all channels) (logic)
    private void ReverbDsp(int handle, int channel, IntPtr buffer, int length, IntPtr user)
    {
        try
        {
            bool floatDsp = Bass.FloatingPointDSP;
            if (floatDsp)
            {
                int floats = length / 4;
                    if (floats <= 0) return;
                    if (reverbTmpFloat == null || reverbTmpFloat.Length < floats) reverbTmpFloat = new float[floats];
                    Marshal.Copy(buffer, reverbTmpFloat, 0, floats);

                    int frames = floats / Math.Max(1, reverbDspChannels);
                    for (int f = 0; f < frames; f++)
                    {
                        int idx = f * reverbDspChannels;
                        // process each channel separately, keep dry + add wet
                        for (int c = 0; c < reverbDspChannels; c++)
                        {
                            int s = idx + c;
                            float inC = reverbTmpFloat[s];
                            float delayed = 0f;
                            if (reverbDelayBuffers != null && reverbDelayBuffers.Length > c)
                            {
                                int readPos = reverbFramePos + (reverbChannelOffset != null ? reverbChannelOffset[c] : 0);
                                // wrap
                                readPos %= reverbDelayLen;
                                if (readPos < 0) readPos += reverbDelayLen;
                                delayed = reverbDelayBuffers[c][readPos];
                            }
                            // wet is delayed signal amplified
                            float wetAdd = delayed * reverbFallbackMix * reverbWetGain;
                            float outSample = inC + wetAdd;
                            // clamp
                            outSample = Mathf.Clamp(outSample, -1f, 1f);
                            reverbTmpFloat[s] = outSample;
                            // update delay buffer (write current input + feedback)
                            if (reverbDelayBuffers != null && reverbDelayBuffers.Length > c)
                            {
                                reverbDelayBuffers[c][reverbFramePos] = inC + delayed * reverbFallbackFeedback;
                            }
                        }
                        reverbFramePos++;
                        if (reverbFramePos >= reverbDelayLen) reverbFramePos = 0;
                    }
                    Marshal.Copy(reverbTmpFloat, 0, buffer, floats);
            }
            else
            {
                int shorts = length / 2;
                if (shorts <= 0) return;
                if (reverbTmpShort == null || reverbTmpShort.Length < shorts) reverbTmpShort = new short[shorts];
                Marshal.Copy(buffer, reverbTmpShort, 0, shorts);

                int frames = shorts / Math.Max(1, reverbDspChannels);
                for (int f = 0; f < frames; f++)
                {
                    int idx = f * reverbDspChannels;
                    for (int c = 0; c < reverbDspChannels; c++)
                    {
                        int s = idx + c;
                        float inC = reverbTmpShort[s] / 32768f;
                        float delayed = 0f;
                        if (reverbDelayBuffers != null && reverbDelayBuffers.Length > c)
                        {
                            int readPos = reverbFramePos + (reverbChannelOffset != null ? reverbChannelOffset[c] : 0);
                            readPos %= reverbDelayLen;
                            if (readPos < 0) readPos += reverbDelayLen;
                            delayed = reverbDelayBuffers[c][readPos];
                        }
                        float wetAdd = delayed * reverbFallbackMix * reverbWetGain;
                        float outSample = inC + wetAdd;
                        outSample = Mathf.Clamp(outSample, -1f, 1f);
                        int v = (int)Mathf.Clamp(outSample * 32767f, short.MinValue, short.MaxValue);
                        reverbTmpShort[s] = (short)v;
                        if (reverbDelayBuffers != null && reverbDelayBuffers.Length > c)
                        {
                            reverbDelayBuffers[c][reverbFramePos] = inC + delayed * reverbFallbackFeedback;
                        }
                    }
                    reverbFramePos++;
                    if (reverbFramePos >= reverbDelayLen) reverbFramePos = 0;
                }
                Marshal.Copy(reverbTmpShort, 0, buffer, shorts);
            }
        }
        catch
        {
            // Must not throw from DSP
        }
    }
    
}