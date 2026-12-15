using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using ExtensibleSaveFormat;
using HarmonyLib;
using kPlug;
using kPlug.CmpBase;
using kPlug.CmpH;
using kPlug.DefAndParse;
using kPlug.Tools;
using UnityEngine;

namespace KPlugLazyInvite
{
    internal static class Hooks
    {
        private static LazyMenu _menu;
        private static bool _building;
        private static Stopwatch _buildTimer;

        // ---- Menu creation: kPlug asks for its card lists and gets empty ones, we keep the paths ----

        [HarmonyPrefix, HarmonyPatch(typeof(InviteUI), "Start")]
        private static void MenuStartPrefix(InviteUI __instance)
        {
            _menu?.Dispose();
            _menu = null;
            if (!KPlugLazyInvitePlugin.Enabled.Value) return;
            _buildTimer = Stopwatch.StartNew();
            _menu = new LazyMenu(__instance, Core.tourInFreeH);
            _building = true;
        }

        [HarmonyFinalizer, HarmonyPatch(typeof(InviteUI), "Start")]
        private static void MenuStartFinalizer(InviteUI __instance, Exception __exception)
        {
            if (!_building) return;
            _building = false;
            if (__exception != null)
            {
                _menu = null;
                return;
            }
            ConnectMenu(_menu, Traverse.Create(__instance));
            KPlugLazyInvitePlugin.Log.LogInfo(
                $"Invite menu: {_menu.Girls.Entries.Count} female and {_menu.Boys.Entries.Count} male cards listed in {_buildTimer.ElapsedMilliseconds} ms");
        }

        /// <summary>Redo the parts of InviteUI.Start that were skipped because the lists were empty.</summary>
        internal static void ConnectMenu(LazyMenu menu, Traverse ui)
        {
            if (menu.Girls.Entries.Count > 0)
            {
                menu.Girls.Placeholder = AddPlaceholder(ui.Field("otherGirls").GetValue<List<ChaFileControl>>());
                if (Core.tourInFreeH)
                {
                    ui.Field("girlCategories").GetValue<List<string>>()
                        .AddRange(menu.Girls.Entries.Select(x => x.Category).Distinct());
                    ui.Method("ParseFilter").GetValue();
                }
                else
                {
                    menu.Girls.TakenNames = new HashSet<string>(ui.Field("storyNames").GetValue<List<string>>());
                    ui.Field("enableGirlCardTab").SetValue(true);
                    ui.Field("enableTab").SetValue(true);
                }
            }
            if (menu.Boys.Entries.Count > 0)
            {
                menu.Boys.TakenNames = new HashSet<string>();
                menu.Boys.Placeholder = AddPlaceholder(ui.Field("otherMales").GetValue<List<ChaFileControl>>());
                ui.Field("enableBoyCardTab").SetValue(true);
                ui.Field("enableTab").SetValue(true);
            }
        }

        private static ChaFileControl AddPlaceholder(List<ChaFileControl> list)
        {
            var placeholder = new ChaFileControl();
            placeholder.parameter.lastname = "<KPlugLazyInvite>"; // never matches a present character
            placeholder.parameter.personality = ToolAnimation.DarknessPerso[0]; // always eligible for random invite
            list.Add(placeholder);
            return placeholder;
        }

        [HarmonyPrefix, HarmonyPatch(typeof(kFileParser), nameof(kFileParser.GetCardList))]
        private static bool CardListPrefix(string cardPath, int sex, bool isSpCase, ref List<ChaFileControl> __result)
        {
            if (!_building) return true;
            int limit = sex == 1 && !isSpCase && Core.config.limitInvMenu ? Core.config.invLimit : int.MaxValue;
            (sex == 1 ? _menu.Girls : _menu.Boys).Entries.AddRange(ListCards(cardPath, (byte)sex).Take(limit));
            __result = new List<ChaFileControl>();
            return false;
        }

        /// <summary>Same folders, order and categories as kPlug: the root, and two levels of subfolders.</summary>
        internal static IEnumerable<CardEntry> ListCards(string root, byte sex)
        {
            foreach (string file in Directory.GetFiles(root, "*.png")) yield return new CardEntry(file, "Main", sex);
            foreach (string folder in Directory.GetDirectories(root))
            {
                string category = Path.GetFileName(folder);
                foreach (string file in Directory.GetFiles(folder, "*.png")) yield return new CardEntry(file, category, sex);
                foreach (string sub in Directory.GetDirectories(folder))
                    foreach (string file in Directory.GetFiles(sub, "*.png")) yield return new CardEntry(file, category, sex);
            }
        }

        [HarmonyPostfix, HarmonyPatch(typeof(InviteUI), "OnDestroy")]
        private static void MenuDestroyed(InviteUI __instance)
        {
            if (_menu == null || _menu.Owner != __instance) return;
            _menu.Dispose();
            _menu = null;
        }

        // ---- Menu use ----

        [HarmonyPostfix, HarmonyPatch(typeof(InviteUI), "Update")]
        private static void MenuUpdate()
        {
            _menu?.Update(Time.frameCount, KPlugLazyInvitePlugin.FrameBudget.Value);
        }

        [HarmonyPrefix, HarmonyPatch(typeof(InviteUI), "GirlCardTab")]
        private static bool DrawGirls(int limit, int imageW, int imageH, Vector2 ___scrollPosition,
            string ___curMainFilter, string ___defaultFilterName, bool ___lockByCtx, ref int __result)
        {
            if (_menu == null) return true;
            string filter = Core.tourInFreeH && !string.IsNullOrEmpty(___curMainFilter) && ___curMainFilter != ___defaultFilterName
                ? ___curMainFilter : null;
            __result = _menu.Draw(_menu.Girls, limit, imageW, imageH, ___scrollPosition.y, filter, ___lockByCtx, Core.dealer.InviteCard);
            return false;
        }

        [HarmonyPrefix, HarmonyPatch(typeof(InviteUI), "BoysTab")]
        private static bool DrawBoys(int limit, int imageW, int imageH, Vector2 ___scrollPosition, bool ___lockByCtx, ref int __result)
        {
            if (_menu == null) return true;
            __result = _menu.Draw(_menu.Boys, limit, imageW, imageH, ___scrollPosition.y, null, ___lockByCtx, Core.dealer.InviteBuddy);
            return false;
        }

        // ---- Invite ----

        // Random invite can only pick the placeholder; swap in a real card.
        [HarmonyPrefix, HarmonyPatch(typeof(Dealer), nameof(Dealer.InviteCard))]
        private static bool ResolveRandomInvite(ref ChaFileControl guest)
        {
            if (_menu == null || guest == null || guest != _menu.Girls.Placeholder) return true;
            guest = _menu.PickRandomGirl();
            if (guest == null) KPlugLazyInvitePlugin.Log.LogWarning("Random invite found no suitable card");
            return guest != null;
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(ToolCreate), nameof(ToolCreate.AddGirlFromCard))]
        [HarmonyPatch(typeof(ToolCreate), nameof(ToolCreate.AddBuddyFromCard))]
        private static void LoadFullCard(ChaFileControl fileCtrl)
        {
            _menu?.LoadFull(fileCtrl);
        }

        // ---- Name lookup: rescans the library, but callers only use the name and portrait ----

        [HarmonyPrefix, HarmonyPatch(typeof(kFileParser), nameof(kFileParser.FindCardData))]
        private static void FindCardPrefix(out bool __state)
        {
            __state = KPlugLazyInvitePlugin.Enabled.Value && ExtendedSave.LoadEventsEnabled;
            if (__state) ExtendedSave.LoadEventsEnabled = false;
        }

        [HarmonyFinalizer, HarmonyPatch(typeof(kFileParser), nameof(kFileParser.FindCardData))]
        private static void FindCardFinalizer(bool __state)
        {
            if (__state) ExtendedSave.LoadEventsEnabled = true;
        }
    }
}
