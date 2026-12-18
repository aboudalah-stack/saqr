using PoolVip.Core;
using UnityEngine;

namespace PoolVip.Game
{
    /// <summary>
    /// Builds the whole game at runtime: no prefabs or hand-made scene needed. It runs automatically after
    /// the first scene loads (any scene, even an empty one), so opening the project and pressing Play works.
    /// </summary>
    public sealed class GameBootstrap : MonoBehaviour
    {
        public static GameBootstrap Instance { get; private set; }
        public PoolGameController Controller { get; private set; }
        public OnlineMatch Online { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            if (Instance != null || FindObjectOfType<GameBootstrap>() != null) return;
            new GameObject("Saqr Pool VIP").AddComponent<GameBootstrap>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;

            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Screen.orientation = ScreenOrientation.AutoRotation;
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Input.multiTouchEnabled = true;

            // Remove any default camera / light from the opening scene; the game creates its own.
            foreach (var cam in FindObjectsOfType<Camera>()) Destroy(cam.gameObject);
            foreach (var light in FindObjectsOfType<Light>()) Destroy(light.gameObject);

            Build();
        }

        private void OnDestroy()
        {
            if (Online != null) Application.deepLinkActivated -= Online.HandleDeepLink;
        }

        private void Build()
        {
            var physics = new PoolPhysics(PoolConfig.Default);
            CoordMap.BallRadius = (float)physics.Config.BallRadius;
            Transform root = transform;

            SoundBank.Build(root);
            EnvironmentBuilder.Build(root);
            var table = TableView.Build(physics, root, new Color(0.07f, 0.42f, 0.2f));
            var balls = BallSet.Build(root, table, CoordMap.BallRadius);
            var cue = CueView.Build(root);
            var guide = AimGuideView.Build(root);
            var rig = PoolCameraRig.Build(root, (float)physics.Config.HalfLength, (float)physics.Config.HalfWidth);

            var hud = HudView.Build();
            hud.transform.SetParent(root, false);
            var menu = MainMenuView.Build();
            menu.transform.SetParent(root, false);

            var input = gameObject.AddComponent<TableInput>();
            input.Cam = rig.Cam;

            var controller = gameObject.AddComponent<PoolGameController>();
            controller.Physics = physics;
            controller.Table = table;
            controller.Balls = balls;
            controller.Cue = cue;
            controller.Guide = guide;
            controller.CameraRig = rig;
            controller.Hud = hud;
            controller.Menu = menu;
            controller.Input = input;
            controller.Init();
            Controller = controller;

            // Online on the Saqr server (same accounts and coins as the Saqr app).
            var lobby = OnlineLobbyView.Build();
            lobby.transform.SetParent(root, false);
            var online = gameObject.AddComponent<OnlineMatch>();
            online.Game = controller;
            online.Lobby = lobby;
            online.Menu = menu;
            online.Init();
            Online = online;

            // VIP centre: profile, cue shop, daily gift and wheel, rankings.
            var vipView = VipCenterView.Build();
            vipView.transform.SetParent(root, false);
            var vip = gameObject.AddComponent<VipCenter>();
            vip.View = vipView;
            vip.Menu = menu;
            vip.Online = online;
            vip.Cue = cue;
            vip.Init();

            // Facebook / Google sign-in returns through the saqrpool://login deep link.
            Application.deepLinkActivated += online.HandleDeepLink;
            if (!string.IsNullOrEmpty(Application.absoluteURL)) online.HandleDeepLink(Application.absoluteURL);
        }
    }
}
