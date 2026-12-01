using UnityEngine;

namespace HuntNight
{
    public enum Role { Hunter, Survivor }

    /// <summary>Placeholder graphics helpers: procedural textures, materials, primitives.</summary>
    public static class Gfx
    {
        static Material baseMat;
        static Material tracerMat;
        static Texture2D gridTex, crateTex;

        public static Texture2D Grid { get { if (gridTex == null) gridTex = MakeGrid(); return gridTex; } }
        public static Texture2D Crate { get { if (crateTex == null) crateTex = MakeCrate(); return crateTex; } }

        static Texture2D MakeGrid()
        {
            const int n = 128, cell = 32;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true);
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    bool alt = ((x / cell) + (y / cell)) % 2 == 0;
                    float v = alt ? 0.92f : 0.74f;
                    if (x % cell == 0 || y % cell == 0) v *= 0.55f;
                    v += ((x * 7919 + y * 104729) % 13) / 13f * 0.04f;
                    px[y * n + x] = new Color(v, v, v, 1f);
                }
            t.SetPixels32(px);
            t.Apply(true);
            t.wrapMode = TextureWrapMode.Repeat;
            t.filterMode = FilterMode.Bilinear;
            t.anisoLevel = 4;
            return t;
        }

        static Texture2D MakeCrate()
        {
            const int n = 64;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true);
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float v = 0.85f;
                    if (x < 6 || x > n - 7 || y < 6 || y > n - 7) v = 0.5f;
                    else if (Mathf.Abs(x - y) < 3 || Mathf.Abs(x + y - (n - 1)) < 3) v = 0.6f;
                    px[y * n + x] = new Color(v, v, v, 1f);
                }
            t.SetPixels32(px);
            t.Apply(true);
            t.wrapMode = TextureWrapMode.Repeat;
            t.filterMode = FilterMode.Bilinear;
            return t;
        }

        public static Material Mat(Color c, float emission = 0f, float smoothness = 0.15f, Texture2D tex = null, float tx = 1f, float ty = 1f)
        {
            if (baseMat == null)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                baseMat = p.GetComponent<Renderer>().sharedMaterial;
                Object.Destroy(p);
            }
            var m = new Material(baseMat);
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            if (tex != null)
            {
                string prop = m.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex";
                m.SetTexture(prop, tex);
                m.SetTextureScale(prop, new Vector2(tx, ty));
            }
            if (emission > 0f) SetEmission(m, c * emission);
            return m;
        }

        public static void SetEmission(Material m, Color c)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c);
        }

        public static GameObject Prim(PrimitiveType type, Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        public static GameObject Box(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat, bool collider = true)
        {
            return Prim(PrimitiveType.Cube, parent, name, localPos, size, mat, collider);
        }

        public static void Tracer(Vector3 a, Vector3 b)
        {
            if (tracerMat == null) tracerMat = Mat(new Color(1f, .85f, .4f), 3f);
            Vector3 d = b - a;
            float len = d.magnitude;
            if (len < 0.1f) return;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = "Tracer";
            go.transform.position = (a + b) * 0.5f;
            go.transform.rotation = Quaternion.LookRotation(d);
            go.transform.localScale = new Vector3(0.025f, 0.025f, len);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = tracerMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Object.Destroy(go, 0.07f);
        }

        public static void Sign(Transform parent, Vector3 pos, float yaw, string text, float width = 7f)
        {
            var root = new GameObject("Sign").transform;
            root.SetParent(parent, false);
            root.position = pos;
            root.rotation = Quaternion.Euler(0, yaw, 0);
            var board = Mat(new Color(.08f, .08f, .09f));
            Box(root, "Board", new Vector3(0, 0, 0), new Vector3(width, 1.3f, 0.12f), board, false);
            Box(root, "PostL", new Vector3(-width * 0.45f, -1.2f, 0), new Vector3(0.15f, 2.4f, 0.15f), board, false);
            Box(root, "PostR", new Vector3(width * 0.45f, -1.2f, 0), new Vector3(0.15f, 2.4f, 0.15f), board, false);
            var tgo = new GameObject("Text");
            tgo.transform.SetParent(root, false);
            tgo.transform.localPosition = new Vector3(0, 0, 0.09f);
            tgo.transform.localRotation = Quaternion.Euler(0, 180f, 0);
            var tm = tgo.AddComponent<TextMesh>();
            tm.text = text;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontSize = 64;
            tm.characterSize = 0.06f * (width / 7f);
            tm.color = new Color(1f, .85f, .35f);
            tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tgo.GetComponent<MeshRenderer>().sharedMaterial = tm.font.material;
        }
    }

    public static class Util
    {
        public static bool CanSee(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            float dist = d.magnitude;
            if (dist < 0.15f) return true;
            var hits = Physics.RaycastAll(from, d / dist, dist - 0.1f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
                if (hits[i].collider.GetComponentInParent<Actor>() == null) return false;
            return true;
        }

        public static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
        public static float FlatDist(Vector3 a, Vector3 b) { a.y = 0; b.y = 0; return Vector3.Distance(a, b); }
    }
}
