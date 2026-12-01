// LLMNpc.cs - talk to an NPC powered by Claude (Anthropic Messages API).
// Attach to any GameObject in the scene and drag in the UI references.
// Needs: TextMeshPro, and Newtonsoft JSON (package com.unity.nuget.newtonsoft-json).
 
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using Debug = UnityEngine.Debug;
 
public class LLMNpc : MonoBehaviour
{
    // EditorPrefs key the Tools > LLM Settings window saves to. Shared with LLMSettingsWindow.
    public const string ApiKeyPref = "DanielLLMDemo.AnthropicApiKey";
 
    const string ApiUrl = "https://api.anthropic.com/v1/messages";
    const string ApiVersion = "2026-10-21";
    // Lets the API retry on another model if a safety check declines the request.
    const string FallbackBeta = "server-side-fallback-2026-07-01";
 
    [Header("UI")]
    public TMP_InputField inputField;
    public Button sendButton;
    public TMP_Text responseText;
 
    [Header("Model")]
    public string model = "claude-haiku-4-5";
    [Tooltip("low = fastest replies. Try medium if answers feel shallow.")]
    public string effort = "low";
    public int maxTokens = 2048;
    [Tooltip("How many past user/assistant turns to send. Fewer = faster.")]
    public int maxHistoryTurns = 10;
 
    [Header("Character")]
    [TextArea(3, 8)]
    public string systemPrompt =
        "You are Ada, a friendly guide in a small science museum. " +
        "Stay in character. Answer in one or two short sentences, in plain spoken language, " +
        "since your words appear in a speech panel above your head.";
 
    // Conversation history. Assistant turns are stored as the raw content array
    // returned by the API, so any thinking blocks are passed back unchanged.
    readonly List<JObject> history = new List<JObject>();
    string apiKey;
    bool busy;
 
    void Start()
    {
        apiKey = LoadApiKey();
        sendButton.onClick.AddListener(OnSend);
        inputField.onSubmit.AddListener(_ => OnSend()); // Enter key sends
 
        if (string.IsNullOrEmpty(apiKey))
        {
            responseText.text = "No API key: open Tools > LLM Settings";
            sendButton.interactable = false;
        }
        else
        {
            responseText.text = "Say hello!";
        }
    }
 
    static string LoadApiKey()
    {
#if UNITY_EDITOR
        return UnityEditor.EditorPrefs.GetString(ApiKeyPref, "");
#else
        // Never ship a key in a build. A shareable build needs a small backend that holds the key.
        return "";
#endif
    }
 
    void OnSend()
    {
        if (busy || string.IsNullOrEmpty(apiKey)) return;
        string text = inputField.text.Trim();
        if (text.Length == 0) return;
 
        inputField.text = "";
        inputField.ActivateInputField();
        StartCoroutine(SendToClaude(text));
    }
 
    IEnumerator SendToClaude(string userText)
    {
        busy = true;
        sendButton.interactable = false;
        responseText.text = "Thinking…";
 
        var sw = Stopwatch.StartNew();
 
        // ---- Stage 1: build the request ----
        var userMsg = new JObject { ["role"] = "user", ["content"] = userText };
        var messages = new JArray();
        foreach (var m in TrimmedHistory()) messages.Add(m);
        messages.Add(userMsg);
 
        var body = new JObject
        {
            ["model"] = model,
            ["max_tokens"] = maxTokens,
            ["system"] = systemPrompt,
            ["messages"] = messages,
            // ["output_config"] = new JObject { ["effort"] = effort },
            ["fallbacks"] = "default",
        };
        byte[] payload = Encoding.UTF8.GetBytes(body.ToString(Formatting.None));
 
        var req = new UnityWebRequest(ApiUrl, "POST");
        req.uploadHandler = new UploadHandlerRaw(payload);
        req.downloadHandler = new DownloadHandlerBuffer();
        req.SetRequestHeader("content-type", "application/json");
        req.SetRequestHeader("x-api-key", apiKey);
        req.SetRequestHeader("anthropic-version", ApiVersion);
        req.SetRequestHeader("anthropic-beta", FallbackBeta);
        req.timeout = 120;
 
        long tBuild = sw.ElapsedMilliseconds;
 
        // ---- Stages 2+3: network + generation (one number without streaming) ----
        yield return req.SendWebRequest();
        long tResponse = sw.ElapsedMilliseconds;
 
        if (req.result != UnityWebRequest.Result.Success)
        {
            Debug.LogError($"[LLM] HTTP {req.responseCode}: {req.error}\n{req.downloadHandler.text}");
            responseText.text = FriendlyError(req.responseCode);
            Finish(req);
            yield break;
        }
 
        // ---- Stage 4: parse ----
        string reply;
        JObject json;
        try
        {
            json = JObject.Parse(req.downloadHandler.text);
            reply = ExtractText(json);
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[LLM] Could not parse reply: {e.Message}\n{req.downloadHandler.text}");
            responseText.text = "Sorry, I got confused. Try again?";
            Finish(req);
            yield break;
        }
        long tParse = sw.ElapsedMilliseconds;
 
        string stopReason = (string)json["stop_reason"];
        if (stopReason == "refusal")
        {
            responseText.text = "I'd rather not answer that one. Ask me something else?";
            Debug.LogWarning("[LLM] Request was declined (stop_reason: refusal). Not saved to history.");
            Finish(req);
            yield break;
        }
 
        // Save the turn: the user's message plus the assistant's full content array.
        history.Add(userMsg);
        history.Add(new JObject { ["role"] = "assistant", ["content"] = json["content"] });
 
        // ---- Stage 5: display ----
        responseText.text = reply;
        long tDisplay = sw.ElapsedMilliseconds;
 
        var usage = json["usage"];
        Debug.Log(
            $"[LLM timing] build {tBuild} ms | request {tResponse - tBuild} ms | " +
            $"parse {tParse - tResponse} ms | display {tDisplay - tParse} ms | total {tDisplay} ms\n" +
            $"[LLM usage] model {model}, effort {effort}, max_tokens {maxTokens}, " +
            $"input {usage?["input_tokens"]}, output {usage?["output_tokens"]}, " +
            $"history msgs {history.Count}, stop {stopReason}");
 
        Finish(req);
    }
 
    // Keep only the last N turns (each turn = user + assistant message).
    IEnumerable<JObject> TrimmedHistory()
    {
        int keep = Mathf.Max(0, maxHistoryTurns) * 2;
        int start = Mathf.Max(0, history.Count - keep);
        for (int i = start; i < history.Count; i++) yield return history[i];
    }
 
    // The reply's content is an array of blocks; only "text" blocks are spoken words.
    static string ExtractText(JObject json)
    {
        var sb = new StringBuilder();
        foreach (var block in json["content"] ?? new JArray())
            if ((string)block["type"] == "text") sb.Append((string)block["text"]);
        return sb.ToString().Trim();
    }
 
    static string FriendlyError(long code)
    {
        switch (code)
        {
            case 0: return "Can't reach the server. Check your internet connection.";
            case 400: return "The request was malformed (400). See the Console.";
            case 401: return "API key rejected (401). Check Tools > LLM Settings.";
            case 429: return "Too many requests (429). Wait a moment and try again.";
            case 529: return "The service is busy (529). Try again shortly.";
            default: return $"Something went wrong ({code}). See the Console.";
        }
    }
 
    void Finish(UnityWebRequest req)
    {
        req.Dispose();
        busy = false;
        sendButton.interactable = true;
    }
}
 