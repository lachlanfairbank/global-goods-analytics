using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading;
using HarmonyLib;
using MelonLoader;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using lui.general;
using lui.general.button;
using zip.lexy.tgame.localization;
using zip.lexy.tgame.ui.business;
using zip.lexy.tgame.state;
using zip.lexy.tgame.state.city;
using zip.lexy.tgame.state.building;
using zip.lexy.tgame.simulation.consumption;
using zip.lexy.tgame.simulation;
using zip.lexy.tgame.constants;

[assembly: MelonInfo(typeof(GlobalGoods.Mod), "Global Goods Analytics", "1.1.1", "Lachlan")]
[assembly: MelonGame("lexy.zip", "trading-game")]

namespace GlobalGoods
{
    public sealed class Mod : MelonMod
    {
        public override void OnInitializeMelon() { LoggerInstance.Msg("Global Goods Analytics loaded"); }
        public override void OnLateUpdate() { Panel.ProcessPendingRefresh(); }
    }

    public sealed class Row
    {
        public string Good;
        public float Production;
        public float Consumption;
        public float Net { get { return Production - Consumption; } }
    }

    public static class Totals
    {
        public static List<Row> Build(IEnumerable<string> goods, IEnumerable<Tuple<IDictionary, IDictionary>> cities)
        {
            var rows = goods.Select(g => new Row { Good = g }).ToList();
            foreach (var city in cities)
                foreach (var row in rows)
                {
                    row.Production += Amount(city.Item1, row.Good);
                    row.Consumption += Amount(city.Item2, row.Good);
                }
            return rows;
        }

        static float Amount(IDictionary values, string good)
        {
            var stack = (ItemStack)values[good];
            return stack == null ? 0 : Convert.ToSingle(stack.amount);
        }

        public static IEnumerable<Row> Sort(IEnumerable<Row> rows, bool deficit)
        {
            return deficit ? rows.OrderBy(r => r.Net).ThenBy(r => r.Good) : rows.OrderByDescending(r => r.Net).ThenBy(r => r.Good);
        }
    }

    [HarmonyPatch(typeof(BusinessesAnalytics), "Show")]
    public static class ShowPatch
    {
        static void Postfix(BusinessesAnalytics __instance) { Panel.Attach(__instance); }
    }

    [HarmonyPatch(typeof(BusinessesAnalytics), "Hide")]
    public static class HidePatch
    {
        static void Prefix(BusinessesAnalytics __instance) { Panel.Restore(__instance); }
    }

    [HarmonyPatch(typeof(BusinessesAnalytics), "SetDataFilter")]
    public static class FilterPatch
    {
        static void Prefix(BusinessesAnalytics __instance) { Panel.Restore(__instance); }
    }

    [HarmonyPatch(typeof(StatisticsManager), "SaveMonthlyStatistics")]
    public static class MonthlyStatisticsPatch
    {
        static void Postfix() { Panel.RequestRefresh(); }
    }

    public static class Panel
    {
        static BusinessesAnalytics owner;
        static GameObject panel, graph, timeScale, goodsButton;
        static TextMeshProUGUI[] columns;
        static LButtonSelectable goodsSelection;
        static LTabGroup group;
        static string filter = "All";
        static bool active;
        static bool oldGraph, oldTime;
        static int refreshPending;
        static List<Row> cachedRows;

        public static void Attach(BusinessesAnalytics analytics)
        {
            try
            {
                var root = analytics.transform.Find("window/analytics");
                if (root == null) throw new Exception("Analytics hierarchy not found");
                var row = root.Find("analytic-type");
                if (row.Find("btn-global-goods") != null) return;
                owner = analytics;
                graph = root.Find("graph").gameObject;
                timeScale = root.Find("time-scale").gameObject;
                group = row.GetComponent<LTabGroup>();
                var template = row.Find("btn-coins").gameObject;
                goodsButton = CloneButton(template, row, "btn-global-goods", "Goods", Open);
                goodsSelection = goodsButton.GetComponent<LButtonSelectable>();
                row.GetComponent<LContainer>().ReloadChildren(false);
                AccessTools.Method(typeof(LButtonGroup), "SetSprites").Invoke(row.GetComponent<LButtonGroup>(), null);
                CreatePanel(root, template);
            }
            catch (Exception ex) { MelonLogger.Error("Global goods setup: " + ex); }
        }

        static GameObject CloneButton(GameObject template, Transform parent, string name, string label, UnityAction action)
        {
            var clone = UnityEngine.Object.Instantiate(template, parent, false);
            clone.name = name;
            var text = clone.GetComponentInChildren<TextMeshProUGUI>(true);
            var localizer = text.GetComponent<LocalizeField>();
            if (localizer != null) localizer.enabled = false;
            text.text = label;
            var button = clone.GetComponent<LButton>();
            button.OnClick = new UnityEvent();
            button.OnClick.AddListener(action);
            return clone;
        }

        static void CreatePanel(Transform root, GameObject template)
        {
            panel = new GameObject("global-goods-panel", typeof(RectTransform));
            panel.transform.SetParent(root, false);
            var rect = (RectTransform)panel.transform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(32, 65); rect.offsetMax = new Vector2(-32, -155);
            var controls = UnityEngine.Object.Instantiate(timeScale, panel.transform, false);
            controls.name = "controls";
            var tabs = controls.GetComponent<LTabGroup>();
            if (tabs != null) UnityEngine.Object.DestroyImmediate(tabs);
            for (int i = controls.transform.childCount - 1; i >= 0; i--) UnityEngine.Object.DestroyImmediate(controls.transform.GetChild(i).gameObject);
            controls.SetActive(true);
            var cr = (RectTransform)controls.transform;
            cr.anchorMin = new Vector2(0.5f, 1); cr.anchorMax = cr.anchorMin; cr.anchoredPosition = new Vector2(0, -10); cr.sizeDelta = new Vector2(380, 26);
            CloneButton(template, controls.transform, "all", "All", () => SetFilter("All"));
            CloneButton(template, controls.transform, "deficit", "Deficit", () => SetFilter("Deficit"));
            CloneButton(template, controls.transform, "surplus", "Surplus", () => SetFilter("Surplus"));
            controls.GetComponent<LContainer>().ReloadChildren(false);
            AccessTools.Method(typeof(LButtonGroup), "SetSprites").Invoke(controls.GetComponent<LButtonGroup>(), null);
            columns = new TextMeshProUGUI[4];
            var font = template.GetComponentInChildren<TextMeshProUGUI>(true);
            float[] edges = {0, 0.36f, 0.58f, 0.80f, 1};
            for (int i = 0; i < 4; i++)
            {
                var obj = new GameObject("column-" + i, typeof(RectTransform), typeof(TextMeshProUGUI));
                obj.transform.SetParent(panel.transform, false);
                var tr = (RectTransform)obj.transform;
                tr.anchorMin = new Vector2(edges[i], 0); tr.anchorMax = new Vector2(edges[i+1], 1);
                tr.offsetMin = Vector2.zero; tr.offsetMax = new Vector2(0, -36);
                var text = obj.GetComponent<TextMeshProUGUI>();
                text.font = font.font; text.fontSize = 17; text.color = Color.white;
                text.alignment = i == 0 ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.TopRight;
                text.enableWordWrapping = false; columns[i] = text;
            }
            panel.SetActive(false);
        }

        static void Open()
        {
            try
            {
                if (active && panel.activeSelf) return;
                oldGraph = graph.activeSelf; oldTime = timeScale.activeSelf;
                active = true; graph.SetActive(false); timeScale.SetActive(false);
                foreach (var selected in group.GetComponentsInChildren<LButtonSelectable>(true)) selected.selected = selected == goodsSelection;
                filter = "All"; panel.SetActive(true);
                cachedRows = null; RequestRefresh();
            }
            catch (Exception ex) { MelonLogger.Error("Global goods open: " + ex); }
        }

        public static void Restore(BusinessesAnalytics analytics)
        {
            if (!active || owner != analytics) return;
            active = false; cachedRows = null;
            if (panel != null) panel.SetActive(false);
            if (graph != null) graph.SetActive(oldGraph);
            if (timeScale != null) timeScale.SetActive(oldTime);
            if (goodsSelection != null) goodsSelection.selected = false;
        }

        public static void RequestRefresh()
        {
            Interlocked.Exchange(ref refreshPending, 1);
        }

        public static void ProcessPendingRefresh()
        {
            if (Interlocked.Exchange(ref refreshPending, 0) != 0 && active && panel != null && panel.activeInHierarchy)
                Refresh();
        }

        static void Refresh()
        {
            try
            {
                var state = AccessTools.Property(typeof(EntityBase), "gameState").GetValue(owner, null);
                var cities = (IEnumerable)AccessTools.Property(typeof(GameState), "cities").GetValue(state, null);
                var data = new List<Tuple<IDictionary, IDictionary>>();
                foreach (City city in cities)
                {
                    data.Add(Tuple.Create((IDictionary)Production.GetCityProduction(city), (IDictionary)Consumption.GetCityConsumption(city)));
                    data.Add(Tuple.Create((IDictionary)Production.GetPlayerProduction(city), (IDictionary)BusinessConsumption.GetHumanConsumption(city)));
                    data.Add(Tuple.Create((IDictionary)Production.GetRobotProduction(city), (IDictionary)BusinessConsumption.GetRobotConsumption(city)));
                }
                cachedRows = Totals.Build(Goods.ALL, data);
                Render();
            }
            catch (Exception ex)
            {
                cachedRows = null;
                foreach (var column in columns) column.text = "";
                columns[0].text = "Unable to calculate global goods. See log.";
                MelonLogger.Error("Global goods refresh: " + ex);
            }
        }

        static void SetFilter(string value)
        {
            if (filter == value) return;
            filter = value;
            if (cachedRows != null) Render();
        }

        static void Render()
        {
            var rows = Totals.Sort(cachedRows, filter != "Surplus");
            if (filter == "Deficit") rows = rows.Where(r => r.Net < 0);
            if (filter == "Surplus") rows = rows.Where(r => r.Net > 0);
            var names = new List<string>{"Good / month (" + filter + ")"}; var produced = new List<string>{"Production"};
            var consumed = new List<string>{"Consumption"}; var net = new List<string>{"Net"};
            foreach (var row in rows)
            {
                names.Add(CultureInfo.InvariantCulture.TextInfo.ToTitleCase(row.Good.Replace('-', ' ')));
                produced.Add(row.Production.ToString("0.0", CultureInfo.InvariantCulture));
                consumed.Add(row.Consumption.ToString("0.0", CultureInfo.InvariantCulture));
                var colour = row.Net < 0 ? "#F17C76" : row.Net > 0 ? "#80D7AD" : "#FFFFFF";
                net.Add("<color=" + colour + ">" + row.Net.ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture) + "</color>");
            }
            columns[0].text = string.Join("\n", names.ToArray()); columns[1].text = string.Join("\n", produced.ToArray());
            columns[2].text = string.Join("\n", consumed.ToArray()); columns[3].text = string.Join("\n", net.ToArray());
        }
    }
}
