using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using SaqrRoyal.Core;
using UnityEngine;
using UnityEngine.UI;

namespace SaqrRoyal.Game
{
    /// <summary>One screen of the app. Pages build their own interface in code under Root.</summary>
    public abstract class Page
    {
        public RectTransform Root;
        protected App App => App.Instance;
        protected SaqrApi Api => App.Instance.Api;
        public abstract void Build(RectTransform root);
        public virtual void OnShow() { }
        public virtual void OnHide() { }
        public virtual void Tick() { }
        /// <summary>Android back button. Return true when handled.</summary>
        public virtual bool Back() => false;
    }

    /// <summary>
    /// Starts the whole game at runtime (the scene can stay empty): sign-in, lobby, Texas rooms and table,
    /// and the Pirate vs Lady table, all on the Saqr server with the same accounts and coins as the Saqr app.
    /// </summary>
    public sealed class App : MonoBehaviour
    {
        public static App Instance { get; private set; }
        public SaqrApi Api { get; private set; }
        /// <summary>The main canvas, for pop-ups that show over any page.</summary>
        public Transform Overlay { get; private set; }

        public LoginPage Login;
        public LobbyPage Lobby;
        public RoomsPage Rooms;
        public PokerPage Poker;
        public PiratePage PirateTable;

        private readonly List<Page> _pages = new List<Page>();
        private Page _current;
        private RectTransform _toast;
        private Text _toastText;
        private float _toastUntil;
        private RectTransform _busy;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            if (Instance != null || FindObjectOfType<App>() != null) return;
            new GameObject("Saqr Royal").AddComponent<App>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Screen.orientation = ScreenOrientation.AutoRotation;
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;

            foreach (var cam in FindObjectsOfType<Camera>()) Destroy(cam.gameObject);
            var camGo = new GameObject("Camera");
            camGo.transform.SetParent(transform, false);
            var c = camGo.AddComponent<Camera>();
            c.clearFlags = CameraClearFlags.SolidColor;
            c.backgroundColor = Ui.NightDeep;
            c.cullingMask = 0;

            Api = new SaqrApi();
            Sfx.Build(transform);
            Ui.EnsureEventSystem();

            var canvas = Ui.CreateCanvas("UI", 0);
            canvas.transform.SetParent(transform, false);
            Overlay = canvas.transform;
            var bg = Ui.Image(canvas.transform, Color.white, Ui.Background, false, "Background");
            bg.type = Image.Type.Simple;
            Ui.UseArt(bg, "background");

            Login = Add(new LoginPage(), canvas.transform);
            Lobby = Add(new LobbyPage(), canvas.transform);
            Rooms = Add(new RoomsPage(), canvas.transform);
            Poker = Add(new PokerPage(), canvas.transform);
            PirateTable = Add(new PiratePage(), canvas.transform);

            BuildOverlay(canvas.transform);

            Application.deepLinkActivated += OnDeepLink;
            if (!string.IsNullOrEmpty(Application.absoluteURL)) OnDeepLink(Application.absoluteURL);

            Go(Login);
            if (Api.SignedIn) Run(EnterGame);
        }

        private void OnDestroy() => Application.deepLinkActivated -= OnDeepLink;

        private T Add<T>(T page, Transform parent) where T : Page
        {
            var root = Ui.Fill(typeof(T).Name, parent);
            page.Root = root;
            page.Build(root);
            root.gameObject.SetActive(false);
            _pages.Add(page);
            return page;
        }

        public void Go(Page page)
        {
            if (_current == page) return;
            if (_current != null) { _current.OnHide(); _current.Root.gameObject.SetActive(false); }
            _current = page;
            page.Root.gameObject.SetActive(true);
            page.OnShow();
        }

        public Page Current => _current;

        private void Update()
        {
            _current?.Tick();
            if (_toast != null && _toast.gameObject.activeSelf && Time.unscaledTime > _toastUntil) _toast.gameObject.SetActive(false);
            if (!WebOpen && Input.GetKeyDown(KeyCode.Escape) && _current != null && !_current.Back() && _current != Lobby && _current != Login) Go(Lobby);
        }

        // ---------------------------------------------------------------- sign-in

        private void OnDeepLink(string url)
        {
            if (Api.HandleDeepLink(url)) Run(EnterGame);
        }

        public async Task EnterGame()
        {
            ShowBusy(true);
            try
            {
                await Api.InitPlayer();
                Go(Lobby);
            }
            finally { ShowBusy(false); }
        }

        // ---------------------------------------------------------------- Saqr tables (web view)

        /// <summary>The Saqr web game that shows the Pirate and Texas tables, same as in the Saqr app.</summary>
        public const string SaqrWebUrl = "https://aboudalah-stack.github.io/saqr/web/";
        public bool WebOpen { get; private set; }

        /// <summary>Opens Saqr's own Pirate ("pirate") or Texas ("poker") table, signed in with this account.</summary>
        public void OpenSaqrTable(string game) => Run(async () =>
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (WebOpen) return;
            ShowBusy(true);
            try
            {
                var t = await Api.TokensForWeb();
                string url = SaqrWebUrl + "#royal=" + game + "&ra=" + Uri.EscapeDataString(t[0]) + "&rr=" + Uri.EscapeDataString(t[1]);
                WebOpen = true;
                Api.Paused = true;
                _current?.OnHide();
                using (var c = new AndroidJavaClass("com.saqr.royal.web.RoyalWeb")) c.CallStatic("open", url);
            }
            catch { WebOpen = false; Api.Paused = false; _current?.OnShow(); throw; }
            finally { ShowBusy(false); }
#else
            // In the editor there is no web view: use the Unity tables.
            Go(game == "pirate" ? (Page)PirateTable : Rooms);
            await Task.CompletedTask;
#endif
        });

        /// <summary>Called from RoyalWeb.java when the player leaves the Saqr table.</summary>
        public void OnWebClosed(string session)
        {
            WebOpen = false;
            if (!string.IsNullOrEmpty(session))
            {
                try
                {
                    var d = MiniJson.Obj(MiniJson.Parse(session));
                    Api.AdoptSession(MiniJson.Str(d, "access_token"), MiniJson.Str(d, "refresh_token"), (long)MiniJson.Num(d, "expires_at"));
                }
                catch (Exception e) { Debug.LogException(e); }
            }
            Api.Paused = false;
            if (_current == Lobby) Lobby.OnShow(); else Go(Lobby);
        }

        public void SignOut()
        {
            Api.SignOut();
            Go(Login);
        }

        // ---------------------------------------------------------------- toast and busy

        private void BuildOverlay(Transform canvas)
        {
            _busy = Ui.Fill("Busy", canvas);
            var dim = _busy.gameObject.AddComponent<Image>();
            dim.color = new Color(0, 0, 0, 0.45f);
            Ui.Label(_busy, "جاري الاتصال…", 44, Ui.Gold, TextAnchor.MiddleCenter, true);
            _busy.gameObject.SetActive(false);

            _toast = Ui.Box("Toast", canvas, new Vector2(0.5f, 0.5f), new Vector2(0, 0), new Vector2(1100, 120));
            var bg = _toast.gameObject.AddComponent<Image>();
            bg.sprite = Ui.Rounded; bg.type = Image.Type.Sliced; bg.color = new Color(0, 0, 0, 0.85f);
            bg.raycastTarget = false;
            _toastText = Ui.Label(_toast, "", 40, Ui.Text, TextAnchor.MiddleCenter, true);
            _toast.gameObject.SetActive(false);
        }

        public void Toast(string msg, float seconds = 2.6f)
        {
            if (string.IsNullOrEmpty(msg)) return;
            Ui.Set(_toastText, msg);
            _toast.gameObject.SetActive(true);
            _toast.SetAsLastSibling();
            _toastUntil = Time.unscaledTime + seconds;
        }

        public void ShowBusy(bool on)
        {
            _busy.gameObject.SetActive(on);
            if (on) _busy.SetAsLastSibling();
        }

        /// <summary>Runs a server call and shows its error (the Saqr server writes them in Arabic).</summary>
        public async void Run(Func<Task> work)
        {
            try { await work(); }
            catch (SaqrException e) { Toast(e.Message); if (e.Status == 401) SignOut(); }
            catch (Exception e) { Debug.LogException(e); Toast("صار خطأ، جرّب كمان مرة"); }
        }

        public static string Msg(Exception e) => e is SaqrException s ? s.Message : "صار خطأ، جرّب كمان مرة";
    }

    /// <summary>Shows the player's coins and keeps them current.</summary>
    public sealed class BalanceLabel : MonoBehaviour
    {
        public Text Text;
        private double _shown = -1;

        public static BalanceLabel Create(Transform parent, Vector2 anchor, Vector2 pos, Action onPlus)
        {
            var rt = Ui.Box("Balance", parent, anchor, pos, new Vector2(360, 76));
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = Ui.Rounded; bg.type = Image.Type.Sliced; bg.color = new Color(0, 0, 0, 0.55f);
            Ui.Coin(rt, new Vector2(0, 0.5f), new Vector2(40, 0), 58);
            var b = rt.gameObject.AddComponent<BalanceLabel>();
            b.Text = Ui.Label(rt, "0", 38, Ui.Gold, TextAnchor.MiddleCenter, true);
            var trt = (RectTransform)b.Text.transform;
            trt.offsetMin = new Vector2(72, 0); trt.offsetMax = new Vector2(onPlus != null ? -72 : -10, 0);
            if (onPlus != null) Ui.Button(rt, "+", new Vector2(1, 0.5f), new Vector2(-36, 0), new Vector2(60, 60), onPlus, Ui.Style.Green, 44);
            return b;
        }

        private void Update()
        {
            var p = App.Instance?.Api?.Profile;
            double v = p?.Chips ?? 0;
            if (v != _shown) { _shown = v; Text.text = Coins.Short(v); }
        }
    }
}
