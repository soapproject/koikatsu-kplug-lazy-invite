using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using ExtensibleSaveFormat;
using HarmonyLib;

namespace KPlugCardLazyLoad
{
    /// <summary>
    /// kPlug's invite menu fully loads every card in the library when an H scene starts.
    /// List only the file names instead, read a card when its cell is on screen, and load
    /// its extended (mod) data when it is invited. Nothing is loaded while the menu is closed.
    /// </summary>
    [BepInPlugin(GUID, "kPlug Card Lazy Load", Version)]
    [BepInDependency("kPlug.Katarsys")]
    [BepInDependency(ExtendedSave.GUID)]
    public class KPlugCardLazyLoadPlugin : BaseUnityPlugin
    {
        public const string GUID = "soapproject.koikatsu.kplugcardlazyload";
        public const string Version = "1.1.2";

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
            new Harmony(GUID).PatchAll(typeof(Hooks));
            Log.LogInfo("Ready");
        }
    }
}
