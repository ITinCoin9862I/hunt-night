using System.Collections.Generic;
using UnityEngine;

namespace HuntNight
{
    /// <summary>Base class for everything that walks around: the player, Hunter bots, Survivor bots, test dummies.</summary>
    public class Actor : MonoBehaviour
    {
        public static readonly List<Actor> All = new List<Actor>();

        public Role role;
        public bool isPlayer;
        public float hp = 100f;
        public float maxHp = 100f;
        public bool alive = true;
        public bool hidden;
        public HideSpot spot;
        public bool crouching, running;
        public int traps;
        protected float baseNoise;
        float burstRadius, burstTimer;

        /// <summary>How far away this actor can currently be heard.</summary>
        public float Noise { get { return hidden ? 0f : Mathf.Max(baseNoise, burstTimer > 0f ? burstRadius : 0f); } }
        public Vector3 Chest { get { return transform.position + Vector3.up * (crouching ? 0.8f : 1.2f); } }
        public Vector3 Eye { get { return transform.position + Vector3.up * (crouching ? 1.1f : 1.6f); } }
        public float VisibilityMult { get { return hidden ? 0f : crouching ? 0.55f : running ? 1.25f : 1f; } }

        protected virtual void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        protected virtual void OnDisable() { All.Remove(this); }

        protected virtual void Update()
        {
            if (burstTimer > 0f) burstTimer -= Time.deltaTime;
        }

        public void Burst(float radius, float seconds)
        {
            if (radius >= burstRadius || burstTimer <= 0f) { burstRadius = radius; burstTimer = seconds; }
        }

        public static Actor NearestSurvivor(Vector3 from)
        {
            Actor best = null; float bd = float.MaxValue;
            for (int i = 0; i < All.Count; i++)
            {
                var a = All[i];
                if (a.role != Role.Survivor || !a.alive) continue;
                float d = (a.transform.position - from).sqrMagnitude;
                if (d < bd) { bd = d; best = a; }
            }
            return best;
        }

        public virtual void Damage(float amount, Actor from)
        {
            if (!alive) return;
            hp -= amount;
            OnHurt(from);
            if (hp <= 0f)
            {
                hp = 0f;
                alive = false;
                if (hidden) ForceUnhide();
                OnDeath(from);
                GameManager.I.OnActorDied(this, from);
            }
        }

        protected virtual void OnHurt(Actor from) { }
        protected virtual void OnDeath(Actor from) { }
        protected virtual void OnHidden(bool h, HideSpot s) { }

        public void Hide(HideSpot s)
        {
            if (hidden || !alive || s == null || s.occupant != null) return;
            hidden = true;
            spot = s;
            s.occupant = this;
            Sfx.Play(ProcAudio.Creak, s.transform.position, 0.3f, 1.1f);
            OnHidden(true, s);
        }

        public void ForceUnhide()
        {
            if (!hidden) return;
            hidden = false;
            var s = spot;
            spot = null;
            if (s != null) s.occupant = null;
            OnHidden(false, s);
        }

        public void PlaceTrap()
        {
            if (traps <= 0 || hidden) return;
            traps--;
            Trap.Create(transform.position + transform.forward * 0.9f, this);
            Burst(4f, 0.6f);
            if (isPlayer) GameManager.I.Toast("Trap armed (" + traps + " left)");
        }
    }
}
