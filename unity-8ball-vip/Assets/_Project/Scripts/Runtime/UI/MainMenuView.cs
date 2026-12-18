using System;
using PoolVip.Core;
using UnityEngine;
using UnityEngine.UI;

namespace PoolVip.Game
{
    /// <summary>Start screen: practice against the computer, two players on one phone, online (next stage).</summary>
    public sealed class MainMenuView : MonoBehaviour
    {
        public event Action<PoolAI.Level> PlayComputer;
        public event Action PlayLocal;
        public event Action PlayOnline;
        public event Action<VipCenterView.Tab> OpenVip;
        public event Action ToggleSound;

        private Canvas _canvas;
        private PoolAI.Level _level = PoolAI.Level.Medium;
        private readonly Button[] _levelButtons = new Button[4];
        private Button _onlineButton;
        private Text _onlineLabel;
        private Text _account;
        private Text _soundLabel;

        public static MainMenuView Build()
        {
            UIFactory.EnsureEventSystem();
            var canvas = UIFactory.CreateCanvas("MainMenu", 20);
            var view = canvas.gameObject.AddComponent<MainMenuView>();
            view._canvas = canvas;
            view.BuildLayout();
            return view;
        }

        private void BuildLayout()
        {
            Transform root = _canvas.transform;
            var bg = UIFactory.Image(root, "Backdrop", new Color(0, 0, 0, 0.62f), null, true);
            bg.raycastTarget = true;

            var title = UIFactory.Anchored("Title", root, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -70), new Vector2(1400, 160));
            UIFactory.Label(title, "SAQR POOL", 120, UIFactory.GoldBright, TextAnchor.MiddleCenter, FontStyle.Bold);
            var vip = UIFactory.Anchored("Vip", root, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -225), new Vector2(600, 90));
            var vipFrame = vip.gameObject.AddComponent<Image>();
            vipFrame.sprite = UIFactory.Rounded;
            vipFrame.type = Image.Type.Sliced;
            vipFrame.color = UIFactory.Gold;
            var vipFill = UIFactory.Image(vip, "Fill", UIFactory.PanelSolid, UIFactory.Rounded);
            ((RectTransform)vipFill.transform).offsetMin = new Vector2(3, 3);
            ((RectTransform)vipFill.transform).offsetMax = new Vector2(-3, -3);
            UIFactory.Label(vip, "V I P", 64, UIFactory.GoldBright, TextAnchor.MiddleCenter, FontStyle.Bold);

            UIFactory.Button(root, "PLAY VS COMPUTER", new Vector2(0.5f, 0.5f), new Vector2(0, 90), new Vector2(760, 130),
                () => PlayComputer?.Invoke(_level), true, 50);

            // Difficulty row
            string[] names = { "EASY", "MEDIUM", "HARD", "PRO" };
            for (int i = 0; i < 4; i++)
            {
                var lvl = (PoolAI.Level)i;
                _levelButtons[i] = UIFactory.Button(root, names[i], new Vector2(0.5f, 0.5f), new Vector2(-285 + i * 190, -20), new Vector2(175, 70),
                    () => SelectLevel(lvl), false, 30);
            }

            UIFactory.Button(root, "2 PLAYERS - SAME PHONE", new Vector2(0.5f, 0.5f), new Vector2(0, -140), new Vector2(760, 120),
                () => PlayLocal?.Invoke(), false, 44);
            _onlineButton = UIFactory.Button(root, "PLAY ONLINE WITH FRIENDS", new Vector2(0.5f, 0.5f), new Vector2(0, -280), new Vector2(760, 120),
                () => PlayOnline?.Invoke(), false, 44);
            _onlineLabel = _onlineButton.GetComponentInChildren<Text>();

            // VIP centre row
            string[] vipNames = { "PROFILE", "CUES", "DAILY GIFT", "RANKING" };
            for (int i = 0; i < 4; i++)
            {
                var tab = (VipCenterView.Tab)i;
                UIFactory.Button(root, vipNames[i], new Vector2(0.5f, 0.5f), new Vector2(-405 + i * 270, -410), new Vector2(250, 90),
                    () => { SoundBank.Instance?.PlayTap(); OpenVip?.Invoke(tab); }, i == 2, 32);
            }

            // Saqr account strip (top left) and sound (top right)
            var acc = UIFactory.Anchored("Account", root, new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -30), new Vector2(620, 60));
            _account = UIFactory.Label(acc, "", 32, UIFactory.GoldBright, TextAnchor.MiddleLeft);
            var sound = UIFactory.Button(root, "SOUND ON", new Vector2(1, 1), new Vector2(-150, -60), new Vector2(240, 80),
                () => ToggleSound?.Invoke(), false, 30);
            _soundLabel = sound.GetComponentInChildren<Text>();

            var footer = UIFactory.Anchored("Footer", root, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 30), new Vector2(1400, 50));
            UIFactory.Label(footer, "Saqr Games", 28, new Color(UIFactory.Gold.r, UIFactory.Gold.g, UIFactory.Gold.b, 0.7f));

            SelectLevel(_level);
        }

        public void SetOnlineAvailable(bool available, string label = null)
        {
            _onlineButton.interactable = available;
            if (label != null) _onlineLabel.text = label;
        }

        private void SelectLevel(PoolAI.Level level)
        {
            _level = level;
            for (int i = 0; i < 4; i++)
            {
                var img = _levelButtons[i].targetGraphic as Image;
                if (img != null) img.color = i == (int)level ? UIFactory.GoldBright : new Color(0.35f, 0.3f, 0.2f);
            }
        }

        public void SetVisible(bool v) => _canvas.gameObject.SetActive(v);

        /// <summary>Shows the Saqr account at the top of the menu, or a hint when signed out.</summary>
        public void SetAccount(PoolVip.Core.Online.SaqrProfile p)
        {
            _account.text = p == null ? "Not signed in" :
                PoolVip.Core.Online.ArabicText.Fix(p.Name ?? "") + "   ·   " + OnlineLobbyView.Coins(p.Chips) + "   ·   VIP " + p.Vip;
        }

        public void SetSoundOn(bool on) => _soundLabel.text = on ? "SOUND ON" : "SOUND OFF";
    }
}
