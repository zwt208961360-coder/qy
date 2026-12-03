using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Qingyun.Game;

namespace Qingyun.EditorTools
{
    /// <summary>
    /// 审美术用: 批处理模式下搭出一个地点并从多个机位渲染 PNG(不进播放模式、不占屏幕)。
    /// Unity.exe -batchmode -projectPath ... -executeMethod Qingyun.EditorTools.QingyunShots.Town -shotsOut D:/out [-shotsKind mortal_town]
    /// 机位文件(可选): -shotsViews views.txt, 每行 "名字 x y z 看向x 看向y 看向z [fov]"(Core 坐标, z 向南为正)。
    /// </summary>
    public static class QingyunShots
    {
        static string Arg(string name, string def)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return def;
        }

        static Vector3 P(float x, float y, float z) => new Vector3(x, y, -z);

        public static void Town()
        {
            string outDir = Arg("-shotsOut", Path.Combine(Path.GetTempPath(), "qy_shots")); Directory.CreateDirectory(outDir);
            string kind = Arg("-shotsKind", "mortal_town");
            int code = 0;
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var info = TownBuilder.Build(kind);
                var cam = new GameObject("ShotCam").AddComponent<Camera>();
                cam.nearClipPlane = .3f; cam.farClipPlane = 2000; cam.clearFlags = CameraClearFlags.Skybox;
                var views = LoadViews(Arg("-shotsViews", ""));
                foreach (var v in views)
                {
                    cam.transform.position = v.pos; cam.transform.LookAt(v.look); cam.fieldOfView = v.fov;
                    var rt = new RenderTexture(1600, 900, 24); cam.targetTexture = rt; cam.Render();
                    RenderTexture.active = rt; var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); tex.Apply(); RenderTexture.active = null; cam.targetTexture = null;
                    File.WriteAllBytes(Path.Combine(outDir, v.name + ".png"), tex.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(tex); rt.Release();
                    Debug.Log("[QingyunShots] wrote " + v.name);
                }
            }
            catch (Exception e) { Debug.LogError("[QingyunShots] " + e); code = 1; }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        struct View { public string name; public Vector3 pos, look; public float fov; }

        static List<View> LoadViews(string file)
        {
            var list = new List<View>();
            if (!string.IsNullOrEmpty(file) && File.Exists(file))
            {
                foreach (var line in File.ReadAllLines(file))
                {
                    var t = line.Trim(); if (t.Length == 0 || t.StartsWith("#")) continue;
                    var s = t.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries); if (s.Length < 7) continue;
                    Func<int, float> f = i => float.Parse(s[i], System.Globalization.CultureInfo.InvariantCulture);
                    list.Add(new View { name = s[0], pos = P(f(1), f(2), f(3)), look = P(f(4), f(5), f(6)), fov = s.Length > 7 ? f(7) : 55 });
                }
                return list;
            }
            // 默认机位: 俯瞰全城、南门进城、主街、广场、东河、寺庙塔、民居巷子、城外
            list.Add(new View { name = "01_overview", pos = P(0, 330, 210), look = P(0, 0, 10), fov = 50 });
            list.Add(new View { name = "02_south_gate", pos = P(0, 6, 160), look = P(0, 4, 110), fov = 60 });
            list.Add(new View { name = "03_main_street", pos = P(4, 3, 95), look = P(0, 4, 40), fov = 60 });
            list.Add(new View { name = "04_square", pos = P(30, 14, 40), look = P(0, 2, 0), fov = 60 });
            list.Add(new View { name = "05_river", pos = P(75, 10, 60), look = P(100, 2, 0), fov = 60 });
            list.Add(new View { name = "06_temple", pos = P(40, 25, -20), look = P(90, 10, -90), fov = 60 });
            list.Add(new View { name = "07_lane", pos = P(-40, 2.2f, 40), look = P(-80, 2, 80), fov = 60 });
            list.Add(new View { name = "08_outside", pos = P(-150, 30, 175), look = P(-60, 5, 100), fov = 60 });
            return list;
        }
    }
}
