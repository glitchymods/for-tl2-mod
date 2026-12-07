using System;
using System.IO;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using UnityEngine.SceneManagement;
using Il2Cpp; 

[assembly: MelonInfo(typeof(TL2Mod.TL2ModMain), "TL2 Mod Menu", "1.0.0", "you")]

namespace TL2Mod
{
    public class TL2ModMain : MelonMod
    {
        public static bool ForceSecret = false;

        private bool open;
        private bool lockUnlocked;
        private Vector2 scroll;
        private GameController gc;

        public override void OnInitializeMelon()
        {
            LoggerInstance.Msg("TL2 Mod Menu loaded. Press F1 in game.");
        }

        public override void OnSceneWasLoaded(int buildIndex, string sceneName)
        {
            gc = null; // re-find in the new scene
        }

        private GameController GC()
        {
            if (gc == null)
                gc = UnityEngine.Object.FindObjectOfType<GameController>();
            return gc;
        }

        public override void OnUpdate()
        {
            if (Input.GetKeyDown(KeyCode.F1))
                open = !open;

            // "Unlock all" kept on: raises any counter below 5 up to 5.
            if (lockUnlocked)
            {
                var g = GC();
                if (g != null) UnlockAll(g, false);
            }
        }

        private void UnlockAll(GameController g, bool log)
        {
            bool changed = false;
            for (int i = 0; i < g.girlStuff.Length; i++)
            {
                if (g.girlStuff[i].timesDone < 5)
                {
                    g.girlStuff[i].timesDone = 5;
                    changed = true;
                }
            }
            if (changed)
            {
                g.SetPlayerPrefSaves();
                PlayerPrefs.Save();
                if (log) LoggerInstance.Msg("All girls set to 5+ (yearbook + secret unlocked).");
            }
        }

        public override void OnGUI()
        {
            if (!open) return;

            GUI.Box(new Rect(20, 20, 340, 600), "TL2 Mod Menu  (F1 to close)");
            GUILayout.BeginArea(new Rect(30, 50, 320, 560));
            scroll = GUILayout.BeginScrollView(scroll);

            var g = GC();

            GUILayout.Label("<b>Unlocks</b>");
            if (g == null)
            {
                GUILayout.Label("No GameController in this scene.");
            }
            else
            {
                if (GUILayout.Button("Unlock all (yearbook + cum sprites)"))
                    UnlockAll(g, true);

                lockUnlocked = GUILayout.Toggle(lockUnlocked, "Keep everything unlocked");
                ForceSecret = GUILayout.Toggle(ForceSecret, "Force secret girl to spawn");

                for (int i = 0; i < g.girlStuff.Length; i++)
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("Girl " + (i + 1) + ": " + g.girlStuff[i].timesDone);
                    if (GUILayout.Button("-", GUILayout.Width(30)))
                    {
                        g.girlStuff[i].timesDone = Math.Max(0, g.girlStuff[i].timesDone - 1);
                        g.SetPlayerPrefSaves();
                    }
                    if (GUILayout.Button("+", GUILayout.Width(30)))
                    {
                        g.girlStuff[i].timesDone++;
                        g.SetPlayerPrefSaves();
                    }
                    GUILayout.EndHorizontal();
                }

                if (GUILayout.Button("Reset all to 0"))
                {
                    for (int i = 0; i < g.girlStuff.Length; i++)
                        g.girlStuff[i].timesDone = 0;
                    g.SetPlayerPrefSaves();
                    PlayerPrefs.Save();
                }
            }

            GUILayout.Space(10);
            GUILayout.Label("<b>Spawning</b>");
            if (GUILayout.Button("Spawn a girl now (all spawners)"))
            {
                var spawners = UnityEngine.Object.FindObjectsOfType<GirlSpawner>();
                foreach (var s in spawners) s.SpawnGirl();
            }

            GUILayout.Space(10);
            GUILayout.Label("<b>Play Scenes</b> (Starts the minigame!)");
            
            InsideLockerAnim anim = null;
            InsideLockerVideo vid = null;

            // 1. Try finding via standard method (active objects only)
            anim = UnityEngine.Object.FindObjectOfType<InsideLockerAnim>();
            vid = UnityEngine.Object.FindObjectOfType<InsideLockerVideo>();

            // 2. Try finding via Tag (wrapped in try/catch in case tag doesn't exist)
            if (anim == null && vid == null)
            {
                try
                {
                    GameObject vp = GameObject.FindWithTag("VideoPlayer");
                    if (vp != null)
                    {
                        anim = vp.GetComponent<InsideLockerAnim>();
                        vid = vp.GetComponent<InsideLockerVideo>();
                        
                        if (anim == null) anim = vp.GetComponentInChildren<InsideLockerAnim>(true);
                        if (vid == null) vid = vp.GetComponentInChildren<InsideLockerVideo>(true);
                    }
                }
                catch { }
            }

            // 3. Brute force search (Guaranteed to find inactive objects without IL2CPP errors)
            if (anim == null && vid == null)
            {
                var rootObjs = SceneManager.GetActiveScene().GetRootGameObjects();
                foreach (var root in rootObjs)
                {
                    var allMbs = root.GetComponentsInChildren<MonoBehaviour>(true);
                    foreach (var mb in allMbs)
                    {
                        if (anim == null && mb is InsideLockerAnim a) anim = a;
                        if (vid == null && mb is InsideLockerVideo v) vid = v;
                    }
                }
            }

            if (anim != null)
            {
                int maxGirls = g != null ? g.girlStuff.Length : 20;
                for (int i = 0; i < maxGirls; i++)
                {
                    if (GUILayout.Button("Play Scene with Girl " + (i + 1)))
                    {
                        anim.StartToPlayFromMenu(i);
                    }
                }
            }
            else if (vid != null)
            {
                int maxGirls = g != null ? g.girlStuff.Length : 20;
                for (int i = 0; i < maxGirls; i++)
                {
                    if (GUILayout.Button("Play Video Scene with Girl " + (i + 1)))
                    {
                        vid.StartToPlayFromMenu();
                        vid.StartToPlay(i, Camera.main.transform.position);
                    }
                }
            }
            else
            {
                GUILayout.Label("Could not find InsideLockerAnim or InsideLockerVideo. (Are you in the main menu?)");
            }

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }
    }

    // Makes the secret girl spawn check pass when the toggle is on.
    [HarmonyPatch(typeof(GameController), nameof(GameController.DoneAllEnoughForSecret))]
    internal static class SecretPatch
    {
        private static void Postfix(ref bool __result)
        {
            if (TL2ModMain.ForceSecret) __result = true;
        }
    }
}