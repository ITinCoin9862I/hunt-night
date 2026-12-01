using UnityEngine;

namespace HuntNight
{
    /// <summary>
    /// Central place for audio assets. Drop files into Assets/Resources/Audio/... and they are picked up automatically:
    ///   Audio/Music/evening_of_chaos   - main menu theme (Kevin MacLeod, CC BY 4.0)
    ///   Audio/Sfx/<name>               - optional replacements for the generated placeholder sounds
    ///                                    (footstep, creak, breath, shot, snap, ping, thud, powerdown, powerup)
    /// Anything that is missing simply falls back to the generated placeholder (or silence for music).
    /// </summary>
    public static class AudioLibrary
    {
        public struct Track
        {
            public string path, title, artist, source, license, licenseUrl;
        }

        public static readonly Track MenuTheme = new Track
        {
            path = "Audio/Music/evening_of_chaos",
            title = "Evening of Chaos",
            artist = "Kevin MacLeod",
            source = "incompetech.com",
            license = "Creative Commons: By Attribution 4.0 License",
            licenseUrl = "creativecommons.org/licenses/by/4.0/",
        };

        /// <summary>Plays once every key has been collected (the escape phase).</summary>
        public static readonly Track AllKeysTheme = new Track
        {
            path = "Audio/Music/volatile_reaction",
            title = "Volatile Reaction",
            artist = "Kevin MacLeod",
            source = "incompetech.com",
            license = "Creative Commons: By Attribution 4.0 License",
            licenseUrl = "creativecommons.org/licenses/by/4.0/",
        };

        static AudioClip menuClip, allKeysClip;
        static bool menuTried, allKeysTried;

        public static AudioClip AllKeysMusic
        {
            get
            {
                if (!allKeysTried) { allKeysTried = true; allKeysClip = Resources.Load<AudioClip>(AllKeysTheme.path); }
                return allKeysClip;
            }
        }

        public static AudioClip MenuMusic
        {
            get
            {
                if (!menuTried) { menuTried = true; menuClip = Resources.Load<AudioClip>(MenuTheme.path); }
                return menuClip;
            }
        }

        /// <summary>Attribution text required by the CC BY license for the music in the project. Null if there is none.</summary>
        public static string MusicCredit
        {
            get
            {
                string titles = "";
                if (MenuMusic != null) titles += "\"" + MenuTheme.title + "\"";
                if (AllKeysMusic != null) titles += (titles.Length > 0 ? " and " : "") + "\"" + AllKeysTheme.title + "\"";
                if (titles.Length == 0) return null;
                return "Music: " + titles + " by " + MenuTheme.artist + " (" + MenuTheme.source + ")\n"
                     + "Licensed under " + MenuTheme.license + " (" + MenuTheme.licenseUrl + ")";
            }
        }

        /// <summary>All clips in a folder under Resources/Audio/Sfx (e.g. "footstep"); empty if none.</summary>
        public static AudioClip[] SfxSet(string folder)
        {
            var set = Resources.LoadAll<AudioClip>("Audio/Sfx/" + folder);
            return set ?? new AudioClip[0];
        }

        /// <summary>Credit for the recorded sound effects, shown only when they are present in the project.</summary>
        public static string SfxCredit
        {
            get
            {
                return SfxSet("footstep").Length > 0
                    ? "Footstep and door sounds: \"RPG sounds\" by Kenney (kenney.nl), CC0 (public domain)"
                    : null;
            }
        }

        /// <summary>A sound-effect replacement from Resources/Audio/Sfx, or the generated fallback.</summary>
        public static AudioClip Sfx(string name, AudioClip fallback)
        {
            var o = Resources.Load<AudioClip>("Audio/Sfx/" + name);
            return o != null ? o : fallback;
        }
    }
}
