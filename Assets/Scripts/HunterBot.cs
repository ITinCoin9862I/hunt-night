using System.Collections.Generic;
using UnityEngine;

namespace HuntNight
{
    /// <summary>
    /// Hunter AI. Patrols by sweeping the least-recently-visited rooms (the team shares what it has covered),
    /// checks wardrobes, guards the exit once the Survivor has most keys, shares sightings with teammates
    /// (some chase directly, some try to cut the Survivor off), predicts where a fleeing Survivor is heading,
    /// and when it loses them it searches the nearby wardrobes and the direction they were running.
    /// </summary>
    public class HunterBot : BotActor
    {
        enum St { Roam, Chase }
        St st = St.Roam;
        float perceiveT, shootCd, lostT, waitT, waitAfter = 2f, shareT, strafeT, markT;
        bool seeing, waiting;
        int strafeDir = 1;
        Vector3 lastKnown, lastSeenPos, svVel;
        float lastSeenTime = -99f;
        Actor target;
        Light flash;
        readonly List<Vector3> searchQueue = new List<Vector3>();
        const float InvestSpeed = 3.8f, ChaseSpeed = 5.3f, WalkSpeed = 2.7f;

        // ---- team knowledge, shared by every Hunter bot
        static readonly float[,,] visited = new float[3, Level.N, Level.N];   // when a Hunter last stood in each room (floor, i, j)

        public static void ResetShared()
        {
            for (int f = 0; f < 3; f++) for (int i = 0; i < Level.N; i++) for (int j = 0; j < Level.N; j++) visited[f, i, j] = Time.time;
        }

        public void Setup()
        {
            role = Role.Hunter;
            BuildBody(new Color(.18f, .22f, .45f), new Color(1f, .15f, .1f));
            Gfx.Box(body, "Gun", new Vector3(.3f, 1.15f, .4f), new Vector3(.08f, .1f, .5f), Gfx.Mat(new Color(.1f, .1f, .1f)), false);
            InitAgent(WalkSpeed);
            var fl = new GameObject("Flashlight");
            fl.transform.SetParent(body, false);
            fl.transform.localPosition = new Vector3(.25f, 1.4f, .35f);
            flash = fl.AddComponent<Light>();
            flash.type = LightType.Spot;
            flash.range = 20f; flash.spotAngle = 55f; flash.innerSpotAngle = 20f; flash.intensity = 4f;
            flash.color = new Color(1f, .95f, .8f);
            flash.shadows = LightShadows.None;
            perceiveT = Random.value * 0.15f;
            strafeDir = Random.value < 0.5f ? 1 : -1;
            PickPatrol();
        }

        // ------------------------------------------------------------------ alerts from outside

        /// <summary>Heard something (gunshot): go and look.</summary>
        public void Alert(Vector3 pos)
        {
            if (!alive || st == St.Chase || hidden || GameManager.I.HuntersBlind) return;
            GoTo(pos + Random.insideUnitSphere * 2f, InvestSpeed, 3f);
        }

        /// <summary>A teammate has spotted the Survivor. Half of the team heads straight there, half tries to cut them off.</summary>
        void TeamAlert(Vector3 pos, Vector3 vel)
        {
            if (!alive || st == St.Chase || hidden) return;
            Vector3 dest = pos;
            if (Random.value < 0.5f) dest = pos + Util.Flat(vel) * 3.5f;           // flank: where they are going
            searchQueue.Clear();
            QueueHideSpotsNear(pos, 2);
            GoTo(dest, ChaseSpeed * 0.9f, 2f);
        }

        void GoTo(Vector3 dest, float speed, float wait)
        {
            st = St.Roam;
            agent.speed = speed;
            waitAfter = wait;
            waiting = false;
            lockFacing = false;
            agent.isStopped = false;
            Dest(dest);
        }

        // ------------------------------------------------------------------ patrol / search

        void MarkVisited()
        {
            var p = transform.position;
            if (p.x > 100f) return;
            int i = Mathf.Clamp(Mathf.RoundToInt((p.x + 18f) / Level.S), 0, Level.N - 1);
            int j = Mathf.Clamp(Mathf.RoundToInt((p.z + 18f) / Level.S), 0, Level.N - 1);
            int f = Level.FloorOf(p.y) + 1;
            visited[f, i, j] = Time.time;
            // note wardrobes we are standing next to as checked
            foreach (var h in HideSpot.All)
                if (h != null && Mathf.Abs(h.entry.y - p.y) < 1.5f && Util.FlatDist(h.entry, p) < 2.5f) h.lastChecked = Time.time;
        }

        HideSpot PickWardrobe(bool test)
        {
            HideSpot best = null; float bs = float.MaxValue;
            foreach (var h in HideSpot.All)
            {
                if (h == null || (h.transform.position.x > 100f) != test) continue;
                if (Mathf.Abs(h.entry.y - transform.position.y) > 1.5f) continue;     // same floor
                if (Time.time - h.lastChecked < 60f) continue;
                float score = Vector3.Distance(h.entry, transform.position) + Random.value * 8f;
                if (score < bs) { bs = score; best = h; }
            }
            return best;
        }

        void QueueHideSpotsNear(Vector3 pos, int count)
        {
            var spots = new List<HideSpot>();
            foreach (var h in HideSpot.All)
                if (h != null && Mathf.Abs(h.entry.y - pos.y) < 1.5f && Util.FlatDist(h.entry, pos) < 14f && Time.time - h.lastChecked > 8f) spots.Add(h);
            spots.Sort((a, b) => Vector3.Distance(a.entry, pos).CompareTo(Vector3.Distance(b.entry, pos)));
            for (int k = 0; k < spots.Count && k < count; k++) searchQueue.Add(spots[k].entry);
        }

        void PickPatrol()
        {
            var gm = GameManager.I;
            bool test = gm.TestMode;
            float r = Random.value;

            if (test)
            {
                var w = r < 0.3f ? PickWardrobe(true) : null;
                GoTo(w != null ? w.entry : Level.RandomPatrolPoint(true), WalkSpeed, Random.Range(1f, 2.5f));
                return;
            }

            // endgame: once the Survivor holds 2+ keys, some Hunters camp the main door
            if (gm.KeysCollected >= 2 && r < 0.35f)
            {
                GoTo(Level.MainDoorInner + new Vector3(Random.Range(-3f, 3f), 0, Random.Range(0f, 4f)), WalkSpeed + 0.5f, Random.Range(3f, 6f));
                return;
            }
            // check a nearby wardrobe
            if (r < 0.3f)
            {
                var w = PickWardrobe(false);
                if (w != null) { GoTo(w.entry, WalkSpeed, 1.5f); return; }
            }
            // sometimes look where the keys are
            if (r < 0.42f && KeyItem.All.Count > 0)
            {
                var k = KeyItem.All[Random.Range(0, KeyItem.All.Count)];
                if (k != null) { GoTo(k.transform.position, WalkSpeed, Random.Range(1.5f, 3f)); return; }
            }
            // otherwise sweep the room nobody has been in for the longest time (nearer floors preferred)
            int myFloor = Level.FloorOf(transform.position.y);
            float bestScore = float.MinValue; Vector3 bestPos = Level.RandomPatrolPoint(false);
            for (int n = 0; n < 7; n++)
            {
                int f = Random.Range(-1, 2), i = Random.Range(0, Level.N), j = Random.Range(0, Level.N);
                float score = (Time.time - visited[f + 1, i, j]) - 14f * Mathf.Abs(f - myFloor) + Random.value * 6f;
                if (score > bestScore)
                {
                    bestScore = score;
                    bestPos = Level.RoomCenter(i, j, f) + new Vector3(Random.Range(-3f, 3f), 0, Random.Range(-3f, 3f));
                }
            }
            GoTo(bestPos, WalkSpeed, Random.Range(1f, 2.5f));
        }

        /// <summary>Lost the Survivor: look where they were going, and in the wardrobes nearby.</summary>
        void BeginSearch()
        {
            searchQueue.Clear();
            Vector3 heading = lastKnown + Util.Flat(svVel) * 3f;
            QueueHideSpotsNear(lastKnown, 3);
            searchQueue.Add(heading);
            Vector3 first = lastKnown + Util.Flat(svVel) * 1.5f;
            GoTo(first, InvestSpeed, 1.5f);
        }

        // ------------------------------------------------------------------ think

        protected override void Think(float dt)
        {
            flash.enabled = !GameManager.I.Blackout;
            shootCd -= dt;
            perceiveT -= dt;
            markT -= dt;
            if (markT <= 0f) { markT = 1f; MarkVisited(); }
            if (perceiveT <= 0f)
            {
                perceiveT = 0.15f;
                target = NearestSurvivor(transform.position);
                if (GameManager.I.HuntersBlind) seeing = false;      // head start for the Survivor
                else if (target != null) Perceive(target);
                else seeing = false;
            }
            if (st == St.Chase) ChaseTick(dt); else RoamTick(dt);
        }

        void Perceive(Actor sv)
        {
            Vector3 eye = transform.position + Vector3.up * 1.6f;
            Vector3 to = sv.Chest - eye;
            float d = to.magnitude;
            seeing = false;
            if (sv.hidden)
            {
                if (d < 2.3f) { sv.ForceUnhide(); seeing = true; }
            }
            else
            {
                float range = sv.VisibilityMult * (GameManager.I.Blackout ? 24f : 16f);
                if (d < 3.2f || (d < range && Vector3.Angle(transform.forward, Util.Flat(to)) < 70f))
                    seeing = Util.CanSee(eye, sv.Chest);
            }

            if (seeing)
            {
                // estimate which way the Survivor is moving
                float dtSeen = Time.time - lastSeenTime;
                if (dtSeen > 0.05f && dtSeen < 1f)
                    svVel = Vector3.Lerp(svVel, (sv.transform.position - lastSeenPos) / dtSeen, 0.5f);
                else if (dtSeen >= 1f) svVel = Vector3.zero;
                lastSeenPos = sv.transform.position;
                lastSeenTime = Time.time;

                lastKnown = sv.transform.position;
                lostT = 0f;
                if (st != St.Chase) { st = St.Chase; waiting = false; agent.isStopped = false; searchQueue.Clear(); }
                ShareSighting(sv);
            }
            else if (st == St.Roam && d < sv.Noise)
                GoTo(sv.transform.position + Random.insideUnitSphere * 2f, InvestSpeed, 2.5f);
        }

        void ShareSighting(Actor sv)
        {
            shareT -= 0.15f;
            if (shareT > 0f) return;
            shareT = 1.5f;
            foreach (var a in Actor.All)
            {
                var hb = a as HunterBot;
                if (hb == null || hb == this) continue;
                hb.TeamAlert(sv.transform.position, svVel);
            }
        }

        void RoamTick(float dt)
        {
            lockFacing = false;
            if (!waiting)
            {
                if (!agent.pathPending && agent.remainingDistance <= 1.0f)
                {
                    waiting = true; waitT = waitAfter; agent.isStopped = true;
                }
            }
            else
            {
                waitT -= dt;
                transform.Rotate(0, 55f * dt, 0);
                if (waitT <= 0f)
                {
                    waiting = false; agent.isStopped = false;
                    if (searchQueue.Count > 0)
                    {
                        var next = searchQueue[0];
                        searchQueue.RemoveAt(0);
                        GoTo(next, InvestSpeed, 1.8f);
                    }
                    else PickPatrol();
                }
            }
        }

        void ChaseTick(float dt)
        {
            if (target == null || !target.alive) { st = St.Roam; PickPatrol(); return; }
            agent.speed = ChaseSpeed;
            float d = Vector3.Distance(transform.position, target.transform.position);
            if (seeing)
            {
                lastKnown = target.transform.position;
                lockFacing = true;
                faceTarget = target.transform.position;
                if (d > 8f)
                {
                    agent.isStopped = false;
                    DestThrottled(target.transform.position + Util.Flat(svVel) * 0.5f, 0.25f);     // lead the target a little
                }
                else
                {
                    // hold position at shooting range, but keep sidestepping instead of standing still
                    agent.isStopped = true;
                    strafeT -= dt;
                    if (strafeT <= 0f) { strafeDir = -strafeDir; strafeT = Random.Range(1f, 2.2f); }
                    agent.Move(transform.right * strafeDir * 1.8f * dt);
                }
                if (shootCd <= 0f && d < 24f && Vector3.Angle(transform.forward, Util.Flat(faceTarget - transform.position)) < 25f)
                    Shoot(target, d);
            }
            else
            {
                // lost sight: run to where they would be by now, then start a proper search
                lockFacing = false;
                agent.isStopped = false;
                lostT += dt;
                DestThrottled(lastKnown + Util.Flat(svVel) * Mathf.Min(lostT, 2.5f), 0.3f);
                if (lostT > 3f) BeginSearch();
            }
        }

        void Shoot(Actor sv, float d)
        {
            shootCd = Random.Range(1.0f, 1.6f);
            Vector3 from = transform.position + Vector3.up * 1.4f + transform.forward * 0.5f;
            // Accuracy: low, worse at range, and worse against a crouching / moving target.
            float p = Mathf.Clamp(0.38f - d * 0.018f, 0.05f, 0.3f);
            if (sv.crouching) p *= 0.65f;
            if (sv.Noise > 0f) p *= 0.8f;
            bool hit = Random.value < p;
            Vector3 end = sv.Chest + (hit ? Vector3.zero : Random.insideUnitSphere * 1.5f);
            Gfx.Tracer(from, end);
            Sfx.Play(ProcAudio.Gunshot, transform.position, 0.8f, Random.Range(.9f, 1.1f));
            GameManager.I.Gunshot(transform.position, this);
            if (hit) sv.Damage(20f, this);
        }

        protected override void OnDeath(Actor from)
        {
            base.OnDeath(from);
            if (flash != null) flash.enabled = false;
        }
    }
}
