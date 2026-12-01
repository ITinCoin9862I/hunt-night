using UnityEngine;

namespace HuntNight
{
    /// <summary>
    /// Ambient sound: a constant, very quiet room tone that changes with the floor (deeper in the basement, windier upstairs),
    /// plus occasional distant events (creaks, thumps, drips, pipe clanks, wind gusts, thunder) placed around the player.
    /// None of the events use footsteps, so they are never confused with a Hunter.
    /// </summary>
    public class Ambience : MonoBehaviour
    {
        AudioSource tone;
        float eventT = 6f;

        void Awake()
        {
            tone = gameObject.AddComponent<AudioSource>();
            tone.clip = ProcAudio.Air;
            tone.loop = true;
            tone.spatialBlend = 0f;
            tone.volume = 0f;
            tone.Play();
        }

        void Update()
        {
            var gm = GameManager.I;
            if (gm == null || tone == null) return;

            bool inRound = gm.State == GameManager.GameState.Playing || gm.State == GameManager.GameState.Paused || gm.State == GameManager.GameState.Ended;
            int floor = 0;
            if (inRound && gm.Player != null && !gm.TestMode) floor = Level.FloorOf(gm.Player.transform.position.y);

            // room tone
            float baseVol = !inRound ? 0.05f : floor < 0 ? 0.11f : floor == 0 ? 0.07f : 0.09f;
            float pitch = floor < 0 ? 0.8f : floor == 0 ? 1f : 1.12f;
            tone.pitch = Mathf.Lerp(tone.pitch, pitch, Time.unscaledDeltaTime);
            tone.volume = Mathf.MoveTowards(tone.volume, baseVol * Sfx.Master, Time.unscaledDeltaTime * 0.2f);

            if (gm.State != GameManager.GameState.Playing || gm.TestMode || gm.Player == null) return;

            // random distant events
            eventT -= Time.deltaTime;
            if (eventT > 0f) return;
            eventT = Random.Range(7f, 16f);
            PlayEvent(floor);
        }

        /// <summary>Fire one random ambient event right now (used for testing).</summary>
        public void TriggerEvent()
        {
            var gm = GameManager.I;
            if (gm == null || gm.Player == null) return;
            PlayEvent(Level.FloorOf(gm.Player.transform.position.y));
        }

        void PlayEvent(int floor)
        {
            var p = GameManager.I.Player.transform.position;
            float r = Random.value;

            // a distant source around the player, sometimes on the floor above or below
            Vector2 dir = Random.insideUnitCircle.normalized;
            float dist = Random.Range(9f, 22f);
            int yo = Random.value < 0.35f ? (Random.value < 0.5f ? 1 : -1) : 0;
            if (floor + yo < -1 || floor + yo > 1) yo = 0;
            Vector3 pos = p + new Vector3(dir.x * dist, yo * Level.FloorH, dir.y * dist);

            // weights per floor: drip, clank, creak, thump, wind, rumble
            float[] w = floor < 0 ? new[] { .35f, .25f, .15f, .15f, 0f, .10f }
                      : floor == 0 ? new[] { .10f, .10f, .30f, .20f, .20f, .10f }
                      : new[] { .05f, .10f, .30f, .20f, .30f, .05f };
            int pick = 0; float acc = 0;
            for (int i = 0; i < w.Length; i++) { acc += w[i]; if (r <= acc) { pick = i; break; } pick = i; }

            switch (pick)
            {
                case 0: Sfx.Play(ProcAudio.Drip, pos, 0.35f, Random.Range(0.8f, 1.2f), true, 30f); break;
                case 1:
                    var metal = AudioLibrary.SfxSet("metal");
                    if (metal.Length > 0) Sfx.Play(metal[Random.Range(0, metal.Length)], pos, 0.25f, Random.Range(0.6f, 0.8f), true, 35f);
                    break;
                case 2: Sfx.Play(ProcAudio.Creak, pos, 0.2f, Random.Range(0.6f, 0.8f), true, 35f); break;
                case 3: Sfx.Play(ProcAudio.Thud, pos, 0.35f, Random.Range(0.5f, 0.7f), true, 35f); break;
                case 4: Sfx.Play(ProcAudio.Wind, p, 0.3f, Random.Range(0.85f, 1.1f), false); break;
                default: Sfx.Play(ProcAudio.Rumble, p, 0.35f, Random.Range(0.8f, 1f), false); break;
            }
        }
    }
}
