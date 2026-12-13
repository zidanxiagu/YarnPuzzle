using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace YarnScapes.Presentation
{
    /// <summary>
    /// Single source of user-visible copy. Every warm-UI caption comes from a key here,
    /// never from a literal at the call site. English lives in code so the game runs with
    /// no extra assets; any other language is dropped in as
    /// <c>Assets/Resources/Localization/strings.&lt;code&gt;.json</c> and overrides it.
    /// Missing keys fall back to English rather than to an empty string.
    /// </summary>
    public static class WarmText
    {
        // Culture used for dates and numbers. Device locale, not InvariantCulture, so a
        // German phone reads "Dezember 2026" and a Japanese one reads "2026年12月".
        public static CultureInfo Culture { get; private set; } = CultureInfo.GetCultureInfo("en");

        public static string LanguageCode { get; private set; } = "en";
        public static bool IsRightToLeft { get; private set; }

        private static readonly Dictionary<string, string> Overrides = new Dictionary<string, string>();

        [Serializable]
        private sealed class Entry
        {
            public string key;
            public string value;
        }

        [Serializable]
        private sealed class Table
        {
            public Entry[] entries;
        }

        private static readonly Dictionary<string, string> English = new Dictionary<string, string>
        {
            // Brand and navigation
            { "brand", "YarnScapes" },
            { "tab.library", "Library" },
            { "tab.daily", "Daily" },
            { "tab.collection", "Collection" },

            // Page titles
            { "page.library", "Library" },
            { "page.daily", "Daily" },
            { "page.collection", "Collection" },
            { "page.settings", "Settings" },
            { "page.weavePicker", "Choose a piece" },

            // Categories. Keys follow the catalog id, not the English caption.
            { "category.All", "All" },
            { "category.Animal", "Animals" },
            { "category.Nature", "Nature" },
            { "category.Objects", "Objects" },
            { "category.Mandala", "Mandala" },
            { "category.New", "New" },
            // The catalog id is literally "For You", so the key keeps the space.
            { "category.For You", "For You" },
            { "category.Food", "Food" },
            { "category.Cute", "Cute" },
            { "category.Fantasy", "Fantasy" },
            { "category.Festival", "Festival" },
            { "category.Artwork", "Artwork" },
            { "category.Emoji", "Emoji" },
            { "category.Faith", "Faith" },
            { "category.Fashion", "Fashion" },
            { "category.House", "House" },
            { "category.People", "People" },

            // Library
            { "library.featured", "Featured piece" },
            { "library.inProgress", "In progress" },
            { "library.browsePieces", "Browse pieces" },
            { "library.pieces.one", "1 piece" },
            { "library.pieces.other", "{0} pieces" },
            { "library.noMatch", "No artwork matches these filters" },
            { "library.showAll", "Show all artwork" },
            { "library.continue", "Continue" },
            { "library.start", "Start" },
            { "library.notStarted", "Not started" },
            { "library.percentWoven", "{0}% woven" },
            { "library.completed", "Completed" },
            { "library.unavailable", "Unavailable" },
            { "library.comingSoon", "Coming soon" },
            { "library.inProgressPercent", "In progress · {0}%" },

            // Daily and calendar
            { "daily.noArtwork", "No artwork scheduled" },
            { "daily.explanation", "You can choose a piece from the library." },
            { "daily.noPlayable", "No playable artwork this month" },
            { "daily.chooseDay", "Choose a marked day to weave" },
            { "daily.todayArtwork", "Today's artwork" },
            { "daily.closeCalendar", "Close calendar" },
            { "daily.browseLibrary", "Browse library" },
            { "daily.play", "Play" },
            { "daily.soon", "Soon" },
            { "daily.locked", "Locked" },
            { "daily.today", "Today" },

            // Collection
            { "collection.inProgress", "In progress" },
            { "collection.completed", "Completed" },
            { "collection.finished.one", "1 finished piece" },
            { "collection.finished.other", "{0} finished pieces" },
            { "collection.ongoing.one", "1 piece in progress" },
            { "collection.ongoing.other", "{0} pieces in progress" },
            { "collection.emptyFinished", "Your finished pieces will live here." },
            { "collection.emptyInProgress", "Start weaving to see your pieces here." },
            { "collection.openPiece", "Open piece" },
            { "collection.continue", "Continue" },
            { "collection.browseLibrary", "Browse library" },

            // Completed artwork
            { "detail.completed", "Completed" },
            { "detail.backToLibrary", "Back to library" },
            { "detail.next", "Next artwork" },
            { "detail.listComplete", "List complete" },
            { "detail.weaveAgain", "Weave again" },

            // Settings
            { "settings.music", "Music" },
            { "settings.sounds", "Weaving sounds" },
            { "settings.haptics", "Completion haptics" },
            { "settings.reduceMotion", "Reduce completion motion" },
            { "settings.autoColor", "Auto-select next color" },
            { "settings.showCompleted", "Show completed artwork" },
            { "settings.onlyPlayable", "Only playable artwork" },

            // Weaving
            { "weave.yarnColors", "Yarn colors" },
            { "weave.stitches", "{0} / {1} stitches" },
            { "weave.backLibrary", "Library" },
            { "weave.backDaily", "Daily" },
            { "weave.backCollection", "Collection" },
            { "weave.settings", "Weaving" },
            { "weave.alreadyWeaving", "This region is already weaving" },
            { "weave.allThreads", "All threads are weaving" },
            { "weave.matchColor", "Choose the matching color" },

            // Dialogs
            { "dialog.unavailable.title", "Artwork unavailable" },
            { "dialog.unavailable.body", "This artwork could not be opened. Please try another piece." },
            { "dialog.gotIt", "Got it" },
            { "dialog.replay.title", "Start again?" },
            { "dialog.replay.body", "This artwork's progress will be cleared." },
            { "dialog.cancel", "Cancel" },
            { "dialog.replay.confirm", "Start again" },
            { "dialog.saveChanges.title", "Couldn't save changes" },
            { "dialog.saveChanges.body", "Your finished piece is still in your collection." },
            { "dialog.retry", "Try again" },
            { "dialog.leave.title", "Leave the game?" },
            { "dialog.leave.body", "Your progress has been saved." },
            { "dialog.leave.confirm", "Leave" },
            { "dialog.saveProgress.title", "Couldn't save progress" },
            { "dialog.saveProgress.body", "Your stitches are still here. Try saving again." },
            { "dialog.stayHere", "Stay here" },

            // Completion sequence
            { "complete.skip", "Skip" },
            { "complete.saved", "Saved to collection" },
            { "complete.viewCollection", "View collection" },

            // Shared
            { "common.back", "Back" },
            { "detail.untitled", "Your artwork" },
        };

        /// <summary>Maps the device language to a culture and a translation table.</summary>
        public static void Apply(SystemLanguage language)
        {
            string code;
            switch (language)
            {
                case SystemLanguage.German: code = "de"; break;
                case SystemLanguage.French: code = "fr"; break;
                case SystemLanguage.Spanish: code = "es"; break;
                case SystemLanguage.Italian: code = "it"; break;
                case SystemLanguage.Portuguese: code = "pt"; break;
                case SystemLanguage.Russian: code = "ru"; break;
                case SystemLanguage.Turkish: code = "tr"; break;
                case SystemLanguage.Japanese: code = "ja"; break;
                case SystemLanguage.Korean: code = "ko"; break;
                case SystemLanguage.ChineseSimplified:
                case SystemLanguage.Chinese:
                case SystemLanguage.ChineseTraditional: code = "zh"; break;
                case SystemLanguage.Arabic: code = "ar"; break;
                case SystemLanguage.Hebrew: code = "he"; break;
                default: code = "en"; break;
            }
            Apply(code);
        }

        public static void Apply(string code)
        {
            Overrides.Clear();
            LanguageCode = string.IsNullOrEmpty(code) ? "en" : code;
            // Language and culture fall back together. Keeping a culture whose table never
            // ships would print "декабрь" or "十二月" in Newsreader/Rubik, which carry no
            // Cyrillic or CJK glyphs: the month would render as boxes next to English copy.
            Culture = ResolveCulture(LanguageCode);
            IsRightToLeft = LanguageCode == "ar" || LanguageCode == "he" ||
                            LanguageCode == "fa" || LanguageCode == "ur";
            if (LanguageCode == "en") return;
            var asset = Resources.Load<TextAsset>("Localization/strings." + LanguageCode);
            if (asset == null)
            {
                LanguageCode = "en";
                Culture = ResolveCulture("en");
                IsRightToLeft = false;
                return;
            }
            var table = JsonUtility.FromJson<Table>(asset.text);
            if (table?.entries == null) return;
            foreach (var entry in table.entries)
                if (!string.IsNullOrEmpty(entry?.key) && entry.value != null)
                    Overrides[entry.key] = entry.value;
        }

        private static CultureInfo ResolveCulture(string code)
        {
            // Unity can ship with a trimmed ICU; every lookup is allowed to fail and fall back.
            foreach (var candidate in CultureCandidates(code))
            {
                try { return CultureInfo.GetCultureInfo(candidate); }
                catch (CultureNotFoundException) { }
                catch (ArgumentException) { }
            }
            return CultureInfo.GetCultureInfo("en");
        }

        private static IEnumerable<string> CultureCandidates(string code)
        {
            switch (code)
            {
                case "zh": yield return "zh-Hans"; yield return "zh-CN"; yield break;
                case "pt": yield return "pt-BR"; yield return "pt"; yield break;
                // The neutral "en" culture has no region: month names still work but the
                // short date pattern and first weekday are an implementation detail.
                case "en": yield return "en-US"; yield break;
                default: yield return code; break;
            }
            yield return "en";
        }

        public static string Get(string key)
        {
            if (key == null) return string.Empty;
            if (Overrides.TryGetValue(key, out var translated) && !string.IsNullOrEmpty(translated))
                return translated;
            return English.TryGetValue(key, out var value) ? value : key;
        }

        /// <summary>True when a table supplies this key. Used for content names, where the
        /// caller has its own English fallback and only wants an override when one exists.</summary>
        public static bool TryGet(string key, out string value)
        {
            value = null;
            if (key == null) return false;
            if (Overrides.TryGetValue(key, out var translated) && !string.IsNullOrEmpty(translated))
            {
                value = translated;
                return true;
            }
            return false;
        }

        public static string Format(string key, params object[] arguments) =>
            string.Format(Culture, Get(key), arguments);

        /// <summary>Catalog category id to caption. Unknown ids pass through unchanged, so a new
        /// catalog category shows its own name instead of the literal key.</summary>
        public static string Category(string id)
        {
            if (string.IsNullOrEmpty(id)) return string.Empty;
            string key = "category." + id;
            if (Overrides.ContainsKey(key) || English.ContainsKey(key)) return Get(key);
            // "For You" and "New" are special ids; their keyless fallback is the id itself.
            return id;
        }

        public static string Count(string oneKey, string otherKey, int count) =>
            Format(count == 1 ? oneKey : otherKey, count);

        // Numbers and dates follow the active culture. Group separators and the month name
        // both change, which is the point.
        public static string Number(int value) => value.ToString(Culture);
        public static string Month(DateTime value) => value.ToString("MMMM yyyy", Culture);
        /// <summary>Weekday captions starting at this culture's first day of week.</summary>
        public static string[] WeekdayColumns()
        {
            var names = Culture.DateTimeFormat.AbbreviatedDayNames;
            int first = FirstWeekdayIndex();
            var rotated = new string[7];
            for (int i = 0; i < 7; i++) rotated[i] = names[(first + i) % 7];
            return rotated;
        }

        /// <summary>Column that holds the 1st of the month. Sunday-first in en-US, Monday-first in de-DE.</summary>
        public static int ColumnOf(DateTime date) =>
            (((int)date.DayOfWeek - FirstWeekdayIndex()) % 7 + 7) % 7;

        public static int FirstWeekdayIndex() => (int)Culture.DateTimeFormat.FirstDayOfWeek;
    }
}
