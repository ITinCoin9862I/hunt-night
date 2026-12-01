using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace HuntNight
{
    public static class Bootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            if (GameManager.I != null) return;
            // The whole game is built from code, so clear the template scene content.
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects()) Object.Destroy(go);
            new GameObject("HuntNight").AddComponent<GameManager>();
        }
    }

    /// <summary>Game flow: menu, rounds, timer, blackouts, win/lose, spawning. UI lives in GameManager.UI.cs.</summary>
    public partial class GameManager : MonoBehaviour
    {
        public static GameManager I;
        public enum GameState { Menu, Playing, Paused, Ended }

        public const float RoundLength = 600f, BlackoutEvery = 120f, BlackoutLen = 15f;

        public GameState State = GameState.Menu;
        public bool Playing { get { return State == GameState.Playing; } }
        public bool Blackout { get; private set; }
        public bool TestMode { get; private set; }
        public bool NightVision { get { return Blackout && PlayerRole == Role.Hunter && State != GameState.Menu; } }

        public Role PlayerRole = Role.Survivor;
        public PlayerController Player;
        public Camera Cam;
        public Transform PropsRoot;
        public float Elapsed, HitFlash;
        public int KeysCollected, HuntersLeft = 4;
        public float NextBlackoutIn;
        public const float HeadStart = 12f;
        /// <summary>For the first seconds of a mansion round the Hunter bots are not yet aware of the Survivor.</summary>
        public bool HuntersBlind { get { return !TestMode && PlayerRole == Role.Survivor && Elapsed < HeadStart; } }

        Transform actorsRoot;
        AudioSource music, keysMusic;
        const float MenuMusicVolume = 0.5f, KeysMusicVolume = 0.55f;
        string toast = ""; float toastT;
        string endTitle = "", endSub = ""; int endResult;
        bool warn, lastDark, lastFixtureOn = true, lightsInit;
        float menuYaw;

        void Awake()
        {
            I = this;
            Application.runInBackground = true;
            ProcAudio.Build();

            var cgo = new GameObject("Main Camera");
            cgo.tag = "MainCamera";
            cgo.transform.SetParent(transform, false);
            Cam = cgo.AddComponent<Camera>();
            cgo.AddComponent<AudioListener>();
            Cam.clearFlags = CameraClearFlags.SolidColor;
            Cam.backgroundColor = Color.black;
            Cam.fieldOfView = 75f;
            Cam.nearClipPlane = 0.04f;
            Cam.farClipPlane = 120f;

            music = gameObject.AddComponent<AudioSource>();
            music.clip = AudioLibrary.MenuMusic;
            music.loop = true;
            music.spatialBlend = 0f;
            music.volume = 0f;
            music.ignoreListenerPause = true;

            keysMusic = gameObject.AddComponent<AudioSource>();       // escape-phase theme, pauses with the game
            keysMusic.clip = AudioLibrary.AllKeysMusic;
            keysMusic.loop = true;
            keysMusic.spatialBlend = 0f;
            keysMusic.volume = 0f;

            gameObject.AddComponent<Ambience>();

            Level.Build(transform);
            actorsRoot = new GameObject("Actors").transform; actorsRoot.SetParent(transform, false);
            PropsRoot = new GameObject("Props").transform; PropsRoot.SetParent(transform, false);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.016f;
            GoMenu();
        }

        // ------------------------------------------------------------------ flow

        public void GoMenu()
        {
            ClearRound();
            Time.timeScale = 1f;
            AudioListener.pause = false;
            State = GameState.Menu;
            TestMode = false;
            Blackout = false;
            menuPage = MenuPage.Main;
            SetCursor(false);
        }

        void ClearRound()
        {
            if (Cam != null) Cam.transform.SetParent(transform, false);
            foreach (var a in new List<Actor>(Actor.All))
            {
                a.alive = false;
                a.enabled = false;
                Destroy(a.gameObject);
            }
            foreach (Transform c in actorsRoot) Destroy(c.gameObject);
            foreach (Transform c in PropsRoot) Destroy(c.gameObject);
            KeyItem.All.Clear();
            Trap.All.Clear();
            foreach (var h in HideSpot.All) h.occupant = null;
            Player = null;
        }

        public void StartRound(Role role, bool test = false)
        {
            ClearRound();
            Time.timeScale = 1f;
            AudioListener.pause = false;
            TestMode = test;
            PlayerRole = role;
            Elapsed = 0f; KeysCollected = 0; HuntersLeft = 4; HitFlash = 0f;
            toast = ""; toastT = 0f;
            Blackout = false; warn = false;
            HunterBot.ResetShared();

            if (test) SetupTest(role); else SetupMansion(role);

            Cam.fieldOfView = role == Role.Hunter ? 78f : 72f;
            State = GameState.Playing;
            SetCursor(true);
            if (test) Toast("TEST AREA - explore, shoot dummies, test AI. See controls at bottom.", 6f);
        }

        void SetupMansion(Role role)
        {
            var corners = new[] { new Vector2Int(0, 3), new Vector2Int(3, 3), new Vector2Int(3, 0) };
            var sc = corners[Random.Range(0, corners.Length)];
            Vector3 svPos = Level.Snap(Level.RoomCenter(sc.x, sc.y) + new Vector3(Random.Range(-1.5f, 1.5f), 0, Random.Range(-1.5f, 1.5f)));
            // Hunters start spread out, always far from the Survivor (at least 4 rooms of walking away).
            var far = new List<Vector2Int>();
            for (int i = 0; i < Level.N; i++)
                for (int j = 0; j < Level.N; j++)
                    if (Mathf.Abs(i - sc.x) + Mathf.Abs(j - sc.y) >= 4) far.Add(new Vector2Int(i, j));
            for (int k = far.Count - 1; k > 0; k--) { int r = Random.Range(0, k + 1); var t = far[k]; far[k] = far[r]; far[r] = t; }
            var hp = new Vector3[4];
            for (int i = 0; i < 4; i++)
            {
                var room = far[i % far.Count];
                hp[i] = Level.Snap(Level.RoomCenter(room.x, room.y) + new Vector3(Random.Range(-1.5f, 1.5f), 0, Random.Range(-1.5f, 1.5f)));
            }

            // keys: 3 rooms, spread apart
            // one key in the basement, one on the 2nd floor, one on a random floor
            var keyPos = new List<Vector3>();
            int[] keyFloors = { -1, 1, Random.Range(-1, 2) };
            foreach (int kf in keyFloors)
            {
                for (int tries = 0; tries < 40; tries++)
                {
                    int ki = Random.Range(0, Level.N), kj = Random.Range(0, Level.N);
                    if (kf == 0 && ((ki == sc.x && kj == sc.y) || (ki == Level.MainRoomI && kj == Level.MainRoomJ))) continue;
                    Vector3 kp = Level.RoomCenter(ki, kj, kf) + new Vector3(Random.Range(-1.8f, 1.8f), 0, Random.Range(-1.8f, 1.8f));
                    bool ok = true;
                    foreach (var q in keyPos)
                        if (Mathf.Abs(q.y - kp.y) < 1f && Util.FlatDist(q, kp) < 12f) ok = false;
                    if (!ok && tries < 39) continue;
                    keyPos.Add(kp);
                    break;
                }
            }
            foreach (var kp in keyPos) KeyItem.Create(kp, PropsRoot);

            if (role == Role.Survivor)
            {
                SpawnPlayer(Role.Survivor, svPos);
                for (int i = 0; i < 4; i++) SpawnHunterBot(hp[i]);
            }
            else
            {
                SpawnPlayer(Role.Hunter, hp[0]);
                for (int i = 1; i < 4; i++) SpawnHunterBot(hp[i]);
                SpawnSurvivorBot(svPos);
            }
        }

        void SetupTest(Role role)
        {
            var c = Level.ArenaCenter;
            foreach (var p in Level.TestKeys) KeyItem.Create(new Vector3(p.x, p.y, p.z) - Vector3.zero, PropsRoot);
            foreach (var p in Level.TestDummies)
            {
                var go = new GameObject("Dummy");
                go.transform.SetParent(actorsRoot, false);
                go.transform.position = p;
                go.AddComponent<TargetDummy>().Setup(p);
            }
            // a pre-placed demo trap
            Trap.Create(c + new Vector3(12f, 0, 12f), null);

            SpawnPlayer(role, Level.TestPlayerSpawn);
            if (role == Role.Survivor)
            {
                SpawnHunterBot(Level.Snap(c + new Vector3(8, 0, 8)));
                SpawnHunterBot(Level.Snap(c + new Vector3(-8, 0, 12)));
            }
            else
            {
                SpawnHunterBot(Level.Snap(c + new Vector3(8, 0, 8)));
                SpawnSurvivorBot(Level.Snap(c + new Vector3(-6, 0, 6)));
            }
        }

        void SpawnPlayer(Role role, Vector3 pos)
        {
            var go = new GameObject("Player");
            go.transform.SetParent(actorsRoot, false);
            go.transform.position = pos;
            Vector3 dir = Level.ArenaCenter + Vector3.zero - pos;
            if (!TestMode) dir = Vector3.zero - pos;
            if (dir.sqrMagnitude < 4f) dir = Random.onUnitSphere;
            float yaw = Quaternion.LookRotation(Util.Flat(dir)).eulerAngles.y;
            Player = go.AddComponent<PlayerController>();
            Player.Setup(role, pos, yaw);
            Cam.transform.SetParent(Player.camPivot, false);
            Cam.transform.localPosition = Vector3.zero;
            Cam.transform.localRotation = Quaternion.identity;
        }

        public HunterBot SpawnHunterBot(Vector3 pos)
        {
            var go = new GameObject("HunterBot");
            go.transform.SetParent(actorsRoot, false);
            go.transform.position = pos;
            var b = go.AddComponent<HunterBot>();
            b.Setup();
            return b;
        }

        public SurvivorBot SpawnSurvivorBot(Vector3 pos)
        {
            var go = new GameObject("SurvivorBot");
            go.transform.SetParent(actorsRoot, false);
            go.transform.position = pos;
            var b = go.AddComponent<SurvivorBot>();
            b.Setup();
            return b;
        }

        void EndRound(string title, string sub, int result)
        {
            if (State != GameState.Playing) return;
            State = GameState.Ended;
            endTitle = title; endSub = sub; endResult = result;
            SetCursor(false);
        }

        void Pause()
        {
            State = GameState.Paused;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            SetCursor(false);
        }

        void Resume()
        {
            State = GameState.Playing;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            SetCursor(true);
        }

        void SetCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        public void Toast(string msg, float secs = 3f) { toast = msg; toastT = secs; }

        // ------------------------------------------------------------------ events

        public void Gunshot(Vector3 pos, Actor shooter)
        {
            foreach (var a in Actor.All)
            {
                if (a == shooter || !a.alive || a.isPlayer) continue;
                if (Vector3.Distance(a.transform.position, pos) > 38f) continue;
                var hb = a as HunterBot;
                if (hb != null) { hb.Alert(pos); continue; }
                var sb = a as SurvivorBot;
                if (sb != null) sb.Alert(pos);
            }
        }

        public void OnKeyCollected(Actor by)
        {
            KeysCollected++;
            Sfx.Play(ProcAudio.Ping, by.transform.position, 1f, 1f, !by.isPlayer);
            if (by.isPlayer)
                Toast(KeysCollected >= 3 ? "All keys found - reach the main door!" : "Key collected (" + KeysCollected + "/3)");
            else Toast("The Survivor grabbed a key (" + KeysCollected + "/3)");
        }

        public void OnActorDied(Actor a, Actor killer)
        {
            if (State != GameState.Playing) return;
            if (TestMode)
            {
                if (a.isPlayer) { Toast("Eliminated - respawning...", 2f); Invoke(nameof(RestartTest), 1.5f); }
                else if (!(a is TargetDummy)) Toast((a.role == Role.Hunter ? "Hunter bot" : "Survivor bot") + " eliminated (press R to reset)");
                return;
            }
            bool playerIsSurvivor = PlayerRole == Role.Survivor;
            if (a.role == Role.Survivor)
            {
                EndRound(playerIsSurvivor ? "YOU WERE ELIMINATED" : "SURVIVOR ELIMINATED",
                    playerIsSurvivor ? "The Hunters found you before sunrise." : "The Hunters win the night.", playerIsSurvivor ? 0 : 1);
            }
            else
            {
                HuntersLeft--;
                if (a.isPlayer) EndRound("YOU WERE ELIMINATED", "The Survivor's trap got you.", 0);
                else if (HuntersLeft <= 0)
                    EndRound("ALL HUNTERS ELIMINATED", playerIsSurvivor ? "You took them all down." : "No Hunters are left standing.", playerIsSurvivor ? 1 : 0);
                else Toast("A Hunter was eliminated! " + HuntersLeft + " left");
            }
        }

        void RestartTest() { if (TestMode && State == GameState.Playing) StartRound(PlayerRole, true); }

        public void SurvivorEscaped(Actor who)
        {
            if (TestMode) { Toast("Main door is not part of the Test Area."); return; }
            bool playerIsSurvivor = PlayerRole == Role.Survivor;
            EndRound(playerIsSurvivor ? "YOU ESCAPED!" : "THE SURVIVOR ESCAPED",
                playerIsSurvivor ? "You made it out through the main door before sunrise." : "The Hunters lose - the Survivor got away.", playerIsSurvivor ? 1 : 0);
        }

        // ------------------------------------------------------------------ update

        void Update()
        {
            var kb = Keyboard.current;
            toastT -= Time.unscaledDeltaTime;
            switch (State)
            {
                case GameState.Menu:
                    menuYaw += 5f * Time.deltaTime;
                    Cam.transform.position = Level.RoomCenter(1, 1) + new Vector3(0, 1.7f, 0);
                    Cam.transform.rotation = Quaternion.Euler(4f, menuYaw, 0);
                    break;
                case GameState.Playing:
                    if (kb != null && kb.escapeKey.wasPressedThisFrame) { Pause(); break; }
                    Elapsed += Time.deltaTime;
                    HitFlash = Mathf.MoveTowards(HitFlash, 0f, Time.deltaTime * 1.5f);
                    if (TestMode) TestHotkeys(kb); else UpdateBlackout();
                    if (kb != null && kb.mKey.wasPressedThisFrame) mapOn = !mapOn;
                    mapT -= Time.deltaTime;
                    if (mapT <= 0f) { mapT = 0.2f; UpdateMapDots(); }
                    if (!TestMode && Elapsed >= RoundLength)
                        EndRound("SUNRISE", "Time ran out. The Survivor never escaped and the Hunters never found them. Both sides lose.", 2);
                    break;
                case GameState.Paused:
                    if (kb != null && kb.escapeKey.wasPressedThisFrame) Resume();
                    break;
            }
            UpdateLighting();
            UpdateMusic();
        }

        /// <summary>Menu theme fades in on the menu and out when a round starts. No music during rounds.</summary>
        void UpdateMusic()
        {
            FadeTrack(music, State == GameState.Menu ? MenuMusicVolume * Sfx.Music : 0f, 0.6f);
            // escape theme: starts when the third key is collected, fades out when the round ends
            bool escapePhase = (State == GameState.Playing || State == GameState.Paused) && KeysCollected >= 3;
            FadeTrack(keysMusic, escapePhase ? KeysMusicVolume * Sfx.Music : 0f, escapePhase ? 0.8f : 0.5f);
        }

        static void FadeTrack(AudioSource src, float target, float rate)
        {
            if (src == null || src.clip == null) return;
            if (target > 0f && !src.isPlaying && !AudioListener.pause) src.Play();
            src.volume = Mathf.MoveTowards(src.volume, target, Time.unscaledDeltaTime * rate);
            if (target <= 0f && src.volume <= 0f && src.isPlaying) src.Stop();
        }

        void TestHotkeys(Keyboard kb)
        {
            if (kb == null) return;
            var c = Level.ArenaCenter;
            if (kb.bKey.wasPressedThisFrame) SetBlackout(!Blackout);
            if (kb.rKey.wasPressedThisFrame) StartRound(PlayerRole, true);
            if (kb.tKey.wasPressedThisFrame) { SpawnHunterBot(Level.RandomPatrolPoint(true)); Toast("Spawned Hunter bot"); }
            if (kb.yKey.wasPressedThisFrame) { SpawnSurvivorBot(Level.RandomPatrolPoint(true)); Toast("Spawned Survivor bot"); }
            if (kb.gKey.wasPressedThisFrame && Player != null && Player.role == Role.Survivor) Player.traps = 4;
            if (kb.hKey.wasPressedThisFrame && Player != null) Player.hp = Player.maxHp;
        }

        void SetBlackout(bool dark)
        {
            if (dark == Blackout) return;
            Blackout = dark;
            Sfx.Play(dark ? ProcAudio.PowerDown : ProcAudio.PowerUp, Cam.transform.position, 1f, 1f, false);
            if (dark) Toast(PlayerRole == Role.Hunter ? "LIGHTS OUT - night vision on" : "LIGHTS OUT - the Hunters can see you...", 4f);
        }

        void UpdateBlackout()
        {
            int k = Mathf.FloorToInt(Elapsed / BlackoutEvery);
            bool dark = k >= 1 && Elapsed - k * BlackoutEvery < BlackoutLen;
            SetBlackout(dark);
            NextBlackoutIn = dark ? 0f : (k + 1) * BlackoutEvery - Elapsed;
            warn = !dark && NextBlackoutIn < 3f && (k + 1) * BlackoutEvery < RoundLength;
        }

        void UpdateLighting()
        {
            bool dark = State != GameState.Menu && Blackout;
            bool flick = (warn && Random.value < 0.5f) || (State == GameState.Menu && Random.value < 0.015f);
            bool fOn = !dark && !flick;
            float tm = Time.time;
            for (int i = 0; i < Level.Lights.Count; i++)
            {
                var l = Level.Lights[i];
                float f = 0.88f + 0.12f * Mathf.PerlinNoise(tm * (1.5f + i % 3), i * 3.1f);
                if (((i * 7) + (int)(tm * 4f)) % 41 == 0) f *= 0.3f;
                l.enabled = fOn;
                l.intensity = Level.LightBase[i] * f;
            }
            if (!lightsInit || fOn != lastFixtureOn)
            {
                foreach (var m in Level.FixtureMats) Gfx.SetEmission(m, fOn ? new Color(1f, .85f, .55f) * 1.6f : Color.black);
                lastFixtureOn = fOn;
            }
            foreach (var k in KeyItem.All) if (k != null) k.SetGlow(!dark);

            if (!lightsInit || dark != lastDark)
            {
                lastDark = dark;
                bool nv = dark && PlayerRole == Role.Hunter;
                RenderSettings.ambientLight = dark ? (nv ? new Color(.16f, .36f, .18f) : new Color(.004f, .004f, .005f)) : new Color(.07f, .06f, .065f);
                RenderSettings.fogColor = dark ? (nv ? new Color(.02f, .06f, .03f) : Color.black) : new Color(.02f, .015f, .015f);
                DynamicGI.UpdateEnvironment();
            }
            lightsInit = true;
        }
    }
}
