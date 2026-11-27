using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using UnityEngine;

namespace KingdomRenderTuner;

[BepInPlugin(Id, "Kingdom Render Tuner", "0.4.0")]
public sealed class Plugin : BasePlugin
{
    private const string Id = "toys.kingdomrendertuner";

    public override void Load()
    {
        var disableReflections = Config.Bind("Graphics", "DisableWaterReflections", true,
            "Skip the game's water reflection pass.");
        var disableShadows = Config.Bind("Graphics", "DisableShadows", false,
            "Skip the game's shadow pass. This changes scene lighting.");
        var disableEmissive = Config.Bind("Graphics", "DisableEmissiveEffects", false,
            "Skip the game's emissive effects. This changes glowing objects and local lighting.");
        var frameRateLimit = Config.Bind("Graphics", "FrameRateLimit", 60,
            new ConfigDescription(
                "Maximum rendered frames per second. 0 leaves the game's FPS and VSync settings in control.",
                new AcceptableValueRange<int>(0, 360)));
        var backgroundFrameRateLimit = Config.Bind("Graphics", "BackgroundFrameRateLimit", 0,
            new ConfigDescription(
                "Maximum rendered frames per second while the game window is unfocused. 0 uses the foreground limit.",
                new AcceptableValueRange<int>(0, 360)));
        var logFrameRate = Config.Bind("Diagnostics", "LogFrameRate", false,
            "Log measured Unity FPS, the current resolution, and window focus every five seconds.");

        AddComponent<RenderTuner>().Initialize(Config, Log, disableReflections, disableShadows,
            disableEmissive, frameRateLimit, backgroundFrameRateLimit, logFrameRate);
    }
}

public sealed class RenderTuner : MonoBehaviour
{
    private ManualLogSource log;
    private ConfigFile config;
    private ConfigEntry<bool> disableReflections;
    private ConfigEntry<bool> disableShadows;
    private ConfigEntry<bool> disableEmissive;
    private ConfigEntry<int> frameRateLimit;
    private ConfigEntry<int> backgroundFrameRateLimit;
    private ConfigEntry<bool> logFrameRate;
    private Decorations decorations;
    private DateTime configWriteTime;
    private float nextCheck;
    private int lastRenderingId;
    private bool? originalReflections;
    private bool? originalShadows;
    private bool? originalEmissive;
    private int? originalTargetRate;
    private int originalVSync;
    private int appliedLimit;
    private float sampleStart;
    private int sampleFrame;

    public RenderTuner(IntPtr pointer) : base(pointer) { }

    [Il2CppInterop.Runtime.Attributes.HideFromIl2Cpp]
    internal void Initialize(ConfigFile settings, ManualLogSource logger, ConfigEntry<bool> reflections,
        ConfigEntry<bool> shadows, ConfigEntry<bool> emissive, ConfigEntry<int> limit,
        ConfigEntry<int> backgroundLimit, ConfigEntry<bool> diagnostics)
    {
        config = settings;
        log = logger;
        disableReflections = reflections;
        disableShadows = shadows;
        disableEmissive = emissive;
        frameRateLimit = limit;
        backgroundFrameRateLimit = backgroundLimit;
        logFrameRate = diagnostics;
        decorations = new Decorations(settings, logger);
        configWriteTime = File.GetLastWriteTimeUtc(config.ConfigFilePath);
        LogConfiguration();
    }

    private void LateUpdate()
    {
        float now = Time.unscaledTime;
        if (now < nextCheck)
            return;

        nextCheck = now + 1f;
        ReloadConfigurationIfChanged();
        ApplyFrameRateLimit();
        ApplyRenderSettings();
        decorations.Apply(now);

        if (!logFrameRate.Value || sampleStart == 0f)
        {
            sampleStart = now;
            sampleFrame = Time.frameCount;
        }
        else if (now - sampleStart >= 5f)
        {
            float fps = (Time.frameCount - sampleFrame) / (now - sampleStart);
            log.LogInfo($"Performance sample: {fps:F1} FPS at {Screen.width}x{Screen.height} (focused={Application.isFocused}).");
            sampleStart = now;
            sampleFrame = Time.frameCount;
        }
    }

    private void ReloadConfigurationIfChanged()
    {
        DateTime writeTime = File.GetLastWriteTimeUtc(config.ConfigFilePath);
        if (writeTime <= configWriteTime)
            return;

        bool saveOnChange = config.SaveOnConfigSet;
        config.SaveOnConfigSet = false;
        try
        {
            config.Reload();
            configWriteTime = writeTime;
            sampleStart = 0f;
            LogConfiguration();
        }
        catch (IOException)
        {
            // Some editors briefly lock or replace the configuration file when saving.
        }
        finally
        {
            config.SaveOnConfigSet = saveOnChange;
        }
    }

    private void LogConfiguration()
    {
        log.LogInfo($"Graphics config: water reflections disabled={disableReflections.Value}, shadows disabled={disableShadows.Value}, emissive effects disabled={disableEmissive.Value}, FPS cap={frameRateLimit.Value}, background FPS cap={backgroundFrameRateLimit.Value}.");
    }

    private void ApplyFrameRateLimit()
    {
        int limit = frameRateLimit.Value;
        int backgroundLimit = backgroundFrameRateLimit.Value;
        if (!Application.isFocused && backgroundLimit > 0)
            limit = limit == 0 ? backgroundLimit : Math.Min(limit, backgroundLimit);

        if (limit != appliedLimit && originalTargetRate.HasValue)
        {
            if (QualitySettings.vSyncCount == 0 && Application.targetFrameRate == appliedLimit)
            {
                Application.targetFrameRate = originalTargetRate.Value;
                QualitySettings.vSyncCount = originalVSync;
            }

            originalTargetRate = null;
        }

        appliedLimit = limit;
        if (limit == 0)
            return;

        int vSync = QualitySettings.vSyncCount;
        int targetRate = Application.targetFrameRate;
        if (vSync > 0)
        {
            double fpsWithVSync = Screen.currentResolution.refreshRateRatio.value / vSync;
            if (fpsWithVSync > 0 && fpsWithVSync <= limit)
                return;
        }
        else if (targetRate > 0 && targetRate <= limit)
        {
            return;
        }

        if (!originalTargetRate.HasValue)
        {
            originalTargetRate = targetRate;
            originalVSync = vSync;
        }

        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = limit;
    }

    private void ApplyRenderSettings()
    {
        var rendering = KingdomRenderPipeline._rendering;
        if (!rendering)
            return;

        int renderingId = rendering.GetInstanceID();
        if (renderingId != lastRenderingId)
        {
            lastRenderingId = renderingId;
            originalReflections = originalShadows = originalEmissive = null;
        }

        bool reflections = rendering.renderReflections;
        bool shadows = rendering.renderShadows;
        bool emissive = rendering.renderEmissive;
        bool wantedReflections = ResolveEffect(reflections, disableReflections.Value, ref originalReflections);
        bool wantedShadows = ResolveEffect(shadows, disableShadows.Value, ref originalShadows);
        bool wantedEmissive = ResolveEffect(emissive, disableEmissive.Value, ref originalEmissive);

        if (reflections != wantedReflections)
            rendering.renderReflections = wantedReflections;
        if (shadows != wantedShadows)
            rendering.renderShadows = wantedShadows;
        if (emissive != wantedEmissive)
            rendering.renderEmissive = wantedEmissive;

        if (reflections != wantedReflections || shadows != wantedShadows || emissive != wantedEmissive)
            log.LogInfo($"Renderer '{rendering.name}': reflections={wantedReflections}, shadows={wantedShadows}, emissive={wantedEmissive}.");
    }

    private static bool ResolveEffect(bool current, bool disabled, ref bool? original)
    {
        if (disabled)
        {
            original ??= current;
            return false;
        }

        bool restored = original ?? current;
        original = null;
        return restored;
    }
}
