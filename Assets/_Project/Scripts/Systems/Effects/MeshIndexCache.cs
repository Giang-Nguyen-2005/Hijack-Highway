using System.Collections.Generic;
using UnityEngine;

namespace HijackHighway.Systems.Effects
{
    // Remembers the index list last uploaded to a dynamic mesh. When the next frame builds the
    // same triangles over the same vertex count, only vertex streams need to be sent again.
    internal sealed class MeshIndexCache
    {
        private readonly List<int> uploaded;
        private int vertexCount = -1;

        public MeshIndexCache(int capacity) => uploaded = new List<int>(capacity);

        public bool Matches(int vertices, List<int> indices)
        {
            if (vertices != vertexCount || indices.Count != uploaded.Count) return false;
            for (int i = 0; i < indices.Count; i++)
                if (indices[i] != uploaded[i]) return false;
            return true;
        }

        public void Remember(int vertices, List<int> indices)
        {
            vertexCount = vertices;
            uploaded.Clear();
            uploaded.AddRange(indices);
        }
    }
}
