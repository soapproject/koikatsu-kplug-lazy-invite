using System;
using System.Collections.Generic;
using System.Diagnostics;
using kPlug;
using kPlug.CmpH;
using kPlug.DefAndParse;
using kPlug.Tools;
using UnityEngine;

namespace KPlugLazyInvite
{
    /// <summary>The cards of one tab, with the cells that are currently on screen.</summary>
    internal sealed class CardTab
    {
        public readonly List<CardEntry> Entries = new List<CardEntry>();

        /// <summary>Stands in for all cards in kPlug's own list, which must not be empty.</summary>
        public ChaFileControl Placeholder;

        /// <summary>Names that are already taken. Null when duplicates are allowed.</summary>
        public HashSet<string> TakenNames;

        public readonly List<CardEntry> Shown = new List<CardEntry>();
        public int First, Last;         // range of Shown that is on screen
        public int DrawnFrame = -1;
        public int ImageWidth, ImageHeight;
    }

    internal sealed class LazyMenu
    {
        private const int MaxThumbnails = 300;
        private const int CellGap = 4;
        private const int RandomTries = 100;

        public readonly InviteUI Owner;
        public readonly CardTab Girls = new CardTab();
        public readonly CardTab Boys = new CardTab();

        private readonly bool _usesCardImage;   // Free H shows the card image, story mode the portrait
        private readonly Dictionary<ChaFileControl, CardEntry> _byCard = new Dictionary<ChaFileControl, CardEntry>();
        private readonly List<CardEntry> _withThumbnail = new List<CardEntry>();
        private GUIStyle _cellStyle;

        public LazyMenu(InviteUI owner, bool usesCardImage)
        {
            Owner = owner;
            _usesCardImage = usesCardImage;
        }

        // ---- Loading ----

        /// <summary>Called every frame. Only cells drawn in the last frame are ever loaded.</summary>
        public void Update(int frame, int budgetMs)
        {
            if (!Owner.showMenu) return;
            LoadVisible(Girls, frame, budgetMs);
            LoadVisible(Boys, frame, budgetMs);
        }

        private void LoadVisible(CardTab tab, int frame, int budgetMs)
        {
            if (tab.DrawnFrame < frame - 1) return;

            Stopwatch timer = null;
            for (int i = tab.First; i < tab.Last; i++)
            {
                CardEntry entry = tab.Shown[i];
                if (!entry.NeedsWork) continue;
                if (timer == null) timer = Stopwatch.StartNew();
                else if (timer.ElapsedMilliseconds >= budgetMs) break;

                if (!EnsureLight(tab, entry)) continue;
                try
                {
                    entry.CreateThumbnail(_usesCardImage, tab.ImageWidth, tab.ImageHeight);
                }
                catch (Exception ex)
                {
                    entry.ThumbnailFailed = true;
                    KPlugLazyInvitePlugin.Log.LogWarning($"No thumbnail for {entry.Path}: {ex.Message}");
                }
                if (entry.Thumbnail != null) _withThumbnail.Add(entry);
            }
            if (timer != null) TrimThumbnails(frame);
        }

        public bool EnsureLight(CardTab tab, CardEntry entry)
        {
            if (entry.Card != null) return !entry.Unusable;
            if (!entry.LoadLight(_usesCardImage)) return false;
            if (tab.TakenNames != null && !tab.TakenNames.Add(entry.Name))
            {
                entry.Unusable = true;
                entry.Card = null;
                return false;
            }
            _byCard[entry.Card] = entry;
            return true;
        }

        private void TrimThumbnails(int frame)
        {
            if (_withThumbnail.Count <= MaxThumbnails) return;
            _withThumbnail.Sort((a, b) => a.LastSeenFrame.CompareTo(b.LastSeenFrame));
            int remove = 0;
            while (_withThumbnail.Count - remove > MaxThumbnails / 2 && _withThumbnail[remove].LastSeenFrame < frame - 1)
                _withThumbnail[remove++].ReleaseThumbnail();
            _withThumbnail.RemoveRange(0, remove);
        }

        public void LoadFull(ChaFileControl card)
        {
            if (card != null && _byCard.TryGetValue(card, out CardEntry entry)) entry.LoadFull();
        }

        public void Dispose()
        {
            foreach (CardEntry entry in _withThumbnail) entry.ReleaseThumbnail();
            _withThumbnail.Clear();
            _byCard.Clear();
        }

        // ---- Which cards can be invited ----

        private HashSet<string> PresentNames(CardTab tab)
        {
            if (tab == Girls) return new HashSet<string>(Owner.PresentNames);
            var names = new HashSet<string> { kFileParser.MaleName(Core.hFlag.player) };
            foreach (ChaControl buddy in Core.dealer.buddies) names.Add(kFileParser.MaleName(buddy.chaFile));
            return names;
        }

        private static bool IsAvailable(CardEntry entry, HashSet<string> present, bool darkness)
        {
            if (entry.Unusable) return false;
            if (entry.Card == null) return true; // unknown until loaded
            if (present.Contains(entry.Name)) return false;
            return !darkness || entry.Sex != 1 || FitsDarkness(entry.Card.parameter);
        }

        /// <summary>Same substitutions as kPlug's GirlCardTab.</summary>
        internal static bool FitsDarkness(ChaFileParameter p)
        {
            if (ToolAnimation.DarknessPerso.Contains(p.personality)) return true;
            if (!Core.tourInFreeH) return false;

            float voiceRate;
            switch (p.personality)
            {
                case 4: p.personality = 21; voiceRate = p.voiceRate - 1f; break;
                case 13: p.personality = 1; voiceRate = p.voiceRate - 0.4f; break;
                case 6: p.personality = 29; voiceRate = p.voiceRate - 0.05f; break;
                default: return false;
            }
            p.voiceRate = Mathf.Clamp(voiceRate, -0.7f, 2f);
            return true;
        }

        /// <summary>Random invite picks from the whole library, so it has to read the card it lands on.</summary>
        public ChaFileControl PickRandomGirl()
        {
            return PickRandom(Girls, PresentNames(Girls), Core.hCtrl.InCustomDarkness, n => UnityEngine.Random.Range(0, n));
        }

        internal ChaFileControl PickRandom(CardTab tab, HashSet<string> present, bool darkness, Func<int, int> random)
        {
            int count = tab.Entries.Count;
            if (count == 0) return null;
            // Walk on from a random card, so no card is tried twice.
            int start = random(count);
            for (int i = 0; i < Math.Min(count, RandomTries); i++)
            {
                CardEntry entry = tab.Entries[(start + i) % count];
                if (EnsureLight(tab, entry) && IsAvailable(entry, present, darkness)) return entry.Card;
            }
            return null;
        }

        // ---- Drawing ----

        /// <summary>Draws only the rows on screen. Returns the number of cards in the list, like kPlug's version.</summary>
        public int Draw(CardTab tab, int columns, int width, int height, float scrollY, string filter, bool locked, Action<ChaFileControl> invite)
        {
            int cellW = width + CellGap, cellH = height + CellGap;

            // The set of cells may only change in the layout event, so every event sees the same controls.
            if (Event.current.type == EventType.Layout)
            {
                HashSet<string> present = PresentNames(tab);
                bool darkness = Core.hCtrl.InCustomDarkness;
                tab.Shown.Clear();
                foreach (CardEntry entry in tab.Entries)
                    if ((filter == null || entry.Category == filter) && IsAvailable(entry, present, darkness))
                        tab.Shown.Add(entry);

                VisibleRange(tab.Shown.Count, columns, cellH, scrollY, Owner.h, out tab.First, out tab.Last);
                tab.DrawnFrame = Time.frameCount;
                tab.ImageWidth = width;
                tab.ImageHeight = height;
                for (int i = tab.First; i < tab.Last; i++) tab.Shown[i].LastSeenFrame = Time.frameCount;
            }

            int rows = (tab.Shown.Count + columns - 1) / columns;
            Rect area = GUILayoutUtility.GetRect(columns * cellW, rows * cellH, GUILayout.Width(columns * cellW), GUILayout.Height(rows * cellH));

            if (_cellStyle == null) _cellStyle = new GUIStyle(GUI.skin.button);
            _cellStyle.normal.background = UItxt.ButNormal();
            _cellStyle.hover.background = locked ? UItxt.ButNormal() : UItxt.ButHover();
            _cellStyle.active.background = locked ? UItxt.ButNormal() : UItxt.InvButActiv();

            CardEntry clicked = null;
            for (int i = tab.First; i < tab.Last; i++)
            {
                CardEntry entry = tab.Shown[i];
                // No file names here: XUnity.AutoTranslator sends any text it sees in the GUI to its online translator.
                GUIContent content = entry.Thumbnail != null
                    ? new GUIContent(entry.Thumbnail, entry.Tooltip)
                    : new GUIContent("…", entry.Tooltip ?? "");
                var cell = new Rect(area.x + i % columns * cellW + CellGap / 2, area.y + i / columns * cellH + CellGap / 2, width, height);
                if (GUI.Button(cell, content, _cellStyle)) clicked = entry;
            }
            if (clicked != null && clicked.Card != null && !Core.dealer.InProcess && !Core.dealer.spotsAreFull)
                invite(clicked.Card);

            return tab.Shown.Count;
        }

        internal static void VisibleRange(int count, int columns, int cellH, float scrollY, float viewHeight, out int first, out int last)
        {
            int rows = (count + columns - 1) / columns;
            int viewRows = Mathf.CeilToInt(viewHeight / cellH) + 1;
            int firstRow = Mathf.Clamp(Mathf.FloorToInt(scrollY / cellH), 0, Math.Max(0, rows - viewRows));
            first = firstRow * columns;
            last = Math.Min(count, (firstRow + viewRows) * columns);
        }
    }
}
