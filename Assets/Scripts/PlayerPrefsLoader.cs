using System.Collections.Generic;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.Threading.Tasks;
using System;
using System.IO;
using Rewired.Integration.UnityUI;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

public class PlayerPrefsLoader : MonoBehaviour
{
    private const int StemPreviewDurationSeconds = 30;
    private const int CustomSongCacheVersion = 2;
    private static readonly string[] PreviewStemNames = { "song", "guitar", "rhythm", "bass", "keys", "drums", "vocals" };
    private static readonly string[] PreviewAudioExtensions = { ".wav", ".ogg", ".mp3", ".opus", ".aiff", ".aif", ".egg" };

    [Serializable]
    private class CustomSongCache
    {
        public int version;
        public List<string> folderPaths;
        public List<GameManager.SongEntryInfo> entries;
        public List<CachedPreviewFile> previewFiles;
    }

    [Serializable]
    private class CachedPreviewFile
    {
        public string songPath;
        public string filePath;
    }

    private class PreviewAudioResult
    {
        public AudioClip clip;
        public string persistentFilePath;
    }

    private CustomSongCache activeCustomSongCache;
    private string activeCustomSongCachePath;

    public bool autoLoad = false;
    public GameObject blankImage;
    public GameObject indefiniteLoadingScreen;

    async void Awake()
    {
        await Task.Delay(1000); // wait for 1 second to ensure all other initializations are done
        if (indefiniteLoadingScreen != null)
        {
            indefiniteLoadingScreen.SetActive(true);
        }
        if (await LoadAllSFX())
        {
            NormalLoadLifecycle();
        }
    }

    public void NormalLoadLifecycle()
    {
        StartCoroutine(LoadLifecycle());
    }

    IEnumerator LoadLifecycle()
    {
        yield return SceneManager.LoadSceneAsync("MainMenu", LoadSceneMode.Additive);

        RewiredStandaloneInputModule inputModule = FindFirstObjectByType<RewiredStandaloneInputModule>();
        inputModule.allowMouseInput = false;

        yield return LoadGame();
        yield return null;
    }

    void OnEnable()
    {
        InitLoadingScreen();
    }

    public void InitLoadingScreen()
    {
        if (!GameManager.Instance.initialized)
        {
            GameObject loadscreen = Instantiate(GameManager.Instance.unDestructibleLoadingPhraseScreen);
            DontDestroyOnLoad(loadscreen);
            GameManager.Instance.unDestructibleLoadingPhraseScreen = loadscreen;
            GameManager.Instance.DisableLoadSongVisual(GameManager.Instance.unDestructibleLoadingPhraseScreen);
            string documentsPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            GameManager.Instance.savePath = documentsPath + Path.DirectorySeparatorChar + "CloBeats" + Path.DirectorySeparatorChar + "save";
            if (!Directory.Exists(GameManager.Instance.savePath))
            {
                Directory.CreateDirectory(GameManager.Instance.savePath);
            }
        }
    }

    public async Task<bool> LoadAllSFX()
    {
        if (SFXPlayer.Instance != null)
        {
            if (SFXPlayer.Instance.loadedAudioClips.Count == 0)
            {
                string[] audioclips = Directory.GetFiles(Path.Combine(Application.streamingAssetsPath, "SFXPacks", GameManager.Instance.GetSFXPackName()));
                if (audioclips.Length > 0)
                {
                    foreach (string clip in audioclips)
                    {
                        if (clip.EndsWith("meta")) continue;
                        AudioClip clip1 = await MusicPlayer.Instance.LoadUnityAudioFile(clip);
                        SFXPlayer.Instance.LoadActualClip(clip1);
                        await Task.Yield();
                    }
                    return true;
                }
                else
                {
                    if (GameManager.Instance.enableLogging) Debug.LogWarning("No sound effects found in current pack.");
                    NotificationHandler.Instance?.ShowDefaultNotifWithTimeout($"[SFXPlayer.LoadAllSFX] No sound effects found in {GameManager.Instance.sfxPackName}.", 5f);
                    return false;
                }
            }
            else
            {
                if (GameManager.Instance.enableLogging) Debug.LogWarning("All sound effects are already loaded.");
                return false;
            }
        }
        else
        {
            if (GameManager.Instance.enableLogging) Debug.LogError("SFXPlayer instance is null.");
            NotificationHandler.Instance?.ShowDefaultNotifWithTimeout($"[SFXPlayer.LoadAllSFX] SFXPlayer instance is null.", 5f);
            return false;
        }
    }

    public async Task<bool> LoadGame(bool loadMainMenu = true)
    {
        if (indefiniteLoadingScreen != null)
        {
            indefiniteLoadingScreen.SetActive(true);
        }
        if (await LoadWholeGame(loadMainMenu))
        {
            return true;
        }
        else
        {
            return false;
        }
    }

    public async Task<bool> LoadWholeGame(bool loadMainMenu = true)
    {
        if (GameManager.Instance.enableLogging) Debug.Log("Loading game...");
        if (await LoadPart1())
        {
            GameManager.Instance.initialized = true;
        } // loads local songs
        LoadPart2(); // loads shaders
        if (indefiniteLoadingScreen != null)
        {
            indefiniteLoadingScreen.SetActive(false);
        }
        if (loadMainMenu)
        {
            LoadingManager loader = FindFirstObjectByType<LoadingManager>();
            if (loader != null)
            {
                MenuManager manager = FindAnyObjectByType<MenuManager>();
                manager.ShowMenu("null");
                loader.LoadScene("HS_Screen", LoadSceneMode.Additive);
                await Task.Delay(6000);
                SceneManager.UnloadSceneAsync("HS_Screen");
                manager.ShowMenu("start");
                return true;
            }
            else
            {
                if (GameManager.Instance.enableLogging) Debug.LogError("LoadingManager not found in scene!");
                return false;
            }
        }
        else
        {
            return true;
        }
    }

    public async Task<bool> LoadPart1()
    {
        if (!GameManager.Instance.initialized)
        {
            try
            {
                if (GameManager.Instance.enableLogging) Debug.Log("Loading custom songs");
                string documentsPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                string songFoldersPath = documentsPath + Path.DirectorySeparatorChar + "CloBeats" + Path.DirectorySeparatorChar + "songs" + Path.DirectorySeparatorChar + "local";
                if (!Directory.Exists(songFoldersPath))
                {
                    Directory.CreateDirectory(songFoldersPath);
                }
                string[] directories = Directory.GetDirectories(songFoldersPath)
                    .OrderBy(directory => directory, StringComparer.OrdinalIgnoreCase)
                    .ToArray();
                string cacheFilePath = GetCustomSongCachePath();
                CustomSongCache cache = LoadCustomSongCache(cacheFilePath, directories);
                bool useCache = cache != null;

                GameManager.Instance.cachedEntries.Clear();
                GameManager.Instance.songFolders.Clear();
                if (!useCache)
                {
                    cache = new CustomSongCache
                    {
                        version = CustomSongCacheVersion,
                        folderPaths = directories.ToList(),
                        entries = new List<GameManager.SongEntryInfo>(),
                        previewFiles = new List<CachedPreviewFile>()
                    };
                }
                activeCustomSongCache = cache;
                activeCustomSongCachePath = cacheFilePath;

                Dictionary<string, GameManager.SongEntryInfo> entriesByFolder =
                    new Dictionary<string, GameManager.SongEntryInfo>(StringComparer.OrdinalIgnoreCase);
                if (useCache)
                {
                    foreach (GameManager.SongEntryInfo entry in cache.entries)
                    {
                        entriesByFolder.Add(entry.songPath, entry);
                    }
                }

                int ind = 0;
                foreach (string dir in directories)
                {
                    int hash = Mathf.Abs(dir.GetHashCode());
                    if (useCache)
                    {
                        if (entriesByFolder.TryGetValue(dir, out GameManager.SongEntryInfo entry))
                        {
                            entry.cachedSongID = hash;
                            entry.songNumber = ind;
                            GameManager.Instance.cachedEntries.Add(entry);
                        }
                    }
                    else
                    {
                        GameManager.Instance.CacheSingleSong(dir, hash, ind);
                    }

                    string previewPath = GameManager.Instance.FindQueryAudioInPath(dir, "preview");
                    bool isPlayable = !string.IsNullOrEmpty(previewPath)
                        || HasAvailablePreviewStems(Directory.GetFiles(dir));
                    GameManager.Instance.songFolders.Add(new GameManager.SongFolderEntry { isPlayable = isPlayable, path = dir });
                    GameManager.SongEntryInfo songEntry = GameManager.Instance.GetCachedSongEntry(hash);
                    int previewStartTime = songEntry != null ? songEntry.songPreviewStartTime : 0;
                    string persistentPreviewPath = GetPersistentPreviewPath(dir, cache);
                    StartCoroutine(CachePreviewAudio(dir, previewPath, hash, previewStartTime, persistentPreviewPath));
                    if (GameManager.Instance.enableLogging) Debug.Log($"Cached {ind} song dir \"" + dir + "\" with absolute hash code " + hash);
                    ind++;
                    await Task.Yield();
                }

                SaveCustomSongCache(cache);

                NotificationHandler.Instance.ShowDefaultNotifWithTimeout(
                    $"Loaded {ind} custom songs{(useCache ? " from cache" : string.Empty)}.", 5f);
                return true;
            }
            catch (Exception ex)
            {
                if (GameManager.Instance.enableLogging) Debug.LogError("Song listing failed: " + ex);
                return false;
            }
        }
        else
        {
            return false;
        }
    }

    private string GetCustomSongCachePath()
    {
        if (string.IsNullOrEmpty(GameManager.Instance.savePath))
        {
            string documentsPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            GameManager.Instance.savePath = Path.Combine(documentsPath, "CloBeats", "save");
        }

        Directory.CreateDirectory(GameManager.Instance.savePath);
        return Path.Combine(GameManager.Instance.savePath, "custom_songs_cache.json");
    }

    private CustomSongCache LoadCustomSongCache(string cacheFilePath, string[] directories)
    {
        if (!File.Exists(cacheFilePath))
        {
            return null;
        }

        try
        {
            CustomSongCache cache = JsonUtility.FromJson<CustomSongCache>(File.ReadAllText(cacheFilePath));
            if (cache == null || cache.version != CustomSongCacheVersion
                || cache.folderPaths == null || cache.entries == null || cache.previewFiles == null)
            {
                if (GameManager.Instance.enableLogging) Debug.LogWarning("Custom song cache is invalid; rebuilding it.");
                return null;
            }

            HashSet<string> cachedFolders = new HashSet<string>(cache.folderPaths, StringComparer.OrdinalIgnoreCase);
            HashSet<string> cachedEntryFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool entriesMatch = cache.entries.All(entry =>
                entry != null
                && cachedFolders.Contains(entry.songPath)
                && cachedEntryFolders.Add(entry.songPath));
            bool previewFilesMatch = cache.previewFiles.All(preview =>
                preview != null
                && cachedFolders.Contains(preview.songPath)
                && !string.IsNullOrEmpty(preview.filePath));
            string[] foldersWithSongIni = directories
                .Where(directory => File.Exists(Path.Combine(directory, "song.ini")))
                .ToArray();
            bool foldersMatch = cachedFolders.Count == directories.Length
                && directories.All(cachedFolders.Contains)
                && entriesMatch
                && cachedEntryFolders.Count == foldersWithSongIni.Length
                && foldersWithSongIni.All(cachedEntryFolders.Contains)
                && previewFilesMatch;
            if (!foldersMatch)
            {
                if (GameManager.Instance.enableLogging) Debug.Log("Custom song folders changed; rebuilding the cache.");
                return null;
            }

            if (GameManager.Instance.enableLogging) Debug.Log("Loaded custom song metadata cache.");
            return cache;
        }
        catch (Exception ex)
        {
            if (GameManager.Instance.enableLogging) Debug.LogWarning($"Could not read custom song cache; rebuilding it: {ex.Message}");
            return null;
        }
    }

    private void SaveCustomSongCache(CustomSongCache cache)
    {
        try
        {
            cache.version = CustomSongCacheVersion;
            cache.entries = GameManager.Instance.cachedEntries.ToList();
            File.WriteAllText(activeCustomSongCachePath, JsonUtility.ToJson(cache, true));
            if (GameManager.Instance.enableLogging) Debug.Log($"Saved custom song cache with {cache.entries.Count} entries and {cache.previewFiles.Count} persistent previews.");
        }
        catch (Exception ex)
        {
            if (GameManager.Instance.enableLogging) Debug.LogWarning($"Could not save custom song cache: {ex.Message}");
        }
    }

    public static bool HasAvailablePreviewStems(string[] songFiles)
    {
        return FindAvailablePreviewStemFiles(songFiles).Count > 0;
    }

    private string GetPersistentPreviewPath(string songPath, CustomSongCache cache)
    {
        CachedPreviewFile cachedFile = cache.previewFiles.FirstOrDefault(preview =>
            preview != null
            && string.Equals(preview.songPath, songPath, StringComparison.OrdinalIgnoreCase));

        string normalizedSongPath = Path.GetFullPath(songPath);
        byte[] pathHash;
        using (SHA256 sha256 = SHA256.Create())
        {
            pathHash = sha256.ComputeHash(Encoding.UTF8.GetBytes(normalizedSongPath.ToLowerInvariant()));
        }

        string fileName = BitConverter.ToString(pathHash).Replace("-", string.Empty).ToLowerInvariant() + ".wav";
        string previewDirectory = Path.Combine(GameManager.Instance.savePath, "custom_song_previews");
        Directory.CreateDirectory(previewDirectory);
        string generatedPath = Path.Combine(previewDirectory, fileName);
        if (cachedFile != null
            && !string.IsNullOrEmpty(cachedFile.filePath))
        {
            try
            {
                if (string.Equals(Path.GetFullPath(cachedFile.filePath), generatedPath, StringComparison.OrdinalIgnoreCase))
                {
                    return cachedFile.filePath;
                }
            }
            catch (Exception ex)
            {
                if (GameManager.Instance.enableLogging) Debug.LogWarning($"Ignoring invalid cached preview path for '{songPath}': {ex.Message}");
            }
        }

        return generatedPath;
    }

    private IEnumerator CachePreviewAudio(string songPath, string previewPath, int songID, int previewStartTime, string persistentPreviewPath)
    {
        Task<PreviewAudioResult> loadTask = LoadPreviewAudioAsync(songPath, previewPath, previewStartTime, persistentPreviewPath);
        while (!loadTask.IsCompleted)
        {
            yield return null;
        }

        if (loadTask.IsFaulted)
        {
            if (GameManager.Instance.enableLogging) Debug.LogError($"Failed to load preview audio for '{songPath}': {loadTask.Exception}");
            yield break;
        }

        PreviewAudioResult result = loadTask.Result;
        if (result == null || result.clip == null)
        {
            if (GameManager.Instance.enableLogging) Debug.LogWarning($"No preview audio or supported stems found for '{songPath}'.");
            yield break;
        }

        if (!GameManager.Instance.cachedAudioClips.ContainsKey(songID))
        {
            GameManager.Instance.cachedAudioClips.Add(songID, result.clip);
        }

        if (!string.IsNullOrEmpty(result.persistentFilePath))
        {
            CachePersistentPreviewPath(songPath, result.persistentFilePath);
        }
    }

    private void CachePersistentPreviewPath(string songPath, string filePath)
    {
        CachedPreviewFile cachedFile = activeCustomSongCache.previewFiles.FirstOrDefault(preview =>
            string.Equals(preview.songPath, songPath, StringComparison.OrdinalIgnoreCase));
        if (cachedFile == null)
        {
            cachedFile = new CachedPreviewFile { songPath = songPath };
            activeCustomSongCache.previewFiles.Add(cachedFile);
        }

        if (string.Equals(cachedFile.filePath, filePath, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        cachedFile.filePath = filePath;
        SaveCustomSongCache(activeCustomSongCache);
    }

    private async Task<PreviewAudioResult> LoadPreviewAudioAsync(
        string songPath,
        string previewPath,
        int previewStartTime,
        string persistentPreviewPath)
    {
        if (MusicPlayer.Instance == null)
        {
            if (GameManager.Instance.enableLogging) Debug.LogError("Cannot load preview audio because MusicPlayer was not found.");
            return null;
        }

        if (!string.IsNullOrEmpty(previewPath))
        {
            AudioClip previewClip = await MusicPlayer.Instance.LoadUnityAudioFile(previewPath);
            if (previewClip != null)
            {
                return new PreviewAudioResult { clip = previewClip };
            }
        }

        if (File.Exists(persistentPreviewPath))
        {
            AudioClip cachedPreview = await MusicPlayer.Instance.LoadUnityAudioFile(persistentPreviewPath);
            if (cachedPreview != null)
            {
                return new PreviewAudioResult
                {
                    clip = cachedPreview,
                    persistentFilePath = persistentPreviewPath
                };
            }
        }

        List<string> stemPaths = FindAvailablePreviewStemFiles(Directory.GetFiles(songPath));
        if (stemPaths.Count == 0)
        {
            return null;
        }

        bool outputInitialized = false;
        float[] mixedSamples = null;
        int outputFrequency = 0;
        int mixedFrames = 0;
        int maxOutputFrames = 0;
        float peak = 0f;
        int startTimeMs = Mathf.Max(0, previewStartTime);

        foreach (string stemPath in stemPaths)
        {
            AudioClip stemClip = await MusicPlayer.Instance.LoadUnityAudioFile(stemPath);
            if (stemClip == null)
            {
                continue;
            }

            try
            {
                if (stemClip.frequency <= 0 || stemClip.channels <= 0)
                {
                    if (GameManager.Instance.enableLogging) Debug.LogWarning($"Skipping stem with invalid audio format: '{stemPath}'.");
                    continue;
                }

                int sourceStartFrame = Mathf.FloorToInt(startTimeMs * stemClip.frequency / 1000f);
                if (sourceStartFrame >= stemClip.samples)
                {
                    continue;
                }

                float[] sourceSamples = new float[stemClip.samples * stemClip.channels];
                if (!stemClip.GetData(sourceSamples, 0))
                {
                    if (GameManager.Instance.enableLogging) Debug.LogWarning($"Could not read stem audio data from '{stemPath}'.");
                    continue;
                }

                if (!outputInitialized)
                {
                    outputInitialized = true;
                    outputFrequency = stemClip.frequency;
                    maxOutputFrames = StemPreviewDurationSeconds * 1000 * outputFrequency; // convert to ms
                    mixedSamples = new float[maxOutputFrames * 2];
                }

                int sourceFramesRemaining = stemClip.samples - sourceStartFrame;
                int framesToMix = Mathf.Min(
                    maxOutputFrames,
                    Mathf.CeilToInt(sourceFramesRemaining * outputFrequency / (float)stemClip.frequency));
                mixedFrames = Mathf.Max(mixedFrames, framesToMix);

                for (int outputFrame = 0; outputFrame < framesToMix; outputFrame++)
                {
                    float sourcePosition = sourceStartFrame + outputFrame * stemClip.frequency / (float)outputFrequency;
                    int sourceFrame = Mathf.Min(Mathf.FloorToInt(sourcePosition), stemClip.samples - 1);
                    int nextSourceFrame = Mathf.Min(sourceFrame + 1, stemClip.samples - 1);
                    float interpolation = Mathf.Clamp01(sourcePosition - sourceFrame);

                    for (int channel = 0; channel < 2; channel++)
                    {
                        int sourceChannel = stemClip.channels == 1 ? 0 : channel;
                        int sampleIndex = sourceFrame * stemClip.channels + sourceChannel;
                        int nextSampleIndex = nextSourceFrame * stemClip.channels + sourceChannel;
                        float sample = Mathf.Lerp(sourceSamples[sampleIndex], sourceSamples[nextSampleIndex], interpolation);
                        int outputIndex = outputFrame * 2 + channel;
                        mixedSamples[outputIndex] += sample;
                        peak = Mathf.Max(peak, Mathf.Abs(mixedSamples[outputIndex]));
                    }
                }
            }
            finally
            {
                Destroy(stemClip);
            }

            await Task.Yield();
        }

        if (mixedFrames == 0)
        {
            return null;
        }

        float scale = peak > 1f ? 1f / peak : 1f;
        float[] previewSamples = new float[mixedFrames * 2];
        Array.Copy(mixedSamples, previewSamples, previewSamples.Length);
        if (scale < 1f)
        {
            for (int i = 0; i < previewSamples.Length; i++)
            {
                previewSamples[i] *= scale;
            }
        }

        AudioClip mixedPreview = AudioClip.Create(
            $"stem_preview_{Path.GetFileName(songPath)}",
            mixedFrames,
            2,
            outputFrequency,
            false);
        mixedPreview.SetData(previewSamples, 0);

        try
        {
            SaveAudioClipAsWav(mixedPreview, persistentPreviewPath);
            return new PreviewAudioResult
            {
                clip = mixedPreview,
                persistentFilePath = persistentPreviewPath
            };
        }
        catch (Exception ex)
        {
            if (GameManager.Instance.enableLogging) Debug.LogWarning($"Could not persist generated preview for '{songPath}': {ex.Message}");
            return new PreviewAudioResult { clip = mixedPreview };
        }
    }

    private static List<string> FindAvailablePreviewStemFiles(string[] songFiles)
    {
        List<string> stemPaths = new List<string>();
        foreach (string stemName in PreviewStemNames)
        {
            List<string> matches = songFiles
                .Where(file => PreviewAudioExtensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase)
                    && string.Equals(Path.GetFileNameWithoutExtension(file), stemName, StringComparison.OrdinalIgnoreCase))
                .OrderBy(file => file, StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (matches.Count == 0 && string.Equals(stemName, "drums", StringComparison.OrdinalIgnoreCase))
            {
                matches = songFiles
                    .Where(file => PreviewAudioExtensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase)
                        && Path.GetFileNameWithoutExtension(file).StartsWith("drums_", StringComparison.OrdinalIgnoreCase)
                        && Path.GetFileNameWithoutExtension(file).Length > "drums_".Length)
                    .OrderBy(file => file, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }

            stemPaths.AddRange(matches);
        }

        return stemPaths;
    }

    private static void SaveAudioClipAsWav(AudioClip clip, string filePath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(filePath));
        float[] samples = new float[clip.samples * clip.channels];
        if (!clip.GetData(samples, 0))
        {
            throw new InvalidOperationException($"Could not read generated preview clip '{clip.name}'.");
        }

        byte[] pcmData = new byte[samples.Length * sizeof(short)];
        for (int i = 0; i < samples.Length; i++)
        {
            float sample = Mathf.Clamp(samples[i], -1f, 1f);
            short pcmSample = (short)(sample < 0f ? sample * 32768f : sample * 32767f);
            pcmData[i * 2] = (byte)(pcmSample & 0xff);
            pcmData[i * 2 + 1] = (byte)((pcmSample >> 8) & 0xff);
        }

        int bytesPerSample = sizeof(short);
        using (FileStream stream = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.None))
        using (BinaryWriter writer = new BinaryWriter(stream))
        {
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + pcmData.Length);
            writer.Write(Encoding.ASCII.GetBytes("WAVE"));
            writer.Write(Encoding.ASCII.GetBytes("fmt "));
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)clip.channels);
            writer.Write(clip.frequency);
            writer.Write(clip.frequency * clip.channels * bytesPerSample);
            writer.Write((short)(clip.channels * bytesPerSample));
            writer.Write((short)(bytesPerSample * 8));
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(pcmData.Length);
            writer.Write(pcmData);
        }
    }

    public void LoadPart2()
    {
        if (GameManager.Instance.enableLogging) Debug.Log("Warming shaders");
        Shader.WarmupAllShaders();
    }
}
