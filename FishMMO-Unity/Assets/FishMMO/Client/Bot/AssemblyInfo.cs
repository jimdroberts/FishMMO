using UnityEngine.Scripting;

// Nothing in the game references the bot assembly: its entry point is a RuntimeInitializeOnLoadMethod. Linked always,
// so managed code stripping keeps it in a BotClient build.
[assembly: AlwaysLinkAssembly]
