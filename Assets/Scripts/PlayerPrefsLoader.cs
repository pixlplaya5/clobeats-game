using System.Collections.Generic;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.Threading.Tasks;
using System;
using System.IO;
using Rewired.Integration.UnityUI;
using System.Linq;

public class PlayerPrefsLoader : MonoBehaviour
{
    public bool autoLoad = false;
    public GameObject blankImage;
    public GameObject indefiniteLoadingScreen;

    async void Awake()
    {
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
        if (autoLoad)
        {
            if (indefiniteLoadingScreen != null)
            {
                indefiniteLoadingScreen.SetActive(true);
            }

            Debug.Log("Auto Load enabled.");
            yield return SceneManager.LoadSceneAsync("MainMenu", LoadSceneMode.Additive);

            RewiredStandaloneInputModule inputModule = FindFirstObjectByType<RewiredStandaloneInputModule>();
            inputModule.allowMouseInput = false;

            _ = LoadGame();
            yield return null;
        }
        else
        {
            Debug.Log("Auto Load disabled.");
            if (blankImage != null)
            {
                blankImage.SetActive(false);
            }
            if (indefiniteLoadingScreen != null)
            {
                indefiniteLoadingScreen.SetActive(false);
            }
            RewiredStandaloneInputModule inputModule = FindFirstObjectByType<RewiredStandaloneInputModule>();
            inputModule.allowMouseInput = true;
        }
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
                    Debug.LogWarning("No sound effects found in current pack.");
                    return false;
                }
            }
            else
            {
                Debug.LogWarning("All sound effects are already loaded.");
                return false;
            }
        }
        return false;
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
        Debug.Log("Loading game...");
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
                Debug.LogError("LoadingManager not found in scene!");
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
                Debug.Log("Loading custom songs");
                string documentsPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                string songFoldersPath = documentsPath + Path.DirectorySeparatorChar + "CloBeats" + Path.DirectorySeparatorChar + "songs" + Path.DirectorySeparatorChar + "local";
                if (!Directory.Exists(songFoldersPath))
                {
                    Directory.CreateDirectory(songFoldersPath);
                }
                string[] directories = Directory.GetDirectories(songFoldersPath);
                if (directories != null)
                {
                    int ind = 0;
                    if (directories.Length > 0)
                    {
                        foreach (string dir in directories)
                        {
                            int hash = Mathf.Abs(dir.GetHashCode());
                            string previewPath = GameManager.Instance.FindQueryAudioInPath(dir, "preview");
                            bool isPlayable = string.IsNullOrEmpty(previewPath);
                            GameManager.Instance.songFolders.Add(new GameManager.SongFolderEntry{ isPlayable = isPlayable, path = dir });
                            GameManager.Instance.CacheSingleSong(dir, hash, ind);
                            StartCoroutine(GameManager.Instance.CacheAudioFile(previewPath, hash)); // use preview version if available
                            Debug.Log($"Cached {ind} song dir \"" + dir + "\" with absolute hash code " + hash);
                            ind++;
                            await Task.Yield();
                        }
                    }
                    
                    NotificationHandler.Instance.ShowDefaultNotifWithTimeout($"Loaded {ind} custom songs.", 5f);
                    return true;
                }
                else
                {
                    return false;
                }
            }
            catch (Exception ex)
            {
                Debug.LogError("Song listing failed: " + ex);
                return false;
            }
        }
        else
        {
            return false;
        }
    }

    public void LoadPart2()
    {
        Debug.Log("Warming shaders");
        Shader.WarmupAllShaders();
    }
}
