using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace NangTani.EditorTools
{
    /// <summary>
    /// Menu "Nang Tani > 8 - Chedi en ruine".
    /// Remplace le chedi greybox de la clairiere (Chedi) par le modele Art/Models/Chedi_1.fbx
    /// (chedi thai mousseux, socle en latérite, cloche et fleche cassee au sommet), avec ses materiaux
    /// (reutilises du temple, aucune nouvelle texture), puis propose de lancer le menu 4 : le relief a ete
    /// legerement aplani sous le socle (Tools/place_chedi.py, qui utilise la meme position que ce script).
    /// Aussi appele par le menu 2 : recreer la scene garde le chedi.
    /// </summary>
    public static class NangTaniChediSetup
    {
        const string Model = "Assets/NangTani/Art/Models/Chedi_1.fbx";
        const string TextureDir = "Assets/NangTani/Art/Textures";
        const string MaterialDir = "Assets/NangTani/Art/Materials";
        const string ScenePath = "Assets/Scenes/NangTani_Decor.unity";
        const string GroundMenu = "Nang Tani/4 - Sol (relief, boue, mares)";
        const string ObjectName = "Chedi_Ruines";
        const string GreyboxName = "Chedi";

        // Meme position que Tools/place_chedi.py (le sol y est legerement aplani a SolY).
        static readonly Vector3 Position = new Vector3(43f, 0f, 2f);

        static readonly string[] Textures = { "Temple_Stucco", "Temple_Brick", "Temple_Laterite", "Temple_Moss" };

        [MenuItem("Nang Tani/8 - Chedi en ruine")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Info("Quitte d'abord le mode Play.");
                return;
            }
            if (AssetDatabase.LoadAssetAtPath<GameObject>(Model) == null)
            {
                Info("Modele introuvable :\n" + Model);
                return;
            }
            if (!File.Exists(ScenePath))
            {
                Info("Scene introuvable : " + ScenePath + "\nLance d'abord le menu 2.");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            PrepareAssets();
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Transform env = null;
            foreach (var go in scene.GetRootGameObjects())
                if (go.name == "Environment (statique)") env = go.transform;
            if (env == null)
            {
                Info("Objet 'Environment (statique)' introuvable dans la scene.");
                return;
            }

            var missing = Place(env);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();

            string msg = "Chedi en ruine pose dans la clairiere (le chedi greybox est supprime)." +
                         (missing.Length > 0 ? "\n\nMateriaux sans texture : " + missing : "") +
                         "\n\nLancer maintenant le menu 4 pour aplanir legerement le sol sous le socle ?";
            if (EditorUtility.DisplayDialog("Nang Tani", msg, "Lancer le menu 4", "Plus tard"))
                EditorApplication.delayCall += () => EditorApplication.ExecuteMenuItem(GroundMenu);
        }

        /// <summary>Textures et materiaux deja prepares par le menu 7 (temple) : on verifie juste qu'ils existent.</summary>
        static void PrepareAssets()
        {
            var shader = Shader.Find("Universal Render Pipeline/Simple Lit");
            foreach (var name in Textures)
            {
                var texPath = TextureDir + "/T_" + name + ".png";
                var ti = AssetImporter.GetAtPath(texPath) as TextureImporter;
                if (ti == null) continue;
                ti.filterMode = FilterMode.Point;
                ti.wrapMode = TextureWrapMode.Repeat;
                ti.mipmapEnabled = true;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.SaveAndReimport();

                var matPath = MaterialDir + "/" + name + ".mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (m == null)
                {
                    m = new Material(shader);
                    AssetDatabase.CreateAsset(m, matPath);
                }
                m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
                m.SetColor("_BaseColor", Color.white);
                m.SetColor("_SpecColor", Color.black);
                m.SetFloat("_Smoothness", 0f);
                m.SetFloat("_Cull", (float)CullMode.Back);
                EditorUtility.SetDirty(m);
            }

            var mi = AssetImporter.GetAtPath(Model) as ModelImporter;
            if (mi != null)
            {
                mi.importAnimation = false;
                mi.animationType = ModelImporterAnimationType.None;
                mi.importCameras = false;
                mi.importLights = false;
                mi.SaveAndReimport();
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// Supprime le chedi greybox (et un chedi deja pose), puis pose le modele.
        /// Renvoie la liste des materiaux sans equivalent dans Art/Materials (vide si tout va bien).
        /// </summary>
        internal static string Place(Transform env)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
            if (asset == null) return "";

            for (int i = env.childCount - 1; i >= 0; i--)
            {
                var child = env.GetChild(i);
                if (child.name == GreyboxName || child.name == ObjectName) Object.DestroyImmediate(child.gameObject);
            }

            var root = new GameObject(ObjectName);
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            visual.transform.SetParent(root.transform, false);

            string missing = "";
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    var m = AssetDatabase.LoadAssetAtPath<Material>(MaterialDir + "/" + mats[i].name + ".mat");
                    if (m != null) mats[i] = m;
                    else if (!missing.Contains(mats[i].name)) missing += (missing.Length > 0 ? ", " : "") + mats[i].name;
                }
                r.sharedMaterials = mats;
                r.shadowCastingMode = ShadowCastingMode.On;
            }

            // Chedi symetrique autour de son axe : pas d'orientation de facade a calculer.
            root.transform.SetParent(env, false);
            root.transform.SetPositionAndRotation(Position, Quaternion.identity);
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = true;
            return missing;
        }

        static void Info(string message)
        {
            EditorUtility.DisplayDialog("Nang Tani", message, "OK");
        }
    }
}
