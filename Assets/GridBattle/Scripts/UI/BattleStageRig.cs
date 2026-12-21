using UnityEngine;

namespace GridBattle.UI
{
    /// <summary>
    /// The battle stage as a scene object, so it can be laid out in the Editor: move or rotate the spots to change
    /// where the camera and the fighters stand. Lives in Game.unity as "Battle Stage"; BattleStage reads it every
    /// frame during a fight, so changes in Play mode show straight away. If the scene has none, BattleStage builds one
    /// with <see cref="Create"/>.
    /// </summary>
    [ExecuteAlways]
    public sealed class BattleStageRig : MonoBehaviour
    {
        [Header("Camera")]
        [Tooltip("The battle camera's position and rotation. Its (disabled) Camera sets the field of view; select it to preview the shot.")]
        public Camera cameraSpot;
        [Tooltip("Background colour behind the stage")]
        public Color background = new Color(0.07f, 0.06f, 0.08f);

        [Header("Fighters")]
        [Tooltip("Where the player stands; its rotation is the way the model faces")]
        public Transform playerSpot;
        [Tooltip("Where a single enemy stands")]
        public Transform soloEnemySpot;
        [Tooltip("Where each enemy of a group stands, in order; extra enemies line up behind the last one")]
        public Transform[] groupEnemySpots = new Transform[0];
        [Tooltip("How far a model steps towards its opponent when it hits")]
        [Range(0, 2)] public float lungeDistance = 0.55f;

        [Header("Scenery")]
        public Renderer floor;
        public Color floorColor = new Color(0.16f, 0.12f, 0.13f);

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private void OnEnable() => ApplyFloorColor();
        private void OnValidate() => ApplyFloorColor();

        private void ApplyFloorColor()
        {
            if (floor == null) return;
            var mpb = new MaterialPropertyBlock();
            floor.GetPropertyBlock(mpb);
            mpb.SetColor(BaseColorId, floorColor);
            mpb.SetColor(ColorId, floorColor);
            floor.SetPropertyBlock(mpb);
        }

        /// <summary>The spot for enemy i of n, plus an offset for enemies beyond the listed group spots.</summary>
        public (Transform spot, Vector3 offset) EnemySpot(int i, int n)
        {
            if (n <= 1 || groupEnemySpots == null || groupEnemySpots.Length == 0) return (soloEnemySpot, Vector3.zero);
            if (i < groupEnemySpots.Length) return (groupEnemySpots[i], Vector3.zero);
            int extra = i - groupEnemySpots.Length + 1;
            return (groupEnemySpots[groupEnemySpots.Length - 1], new Vector3(1.2f, 0, 1.2f) * extra);
        }

        // ---------------- building ----------------

        /// <summary>
        /// Build a stage with the default layout: floor, key and fill lights, the camera spot and the fighter spots.
        /// Used once to put it in the scene (and as a fallback when the scene has none).
        /// </summary>
        public static BattleStageRig Create(Material material)
        {
            var root = new GameObject("Battle Stage");
            var rig = root.AddComponent<BattleStageRig>();

            var floor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            floor.name = "Floor";
            DestroyCollider(floor);
            floor.transform.SetParent(root.transform, false);
            floor.transform.localPosition = new Vector3(0.6f, -0.05f, 1.2f);
            floor.transform.localScale = new Vector3(30, 0.05f, 22);
            rig.floor = floor.GetComponent<Renderer>();
            if (material != null) rig.floor.sharedMaterial = material;

            Light(root.transform, "Key Light", Quaternion.Euler(50, -30, 0), 1.3f, new Color(1f, 0.92f, 0.85f), LightShadows.Soft);
            Light(root.transform, "Fill Light", Quaternion.Euler(20, 150, 0), 0.35f, new Color(0.6f, 0.65f, 1f), LightShadows.None);

            // Camera: up and to the player's side, looking down ~25° (65° from straight down) and across towards the enemies.
            var cam = new GameObject("Camera Spot").AddComponent<Camera>();
            cam.enabled = false;
            cam.transform.SetParent(root.transform, false);
            cam.transform.localPosition = new Vector3(-2.6f, 5.4f, -8.6f);
            cam.transform.localRotation = Quaternion.Euler(25, 18, 0);
            cam.fieldOfView = 34;
            rig.cameraSpot = cam;

            // Fighters face their opponent, turned about 35° towards the camera.
            rig.playerSpot = Spot(root.transform, "Player Spot", new Vector3(-1.6f, 0, 0), 125);
            rig.soloEnemySpot = Spot(root.transform, "Enemy Spot", new Vector3(3.0f, 0, 0), -125);
            var group = new GameObject("Group Enemy Spots").transform;
            group.SetParent(root.transform, false);
            rig.groupEnemySpots = new[]
            {
                Spot(group, "Group Enemy 1", new Vector3(2.6f, 0, -0.2f), -125),
                Spot(group, "Group Enemy 2", new Vector3(4.5f, 0, 1.4f), -125),
                Spot(group, "Group Enemy 3", new Vector3(5.2f, 0, -0.6f), -125),
            };
            rig.ApplyFloorColor();
            return rig;
        }

        private static Transform Spot(Transform parent, string name, Vector3 pos, float yaw)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            t.localRotation = Quaternion.Euler(0, yaw, 0);
            return t;
        }

        private static void Light(Transform parent, string name, Quaternion rot, float intensity, Color color, LightShadows shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localRotation = rot;
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.intensity = intensity;
            l.color = color;
            l.shadows = shadows;
        }

        private static void DestroyCollider(GameObject go)
        {
            var c = go.GetComponent<Collider>();
            if (c == null) return;
            if (Application.isPlaying) Destroy(c); else DestroyImmediate(c);
        }

        // ---------------- editor gizmos ----------------

        private void OnDrawGizmos()
        {
            DrawSpot(playerSpot, new Color(0.35f, 0.6f, 1f), 2.2f);
            DrawSpot(soloEnemySpot, new Color(1f, 0.4f, 0.4f), 2.2f);
            if (groupEnemySpots != null)
                foreach (var s in groupEnemySpots) DrawSpot(s, new Color(1f, 0.65f, 0.3f), 1.6f);
            if (cameraSpot != null)
            {
                Gizmos.color = new Color(1f, 1f, 1f, 0.6f);
                Gizmos.matrix = Matrix4x4.TRS(cameraSpot.transform.position, cameraSpot.transform.rotation, Vector3.one);
                Gizmos.DrawFrustum(Vector3.zero, cameraSpot.fieldOfView, 12f, 0.3f, 16f / 9f);
                Gizmos.matrix = Matrix4x4.identity;
            }
        }

        private static void DrawSpot(Transform t, Color c, float height)
        {
            if (t == null) return;
            Gizmos.color = c;
            Gizmos.DrawWireCube(t.position + Vector3.up * height / 2, new Vector3(0.8f, height, 0.8f));
            Gizmos.DrawLine(t.position + Vector3.up * 0.05f, t.position + Vector3.up * 0.05f + t.forward * 0.9f);
        }
    }
}
