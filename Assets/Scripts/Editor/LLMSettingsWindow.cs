// LLMSettingsWindow.cs - Tools > LLM Settings.
// Must live in a folder named "Editor" so Unity leaves it out of builds.
// Saves the key to EditorPrefs (your user profile on this computer), never to the project folder.
 
using UnityEditor;
using UnityEngine;
 
public class LLMSettingsWindow : EditorWindow
{
    string keyInput = "";
 
    [MenuItem("Tools/LLM Settings")]
    static void Open()
    {
        var w = GetWindow<LLMSettingsWindow>("LLM Settings");
        w.minSize = new Vector2(380, 140);
    }
 
    void OnGUI()
    {
        EditorGUILayout.LabelField("Anthropic API key", EditorStyles.boldLabel);
        keyInput = EditorGUILayout.PasswordField("API key", keyInput);
 
        EditorGUILayout.BeginHorizontal();
        GUI.enabled = keyInput.Trim().Length > 0;
        if (GUILayout.Button("Save"))
        {
            EditorPrefs.SetString(LLMNpc.ApiKeyPref, keyInput.Trim());
            keyInput = "";
            GUI.FocusControl(null);
        }
        GUI.enabled = EditorPrefs.HasKey(LLMNpc.ApiKeyPref);
        if (GUILayout.Button("Clear"))
        {
            EditorPrefs.DeleteKey(LLMNpc.ApiKeyPref);
        }
        GUI.enabled = true;
        EditorGUILayout.EndHorizontal();
 
        EditorGUILayout.Space();
        string saved = EditorPrefs.GetString(LLMNpc.ApiKeyPref, "");
        if (saved.Length > 0)
        {
            string tail = saved.Length > 4 ? saved.Substring(saved.Length - 4) : saved;
            EditorGUILayout.HelpBox($"Key saved (ends in …{tail})", MessageType.Info);
        }
        else
        {
            EditorGUILayout.HelpBox("No key saved yet.", MessageType.Warning);
        }
 
        EditorGUILayout.HelpBox(
            "Stored in EditorPrefs on this computer, outside the project, so git never sees it. " +
            "It is not encrypted. Press Play again after saving.", MessageType.None);
    }
}
 