using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace GridBattle.UI
{
    /// <summary>
    /// The 3D side of the battle screen. The stage itself (floor, lights, camera spot and where each fighter stands) is
    /// the "Battle Stage" object in Game.unity (<see cref="BattleStageRig"/>), laid out in the Editor; this builds the
    /// fighters' models from Unity primitives on its spots and animates them. The UI layer asks it where a model is on
    /// screen to place names, HP and popups, and tells it when to flash, lunge or tint a model.
    /// </summary>
    public sealed class BattleStage
    {
        /// <summary>One fighter's model: a root that moves, and the renderers to tint.</summary>
        private sealed class Model
        {
            public Transform Root;
            /// <summary>Where it stands: a spot on the rig (read every frame, so it can be moved live), plus an offset.</summary>
            public Transform Spot;
            public Vector3 Offset;
            public Vector3 Home;
            public Quaternion Facing = Quaternion.identity;
            /// <summary>Flat direction towards its opponent, for lunges.</summary>
            public Vector3 Towards = Vector3.right;
            public float Height;
            public readonly List<(Renderer r, Color baseColor)> Parts = new List<(Renderer, Color)>();
            public float Flash, Lunge, Shake, Phase;
            public Color FlashColor = Color.white;
            /// <summary>Lasting tint while one of its items is frozen or slowed.</summary>
            public Color Status = Color.clear;
            public bool Dead;
            public float DeadT;
        }

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private readonly GameObject _root;
        private readonly BattleStageRig _rig;
        private readonly Camera _camera;
        private Model _player;
        private readonly List<Model> _enemies = new List<Model>();
        private readonly MaterialPropertyBlock _mpb = new MaterialPropertyBlock();
        /// <summary>
        /// A real URP Lit material asset (Resources/BattleStage.mat). Primitives made in code otherwise get Unity's
        /// default material, whose shader is stripped from builds (everything renders pink). Colours go in per
        /// renderer through the property block, so one material serves every part.
        /// </summary>
        private readonly Material _material = Resources.Load<Material>("BattleStage");
        private Color _cameraBg;

        public BattleStage()
        {
            _camera = Camera.main;
            _rig = Object.FindFirstObjectByType<BattleStageRig>(FindObjectsInactive.Include);
            if (_rig == null)
            {
                Debug.LogWarning("Grid Battle: no Battle Stage in the scene, building the default one.");
                _rig = BattleStageRig.Create(_material);
            }
            _root = _rig.gameObject;
            _root.SetActive(false);
        }

        public void Show(bool on)
        {
            if (_root.activeSelf == on) return;
            _root.SetActive(on);
            if (_camera == null) return;
            if (on)
            {
                _cameraBg = _camera.backgroundColor;
                ApplyCamera();
            }
            else _camera.backgroundColor = _cameraBg;
        }

        /// <summary>Put the game camera where the rig's camera spot is (every frame, so it can be tweaked live).</summary>
        private void ApplyCamera()
        {
            if (_camera == null || _rig.cameraSpot == null) return;
            var spot = _rig.cameraSpot.transform;
            _camera.transform.SetPositionAndRotation(spot.position, spot.rotation);
            _camera.fieldOfView = _rig.cameraSpot.fieldOfView;
            _camera.backgroundColor = _rig.background;
        }

        /// <summary>Build the models for a fight: the player, then one model per enemy in the group.</summary>
        public void Setup(FighterInput enemy, DefLookup getDef)
        {
            if (_player != null) Object.Destroy(_player.Root.gameObject);
            foreach (var m in _enemies) Object.Destroy(m.Root.gameObject);
            _enemies.Clear();

            _player = Build(BodyType.Humanoid, new Color(0.35f, 0.55f, 0.85f), 1f);
            Place(_player, _rig.playerSpot, Vector3.zero);

            var members = Members(enemy);
            int n = members.Length;
            for (int i = 0; i < n; i++)
            {
                var m = members[i];
                var model = Build(m.Body, Tint(m.Name), m.Body == BodyType.Brute ? 1.1f : 1f);
                var (spot, offset) = _rig.EnemySpot(i, n);
                Place(model, spot, offset);
                _enemies.Add(model);
            }
        }

        /// <summary>The enemies a fighter is made of; a plain fighter (no member list) is one humanoid.</summary>
        public static EnemyMember[] Members(FighterInput f) =>
            f.Members != null && f.Members.Length > 0
                ? f.Members
                : new[] { new EnemyMember { Name = f.Name, Body = BodyType.Humanoid, X0 = 0, Width = f.Grid.width } };

        private void Place(Model m, Transform spot, Vector3 offset)
        {
            m.Spot = spot;
            m.Offset = offset;
            m.Root.SetParent(_root.transform, false);
            m.Phase = Random.Range(0f, 6f);
            ReadSpot(m);
            m.Root.SetPositionAndRotation(m.Home, m.Facing);
        }

        private void ReadSpot(Model m)
        {
            if (m.Spot == null) return;
            m.Home = m.Spot.position + m.Offset;
            m.Facing = m.Spot.rotation;
        }

        /// <summary>Each model lunges towards the middle of the other side.</summary>
        private void UpdateDirections()
        {
            if (_player == null || _enemies.Count == 0) return;
            var enemyMid = Vector3.zero;
            foreach (var e in _enemies) enemyMid += e.Home;
            enemyMid /= _enemies.Count;
            _player.Towards = Flat(enemyMid - _player.Home);
            foreach (var e in _enemies) e.Towards = Flat(_player.Home - e.Home);
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0;
            return v.sqrMagnitude < 1e-4f ? Vector3.right : v.normalized;
        }

        // ---------------- effects ----------------

        private Model Get(int side, int member) =>
            side == 0 ? _player : member >= 0 && member < _enemies.Count ? _enemies[member] : null;

        public int EnemyCount => _enemies.Count;

        public void Flash(int side, int member, Color color, float strength = 1)
        {
            var m = Get(side, member);
            if (m == null) return;
            m.Flash = Mathf.Max(m.Flash, strength);
            m.FlashColor = color;
        }

        public void Hit(int side, int member, bool big)
        {
            var m = Get(side, member);
            if (m == null) return;
            m.Shake = big ? 1 : 0.6f;
            Flash(side, member, big ? new Color(1f, 0.85f, 0.3f) : Color.white, big ? 1 : 0.8f);
        }

        public void Lunge(int side, int member)
        {
            var m = Get(side, member);
            if (m != null && m.Lunge <= 0.3f) m.Lunge = 1;
        }

        public void SetStatus(int member, Color tint)
        {
            var m = Get(1, member);
            if (m != null) m.Status = tint;
        }

        public void SetDefeated(int side, bool dead)
        {
            if (side == 0) { if (_player != null) _player.Dead = dead; }
            else foreach (var m in _enemies) m.Dead = dead;
        }

        public void Tick(float dt)
        {
            if (!_root.activeSelf) return;
            ApplyCamera();
            if (_player != null) ReadSpot(_player);
            foreach (var m in _enemies) ReadSpot(m);
            UpdateDirections();
            if (_player != null) Animate(_player, dt);
            foreach (var m in _enemies) Animate(m, dt);
        }

        private void Animate(Model m, float dt)
        {
            m.Phase += dt;
            m.Lunge = Mathf.Max(0, m.Lunge - dt * 4f);
            m.Shake = Mathf.Max(0, m.Shake - dt * 5f);
            m.Flash = Mathf.Max(0, m.Flash - dt * 5f);
            m.DeadT = Mathf.MoveTowards(m.DeadT, m.Dead ? 1 : 0, dt * 2.5f);

            // Lunge: out fast, back slower (sin over the 1 → 0 countdown).
            float lunge = Mathf.Sin(m.Lunge * Mathf.PI) * _rig.lungeDistance;
            float shake = m.Shake > 0 ? Mathf.Sin(m.Phase * 70f) * 0.12f * m.Shake : 0;
            float bob = Mathf.Sin(m.Phase * 2.2f) * 0.04f * (1 - m.DeadT);
            // Lunge towards the opponent; when beaten, sag back and tip over.
            m.Root.position = m.Home + m.Towards * (lunge + shake - 0.3f * m.DeadT) + Vector3.up * bob;
            float tip = m.DeadT * 80f;
            m.Root.rotation = m.Facing * Quaternion.Euler(0, 0, tip);

            foreach (var (r, baseColor) in m.Parts)
            {
                var c = baseColor;
                if (m.Status.a > 0) c = Color.Lerp(c, m.Status, m.Status.a * (0.55f + 0.15f * Mathf.Sin(m.Phase * 6f)));
                if (m.Flash > 0) c = Color.Lerp(c, m.FlashColor, Mathf.Clamp01(m.Flash));
                c = Color.Lerp(c, c * 0.35f, m.DeadT);
                SetColor(r, c);
            }
        }

        // ---------------- screen positions ----------------

        /// <summary>Where a point on a model is in the panel: above its head (up = 1) or mid-body (up = 0.5).</summary>
        public Vector2 PanelPoint(IPanel panel, int side, int member, float up)
        {
            var m = Get(side, member);
            if (m == null || _camera == null || panel == null) return new Vector2(float.NaN, float.NaN);
            var world = m.Home + Vector3.up * (m.Height * up);
            return RuntimePanelUtils.CameraTransformWorldToPanel(panel, world, _camera);
        }

        /// <summary>Above the middle of the whole enemy group, for the shared HP bar.</summary>
        public Vector2 GroupTop(IPanel panel)
        {
            if (_enemies.Count == 0 || _camera == null || panel == null) return new Vector2(float.NaN, float.NaN);
            var c = Vector3.zero;
            float h = 0;
            foreach (var m in _enemies) { c += m.Home; h = Mathf.Max(h, m.Height); }
            c /= _enemies.Count;
            return RuntimePanelUtils.CameraTransformWorldToPanel(panel, c + Vector3.up * (h + 0.75f), _camera);
        }

        // ---------------- building models ----------------

        /// <summary>A steady colour per enemy name, so the same enemy always looks the same.</summary>
        private static Color Tint(string name)
        {
            unchecked
            {
                int h = 17;
                foreach (char ch in name ?? "") h = h * 31 + ch;
                float hue = (h & 0xffff) / 65535f;
                return Color.HSVToRGB(hue, 0.45f, 0.75f);
            }
        }

        private Model Build(BodyType body, Color color, float scale)
        {
            var go = new GameObject(body.ToString());
            var m = new Model { Root = go.transform };
            var t = go.transform;
            var dark = color * 0.6f;
            dark.a = 1;
            var eye = new Color(1f, 0.9f, 0.5f);
            // Models are built facing +z; Place turns them to face their opponent.
            switch (body)
            {
                case BodyType.Humanoid:
                    Part(m, PrimitiveType.Capsule, t, new Vector3(-0.18f, 0.45f, 0), new Vector3(0.22f, 0.45f, 0.22f), dark);
                    Part(m, PrimitiveType.Capsule, t, new Vector3(0.18f, 0.45f, 0), new Vector3(0.22f, 0.45f, 0.22f), dark);
                    Part(m, PrimitiveType.Capsule, t, new Vector3(0, 1.25f, 0), new Vector3(0.6f, 0.5f, 0.4f), color);
                    Part(m, PrimitiveType.Capsule, t, new Vector3(-0.42f, 1.25f, 0.1f), new Vector3(0.16f, 0.4f, 0.16f), color);
                    Part(m, PrimitiveType.Capsule, t, new Vector3(0.42f, 1.25f, 0.1f), new Vector3(0.16f, 0.4f, 0.16f), color);
                    Part(m, PrimitiveType.Sphere, t, new Vector3(0, 1.95f, 0), Vector3.one * 0.42f, color * 1.1f);
                    Part(m, PrimitiveType.Sphere, t, new Vector3(-0.09f, 2.0f, 0.18f), Vector3.one * 0.07f, eye);
                    Part(m, PrimitiveType.Sphere, t, new Vector3(0.09f, 2.0f, 0.18f), Vector3.one * 0.07f, eye);
                    m.Height = 2.2f;
                    break;
                case BodyType.Beast:
                    Part(m, PrimitiveType.Capsule, t, new Vector3(0, 0.75f, 0), new Vector3(0.55f, 0.7f, 0.55f), color, Quaternion.Euler(90, 0, 0));
                    foreach (var (x, z) in new[] { (-0.2f, 0.45f), (0.2f, 0.45f), (-0.2f, -0.45f), (0.2f, -0.45f) })
                        Part(m, PrimitiveType.Cylinder, t, new Vector3(x, 0.25f, z), new Vector3(0.14f, 0.25f, 0.14f), dark);
                    Part(m, PrimitiveType.Sphere, t, new Vector3(0, 1.05f, 0.75f), Vector3.one * 0.45f, color);
                    Part(m, PrimitiveType.Cube, t, new Vector3(0, 0.98f, 1.0f), new Vector3(0.22f, 0.18f, 0.3f), dark);
                    Part(m, PrimitiveType.Cube, t, new Vector3(-0.13f, 1.3f, 0.7f), new Vector3(0.08f, 0.2f, 0.08f), dark, Quaternion.Euler(0, 0, 15));
                    Part(m, PrimitiveType.Cube, t, new Vector3(0.13f, 1.3f, 0.7f), new Vector3(0.08f, 0.2f, 0.08f), dark, Quaternion.Euler(0, 0, -15));
                    Part(m, PrimitiveType.Sphere, t, new Vector3(-0.1f, 1.12f, 0.95f), Vector3.one * 0.07f, eye);
                    Part(m, PrimitiveType.Sphere, t, new Vector3(0.1f, 1.12f, 0.95f), Vector3.one * 0.07f, eye);
                    Part(m, PrimitiveType.Capsule, t, new Vector3(0, 0.95f, -0.75f), new Vector3(0.1f, 0.3f, 0.1f), dark, Quaternion.Euler(-50, 0, 0));
                    m.Height = 1.4f;
                    break;
                case BodyType.Brute:
                    Part(m, PrimitiveType.Cube, t, new Vector3(-0.3f, 0.4f, 0), new Vector3(0.38f, 0.8f, 0.38f), dark);
                    Part(m, PrimitiveType.Cube, t, new Vector3(0.3f, 0.4f, 0), new Vector3(0.38f, 0.8f, 0.38f), dark);
                    Part(m, PrimitiveType.Cube, t, new Vector3(0, 1.35f, 0), new Vector3(1.2f, 1.1f, 0.7f), color);
                    Part(m, PrimitiveType.Cube, t, new Vector3(-0.8f, 1.15f, 0.1f), new Vector3(0.34f, 1.1f, 0.34f), color);
                    Part(m, PrimitiveType.Cube, t, new Vector3(0.8f, 1.15f, 0.1f), new Vector3(0.34f, 1.1f, 0.34f), color);
                    Part(m, PrimitiveType.Cube, t, new Vector3(0, 2.15f, 0.05f), new Vector3(0.5f, 0.46f, 0.5f), color * 1.1f);
                    Part(m, PrimitiveType.Sphere, t, new Vector3(-0.12f, 2.2f, 0.3f), Vector3.one * 0.08f, eye);
                    Part(m, PrimitiveType.Sphere, t, new Vector3(0.12f, 2.2f, 0.3f), Vector3.one * 0.08f, eye);
                    m.Height = 2.4f;
                    break;
                case BodyType.Flyer:
                    Part(m, PrimitiveType.Sphere, t, new Vector3(0, 1.6f, 0), new Vector3(0.7f, 0.8f, 0.7f), color);
                    Part(m, PrimitiveType.Cube, t, new Vector3(-0.75f, 1.75f, 0), new Vector3(1.0f, 0.06f, 0.5f), dark, Quaternion.Euler(0, 0, 20));
                    Part(m, PrimitiveType.Cube, t, new Vector3(0.75f, 1.75f, 0), new Vector3(1.0f, 0.06f, 0.5f), dark, Quaternion.Euler(0, 0, -20));
                    Part(m, PrimitiveType.Sphere, t, new Vector3(-0.13f, 1.72f, 0.3f), Vector3.one * 0.09f, eye);
                    Part(m, PrimitiveType.Sphere, t, new Vector3(0.13f, 1.72f, 0.3f), Vector3.one * 0.09f, eye);
                    Part(m, PrimitiveType.Cylinder, t, new Vector3(0, 1.1f, 0), new Vector3(0.08f, 0.18f, 0.08f), dark);
                    // Shadow on the floor, so it reads as hovering.
                    Part(m, PrimitiveType.Cylinder, t, new Vector3(0, 0.01f, 0), new Vector3(0.7f, 0.005f, 0.7f), new Color(0.05f, 0.04f, 0.05f));
                    m.Height = 2.1f;
                    break;
            }
            t.localScale = Vector3.one * scale;
            m.Height *= scale;
            return m;
        }

        private void Part(Model m, PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Color color, Quaternion? rot = null)
        {
            var go = Prim(type, parent, pos, scale, color);
            if (rot.HasValue) go.transform.localRotation = rot.Value;
            color.a = 1;
            m.Parts.Add((go.GetComponent<Renderer>(), color));
        }

        private GameObject Prim(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.Destroy(go.GetComponent<Collider>());
            if (_material != null) go.GetComponent<Renderer>().sharedMaterial = _material;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            color.a = 1;
            SetColor(go.GetComponent<Renderer>(), color);
            return go;
        }

        private void SetColor(Renderer r, Color c)
        {
            r.GetPropertyBlock(_mpb);
            _mpb.SetColor(BaseColorId, c);
            _mpb.SetColor(ColorId, c);
            r.SetPropertyBlock(_mpb);
        }
    }
}
