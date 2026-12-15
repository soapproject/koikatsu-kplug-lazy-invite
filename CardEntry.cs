using System;
using ExtensibleSaveFormat;
using kPlug.DefAndParse;
using UnityEngine;

namespace KPlugCardLazyLoad
{
    /// <summary>One card file in the menu. Only the path is known until it is first needed.</summary>
    internal sealed class CardEntry
    {
        public readonly string Path;
        public readonly string Category;
        public readonly byte Sex;

        public ChaFileControl Card;
        public string Name;     // the name kPlug identifies characters by
        public string Tooltip;
        public bool Unusable;   // unreadable, or a duplicate that kPlug would have dropped
        public Texture2D Thumbnail;
        public bool ThumbnailFailed;
        public int LastSeenFrame;

        private bool _fullyLoaded;
        private int _personality;
        private float _voiceRate;

        public CardEntry(string path, string category, byte sex)
        {
            Path = path;
            Category = category;
            Sex = sex;
        }

        public bool NeedsWork => !Unusable && (Card == null || (Thumbnail == null && !ThumbnailFailed));

        /// <summary>Read the card without extended data.</summary>
        public bool LoadLight(bool usesCardImage)
        {
            if (Card != null) return true;
            if (Unusable) return false;

            bool previous = ExtendedSave.LoadEventsEnabled;
            ExtendedSave.LoadEventsEnabled = false;
            try
            {
                var card = new ChaFileControl();
                if (!card.LoadCharaFile(Path, Sex))
                {
                    Unusable = true;
                    return false;
                }
                // Only one of the two images is ever shown; the full load brings both back.
                if (usesCardImage) card.facePngData = null;
                else card.pngData = null;

                _personality = card.parameter.personality;
                _voiceRate = card.parameter.voiceRate;
                Name = Sex == 1 ? kFileParser.GirlName(card) : kFileParser.MaleName(card);
                Tooltip = kFileParser.NameFromParam(card.parameter);
                Card = card;
                return true;
            }
            catch (Exception ex)
            {
                Unusable = true;
                KPlugCardLazyLoadPlugin.Log.LogWarning($"Skipping unreadable card {Path}: {ex.Message}");
                return false;
            }
            finally
            {
                ExtendedSave.LoadEventsEnabled = previous;
            }
        }

        public void CreateThumbnail(bool usesCardImage, int width, int height)
        {
            byte[] data = usesCardImage ? Card.pngData : Card.facePngData;
            if (data == null || data.Length == 0)
            {
                ThumbnailFailed = true;
                return;
            }
            Thumbnail = PngAssist.ChangeTextureFromByte(data, width, height);
            ThumbnailFailed = Thumbnail == null;
        }

        public void ReleaseThumbnail()
        {
            if (Thumbnail != null) UnityEngine.Object.Destroy(Thumbnail);
            Thumbnail = null;
        }

        /// <summary>Reload the same object with extended data, right before the character is created.</summary>
        public void LoadFull()
        {
            if (_fullyLoaded) return;

            // kPlug adjusts these in the menu for Darkness mode; keep only actual changes.
            int personality = Card.parameter.personality;
            float voiceRate = Card.parameter.voiceRate;
            var timer = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                if (Card.LoadCharaFile(Path, Sex))
                {
                    _fullyLoaded = true;
                    KPlugCardLazyLoadPlugin.Log.LogInfo($"Loaded full card in {timer.ElapsedMilliseconds} ms: {Path}");
                }
                else
                {
                    KPlugCardLazyLoadPlugin.Log.LogWarning($"Could not load the full card, mod data will be missing: {Path}");
                }
            }
            catch (Exception ex)
            {
                KPlugCardLazyLoadPlugin.Log.LogError($"Full card load failed, mod data will be missing: {Path}\n{ex}");
            }
            finally
            {
                if (personality != _personality) Card.parameter.personality = personality;
                if (voiceRate != _voiceRate) Card.parameter.voiceRate = voiceRate;
            }
        }
    }
}
