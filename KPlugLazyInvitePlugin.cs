using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using ExtensibleSaveFormat;
using HarmonyLib;

namespace KPlugLazyInvite
{
    /// <summary>
    /// kPlug's invite menu fully loads every card in the library when an H scene starts.
    /// List only the file names instead, read a card when its cell is on screen, and load
    /// its extended (mod) data when it is invited. Nothing is loaded while the menu is closed.
    /// </summary>
    [BepInPlugin(GUID, "kPlug Lazy Invite", Version)]
    [BepInProcess("Koikatu")]
    [BepInProcess("Koikatsu Party")]
    [BepInDependency("kPlug.Katarsys")]
    [BepInDependency(ExtendedSave.GUID)]
    public class KPlugLazyInvitePlugin : BaseUnityPlugin
    {
        public const string GUID = "soapproject.koikatsu.kpluglazyinvite";
        public const string Version = "1.1.4";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<int> FrameBudget;

        private void Awake()
        {
            Log = Logger;
            Enabled = Config.Bind("General", "Enabled", true,
                "Load invite menu cards on demand instead of all at once. Applies from the next H scene.");
            FrameBudget = Config.Bind("General", "Milliseconds per frame", 10,
                new ConfigDescription("Time spent loading visible cards per frame while the invite menu is open. At least one card is loaded per frame.",
                    new AcceptableValueRange<int>(1, 100)));
            var harmony = new Harmony(GUID);
            try
            {
                harmony.PatchAll(typeof(Hooks));
                Log.LogInfo("Ready");
            }
            catch (Exception ex)
            {
                harmony.UnpatchSelf();
                Log.LogError($"This kPlug version is not supported, its invite menu is left unchanged: {ex}");
            }
        }
    }
}
