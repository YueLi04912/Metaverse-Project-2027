using System.Collections;
using UnityEngine;

namespace QingmingTransitionDemo
{
    /// <summary>
    /// Safely manages 2D scroll BGM, brush-dip SFX, resolve-seal SFX, and 3D spatialized ambience
    /// (river & crowd). Gracefully skips any source with no AudioClip assigned (zero NullReferenceException).
    /// </summary>
    public class AudioCrossfadeController : MonoBehaviour
    {
        private const float MaxFrameDt = 1f / 30f;

        [Header("2D 音频槽位（留空会自动跳过，不报错）")]
        [SerializeField] private AudioSource scrollBgmSource;
        [SerializeField] private AudioSource brushDipSfxSource;
        [SerializeField] private AudioSource resolveSealSfxSource;

        [Header("3D 环境音频槽位（Spatial Blend = 1）")]
        [SerializeField] private AudioSource riverAmbience3DSource;
        [SerializeField] private AudioSource crowdAmbience3DSource;

        [Header("基础音量上限")]
        [Range(0f, 1f)] [SerializeField] private float scrollBgmMaxVolume = 0.65f;
        [Range(0f, 1f)] [SerializeField] private float river3DMaxVolume = 0.85f;
        [Range(0f, 1f)] [SerializeField] private float crowd3DMaxVolume = 0.75f;

        private Coroutine ambienceFadeRoutine;
        private Coroutine bgmFadeRoutine;
        private float current3DNormalized;
        private float currentBgmNormalized = 1f;

        private void Awake()
        {
            ConfigureAudioDefaults();
            ResetTo2DState();
        }

        private void ConfigureAudioDefaults()
        {
            if (scrollBgmSource != null)
            {
                scrollBgmSource.spatialBlend = 0f;
                scrollBgmSource.loop = true;
            }
            if (brushDipSfxSource != null)
            {
                brushDipSfxSource.spatialBlend = 0f;
                brushDipSfxSource.playOnAwake = false;
                brushDipSfxSource.loop = false;
            }
            if (resolveSealSfxSource != null)
            {
                resolveSealSfxSource.spatialBlend = 0f;
                resolveSealSfxSource.playOnAwake = false;
                resolveSealSfxSource.loop = false;
            }
            if (riverAmbience3DSource != null)
            {
                riverAmbience3DSource.spatialBlend = 1f;
                riverAmbience3DSource.loop = true;
            }
            if (crowdAmbience3DSource != null)
            {
                crowdAmbience3DSource.spatialBlend = 1f;
                crowdAmbience3DSource.loop = true;
            }
        }

        public void ApplyClipOverrides(AudioClip bgm, AudioClip brush, AudioClip seal, AudioClip river3D, AudioClip crowd3D)
        {
            if (scrollBgmSource != null && bgm != null) scrollBgmSource.clip = bgm;
            if (brushDipSfxSource != null && brush != null) brushDipSfxSource.clip = brush;
            if (resolveSealSfxSource != null && seal != null) resolveSealSfxSource.clip = seal;
            if (riverAmbience3DSource != null && river3D != null) riverAmbience3DSource.clip = river3D;
            if (crowdAmbience3DSource != null && crowd3D != null) crowdAmbience3DSource.clip = crowd3D;
            ConfigureAudioDefaults();
        }

        public void ResetTo2DState()
        {
            StopAllFadeCoroutines();
            Set3DAmbienceNormalized(0f);
            Set3DSpatialSourcesEnabled(false);
            currentBgmNormalized = 1f;
            if (IsPlayable(scrollBgmSource))
            {
                scrollBgmSource.volume = scrollBgmMaxVolume;
                if (!scrollBgmSource.isPlaying)
                {
                    scrollBgmSource.Play();
                }
            }
        }

        public void Set3DSpatialSourcesEnabled(bool enabledState)
        {
            if (riverAmbience3DSource != null)
            {
                if (!enabledState)
                {
                    if (riverAmbience3DSource.isPlaying) riverAmbience3DSource.Stop();
                    riverAmbience3DSource.volume = 0f;
                }
                riverAmbience3DSource.enabled = enabledState;
            }
            if (crowdAmbience3DSource != null)
            {
                if (!enabledState)
                {
                    if (crowdAmbience3DSource.isPlaying) crowdAmbience3DSource.Stop();
                    crowdAmbience3DSource.volume = 0f;
                }
                crowdAmbience3DSource.enabled = enabledState;
            }
        }

        public void StopAllAudio()
        {
            StopAllFadeCoroutines();
            current3DNormalized = 0f;
            currentBgmNormalized = 0f;

            AudioSource[] all =
            {
                scrollBgmSource,
                brushDipSfxSource,
                resolveSealSfxSource,
                riverAmbience3DSource,
                crowdAmbience3DSource
            };
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null)
                {
                    all[i].Stop();
                    all[i].volume = 0f;
                }
            }
        }

        public void PlayBrushDip()
        {
            if (IsPlayable(brushDipSfxSource))
            {
                brushDipSfxSource.PlayOneShot(brushDipSfxSource.clip);
            }
        }

        public void PlayResolveSeal()
        {
            if (IsPlayable(resolveSealSfxSource))
            {
                resolveSealSfxSource.PlayOneShot(resolveSealSfxSource.clip);
            }
        }

        public void Set3DAmbienceNormalized(float normalized)
        {
            current3DNormalized = Mathf.Clamp01(normalized);

            if (IsPlayable(riverAmbience3DSource))
            {
                riverAmbience3DSource.volume = river3DMaxVolume * current3DNormalized;
                if (current3DNormalized > 0.001f && !riverAmbience3DSource.isPlaying)
                {
                    riverAmbience3DSource.Play();
                }
                else if (current3DNormalized <= 0.001f && riverAmbience3DSource.isPlaying)
                {
                    riverAmbience3DSource.Stop();
                }
            }

            if (IsPlayable(crowdAmbience3DSource))
            {
                crowdAmbience3DSource.volume = crowd3DMaxVolume * current3DNormalized;
                if (current3DNormalized > 0.001f && !crowdAmbience3DSource.isPlaying)
                {
                    crowdAmbience3DSource.Play();
                }
                else if (current3DNormalized <= 0.001f && crowdAmbience3DSource.isPlaying)
                {
                    crowdAmbience3DSource.Stop();
                }
            }
        }

        public void Fade3DAmbience(float targetNormalized, float duration)
        {
            if (ambienceFadeRoutine != null)
            {
                StopCoroutine(ambienceFadeRoutine);
            }
            ambienceFadeRoutine = StartCoroutine(Fade3DRoutine(Mathf.Clamp01(targetNormalized), Mathf.Max(0.01f, duration)));
        }

        public void FadeScrollBgm(float targetNormalized, float duration)
        {
            if (bgmFadeRoutine != null)
            {
                StopCoroutine(bgmFadeRoutine);
            }
            bgmFadeRoutine = StartCoroutine(FadeBgmRoutine(Mathf.Clamp01(targetNormalized), Mathf.Max(0.01f, duration)));
        }

        private IEnumerator Fade3DRoutine(float target, float duration)
        {
            float start = current3DNormalized;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Mathf.Min(Time.unscaledDeltaTime, MaxFrameDt);
                float t = Mathf.Clamp01(elapsed / duration);
                Set3DAmbienceNormalized(Mathf.Lerp(start, target, t));
                yield return null;
            }
            Set3DAmbienceNormalized(target);
            ambienceFadeRoutine = null;
        }

        private IEnumerator FadeBgmRoutine(float target, float duration)
        {
            float start = currentBgmNormalized;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Mathf.Min(Time.unscaledDeltaTime, MaxFrameDt);
                float t = Mathf.Clamp01(elapsed / duration);
                currentBgmNormalized = Mathf.Lerp(start, target, t);
                if (IsPlayable(scrollBgmSource))
                {
                    scrollBgmSource.volume = scrollBgmMaxVolume * currentBgmNormalized;
                    if (currentBgmNormalized > 0.001f && !scrollBgmSource.isPlaying)
                    {
                        scrollBgmSource.Play();
                    }
                }
                yield return null;
            }
            currentBgmNormalized = target;
            if (IsPlayable(scrollBgmSource))
            {
                scrollBgmSource.volume = scrollBgmMaxVolume * target;
            }
            bgmFadeRoutine = null;
        }

        private void StopAllFadeCoroutines()
        {
            if (ambienceFadeRoutine != null)
            {
                StopCoroutine(ambienceFadeRoutine);
                ambienceFadeRoutine = null;
            }
            if (bgmFadeRoutine != null)
            {
                StopCoroutine(bgmFadeRoutine);
                bgmFadeRoutine = null;
            }
        }

        private static bool IsPlayable(AudioSource source)
        {
            return source != null && source.clip != null;
        }
    }
}
