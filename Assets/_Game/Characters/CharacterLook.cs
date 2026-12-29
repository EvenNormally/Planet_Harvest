using System;

namespace PlanetHarvest.Characters
{
    /// <summary>
    /// What a miner looks like: which of the five characters and its pixel face. Purely cosmetic: no character changes
    /// speed, capacity, tools or upgrades. Travels as one short text (<see cref="Encode"/>) in the profile and in the crew
    /// packet "look"; <see cref="TryDecode"/> rejects anything malformed (wrong format, unknown character, bad face).
    /// </summary>
    public sealed class CharacterLook : IEquatable<CharacterLook>
    {
        /// <summary>Playable characters (0 Orange, 1 Blue, 2 Yellow, 3 Green, 4 Red; order of the CharacterCatalog).</summary>
        public const int CharacterCount = 5;
        public const string Format = "L1";
        public const int MaxEncodedLength = PixelFace.MaxEncodedLength + 16;

        public int Character { get; private set; }
        public PixelFace Face { get; }

        public CharacterLook(int character, PixelFace face)
        {
            Character = ValidCharacter(character) ? character : 0;
            Face = face != null ? face.Clone() : FaceTemplates.Default(Character);
        }

        public static bool ValidCharacter(int character) => character >= 0 && character < CharacterCount;

        /// <summary>The look a new profile starts with: the character with its reference face.</summary>
        public static CharacterLook Default(int character = 0) => new CharacterLook(character, FaceTemplates.Default(character));

        public CharacterLook Clone() => new CharacterLook(Character, Face);

        public void SetCharacter(int character)
        {
            if (ValidCharacter(character)) Character = character;
        }

        public string Encode() => Format + "|" + Character + "|" + Face.Encode();

        public static bool TryDecode(string text, out CharacterLook look)
        {
            look = null;
            if (string.IsNullOrEmpty(text) || text.Length > MaxEncodedLength) return false;
            var parts = text.Split('|');
            if (parts.Length != 3 || parts[0] != Format) return false;
            if (!int.TryParse(parts[1], out int character) || !ValidCharacter(character)) return false;
            if (!PixelFace.TryDecode(parts[2], out var face)) return false;
            look = new CharacterLook(character, face);
            return true;
        }

        public bool Equals(CharacterLook other) => other != null && other.Character == Character && other.Face.Equals(Face);

        public override bool Equals(object obj) => Equals(obj as CharacterLook);

        public override int GetHashCode() => Character * 397 ^ Face.GetHashCode();
    }
}
