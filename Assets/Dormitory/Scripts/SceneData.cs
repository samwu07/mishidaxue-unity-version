using System;

namespace SunnyDorm {
    [Serializable] public class DormData {
        public MaterialData[] materials;
        public NodeData[] nodes;
        public float[] spawn;
        public float[] lookAt;
    }
    [Serializable] public class MaterialData {
        public string name, color, texture;
        public float roughness, metalness, emission;
    }
    [Serializable] public class NodeData {
        public string name, group, shape, material;
        public float[] position, size, rotation;
        public float radius;
        public bool collider;
    }
}
