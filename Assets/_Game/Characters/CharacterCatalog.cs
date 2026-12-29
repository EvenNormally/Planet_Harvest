using UnityEngine;

namespace PlanetHarvest.Characters
{
    /// <summary>
    /// The five playable miners in <see cref="CharacterLook.Character"/> order (0 Orange, 1 Blue, 2 Yellow, 3 Green, 4 Red).
    /// Referenced from the ModelLibrary so every scene that has models has the characters too.
    /// </summary>
    [CreateAssetMenu(menuName = "Planet Harvest/Charakterkatalog", fileName = "CharacterCatalog")]
    public sealed class CharacterCatalog : ScriptableObject
    {
        [SerializeField] private CharacterDefinition[] characters = new CharacterDefinition[CharacterLook.CharacterCount];

        public int Count => characters != null ? characters.Length : 0;

        /// <summary>The definition at <paramref name="index"/>, the first one for an unknown index, null for an empty catalog.</summary>
        public CharacterDefinition Get(int index)
        {
            if (characters == null || characters.Length == 0) return null;
            return index >= 0 && index < characters.Length && characters[index] ? characters[index] : characters[0];
        }

#if UNITY_EDITOR
        public void Configure(CharacterDefinition[] list) => characters = list;
#endif
    }
}
