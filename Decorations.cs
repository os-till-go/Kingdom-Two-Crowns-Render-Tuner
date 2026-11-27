using BepInEx.Configuration;
using BepInEx.Logging;
using UnityEngine;
using Object = UnityEngine.Object;

namespace KingdomRenderTuner;

internal sealed class Decorations
{
    private static readonly string[] HazeLayers = { "HazeFar", "HazeMid", "HazeNear" };
    private static readonly string[] DistantLayers =
    {
        "BackdropFarLayer", "BackdropNearLayer", "BackgroundMidLayer", "BackgroundMonumentLayer"
    };

    private readonly ConfigEntry<bool> hideClouds;
    private readonly ConfigEntry<bool> hideHaze;
    private readonly ConfigEntry<bool> hideDistantScenery;
    private readonly ManualLogSource log;
    private readonly Dictionary<int, Renderer> hidden = new();
    private readonly HashSet<int> selected = new();
    private readonly List<int> released = new();
    private (bool Clouds, bool Haze, bool Distant)? previous;
    private float nextRefresh;

    internal Decorations(ConfigFile config, ManualLogSource log)
    {
        this.log = log;
        hideClouds = config.Bind("Graphics", "HideClouds", false, "Hide the decorative cloud sprites.");
        hideHaze = config.Bind("Graphics", "HideAtmosphericHaze", false, "Hide the three decorative parallax haze layers.");
        hideDistantScenery = config.Bind("Graphics", "HideDistantScenery", false, "Hide decorative backdrops, hills and distant monuments.");
    }

    internal void Apply(float now)
    {
        var settings = (Clouds: hideClouds.Value, Haze: hideHaze.Value, Distant: hideDistantScenery.Value);
        bool changed = previous != settings;
        if (!changed && (now < nextRefresh || settings == (false, false, false)))
            return;

        previous = settings;
        nextRefresh = now + 3f;
        selected.Clear();

        if (settings.Clouds)
        {
            foreach (var cloud in Object.FindObjectsByType<Cloud>(FindObjectsSortMode.None))
            {
                if (cloud)
                {
                    Hide(cloud._base);
                    Hide(cloud._highlightRenderer);
                }
            }
        }

        if (settings.Haze || settings.Distant)
        {
            var level = GameObject.Find("/Level");
            if (level)
            {
                if (settings.Haze)
                    HideLayers(level.transform, HazeLayers);
                if (settings.Distant)
                    HideLayers(level.transform, DistantLayers);
            }
        }

        released.Clear();
        foreach (var (id, renderer) in hidden)
        {
            if (!renderer || !selected.Contains(id))
            {
                if (renderer)
                    renderer.forceRenderingOff = false;
                released.Add(id);
            }
        }

        foreach (int id in released)
            hidden.Remove(id);

        if (changed)
            log.LogInfo($"Decorations: clouds={settings.Clouds}, haze={settings.Haze}, distant scenery={settings.Distant}, hidden renderers={hidden.Count}.");
    }

    private void HideLayers(Transform level, string[] layers)
    {
        foreach (string name in layers)
        {
            var root = level.Find(name);
            if (!root)
                continue;

            foreach (var renderer in root.GetComponentsInChildren<Renderer>(false))
                Hide(renderer);
        }
    }

    private void Hide(Renderer renderer)
    {
        if (!renderer)
            return;

        int id = renderer.GetInstanceID();
        if (!selected.Add(id) || renderer.forceRenderingOff)
            return;

        renderer.forceRenderingOff = true;
        hidden[id] = renderer;
    }
}
