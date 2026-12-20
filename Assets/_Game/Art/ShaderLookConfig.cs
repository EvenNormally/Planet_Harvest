using UnityEngine;

namespace PlanetHarvest.Art
{
    /// <summary>
    /// Project default of the stylised look ("Variante B"; the field keeps its old name "variantA" so the asset stays readable), the factory setting of the shader panel. One asset,
    /// Resources/ShaderLook.asset (created by Editor/ShaderLookSetup), edited in the Inspector. The game never writes to
    /// it: what a player tries out lives in the runtime copy of <see cref="ShaderLook"/>. While the game runs in the
    /// editor a change in the Inspector shows at once, as long as the player has not applied values of their own.
    /// </summary>
    [CreateAssetMenu(menuName = "Planet Harvest/Shader-Look", fileName = "ShaderLook")]
    public sealed class ShaderLookConfig : ScriptableObject
    {
        public const string ResourceName = "ShaderLook";

        [SerializeField] private ShaderLookSettings variantA = new ShaderLookSettings();

        /// <summary>A copy of the project default; the asset itself stays untouched.</summary>
        public ShaderLookSettings Defaults() => variantA.Clone().Sanitize();

        /// <summary>Editor tooling: takes a tried-out preset as the new project default.</summary>
        public void Adopt(ShaderLookSettings values) => variantA = values.Clone().Sanitize();

        private void OnValidate()
        {
            variantA?.Sanitize();
            if (Application.isPlaying) ShaderLook.FactoryChanged(this);
        }
    }
}
