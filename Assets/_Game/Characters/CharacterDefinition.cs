using UnityEngine;

namespace PlanetHarvest.Characters
{
    /// <summary>
    /// One playable miner: its prefab (PF_PlayerCharacter_&lt;Name&gt;, built by Editor/CharacterAssetBuilder from
    /// Art/Models/Characters/CH_Player_&lt;Name&gt;.fbx), its name and its colours for the menus. Purely cosmetic: there is
    /// deliberately no gameplay value here (ENTSCHEIDUNGEN.md #261).
    /// </summary>
    [CreateAssetMenu(menuName = "Planet Harvest/Charakter", fileName = "CHR_")]
    public sealed class CharacterDefinition : ScriptableObject
    {
        [Tooltip("Stabiler Schlüssel (orange, blue, yellow, green, red); Text über char.<key>.")]
        [SerializeField] private string key = "orange";
        [SerializeField] private GameObject prefab;
        [Tooltip("Anzugfarbe für Menüs und Karten.")]
        [SerializeField] private Color suit = new Color(.91f, .45f, .16f);
        [Tooltip("Displayfläche im Visier (uMin, vMin, uMax, vMax), aus dem Blender-Manifest.")]
        [SerializeField] private Vector4 faceRect = new Vector4(.1485f, .12f, .8515f, .92f);

        public string Key => key;
        public string NameKey => "char." + key;
        public string DescriptionKey => "char." + key + ".desc";
        public GameObject Prefab => prefab;
        public Color Suit => suit;
        public Vector4 FaceRect => faceRect;

#if UNITY_EDITOR
        public void Configure(string newKey, GameObject newPrefab, Color newSuit, Vector4 newFaceRect)
        {
            key = newKey;
            prefab = newPrefab;
            suit = newSuit;
            faceRect = newFaceRect;
        }
#endif
    }
}
