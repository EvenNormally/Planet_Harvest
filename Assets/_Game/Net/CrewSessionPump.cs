using UnityEngine;

namespace PlanetHarvest.Net
{
    /// <summary>Ticks <see cref="CrewSession"/> once per frame across scene loads (created by <see cref="CrewSession.EnsurePump"/>).</summary>
    internal sealed class CrewSessionPump : MonoBehaviour
    {
        private void Update() => CrewSession.Tick();
    }
}
