using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetHarvest.Planets
{
    /// <summary>
    /// Water surfaces of a baked world built from its water map: every cube-map cell whose basin is the body and whose
    /// ground lies below the body's level somewhere gets a quad at the water line (planet-local, so a uniform scale of
    /// the parent lowers the level, which is how a pumped body sinks). One mesh per 4 x 4 tiles of a face, so Unity
    /// culls what is out of view. UV1.x carries the radius of the original ground below each vertex: the water shader
    /// drops the surface where that ground stands above the current level (shore line of a sinking body).
    /// </summary>
    public static class WaterSurfaces
    {
        public const int Step = 3, TilesPerFace = 4;

        public static List<Mesh> Build(EarthPlanetField field, int lake)
        {
            var world = field.Baked;
            var meshes = new List<Mesh>();
            int n = world.FaceSize;
            float level = field.LevelOf(lake);
            int per = n / TilesPerFace;
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var ground = new List<Vector2>();
            var indices = new List<int>();
            var lookup = new Dictionary<int, int>();
            for (int face = 0; face < 6; face++)
            for (int ty = 0; ty < TilesPerFace; ty++)
            for (int tx = 0; tx < TilesPerFace; tx++)
            {
                vertices.Clear(); uv.Clear(); ground.Clear(); indices.Clear(); lookup.Clear();
                int i0 = tx * per, j0 = ty * per, i1 = tx == TilesPerFace - 1 ? n : i0 + per, j1 = ty == TilesPerFace - 1 ? n : j0 + per;
                for (int j = j0; j < j1; j += Step)
                for (int i = i0; i < i1; i += Step)
                {
                    int ie = Mathf.Min(i + Step, i1), je = Mathf.Min(j + Step, j1);
                    Vector3 centre = BakedWorld.SampleDirection(face, (i + ie) / 2, (j + je) / 2, n);
                    if (field.WaterBodyAt(centre) != lake) continue;
                    bool wet = false;
                    for (int c = 0; c < 4 && !wet; c++)
                    {
                        Vector3 d = BakedWorld.SampleDirection(face, (c & 1) == 0 ? i : ie, (c & 2) == 0 ? j : je, n);
                        wet = field.SurfaceRadius(d) < level;
                    }
                    if (!wet && field.SurfaceRadius(centre) >= level) continue;
                    int a = Vertex(face, i, j), b = Vertex(face, ie, j), cc = Vertex(face, ie, je), d4 = Vertex(face, i, je);
                    indices.Add(a); indices.Add(cc); indices.Add(b);
                    indices.Add(a); indices.Add(d4); indices.Add(cc);
                }
                if (indices.Count == 0) continue;
                // Outward winding (checked on the first triangle).
                Vector3 v0 = vertices[indices[0]], v1 = vertices[indices[1]], v2 = vertices[indices[2]];
                if (Vector3.Dot(Vector3.Cross(v1 - v0, v2 - v0), v0) < 0)
                    for (int k = 0; k < indices.Count; k += 3) (indices[k + 1], indices[k + 2]) = (indices[k + 2], indices[k + 1]);
                var mesh = new Mesh { name = $"Wasser {field.Lakes[lake].Name} {face}/{tx}/{ty}", indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uv);
                mesh.SetUVs(1, ground);
                mesh.SetTriangles(indices, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                meshes.Add(mesh);
            }
            return meshes;

            int Vertex(int face, int i, int j)
            {
                int key = i * 8192 + j;
                if (lookup.TryGetValue(key, out int index)) return index;
                Vector3 d = BakedWorld.SampleDirection(face, i, j, n);
                index = vertices.Count;
                vertices.Add(d * level);
                // Planet-local tangent-ish coordinates for the ripple texture of the water shader.
                uv.Add(new Vector2(d.x * level + d.z * .5f * level, d.y * level + d.z * .3f * level) * .5f);
                ground.Add(new Vector2(field.SurfaceRadius(d), 0));
                lookup[key] = index;
                return index;
            }
        }
    }
}
