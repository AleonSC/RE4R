using UnityEditor;

/// <summary>
/// The game keeps its world in static fields (city, nav grid, materials, enemy lists) and expects them blank on every Play.
/// Since Unity 6.7, a freshly opened copy of this project would keep them between Plays; this turns the reset back on.
/// </summary>
[InitializeOnLoad]
static class RE4PlayModeSettings
{
    static RE4PlayModeSettings()
    {
        if (!EditorSettings.enterPlayModeOptionsEnabled) return;   // off = everything is reset
        var o = EditorSettings.enterPlayModeOptions;
        if ((o & EnterPlayModeOptions.DisableDomainReload) != 0)
            EditorSettings.enterPlayModeOptions = o & ~EnterPlayModeOptions.DisableDomainReload;
    }
}
