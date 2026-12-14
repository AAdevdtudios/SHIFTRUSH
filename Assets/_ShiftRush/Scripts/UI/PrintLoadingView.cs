using ShiftRush.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace ShiftRush.UI
{
    public sealed class PrintLoadingView
    {
        readonly VisualElement root;
        readonly Label percent, state;
        readonly VisualElement progress;
        readonly EventRoutePreview route;

        PrintLoadingView(VisualElement root)
        {
            this.root = root;
            percent = root.Q<Label>("percent");
            state = root.Q<Label>("state");
            progress = root.Q("progress");
            route = new EventRoutePreview { pickingMode = PickingMode.Ignore };
            root.Q("loading-route")?.Add(route);
        }

        public static PrintLoadingView Create(Transform parent)
        {
            var tree = Resources.Load<VisualTreeAsset>("IllegalPrint/Loading");
            var panel = Resources.Load<PanelSettings>("IllegalPrint/PanelSettings");
            if (tree == null || panel == null) return null;
            var host = new GameObject("Illegal Print Loading Document");
            host.SetActive(false);
            host.transform.SetParent(parent, false);
            var doc = host.AddComponent<UIDocument>();
            doc.panelSettings = panel;
            doc.visualTreeAsset = tree;
            doc.sortingOrder = 100;
            host.SetActive(true);
            var root = doc.rootVisualElement.Q("desk");
            if (root == null) { Object.Destroy(host); return null; }
            doc.rootVisualElement.pickingMode = PickingMode.Ignore;
            root.style.display = DisplayStyle.None;
            return new PrintLoadingView(root);
        }

        public void Open(string title, string subtitle, string tip, Sprite photo, RaceCatalog.Track track)
        {
            int paper = PlayerPrefs.GetInt("GripPro.MenuPaper", 2);
            root.EnableInClassList("dim", paper == 0);
            root.EnableInClassList("night", paper == 2);
            root.Q<Label>("title").text = title.ToUpperInvariant();
            root.Q<Label>("subtitle").text = subtitle;
            root.Q<Label>("tip").text = tip;
            root.Q("image").style.backgroundImage = photo != null ? new StyleBackground(photo) : new StyleBackground(StyleKeyword.None);
            route.style.display = track != null && route.SetTrack(track) ? DisplayStyle.Flex : DisplayStyle.None;
            root.style.display = DisplayStyle.Flex;
            Alpha(0f);
            SetProgress(0f);
        }

        public void SetProgress(float value)
        {
            progress.style.width = Length.Percent(Mathf.Clamp01(value) * 100f);
            percent.text = Mathf.RoundToInt(value * 100f).ToString("00") + "%";
            state.text = value >= 1f ? "Ready" : "Loading race";
        }

        public void Alpha(float value) => root.style.opacity = value;
        public void Close() => root.style.display = DisplayStyle.None;
    }
}
