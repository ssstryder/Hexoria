using System.Collections.Generic;
using UnityEngine;

namespace Hexoria.Presentation.Board
{
    /// <summary>Reuses board pieces between maps, so changing maps does not create and destroy hundreds of objects.</summary>
    public sealed class PrefabPool
    {
        private readonly Transform _root;
        private readonly Dictionary<GameObject, Stack<GameObject>> _idle = new Dictionary<GameObject, Stack<GameObject>>();
        private readonly List<(GameObject prefab, GameObject instance)> _active = new List<(GameObject, GameObject)>();

        public PrefabPool(Transform root) => _root = root;

        public int ActiveCount => _active.Count;

        public GameObject Spawn(GameObject prefab, Vector3 localPosition, Quaternion localRotation)
        {
            GameObject instance = _idle.TryGetValue(prefab, out Stack<GameObject> stack) && stack.Count > 0
                ? stack.Pop()
                : Object.Instantiate(prefab, _root);
            instance.transform.SetLocalPositionAndRotation(localPosition, localRotation);
            instance.SetActive(true);
            _active.Add((prefab, instance));
            return instance;
        }

        public void ReleaseAll()
        {
            foreach ((GameObject prefab, GameObject instance) in _active)
            {
                if (!_idle.TryGetValue(prefab, out Stack<GameObject> stack)) _idle.Add(prefab, stack = new Stack<GameObject>());
                instance.SetActive(false);
                stack.Push(instance);
            }
            _active.Clear();
        }
    }
}
