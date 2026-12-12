using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using YarnScapes.Core;
using YarnScapes.Infrastructure;
using YarnScapes.Presentation;

namespace YarnScapes.Editor
{
    public static class BackgroundProgressVerification
    {
        [MenuItem("YarnScapes/Verify Background Save Compatibility")]
        public static void Verify()
        {
            var directory = Path.Combine(Path.GetTempPath(), "yarn-background-save-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, "progress.json");
            try
            {
                var levels = new ResourcesLevelRepository();
                var kitten = levels.Load("level_90000001");
                const string archived = "level_326863";
                var fg = Foreground(kitten);
                var first = new[] { fg[2], fg[34], fg[196] };
                var snapshot = new ProgressSnapshot
                {
                    schemaVersion = 2, lastLevelId = kitten.levelId,
                    settings = new AppSettings { musicEnabled = false }, levels = new[]
                    {
                        new LevelProgressRecord { levelId = kitten.levelId, totalCells = fg.Length,
                            filledCells = first.Length, filledIndices = first },
                        new LevelProgressRecord { levelId = archived, completed = true, rewardGems = 17,
                            totalCells = 1334, filledCells = 1334, filledIndices = Enumerable.Range(0, 1334).ToArray() },
                        new LevelProgressRecord { levelId = "level_326861", totalCells = 2322, filledCells = 9 },
                        new LevelProgressRecord { levelId = "archived-unavailable", totalCells = 20, filledCells = 3 }
                    }
                };
                var legacy = JsonUtility.ToJson(snapshot);
                File.WriteAllText(path + ".bak", legacy);
                File.WriteAllText(path, "{broken");
                var store = new LocalProgressStore(path);
                Require(store.LastError == null && File.ReadAllText(path + ".bak") == legacy, "Known-good backup was lost during recovery.");
                Require(!store.Settings.musicEnabled && store.LastLevelId == kitten.levelId, "Settings or last played changed.");
                var partial = store.Get(kitten.levelId);
                Require(!partial.completed && partial.totalCells == 1024 && partial.filledIndices.SequenceEqual(first), "A partial kitten changed stitch positions.");
                Require(store.Get("level_326861").filledCells == 9 && store.Get("level_326861").totalCells == 2322, "An archived count-only save changed.");
                Require(store.Get("archived-unavailable").totalCells == 20, "Unrelated record changed.");
                var finished = store.Get(archived);
                Require(finished.completed && finished.rewardGems == 17 && finished.totalCells == 1334 &&
                    finished.filledIndices.SequenceEqual(Enumerable.Range(0, 1334)), "An archived finish lost its saved stitches or earned reward.");
                Require(JsonUtility.FromJson<ProgressSnapshot>(File.ReadAllText(path)).schemaVersion == ProgressSnapshot.CurrentVersion,
                    "Upgrade was not persisted.");
                // Count-only legacy saves of the still-playable kitten credit the original foreground first.
                snapshot.levels = new[] { new LevelProgressRecord { levelId = kitten.levelId, totalCells = fg.Length, filledCells = 9 } };
                File.WriteAllText(path, JsonUtility.ToJson(snapshot));
                store = new LocalProgressStore(path);
                Require(store.Get(kitten.levelId).filledIndices.SequenceEqual(fg.Take(9)), "Count-only kitten save credited background stitches.");

                store.DeleteLevel(kitten.levelId);
                store.SaveLevel(kitten, fg.Length, true, fg);
                var replay = new LocalProgressStore(path).Get(kitten.levelId);
                Require(!replay.completed && replay.rewardGems == 0 && replay.filledCells == fg.Length && replay.totalCells == kitten.cells.Length,
                    "Replaying the foreground alone completed the kitten chart.");
                var all = Enumerable.Range(0, kitten.cells.Length).ToArray();
                store.SaveLevel(kitten, all.Length - 1, true, all.Skip(1).ToArray());
                var holder = new GameObject("Background progress badge verification", typeof(RectTransform));
                try
                {
                    var almost = store.Get(kitten.levelId);
                    var badge = ArtworkStatusBadge.Create(holder.transform, kitten.levelId, almost, true);
                    Require(!almost.completed && badge.Percentage == 99, "Last unworked stitch was displayed as 100%.");
                }
                finally { UnityEngine.Object.DestroyImmediate(holder); }
                store.SaveLevel(kitten, all.Length, true, all);
                Require(new LocalProgressStore(path).Get(kitten.levelId).completed, "Replaying the entire chart did not complete.");
                Debug.Log("Background save compatibility PASS");
            }
            finally { Directory.Delete(directory, true); }
        }

        private static int[] Foreground(LevelDefinition level) => Enumerable.Range(0, level.cells.Length)
            .Where(i => level.cells[i] != level.backgroundColorIndex && level.cells[i] != level.emptyCellValue).ToArray();

        private static void Require(bool valid, string message)
        {
            if (!valid) throw new InvalidOperationException(message);
        }
    }
}
