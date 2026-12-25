using UnityEngine;

namespace PlanetHarvest.Audio
{
    /// <summary>
    /// Single sounds aboard the space station. It flies through its orbit faster than anyone runs, but a voice of the
    /// <see cref="SoundBoard"/> stays at the place in the world where it began and would be left behind within a second. So
    /// these play in the head, as loud as the distance at their start asks for.
    /// </summary>
    internal static class CarriedSound
    {
        /// <param name="place">World position of the sound now.</param>
        public static bool Play(SoundId id, Vector3 place, float volume = 1, float pitch = 1)
        {
            var board = SoundBoard.Current;
            var entry = board && board.Bank ? board.Bank.Find(id) : null;
            if (entry == null) return false;
            if (entry.Reach > 0) volume *= SoundRules.Rolloff(Vector3.Distance(SoundBoard.EarPosition(place), place), entry.Reach);
            return SoundBoard.Play(id, volume, pitch);
        }
    }
}
