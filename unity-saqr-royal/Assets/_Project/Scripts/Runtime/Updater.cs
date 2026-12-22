using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace SaqrRoyal.Game
{
    /// <summary>
    /// Checks the public Saqr repo for a newer Saqr Royal build and offers a one-tap update:
    /// the APK downloads inside the game, then Android's installer opens (one "Install" tap).
    /// </summary>
    public static class Updater
    {
        public const string Base = "https://github.com/aboudalah-stack/saqr/releases/download/saqr-royal/";
        private static bool _checked, _busy;
        private static RectTransform _modal;
        private static Text _msg;
        private static Button _go;

        public static int Current
        {
            get
            {
                var t = Resources.Load<TextAsset>("build");
                return t != null && int.TryParse(t.text.Trim(), out var n) ? n : 1;
            }
        }

        /// <summary>Once per app start, from the lobby.</summary>
        public static async void CheckOnce(Transform parent)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_checked) return;
            _checked = true;
            using (var r = UnityWebRequest.Get(Base + "version.txt?t=" + System.DateTime.UtcNow.Ticks))
            {
                r.timeout = 15;
                var op = r.SendWebRequest();
                while (!op.isDone) await Task.Yield();
                if (r.result != UnityWebRequest.Result.Success) return;
                if (!int.TryParse(r.downloadHandler.text.Trim(), out var latest) || latest <= Current) return;
            }
            Show(parent);
#else
            await Task.CompletedTask;
#endif
        }

        private static void Show(Transform parent)
        {
            if (_modal == null)
            {
                _modal = Ui.Modal(parent, "Update", new Vector2(1000, 520));
                var panel = (RectTransform)_modal.Find("Panel");
                var t = Ui.Box("Title", panel, new Vector2(0.5f, 1), new Vector2(0, -70), new Vector2(900, 80));
                Ui.Label(t, "في تحديث جديد", 56, Ui.Gold, TextAnchor.MiddleCenter, true);
                var m = Ui.Box("Msg", panel, new Vector2(0.5f, 0.5f), new Vector2(0, 20), new Vector2(880, 160));
                _msg = Ui.Label(m, "", 36, Ui.Text);
                _go = Ui.Button(panel, "حدّث هلق", new Vector2(0.5f, 0), new Vector2(150, 80), new Vector2(340, 100), Start, Ui.Style.Green, 42);
                Ui.Button(panel, "بعدين", new Vector2(0.5f, 0), new Vector2(-230, 80), new Vector2(260, 100), () => { if (!_busy) _modal.gameObject.SetActive(false); }, Ui.Style.Purple, 38);
            }
            Ui.Set(_msg, "نسخة أحدث من Saqr Royal جاهزة.\nبتنزل جوّا اللعبة، وبعدين اكبس «تثبيت».");
            _go.interactable = true;
            _modal.gameObject.SetActive(true);
            _modal.SetAsLastSibling();
        }

        private static async void Start()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_busy) return;
            _busy = true;
            _go.interactable = false;
            try
            {
                using (var u = new AndroidJavaClass("com.saqr.royal.web.RoyalUpdate"))
                {
                    u.CallStatic("start", Base + "SaqrRoyal.apk");
                    while (true)
                    {
                        int p = u.CallStatic<int>("progress");
                        if (p == 100) break;
                        if (p == -2) { Ui.Set(_msg, "ما زبط التحميل، جرّب كمان مرة"); _go.interactable = true; return; }
                        Ui.Set(_msg, "جاري تحميل التحديث… " + Mathf.Max(0, p) + "%");
                        await Task.Delay(400);
                    }
                    Ui.Set(_msg, "اكبس «تثبيت» بالشاشة يلي رح تطلع.\nإذا سألك، اسمح لـ Saqr Royal يثبّت تطبيقات.");
                    if (!u.CallStatic<bool>("install")) { Ui.Set(_msg, "ما زبط فتح التثبيت، جرّب كمان مرة"); _go.interactable = true; }
                }
            }
            catch (System.Exception e) { Debug.LogException(e); Ui.Set(_msg, "صار خطأ بالتحديث"); _go.interactable = true; }
            finally { _busy = false; }
#else
            await Task.CompletedTask;
#endif
        }
    }
}
