using System;

// Le strict nécessaire du jeu et de Unity pour exécuter SiteApi et la boucle de QuizOverlay.
namespace UnityEngine
{
    public class MonoBehaviour
    {
        public bool enabled = true;
        public GameObject gameObject = new GameObject();
        public MonoBehaviour() { }
        public MonoBehaviour(IntPtr p) { }
    }
    public class GameObject { public bool activeSelf = true; }
    public static class Time
    {
        static readonly System.Diagnostics.Stopwatch Montre = System.Diagnostics.Stopwatch.StartNew();
        public static float time => (float)Montre.Elapsed.TotalSeconds;
        public static float unscaledTime => time;
    }
    public enum KeyCode { Alpha1, Alpha2, Alpha3, Alpha4, Keypad1, Keypad2, Keypad3, Keypad4 }
    public static class Input
    {
        public static KeyCode? Appuye;
        public static bool GetKeyDown(KeyCode k)
        {
            if (Appuye != k) return false;
            Appuye = null;
            return true;
        }
    }
}

namespace AmongQuiz
{
    using UnityEngine;

    public static class Plugin { public static Journal Journal = new Journal(); }
    public class Journal { public void LogInfo(string s) { } public void LogWarning(string s) { } public void LogError(string s) { } }
    public static class Createur { public static bool JAiCreeLaPartie, VenuParLaListePublique; }
    public enum NetworkModes { LocalGame, OnlineGame, FreePlay }
    public class AmongUsClient
    {
        public static AmongUsClient Instance = new AmongUsClient();
        public NetworkModes NetworkMode = NetworkModes.FreePlay;
        public bool IsGamePublic, AmHost = true;
    }
    public class Chat { public bool IsOpenOrOpening; }
    public class HudManager { public static HudManager Instance; public Chat Chat; }
    public class PlayerControl { public static PlayerControl LocalPlayer = new PlayerControl(); }
    public class PlayerTask
    {
        public uint Id = 1;
        public string TaskType = "Fils";
        public T TryCast<T>() where T : class => this as T;
    }
    public class SabotageTask : PlayerTask { }
    public class NormalPlayerTask : PlayerTask { public int TaskStep; }
    public class ConsoleDuJeu { public PlayerTask FindTask(PlayerControl p) => null; }
    public class Minigame : MonoBehaviour
    {
        public enum CloseState { None, Closing }
        public static Minigame Instance;
        public CloseState amClosing;
        public Minigame MultistageMinigameParent;
        public PlayerTask MyTask;
        public ConsoleDuJeu Console;
        public Type GetIl2CppType() => GetType();
        public void Close() { amClosing = CloseState.Closing; Instance = null; }
    }
    public class ShipStatus { public static ShipStatus Instance = new ShipStatus(); }
    public class MeetingHud { public static MeetingHud Instance; }
    public class MapBehaviour
    {
        public static MapBehaviour Instance;
        public bool IsOpen;
        public MonoBehaviour infectedOverlay;
        public void Close() { }
    }
}
