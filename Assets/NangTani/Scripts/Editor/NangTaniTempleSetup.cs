using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace NangTani.EditorTools
{
    /// <summary>
    /// Menu "Nang Tani > 7 - Temple en ruine".
    /// Remplace le temple greybox de la clairiere (Temple_Abandonne) par le modele Art/Models/Temple_1.fbx
    /// (temple thai, enceinte en ruine, piliers tombes, gravats), avec ses materiaux, puis propose de lancer
    /// le menu 4 : le relief a ete aplani sous le temple et la vegetation retiree de son enceinte
    /// (Tools/place_temple.py, qui utilise la meme position que ce script).
    /// Aussi appele par le menu 2 : recreer la scene garde le temple.
    /// </summary>
    public static class NangTaniTempleSetup
    {
        const string Model = "Assets/NangTani/Art/Models/Temple_1.fbx";
        const string TextureDir = "Assets/NangTani/Art/Textures";
        const string MaterialDir = "Assets/NangTani/Art/Materials";
        const string ScenePath = "Assets/Scenes/NangTani_Decor.unity";
        const string GroundMenu = "Nang Tani/4 - Sol (relief, boue, mares)";
        const string ObjectName = "Temple_Ruines";
        const string GreyboxName = "Temple_Abandonne";

        // Meme position que Tools/place_temple.py (le sol y est aplani a SolY).
        static readonly Vector3 Position = new Vector3(46.61f, 0.15f, 17.45f);
        const float FacadeYaw = 132.5f;   // direction ou regarde la facade (escalier), en degres depuis +Z

        static readonly string[] Textures = { "Temple_Stucco", "Temple_Brick", "Temple_Laterite", "Temple_Moss" };

        // Petits morceaux : pas d'ombre portee (cout inutile sur Quest).
        static readonly string[] NoShadow = { "Ruin_Rubble", "Ruin_Rocks" };

        [MenuItem("Nang Tani/7 - Temple en ruine")]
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

            string msg = "Temple en ruine pose dans la clairiere (le temple greybox est supprime)." +
                         (missing.Length > 0 ? "\n\nMateriaux sans texture : " + missing : "") +
                         "\n\nLancer maintenant le menu 4 pour aplanir le sol sous le temple et retirer " +
                         "la vegetation de son enceinte ?";
            if (EditorUtility.DisplayDialog("Nang Tani", msg, "Lancer le menu 4", "Plus tard"))
                EditorApplication.delayCall += () => EditorApplication.ExecuteMenuItem(GroundMenu);
        }

        /// <summary>Textures en pixels nets et materiaux Simple Lit, memes reglages que le menu 2.</summary>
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
        /// Supprime le temple greybox (et un temple deja pose), puis pose le modele.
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
            Bounds plinth = default, stairs = default;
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

                bool small = System.Array.IndexOf(NoShadow, r.name) >= 0;
                r.shadowCastingMode = small ? ShadowCastingMode.Off : ShadowCastingMode.On;
                if (r.name == "Temple_Plinth") plinth = r.bounds;
                if (r.name == "Temple_Stairs") stairs = r.bounds;
            }

            // La facade est cote escalier : on la tourne vers FacadeYaw quel que soit le sens d'import du FBX.
            var front = stairs.center - plinth.center;
            float frontYaw = Mathf.Atan2(front.x, front.z) * Mathf.Rad2Deg;
            root.transform.SetParent(env, false);
            root.transform.SetPositionAndRotation(Position, Quaternion.Euler(0f, FacadeYaw - frontYaw, 0f));
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = true;
            return missing;
        }

        static void Info(string message)
        {
            EditorUtility.DisplayDialog("Nang Tani", message, "OK");
        }
    }
}
