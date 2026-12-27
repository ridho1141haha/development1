using System.Collections.Generic;
using UnityEngine;

namespace Raveldis.P1.UI
{
    public enum BannerPhase
    {
        Hidden,
        FadeIn,
        Hold,
        FadeOut
    }

    /// <summary>
    /// Pengontrol state banner nama lokasi (FadeIn 350ms -> Hold 2200ms -> FadeOut 600ms, cooldown 60s).
    /// Tidak menampilkan koordinat, level rekomendasi, ataupun daftar objektif.
    /// </summary>
    public sealed class LocationBanner
    {
        private readonly HUDSettings settings;
        private readonly Dictionary<string, float> lastShownByKey = new Dictionary<string, float>(8);

        private float clock;
        private float phaseTimer;

        public BannerPhase Phase { get; private set; } = BannerPhase.Hidden;
        public string RegionTitle { get; private set; } = string.Empty;
        public string AreaSubtitle { get; private set; } = string.Empty;
        public float Alpha { get; private set; }
        public bool IsShowing => Phase != BannerPhase.Hidden;

        public LocationBanner(HUDSettings settings)
        {
            this.settings = settings ?? new HUDSettings();
        }

        public bool TryShow(string locationKey, string regionTitle, string areaSubtitle)
        {
            if (string.IsNullOrEmpty(locationKey))
                return false;

            if (lastShownByKey.TryGetValue(locationKey, out float prevTime) &&
                (clock - prevTime) < settings.BannerRepeatCooldown)
            {
                return false;
            }

            lastShownByKey[locationKey] = clock;
            RegionTitle = regionTitle;
            AreaSubtitle = areaSubtitle;
            Phase = BannerPhase.FadeIn;
            phaseTimer = 0f;
            Alpha = 0f;
            return true;
        }

        public void Tick(float dt)
        {
            if (dt <= 0f) return;
            clock += dt;

            if (Phase == BannerPhase.Hidden)
                return;

            phaseTimer += dt;
            if (Phase == BannerPhase.FadeIn)
            {
                float d = Mathf.Max(0.01f, settings.BannerFadeIn);
                Alpha = Mathf.Clamp01(phaseTimer / d);
                if (phaseTimer >= d)
                {
                    Phase = BannerPhase.Hold;
                    phaseTimer = 0f;
                    Alpha = 1f;
                }
            }
            else if (Phase == BannerPhase.Hold)
            {
                Alpha = 1f;
                if (phaseTimer >= settings.BannerHold)
                {
                    Phase = BannerPhase.FadeOut;
                    phaseTimer = 0f;
                }
            }
            else if (Phase == BannerPhase.FadeOut)
            {
                float d = Mathf.Max(0.01f, settings.BannerFadeOut);
                Alpha = 1f - Mathf.Clamp01(phaseTimer / d);
                if (phaseTimer >= d)
                {
                    Phase = BannerPhase.Hidden;
                    phaseTimer = 0f;
                    Alpha = 0f;
                }
            }
        }

        public void HideImmediate()
        {
            Phase = BannerPhase.Hidden;
            phaseTimer = 0f;
            Alpha = 0f;
        }

        public void ResetCooldowns()
        {
            lastShownByKey.Clear();
            HideImmediate();
        }
    }
}
