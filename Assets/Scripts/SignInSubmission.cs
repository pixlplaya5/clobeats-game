using System.Collections;
using System.Collections.Generic;
using System.Net;
using UnityEngine;

public class SignInSubmission : MonoBehaviour
{
    public TMPro.TMP_InputField usernameInput;
    public TMPro.TMP_InputField passwordInput;
    public void SubmitSignIn()
    {
        StartCoroutine(
            OnlineManager.Instance.Login(
                usernameInput.text, 
                passwordInput.text, 
                response => { 
                    MenuManager.Instance.ShowMenu("main");
                    StartCoroutine(NotificationHandler.Instance.ShowNotifImmediatelyWithTimeout($"Signed in as {usernameInput.text}", 5f));
                }, 
                error => { 
                    MenuManager.Instance.ShowMenu("main");
                    StartCoroutine(NotificationHandler.Instance.ShowNotifImmediatelyWithTimeout($"An error occoured with sign in. Please check Player.log.", 5f));
                    if (GameManager.Instance.enableLogging) Debug.LogError(error);
                }));
    }
}
