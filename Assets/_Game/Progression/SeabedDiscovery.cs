using System;
using System.Collections.Generic;
using PlanetHarvest.Planets;

namespace PlanetHarvest.Progression
{
    /// <summary>
    /// Which landmarks of the sea floor the crew has found (pure). A landmark is found once the water line of its body has
    /// fallen to its top. That follows from the water alone, which is saved and synchronised anyway, so host, guests and
    /// loaded games agree without a field of their own. Only the moment it happens during play is news
    /// (<see cref="TryNext"/>); a loaded or joined state is taken over silently (<see cref="Settle"/>).
    /// </summary>
    public sealed class SeabedDiscovery
    {
        private readonly IReadOnlyList<SeabedFinds.Place> places;
        private readonly bool[] found;

        public SeabedDiscovery(IReadOnlyList<SeabedFinds.Place> places)
        {
            this.places = places ?? Array.Empty<SeabedFinds.Place>();
            found = new bool[this.places.Count];
        }

        public int Count => found.Length;
        /// <summary>Changes whenever a landmark is found (map).</summary>
        public int Revision { get; private set; }
        public SeabedFinds.Place PlaceOf(int find) => places[find];
        public bool IsDiscovered(int find) => (uint)find < (uint)found.Length && found[find];

        /// <summary>The rule itself: the water line of the body stands at or below the top of the landmark.</summary>
        public static bool IsDry(in SeabedFinds.Place place, IWaterBodies water) => water.Level(place.Body) <= place.DryLevel;

        /// <summary>Takes the state of the water over without news (start, loading, joining).</summary>
        public void Settle(IWaterBodies water)
        {
            for (int i = 0; i < found.Length; i++)
            {
                bool dry = IsDry(places[i], water);
                if (found[i] == dry) continue;
                found[i] = dry;
                Revision++;
            }
        }

        /// <summary>The next landmark the falling water has just uncovered; each is reported once. Rising water hides none again.</summary>
        public bool TryNext(IWaterBodies water, out int find)
        {
            for (find = 0; find < found.Length; find++)
            {
                if (found[find] || !IsDry(places[find], water)) continue;
                found[find] = true;
                Revision++;
                return true;
            }
            find = -1;
            return false;
        }

        /// <summary>The landmark on whose footprint (plus <paramref name="margin"/> metres) a planet-local point lies, -1 = none.</summary>
        public int At(UnityEngine.Vector3 local, float margin)
        {
            for (int i = 0; i < places.Count; i++)
            {
                var place = places[i];
                if (StructureSiting.Distance(place.Spec, place.Position, place.Rotation, local) < margin) return i;
            }
            return -1;
        }
    }
}
