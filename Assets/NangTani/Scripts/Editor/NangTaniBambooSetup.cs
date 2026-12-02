using UnityEditor;
using UnityEngine;

namespace NangTani.EditorTools
{
    /// <summary>
    /// Menu "Nang Tani > 5 - Preparer les bambous".
    /// Regle l'import des modeles de bambou et de leur texture, cree le materiau Bamboo_Atlas
    /// (memes reglages que le menu 2), puis propose de lancer le menu 4, qui repose toute la vegetation
    /// sur le relief d'apres Art/decor_layout.json (bambous compris).
    /// Pas besoin de recreer la scene : les retouches faites a la main dans NangTani_Decor sont conservees.
    /// </summary>
    public static class NangTaniBambooSetup
    {
        const string ModelDir = "Assets/NangTani/Art/Models";
        const string TexturePath = "Assets/NangTani/Art/Textures/T_Bamboo_Atlas.png";
        const string MaterialDir = "Assets/NangTani/Art/Materials";
        const string MaterialPath = MaterialDir + "/Bamboo_Atlas.mat";
        const string GroundMenu = "Nang Tani/4 - Sol (relief, boue, mares)";

        static readonly string[] Models =
        {
            "bamboo_patch_1", "bamboo_patch_2", "Bamboo_patch_3", "Bamboo_solo_1", "Bamboo_stack_1"
        };

        [MenuItem("Nang Tani/5 - Preparer les bambous")]
        public static void Prepare()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Nang Tani", "Quitte d'abord le mode Play.", "OK");
                return;
            }

            // ---- texture : pixels nets, comme les autres textures du decor --------------------
            var texImporter = AssetImporter.GetAtPath(TexturePath) as TextureImporter;
            if (texImporter == null)
            {
                EditorUtility.DisplayDialog("Nang Tani", "Texture introuvable :\n" + TexturePath, "OK");
                return;
            }
            texImporter.filterMode = FilterMode.Point;
            texImporter.wrapMode = TextureWrapMode.Repeat;
            texImporter.mipmapEnabled = true;
            texImporter.textureCompression = TextureImporterCompression.Uncompressed;
            texImporter.SaveAndReimport();

            // ---- modeles : lisibles (le decor les fusionne par zone), sans animation ----------
            string missing = "";
            foreach (var model in Models)
            {
                string path = ModelDir + "/" + model + ".fbx";
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null) { missing += "\n" + path; continue; }
                importer.isReadable = true;
                importer.importAnimation = false;
                importer.animationType = ModelImporterAnimationType.None;
                importer.importCameras = false;
                importer.importLights = false;
                importer.SaveAndReimport();
            }
            if (missing.Length > 0)
            {
                EditorUtility.DisplayDialog("Nang Tani", "Modeles introuvables :" + missing, "OK");
                return;
            }

            // ---- materiau Bamboo_Atlas (nom identique au materiau du FBX : le decor le remplace) ----
            var shader = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (shader == null)
            {
                EditorUtility.DisplayDialog("Nang Tani", "Shader URP Simple Lit introuvable.", "OK");
                return;
            }
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath));
            material.SetColor("_BaseColor", Color.white);
            material.SetColor("_SpecColor", Color.black);
            material.SetFloat("_Smoothness", 0f);
            material.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Back);   // feuilles = volumes fermes, un seul cote suffit
            material.doubleSidedGI = false;
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (EditorUtility.DisplayDialog("Nang Tani",
                    "Bambous prets : import regle et materiau Bamboo_Atlas cree.\n\n" +
                    "Lancer maintenant le menu 4 pour poser les bambous sur le relief ?",
                    "Lancer le menu 4", "Plus tard"))
            {
                EditorApplication.delayCall += () => EditorApplication.ExecuteMenuItem(GroundMenu);
            }
        }
    }
}
