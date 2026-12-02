using UnityEngine;

namespace NangTani
{
    /// <summary>
    /// Ciel en spheres autour du joueur (objet "Ciel").
    /// Chaque enfant est une sphere de ciel : Ciel_1_Lune, Ciel_2_Nuages_Lents, Ciel_3_Nuages_Rapides.
    /// Les shaders les gardent centrees sur les yeux du joueur : aucun script de suivi n'est necessaire.
    /// Ce composant transmet seulement la direction de la lune aux nuages (pour qu'ils s'eclairent de son cote),
    /// y compris dans l'editeur : tourner Ciel_1_Lune deplace la lune et sa lumiere sur les nuages.
    /// </summary>
    [ExecuteAlways]
    public class SkySpheres : MonoBehaviour
    {
        static readonly int MoonDirId = Shader.PropertyToID("_NT_MoonDir");

        [Tooltip("Sphere de la lune : son axe avant (Z) pointe vers la lune.")]
        public Transform moonSphere;

        void OnEnable() { Push(); }
        void Update() { Push(); }

        void Push()
        {
            if (moonSphere == null) return;
            Vector3 d = moonSphere.forward;
            Shader.SetGlobalVector(MoonDirId, new Vector4(d.x, d.y, d.z, 0f));
        }
    }
}
