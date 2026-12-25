using System;
using UnityEngine;

namespace PlanetHarvest.Audio
{
    /// <summary>
    /// Every sound of the game with its takes and how it is played: written by Editor/SoundImport from the sound kit's
    /// manifest (Tools/Audio), never by hand. Reaches the scenes through <see cref="Art.ModelLibrary.Sounds"/>.
    /// </summary>
    public sealed class SoundBank : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            public SoundId Id;
            public SoundBus Bus;
            public bool Loop;
            /// <summary>The takes of the sound; one is drawn for each play.</summary>
            public AudioClip[] Clips = new AudioClip[0];
            /// <summary>Volume per take that brings it to the loudness of its class (0…1).</summary>
            public float[] Gains = new float[0];
            /// <summary>Random pitch of a play: ± this share.</summary>
            public float Pitch;
            /// <summary>Shortest time between two plays (s).</summary>
            public float Gap;
            /// <summary>Distance at which the sound is gone (m); 0 = not in the world, always 2D.</summary>
            public float Reach;
            /// <summary>Not touched by the effects on the listener (the low-pass under water).</summary>
            public bool Dry;
        }

        [SerializeField] private Entry[] entries = new Entry[0];
        [NonSerialized] private Entry[] byId;

        public int Count => entries.Length;
        public Entry At(int index) => entries[index];

        /// <summary>The entry of a sound, or null when it was never imported.</summary>
        public Entry Find(SoundId id)
        {
            if (byId == null)
            {
                byId = new Entry[SoundIds.Last + 1];
                foreach (var entry in entries)
                    if (entry != null && (uint)entry.Id <= SoundIds.Last) byId[(int)entry.Id] = entry;
            }
            return (uint)id < (uint)byId.Length ? byId[(int)id] : null;
        }

        /// <summary>Editor/SoundImport hands over the imported list.</summary>
        public void Assign(Entry[] imported)
        {
            entries = imported ?? new Entry[0];
            byId = null;
        }

        private void OnEnable() => byId = null;
    }
}
