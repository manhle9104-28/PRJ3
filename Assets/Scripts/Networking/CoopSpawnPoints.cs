using UnityEngine;

namespace PRJ3.Networking
{
    /// <summary>
    /// Provides deterministic player spawn poses for co-op slots (0, 1, 2).
    /// Falls back to clean default positions facing +Z toward parked scooters when
    /// no explicit Transform spawn points are assigned in the scene.
    /// </summary>
    public class CoopSpawnPoints : MonoBehaviour
    {
        private static readonly Vector3[] DefaultSpawnPositions =
        {
            new Vector3(-4f, 0.1f, -6f),
            new Vector3(0f, 0.1f, -6f),
            new Vector3(4f, 0.1f, -6f)
        };

        [SerializeField]
        private Transform[] spawnPoints;

        public static CoopSpawnPoints Instance { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[CoopSpawnPoints] Duplicate instance detected; replacing active reference with latest scene instance.");
            }

            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>
        /// Returns the deterministic spawn position and rotation for the requested slot index.
        /// </summary>
        public void GetSpawnPose(int slotIndex, out Vector3 position, out Quaternion rotation)
        {
            if (spawnPoints != null && spawnPoints.Length > 0)
            {
                int wrappedIndex = WrapIndex(slotIndex, spawnPoints.Length);
                Transform point = spawnPoints[wrappedIndex];
                if (point != null)
                {
                    position = point.position;
                    rotation = point.rotation;
                    return;
                }
            }

            GetDefaultSpawnPose(slotIndex, out position, out rotation);
        }

        /// <summary>
        /// Static fallback used when no CoopSpawnPoints component is present in the scene.
        /// </summary>
        public static void GetDefaultSpawnPose(int slotIndex, out Vector3 position, out Quaternion rotation)
        {
            int wrappedIndex = WrapIndex(slotIndex, DefaultSpawnPositions.Length);
            position = DefaultSpawnPositions[wrappedIndex];
            rotation = Quaternion.identity; // Facing +Z toward parked scooters
        }

        private static int WrapIndex(int index, int length)
        {
            if (length <= 0)
            {
                return 0;
            }

            int mod = index % length;
            return mod < 0 ? mod + length : mod;
        }

        private void OnDrawGizmos()
        {
            int count = (spawnPoints != null && spawnPoints.Length > 0)
                ? spawnPoints.Length
                : DefaultSpawnPositions.Length;

            for (int i = 0; i < count; i++)
            {
                GetSpawnPose(i, out Vector3 pos, out Quaternion rot);
                Gizmos.color = i == 0 ? Color.cyan : (i == 1 ? Color.green : Color.yellow);
                Gizmos.DrawWireSphere(pos + Vector3.up * 0.5f, 0.35f);
                Gizmos.DrawRay(pos + Vector3.up * 0.5f, rot * Vector3.forward * 1.2f);
            }
        }
    }
}
