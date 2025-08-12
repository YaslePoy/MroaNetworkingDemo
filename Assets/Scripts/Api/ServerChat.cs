using System;
using System.Threading.Tasks;
using Api;
using mROA.Implementation.Attributes;
using UnityEngine;

public class ServerChat : IChat
{
    public Task SendMessage(string name, string msg)
    {
        OnMessageReceived?.Invoke($"[{name}] {msg}]");
        Debug.Log($"[{name}] {msg}");
        return Task.CompletedTask;
    }

    public event Action<string> OnMessageReceived;
    public void OnMessageReceivedExternal(string p0)
    {
        OnMessageReceived?.Invoke(p0);
    }
}

[SharedObjectSingleton]
public class ChatHub : IChatHub
{
    private static IChat _instance = new ServerChat();
    public Task<IChat> GetChat()
    {
        return Task.FromResult(_instance);
    }
}