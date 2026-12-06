using UnityEngine;
using UnityEngine.AI;

namespace HuntNight
{
    /// <summary>Shared NavMesh-agent logic and capsule body for AI characters.</summary>
    public abstract class BotActor : Actor
    {
        protected NavMeshAgent agent;
        protected Transform body;
        protected bool lockFacing;
        protected Vector3 faceTarget;
        float stepT;
        float destT;

        protected void InitAgent(float speed)
        {
            var rb = gameObject.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            var cap = gameObject.AddComponent<CapsuleCollider>();
            cap.height = 1.8f; cap.radius = 0.35f; cap.center = new Vector3(0, 0.9f, 0);
            agent = gameObject.AddComponent<NavMeshAgent>();
            agent.radius = 0.4f; agent.height = 1.8f; agent.speed = speed;
            agent.acceleration = 14f; agent.angularSpeed = 0f; agent.updateRotation = false;
            agent.stoppingDistance = 0.3f;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
        }

        /// <summary>Capsule body with eyes. Placeholder art.</summary>
        protected void BuildBody(Color col, Color eyes)
        {
            body = new GameObject("Body").transform;
            body.SetParent(transform, false);
            Gfx.Prim(PrimitiveType.Capsule, body, "Capsule", new Vector3(0, .9f, 0), new Vector3(.7f, .9f, .7f), Gfx.Mat(col, 0, .3f), false);
            var em = Gfx.Mat(eyes, 2.5f);
            Gfx.Prim(PrimitiveType.Sphere, body, "EyeL", new Vector3(-.13f, 1.5f, .3f), Vector3.one * .1f, em, false);
            Gfx.Prim(PrimitiveType.Sphere, body, "EyeR", new Vector3(.13f, 1.5f, .3f), Vector3.one * .1f, em, false);
        }

        protected void Dest(Vector3 p)
        {
            if (agent == null || !agent.enabled || !agent.isOnNavMesh) return;
            agent.SetDestination(Level.Snap(p));
        }

        protected void DestThrottled(Vector3 p, float every)
        {
            destT -= Time.deltaTime;
            if (destT > 0f) return;
            destT = every;
            Dest(p);
        }

        protected abstract void Think(float dt);

        protected override void Update()
        {
            base.Update();
            var gm = GameManager.I;
            if (gm == null || agent == null) return;   // gm is null after a script reload during Play mode
            if (gm.State == GameManager.GameState.Ended) { if (agent.enabled) agent.enabled = false; return; }
            if (!gm.Playing || !alive || hidden || !agent.enabled || !agent.isOnNavMesh) return;
            float dt = Time.deltaTime;

            Think(dt);

            Vector3 want = lockFacing ? Util.Flat(faceTarget - transform.position) : Util.Flat(agent.desiredVelocity);
            if (want.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(want), 360f * dt);

            float spd = agent.velocity.magnitude;
            running = spd > 4.2f;
            baseNoise = spd < 0.4f ? 0f : (running ? 14f : crouching ? 2.5f : 7f);
            if (spd > 0.5f)
            {
                stepT -= dt;
                if (stepT <= 0f)
                {
                    stepT = spd > 4f ? 0.32f : 0.52f;
                    if (Vector3.Distance(gm.Cam.transform.position, transform.position) < 32f)
                        Sfx.Play(ProcAudio.Footstep, transform.position, role == Role.Hunter ? 0.2f : 0.1f, Random.Range(.95f, 1.1f), true, 30f);
                }
            }
        }

        protected override void OnHidden(bool h, HideSpot s)
        {
            if (h)
            {
                agent.enabled = false;
                transform.position = s.inside;
                body.gameObject.SetActive(false);
            }
            else
            {
                transform.position = s.entry;
                agent.enabled = true;
                agent.Warp(s.entry);
                body.gameObject.SetActive(true);
            }
        }

        protected override void OnDeath(Actor from)
        {
            if (agent != null) agent.enabled = false;
            var cap = GetComponent<CapsuleCollider>();
            if (cap != null) cap.enabled = false;
            if (body != null) { body.localRotation = Quaternion.Euler(0, 0, 90); body.localPosition = new Vector3(0, .35f, 0); }
            Sfx.Play(ProcAudio.Thud, transform.position, 0.8f, 0.8f);
        }
    }

    // =====================================================================================


    // =====================================================================================

    public class SurvivorBot : BotActor
    {
        float trapCd, panicT, hideT, fleeT, holdT;
        HideSpot hideTarget;

        public void Setup()
        {
            role = Role.Survivor;
            maxHp = hp = 200f;
            traps = 4;
            BuildBody(new Color(.75f, .8f, .85f), new Color(.2f, .9f, 1f));
            InitAgent(3.3f);
        }

        public void Alert(Vector3 pos)
        {
            if (!alive) return;
            if (Vector3.Distance(pos, transform.position) < 30f) panicT = 4f;
        }

        protected override void OnHurt(Actor from) { panicT = 5f; }

        protected override void OnHidden(bool h, HideSpot s)
        {
            base.OnHidden(h, s);
            if (!h) { panicT = 4f; hideTarget = null; }
        }

        protected override void Think(float dt)
        {
            var gm = GameManager.I;
            trapCd -= dt; panicT -= dt;

            Actor nearest = null; float nd = 999f;
            foreach (var a in All)
                if (a.role == Role.Hunter && a.alive)
                {
                    float d = Vector3.Distance(a.transform.position, transform.position);
                    if (d < nd) { nd = d; nearest = a; }
                }

            bool threatened = nearest != null && (panicT > 0f || nd < 10f || (nd < 22f && Util.CanSee(nearest.Eye, Chest)));
            if (panicT > 0f && nearest == null) threatened = false;

            if (threatened)
            {
                crouching = false;
                holdT = 0f;
                agent.isStopped = false;
                agent.speed = 5.2f * SurvivorSpeedMult;
                if (traps > 0 && trapCd <= 0f && nd < 14f && nd > 2.5f) { PlaceTrap(); trapCd = 7f; }
                if (hideTarget == null || hideTarget.occupant != null) hideTarget = FindHideSpot(nearest.transform.position);
                if (hideTarget != null && nd > 4f)
                {
                    DestThrottled(hideTarget.entry, 0.3f);
                    if (Util.FlatDist(hideTarget.entry, transform.position) < 1.2f && Mathf.Abs(hideTarget.entry.y - transform.position.y) < 1.5f)
                    {
                        Hide(hideTarget);
                        hideT = Random.Range(8f, 12f);
                    }
                }
                else FleeFrom(nearest.transform.position, dt);
                return;
            }

            hideTarget = null;
            bool sneak = nearest != null && nd < 28f;
            crouching = sneak;
            agent.speed = (sneak ? 1.9f : 3.3f) * SurvivorSpeedMult;

            if (gm.KeysCollected < 3 || gm.TestMode)
            {
                KeyItem key = null; float kd = float.MaxValue;
                foreach (var k in KeyItem.All)
                {
                    float d = Vector3.Distance(k.transform.position, transform.position);
                    if (d < kd && (gm.TestMode == (k.transform.position.x > 100f))) { kd = d; key = k; }
                }
                if (key == null)
                {
                    // nothing to do: wander
                    if (!agent.pathPending && agent.remainingDistance < 1f) Dest(Level.RandomPatrolPoint(gm.TestMode));
                    return;
                }
                if (Util.FlatDist(key.transform.position, transform.position) < 1.5f && Mathf.Abs(key.transform.position.y - transform.position.y) < 2.6f)
                {
                    agent.isStopped = true;
                    holdT += dt;
                    if (holdT > 1.8f) { holdT = 0f; key.Collect(this); agent.isStopped = false; }
                }
                else
                {
                    holdT = 0f;
                    agent.isStopped = false;
                    DestThrottled(key.transform.position, 0.5f);
                }
            }
            else
            {
                agent.isStopped = false;
                DestThrottled(Level.MainDoorInner, 0.5f);
                if (Util.FlatDist(Level.MainDoorPos, transform.position) < 2.4f) gm.SurvivorEscaped(this);
            }
        }

        // Called from BotActor.Update only when not hidden; hidden countdown handled here.
        protected override void Update()
        {
            base.Update();
            if (hidden && alive && GameManager.I.Playing)
            {
                hideT -= Time.deltaTime;
                if (hideT <= 0f)
                {
                    float nd = 999f;
                    foreach (var a in All)
                        if (a.role == Role.Hunter && a.alive) nd = Mathf.Min(nd, Vector3.Distance(a.transform.position, transform.position));
                    if (nd > 8f) ForceUnhide();
                }
            }
        }

        HideSpot FindHideSpot(Vector3 threat)
        {
            HideSpot best = null; float bd = 9f;
            foreach (var h in HideSpot.All)
            {
                if (h.occupant != null) continue;
                float d = Vector3.Distance(h.entry, transform.position);
                if (Mathf.Abs(h.entry.y - transform.position.y) > 1.5f) continue;        // same floor only
                if (d < bd && Vector3.Distance(h.entry, threat) > 5f && (h.transform.position.x > 100f) == (transform.position.x > 100f)) { bd = d; best = h; }
            }
            return best;
        }

        void FleeFrom(Vector3 threat, float dt)
        {
            fleeT -= dt;
            if (fleeT > 0f) return;
            fleeT = 0.5f;
            Vector3 away = Util.Flat(transform.position - threat);
            if (away.sqrMagnitude < 0.01f) away = Random.onUnitSphere;
            away.y = 0f; away.Normalize();
            Vector3 best = transform.position; float bd = -1f;
            for (int k = 0; k < 6; k++)
            {
                Vector3 cand = transform.position + Quaternion.AngleAxis(Random.Range(-80f, 80f), Vector3.up) * away * Random.Range(8f, 14f);
                NavMeshHit hit;
                if (NavMesh.SamplePosition(cand, out hit, 4f, NavMesh.AllAreas))
                {
                    float dd = Vector3.Distance(hit.position, threat);
                    if (dd > bd) { bd = dd; best = hit.position; }
                }
            }
            Dest(best);
        }
    }

    // =====================================================================================

    /// <summary>Stationary capsule used for target practice in the Test Area. Respawns after being shot.</summary>
    public class TargetDummy : Actor
    {
        Transform body;
        Vector3 home;
        float reviveT;

        public void Setup(Vector3 pos)
        {
            role = Role.Survivor;
            home = pos;
            var rb = gameObject.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            var cap = gameObject.AddComponent<CapsuleCollider>();
            cap.height = 1.8f; cap.radius = 0.4f; cap.center = new Vector3(0, 0.9f, 0);
            body = new GameObject("Body").transform;
            body.SetParent(transform, false);
            Gfx.Prim(PrimitiveType.Capsule, body, "Capsule", new Vector3(0, .9f, 0), new Vector3(.8f, .9f, .8f), Gfx.Mat(new Color(.9f, .35f, .1f), 0, .2f, Gfx.Crate, 1, 1), false);
        }

        protected override void OnHurt(Actor from) { Sfx.Play(ProcAudio.Thud, transform.position, 0.5f, 1.4f); }

        protected override void OnDeath(Actor from)
        {
            body.localRotation = Quaternion.Euler(80, 0, 0);
            body.localPosition = new Vector3(0, .3f, 0);
            GetComponent<CapsuleCollider>().enabled = false;
            reviveT = 4f;
        }

        protected override void Update()
        {
            base.Update();
            if (!alive)
            {
                reviveT -= Time.deltaTime;
                if (reviveT <= 0f)
                {
                    alive = true; hp = 100f;
                    body.localRotation = Quaternion.identity;
                    body.localPosition = Vector3.zero;
                    GetComponent<CapsuleCollider>().enabled = true;
                }
            }
        }
    }
}
