# LLM NPC in Unity

A small Unity 6 project where you chat with **Ada**, a non-player character whose replies come from Anthropic's Claude API. Type a message, press Send, and Ada answers in character as a friendly guide in a science museum.

I built it to get hands-on experience with Unity: scenes, GameObjects, UI, C# scripts and calling a web API from a game.

## How it works

- `Assets/Scripts/LLMNpc.cs` reads the player's message, sends it to the Claude Messages API with a character system prompt and recent conversation history, and shows the reply on screen.
- `Assets/Scripts/Editor/LLMSettingsWindow.cs` adds **Tools > LLM Settings**, which stores the API key in your local EditorPrefs. The key never goes into the project folder or this repository.
- The model, history length, max tokens and Ada's personality can all be changed in the Inspector on the **NPC Brain** object.
- Each request logs its timing and token usage to the Console.

## Running it

1. Install Unity 6 (6000.x) with Unity Hub, then open this folder as a project.
2. Make sure the **Newtonsoft Json** package is installed (`com.unity.nuget.newtonsoft-json`).
3. Get an API key at console.anthropic.com, then paste it into **Tools > LLM Settings**.
4. Open `Assets/Scenes/SampleScene`, press Play, and say hello to Ada.

## Built with

Unity 6 (URP), C#, TextMeshPro, Anthropic Claude API (claude-haiku-4-5).

**Demo video:** https://youtu.be/QRkFy8tOePo

## Latency

Each request logs build, request, parse and display times. Across 10 test messages, requests took 0.55–1.05 s (about 0.8 s on average), and the app's own work added under 30 ms. Lowering max tokens and history length made no measurable difference, because replies were already short. The next step is streaming the reply so Ada starts talking sooner.