using System;
using PlanetHarvest.Planets.Placement;
using UnityEngine;

namespace PlanetHarvest.Construction
{
    /// <summary>
    /// Which way is up near the decks of the constructions (pure, planet-local, no allocation; #567). A construction is a
    /// plane, the planet pulls towards its centre: away from the origin of its frame a deck would lean, by 5° at 32 m on the
    /// surface and by far more close to the planet heart. So over plates, stairs and ramps gravity pulls along the up of their
    /// site; beside and high above them it fades into the radial pull without a step.
    /// <para>The field follows from the standing parts alone: host, guests and a loaded save get the same without any data.</para>
    /// </summary>
    public sealed class DeckField
    {
        /// <summary>Metres beside a deck over which its pull fades out.</summary>
        public const float EdgeFade = 4;
        /// <summary>
        /// Heights (metres) above the walking surface: full pull from <see cref="FullFrom"/> (the middle of a standing body is
        /// 1.1 m up) to <see cref="FullTo"/> (over a storey), none below the surface and from <see cref="Ceiling"/> on.
        /// </summary>
        public const float FullFrom = .8f, FullTo = 4.5f, Ceiling = 8;

        private readonly ModuleLedger modules;
        private readonly BuildSites sites;

        public DeckField(ModuleLedger modules, BuildSites sites)
        {
            this.modules = modules ?? throw new ArgumentNullException(nameof(modules));
            this.sites = sites ?? throw new ArgumentNullException(nameof(sites));
        }

        /// <summary>
        /// Pull (0 … 1) of a walking surface on a point <paramref name="aside"/> metres beside and <paramref name="above"/> metres
        /// above it; <paramref name="rise"/> = height of the part itself (stairs and ramps).
        /// </summary>
        public static float Weight(double aside, double above, double rise = 0)
        {
            if (!(above > 0) || !(aside < EdgeFade) || !(above - rise < Ceiling)) return 0;
            return (float)(Smooth(1 - aside / EdgeFade) * Smooth(above / FullFrom) * Smooth((Ceiling - (above - rise)) / (Ceiling - FullTo)));
        }

        private static double Smooth(double t)
        {
            t = Math.Min(Math.Max(t, 0), 1);
            return t * t * (3 - 2 * t);
        }

        /// <summary>
        /// Sum of the site ups around a planet-local point, each times its pull; <paramref name="total"/> = sum of the pulls.
        /// </summary>
        public Vector3 Pull(Vector3 planetLocal, out float total)
        {
            total = 0;
            Vector3 sum = Vector3.zero;
            if (modules.Count == 0 || !SurfaceGrid.Finite(planetLocal)) return sum;
            for (int i = 0; i < modules.IndexedSiteCount; i++)
            {
                int id = modules.IndexedSite(i);
                if (!sites.TryGet(id, out var site)) continue;
                var frame = new SiteFrame(site);
                frame.Plane(planetLocal, out double u, out double v);
                double reach = frame.Radius + EdgeFade;
                if (u * u + v * v > reach * reach) continue;
                float pull = modules.DeckPull(id, u, v, D3.Dot(new D3(planetLocal) - frame.Origin, frame.Up));
                if (pull <= 0) continue;
                sum += frame.Up.ToVector3() * pull;
                total += pull;
            }
            return sum;
        }

        /// <summary>
        /// The radial up and the pulls of decks mixed: the planet has what the decks leave of 1. Continuous in every input.
        /// </summary>
        public static Vector3 Mix(Vector3 radial, Vector3 pull, float total)
        {
            if (!(total > 0)) return radial;
            Vector3 up = pull + radial * Mathf.Max(0, 1 - total);
            return up.sqrMagnitude > 1e-6f ? up.normalized : radial;
        }

        /// <summary>Unit up at a planet-local point.</summary>
        public Vector3 Up(Vector3 planetLocal) =>
            Mix(Planets.RadialGravity.Up(planetLocal, Vector3.zero), Pull(planetLocal, out float total), total);
    }
}
