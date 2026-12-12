using UnityEngine;

namespace GoblinRevenge.Core
{
    /// <summary>
    /// Quản lý nhạc nền sống xuyên scene (DontDestroyOnLoad):
    /// - BoardTheme khi ở Bàn cờ (<see cref="PlayBoard"/>).
    /// - CombatTheme khi vào Phòng quái, Phòng thử thách hoặc Phòng Boss (<see cref="PlayCombat"/>).
    /// Tự động crossfade theo unscaledDeltaTime và tuân theo AudioListener.pause khi PauseMenu bật.
    /// </summary>
    public static class Music
    {
        private enum TrackKind
        {
            None,
            MainMenu,
            Board,
            Combat
        }

        private class MusicRunner : MonoBehaviour
        {
            private void Update()
            {
                TickFade(Time.unscaledDeltaTime);
            }
        }

        private static AudioSource primarySource;
        private static AudioSource secondarySource;
        private static AudioSource activeSource;
        private static AudioSource fadingOutSource;
        private static MusicRunner runner;

        private static AudioClip mainMenuClip;
        private static AudioClip boardClip;
        private static AudioClip combatClip;
        private static AudioClip currentClip;
        private static TrackKind desiredTrack = TrackKind.None;
        private static bool desiredRandomStart;

        private static float volume = 0.45f;
        private static float fadeDuration = 0.45f;
        private static float fadeElapsed;
        private static float fadeOutStartVolume;
        private static bool isFading;
        private static float pendingSeekTime = -1f;
        private static AudioSource pendingSeekSource;

        /// <summary>Âm lượng nhạc nền (0–1).</summary>
        public static float Volume
        {
            get => volume;
            set
            {
                volume = Mathf.Clamp01(value);
                if (activeSource != null && activeSource.isPlaying && !isFading)
                {
                    activeSource.volume = Muted ? 0f : volume;
                }
            }
        }

        /// <summary>Tắt toàn bộ nhạc nền (ví dụ khi chạy Unit Test).</summary>
        public static bool Muted { get; set; }

        public static AudioClip MainMenuClip => mainMenuClip;
        public static AudioClip BoardClip => boardClip;
        public static AudioClip CombatClip => combatClip;

        public static void SetLibrary(AudioClip board, AudioClip combat, AudioClip mainMenu = null)
        {
            if (mainMenu != null)
            {
                mainMenuClip = mainMenu;
            }

            if (board != null)
            {
                boardClip = board;
            }

            if (combat != null)
            {
                combatClip = combat;
            }

            // Nếu trước đó cảnh đã yêu cầu phát nhạc trước khi theme được nạp, tự phát ngay khi có clip.
            if (currentClip == null && Application.isPlaying)
            {
                if (desiredTrack == TrackKind.MainMenu && mainMenuClip != null)
                {
                    Play(mainMenuClip);
                }
                else if (desiredTrack == TrackKind.Board && boardClip != null)
                {
                    Play(boardClip, randomStart: desiredRandomStart);
                }
                else if (desiredTrack == TrackKind.Combat && combatClip != null)
                {
                    Play(combatClip);
                }
            }
        }

        public static void PlayMainMenu(float fadeSeconds = 0.45f)
        {
            desiredTrack = TrackKind.MainMenu;
            desiredRandomStart = false;
            if (mainMenuClip != null)
            {
                Play(mainMenuClip, fadeSeconds, randomStart: false);
            }
        }

        public static void PlayBoard(float fadeSeconds = 0.45f, bool randomStart = true)
        {
            desiredTrack = TrackKind.Board;
            desiredRandomStart = randomStart;
            if (boardClip != null)
            {
                Play(boardClip, fadeSeconds, randomStart);
            }
        }

        public static void PlayCombat(float fadeSeconds = 0.45f)
        {
            desiredTrack = TrackKind.Combat;
            desiredRandomStart = false;
            if (combatClip != null)
            {
                Play(combatClip, fadeSeconds, randomStart: false);
            }
        }

        public static void Play(AudioClip clip, float fadeSeconds = 0.45f, bool randomStart = false)
        {
            if (Muted || clip == null || !Application.isPlaying)
            {
                return;
            }

            EnsureRunner();
            if (activeSource == null)
            {
                return;
            }

            if (currentClip == clip && activeSource.isPlaying)
            {
                return;
            }

            currentClip = clip;

            AudioSource previous = activeSource;
            AudioSource next = activeSource == primarySource ? secondarySource : primarySource;

            if (fadingOutSource != null && fadingOutSource != next && fadingOutSource.isPlaying)
            {
                fadingOutSource.Stop();
                fadingOutSource.clip = null;
            }

            activeSource = next;
            fadingOutSource = previous != null && previous.isPlaying ? previous : null;
            fadeOutStartVolume = fadingOutSource != null ? fadingOutSource.volume : 0f;

            if (clip.loadState == AudioDataLoadState.Unloaded)
            {
                clip.LoadAudioData();
            }

            activeSource.clip = clip;
            activeSource.loop = true;

            float startTime = 0f;
            if (randomStart && clip.length > 2f)
            {
                startTime = UnityEngine.Random.Range(0f, Mathf.Max(0.1f, clip.length - 1f));
            }

            if (fadeSeconds <= 0.01f)
            {
                if (fadingOutSource != null)
                {
                    fadingOutSource.Stop();
                    fadingOutSource.clip = null;
                    fadingOutSource = null;
                }

                activeSource.volume = volume;
                activeSource.Play();
                ApplyStartTime(activeSource, clip, startTime);
                isFading = false;
                return;
            }

            activeSource.volume = 0f;
            activeSource.Play();
            ApplyStartTime(activeSource, clip, startTime);
            fadeDuration = fadeSeconds;
            fadeElapsed = 0f;
            isFading = true;
        }

        private static void ApplyStartTime(AudioSource source, AudioClip clip, float startTime)
        {
            if (source == null || clip == null || startTime <= 0f)
            {
                pendingSeekSource = null;
                pendingSeekTime = -1f;
                return;
            }

            if (clip.loadState == AudioDataLoadState.Loaded)
            {
                source.time = Mathf.Clamp(startTime, 0f, Mathf.Max(0f, clip.length - 0.05f));
                pendingSeekSource = null;
                pendingSeekTime = -1f;
            }
            else
            {
                pendingSeekSource = source;
                pendingSeekTime = startTime;
            }
        }

        public static void Stop(float fadeSeconds = 0.35f)
        {
            desiredTrack = TrackKind.None;
            desiredRandomStart = false;
            pendingSeekSource = null;
            pendingSeekTime = -1f;
            currentClip = null;

            if (!Application.isPlaying || activeSource == null)
            {
                return;
            }

            if (fadeSeconds <= 0.01f)
            {
                StopSource(primarySource);
                StopSource(secondarySource);
                fadingOutSource = null;
                isFading = false;
                return;
            }

            if (fadingOutSource != null && fadingOutSource != activeSource && fadingOutSource.isPlaying)
            {
                StopSource(fadingOutSource);
            }

            fadingOutSource = activeSource.isPlaying ? activeSource : null;
            fadeOutStartVolume = fadingOutSource != null ? fadingOutSource.volume : 0f;
            fadeDuration = fadeSeconds;
            fadeElapsed = 0f;
            isFading = fadingOutSource != null;
        }

        private static void TickFade(float dt)
        {
            if (pendingSeekSource != null && pendingSeekTime > 0f
                && pendingSeekSource.clip != null && pendingSeekSource.clip.loadState == AudioDataLoadState.Loaded)
            {
                pendingSeekSource.time = Mathf.Clamp(pendingSeekTime, 0f, Mathf.Max(0f, pendingSeekSource.clip.length - 0.05f));
                pendingSeekSource = null;
                pendingSeekTime = -1f;
            }

            if (!isFading || dt <= 0f)
            {
                return;
            }

            fadeElapsed += dt;
            float t = fadeDuration > 0f ? Mathf.Clamp01(fadeElapsed / fadeDuration) : 1f;

            if (fadingOutSource != null)
            {
                fadingOutSource.volume = Mathf.Lerp(fadeOutStartVolume, 0f, t);
            }

            if (currentClip != null && activeSource != null && activeSource.isPlaying)
            {
                float targetVol = Muted ? 0f : volume;
                activeSource.volume = Mathf.Lerp(0f, targetVol, t);
            }

            if (t >= 1f)
            {
                if (fadingOutSource != null)
                {
                    StopSource(fadingOutSource);
                    fadingOutSource = null;
                }

                isFading = false;
            }
        }

        private static void StopSource(AudioSource source)
        {
            if (source == null)
            {
                return;
            }

            source.Stop();
            source.volume = 0f;
            source.clip = null;
        }

        private static void EnsureRunner()
        {
            if (runner != null && primarySource != null && secondarySource != null)
            {
                return;
            }

            var go = new GameObject("[Music]");
            Object.DontDestroyOnLoad(go);
            runner = go.AddComponent<MusicRunner>();

            primarySource = CreateMusicSource(go);
            secondarySource = CreateMusicSource(go);
            activeSource = primarySource;
        }

        private static AudioSource CreateMusicSource(GameObject owner)
        {
            AudioSource source = owner.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.ignoreListenerPause = false;
            source.volume = 0f;
            return source;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            primarySource = null;
            secondarySource = null;
            activeSource = null;
            fadingOutSource = null;
            runner = null;
            mainMenuClip = null;
            boardClip = null;
            combatClip = null;
            currentClip = null;
            desiredTrack = TrackKind.None;
            desiredRandomStart = false;
            pendingSeekSource = null;
            pendingSeekTime = -1f;
            fadeElapsed = 0f;
            fadeOutStartVolume = 0f;
            isFading = false;
        }
    }
}
