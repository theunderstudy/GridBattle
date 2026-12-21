using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace GridBattle.UI
{
    /// <summary>
    /// The 3D side of the battle screen: a floor, a light, the player on the left and the enemies on the right, all
    /// built from Unity primitives at runtime (no assets). The UI layer asks it where a model is on screen to place
    /// names, HP and popups, and tells it when to flash, lunge or tint a model.
    /// </summary>
    public sealed class BattleStage
    {
        /// <summary>One fighter's model: a root that moves, and the renderers to tint.</summary>
        private sealed class Model
        {
            public Transform Root;
            public Vector3 Home;
            /// <summary>Which way it faces along x (+1 = towards the enemies).</summary>
            public float Facing;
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
        private readonly Camera _camera;
        private Model _player;
        private readonly List<Model> _enemies = new List<Model>();
        private readonly MaterialPropertyBlock _mpb = new MaterialPropertyBlock();
        private Color _cameraBg;

        public BattleStage()
        {
            _camera = Camera.main;
            _root = new GameObject("Battle Stage");
            Object.DontDestroyOnLoad(_root);
            var floor = Prim(PrimitiveType.Cylinder, _root.transform, new Vector3(0.6f, -0.05f, 1.2f), new Vector3(16, 0.05f, 10), new Color(0.16f, 0.12f, 0.13f));
            floor.name = "Floor";
            var lightGo = new GameObject("Stage Light");
            lightGo.transform.SetParent(_root.transform, false);
            lightGo.transform.rotation = Quaternion.Euler(50, -30, 0);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.3f;
            light.color = new Color(1f, 0.92f, 0.85f);
            light.shadows = LightShadows.Soft;
            var fillGo = new GameObject("Fill Light");
            fillGo.transform.SetParent(_root.transform, false);
            fillGo.transform.rotation = Quaternion.Euler(20, 150, 0);
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.intensity = 0.35f;
            fill.color = new Color(0.6f, 0.65f, 1f);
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
                _camera.backgroundColor = new Color(0.07f, 0.06f, 0.08f);
                // Looks across the stage from the front, a little above. The player stands left of centre (the grid UI
                // covers the far left), the enemies on the right.
                _camera.transform.position = new Vector3(0.2f, 3.4f, -9.5f);
                _camera.transform.rotation = Quaternion.Euler(12, 0, 0);
                _camera.fieldOfView = 34;
            }
            else _camera.backgroundColor = _cameraBg;
        }

        /// <summary>Build the models for a fight: the player, then one model per enemy in the group.</summary>
        public void Setup(FighterInput enemy, DefLookup getDef)
        {
            if (_player != null) Object.Destroy(_player.Root.gameObject);
            foreach (var m in _enemies) Object.Destroy(m.Root.gameObject);
            _enemies.Clear();

            _player = Build(BodyType.Humanoid, new Color(0.35f, 0.55f, 0.85f), 1f);
            Place(_player, new Vector3(-1.6f, 0, 0), 1);

            var members = Members(enemy);
            int n = members.Length;
            for (int i = 0; i < n; i++)
            {
                var m = members[i];
                var model = Build(m.Body, Tint(m.Name), m.Body == BodyType.Brute ? 1.1f : 1f);
                // Spread a group out from front-right to back-right so they don't hide each other.
                float x = 2.6f + (n == 1 ? 0.4f : i * 1.9f);
                float z = n == 1 ? 0 : (i % 2 == 0 ? -0.2f : 1.4f);
                Place(model, new Vector3(x, 0, z), -1);
                _enemies.Add(model);
            }
        }

        /// <summary>The enemies a fighter is made of; a plain fighter (no member list) is one humanoid.</summary>
        public static EnemyMember[] Members(FighterInput f) =>
            f.Members != null && f.Members.Length > 0
                ? f.Members
                : new[] { new EnemyMember { Name = f.Name, Body = BodyType.Humanoid, X0 = 0, Width = f.Grid.width } };

        private void Place(Model m, Vector3 at, float facing)
        {
            m.Home = at;
            m.Facing = facing;
            m.Root.position = at;
            m.Root.rotation = Quaternion.Euler(0, facing > 0 ? 125 : -125, 0);
            m.Root.SetParent(_root.transform, true);
            m.Phase = Random.Range(0f, 6f);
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
            float lunge = Mathf.Sin(m.Lunge * Mathf.PI) * 0.55f;
            float shake = m.Shake > 0 ? Mathf.Sin(m.Phase * 70f) * 0.12f * m.Shake : 0;
            float bob = Mathf.Sin(m.Phase * 2.2f) * 0.04f * (1 - m.DeadT);
            // Lunge towards the opponent; when beaten, sag back and tip over.
            m.Root.position = m.Home + new Vector3((lunge + shake - 0.3f * m.DeadT) * m.Facing, bob, 0);
            float tip = m.DeadT * 80f;
            m.Root.rotation = Quaternion.Euler(0, m.Facing > 0 ? 125 : -125, tip);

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
