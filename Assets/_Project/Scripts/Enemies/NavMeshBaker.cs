using Unity.AI.Navigation;
using UnityEngine;

namespace LoneWolf
{
    /// <summary>
    /// Builds the navigation mesh (the walkable area enemies path-find on) when the level
    /// loads, from the colliders under the Environment object. Baking at runtime keeps the
    /// project simple: no NavMesh asset to re-bake after moving a crate.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    [RequireComponent(typeof(NavMeshSurface))]
    public class NavMeshBaker : MonoBehaviour
    {
        private void Start()
        {
            GetComponent<NavMeshSurface>().BuildNavMesh();
        }
    }
}
