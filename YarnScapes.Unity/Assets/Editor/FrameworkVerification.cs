using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using YarnScapes.Core;
using YarnScapes.Infrastructure;

namespace YarnScapes.Editor
{
    public static class FrameworkVerification
    {
        private static readonly List<string> checks=new List<string>();
        public const string Output="Library/YarnScapes/Verification/Framework";
        internal const string GingerKittenId = "level_90000001";
        [MenuItem("YarnScapes/Verify Framework and Build")]
        public static void VerifyAndBuild() { Verify(); ProjectBuilder.BuildWindowsPlayer(); }
        public static void Verify()
        {
            checks.Clear(); Directory.CreateDirectory(Output);
            var repo=new FrameworkRepository(); var local=new ResourcesLevelRepository();
            var topics = repo.Catalog.categories.Where(category => !category.newTag && !category.forYouTag).ToArray();
            var active = new HashSet<string>(repo.Catalog.levels.Select(entry => entry.levelId));
            Check("one new work per subject category, plus the original kitten",
                topics.Length == 13 && active.Count == topics.Length + 1 &&
                repo.Catalog.levels.All(entry => entry.available) &&
                topics.SelectMany(category => category.levelIds).Distinct().Count() == active.Count);
            foreach (var topic in topics)
                Check("one original subject for " + topic.name, topic.levelIds.Count(id => id != GingerKittenId) == 1);
            Check("retired works excluded from catalog and daily entries",
                repo.Find("level_326863") == null && repo.Catalog.daily.All(day => active.Contains(day.levelId)));
            var kitten = repo.Find(GingerKittenId);
            Check("Ginger Kitten playable from For You and Animal",
                kitten != null && repo.Category("For You", true).Contains(kitten) &&
                repo.Category("Animal", true).Contains(kitten));
            var kittenChart = local.Load(GingerKittenId);
            Check("Ginger Kitten chart matches catalog", kittenChart != null && kitten.paintId == "ginger-kitten-knit" &&
                kittenChart.palette.Length == kitten.paletteCount && kittenChart.cells.Count(i => i >= 0) == kitten.paintableCells);
            foreach(var cat in repo.Catalog.categories)
                Check("category references "+cat.name,cat.levelIds.All(id=>repo.Find(id)!=null));
            foreach(var entry in repo.Catalog.levels.Where(x=>x.available))
            {
                var level=local.Load(entry.levelId);
                Check("valid configuration "+entry.levelId,level!=null);
                Check("metadata identity "+entry.levelId,level.paintId==entry.paintId && level.width==entry.width && level.height==entry.height);
                Check("complete resources "+entry.levelId,Resources.Load<Texture2D>(entry.sourceResource)!=null && Resources.Load<Texture2D>(level.finishedImageResource)!=null && (string.IsNullOrEmpty(level.unfilledImageResource) || Resources.Load<Texture2D>(level.unfilledImageResource)!=null));
            }
            Check("All contains every current work once", repo.Category("All", true).Select(x => x.levelId).Distinct().Count() == active.Count && repo.Category("All", true).Count() == active.Count);
            Check("missing assets excluded from offline view",repo.Catalog.categories.All(x=>repo.Category(x.name,true).All(e=>e.available)));
            Check(VerifyPlayableBackgrounds(), true);
            var definition=kittenChart;
            var temp=Path.Combine(Path.GetTempPath(),"YarnFrameworkTest_"+Guid.NewGuid().ToString("N")+".json");
            try
            {
                var progress=new LocalProgressStore(temp);
                var valid=Enumerable.Range(0,definition.cells.Length).Where(i=>definition.cells[i]>=0).ToArray();
                progress.SaveLevel(definition,999,true,new[]{valid[0],valid[0],-1,int.MaxValue});
                Check("normalize progress and reject false completion",progress.Get(definition.levelId).filledCells==1&&!progress.Get(definition.levelId).completed);
                progress.Settings.musicEnabled=false; progress.SaveSettings();
                var restored=new LocalProgressStore(temp);
                Check("progress survives restart",restored.Get(definition.levelId).filledIndices.SequenceEqual(new[]{valid[0]}));
                Check("settings survive restart",!restored.Settings.musicEnabled);
                Check("last work survives restart",restored.LastLevelId==definition.levelId);
                restored.SaveLevel(definition,valid.Length,true,valid);
                Check("completion persisted",new LocalProgressStore(temp).Get(definition.levelId).completed);
                restored.SaveSettings(); File.WriteAllText(temp,"{broken");
                Check("corrupt primary recovers backup",new LocalProgressStore(temp).Get(definition.levelId).completed);
                restored.DeleteLevel(definition.levelId);
                Check("restart clears only chosen work",new LocalProgressStore(temp).Get(definition.levelId)==null);
                var wrong=new LevelDefinition{levelId="bad",width=1,height=1,palette=definition.palette,cells=new[]{999}};
                Check("invalid cells rejected",ResourcesLevelRepository.Validate(wrong)!=null);
            }
            finally { foreach(var suffix in new[]{"",".tmp",".bak"}) if(File.Exists(temp+suffix))File.Delete(temp+suffix); }
            File.WriteAllText(Output+"/configuration_checks.json",JsonUtility.ToJson(new Report{passed=checks.Count,checks=checks.ToArray()},true));
            Debug.Log("FRAMEWORK_CHECKS_PASSED="+checks.Count);
        }
        // Compare runtime charts with the recovered source arrays, including old saved cell IDs.
        internal static string VerifyPlayableBackgrounds()
        {
            var repo = new ResourcesLevelRepository();
            var available = new FrameworkRepository().Catalog.levels.Where(level => level.available).ToArray();
            var indexed = new HashSet<string>(repo.LoadCatalog().Select(entry => entry.levelId));
            if (!indexed.SetEquals(available.Select(entry => entry.levelId)))
                throw new InvalidOperationException("Playable level catalogs disagree.");
            int expanded = 0;
            foreach (var entry in available)
            {
                var raw = Resources.Load<TextAsset>("Levels/" + entry.levelId);
                var original = JsonUtility.FromJson<LevelDefinition>(raw.text);
                var chart = repo.Load(entry.levelId);
                bool hasBackground = ResourcesLevelRepository.HasBackgroundYarn(entry.levelId);
                if (hasBackground) expanded++;
                if (chart == null || chart.width != original.width || chart.height != original.height ||
                    chart.cells.Length != chart.width * chart.height || entry.paintableCells != chart.cells.Count(cell => cell >= 0) ||
                    chart.palette.Length != original.palette.Length + (hasBackground ? 1 : 0) || entry.paletteCount != chart.palette.Length)
                    throw new InvalidOperationException("Invalid full-chart counts for " + entry.levelId);
                for (int i = 0; i < chart.cells.Length; i++)
                {
                    int expected = hasBackground && original.cells[i] == original.emptyCellValue ? original.palette.Length : original.cells[i];
                    if (chart.cells[i] != expected)
                        throw new InvalidOperationException($"Incorrect dye assignment for {entry.levelId} cell {i}.");
                }
            }
            return $"{available.Length} charts; {expanded} preserve a playable background yarn.";
        }
        private static void Check(string name,bool value) { if(!value)throw new Exception("Framework check failed: "+name); checks.Add(name); }
        [Serializable] private sealed class Report { public int passed; public string[] checks; }
    }

    public sealed class FrameworkCatalogWindow : EditorWindow
    {
        private FrameworkRepository repository;
        private Vector2 scroll;
        private string search="";
        private bool availableOnly=true;
        [MenuItem("YarnScapes/Level Configuration Catalog")]
        public static void Open() => GetWindow<FrameworkCatalogWindow>("关卡配置");
        private void OnGUI()
        {
            if(repository==null)repository=new FrameworkRepository();
            EditorGUILayout.LabelField("当前图册关卡目录",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("双击/打开配置可编辑每关 JSON。分类归属及顺序在 Framework/catalog.json。修改后运行 Verify Framework and Build。",MessageType.Info);
            search=EditorGUILayout.TextField("ID / 分类 / paintId",search);
            availableOnly=EditorGUILayout.Toggle("仅显示可玩关卡",availableOnly);
            scroll=EditorGUILayout.BeginScrollView(scroll);
            foreach(var entry in repository.Catalog.levels.Where(x=>(!availableOnly||x.available)&&
                (x.levelId+" "+x.paintId+" "+x.categories).IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0))
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(entry.levelId+"   "+(entry.available?entry.width+"×"+entry.height+" / "+entry.paletteCount+" 色":"缺少本地图像"));
                if(entry.available && GUILayout.Button("打开配置",GUILayout.Width(90)))
                {
                    var asset=AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Resources/Levels/"+entry.levelId+".json");
                    Selection.activeObject=asset; EditorGUIUtility.PingObject(asset); AssetDatabase.OpenAsset(asset);
                }
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.EndScrollView();
        }
    }
}
