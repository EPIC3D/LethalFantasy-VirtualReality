using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LethalFantasyVR
{
    /// <summary>
    /// VR comfort: screen-space camera effects (motion blur, lens distortion, chromatic aberration,
    /// depth of field, panini, film grain) cause strobing double images on head turns. Turn them off in
    /// every volume profile while VR runs.
    /// </summary>
    internal sealed class VrPostFx : MonoBehaviour
    {
        float next;
        static readonly HashSet<VolumeComponent> done = new HashSet<VolumeComponent>();

        void Update()
        {
            if (!Plugin.VrActive || Time.unscaledTime < next) return;
            next = Time.unscaledTime + 2f;
            foreach (var v in FindObjectsOfType<Volume>())
            {
                var p = v.HasInstantiatedProfile() ? v.profile : v.sharedProfile;
                if (p == null) continue;
                foreach (var c in p.components)
                {
                    if (c == null || !c.active || done.Contains(c)) continue;
                    if (c is MotionBlur || c is LensDistortion || c is ChromaticAberration || c is DepthOfField || c is PaniniProjection || c is FilmGrain)
                    {
                        c.active = false;
                        done.Add(c);
                        Plugin.Log.LogInfo($"VR post FX: disabled {c.GetType().Name} in '{p.name}' ({v.name}).");
                    }
                }
            }
        }
    }
}
