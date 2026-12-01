using UnityEngine;

namespace HuntNight
{
    /// <summary>IMGUI menus, HUD and credits screen (placeholder UI).</summary>
    public partial class GameManager
    {
        enum MenuPage { Main, Help, Credits }
        MenuPage menuPage = MenuPage.Main;
        bool testAsHunter;

        Texture2D white, vignette, texBtn, texBtnHover;
        GUIStyle sTitle, sH1, sH2, sBody, sSmall, sBtn, sCenter, sHud, sBig;
        float W, H;

        // ------------------------------------------------------------------ setup

        static Texture2D Solid(Color c)
        {
            var t = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            t.SetPixel(0, 0, c); t.Apply();
            return t;
        }

        static Texture2D MakeVignette()
        {
            const int n = 128;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x / (n - 1f) - .5f) * 2f, dy = (y / (n - 1f) - .5f) * 2f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / 1.414f;
                    float u = Mathf.Clamp01((d - .35f) / .65f);
                    t.SetPixel(x, y, new Color(1, 1, 1, u * u * (3f - 2f * u)));
                }
            t.Apply();
            return t;
        }

        void InitUI()
        {
            if (sTitle != null) return;
            white = Solid(Color.white);
            vignette = MakeVignette();
            texBtn = Solid(new Color(.07f, .07f, .08f, .9f));
            texBtnHover = Solid(new Color(.5f, .06f, .06f, .95f));
            var serif = Font.CreateDynamicFontFromOSFont(new[] { "Georgia", "Times New Roman" }, 64);

            sTitle = new GUIStyle(GUI.skin.label) { fontSize = 170, alignment = TextAnchor.MiddleCenter, font = serif, fontStyle = FontStyle.Bold };
            sH1 = new GUIStyle(GUI.skin.label) { fontSize = 70, alignment = TextAnchor.MiddleCenter, font = serif, fontStyle = FontStyle.Bold };
            sH2 = new GUIStyle(GUI.skin.label) { fontSize = 34, alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold };
            sBody = new GUIStyle(GUI.skin.label) { fontSize = 26, alignment = TextAnchor.UpperLeft, wordWrap = true, richText = true };
            sSmall = new GUIStyle(GUI.skin.label) { fontSize = 20, alignment = TextAnchor.MiddleLeft };
            sCenter = new GUIStyle(GUI.skin.label) { fontSize = 30, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            sHud = new GUIStyle(GUI.skin.label) { fontSize = 26, alignment = TextAnchor.MiddleLeft, richText = true };
            sBig = new GUIStyle(GUI.skin.label) { fontSize = 56, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            sBtn = new GUIStyle(GUI.skin.button) { fontSize = 32, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            sBtn.normal.background = texBtn; sBtn.hover.background = texBtnHover;
            sBtn.active.background = texBtnHover; sBtn.focused.background = texBtn;
            sBtn.normal.textColor = new Color(.85f, .85f, .85f);
            sBtn.hover.textColor = Color.white; sBtn.active.textColor = Color.white; sBtn.focused.textColor = Color.white;
        }

        // ------------------------------------------------------------------ helpers

        void Fill(Rect r, Color c)
        {
            var old = GUI.color; GUI.color = c; GUI.DrawTexture(r, white); GUI.color = old;
        }

        void Vig(Color c)
        {
            var old = GUI.color; GUI.color = c; GUI.DrawTexture(new Rect(0, 0, W, H), vignette); GUI.color = old;
        }

        void Label(Rect r, string t, GUIStyle s, Color c, bool shadow = true)
        {
            var old = s.normal.textColor;
            if (shadow)
            {
                s.normal.textColor = new Color(0, 0, 0, c.a);
                GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), t, s);
            }
            s.normal.textColor = c;
            GUI.Label(r, t, s);
            s.normal.textColor = old;
        }

        bool Btn(Rect r, string t) { return GUI.Button(r, t, sBtn); }

        // ------------------------------------------------------------------ main

        void OnGUI()
        {
            InitUI();
            float s = Screen.height / 1080f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            W = Screen.width / s; H = 1080f;

            switch (State)
            {
                case GameState.Menu: DrawMenu(); break;
                case GameState.Playing: DrawHUD(); break;
                case GameState.Paused: DrawHUD(); DrawPause(); break;
                case GameState.Ended: DrawHUD(); DrawEnd(); break;
            }
        }

        // ------------------------------------------------------------------ menu

        void DrawMenu()
        {
            Fill(new Rect(0, 0, W, H), new Color(0, 0, 0, .5f));
            Vig(new Color(0, 0, 0, .9f));
            switch (menuPage)
            {
                case MenuPage.Main: DrawMainMenu(); break;
                case MenuPage.Help: DrawHelp(); break;
                case MenuPage.Credits: DrawCredits(); break;
            }
            Label(new Rect(20, H - 40, 900, 30), "PLACEHOLDER BUILD  -  primitives, procedural textures & generated sound", sSmall, new Color(1, 1, 1, .35f), false);
        }

        void DrawMainMenu()
        {
            float pulse = .8f + .2f * Mathf.PerlinNoise(Time.time * 3f, 0);
            Label(new Rect(0, 90, W, 200), "HUNT NIGHT", sTitle, new Color(.75f * pulse, .04f, .04f, 1f));
            Label(new Rect(0, 270, W, 50), "A FIRST-PERSON THRILLER-HORROR", sCenter, new Color(.85f, .85f, .85f, .8f));
            Label(new Rect(0, 318, W, 40), "4 Hunters. 1 Survivor. Sunrise is 10 minutes away.", sCenter, new Color(.7f, .7f, .7f, .7f), false);

            float bw = 560, bx = (W - bw) / 2, y = 400, step = 84;
            if (Btn(new Rect(bx, y, bw, 70), "PLAY AS SURVIVOR")) StartRound(Role.Survivor);
            if (Btn(new Rect(bx, y + step, bw, 70), "PLAY AS HUNTER")) StartRound(Role.Hunter);
            if (Btn(new Rect(bx, y + step * 2, bw - 250, 70), "TEST AREA")) StartRound(testAsHunter ? Role.Hunter : Role.Survivor, true);
            if (Btn(new Rect(bx + bw - 240, y + step * 2, 240, 70), testAsHunter ? "as Hunter" : "as Survivor")) testAsHunter = !testAsHunter;
            if (Btn(new Rect(bx, y + step * 3, bw, 70), "HOW TO PLAY")) menuPage = MenuPage.Help;
            if (Btn(new Rect(bx, y + step * 4, bw, 70), "CREDITS")) menuPage = MenuPage.Credits;
            VolumeRow(40, H - 190, "SOUND", false);
            VolumeRow(40, H - 125, "MUSIC", true);
            if (Btn(new Rect(bx, y + step * 5, bw, 70), "QUIT"))
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
        }

        /// <summary>"SOUND  - 50% +" style control. SOUND = effects and ambience, MUSIC = the music tracks.</summary>
        void VolumeRow(float x, float y, string label, bool isMusic)
        {
            float v = isMusic ? Sfx.Music : Sfx.Master;
            float nv = v;
            Label(new Rect(x, y, 150, 50), label, sHud, Color.white);
            if (GUI.Button(new Rect(x + 150, y, 50, 50), "-", sBtn)) nv = v - 0.1f;
            Label(new Rect(x + 205, y, 90, 50), Mathf.RoundToInt(v * 100f) + "%", sHud, Color.white);
            if (GUI.Button(new Rect(x + 300, y, 50, 50), "+", sBtn)) nv = v + 0.1f;
            if (!Mathf.Approximately(nv, v))
            {
                nv = Mathf.Round(Mathf.Clamp01(nv) * 10f) / 10f;
                if (isMusic) Sfx.Music = nv; else Sfx.Master = nv;
            }
        }

        void DrawHelp()
        {
            Label(new Rect(0, 40, W, 90), "HOW TO PLAY", sH1, new Color(.8f, .1f, .1f));
            float cw = 780, gap = 60, x0 = (W - (cw * 2 + gap)) / 2, y = 150;
            string controls =
                "<b>CONTROLS</b>\n\n" +
                "WASD  -  walk\nShift  -  run (Hunters run faster)\nCtrl / C  -  crouch (quieter, harder to see)\nSpace  -  jump; facing a low obstacle = vault, a ledge = climb (noisy!)\nMouse  -  look\nM  -  show / hide minimap\n" +
                "E  -  interact (hold E to grab keys, hide, open main door)\n" +
                "<b>Survivor:</b>  Q  -  place trap\n<b>Hunter:</b>  Left click  -  shoot,  F  -  flashlight\nEsc  -  pause";
            string rules =
                "<b>RULES</b>\n\n" +
                "4 Hunters (guns, flashlights, night vision) hunt 1 unarmed Survivor in a dark mansion with a <b>basement, ground floor and 2nd floor</b> linked by staircases.\n\n" +
                "Survivor: collect <b>3 keys</b>, then escape through the <b>main door</b>. Hide in wardrobes, set traps. Being near Hunters raises your <b>Fear</b> - your hands shake and keys take longer to grab.\n\n" +
                "Every <b>2 minutes</b> the lights go out for <b>15 seconds</b>. Only the Hunters can see.\n\n" +
                "The round ends at <b>sunrise (10:00)</b>.\n" +
                "Survivor wins: escape, or eliminate all 4 Hunters.  Hunters win: eliminate the Survivor.";
            GUI.Label(new Rect(x0, y, cw, 760), controls, sBody);
            GUI.Label(new Rect(x0 + cw + gap, y, cw, 760), rules, sBody);
            if (Btn(new Rect((W - 360) / 2, H - 150, 360, 70), "BACK")) menuPage = MenuPage.Main;
        }

        void DrawCredits()
        {
            Label(new Rect(0, 70, W, 90), "CREDITS", sH1, new Color(.8f, .1f, .1f));
            Label(new Rect(0, 190, W, 50), "HUNT NIGHT  -  Developed by", sCenter, new Color(.8f, .8f, .8f));
            Label(new Rect(0, 240, W, 100), "TEAM KULANG", sBig, new Color(.95f, .85f, .5f));
            string[] names = { "Ethyl Grace Castillo", "Josh Roy Aljentera", "Rhea Mae Jane Almelda", "Ma. Arabella Montes" };
            for (int i = 0; i < names.Length; i++)
                Label(new Rect(0, 370 + i * 55, W, 50), names[i], sCenter, Color.white);
            Label(new Rect(W * .2f, 620, W * .6f, 120),
                "A Game Development Project Documentation Presented to the Faculty of the Information and Communications Technology Program",
                sCenter, new Color(.75f, .75f, .75f), false);
            Label(new Rect(0, 750, W, 60), "STI College Koronadal", sBig, new Color(.9f, .9f, .9f));
            string musicCredit = AudioLibrary.MusicCredit;
            if (musicCredit != null) Label(new Rect(W * .15f, 815, W * .7f, 60), musicCredit, sCenterSmall(), new Color(.7f, .7f, .7f), false);
            string sfxCredit = AudioLibrary.SfxCredit;
            if (sfxCredit != null) Label(new Rect(W * .15f, 880, W * .7f, 30), sfxCredit, sCenterSmall(), new Color(.7f, .7f, .7f), false);
            if (Btn(new Rect((W - 360) / 2, H - 150, 360, 70), "BACK")) menuPage = MenuPage.Main;
        }

        // ------------------------------------------------------------------ HUD

        void DrawHUD()
        {
            var p = Player;
            if (p == null) return;

            if (p.hidden)
            {
                Color wood = new Color(.03f, .02f, .012f, .98f);
                Fill(new Rect(0, 0, W, H / 2 - 70), wood);
                Fill(new Rect(0, H / 2 + 70, W, H / 2 - 70), wood);
                for (float x = 40; x < W; x += 140) Fill(new Rect(x, H / 2 - 70, 16, 140), new Color(.03f, .02f, .012f, .9f));
            }
            if (NightVision)
            {
                Fill(new Rect(0, 0, W, H), new Color(.1f, 1f, .2f, .10f));
                Vig(new Color(0, .08f, 0, .9f));
            }
            if (p.role == Role.Survivor && p.Fear > .05f) Vig(new Color(.5f, 0, 0, p.Fear * .8f));
            if (HitFlash > 0f) Vig(new Color(.9f, 0, 0, HitFlash));

            if (mapOn) DrawMinimap(p);

            // crosshair
            if (!p.hidden)
            {
                float cs = p.role == Role.Hunter ? 6 : 4;
                Fill(new Rect(W / 2 - cs / 2, H / 2 - cs / 2, cs, cs), new Color(1, 1, 1, .8f));
            }

            // timer
            if (TestMode)
            {
                Label(new Rect(0, 20, W, 60), "TEST AREA", sBig, new Color(.5f, 1f, .6f));
            }
            else
            {
                float left = Mathf.Max(0, RoundLength - Elapsed);
                string tt = string.Format("{0:00}:{1:00}", (int)(left / 60), (int)(left % 60));
                Label(new Rect(0, 12, W, 60), "SUNRISE IN " + tt, sBig, left < 60 ? new Color(1, .3f, .3f) : Color.white);
                if (Blackout) Label(new Rect(0, 76, W, 40), "LIGHTS OUT", sCenter, new Color(1, .2f, .2f));
                else if (NextBlackoutIn > 0 && Elapsed + NextBlackoutIn < RoundLength)
                    Label(new Rect(0, 76, W, 40), "Next blackout in " + (int)NextBlackoutIn + "s", sSmall.fontSize == 20 ? sCenterSmall() : sCenter, new Color(1, 1, 1, .5f));
            }

            // top-left objectives
            float y = 24;
            Label(new Rect(30, y, 600, 40), p.role == Role.Survivor ? "SURVIVOR" : "HUNTER", sH2, new Color(.95f, .8f, .4f)); y += 42;
            if (TestMode)
            {
                string keyline = "Keys picked up: " + KeysCollected;
                Label(new Rect(30, y, 700, 34), keyline, sHud, Color.white); y += 34;
            }
            else if (p.role == Role.Survivor)
            {
                Label(new Rect(30, y, 700, 34), "Collect 3 keys, escape by the main door", sHud, Color.white); y += 34;
                DrawKeys(30, y); y += 40;
                Label(new Rect(30, y, 700, 34), "Hunters left: " + HuntersLeft + "/4     Traps [Q]: " + p.traps, sHud, Color.white);
            }
            else
            {
                Label(new Rect(30, y, 700, 34), "Eliminate the Survivor before sunrise", sHud, Color.white); y += 34;
                Label(new Rect(30, y, 700, 34), "Survivor's keys:", sHud, Color.white); y += 34;
                DrawKeys(30, y); y += 40;
                Label(new Rect(30, y, 700, 34), "Flashlight [F]: " + (p.FlashOn ? "ON" : "OFF"), sHud, Color.white);
            }

            // bottom-left bars
            DrawBar(30, H - 90, 360, 22, p.hp / p.maxHp, new Color(.8f, .15f, .15f), "HEALTH");
            if (p.role == Role.Survivor) DrawBar(30, H - 140, 360, 22, p.Fear, Color.Lerp(new Color(.9f, .9f, .6f), new Color(.9f, .1f, .1f), p.Fear), "FEAR");

            // prompt
            if (!string.IsNullOrEmpty(p.Prompt))
            {
                Label(new Rect(0, H * .62f, W, 50), p.Prompt, sCenter, Color.white);
                if (p.HoldProgress > 0.01f)
                {
                    Fill(new Rect(W / 2 - 150, H * .62f + 55, 300, 14), new Color(0, 0, 0, .6f));
                    Fill(new Rect(W / 2 - 148, H * .62f + 57, 296 * p.HoldProgress, 10), new Color(1f, .85f, .3f));
                }
            }

            if (toastT > 0f) Label(new Rect(0, 130, W, 50), toast, sCenter, new Color(1f, .9f, .5f, Mathf.Clamp01(toastT)));

            // control hints
            if (TestMode)
                Label(new Rect(0, H - 50, W, 36), "[B] blackout   [R] reset   [T] +Hunter bot   [Y] +Survivor bot   [G] refill traps   [H] heal   [Esc] pause", sCenter, new Color(1, 1, 1, .7f), false);
            else if (Elapsed < 12f)
                Label(new Rect(0, H - 50, W, 36), "WASD move   Shift run   Ctrl crouch   Space jump/vault/climb   E interact   " + (p.role == Role.Survivor ? "Q trap" : "Click shoot   F flashlight"), sCenter, new Color(1, 1, 1, .6f), false);
        }

        // ------------------------------------------------------------------ minimap

        struct MapDot { public Vector3 pos; public Color col; public float size; }
        readonly System.Collections.Generic.List<MapDot> mapDots = new System.Collections.Generic.List<MapDot>();
        bool mapOn = true;
        float mapT;

        /// <summary>Who the map shows depends on the role: the Survivor only sees Hunters they can see or hear nearby,
        /// Hunters share team vision, and the Test Area shows everything.</summary>
        void UpdateMapDots()
        {
            mapDots.Clear();
            var p = Player;
            if (p == null) return;
            bool dark = Blackout && PlayerRole == Role.Survivor && !TestMode;
            if (dark) return;

            int pf = TestMode ? 0 : Level.FloorOf(p.transform.position.y);
            foreach (var a in Actor.All)
            {
                if (a == p || !a.alive) continue;
                if (!TestMode && Level.FloorOf(a.transform.position.y) != pf) continue;     // map shows the current floor only
                bool show = false; Color c;
                if (TestMode)
                {
                    show = true;
                    c = a is TargetDummy ? new Color(1f, .6f, .1f) : a.role == Role.Hunter ? new Color(1f, .2f, .2f) : new Color(.3f, .9f, 1f);
                }
                else if (PlayerRole == Role.Survivor)
                {
                    float d = Vector3.Distance(a.transform.position, p.transform.position);
                    show = d < 8f || (d < 25f && Util.CanSee(p.Eye, a.Chest));
                    c = new Color(1f, .2f, .2f);
                }
                else if (a.role == Role.Hunter) { show = true; c = new Color(.4f, .7f, 1f); }
                else
                {
                    c = new Color(.3f, .9f, .9f);
                    if (a.hidden) continue;
                    foreach (var h in Actor.All)
                    {
                        if (h.role != Role.Hunter || !h.alive) continue;
                        if (Vector3.Distance(h.transform.position, a.transform.position) < 22f && Util.CanSee(h.Eye, a.Chest)) { show = true; break; }
                    }
                }
                if (show) mapDots.Add(new MapDot { pos = a.transform.position, col = c, size = 9f });
            }

            // keys: Survivor sees nearby ones, test area shows all
            if (p.role == Role.Survivor || TestMode)
                foreach (var k in KeyItem.All)
                    if (k != null && (TestMode || (Level.FloorOf(k.transform.position.y - 1f) == pf && Vector3.Distance(k.transform.position, p.transform.position) < 14f)))
                        mapDots.Add(new MapDot { pos = k.transform.position, col = new Color(1f, .8f, .2f), size = 7f });
        }

        void DrawMinimap(PlayerController p)
        {
            const float size = 290f;
            var panel = new Rect(W - size - 24, 24, size, size);
            Vector3 center = TestMode ? Level.ArenaCenter : Vector3.zero;
            float ext = TestMode ? 23.5f : 25f;
            float k = size / (2f * ext);
            bool dark = Blackout && PlayerRole == Role.Survivor && !TestMode;

            Fill(new Rect(panel.x - 4, panel.y - 4, size + 8, size + 8), new Color(0, 0, 0, .75f));
            Fill(panel, new Color(.05f, .06f, .07f, .85f));

            GUI.BeginGroup(panel);
            if (dark)
            {
                Label(new Rect(0, size / 2 - 25, size, 50), "NO SIGNAL", sCenter, new Color(1f, .3f, .3f, .8f));
            }
            else
            {
                var wallCol = new Color(.62f, .64f, .7f, .95f);
                int pf = TestMode ? 0 : Level.FloorOf(p.transform.position.y);
                foreach (var mr in Level.MapRects)
                {
                    if (mr.floor != pf) continue;
                    var r = mr.r;
                    float x = (r.x - center.x + ext) * k;
                    float y = (center.z + ext - (r.y + r.height)) * k;
                    float w = r.width * k, h = r.height * k;
                    if (x + w < 0 || y + h < 0 || x > size || y > size) continue;
                    Fill(new Rect(x, y, Mathf.Max(w, 1.5f), Mathf.Max(h, 1.5f)), wallCol);
                }
                if (!TestMode && pf == 0) MapDotAt(Level.MainDoorPos, center, k, ext, new Color(.2f, 1f, .3f), 10f);
                foreach (var d in mapDots) MapDotAt(d.pos, center, k, ext, d.col, d.size);

                // player: dot + facing tick
                float px = (p.transform.position.x - center.x + ext) * k;
                float py = (center.z + ext - p.transform.position.z) * k;
                var old = GUI.matrix;
                GUIUtility.RotateAroundPivot(p.transform.eulerAngles.y, new Vector2(px, py));
                Fill(new Rect(px - 1.5f, py - 15, 3, 15), Color.white);
                GUI.matrix = old;
                Fill(new Rect(px - 6, py - 6, 12, 12), new Color(0, 0, 0, .8f));
                Fill(new Rect(px - 4.5f, py - 4.5f, 9, 9), Color.white);
            }
            GUI.EndGroup();
            string floorName = TestMode ? "TEST AREA" : Level.FloorName(Level.FloorOf(p.transform.position.y));
            Label(new Rect(panel.x, panel.yMax + 6, size, 26), floorName + "   [M] hide", sSmall, new Color(1, 1, 1, .6f), false);
        }

        void MapDotAt(Vector3 world, Vector3 center, float k, float ext, Color c, float s)
        {
            float x = (world.x - center.x + ext) * k;
            float y = (center.z + ext - world.z) * k;
            Fill(new Rect(x - s / 2 - 1, y - s / 2 - 1, s + 2, s + 2), new Color(0, 0, 0, .7f));
            Fill(new Rect(x - s / 2, y - s / 2, s, s), c);
        }

        GUIStyle sCenterSmall()
        {
            return new GUIStyle(sCenter) { fontSize = 22 };
        }

        void DrawKeys(float x, float y)
        {
            for (int i = 0; i < 3; i++)
            {
                var r = new Rect(x + i * 44, y, 34, 34);
                Fill(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), new Color(0, 0, 0, .6f));
                Fill(r, i < KeysCollected ? new Color(1f, .8f, .2f) : new Color(.2f, .2f, .2f, .8f));
            }
        }

        void DrawBar(float x, float y, float w, float h, float v, Color c, string label)
        {
            Fill(new Rect(x - 3, y - 3, w + 6, h + 6), new Color(0, 0, 0, .6f));
            Fill(new Rect(x, y, w * Mathf.Clamp01(v), h), c);
            Label(new Rect(x + w + 14, y - 6, 200, 34), label, sSmall, new Color(1, 1, 1, .8f));
        }

        void DrawPause()
        {
            Fill(new Rect(0, 0, W, H), new Color(0, 0, 0, .7f));
            Label(new Rect(0, 250, W, 120), "PAUSED", sH1, Color.white);
            float bw = 460, bx = (W - bw) / 2;
            if (Btn(new Rect(bx, 450, bw, 70), "RESUME")) Resume();
            if (Btn(new Rect(bx, 540, bw, 70), "MAIN MENU")) GoMenu();
            VolumeRow(W / 2 - 175, 650, "SOUND", false);
            VolumeRow(W / 2 - 175, 715, "MUSIC", true);
        }

        void DrawEnd()
        {
            Color tint = endResult == 1 ? new Color(.05f, .3f, .1f, .75f) : endResult == 0 ? new Color(.35f, 0, 0, .8f) : new Color(.35f, .25f, .05f, .8f);
            Fill(new Rect(0, 0, W, H), tint);
            Label(new Rect(0, 200, W, 120), endTitle, sH1, Color.white);
            Label(new Rect(W * .2f, 330, W * .6f, 130), endSub, sCenter, new Color(.9f, .9f, .9f));
            int mins = (int)(Elapsed / 60), secs = (int)(Elapsed % 60);
            Label(new Rect(0, 470, W, 40),
                "Keys collected: " + KeysCollected + "/3     Hunters eliminated: " + (4 - HuntersLeft) + "/4     Time: " + mins + ":" + secs.ToString("00"),
                sCenter, new Color(1, 1, 1, .7f), false);
            float bw = 460, bx = (W - bw) / 2;
            if (Btn(new Rect(bx, 590, bw, 70), "PLAY AGAIN")) StartRound(PlayerRole);
            if (Btn(new Rect(bx, 680, bw, 70), "MAIN MENU")) GoMenu();
        }
    }
}
