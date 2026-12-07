using System.IO;
using System.Reflection;
using SealCatapult.Attack;
using SealCatapult.Core;
using SealCatapult.Progress;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SealCatapult.EditorTools
{
    /// <summary>
    /// QA picture of the generated arenas (02/12): builds the phase-2 arena of one level of every LevelGenerator.Shape with
    /// the real AttackPhase and renders it as the game camera sees it at 16:9, into Logs/arena_shots/. Playing to phase 2
    /// on the emulator for each of the 14 shapes takes far longer than checking them side by side here.
    /// Command line: -executeMethod SealCatapult.EditorTools.ArenaShots.Shoot
    /// </summary>
    public static class ArenaShots
    {
        const int Width = 1280, Height = 720;
        const float ViewSize = 7.1f / (16f / 9f) * 1.05f;   // GameManager.ViewSize at 16:9 times AttackZoom (min 5 wins)

        [MenuItem("Seal Catapult/QA/Arena Shots")]
        public static void Shoot()
        {
            // Each shot opens an empty scene: give the user the chance to keep unsaved edits first.
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "Logs/arena_shots");
            Directory.CreateDirectory(dir);
            var setLevel = typeof(SceneLoader).GetProperty(nameof(SceneLoader.CurrentLevel), BindingFlags.Static | BindingFlags.Public);
            var tuning = GameDatabase.Instance.tuning;
            var levels = new System.Collections.Generic.List<(string name, int castle, int slot)>();
            foreach (LevelGenerator.Shape shape in System.Enum.GetValues(typeof(LevelGenerator.Shape)))
                if (Find(shape, out int c, out int s)) levels.Add((shape.ToString(), c, s));
                else Debug.LogWarning($"ArenaShots: no level plays {shape}");
            // castle 2's cages 10, 20, 30, 40 and its own boss at 41: the three boss layouts take turns by (castle + slot / 10) % 3
            for (int s = 9; s <= LevelGenerator.FinalSlot; s += s == 39 ? 1 : 10) levels.Add(($"Boss{(1 + s / 10) % 3}", 1, s));
            foreach (var (shape, castle, slot) in levels)
            {
                int index = LevelCatalog.FirstOf(castle) + slot;
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                setLevel.SetValue(null, index);
                var level = LevelGenerator.Build(castle, slot).ToLevel(tuning);
                var cam = MainCamera();   // before Build: AttackPhase sizes the floor and sky to Camera.main's view
                new GameObject("Attack").AddComponent<AttackPhase>().Build(level, tuning);
                string file = Path.Combine(dir, $"{shape}_castle{castle + 1}_level{slot + 1}.png");
                Render(cam, file);
                Object.DestroyImmediate(level);
                Debug.Log($"ArenaShots: {file} bears {level.bears.Count} need {level.requiredBears} pups {level.pufferCount}");
            }
        }

        /// <summary>The first level (from castle 2 on, so the extras show) that plays the shape.</summary>
        static bool Find(LevelGenerator.Shape shape, out int castle, out int slot)
        {
            for (castle = 1; castle < LevelCatalog.Castles; castle++)
                for (slot = 0; slot < LevelGenerator.PerCastle; slot++)
                    if (LevelGenerator.KindForSlot(slot) == LevelKind.Normal && LevelGenerator.ShapeFor(castle, slot) == shape) return true;
            castle = slot = 0;
            return false;
        }

        /// <summary>The game camera at 16:9 on the arena, tagged so Camera.main finds it.</summary>
        static Camera MainCamera()
        {
            var cam = new GameObject("Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            cam.aspect = (float)Width / Height;
            cam.orthographic = true;
            cam.orthographicSize = Mathf.Max(5f, ViewSize);
            Vector2 c = AttackPhase.ViewCenter;
            cam.transform.position = new Vector3(c.x, c.y, -10f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            return cam;
        }

        static void Render(Camera cam, string file)
        {
            var rt = new RenderTexture(Width, Height, 24);
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                File.WriteAllBytes(file, tex.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = null;
                cam.targetTexture = null;
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(tex);
            }
        }
    }
}
