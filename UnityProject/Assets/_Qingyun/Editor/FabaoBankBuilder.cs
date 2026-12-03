using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Qingyun.Game;

namespace Qingyun.EditorTools
{
    /// <summary>
    /// 法宝模型管线(编辑器侧): Tools/Blender/fabao 导出的 FBX 放进 Models/Fabao/ 后,
    /// 1) 统一导入设置(不导动画/相机/灯光, 轴向烘焙, 保留顶点色与分割法线, 材质名=Blender 材质名);
    /// 2) 自动重建 Resources/FabaoBank.asset(id → 网格 + 子网格材质槽名), 供运行时 FabaoModels 使用。
    /// </summary>
    public class FabaoBankBuilder : AssetPostprocessor
    {
        const string Dir = "Assets/_Qingyun/Models/Fabao";
        const string BankPath = "Assets/_Qingyun/Resources/FabaoBank.asset";

        void OnPreprocessModel()
        {
            if (!assetPath.Replace('\\', '/').StartsWith(Dir + "/")) return;
            var mi = (ModelImporter)assetImporter;
            mi.importAnimation = false; mi.animationType = ModelImporterAnimationType.None;
            mi.importCameras = false; mi.importLights = false; mi.importBlendShapes = false; mi.importVisibility = false;
            mi.bakeAxisConversion = true; mi.useFileScale = true; mi.globalScale = 1f;
            mi.meshCompression = ModelImporterMeshCompression.Off; mi.isReadable = false;
            mi.importNormals = ModelImporterNormals.Import; mi.importTangents = ModelImporterTangents.None;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            mi.materialName = ModelImporterMaterialName.BasedOnMaterialName;
            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
            mi.addCollider = false; mi.generateSecondaryUV = false;
        }

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            bool hit = false;
            foreach (var p in imported) if (p.Replace('\\', '/').StartsWith(Dir + "/")) hit = true;
            foreach (var p in deleted) if (p.Replace('\\', '/').StartsWith(Dir + "/")) hit = true;
            if (!hit && File.Exists(BankPath)) return;
            if (!hit) return;
            EditorApplication.delayCall += Rebuild;
        }

        [MenuItem("Qingyun/重建法宝模型库")]
        public static void Rebuild()
        {
            if (!AssetDatabase.IsValidFolder(Dir)) return;
            var list = new List<FabaoBank.Entry>(); var seen = new HashSet<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { Dir }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path); if (go == null) continue;
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null) continue; string id = mf.gameObject.name; if (!seen.Add(id)) { Debug.LogWarning("[FabaoBank] 重复 id " + id + " in " + path); continue; }
                    var mr = mf.GetComponent<MeshRenderer>(); var mats = mr != null ? mr.sharedMaterials : new Material[0];
                    var slots = new string[mats.Length];
                    for (int i = 0; i < mats.Length; i++) { string n = mats[i] != null ? mats[i].name : "solid"; int dot = n.IndexOf('.'); slots[i] = dot > 0 ? n.Substring(0, dot) : n; }
                    list.Add(new FabaoBank.Entry { Id = id, Mesh = mf.sharedMesh, Slots = slots });
                }
            }
            var bank = AssetDatabase.LoadAssetAtPath<FabaoBank>(BankPath);
            if (bank == null) { bank = ScriptableObject.CreateInstance<FabaoBank>(); bank.Entries = list.ToArray(); AssetDatabase.CreateAsset(bank, BankPath); }
            else { bank.Entries = list.ToArray(); EditorUtility.SetDirty(bank); }
            AssetDatabase.SaveAssets();
            var sb = new System.Text.StringBuilder("[FabaoBank] " + list.Count + " 件: ");
            foreach (var e in list) { long ix = 0; for (int s = 0; s < e.Mesh.subMeshCount; s++) ix += e.Mesh.GetIndexCount(s); sb.Append(e.Id).Append('(').Append(ix / 3).Append("tri ").Append(string.Join("/", e.Slots)).Append(' ').Append(e.Mesh.bounds.min.ToString("F2")).Append("..").Append(e.Mesh.bounds.max.ToString("F2")).Append(") "); }
            Debug.Log(sb.ToString());
        }
    }
}
