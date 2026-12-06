using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

public class OnlineManager : MonoBehaviour
{
    [Serializable]
    public class AuthRequest
    {
        public string username;
        public string password;
    }

    [Serializable]
    public class LoginResponse
    {
        public string accessToken;
        public string tokenType;
        public int expiresInSeconds;
    }

    [Serializable]
    public class RegisterResponse
    {
        public string id;
        public string username;
        public string role;
    }

    [Serializable]
    public class Song
    {
        public string id;
        public string title;
        public string artist;
        public string charter;
        public float bpm;
        public string difficulty;
        public int durationMilliseconds;
        public string createdUtc;
        public string downloadUrl;
    }

    [Serializable]
    public class SongList
    {
        public int page;
        public int pageSize;
        public int total;
        public Song[] songs;
    }

    [Serializable]
    public class MultiplayerRequest
    {
        public string action;
        public string roomCode;
        public string[] playlist;
        public bool isPublic;
        public int ticksPerSecond;
        public int currentSongIndex;
        public int playbackPositionMilliseconds;
    }

    [Serializable]
    public class MultiplayerPlayer
    {
        public string id;
        public string username;
        public bool isHost;
    }

    [Serializable]
    public class MultiplayerRoom
    {
        public string id;
        public string roomCode;
        public bool isPublic;
        public string hostUserId;
        public string hostUsername;
        public MultiplayerPlayer[] players;
        public string[] playlist;
        public int currentSongIndex;
        public int playbackPositionMilliseconds;
    }

    [Serializable]
    public class MultiplayerResponse
    {
        public MultiplayerRoom room;
        public int ticksPerSecond;
        public int maximumTicksPerSecond;
        public string serverTimeUtc;
    }

    [Serializable]
    public class PendingSong
    {
        public string id;
        public string title;
        public string artist;
        public string charter;
        public string ownerId;
        public string createdUtc;
    }

    [Serializable]
    public class ServerInfo
    {
        public string status;
        public int songCount;
        public int userCount;
        public long dataUsed;
        public long dataLimit;
    }

    static OnlineManager _instance;
    public static OnlineManager Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindAnyObjectByType<OnlineManager>();
                if (_instance == null)
                {
                    var go = new GameObject("_OnlineManager");
                    #if UNITY_EDITOR
                    go.hideFlags = HideFlags.HideAndDontSave;
                    #endif
                    _instance = go.AddComponent<OnlineManager>();
                }
            }
            return _instance;
        }
    }

    [Header("Server")]
    public string baseUrl = "http://localhost:8000";

    void Start()
    {
        
    }

    public string GetServerBaseUrl()
    {
        return baseUrl;
    }

    public void SetServerBaseUrl(string url)
    {
        baseUrl = url;
    }

    private string accessToken;
    public string AccessToken => accessToken;

    private void SetJsonHeader(UnityWebRequest request)
    {
        request.SetRequestHeader("Content-Type", "application/json");
    }

    private void SetBearerHeader(UnityWebRequest request)
    {
        if (!string.IsNullOrEmpty(accessToken))
            request.SetRequestHeader("Authorization", "Bearer " + accessToken);
    }

    private bool IsSuccessful(UnityWebRequest request)
    {
        return request.result == UnityWebRequest.Result.Success;
    }

    private string GetError(UnityWebRequest request)
    {
        return $"HTTP {request.responseCode}: {request.downloadHandler.text}";
    }

    public IEnumerator Register(string username,
                                string password,
                                Action<RegisterResponse> onSuccess,
                                Action<string> onError)
    {
        AuthRequest body = new AuthRequest
        {
            username = username,
            password = password
        };

        string json = JsonUtility.ToJson(body);
        using UnityWebRequest request =
            new UnityWebRequest($"{baseUrl}/api/auth/register", "POST");

        SetJsonHeader(request);
        request.uploadHandler =
            new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
        request.downloadHandler = new DownloadHandlerBuffer();

        yield return request.SendWebRequest();

        if (!IsSuccessful(request))
        {
            onError?.Invoke(GetError(request));
            yield break;
        }

        onSuccess?.Invoke(
            JsonUtility.FromJson<RegisterResponse>(request.downloadHandler.text));
    }

    public IEnumerator Login(string username,
                             string password,
                             Action<LoginResponse> onSuccess,
                             Action<string> onError)
    {
        AuthRequest body = new AuthRequest
        {
            username = username,
            password = password
        };

        string json = JsonUtility.ToJson(body);
        using UnityWebRequest request =
            new UnityWebRequest($"{baseUrl}/api/auth/login", "POST");

        SetJsonHeader(request);
        request.uploadHandler =
            new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
        request.downloadHandler = new DownloadHandlerBuffer();

        yield return request.SendWebRequest();

        if (!IsSuccessful(request))
        {
            onError?.Invoke(GetError(request));
            yield break;
        }

        LoginResponse response =
            JsonUtility.FromJson<LoginResponse>(request.downloadHandler.text);

        accessToken = response.accessToken;

        onSuccess?.Invoke(response);
    }

    public IEnumerator GetServerInfo(Action<ServerInfo> onSuccess,
                                     Action<string> onError)
    {
        using UnityWebRequest request =
            UnityWebRequest.Get($"{baseUrl}/api/info");

        yield return request.SendWebRequest();

        if (!IsSuccessful(request))
        {
            onError?.Invoke(GetError(request));
            yield break;
        }

        onSuccess?.Invoke(
            JsonUtility.FromJson<ServerInfo>(request.downloadHandler.text));
    }

    public IEnumerator GetSongs(
        string search,
        int page,
        int pageSize,
        Action<SongList> onSuccess,
        Action<string> onError)
    {
        string url =
            $"{baseUrl}/api/songs?" +
            $"search={UnityWebRequest.EscapeURL(search ?? "")}" +
            $"&page={page}&pageSize={pageSize}";

        using UnityWebRequest request = UnityWebRequest.Get(url);

        yield return request.SendWebRequest();

        if (!IsSuccessful(request))
        {
            onError?.Invoke(GetError(request));
            yield break;
        }

        onSuccess?.Invoke(
            JsonUtility.FromJson<SongList>(request.downloadHandler.text));
    }

    public IEnumerator GetSong(string songId,
                               Action<Song> onSuccess,
                               Action<string> onError)
    {
        using UnityWebRequest request =
            UnityWebRequest.Get($"{baseUrl}/api/songs/{songId}");

        yield return request.SendWebRequest();

        if (!IsSuccessful(request))
        {
            onError?.Invoke(GetError(request));
            yield break;
        }

        onSuccess?.Invoke(
            JsonUtility.FromJson<Song>(request.downloadHandler.text));
    }

    public IEnumerator UploadSong(
        byte[] zipBytes,
        string fileName,
        Action<string> onSuccess,
        Action<string> onError)
    {
        if (zipBytes == null || zipBytes.Length == 0)
        {
            onError?.Invoke("ZIP file is empty.");
            yield break;
        }

        if (zipBytes.Length > 50 * 1024 * 1024)
        {
            onError?.Invoke("ZIP must be 50 MB or smaller.");
            yield break;
        }

        if (string.IsNullOrEmpty(accessToken))
        {
            onError?.Invoke("You must login before uploading.");
            yield break;
        }

        List<IMultipartFormSection> sections =
            new List<IMultipartFormSection>();

        sections.Add(new MultipartFormFileSection(
            "file",
            zipBytes,
            fileName,
            "application/zip"));

        using UnityWebRequest request =
            UnityWebRequest.Post($"{baseUrl}/api/songs", sections);

        SetBearerHeader(request);

        yield return request.SendWebRequest();

        if (!IsSuccessful(request))
        {
            onError?.Invoke(GetError(request));
            yield break;
        }

        onSuccess?.Invoke(request.downloadHandler.text);
    }

    public IEnumerator DownloadSong(
        string songId,
        Action<byte[], string> onSuccess,
        Action<string> onError)
    {
        using UnityWebRequest request =
            UnityWebRequest.Get($"{baseUrl}/api/songs/{songId}/download");

        yield return request.SendWebRequest();

        if (!IsSuccessful(request))
        {
            onError?.Invoke(GetError(request));
            yield break;
        }

        onSuccess?.Invoke(
            request.downloadHandler.data,
            $"{songId}.zip");
    }

    public IEnumerator Multiplayer(
        MultiplayerRequest requestBody,
        Action<MultiplayerResponse> onSuccess,
        Action<string> onError)
    {
        if (string.IsNullOrEmpty(accessToken))
        {
            onError?.Invoke("You must login before using multiplayer.");
            yield break;
        }

        string json = JsonUtility.ToJson(requestBody);

        using UnityWebRequest request =
            new UnityWebRequest(
                $"{baseUrl}/api/multiplayer/tick",
                "POST");

        SetJsonHeader(request);
        SetBearerHeader(request);

        request.uploadHandler =
            new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
        request.downloadHandler = new DownloadHandlerBuffer();

        yield return request.SendWebRequest();

        if (!IsSuccessful(request))
        {
            onError?.Invoke(GetError(request));
            yield break;
        }

        onSuccess?.Invoke(
            JsonUtility.FromJson<MultiplayerResponse>(
                request.downloadHandler.text));
    }

    public IEnumerator GetPendingSongs(Action<PendingSong[]> onSuccess,
                                       Action<string> onError)
    {
        if (string.IsNullOrEmpty(accessToken))
        {
            onError?.Invoke("Admin authentication is required.");
            yield break;
        }

        using UnityWebRequest request =
            UnityWebRequest.Get($"{baseUrl}/api/admin/songs/pending");

        SetBearerHeader(request);

        yield return request.SendWebRequest();

        if (!IsSuccessful(request))
        {
            onError?.Invoke(GetError(request));
            yield break;
        }

        PendingSong[] result =
            JsonUtility
                .FromJson<PendingSongList>(
                    "{\"songs\":" +
                    request.downloadHandler.text +
                    "}")
                .songs;

        onSuccess?.Invoke(result);
    }

    [Serializable]
    private class PendingSongList
    {
        public PendingSong[] songs;
    }

    public IEnumerator PublishSong(string songId,
                                   Action<string> onSuccess,
                                   Action<string> onError)
    {
        using UnityWebRequest request =
            new UnityWebRequest(
                $"{baseUrl}/api/admin/songs/{songId}/publish",
                "POST");

        SetBearerHeader(request);
        request.downloadHandler = new DownloadHandlerBuffer();

        yield return request.SendWebRequest();

        if (!IsSuccessful(request))
        {
            onError?.Invoke(GetError(request));
            yield break;
        }

        onSuccess?.Invoke(request.downloadHandler.text);
    }

    public IEnumerator DeleteSong(string songId,
                                  Action onSuccess,
                                  Action<string> onError)
    {
        using UnityWebRequest request =
            UnityWebRequest.Delete(
                $"{baseUrl}/api/admin/songs/{songId}");

        SetBearerHeader(request);

        yield return request.SendWebRequest();

        if (!IsSuccessful(request))
        {
            onError?.Invoke(GetError(request));
            yield break;
        }

        onSuccess?.Invoke();
    }
}