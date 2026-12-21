using System;
using System.Collections;
using System.IO;
using System.Net.Sockets;
using System.Diagnostics;
using UnityEngine;
using System.Threading.Tasks;

public class DebugSender : MonoBehaviour
{
    TcpClient client;
    StreamWriter writer;

    async void Start()
    {
        if (await TryConnect() == false)
        {
            if (GameManager.Instance.enableLogging) UnityEngine.Debug.LogError("Debug console failed connection. Restart the game.");
        }
    }

    void OnLog(string condition, string stackTrace, LogType type)
    {
        if (writer == null)
            return;
        if (condition.StartsWith("$beep"))
        {
            writer.WriteLine(condition);
        }
        else
        {
            if (type == LogType.Exception || type == LogType.Error)
            {
                writer.WriteLine($"[{Time.time}]: [{type}]: \"{condition}\"\r\n{stackTrace}");
            }
            else
            {
                writer.WriteLine($"[{Time.time}]: [{type}]: \"{condition}\""); // dont write stack trace if severity is low to keep debug console clean
            }
        }
    }

    void OnDestroy()
    {
        Application.logMessageReceived -= OnLog;

        writer?.Dispose();
        client?.Close();
    }

    private async Task<bool> TryConnect()
    {
        try
        {
            client = new TcpClient("127.0.0.1", 5000);
            if (client != null)
            {
                writer = new StreamWriter(client.GetStream());
                writer.AutoFlush = true;
                Application.logMessageReceived += OnLog;
                return true;
            }
            await Task.Yield();
        }
        catch
        {
            return false;
        }
        return false;
    }

}