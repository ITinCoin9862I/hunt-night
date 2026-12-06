using System.Collections.Generic;
using UnityEngine;

namespace HuntNight
{
    /// <summary>Sliding door that opens when any actor walks near it.</summary>
    public class Door : MonoBehaviour
    {
        public Vector3 closedPos, openPos;
        float t, closeDelay;
        bool wantOpen;

        void Update()
        {
            Actor opener = null;
            var all = Actor.All;
            for (int i = 0; i < all.Count; i++)
            {
                var a = all[i];
                if (!a.alive || a.hidden) continue;
                if (Mathf.Abs(a.transform.position.y - closedPos.y) < 2f && Util.FlatDist(a.transform.position, closedPos) < 3.3f) { opener = a; break; }
            }
            if (opener != null)
            {
                closeDelay = 1.2f;
                if (!wantOpen)
                {
                    wantOpen = true;
                    Sfx.Play(ProcAudio.DoorOpen, closedPos, 0.28f, Random.Range(0.92f, 1.08f), true, 30f);
                    opener.Burst(9f, 1.2f);
                }
            }
            else if (wantOpen)
            {
                closeDelay -= Time.deltaTime;
                if (closeDelay <= 0f)
                {
                    wantOpen = false;
                    Sfx.Play(ProcAudio.DoorClose, closedPos, 0.18f, Random.Range(0.92f, 1.08f), true, 30f);
                }
            }
            t = Mathf.MoveTowards(t, wantOpen ? 1f : 0f, Time.deltaTime / 0.9f);
            transform.position = Vector3.Lerp(closedPos, openPos, t);
        }
    }

    /// <summary>A glowing key the Survivor must collect.</summary>
    public class KeyItem : MonoBehaviour
    {
        public static readonly List<KeyItem> All = new List<KeyItem>();
        Transform pivot;
        Light glow;
        readonly List<Material> mats = new List<Material>();
        float bobT;

        public static KeyItem Create(Vector3 pos, Transform parent)
        {
            var go = new GameObject("Key");
            go.transform.SetParent(parent, false);
            go.transform.position = pos + Vector3.up * 1.0f;
            var k = go.AddComponent<KeyItem>();
            var gold = Gfx.Mat(new Color(1f, .8f, .2f), 1.5f, .6f);
            k.mats.Add(gold);
            k.pivot = new GameObject("Pivot").transform;
            k.pivot.SetParent(go.transform, false);
            var ring = Gfx.Prim(PrimitiveType.Cylinder, k.pivot, "Ring", Vector3.zero, new Vector3(.32f, .03f, .32f), gold, false);
            ring.transform.localRotation = Quaternion.Euler(90, 0, 0);
            Gfx.Box(k.pivot, "Shaft", new Vector3(0, 0, .38f), new Vector3(.07f, .07f, .5f), gold, false);
            Gfx.Box(k.pivot, "Tooth1", new Vector3(.08f, 0, .6f), new Vector3(.14f, .07f, .07f), gold, false);
            Gfx.Box(k.pivot, "Tooth2", new Vector3(.08f, 0, .47f), new Vector3(.14f, .07f, .07f), gold, false);
            var lg = new GameObject("Glow");
            lg.transform.SetParent(go.transform, false);
            k.glow = lg.AddComponent<Light>();
            k.glow.type = LightType.Point;
            k.glow.color = new Color(1f, .8f, .3f);
            k.glow.range = 4.5f;
            k.glow.intensity = 1.2f;
            k.glow.shadows = LightShadows.None;
            return k;
        }

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }

        public void SetGlow(bool on)
        {
            if (glow != null) glow.enabled = on;
            foreach (var m in mats) Gfx.SetEmission(m, on ? new Color(1f, .8f, .2f) * 1.5f : Color.black);
        }

        void Update()
        {
            bobT += Time.deltaTime;
            if (pivot != null)
            {
                pivot.Rotate(0, 80f * Time.deltaTime, 0, Space.World);
                pivot.localPosition = new Vector3(0, Mathf.Sin(bobT * 2f) * 0.08f, 0);
            }
        }

        public void Collect(Actor by)
        {
            GameManager.I.OnKeyCollected(by);
            Destroy(gameObject);
        }
    }

    /// <summary>Wardrobe the Survivor can hide in.</summary>
    public class HideSpot : MonoBehaviour
    {
        public static readonly List<HideSpot> All = new List<HideSpot>();
        public Vector3 inside, entry;
        public float yaw;
        public Actor occupant;
        public float lastChecked = -999f;     // when a Hunter bot last searched near this wardrobe
        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }
    }

    /// <summary>Floor trap that eliminates a Hunter who steps on it.</summary>
    public class Trap : MonoBehaviour
    {
        public static readonly List<Trap> All = new List<Trap>();
        public Actor owner;
        float armT = 0.8f;

        public static Trap Create(Vector3 pos, Actor owner)
        {
            var go = new GameObject("Trap");
            go.transform.position = pos + Vector3.up * 0.03f;   // pos is a floor point on the placer's own storey
            var parent = GameManager.I != null ? GameManager.I.PropsRoot : null;
            if (parent != null) go.transform.SetParent(parent, true);
            Gfx.Prim(PrimitiveType.Cylinder, go.transform, "Plate", Vector3.zero, new Vector3(.9f, .03f, .9f), Gfx.Mat(new Color(.15f, .15f, .15f), 0, .6f), false);
            Gfx.Prim(PrimitiveType.Sphere, go.transform, "Led", new Vector3(0, .08f, 0), Vector3.one * .12f, Gfx.Mat(Color.red, 3f), false);
            var t = go.AddComponent<Trap>();
            t.owner = owner;
            return t;
        }

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }

        void Update()
        {
            armT -= Time.deltaTime;
            if (armT > 0f) return;
            var all = Actor.All;
            for (int i = 0; i < all.Count; i++)
            {
                var a = all[i];
                if (a.role != Role.Hunter || !a.alive) continue;
                if (Mathf.Abs(a.transform.position.y - transform.position.y) < 1.2f && Util.FlatDist(a.transform.position, transform.position) < 0.9f)
                {
                    Sfx.Play(ProcAudio.Snap, transform.position, 1f);
                    a.Burst(10f, 1f);
                    a.Damage(100f, owner);
                    Destroy(gameObject);
                    return;
                }
            }
        }
    }
}
