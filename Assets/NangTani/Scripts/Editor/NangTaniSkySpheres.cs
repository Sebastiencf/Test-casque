using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace NangTani.EditorTools
{
    /// <summary>
    /// Menu "Nang Tani > 6 - Ciel (spheres)".
    /// Construit le ciel en spheres autour du joueur dans NangTani_Decor :
    ///   Ciel_1_Lune           : la lune et son halo (sphere la plus lointaine) ;
    ///   Ciel_2_Nuages_Lents   : grands nuages sombres qui derivent lentement ;
    ///   Ciel_3_Nuages_Rapides : nuages fins, plus clairs, qui passent plus vite (devant la lune).
    /// Les spheres sont des PNG sur des maillages tres legers : pas de nuages modelises en 3D.
    /// Remplace l'ancienne lune plate (Lune_Ciel). On peut relancer le menu : les reglages faits a la main
    /// dans les materiaux (couleur, vitesse, opacite...) sont conserves ; seuls les objets sont recrees.
    /// </summary>
    public static class NangTaniSkySpheres
    {
        const string SkyDir = "Assets/NangTani/Art/Sky";
        const string ScenePath = "Assets/Scenes/NangTani_Decor.unity";
        const string RootName = "Ciel";
        const string OldMoon = "Lune_Ciel";

        // Meme position que l'ancienne lune (et que la lumiere de lune reglee par le menu 3).
        const float MoonAzimuth = -48f;
        const float MoonElevation = 28f;
        const float MoonHalfSize = 0.15f;   // demi-largeur du halo a 1 m (= 15 m a 100 m)

        [MenuItem("Nang Tani/6 - Ciel (spheres lune + nuages)")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Info("Quitte d'abord le mode Play.");
                return;
            }
            if (!File.Exists(ScenePath))
            {
                Info("Scene introuvable : " + ScenePath + "\nLance d'abord le menu 2.");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            if (!BuildInScene(scene)) return;

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Info("Ciel en spheres ajoute a NangTani_Decor :\n" +
                 "- Ciel_1_Lune : la lune (tourner l'objet pour la deplacer)\n" +
                 "- Ciel_2_Nuages_Lents\n" +
                 "- Ciel_3_Nuages_Rapides\n\n" +
                 "Vitesse, taille, couleur et opacite des nuages : dans les materiaux Art/Sky/Ciel_*.mat.\n" +
                 "Direction du vent : tourner l'objet de la couche de nuages autour de Y.\n" +
                 "Les nuages bougent en mode Play (et dans la vue Scene si 'Always Refresh' est active).");
        }

        /// <summary>Cree (ou recree) les spheres de ciel dans la scene ouverte. Appele aussi par le menu 3.</summary>
        internal static bool BuildInScene(Scene scene)
        {
            var cloudShader = Shader.Find("NangTani/SkyClouds");
            var moonShader = Shader.Find("NangTani/SkyMoon");
            if (cloudShader == null || moonShader == null)
            {
                Info("Shaders du ciel introuvables (NangTani/SkyClouds, NangTani/SkyMoon) : regarde la Console.");
                return false;
            }

            ConfigureCloudTexture(SkyDir + "/Clouds_Slow.png");
            ConfigureCloudTexture(SkyDir + "/Clouds_Fast.png");

            var moonMat = LoadOrCreate(SkyDir + "/Ciel_Lune.mat", moonShader, m =>
            {
                m.SetColor("_Color", Color.white);
            });
            moonMat.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(SkyDir + "/Moon.png"));

            var slowMat = LoadOrCreate(SkyDir + "/Ciel_Nuages_Lents.mat", cloudShader, m =>
            {
                m.SetColor("_Color", new Color(0.13f, 0.17f, 0.21f));
                m.SetFloat("_Opacity", 0.85f);
                m.SetFloat("_Tiling", 0.32f);
                m.SetVector("_Speed", new Vector4(0.005f, 0.0012f, 0f, 0f));
                m.SetFloat("_Glow", 0.6f);
                m.SetFloat("_GlowPower", 10f);
            });
            slowMat.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(SkyDir + "/Clouds_Slow.png"));
            slowMat.renderQueue = 2710;

            var fastMat = LoadOrCreate(SkyDir + "/Ciel_Nuages_Rapides.mat", cloudShader, m =>
            {
                m.SetColor("_Color", new Color(0.19f, 0.23f, 0.29f));
                m.SetFloat("_Opacity", 0.6f);
                m.SetFloat("_Tiling", 0.55f);
                m.SetVector("_Speed", new Vector4(0.016f, 0.005f, 0f, 0f));
                m.SetFloat("_Glow", 0.8f);
                m.SetFloat("_GlowPower", 8f);
            });
            fastMat.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(SkyDir + "/Clouds_Fast.png"));
            fastMat.renderQueue = 2720;   // apres les nuages lents : passe devant eux

            foreach (var m in new[] { moonMat, slowMat, fastMat }) EditorUtility.SetDirty(m);

            var dome = SaveMesh(DomeMesh(), SkyDir + "/Ciel_Dome.asset");
            var cap = SaveMesh(MoonCapMesh(), SkyDir + "/Ciel_Lune_Calotte.asset");

            foreach (var go in scene.GetRootGameObjects())
                if (go.name == RootName || go.name == OldMoon) Object.DestroyImmediate(go);

            var root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            var moon = Layer(root.transform, "Ciel_1_Lune", cap, moonMat, 100f, Quaternion.Euler(-MoonElevation, MoonAzimuth, 0f));
            Layer(root.transform, "Ciel_2_Nuages_Lents", dome, slowMat, 95f, Quaternion.identity);
            Layer(root.transform, "Ciel_3_Nuages_Rapides", dome, fastMat, 90f, Quaternion.Euler(0f, 12f, 0f));
            root.AddComponent<SkySpheres>().moonSphere = moon;
            return true;
        }

        static Transform Layer(Transform parent, string name, Mesh mesh, Material mat, float radius, Quaternion rotation)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localRotation = rotation;
            go.transform.localScale = Vector3.one * radius;   // pour la vue Scene seulement : le shader recentre la sphere sur les yeux
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            r.allowOcclusionWhenDynamic = false;
            return go.transform;
        }

        // Demi-sphere (un peu sous l'horizon) : le joueur est assis, le bas est cache par le sol.
        static Mesh DomeMesh()
        {
            const int segments = 40, rings = 12;
            const float bottom = -10f;
            var v = new List<Vector3>();
            var t = new List<int>();
            for (int i = 0; i < rings; i++)
            {
                float el = Mathf.Lerp(bottom, 90f, i / (float)rings) * Mathf.Deg2Rad;
                for (int s = 0; s < segments; s++)
                {
                    float az = s / (float)segments * Mathf.PI * 2f;
                    v.Add(new Vector3(Mathf.Cos(el) * Mathf.Sin(az), Mathf.Sin(el), Mathf.Cos(el) * Mathf.Cos(az)));
                }
            }
            int top = v.Count;
            v.Add(Vector3.up);
            for (int i = 0; i < rings - 1; i++)
                for (int s = 0; s < segments; s++)
                {
                    int a = i * segments + s, b = i * segments + (s + 1) % segments;
                    int c = a + segments, d = b + segments;
                    t.AddRange(new[] { a, c, b, b, c, d });
                }
            int last = (rings - 1) * segments;
            for (int s = 0; s < segments; s++)
                t.AddRange(new[] { last + s, top, last + (s + 1) % segments });

            var mesh = new Mesh { name = "Ciel_Dome" };
            mesh.SetVertices(v);
            mesh.SetTriangles(t, 0);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2000f);   // place par le shader : toujours dessine
            return mesh;
        }

        // Morceau de sphere autour de l'axe Z (la lune) : on ne dessine pas une sphere entiere pour un si petit disque.
        static Mesh MoonCapMesh()
        {
            const int n = 7;
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    float x = i / (float)(n - 1) * 2f - 1f, y = j / (float)(n - 1) * 2f - 1f;
                    v.Add(new Vector3(x * MoonHalfSize, y * MoonHalfSize, 1f).normalized);
                    uv.Add(new Vector2((x + 1f) * 0.5f, (y + 1f) * 0.5f));
                }
            for (int j = 0; j < n - 1; j++)
                for (int i = 0; i < n - 1; i++)
                {
                    int a = j * n + i, b = a + 1, c = a + n, d = c + 1;
                    t.AddRange(new[] { a, c, b, b, c, d });
                }
            var mesh = new Mesh { name = "Ciel_Lune_Calotte" };
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(t, 0);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2000f);
            return mesh;
        }

        static Mesh SaveMesh(Mesh mesh, string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            existing.Clear();
            existing.SetVertices(mesh.vertices);
            if (mesh.uv.Length > 0) existing.SetUVs(0, mesh.uv);
            existing.SetTriangles(mesh.triangles, 0);
            existing.bounds = mesh.bounds;
            EditorUtility.SetDirty(existing);
            return existing;
        }

        static Material LoadOrCreate(string path, Shader shader, System.Action<Material> defaults)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                defaults(m);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            return m;
        }

        static void ConfigureCloudTexture(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return;
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Bilinear;   // en VR, un filtrage "Point" scintille quand les nuages glissent
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        static void Info(string message)
        {
            EditorUtility.DisplayDialog("Nang Tani", message, "OK");
        }
    }
}
