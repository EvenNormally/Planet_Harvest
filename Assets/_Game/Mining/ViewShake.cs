using UnityEngine;

namespace PlanetHarvest.Mining
{
    /// <summary>
    /// Camera shake of the local view, shared by dynamite, the singularity, the leviathan's maw and the finale comments:
    /// the strongest running shake wins, the view's local position is restored when it ends. Callers tick it from
    /// LateUpdate (once per frame, however many call; <see cref="AlienToolFx"/> runs late, after camera rigs). A rig that
    /// places the view itself (the vehicle seat's third-person boom) stays in charge: its write becomes the new rest, and
    /// the end of a shake only puts back what the shake wrote.
    /// </summary>
    public static class ViewShake
    {
        private static Transform view;
        private static Vector3 rest, written;
        private static float until, strength, seconds = .45f;
        private static int frame = -1;

        public static bool Active => view && Time.time < until;

        /// <summary>Shakes <paramref name="camera"/> with <paramref name="peak"/> metres at the source, fading to 0 at <paramref name="reach"/>.</summary>
        public static void Start(Camera camera, Vector3 source, float reach, float peak, float duration)
        {
            if (!camera || !(reach > 0) || !(duration > 0)) return;
            var target = camera.transform;
            float distance = Vector3.Distance(target.position, source);
            if (distance >= reach) return;
            if (view != target)
            {
                Restore();
                view = target;
                rest = written = target.localPosition;
            }
            float shake = peak * (1 - distance / reach);
            bool running = Time.time < until;
            strength = running ? Mathf.Max(strength, shake) : shake;
            seconds = running ? Mathf.Max(seconds, duration) : duration;
            until = Mathf.Max(until, Time.time + duration);
        }

        public static void Tick()
        {
            if (!view || frame == Time.frameCount) return;
            frame = Time.frameCount;
            // Someone else placed the view since our last write: that is the new rest.
            if (view.localPosition != written) rest = view.localPosition;
            if (Time.time >= until) { Restore(); return; }
            float fade = (until - Time.time) / seconds;
            float t = Time.time * 47;
            view.localPosition = written =
                rest + new Vector3(Mathf.PerlinNoise(t, .3f) - .5f, Mathf.PerlinNoise(.7f, t) - .5f, 0) * (2 * strength * fade);
        }

        /// <summary>Local position of a view without the offset of a running shake (for whoever borrows the camera).</summary>
        public static Vector3 RestOf(Transform target) => view == target && target.localPosition == written ? rest : target.localPosition;

        public static void Restore()
        {
            if (view && view.localPosition == written) view.localPosition = rest;
            view = null;
            until = 0;
        }
    }
}
