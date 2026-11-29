using ShiftRush.Race.Skills;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ShiftRush.UI
{
    /// <summary>
    /// Settings → Controls gets the skill buttons: Fire Forward, Fire Back and Drop Skill, each a copy of the
    /// Look Back row added at runtime (so the menu scene itself is untouched). They take a key or a mouse button.
    /// </summary>
    public static class SkillBindingRows
    {
        static readonly (string label, string action, string desc)[] Rows =
        {
            ("Fire Forward", SkillControls.FireForward, "Fires the selected skill ahead. Hold to charge the buffed version."),
            ("Fire Back", SkillControls.FireBack, "Fires the selected skill behind you. Hold to charge."),
            ("Drop Skill", SkillControls.Drop, "Throws the selected skill out on the road. The mouse wheel switches skills."),
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded += (s, m) => Add();
            Add();
        }

        static void Add()
        {
            BindingRow look = null;
            foreach (var r in Resources.FindObjectsOfTypeAll<BindingRow>())
            {
                if (!r.gameObject.scene.IsValid()) continue;
                if (r.name == "Fire Forward") return; // already there
                if (r.name == "Look Back") look = r;
            }
            if (look == null) return;
            var parent = look.transform.parent;
            int at = look.transform.GetSiblingIndex();
            foreach (var row in Rows)
            {
                var go = Object.Instantiate(look.gameObject, parent);
                go.name = row.label;
                go.transform.SetSiblingIndex(++at);
                var t = go.transform.Find("Text");
                if (t != null) { var tmp = t.GetComponent<TMP_Text>(); if (tmp != null) tmp.text = row.label; }
                var br = go.GetComponent<BindingRow>();
                var key = go.transform.Find("Binding 1");
                br.Configure(row.action, "", "", key != null ? key.GetComponent<Michsky.UI.Heat.ButtonManager>() : null);
                // Awake already hooked the copied click to the row: hook it again to this one.
                if (key != null)
                {
                    var bm = key.GetComponent<Michsky.UI.Heat.ButtonManager>();
                    if (bm != null) { bm.onClick.RemoveAllListeners(); bm.onClick.AddListener(br.StartRebind); }
                }
                var d = go.GetComponent<Michsky.UI.Heat.SettingsDescription>();
                if (d != null)
                {
                    var ty = d.GetType();
                    var fl = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
                    var ft = ty.GetField("title", fl); if (ft != null) ft.SetValue(d, row.label);
                    var fd = ty.GetField("description", fl); if (fd != null) fd.SetValue(d, row.desc + " Click, then press a key or mouse button. Esc cancels.");
                }
                if (go.activeInHierarchy) br.Refresh();
            }
        }
    }
}
