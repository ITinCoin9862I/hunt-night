using UnityEngine;
using UnityEngine.InputSystem;

namespace HuntNight
{
    /// <summary>First-person controller used for both roles. Capsule body, no visible model.</summary>
    public class PlayerController : Actor
    {
        CharacterController cc;
        public Transform camPivot;
        public float Fear;
        public string Prompt = "";
        public float HoldProgress;
        public bool FlashOn { get { return flash != null && flash.enabled; } }

        float yaw, pitch, recoil, vy, stepT, shootCd, bobT, camY = 1.6f, curH = 1.8f, muzzleT;
        Light flash, muzzle;
        AudioSource breath;
        const float Sens = 0.09f;

        public void Setup(Role r, Vector3 pos, float yawDeg)
        {
            role = r;
            isPlayer = true;
            yaw = yawDeg;
            transform.position = pos;
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            cc = gameObject.AddComponent<CharacterController>();
            cc.height = 1.8f; cc.radius = 0.35f; cc.center = new Vector3(0, 0.9f, 0); cc.stepOffset = 0.3f;

            camPivot = new GameObject("CamPivot").transform;
            camPivot.SetParent(transform, false);
            camPivot.localPosition = new Vector3(0, 1.6f, 0);

            breath = gameObject.AddComponent<AudioSource>();
            breath.clip = ProcAudio.Breath;
            breath.loop = true;
            breath.spatialBlend = 0f;
            breath.volume = 0f;
            breath.Play();

            if (r == Role.Hunter)
            {
                var fl = new GameObject("Flashlight");
                fl.transform.SetParent(camPivot, false);
                fl.transform.localPosition = new Vector3(.2f, -.1f, .2f);
                flash = fl.AddComponent<Light>();
                flash.type = LightType.Spot;
                flash.range = 24f; flash.spotAngle = 60f; flash.innerSpotAngle = 25f;
                flash.intensity = 4f; flash.color = new Color(1f, .95f, .8f);
                flash.shadows = LightShadows.Hard;

                var ml = new GameObject("Muzzle");
                ml.transform.SetParent(camPivot, false);
                ml.transform.localPosition = new Vector3(.25f, -.15f, 1f);
                muzzle = ml.AddComponent<Light>();
                muzzle.type = LightType.Point; muzzle.range = 6f; muzzle.intensity = 3f;
                muzzle.color = new Color(1f, .8f, .4f); muzzle.enabled = false;

                var steel = Gfx.Mat(new Color(.12f, .12f, .14f), 0, .6f);
                Gfx.Box(camPivot, "Gun", new Vector3(.24f, -.2f, .5f), new Vector3(.09f, .13f, .5f), steel, false);
                Gfx.Box(camPivot, "GunGrip", new Vector3(.24f, -.32f, .36f), new Vector3(.08f, .2f, .1f), steel, false);
                traps = 0;
            }
            else { traps = 4; maxHp = hp = 200f; }
        }

        protected override void Update()
        {
            base.Update();
            var gm = GameManager.I;
            if (gm == null) return;
            if (!gm.Playing || !alive)
            {
                if (breath != null) breath.volume = Mathf.MoveTowards(breath.volume, 0f, Time.unscaledDeltaTime * 2f);
                return;
            }
            var kb = Keyboard.current;
            var ms = Mouse.current;
            float dt = Time.deltaTime;

            Vector2 md = ms != null ? ms.delta.ReadValue() : Vector2.zero;
            yaw += md.x * Sens;
            pitch = Mathf.Clamp(pitch - md.y * Sens, -85f, 85f);
            if (hidden) yaw = spot.yaw + Mathf.Clamp(Mathf.DeltaAngle(spot.yaw, yaw), -55f, 55f);
            transform.rotation = Quaternion.Euler(0, yaw, 0);

            UpdateFear(dt);
            pkCd -= dt;
            if (pkActive) TickParkour(dt);
            else if (hidden) { crouching = false; running = false; baseNoise = 0f; }
            else Move(dt, kb);

            if (!pkActive)
            {
                Interact(kb, dt);
                if (!hidden && string.IsNullOrEmpty(Prompt) && pkCd <= 0f)
                {
                    ParkourPlan plan;
                    if (FindParkour(out plan)) Prompt = plan.vault ? "[Space] Vault" : "[Space] Climb";
                }
                Actions(kb, ms, dt);
            }
            ApplyCamera(dt);
        }

        // ------------------------------------------------------------------ parkour (jump / vault / climb)

        struct ParkourPlan { public bool vault; public Vector3 end; public float arc, dur; }

        bool pkActive, pkVault;
        float pkT, pkDur, pkArc, pkCd;
        Vector3 pkStart, pkEnd;
        static readonly Collider[] pkBuf = new Collider[16];

        bool PkFree(Vector3 p, float height)
        {
            int n = Physics.OverlapCapsuleNonAlloc(p + Vector3.up * 0.4f, p + Vector3.up * (height - 0.33f), 0.33f, pkBuf, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (pkBuf[i].GetComponentInParent<Actor>() == null) return false;
            return true;
        }

        /// <summary>Looks for a vaultable (low) or climbable (ledge) obstacle straight ahead.</summary>
        bool FindParkour(out ParkourPlan plan)
        {
            plan = new ParkourPlan();
            if (!cc.enabled || !cc.isGrounded) return false;
            Vector3 fwd = Util.Flat(transform.forward).normalized;
            Vector3 feet = transform.position;

            RaycastHit hit;
            if (!Physics.Raycast(feet + Vector3.up * 0.45f, fwd, out hit, 1.1f, ~0, QueryTriggerInteraction.Ignore)) return false;
            if (hit.collider.GetComponentInParent<Actor>() != null || hit.normal.y > 0.5f) return false;

            // find the top surface of the obstacle
            Vector3 probe = hit.point + fwd * 0.3f;
            probe.y = feet.y + 2.9f;
            RaycastHit top;
            if (!Physics.Raycast(probe, Vector3.down, out top, 2.95f, ~0, QueryTriggerInteraction.Ignore)) return false;
            if (top.normal.y < 0.7f) return false;
            float h = top.point.y - feet.y;
            if (h < 0.55f || h > 2.7f) return false;

            // low obstacle: try to vault to solid ground on the far side
            if (h <= 1.3f && PkFree(top.point + Vector3.up * 0.05f, 1.0f))
            {
                for (float d = 0.5f; d <= 2.8f; d += 0.2f)
                {
                    Vector3 q = hit.point + fwd * d;
                    RaycastHit g;
                    if (!Physics.Raycast(new Vector3(q.x, feet.y + h + 0.6f, q.z), Vector3.down, out g, 3f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (g.point.y > feet.y + 0.4f) continue;           // still on top of something
                    Vector3 land = new Vector3(q.x, g.point.y + 0.03f, q.z);
                    if (!PkFree(land, 1.8f)) continue;
                    plan.vault = true; plan.end = land; plan.arc = h + 0.25f; plan.dur = 0.6f;
                    return true;
                }
            }

            // otherwise climb up onto it
            Vector3 onTop = new Vector3(hit.point.x + fwd.x * 0.5f, top.point.y + 0.03f, hit.point.z + fwd.z * 0.5f);
            if (!PkFree(onTop, 1.8f)) return false;
            plan.vault = false; plan.end = onTop; plan.arc = 0f; plan.dur = 0.5f + 0.25f * h;
            return true;
        }

        /// <summary>Moves the player instantly (used for testing / respawns).</summary>
        public void Teleport(Vector3 pos, float yawDeg)
        {
            cc.enabled = false;
            transform.position = pos;
            yaw = yawDeg; pitch = 0f; vy = 0f;
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            cc.enabled = true;
            Physics.SyncTransforms();
        }

        public bool TryParkour()
        {
            ParkourPlan plan;
            if (!FindParkour(out plan)) return false;
            pkActive = true; pkT = 0f;
            pkVault = plan.vault; pkEnd = plan.end; pkArc = plan.arc; pkDur = plan.dur;
            pkStart = transform.position;
            cc.enabled = false;
            crouching = false; running = false;
            Burst(9f, 1f);
            Sfx.Play(ProcAudio.Footstep, transform.position, 0.5f, 0.7f, false);
            return true;
        }

        void TickParkour(float dt)
        {
            pkT += dt / pkDur;
            float t = Mathf.Clamp01(pkT);
            Vector3 p;
            if (pkVault)
            {
                p = Vector3.Lerp(pkStart, pkEnd, t);
                p.y += Mathf.Sin(t * Mathf.PI) * pkArc;
            }
            else
            {
                float tv = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.65f));
                float th = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.5f) / 0.5f));
                p = new Vector3(Mathf.Lerp(pkStart.x, pkEnd.x, th), Mathf.Lerp(pkStart.y, pkEnd.y, tv), Mathf.Lerp(pkStart.z, pkEnd.z, th));
            }
            transform.position = p;
            camPivot.localPosition = new Vector3(0, camY - 0.3f * Mathf.Sin(t * Mathf.PI), 0);
            if (t >= 1f)
            {
                pkActive = false;
                pkCd = 0.3f;
                transform.position = pkEnd;
                cc.enabled = true;
                vy = 0f;
                Sfx.Play(ProcAudio.Thud, transform.position, 0.35f, 1.3f, false);
            }
        }

        void UpdateFear(float dt)
        {
            if (role != Role.Survivor) { Fear = 0f; return; }
            float nd = 99f;
            foreach (var a in All)
                if (a.role == Role.Hunter && a.alive) nd = Mathf.Min(nd, Vector3.Distance(a.transform.position, transform.position));
            float tgt = Mathf.Clamp01(1f - (nd - 3f) / 14f);
            Fear = Mathf.MoveTowards(Fear, tgt, dt * (tgt > Fear ? 1.2f : 0.5f));
            // quiet: silent when calm, only faintly audible when a Hunter is really close
            breath.volume = (0.22f * Fear * Fear + (running ? 0.03f : 0f)) * Sfx.Master;
            breath.pitch = 0.95f + Fear * 0.35f;
        }

        void Move(float dt, Keyboard kb)
        {
            Vector2 inp = Vector2.zero;
            if (kb != null)
            {
                inp.x = (kb.dKey.isPressed ? 1 : 0) - (kb.aKey.isPressed ? 1 : 0);
                inp.y = (kb.wKey.isPressed ? 1 : 0) - (kb.sKey.isPressed ? 1 : 0);
            }
            crouching = kb != null && (kb.leftCtrlKey.isPressed || kb.cKey.isPressed);
            running = kb != null && kb.leftShiftKey.isPressed && !crouching && inp.y > 0.1f;
            bool hunter = role == Role.Hunter;
            float speed = crouching ? 1.9f : running ? (hunter ? 6.8f : 5.4f) : (hunter ? 3.9f : 3.4f);
            if (!hunter) speed *= SurvivorSpeedMult;

            Vector3 mv = transform.right * inp.x + transform.forward * inp.y;
            if (mv.sqrMagnitude > 1f) mv.Normalize();
            mv *= speed;
            if (cc.isGrounded && vy < 0f) vy = -2f;
            if (kb != null && kb.spaceKey.wasPressedThisFrame && cc.isGrounded && !crouching && pkCd <= 0f)
            {
                if (TryParkour()) return;      // vault / climb takes over
                vy = 5.2f;                     // plain jump
                Burst(6f, 0.5f);
            }
            vy -= 20f * dt;
            cc.Move((mv + Vector3.up * vy) * dt);

            curH = Mathf.MoveTowards(curH, crouching ? 1.1f : 1.8f, 5f * dt);
            cc.height = curH;
            cc.center = new Vector3(0, curH / 2f, 0);

            bool moving = inp.sqrMagnitude > 0.01f && cc.velocity.sqrMagnitude > 0.2f;
            baseNoise = moving ? (crouching ? 2.5f : running ? 14f : 7f) : 0f;

            if (moving)
            {
                bobT += dt * speed * 1.6f;
                stepT -= dt;
                if (stepT <= 0f)
                {
                    stepT = crouching ? 0.75f : running ? 0.33f : 0.5f;
                    Sfx.Play(ProcAudio.Footstep, transform.position, crouching ? 0.04f : running ? 0.16f : 0.09f, Random.Range(.9f, 1.1f), false);
                }
            }
            float bob = moving ? Mathf.Sin(bobT) * 0.025f : 0f;
            camY = Mathf.Lerp(camY, crouching ? 1.05f : 1.6f, 10f * dt);
            camPivot.localPosition = new Vector3(0, camY + bob, 0);
        }

        void Interact(Keyboard kb, float dt)
        {
            Prompt = "";
            if (kb == null) return;
            var gm = GameManager.I;

            if (hidden)
            {
                HoldProgress = 0f;
                Prompt = "[E] Leave hiding spot";
                if (kb.eKey.wasPressedThisFrame) ForceUnhide();
                return;
            }

            if (role == Role.Survivor)
            {
                KeyItem nearKey = null; float kd = 2.1f;
                foreach (var k in KeyItem.All)
                {
                    float d = Util.FlatDist(k.transform.position, transform.position);
                    if (d < kd && Mathf.Abs(k.transform.position.y - transform.position.y) < 2.6f) { kd = d; nearKey = k; }
                }
                if (nearKey != null)
                {
                    Prompt = "Hold [E] to grab the key" + (Fear > 0.5f ? "  (your hands are shaking...)" : "");
                    if (kb.eKey.isPressed)
                    {
                        HoldProgress += dt / 1.4f * Mathf.Lerp(1f, 0.15f, Fear);
                        if (HoldProgress >= 1f) { HoldProgress = 0f; nearKey.Collect(this); }
                    }
                    else HoldProgress = Mathf.MoveTowards(HoldProgress, 0f, dt * 2f);
                    return;
                }
                HoldProgress = 0f;

                if (!gm.TestMode && Mathf.Abs(Level.MainDoorPos.y - transform.position.y) < 2f && Util.FlatDist(Level.MainDoorPos, transform.position) < 3.2f)
                {
                    bool ready = gm.KeysCollected >= 3;
                    Prompt = ready ? "[E] Unlock the main door" : "Main door locked - " + gm.KeysCollected + "/3 keys";
                    if (ready && kb.eKey.wasPressedThisFrame) gm.SurvivorEscaped(this);
                    return;
                }
            }

            HideSpot best = null; float bd = 2.2f;
            foreach (var h in HideSpot.All)
            {
                float d = Util.FlatDist(h.entry, transform.position);
                if (Mathf.Abs(h.entry.y - transform.position.y) > 2f) continue;     // other floor
                if (d < bd && (role == Role.Hunter || h.occupant == null)) { bd = d; best = h; }
            }
            if (best != null)
            {
                if (role == Role.Survivor)
                {
                    Prompt = "[E] Hide in wardrobe";
                    if (kb.eKey.wasPressedThisFrame) Hide(best);
                }
                else
                {
                    Prompt = "[E] Check wardrobe";
                    if (kb.eKey.wasPressedThisFrame)
                    {
                        Sfx.Play(ProcAudio.Creak, best.transform.position, 0.35f, 1.1f);
                        if (best.occupant != null) { best.occupant.ForceUnhide(); gm.Toast("Found the Survivor!"); }
                        else gm.Toast("Empty.");
                    }
                }
            }
        }

        void Actions(Keyboard kb, Mouse ms, float dt)
        {
            if (kb == null) return;
            if (muzzleT > 0f) { muzzleT -= dt; if (muzzleT <= 0f && muzzle != null) muzzle.enabled = false; }
            if (role == Role.Hunter)
            {
                if (kb.fKey.wasPressedThisFrame) flash.enabled = !flash.enabled;
                shootCd -= dt;
                if (ms != null && ms.leftButton.isPressed && shootCd <= 0f) Fire();
            }
            else if (kb.qKey.wasPressedThisFrame) PlaceTrap();
        }

        void Fire()
        {
            shootCd = 0.35f;
            Vector3 origin = camPivot.position;
            Vector3 dir = (camPivot.forward + Random.insideUnitSphere * 0.006f).normalized;
            var hits = Physics.RaycastAll(origin, dir, 80f, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            Vector3 end = origin + dir * 80f;
            foreach (var h in hits)
            {
                var a = h.collider.GetComponentInParent<Actor>();
                if (a == this) continue;
                end = h.point;
                if (a != null && a.role == Role.Survivor && a.alive) a.Damage(50f, this);
                break;
            }
            Gfx.Tracer(camPivot.TransformPoint(.25f, -.15f, .9f), end);
            Sfx.Play(ProcAudio.Gunshot, transform.position, 0.9f, 1f, false);
            GameManager.I.Gunshot(transform.position, this);
            recoil += 1.6f;
            if (muzzle != null) { muzzle.enabled = true; muzzleT = 0.05f; }
        }

        void ApplyCamera(float dt)
        {
            recoil = Mathf.MoveTowards(recoil, 0f, dt * 8f);
            float sh = Fear * Fear * 1.8f;
            float t = Time.time;
            float p = pitch - recoil + (Mathf.PerlinNoise(t * 11f, 1f) - .5f) * 2f * sh;
            float yw = (Mathf.PerlinNoise(t * 13f, 2f) - .5f) * 2f * sh;
            float rl = (Mathf.PerlinNoise(t * 7f, 3f) - .5f) * 2f * sh * .7f;
            camPivot.localRotation = Quaternion.Euler(p, yw, rl);
        }

        protected override void OnHurt(Actor from)
        {
            GameManager.I.HitFlash = 1f;
            Sfx.Play(ProcAudio.Thud, transform.position, 0.9f, 1f, false);
        }

        protected override void OnHidden(bool h, HideSpot s)
        {
            cc.enabled = false;
            if (h) { transform.position = s.inside; yaw = s.yaw; }
            else
            {
                transform.position = s.entry;
                cc.enabled = true;
                Burst(5f, 0.8f);
            }
        }
    }
}
