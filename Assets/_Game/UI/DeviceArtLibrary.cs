using System;
using UnityEngine;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Painted parts of the device windows. Paths are relative to Art/UI and have no extension.
    /// Referenced by the icon library, so a scene without one can still use the original procedural faces.
    /// </summary>
    public sealed class DeviceArtLibrary : ScriptableObject
    {
        [Serializable]
        public struct Part
        {
            public string Path;
            public Sprite Image;
        }

        [SerializeField] private Part[] parts = Array.Empty<Part>();

        /// <summary>Looked up when the face is built. No runtime asset loading or path construction.</summary>
        public Sprite Find(string path)
        {
            if (string.IsNullOrEmpty(path) || parts == null) return null;
            for (int i = 0; i < parts.Length; i++)
                if (string.Equals(parts[i].Path, path, StringComparison.Ordinal)) return parts[i].Image;
            return null;
        }

        public static Sprite Get(string path)
        {
            var icons = GameIcons.Library;
            return icons && icons.Devices ? icons.Devices.Find(path) : null;
        }

#if UNITY_EDITOR
        public void Assign(Part[] entries) => parts = entries ?? Array.Empty<Part>();
#endif
    }
}
