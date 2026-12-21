using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using System.IO;
using System.Threading.Tasks;

#if !IL2CPP
using System.Windows.Forms;
#endif

public class ButtonHandler : MonoBehaviour
{
    public UnityEngine.UI.Button myButton; // Assign this in the Inspector

    void Start()
    {
        if (myButton != null)
        {
            // Add a listener to the button's onClick event
            myButton.onClick.AddListener(async () => {await OnButtonClick();});
        }
    }
    public async Task PerformClick()
    {
        await OnButtonClick();
    }
    async Task OnButtonClick()
    {
        if (GameManager.Instance.enableLogging) Debug.Log("Button clicked: " + myButton.name);
        if (myButton.name == "LoadGameplaySceneButton")
        {
            TMPro.TMP_InputField inputField = FindAnyObjectByType<TMPro.TMP_InputField>();
            if (inputField != null)
            {
                string folderPath = inputField.text;
                if (!string.IsNullOrWhiteSpace(folderPath))
                {
                    PlayerPrefs.SetString("SelectedFolderPath", folderPath);
                    SceneManager.LoadSceneAsync(1);
                }

            }
        }
        else if (myButton.name == "ExitButton")
        {
            GameManager gameManager = FindAnyObjectByType<GameManager>();
            if (gameManager != null)
            {
                gameManager.ResetAllValues();
                gameManager.inSong = false;
            }
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
            UnityEngine.Application.Quit();
        }
        else if (myButton.name == "DismissButton")
        {
            GameObject exceptionPanel = GameObject.Find("ErrorMessage(Clone)");
            if (exceptionPanel != null)
            {
                Destroy(exceptionPanel);
            }
        }
        else if (myButton.name == "DismissButton2")
        {
            GameObject exceptionPanel = GameObject.Find("MessageBox(Clone)");
            if (exceptionPanel != null)
            {
                Destroy(exceptionPanel);
                MusicPlayer musicPlayer = FindAnyObjectByType<MusicPlayer>();
                musicPlayer.MuteAllAudio(false);
            }
        }
        else if (myButton.name == "ResumeButton")
        {
            OldInputManager inputManager = FindAnyObjectByType<OldInputManager>();
            GameObject pauseMenu = inputManager.pauseMenu;
            ImprovedStrikeline strikeline = FindAnyObjectByType<ImprovedStrikeline>();
            if (pauseMenu != null)
            {
                pauseMenu.SetActive(false);
                Time.timeScale = 1f; // Resume the game
                MusicPlayer musicPlayer = FindAnyObjectByType<MusicPlayer>();
                //musicPlayer.resumeAudio();
                musicPlayer.PlayAllStems();
                inputManager.isPaused = false;
                if (strikeline != null)
                {
                    strikeline.ResetAnims();
                }
            }
        }
        else if (myButton.name == "RestartButton")
        {
            OldInputManager inputManager = FindAnyObjectByType<OldInputManager>();
            GameObject pauseMenu = inputManager.pauseMenu;
            ImprovedStrikeline strikeline = FindAnyObjectByType<ImprovedStrikeline>();
            if (pauseMenu != null)
            {
                pauseMenu.SetActive(false);
                Time.timeScale = 1f; // Resume the game
                MusicPlayer musicPlayer = FindAnyObjectByType<MusicPlayer>();
                musicPlayer.StopAllStems(true);
                inputManager.isPaused = false;
                if (strikeline != null)
                {
                    strikeline.ResetAnims();
                }
            }
            GameManager gameManager = FindAnyObjectByType<GameManager>();
            if (gameManager != null)
            {
                //gameManager.ResetAllValues();
                gameManager.inSong = false;
                SongFolderLoader songFolderLoader = FindAnyObjectByType<SongFolderLoader>();
                await gameManager.EnableLoadSongVisual(gameManager.unDestructibleLoadingPhraseScreen, string.Empty); // use local loading phrases or online ones
            }
            Time.timeScale = 1f; // Ensure time scale is reset
            LoadingManager loader = FindAnyObjectByType<LoadingManager>();
            if (loader != null)
            {
                loader.LoadScene("Gameplay");
            }
        }
        else if (myButton.name == "ExitToPreloaderButton")
        {
            OldInputManager inputManager = FindAnyObjectByType<OldInputManager>();
            GameObject pauseMenu = inputManager.pauseMenu;
            ImprovedStrikeline strikeline = FindAnyObjectByType<ImprovedStrikeline>();
            if (pauseMenu != null)
            {
                pauseMenu.SetActive(false);
                Time.timeScale = 1f; // Resume the game
                MusicPlayer musicPlayer = FindAnyObjectByType<MusicPlayer>();
                musicPlayer.StopAllStems();
                inputManager.isPaused = false;
                if (strikeline != null)
                {
                    strikeline.ResetAnims();
                }
            }
            GameManager gameManager = FindAnyObjectByType<GameManager>();
            if (gameManager != null)
            {
                gameManager.ResetAllValues();
                gameManager.inSong = false;
            }
            Time.timeScale = 1f; // Ensure time scale is reset
            LoadingManager loader = FindAnyObjectByType<LoadingManager>();
            if (loader != null)
            {
                loader.LoadScene("MainMenu");
            }
        }
        else if (myButton.name == "ExitToDesktopButton")
        {
            GameManager gameManager = FindAnyObjectByType<GameManager>();
            if (gameManager != null)
            {
                gameManager.ResetAllValues();
                gameManager.inSong = false;
            }
            MusicPlayer musicPlayer = FindAnyObjectByType<MusicPlayer>();
            if (musicPlayer != null)
            {
                musicPlayer.StopAllStems();
            }
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
            UnityEngine.Application.Quit();
        }
        else if (myButton.name == "HSContinueButton")
        {
            LoadingManager loader = FindAnyObjectByType<LoadingManager>();
            if (loader != null)
            {
                loader.LoadScene("VideoAttractionScene", LoadSceneMode.Single);
            }
        }
        else if (myButton.name == "SuppExitButton")
        {
            MusicPlayer musicPlayer = FindAnyObjectByType<MusicPlayer>();
            if (musicPlayer != null)
            {
                musicPlayer.StopAllStems(true);
            }
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
            UnityEngine.Application.Quit();
        }
        else if (myButton.name == "Quality0")
        {
            QualitySettings.SetQualityLevel(0);
        }
        else if (myButton.name == "Quality1")
        {
            QualitySettings.SetQualityLevel(1);
        }
        else if (myButton.name == "Quality2")
        {
            QualitySettings.SetQualityLevel(2);
        }
        else if (myButton.name == "Quality3")
        {
            QualitySettings.SetQualityLevel(3);
        }
        else if (myButton.name == "Quality4")
        {
            QualitySettings.SetQualityLevel(4);
        }
        else if (myButton.name == "SelectFolderButton")
        {
            #if UNITY_STANDALONE_WIN && !IL2CPP
            Ookii.Dialogs.VistaFolderBrowserDialog folderBrowserDialog = new Ookii.Dialogs.VistaFolderBrowserDialog
            {
                SelectedPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) + @"\CloBeats\songs\local"
            };
            if (folderBrowserDialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            {
                TMPro.TMP_InputField sfpField = GameObject.Find("SongFolderPathField").GetComponent<TMPro.TMP_InputField>();
                sfpField.text = folderBrowserDialog.SelectedPath;
                if (GameManager.Instance.enableLogging) Debug.Log("Folder selected: '" + folderBrowserDialog.SelectedPath + "'");
            }
            #else
                SimpleFileBrowser.FileBrowser.ShowLoadDialog( ( paths ) => { TMPro.TMP_InputField sfpField = GameObject.Find("SongFolderPathField").GetComponent<TMPro.TMP_InputField>();
                sfpField.text = paths[0];
                if (GameManager.Instance.enableLogging) Debug.Log("Folder selected: '" + paths[0] + "'"); },
								   () => { if (GameManager.Instance.enableLogging) Debug.Log( "Canceled" ); },
								   SimpleFileBrowser.FileBrowser.PickMode.Folders, false, null, null, "Select Folder", "Select" );

            #endif

        }
    }
}
